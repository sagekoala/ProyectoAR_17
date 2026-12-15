using System.Collections.Generic;
using Meta.XR;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using UnityEngine.XR.Hands;

// Puente entre los scripts del juego y el SDK de Meta (antes usaban AR Foundation):
//  - Rayo(): rayos contra la profundidad real (EnvironmentRaycastManager de MRUK). No necesita la
//    sala escaneada; espera solo al permiso de escena, que pide MRUK al arrancar. En el
//    Invernadero (realidad virtual) chocan con sus superficies en vez de con la sala real.
//  - Articulacion(): posicion en el mundo de una articulacion de la mano (XR Hands), usando el
//    espacio de seguimiento del rig de Meta (OVRCameraRig) en lugar del XROrigin.
//  - TipoSegunSala(): suelo/pared/techo/mesa segun las anclas de la sala de las gafas (MRUK),
//    solo si la sala viene de las gafas (nunca la sala de ejemplo).
// Log: adb logcat -d Unity:I *:S | Select-String "\[Meta\]"
public static class RealidadMeta
{
    static EnvironmentRaycastManager rayos;
    static bool avisoNoSoportado;

    // EnvironmentRaycastManager.IsSupported guarda su primera respuesta durante toda la partida.
    // En el editor por Link el runtime tarda en arrancar: si se pregunta en los primeros frames
    // puede quedarse en 'no soportado' para siempre. Por eso alli se espera un poco.
    const float EsperaLink = 3f;
    static XRHandSubsystem manos;
    static float proximoAvisoManos;

    // ---------- Profundidad ----------

    // Rayo contra la profundidad del entorno. false si no hay impacto o aun no esta lista
    // (tarda unos frames tras dar el permiso).
    public static bool Rayo(Vector3 origen, Vector3 dir, out Vector3 punto) => Rayo(origen, dir, out punto, out _);

    // Igual, y ademas la normal que calcula Meta en el punto de impacto.
    public static bool Rayo(Vector3 origen, Vector3 dir, out Vector3 punto, out Vector3 normal)
    {
        if (Invernadero.Activo) return Invernadero.Rayo(origen, dir, out punto, out normal);
        punto = Vector3.zero;
        normal = Vector3.up;
        var r = Rayos();
        if (r == null) return false;
        if (!r.Raycast(new Ray(origen, dir), out EnvironmentRaycastHit hit)) return false;
        punto = hit.point;
        normal = hit.normal;
        return true;
    }

    public static bool HayRayos => Invernadero.Activo || Rayos() != null;

    static EnvironmentRaycastManager Rayos()
    {
        if (rayos != null) return rayos;
        rayos = Object.FindAnyObjectByType<EnvironmentRaycastManager>();
        if (rayos != null) return rayos;

        if (Application.isEditor && Time.unscaledTime < EsperaLink) return null;

        if (!EnvironmentRaycastManager.IsSupported)
        {
            if (!avisoNoSoportado)
            {
                avisoNoSoportado = true;
                Debug.LogError(Application.isEditor
                    ? "[Meta] Sin profundidad por Link: las semillas no chocaran. En la app Meta Quest Link del PC " +
                      "activa 'Passthrough over Meta Quest Link' y 'Spatial Data over Meta Quest Link' y vuelve a darle a Play."
                    : "[Meta] EnvironmentRaycastManager no soportado en este dispositivo: las semillas no chocaran");
            }
            return null;
        }

        // Solo puede haber uno en la escena: si no lo han puesto, se crea aqui.
        var go = new GameObject("EnvironmentRaycastManager");
        Object.DontDestroyOnLoad(go);
        rayos = go.AddComponent<EnvironmentRaycastManager>();
        Debug.Log("[Meta] EnvironmentRaycastManager creado");
        return rayos;
    }

    // ---------- Manos ----------

    // Subsistema de XR Hands en marcha, o null (con aviso en el log cada pocos segundos).
    public static XRHandSubsystem Manos()
    {
        if (manos == null)
        {
            var lista = new List<XRHandSubsystem>();
            SubsystemManager.GetSubsystems(lista);
            if (lista.Count > 0) manos = lista[0];
        }
        bool ok = manos != null && manos.running;
        if (!ok && Time.unscaledTime >= proximoAvisoManos)
        {
            proximoAvisoManos = Time.unscaledTime + 5f;
            Debug.LogWarning("[Meta] XR Hands: " + (manos == null ? "no hay subsistema de manos" : "subsistema parado") +
                " (OpenXR > Hand Tracking Subsystem debe estar activo)");
        }
        return ok ? manos : null;
    }

