using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using UnityEngine.Rendering;

// Malla roja de la sala construida por nosotros con el sensor de profundidad (sin PC y sin la sala
// guardada en las gafas). Cada vez que mueves la cabeza lo suficiente lanza una rejilla de rayos
// contra la profundidad real (RealidadMeta.Rayo), une los impactos vecinos en triangulos y los
// anade a una malla que se dibuja en alambre rojo (Resources/MallaAlambre). Una tabla de celdas
// evita repetir triangulos donde ya hay malla.
// Si las gafas dan su propia malla global (por ejemplo con Link), esta se oculta: ya se ve la de Meta.
// Se crea sola al cargar la escena.
// Log: adb logcat -d Unity:I *:S | Select-String "\[Malla\] profundidad"
public class MallaProfundidad : MonoBehaviour
{
    // Rejilla de rayos por captura (columnas x filas) sobre el campo de vision central.
    const int Columnas = 24;
    const int Filas = 18;
    const float MargenVista = 0.08f;       // fraccion de pantalla que se deja en cada borde
    const float DistMax = 6f;              // metros
    const float MovMin = 0.12f;            // metros de cabeza para una nueva captura
    const float GiroMin = 7f;              // grados de cabeza para una nueva captura
    const float CeldaTam = 0.12f;          // metros: tamano de la celda anti-repeticion
    const int MaxTriangulos = 60000;
    const int TriangulosPorMalla = 20000;  // cada trozo de malla, para no pasar de 65k vertices

    public static int Triangulos { get; private set; }
    public static string Estado { get; private set; } = "esperando profundidad";

    readonly Vector3[] puntos = new Vector3[Columnas * Filas];
    readonly bool[] ok = new bool[Columnas * Filas];
    readonly float[] dist = new float[Columnas * Filas];
    readonly HashSet<long> celdas = new HashSet<long>();

    readonly List<Trozo> trozos = new List<Trozo>();
    Material material;
    Vector3 ultimaPos;
    Quaternion ultimaRot;
    bool hayCaptura;
    bool oculta;
    float proximoLog, proximaComprobacion;
    int capturas, aciertos, intentos;

    class Trozo
    {
        public GameObject go;
        public Mesh mesh;
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Color32> c = new List<Color32>();
        public readonly List<int> t = new List<int>();
        public bool sucio;
        public int Tris => t.Count / 3;
    }

