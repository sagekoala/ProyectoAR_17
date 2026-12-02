using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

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
    Renderer render;
    readonly List<ARRaycastHit> impactos = new List<ARRaycastHit>();
    float proximoLog;
    int intentos;
    int aciertos;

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
        bool hay = rayos.Raycast(new Ray(cam.transform.position, cam.transform.forward), impactos, TrackableType.Depth);
        marca.gameObject.SetActive(hay && impactos.Count > 0);

        if (hay && impactos.Count > 0)
        {
            aciertos++;
            var h = impactos[0];
            Vector3 normal = h.pose.up;
            marca.position = h.pose.position;

            string tipo;
            Color color;
            if (normal.y > 0.7f) { tipo = "Suelo/Mesa"; color = Color.green; }
            else if (normal.y < -0.7f) { tipo = "Techo"; color = Color.white; }
            else { tipo = "Pared"; color = Color.cyan; }

            render.material.color = color;
            texto.color = color;
            texto.text = tipo + " " + h.distance.ToString("0.00") + "m";
            texto.transform.position = h.pose.position + Vector3.up * 0.1f;
            texto.transform.rotation = Quaternion.LookRotation(texto.transform.position - cam.transform.position);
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

    void CrearMarca()
    {
        var esfera = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        esfera.name = "MarcaSuperficie";
        esfera.transform.localScale = Vector3.one * 0.05f;
        Destroy(esfera.GetComponent<Collider>());
        DontDestroyOnLoad(esfera);
        marca = esfera.transform;
        render = esfera.GetComponent<Renderer>();

        var go = new GameObject("EtiquetaSuperficie");
        DontDestroyOnLoad(go);
        texto = go.AddComponent<TextMeshPro>();
        texto.fontSize = 1.5f;
        texto.alignment = TextAlignmentOptions.Center;
        texto.rectTransform.sizeDelta = new Vector2(2f, 0.5f);
    }
}
