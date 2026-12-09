using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using UnityEngine.Rendering;

// Malla roja de la sala construida por nosotros con el sensor de profundidad (sin PC y sin la sala
// guardada en las gafas).
//  1. Al mover la cabeza lanza una rejilla de rayos contra la profundidad real (RealidadMeta.Rayo).
//  2. Cada impacto se suma a una celda de 10 cm (posicion y normal promediadas). Con muchas
//     lecturas por celda el ruido del sensor se va; las celdas vistas una sola vez no se dibujan.
//  3. Cada poco reconstruye la malla: cada celda se une con sus vecinas en el plano de su superficie
//     (suelo/techo/mesa en XZ, paredes en XY o ZY), lo que da una rejilla regular de triangulos.
//  4. Se dibuja en alambre rojo (Resources/MallaAlambre).
// Si las gafas dan su propia malla global (por ejemplo con Link), esta se oculta.
// Se crea sola al cargar la escena.
// Log: adb logcat -d Unity:I *:S | Select-String "\[Malla\] profundidad"
public class MallaProfundidad : MonoBehaviour
{
    const int Columnas = 32;
    const int Filas = 24;
    const float MargenVista = 0.06f;
    const float DistMax = 4.5f;            // el sensor es mas ruidoso lejos
    const float DistMin = 0.25f;
    const float MovMin = 0.08f;            // metros de cabeza para una nueva captura
    const float GiroMin = 5f;              // grados de cabeza para una nueva captura
    const float Celda = 0.10f;             // tamano de la celda (y de los triangulos)
    const int LecturasMin = 3;             // lecturas para que una celda cuente
    const int PesoMax = 40;                // la media se va actualizando, sin congelarse
    const float CadaReconstruccion = 1.0f;
    const int MaxCeldas = 60000;
    const int TriangulosPorMalla = 20000;

    public static int Triangulos { get; private set; }
    public static string Estado { get; private set; } = "esperando profundidad";

    class Vox
    {
        public Vector3 pos;      // media de posiciones
        public Vector3 normal;   // media de normales
        public int n;
        public int eje;          // 0 = X (pared), 1 = Y (suelo/techo), 2 = Z (pared)
    }

    readonly Dictionary<long, Vox> celdas = new Dictionary<long, Vox>();
    readonly List<GameObject> trozos = new List<GameObject>();
    readonly List<Mesh> mallas = new List<Mesh>();
    readonly List<Vector3> v = new List<Vector3>();
    readonly List<Color32> c = new List<Color32>();
    readonly List<int> t = new List<int>();

    Material material;
    Vector3 ultimaPos;
    Quaternion ultimaRot;
    bool hayCaptura, sucio, oculta;
    float proximaReconstruccion, proximoLog, proximaComprobacion;
    int capturas, aciertos, intentos;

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

        if (Time.unscaledTime >= proximaComprobacion)
        {
            proximaComprobacion = Time.unscaledTime + 1f;
            var mruk = MRUK.Instance;
            var sala = mruk != null && mruk.Rooms != null && mruk.Rooms.Count > 0 ? (mruk.GetCurrentRoom() ?? mruk.Rooms[0]) : null;
            bool hayMeta = sala != null && sala.IsLocal && sala.GlobalMeshAnchor != null;
            if (hayMeta != oculta)
            {
                oculta = hayMeta;
                foreach (var go in trozos) go.SetActive(!oculta);
                Debug.Log("[Malla] profundidad: " + (oculta ? "oculta, las gafas dan su malla global" : "visible"));
            }
        }
        if (oculta) { Estado = "oculta (malla de Meta)"; return; }

        var cam = Camera.main;
        if (cam == null) return;
        if (!RealidadMeta.HayRayos) { Estado = "sin profundidad"; return; }

        var tr = cam.transform;
        if (!hayCaptura || Vector3.Distance(tr.position, ultimaPos) > MovMin || Quaternion.Angle(tr.rotation, ultimaRot) > GiroMin)
        {
            Capturar(cam);
            ultimaPos = tr.position;
            ultimaRot = tr.rotation;
            hayCaptura = true;
        }

        if (sucio && Time.unscaledTime >= proximaReconstruccion)
        {
            proximaReconstruccion = Time.unscaledTime + CadaReconstruccion;
            sucio = false;
            Reconstruir();
        }