    static readonly Color32 B0 = new Color32(255, 0, 0, 255);
    static readonly Color32 B1 = new Color32(0, 255, 0, 255);
    static readonly Color32 B2 = new Color32(0, 0, 255, 255);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("MallaProfundidad");
        DontDestroyOnLoad(go);
        go.AddComponent<MallaProfundidad>();
    }

    void Start()
    {
        material = Resources.Load<Material>("MallaAlambre");
        if (material == null) Debug.LogError("[Malla] profundidad: falta Resources/MallaAlambre");
    }

    void Update()
    {
        if (material == null) return;

        // Con la malla global de Meta (Link) no hace falta la nuestra.
        if (Time.unscaledTime >= proximaComprobacion)
        {
            proximaComprobacion = Time.unscaledTime + 1f;
            var mruk = MRUK.Instance;
            var sala = mruk != null && mruk.Rooms != null && mruk.Rooms.Count > 0 ? (mruk.GetCurrentRoom() ?? mruk.Rooms[0]) : null;
            bool hayMeta = sala != null && sala.IsLocal && sala.GlobalMeshAnchor != null;
            if (hayMeta != oculta)
            {
                oculta = hayMeta;
                foreach (var tr in trozos) tr.go.SetActive(!oculta);
                Debug.Log("[Malla] profundidad: " + (oculta ? "oculta, las gafas dan su malla global" : "visible"));
            }
        }
        if (oculta) { Estado = "oculta (malla de Meta)"; return; }

        var cam = Camera.main;
        if (cam == null) return;
        if (!RealidadMeta.HayRayos) { Estado = "sin profundidad"; return; }

        var t = cam.transform;
        bool mover = !hayCaptura || Vector3.Distance(t.position, ultimaPos) > MovMin ||
                     Quaternion.Angle(t.rotation, ultimaRot) > GiroMin;
        if (mover && Triangulos < MaxTriangulos)
        {
            Capturar(cam);
            ultimaPos = t.position;
            ultimaRot = t.rotation;
            hayCaptura = true;
        }

        foreach (var tr in trozos)
        {
            if (!tr.sucio) continue;
            tr.sucio = false;
            tr.mesh.SetVertices(tr.v);
            tr.mesh.SetColors(tr.c);
            tr.mesh.SetTriangles(tr.t, 0, true);
        }

        Estado = Triangulos + " triangulos" + (Triangulos >= MaxTriangulos ? " (lleno)" : "");
        if (Time.unscaledTime >= proximoLog)
        {
            proximoLog = Time.unscaledTime + 5f;
            Debug.Log("[Malla] profundidad: " + Triangulos + " triangulos, capturas " + capturas +
                      ", aciertos " + aciertos + "/" + intentos);
        }
    }

    void Capturar(Camera cam)
    {
        capturas++;
        Vector3 origen = cam.transform.position;
        for (int f = 0; f < Filas; f++)
            for (int c = 0; c < Columnas; c++)
            {
                int i = f * Columnas + c;
                float u = Mathf.Lerp(MargenVista, 1f - MargenVista, c / (float)(Columnas - 1));
                float v = Mathf.Lerp(MargenVista, 1f - MargenVista, f / (float)(Filas - 1));
                Vector3 dir = cam.ViewportPointToRay(new Vector3(u, v, 0f)).direction;
                intentos++;
                ok[i] = RealidadMeta.Rayo(origen, dir, out puntos[i]);
                if (ok[i])
                {
                    dist[i] = Vector3.Distance(origen, puntos[i]);
                    if (dist[i] > DistMax || dist[i] < 0.2f) ok[i] = false;
                    else aciertos++;
                }
            }

        // Separacion angular entre rayos vecinos: limita la longitud de arista segun la distancia.
        float paso = Mathf.Deg2Rad * cam.fieldOfView * (1f - 2f * MargenVista) / (Filas - 1);
        for (int f = 0; f < Filas - 1; f++)
            for (int c = 0; c < Columnas - 1; c++)
            {
                int a = f * Columnas + c, b = a + 1, d = a + Columnas, e = d + 1;
                Triangulo(a, d, b, paso);
                Triangulo(b, d, e, paso);
            }
    }

    void Triangulo(int a, int b, int c, float paso)
    {
        if (!ok[a] || !ok[b] || !ok[c]) return;
        float media = (dist[a] + dist[b] + dist[c]) / 3f;
        float aristaMax = Mathf.Max(0.08f, media * paso * 3f);
        Vector3 pa = puntos[a], pb = puntos[b], pc = puntos[c];
        if ((pa - pb).sqrMagnitude > aristaMax * aristaMax ||
            (pb - pc).sqrMagnitude > aristaMax * aristaMax ||
            (pc - pa).sqrMagnitude > aristaMax * aristaMax) return;   // salto de profundidad: no unir

        Vector3 centro = (pa + pb + pc) / 3f;
        long clave = Celda(centro);
        if (!celdas.Add(clave)) return;   // ya hay malla aqui

        var tr = TrozoActual();
        int n = tr.v.Count;
        tr.v.Add(pa); tr.v.Add(pb); tr.v.Add(pc);
        tr.c.Add(B0); tr.c.Add(B1); tr.c.Add(B2);
        tr.t.Add(n); tr.t.Add(n + 1); tr.t.Add(n + 2);
        tr.sucio = true;
        Triangulos++;
    }

    static long Celda(Vector3 p)
    {
        long x = Mathf.FloorToInt(p.x / CeldaTam) + 100000;
        long y = Mathf.FloorToInt(p.y / CeldaTam) + 100000;
        long z = Mathf.FloorToInt(p.z / CeldaTam) + 100000;
        return (x << 40) | (y << 20) | z;
    }

    Trozo TrozoActual()
    {
        if (trozos.Count > 0 && trozos[trozos.Count - 1].Tris < TriangulosPorMalla) return trozos[trozos.Count - 1];
        var tr = new Trozo();
        tr.go = new GameObject("MallaProfundidad_" + trozos.Count);
        tr.go.transform.SetParent(transform, false);
        tr.mesh = new Mesh { name = tr.go.name, indexFormat = IndexFormat.UInt32 };
        tr.mesh.MarkDynamic();
        tr.go.AddComponent<MeshFilter>().sharedMesh = tr.mesh;
        var r = tr.go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        tr.go.SetActive(!oculta);
        trozos.Add(tr);
        return tr;
    }

    // Borra la malla (para volver a escanear).
    public void Borrar()
    {
        foreach (var tr in trozos) Destroy(tr.go);
        trozos.Clear();
        celdas.Clear();
        Triangulos = 0;
        hayCaptura = false;
    }
}
