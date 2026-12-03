using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// Cambia la propiedad de la superficie que miras: mira una superficie y haz pulgar arriba
// (con cualquier mano). Cicla Bonsai -> Enredadera -> Roca. Se crea sola al cargar la escena.
public class ControlSuperficies : MonoBehaviour
{
    const float Espera = 0.8f;

    ARRaycastManager rayos;
    readonly List<ARRaycastHit> impactos = new List<ARRaycastHit>();
    float ultimo = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("ControlSuperficies");
        DontDestroyOnLoad(go);
        go.AddComponent<ControlSuperficies>();
    }

    void OnEnable() { GestureRecognizer.GestoCambiado += AlGesto; }
    void OnDisable() { GestureRecognizer.GestoCambiado -= AlGesto; }

    void AlGesto(Gesto g, bool derecha)
    {
        if (g != Gesto.PulgarArriba) return;
        if (Time.time - ultimo < Espera) return;

        var cam = Camera.main;
        if (cam == null) return;
        if (rayos == null) rayos = FindAnyObjectByType<ARRaycastManager>();
        if (rayos == null) return;

        if (!Mirar(cam, out Vector3 punto, out Vector3 n)) return;

        string tipo = PropiedadesSuperficie.TipoSegunNormal(n, punto);
        string id = PropiedadesSuperficie.Id(tipo, n, punto);
        var nueva = PropiedadesSuperficie.Ciclar(id);
        ultimo = Time.time;

        PropiedadesSuperficie.Aviso(punto, id + " -> " + nueva, cam, n);
        Debug.Log("[AR] superficie: " + id + " ahora " + nueva);
    }

    // Superficie que hay justo donde mira la cabeza: punto y normal (tres rayos cercanos).
    bool Mirar(Camera cam, out Vector3 punto, out Vector3 normal)
    {
        punto = Vector3.zero;
        normal = Vector3.up;

        Vector3 origen = cam.transform.position;
        Vector3 dir = cam.transform.forward;
        float[] angulos = { 4f, 8f, 12f };

        foreach (float ang in angulos)
        {
            Vector3 dirDer = Quaternion.AngleAxis(ang, cam.transform.up) * dir;
            Vector3 dirArr = Quaternion.AngleAxis(-ang, cam.transform.right) * dir;

            if (!Tocar(origen, dir, out Vector3 p0)) return false;
            if (!Tocar(origen, dirDer, out Vector3 p1)) continue;
            if (!Tocar(origen, dirArr, out Vector3 p2)) continue;

            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (n.sqrMagnitude < 1e-8f) continue;
            n.Normalize();
            if (Vector3.Dot(n, origen - p0) < 0f) n = -n;
            punto = p0;
            normal = n;
            return true;
        }
        return false;
    }

    bool Tocar(Vector3 origen, Vector3 dir, out Vector3 punto)
    {
        punto = Vector3.zero;
        if (rayos.Raycast(new Ray(origen, dir), impactos, TrackableType.Depth) && impactos.Count > 0)
        {
            punto = impactos[0].pose.position;
            return true;
        }
        return false;
    }
}