        Estado = Triangulos + " triangulos, " + celdas.Count + " celdas";
        if (Time.unscaledTime >= proximoLog)
        {
            proximoLog = Time.unscaledTime + 5f;
            Debug.Log("[Malla] profundidad: " + Estado + ", capturas " + capturas + ", aciertos " + aciertos + "/" + intentos);
        }
    }

    void Capturar(Camera cam)
    {
        capturas++;
        Vector3 origen = cam.transform.position;
        for (int f = 0; f < Filas; f++)
            for (int col = 0; col < Columnas; col++)
            {
                float u = Mathf.Lerp(MargenVista, 1f - MargenVista, col / (float)(Columnas - 1));
                float w = Mathf.Lerp(MargenVista, 1f - MargenVista, f / (float)(Filas - 1));
                Vector3 dir = cam.ViewportPointToRay(new Vector3(u, w, 0f)).direction;
                intentos++;
                if (!RealidadMeta.Rayo(origen, dir, out Vector3 p, out Vector3 n)) continue;
                float d = Vector3.Distance(origen, p);
                if (d > DistMax || d < DistMin) continue;
                if (n.sqrMagnitude < 0.5f) continue;
                aciertos++;
                Sumar(p, n.normalized);
            }
    }

    void Sumar(Vector3 p, Vector3 n)
    {
        long k = Clave(Mathf.FloorToInt(p.x / Celda), Mathf.FloorToInt(p.y / Celda), Mathf.FloorToInt(p.z / Celda));
        if (!celdas.TryGetValue(k, out var vox))
        {
            if (celdas.Count >= MaxCeldas) return;
            vox = new Vox { pos = p, normal = n, n = 1 };
            celdas[k] = vox;
        }
        else
        {
            int peso = Mathf.Min(vox.n, PesoMax);
            vox.pos = (vox.pos * peso + p) / (peso + 1);
            vox.normal = (vox.normal * peso + n) / (peso + 1);
            vox.n++;
        }
        Vector3 a = new Vector3(Mathf.Abs(vox.normal.x), Mathf.Abs(vox.normal.y), Mathf.Abs(vox.normal.z));
        vox.eje = a.y >= a.x && a.y >= a.z ? 1 : (a.x >= a.z ? 0 : 2);
        if (vox.n == LecturasMin || vox.n > LecturasMin) sucio = true;
    }

    static long Clave(int x, int y, int z)
    {
        return ((long)(x + 100000) << 40) | ((long)(y + 100000) << 20) | (long)(z + 100000);
    }

    // Vecina en el plano de la superficie: misma celda desplazada (du, dv) en los dos ejes del plano,
    // admitiendo un escalon de una celda en el eje normal (superficies algo inclinadas).
    Vox Vecina(int x, int y, int z, int eje, int du, int dv)
    {
        for (int s = 0; s <= 2; s++)
        {
            int dn = s == 0 ? 0 : (s == 1 ? 1 : -1);
            int nx = x, ny = y, nz = z;
            if (eje == 1) { nx += du; nz += dv; ny += dn; }
            else if (eje == 0) { nz += du; ny += dv; nx += dn; }
            else { nx += du; ny += dv; nz += dn; }
            if (celdas.TryGetValue(Clave(nx, ny, nz), out var o) && o.n >= LecturasMin && o.eje == eje) return o;
        }
        return null;
    }

    void Reconstruir()
    {
        v.Clear(); c.Clear(); t.Clear();
        int malla = 0;
        Triangulos = 0;
        foreach (var kv in celdas)
        {
            var a = kv.Value;
            if (a.n < LecturasMin) continue;
            long k = kv.Key;
            int x = (int)((k >> 40) & 0xFFFFF) - 100000;
            int y = (int)((k >> 20) & 0xFFFFF) - 100000;
            int z = (int)(k & 0xFFFFF) - 100000;
            var b = Vecina(x, y, z, a.eje, 1, 0);
            var d = Vecina(x, y, z, a.eje, 0, 1);
            var e = Vecina(x, y, z, a.eje, 1, 1);
            if (b != null && e != null) Tri(a.pos, b.pos, e.pos);
            if (e != null && d != null) Tri(a.pos, e.pos, d.pos);
            else if (b != null && d != null && e == null) Tri(a.pos, b.pos, d.pos);

            if (t.Count / 3 >= TriangulosPorMalla) { Volcar(malla++); }
        }
        Volcar(malla++);
        for (int i = malla; i < trozos.Count; i++) trozos[i].SetActive(false);
    }

    void Tri(Vector3 p0, Vector3 p1, Vector3 p2)
    {
        int n = v.Count;
        v.Add(p0); v.Add(p1); v.Add(p2);
        c.Add(B0); c.Add(B1); c.Add(B2);
        t.Add(n); t.Add(n + 1); t.Add(n + 2);
        Triangulos++;
    }

    void Volcar(int indice)
    {
        while (trozos.Count <= indice)
        {
            var go = new GameObject("MallaProfundidad_" + trozos.Count);
            go.transform.SetParent(transform, false);
            var m = new Mesh { name = go.name, indexFormat = IndexFormat.UInt32 };
            m.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            trozos.Add(go);
            mallas.Add(m);
        }
        var mesh = mallas[indice];
        mesh.Clear();
        mesh.SetVertices(v);
        mesh.SetColors(c);
        mesh.SetTriangles(t, 0, true);
        trozos[indice].SetActive(!oculta);
        v.Clear(); c.Clear(); t.Clear();
    }

    // Borra la malla (para volver a escanear).
    public void Borrar()
    {
        celdas.Clear();
        sucio = true;
        hayCaptura = false;
    }
}