    // Altura del suelo real: el origen del seguimiento esta en el suelo (Floor Level).
    public static float AlturaSuelo
    {
        get
        {
            var espacio = EspacioSeguimiento();
            return espacio != null ? espacio.position.y : 0f;
        }
    }

    // TrackingSpace del OVRCameraRig de la escena (se busca una vez y se guarda).
    static OVRCameraRig rig;
    static Transform EspacioSeguimiento()
    {
        if (rig == null) rig = Object.FindAnyObjectByType<OVRCameraRig>();
        return rig != null ? rig.trackingSpace : null;
    }

    // Posicion en el mundo de una articulacion. XR Hands da las poses relativas al espacio de
    // seguimiento; en el rig de Meta ese espacio es OVRCameraRig/TrackingSpace.
    public static bool Articulacion(XRHand mano, XRHandJointID id, out Vector3 p)
    {
        p = Vector3.zero;
        if (!mano.GetJoint(id).TryGetPose(out Pose pose)) return false;
        var espacio = EspacioSeguimiento();
        p = espacio != null ? espacio.TransformPoint(pose.position) : pose.position;
        return true;
    }

    // ---------- Sala escaneada (MRUK) ----------

    // Tipo de superficie ("Suelo", "Techo", "Pared" o "Mesa") y normal del ancla de la sala mas
    // cercana a 'punto' (a menos de 'distMax' metros). false si no hay sala de las gafas o ningun
    // ancla util.
    public static bool TipoSegunSala(Vector3 punto, float distMax, out string tipo, out string etiqueta, out Vector3 normal)
    {
        tipo = null;
        etiqueta = null;
        normal = Vector3.up;
        var mruk = MRUK.Instance;
        if (mruk == null || mruk.Rooms == null || mruk.Rooms.Count == 0) return false;
        var sala = mruk.GetCurrentRoom() ?? mruk.Rooms[0];
        if (sala == null || !sala.IsLocal) return false;

        MRUKAnchor elegida = null;
        float mejor = distMax;
        foreach (var ancla in sala.Anchors)
        {
            if (ancla == null || ancla.HasAnyLabel(MRUKAnchor.SceneLabels.GLOBAL_MESH)) continue;
            // Negativa si el punto esta dentro de un volumen (p. ej. una mesa): vale el valor absoluto.
            float d = Mathf.Abs(ancla.GetClosestSurfacePosition(punto, out Vector3 _, out Vector3 n));
            if (d < mejor)
            {
                mejor = d;
                elegida = ancla;
                normal = n;
            }
        }
        if (elegida == null) return false;

        etiqueta = elegida.Label.ToString();
        tipo = TipoDeEtiqueta(elegida.Label);
        return tipo != null;
    }

    // Corrige 'tipo' y 'normal' (calculados con la profundidad) con la sala de las gafas, si la hay.
    // Si la sala contradice a la profundidad se usa tambien la normal del ancla, girada hacia 'vista'.
    // Devuelve la etiqueta MRUK usada, o null si no se ha cambiado nada.
    public static string AjustarConSala(ref string tipo, ref Vector3 normal, Vector3 punto, Vector3 vista)
    {
        if (Invernadero.Activo) return null; // la sala real no cuenta en el invernadero
        if (!TipoSegunSala(punto, DistanciaSala, out string tipoSala, out string etiqueta, out Vector3 nSala)) return null;
        if (tipoSala != tipo && nSala.sqrMagnitude > 1e-6f)
        {
            normal = nSala.normalized;
            if (Vector3.Dot(normal, vista - punto) < 0f) normal = -normal;
        }
        tipo = tipoSala;
        return etiqueta;
    }

    // Distancia maxima (m) entre el impacto y un ancla de la sala para usar su etiqueta.
    const float DistanciaSala = 0.25f;

    const MRUKAnchor.SceneLabels Paredes =
        MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INVISIBLE_WALL_FACE |
        MRUKAnchor.SceneLabels.INNER_WALL_FACE | MRUKAnchor.SceneLabels.DOOR_FRAME |
        MRUKAnchor.SceneLabels.WINDOW_FRAME | MRUKAnchor.SceneLabels.WALL_ART;

    // Otras etiquetas (sofa, armario, cama...) devuelven null: se decide por la normal como antes.
    static string TipoDeEtiqueta(MRUKAnchor.SceneLabels etiqueta)
    {
        if ((etiqueta & MRUKAnchor.SceneLabels.FLOOR) != 0) return "Suelo";
        if ((etiqueta & MRUKAnchor.SceneLabels.CEILING) != 0) return "Techo";
        if ((etiqueta & Paredes) != 0) return "Pared";
        if ((etiqueta & MRUKAnchor.SceneLabels.TABLE) != 0) return "Mesa";
        return null;
    }
}
