using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Hands;
using Unity.XR.CoreUtils;

// Prueba de superficies sin usar el modelo de escena de Meta.
// Lanza un rayo desde la mirada contra la profundidad del entorno y marca el punto de impacto.
// Color segun la normal: verde = horizontal hacia arriba (suelo/mesa), blanco = techo, cian = pared.
// Se crea sola al cargar la escena.
public class SurfaceProbe : MonoBehaviour
{
    ARRaycastManager rayos;
    AROcclusionManager oclusion;
    Transform marca;
    TextMeshPro texto;
    TextMeshPro puntoTexto;
    readonly List<ARRaycastHit> impactos = new List<ARRaycastHit>();
    float proximoLog;
    int intentos;
    int aciertos;
    Vector3 normalSuave;
    XRHandSubsystem manos;
    XROrigin origenXR;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("SurfaceProbe");
        DontDestroyOnLoad(go);
        go.AddComponent<SurfaceProbe>();
    }

    void Update()
    {
        if (rayos == null)
        {
            rayos = FindAnyObjectByType<ARRaycastManager>();
            if (rayos == null)
            {
                var planos = FindAnyObjectByType<ARPlaneManager>();
                if (planos != null) rayos = planos.gameObject.AddComponent<ARRaycastManager>();
            }
        }
        if (oclusion == null) oclusion = FindAnyObjectByType<AROcclusionManager>();

        var cam = Camera.main;
        if (rayos == null || cam == null) return;

        if (marca == null) CrearMarca();

        intentos++;
        Vector3 origen = cam.transform.position;
        Vector3 dir = cam.transform.forward;
        bool conMano = DedoDerecho(out Vector3 origenDedo, out Vector3 dirDedo, out bool pellizco);
        if (conMano) { origen = origenDedo; dir = dirDedo; }
        bool hay = Impacto(origen, dir, out Pose centro, out float distancia);
        marca.gameObject.SetActive(hay);
        texto.gameObject.SetActive(hay);

        if (hay)
        {
            aciertos++;

            // Normal calculada con tres impactos cercanos (centro, un poco a la derecha, un poco arriba).
            Vector3 p0 = centro.position;
            Vector3 normal = centro.up;
            string origenNormal = "pose";
            Vector3 dirDer = Quaternion.AngleAxis(4f, cam.transform.up) * dir;
            Vector3 dirArr = Quaternion.AngleAxis(-4f, cam.transform.right) * dir;
            if (Impacto(origen, dirDer, out Pose p1, out _) && Impacto(origen, dirArr, out Pose p2, out _))
            {
                Vector3 n = Vector3.Cross(p1.position - p0, p2.position - p0);
                if (n.sqrMagnitude > 1e-8f)
                {
                    n.Normalize();
                    if (Vector3.Dot(n, origen - p0) < 0f) n = -n;
                    normal = n;
                    origenNormal = "3pts";
                }
            }
            normalSuave = Vector3.Slerp(normalSuave == Vector3.zero ? normal : normalSuave, normal, 0.2f);

            marca.position = p0;

            string tipo;
            Color color;
            if (normalSuave.y > 0.7f)
            {
                if (p0.y < 0.2f) { tipo = "Suelo"; color = Color.green; }
                else { tipo = "Mesa"; color = Color.yellow; }
            }
            else if (normalSuave.y < -0.5f) { tipo = "Techo"; color = Color.magenta; }
            else { tipo = "Pared"; color = Color.cyan; }

            puntoTexto.color = color;
            marca.rotation = Quaternion.LookRotation(marca.position - origen);
            texto.color = color;
            texto.text = (conMano ? (pellizco ? "[PELLIZCO] " : "[mano] ") : "[mirada] ") + tipo + " " + distancia.ToString("0.00") + "m\nn.y=" + normalSuave.y.ToString("0.00") +
                " (" + origenNormal + ") pose.up.y=" + centro.up.y.ToString("0.00");
            texto.transform.position = p0 + Vector3.up * 0.1f;
            texto.transform.rotation = Quaternion.LookRotation(texto.transform.position - origen);
        }

        if (Time.unscaledTime >= proximoLog)
        {
            proximoLog = Time.unscaledTime + 3f;
            string occ = oclusion == null ? "sinManager" :
                "manager=" + (oclusion.enabled ? "on" : "off") +
                " subsistema=" + (oclusion.subsystem == null ? "null" : (oclusion.subsystem.running ? "corriendo" : "parado")) +
                " modo=" + oclusion.currentEnvironmentDepthMode;
            Debug.Log("[AR] sonda: aciertos=" + aciertos + "/" + intentos +
                " rayos_manager=" + (rayos.subsystem == null ? "SUBSISTEMA=null" : (rayos.subsystem.running ? "corriendo" : "parado")) +
                " | oclusion " + occ);
        }
    }

    // Rayo desde el indice derecho (de la articulacion proximal a la punta). Pellizco = pulgar e indice juntos.
    bool DedoDerecho(out Vector3 origen, out Vector3 dir, out bool pellizco)
    {
        origen = Vector3.zero;
        dir = Vector3.forward;
        pellizco = false;

        if (manos == null)
        {
            var lista = new List<XRHandSubsystem>();
            SubsystemManager.GetSubsystems(lista);
            if (lista.Count > 0) manos = lista[0];
        }
        if (manos == null || !manos.running) return false;
        if (origenXR == null) origenXR = FindAnyObjectByType<XROrigin>();
        if (origenXR == null) return false;

        var mano = manos.rightHand;
        if (!mano.isTracked) return false;

        if (!mano.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose punta)) return false;
        if (!mano.GetJoint(XRHandJointID.IndexProximal).TryGetPose(out Pose baseDedo)) return false;
        if (!mano.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose pulgar)) return false;

        var t = origenXR.transform;
        Vector3 pPunta = t.TransformPoint(punta.position);
        Vector3 pBase = t.TransformPoint(baseDedo.position);
        Vector3 pPulgar = t.TransformPoint(pulgar.position);

        origen = pPunta;
        dir = (pPunta - pBase).normalized;
        pellizco = Vector3.Distance(pPunta, pPulgar) < 0.025f;
        return true;
    }

    bool Impacto(Vector3 origen, Vector3 dir, out Pose pose, out float distancia)
    {
        pose = default;
        distancia = 0f;
        if (rayos.Raycast(new Ray(origen, dir), impactos, TrackableType.Depth) && impactos.Count > 0)
        {
            pose = impactos[0].pose;
            distancia = impactos[0].distance;
            return true;
        }
        return false;
    }

    void CrearMarca()
    {
        // Marca = un "+" de TextMeshPro (la esfera salia magenta: shader no incluido en el build).
        var punto = new GameObject("MarcaSuperficie");
        DontDestroyOnLoad(punto);
        puntoTexto = punto.AddComponent<TextMeshPro>();
        puntoTexto.text = "+";
        puntoTexto.fontSize = 3f;
        puntoTexto.alignment = TextAlignmentOptions.Center;
        puntoTexto.rectTransform.sizeDelta = new Vector2(1f, 1f);
        marca = punto.transform;

        var go = new GameObject("EtiquetaSuperficie");
        DontDestroyOnLoad(go);
        texto = go.AddComponent<TextMeshPro>();
        texto.fontSize = 1.5f;
        texto.alignment = TextAlignmentOptions.Center;
        texto.rectTransform.sizeDelta = new Vector2(3f, 0.8f);
    }
}
