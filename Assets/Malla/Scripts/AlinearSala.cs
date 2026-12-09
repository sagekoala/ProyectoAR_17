using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

// Alinea la sala guardada (JSON con la malla global real de Meta) con la sala real usando el sensor de
// profundidad. En la build instalada la sala guardada aparece algo movida o girada, porque el origen
// de las gafas no es exactamente el de la captura por Link.
// Cada poco lanza rayos desde la cabeza: cada rayo da un punto real (profundidad) y el punto donde
// corta la malla guardada (su collider). Con muchos pares calcula el giro (alrededor del eje vertical)
// y el desplazamiento que mejor los junta, y mueve el rig de la camara (la inversa) poco a poco,
// sin tocar la sala. Repite hasta que encaja.
// Solo actua con salas que no vienen de las gafas (la guardada); con Link no hace nada.
// Se crea sola al cargar la escena.
// Log: [Malla] alineacion
public class AlinearSala : MonoBehaviour
{
    const int RayosLado = 10;            // 10 x 10 rayos por tanda
    const float CadaTanda = 0.15f;
    const float CadaAjuste = 1.0f;
    const int ParesMin = 120;
    const int ParesMax = 600;
    const float DistParMax = 1.5f;       // metros entre el punto real y el de la malla
    const float DistMax = 4.5f;
    const float Amortiguacion = 0.6f;    // fraccion de la correccion que se aplica cada vez

    public static string Estado { get; private set; } = "esperando sala guardada";

    readonly List<Vector3> origen = new List<Vector3>();   // punto en la malla guardada
    readonly List<Vector3> destino = new List<Vector3>();  // punto real (profundidad)
    float proximaTanda, proximoAjuste;
    int ajustes, estables;
    float giroTotal;
    Vector3 movTotal;
    bool lockQuitado;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("AlinearSala");
        DontDestroyOnLoad(go);
        go.AddComponent<AlinearSala>();
    }

    void Update()
    {
        var mruk = MRUK.Instance;
        if (mruk == null || mruk.Rooms == null || mruk.Rooms.Count == 0) return;
        MRUKRoom sala = null;
        try { sala = mruk.GetCurrentRoom() ?? mruk.Rooms[0]; } catch { sala = mruk.Rooms[0]; }
        if (sala == null || sala.IsLocal || sala.GlobalMeshAnchor == null) { Estado = "no hace falta"; return; }

        // El bloqueo de mundo de MRUK se basa en anclas reales; la sala guardada no tiene.
        if (!lockQuitado) { mruk.EnableWorldLock = false; lockQuitado = true; }

        var cam = Camera.main;
        if (cam == null || !RealidadMeta.HayRayos) { Estado = "sin profundidad"; return; }

        if (Time.unscaledTime >= proximaTanda)
        {
            proximaTanda = Time.unscaledTime + CadaTanda;
            Tanda(cam, sala.transform);
        }

        if (Time.unscaledTime >= proximoAjuste && origen.Count >= ParesMin)
        {
            proximoAjuste = Time.unscaledTime + CadaAjuste;
            Ajustar(sala.transform);
        }
        else if (origen.Count < ParesMin)
            Estado = (ajustes == 0 ? "midiendo " : "ajustada, midiendo ") + origen.Count + "/" + ParesMin;
    }

    void Tanda(Camera cam, Transform sala)
    {
        Vector3 o = cam.transform.position;
        for (int i = 0; i < RayosLado; i++)
            for (int j = 0; j < RayosLado; j++)
            {
                float u = Mathf.Lerp(0.1f, 0.9f, i / (float)(RayosLado - 1));
                float v = Mathf.Lerp(0.1f, 0.9f, j / (float)(RayosLado - 1));
                Vector3 dir = cam.ViewportPointToRay(new Vector3(u, v, 0f)).direction;
                if (!RealidadMeta.Rayo(o, dir, out Vector3 real)) continue;
                if ((real - o).magnitude > DistMax) continue;
                if (!Physics.Raycast(o, dir, out RaycastHit h, DistMax + DistParMax)) continue;
                if (!h.collider.transform.IsChildOf(sala)) continue;
                if ((h.point - real).magnitude > DistParMax) continue;
                origen.Add(h.point);
                destino.Add(real);
            }
        if (origen.Count > ParesMax)
        {
            int quitar = origen.Count - ParesMax;
            origen.RemoveRange(0, quitar);
            destino.RemoveRange(0, quitar);
        }
    }

    void Ajustar(Transform sala)
    {
        int n = origen.Count;
        // Quita pares raros: mas alla de 3 veces la mediana de distancia.
        var dist = new List<float>(n);
        for (int i = 0; i < n; i++) dist.Add((destino[i] - origen[i]).magnitude);
        var orden = new List<float>(dist);
        orden.Sort();
        float limite = orden[n / 2] * 3f + 0.05f;

        Vector3 cs = Vector3.zero, cd = Vector3.zero;
        int m = 0;
        for (int i = 0; i < n; i++)
        {
            if (dist[i] > limite) continue;
            cs += origen[i]; cd += destino[i]; m++;
        }
        if (m < ParesMin / 2) { origen.Clear(); destino.Clear(); return; }
        cs /= m; cd /= m;

        // Giro 2D (plano XZ) que mejor lleva origen -> destino (Kabsch 2D).
        float a = 0f, b = 0f;
        for (int i = 0; i < n; i++)
        {
            if (dist[i] > limite) continue;
            float sx = origen[i].x - cs.x, sz = origen[i].z - cs.z;
            float dx = destino[i].x - cd.x, dz = destino[i].z - cd.z;
            a += sx * dx + sz * dz;
            b += sx * dz - sz * dx;
        }
        float giro = -Mathf.Atan2(b, a) * Mathf.Rad2Deg * Amortiguacion;   // grados alrededor de Y
        Vector3 mov = (cd - cs) * Amortiguacion;

        // No se mueve la sala (MRUK no lo permite): se mueve el rig de la camara con la transformacion
        // inversa, como hace el bloqueo de mundo de MRUK. Asi la sala, las manos y las plantas cuadran.
        var rig = Object.FindAnyObjectByType<OVRCameraRig>();
        if (rig == null) { origen.Clear(); destino.Clear(); return; }
        rig.transform.position -= mov;
        rig.transform.RotateAround(cs, Vector3.up, -giro);
        ajustes++;
        giroTotal += giro;
        movTotal += mov;

        // Los pares ya no valen (la sala se ha movido): se mide de nuevo.
        origen.Clear();
        destino.Clear();

        bool pequeno = Mathf.Abs(giro) < 0.3f && mov.magnitude < 0.01f;
        estables = pequeno ? estables + 1 : 0;
        Estado = (estables >= 3 ? "ALINEADA" : "ajustando") + " (ajuste " + ajustes + ", giro total " +
                 giroTotal.ToString("0.0") + " grados, mov " + movTotal.magnitude.ToString("0.00") + " m)";
        Debug.Log("[Malla] alineacion: " + Estado + " | este paso giro " + giro.ToString("0.00") +
                  " mov " + mov.ToString("F3") + " pares " + m);
    }
}
