using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// Vista de depuracion: pone una etiqueta en cada plano y dibuja cada caja detectada.
// Se crea sola al cargar la escena, no hay que ponerla en ningun objeto.
public class SceneDebugView : MonoBehaviour
{
    const float TamanoTexto = 1.5f;
    const float Grosor = 0.01f;

    class VisualCaja
    {
        public GameObject raiz;
        public Transform[] bordes = new Transform[12];
        public Transform etiqueta;
    }

    ARPlaneManager planos;
    ARBoundingBoxManager cajas;
    ARMeshManager malla;

    readonly Dictionary<TrackableId, Transform> etiquetasPlano = new Dictionary<TrackableId, Transform>();
    readonly Dictionary<TrackableId, VisualCaja> visualesCaja = new Dictionary<TrackableId, VisualCaja>();
    readonly HashSet<TrackableId> vistos = new HashSet<TrackableId>();
    readonly List<TrackableId> quitar = new List<TrackableId>();
    float proximoLog;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("SceneDebugView");
        DontDestroyOnLoad(go);
        go.AddComponent<SceneDebugView>();
    }

    void Update()
    {
        if (planos == null) planos = FindAnyObjectByType<ARPlaneManager>();
        if (cajas == null) cajas = FindAnyObjectByType<ARBoundingBoxManager>();
        if (malla == null) malla = FindAnyObjectByType<ARMeshManager>();

        var cam = Camera.main;
        int numPlanos = ActualizarPlanos(cam);
        int numCajas = ActualizarCajas(cam);

        if (Time.unscaledTime >= proximoLog)
        {
            proximoLog = Time.unscaledTime + 3f;
            int numMallas = malla != null ? malla.meshes.Count : 0;
            Debug.Log("[AR] planos=" + numPlanos + " cajas=" + numCajas + " mallas=" + numMallas);
            Debug.Log("[AR] diag: sesion=" + ARSession.state +
                " | planos " + Estado(planos != null, planos != null && planos.enabled, planos != null && planos.subsystem != null, planos != null && planos.subsystem != null && planos.subsystem.running) +
                " | cajas " + Estado(cajas != null, cajas != null && cajas.enabled, cajas != null && cajas.subsystem != null, cajas != null && cajas.subsystem != null && cajas.subsystem.running) +
                " | malla " + Estado(malla != null, malla != null && malla.enabled, malla != null && malla.subsystem != null, malla != null && malla.subsystem != null && malla.subsystem.running));
        }
    }

    static string Estado(bool hayManager, bool activo, bool haySub, bool corriendo)
    {
        if (!hayManager) return "sinManager";
        string sub = !haySub ? "SUBSISTEMA=null" : "subsistema=" + (corriendo ? "corriendo" : "parado");
        return "manager=" + (activo ? "on" : "off") + " " + sub;
    }

    int ActualizarPlanos(Camera cam)
    {
        int n = 0;
        vistos.Clear();

        if (planos != null)
        {
            foreach (var plano in planos.trackables)
            {
                n++;
                var id = plano.trackableId;
                vistos.Add(id);

                if (!etiquetasPlano.TryGetValue(id, out var et) || et == null)
                {
                    et = CrearEtiqueta(plano.transform, ColorPlano(plano.classifications));
                    et.GetComponent<TextMeshPro>().text = plano.classifications.ToString();
                    etiquetasPlano[id] = et;
                }

                et.position = plano.transform.TransformPoint(plano.center);
                MirarACamara(et, cam);
            }
        }

        LimpiarEtiquetas();
        return n;
    }

    int ActualizarCajas(Camera cam)
    {
        int n = 0;
        vistos.Clear();

        if (cajas != null)
        {
            foreach (var caja in cajas.trackables)
            {
                n++;
                var id = caja.trackableId;
                vistos.Add(id);

                if (!visualesCaja.TryGetValue(id, out var v) || v.raiz == null)
                {
                    v = CrearCaja(caja);
                    visualesCaja[id] = v;
                }

                PonerBordes(v, caja.size);
                MirarACamara(v.etiqueta, cam);
            }
        }

        quitar.Clear();
        foreach (var par in visualesCaja)
            if (!vistos.Contains(par.Key) || par.Value.raiz == null) quitar.Add(par.Key);
        foreach (var id in quitar)
        {
            if (visualesCaja[id].raiz != null) Destroy(visualesCaja[id].raiz);
            visualesCaja.Remove(id);
        }

        return n;
    }

    void LimpiarEtiquetas()
    {
        quitar.Clear();
        foreach (var par in etiquetasPlano)
            if (!vistos.Contains(par.Key) || par.Value == null) quitar.Add(par.Key);
        foreach (var id in quitar)
        {
            if (etiquetasPlano[id] != null) Destroy(etiquetasPlano[id].gameObject);
            etiquetasPlano.Remove(id);
        }
    }

    Transform CrearEtiqueta(Transform padre, Color color)
    {
        var go = new GameObject("Etiqueta");
        go.transform.SetParent(padre, false);
        var t = go.AddComponent<TextMeshPro>();
        t.fontSize = TamanoTexto;
        t.alignment = TextAlignmentOptions.Center;
        t.color = color;
        t.rectTransform.sizeDelta = new Vector2(2f, 0.5f);
        return go.transform;
    }

    VisualCaja CrearCaja(ARBoundingBox caja)
    {
        var v = new VisualCaja();
        v.raiz = new GameObject("CajaDebug");
        v.raiz.transform.SetParent(caja.transform, false);

        var color = ColorCaja(caja.classifications);
        for (int i = 0; i < 12; i++)
        {
            var borde = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(borde.GetComponent<Collider>());
            borde.GetComponent<Renderer>().material.color = color;
            borde.transform.SetParent(v.raiz.transform, false);
            v.bordes[i] = borde.transform;
        }

        v.etiqueta = CrearEtiqueta(v.raiz.transform, color);
        v.etiqueta.GetComponent<TextMeshPro>().text = caja.classifications.ToString();
        return v;
    }

    // 12 aristas de la caja: 4 en X, 4 en Y y 4 en Z.
    void PonerBordes(VisualCaja v, Vector3 tam)
    {
        float hx = tam.x * 0.5f, hy = tam.y * 0.5f, hz = tam.z * 0.5f;
        int i = 0;
        for (int a = -1; a <= 1; a += 2)
        {
            for (int b = -1; b <= 1; b += 2)
            {
                Poner(v.bordes[i++], new Vector3(0, a * hy, b * hz), new Vector3(tam.x + Grosor, Grosor, Grosor));
                Poner(v.bordes[i++], new Vector3(a * hx, 0, b * hz), new Vector3(Grosor, tam.y + Grosor, Grosor));
                Poner(v.bordes[i++], new Vector3(a * hx, b * hy, 0), new Vector3(Grosor, Grosor, tam.z + Grosor));
            }
        }
        v.etiqueta.localPosition = new Vector3(0, hy + 0.1f, 0);
    }

    static void Poner(Transform t, Vector3 pos, Vector3 escala)
    {
        t.localPosition = pos;
        t.localScale = escala;
    }

    static void MirarACamara(Transform t, Camera cam)
    {
        if (t == null || cam == null) return;
        t.rotation = Quaternion.LookRotation(t.position - cam.transform.position);
    }

    static Color ColorPlano(PlaneClassifications c)
    {
        if ((c & PlaneClassifications.Floor) != 0) return Color.green;
        if ((c & PlaneClassifications.Ceiling) != 0) return Color.white;
        if ((c & PlaneClassifications.Table) != 0) return Color.yellow;
        if ((c & PlaneClassifications.SeatOfAnyType) != 0) return Color.magenta;
        if ((c & (PlaneClassifications.WallFace | PlaneClassifications.InnerWallFace | PlaneClassifications.InvisibleWallFace)) != 0) return Color.cyan;
        return new Color(1f, 0.5f, 0f);
    }

    static Color ColorCaja(BoundingBoxClassifications c)
    {
        if ((c & BoundingBoxClassifications.Table) != 0) return Color.yellow;
        if ((c & BoundingBoxClassifications.Couch) != 0) return Color.magenta;
        if ((c & BoundingBoxClassifications.Screen) != 0) return Color.cyan;
        if ((c & BoundingBoxClassifications.Chair) != 0) return Color.green;
        return new Color(1f, 0.5f, 0f);
    }
}
