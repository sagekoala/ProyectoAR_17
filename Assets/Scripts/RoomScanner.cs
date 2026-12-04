using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// Escaner de sala propio, sin el modelo de escena de Meta.
// Mientras juegas, lanza rayos contra la profundidad del entorno hacia donde miras y guarda
// los impactos (con su normal) en celdas de 8 cm. Cada segundo ajusta la sala:
//   - suelo y techo (altura)
//   - paredes (un plano por pared: direccion, distancia, extension)
// Y la dibuja como depuracion: planos transparentes + nube de puntos por tipo.
//   Verde = suelo, amarillo = superficie horizontal alta (mesas), magenta = techo, cian = pared.
// Mano izquierda: dorso hacia la cara 0.7 s = mostrar/ocultar. Puno izquierdo 1.2 s = borrar el escaneo.
// Se crea solo al cargar la escena.
public class RoomScanner : MonoBehaviour
{
    public class Pared
    {
        public Vector3 normal;   // horizontal, hacia dentro de la sala
        public Vector3 tangente; // horizontal, a lo largo de la pared
        public float d;          // dot(normal, punto) de cualquier punto de la pared
        public float t0, t1;     // extension a lo largo de la tangente
        public float y0, y1;     // extension vertical
        public int celdas;
        public Vector3 Punto(float t, float y) { return normal * d + tangente * t + Vector3.up * y; }
    }

    public static float SueloY { get; private set; } = float.NaN;
    public static float TechoY { get; private set; } = float.NaN;
    public static readonly List<Pared> Paredes = new List<Pared>();

    struct Celda { public Vector3 pos; public Vector3 normal; public int n; }

    const float Lado = 0.08f;
    const int MaxCeldas = 45000;
    const float DistMin = 0.5f;
    const float DistMax = 8f;
    const float AnguloMuestra = 4f;
    const int MuestrasPorFrame = 2;
    const int MinSuelo = 25;
    const int MinPared = 40;
    const int MaxPuntosNube = 9000;

    static readonly Color[] colorNube =
    {
        new Color(0.2f, 1f, 0.2f),   // 0 suelo
        new Color(1f, 0.9f, 0.1f),   // 1 horizontal alta (mesa)
        new Color(1f, 0.2f, 1f),     // 2 techo
        new Color(0.1f, 0.9f, 1f),   // 3 pared
    };

    readonly Dictionary<Vector3Int, Celda> celdas = new Dictionary<Vector3Int, Celda>();
    readonly List<ARRaycastHit> impactos = new List<ARRaycastHit>();
    ARRaycastManager rayos;
    bool sucio;
    float proximoAjuste;
    bool visible = true;
    float dorsoDesde = -1f;
    float punoDesde = -1f;
    int muestras;

    GameObject raiz;
    Material matBase;
    readonly List<GameObject> planos = new List<GameObject>();
    readonly List<TextMeshPro> etiquetas = new List<TextMeshPro>();
    readonly MeshFilter[] nubeMesh = new MeshFilter[4];
    readonly MeshRenderer[] nubeRend = new MeshRenderer[4];
    TextMeshPro hud;
    string resumen = "";
    string ultimaFirma = "";
    float ultimoLog;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("RoomScanner");
        DontDestroyOnLoad(go);
        go.AddComponent<RoomScanner>();
    }

    // Dorso de la mano izquierda mantenido 0.7 s = mostrar/ocultar (una vez hasta soltar).
    void ComprobarDorso()
    {
        if (GestureRecognizer.Izquierda == Gesto.Dorso)
        {
            if (dorsoDesde < 0f) dorsoDesde = Time.unscaledTime;
            else if (Time.unscaledTime - dorsoDesde > 0.7f)
            {
                visible = !visible;
                if (raiz != null) raiz.SetActive(visible);
                if (visible) sucio = true;
                Debug.Log("[AR] escaner: vista " + (visible ? "visible" : "oculta"));
                dorsoDesde = float.MaxValue;
            }
        }
        else dorsoDesde = -1f;
    }

    void Update()
    {
        // El ARRaycastManager lo crea SurfaceProbe; aqui solo se busca.
        if (rayos == null) rayos = FindAnyObjectByType<ARRaycastManager>();
        var cam = Camera.main;
        if (rayos == null || cam == null || rayos.subsystem == null || !rayos.subsystem.running) return;

        ComprobarDorso();

        // Puno izquierdo mantenido = borrar.
        if (GestureRecognizer.Izquierda == Gesto.Puno)
        {
            if (punoDesde < 0f) punoDesde = Time.unscaledTime;
            else if (Time.unscaledTime - punoDesde > 1.2f)
            {
                Reiniciar();
                punoDesde = float.MaxValue;
            }
        }
        else punoDesde = -1f;

        for (int i = 0; i < MuestrasPorFrame; i++)
        {
            float giro = UnityEngine.Random.Range(-45f, 45f);
            float cabeceo = UnityEngine.Random.Range(-40f, 40f);
            Vector3 dir = cam.transform.rotation * Quaternion.Euler(cabeceo, giro, 0f) * Vector3.forward;
            Muestra(cam.transform.position, dir);
        }

        if (sucio && Time.unscaledTime >= proximoAjuste)
        {
            proximoAjuste = Time.unscaledTime + 1.5f;
            sucio = false;
            Ajustar(cam);
            if (visible) Dibujar();
        }

        ActualizarHud(cam);
        if (visible) EtiquetasHaciaCamara(cam);
    }

    void Reiniciar()
    {
        celdas.Clear();
        Paredes.Clear();
        SueloY = float.NaN;
        TechoY = float.NaN;
        muestras = 0;
        resumen = "";
        sucio = true;
        proximoAjuste = 0f;
        Debug.Log("[AR] escaner: reiniciado");
    }

    // ---------- Muestreo ----------

    bool Rayo(Vector3 origen, Vector3 dir, out Vector3 p, out float dist)
    {
        p = default;
        dist = 0f;
        if (rayos.Raycast(new Ray(origen, dir), impactos, TrackableType.Depth) && impactos.Count > 0)
        {
            p = impactos[0].pose.position;
            dist = impactos[0].distance;
            return true;
        }
        return false;
    }

    void Muestra(Vector3 o, Vector3 dir)
    {
        if (!Rayo(o, dir, out Vector3 p0, out float d0)) return;
        if (d0 < DistMin || d0 > DistMax) return;

        Quaternion q = Quaternion.LookRotation(dir, Vector3.up);
        Vector3 dirR = q * Quaternion.Euler(0f, AnguloMuestra, 0f) * Vector3.forward;
        Vector3 dirU = q * Quaternion.Euler(-AnguloMuestra, 0f, 0f) * Vector3.forward;
        if (!Rayo(o, dirR, out Vector3 p1, out _)) return;
        if (!Rayo(o, dirU, out Vector3 p2, out _)) return;

        // Si los tres puntos estan muy separados hay un borde de profundidad: se descarta.
        float tope = 0.35f * d0;
        if ((p1 - p0).magnitude > tope || (p2 - p0).magnitude > tope) return;

        Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
        if (n.sqrMagnitude < 1e-10f) return;
        n.Normalize();
        if (Vector3.Dot(n, o - p0) < 0f) n = -n;
        if (Vector3.Dot(n, -dir) < 0.2f) return; // demasiado rasante

        var clave = new Vector3Int(Mathf.FloorToInt(p0.x / Lado), Mathf.FloorToInt(p0.y / Lado), Mathf.FloorToInt(p0.z / Lado));
        if (celdas.TryGetValue(clave, out Celda c))
        {
            float w = Mathf.Min(c.n, 20);
            c.pos = (c.pos * w + p0) / (w + 1f);
            Vector3 nn = c.normal * w + n;
            if (nn.sqrMagnitude > 1e-8f) c.normal = nn.normalized;
            c.n++;
            celdas[clave] = c;
        }
        else if (celdas.Count < MaxCeldas)
        {
            celdas[clave] = new Celda { pos = p0, normal = n, n = 1 };
        }
        muestras++;
        sucio = true;
    }

    // ---------- Ajuste de la sala ----------

    static float Percentil(List<float> v, float p)
    {
        if (v.Count == 0) return 0f;
        v.Sort();
        return v[Mathf.Clamp(Mathf.RoundToInt(p * (v.Count - 1)), 0, v.Count - 1)];
    }

    // Busca el grupo de alturas (bins de 5 cm, sumando vecinos) mas bajo o mas alto con suficientes celdas.
    static bool BuscarAltura(List<Celda> lista, bool masBajo, float min, float max, out float altura)
    {
        altura = 0f;
        var hist = new Dictionary<int, int>();
        var suma = new Dictionary<int, float>();
        foreach (var c in lista)
        {
            if (c.pos.y < min || c.pos.y > max) continue;
            int b = Mathf.RoundToInt(c.pos.y / 0.05f);
            hist.TryGetValue(b, out int k);
            hist[b] = k + 1;
            suma.TryGetValue(b, out float s);
            suma[b] = s + c.pos.y;
        }
        int mejor = int.MinValue;
        bool hay = false;
        foreach (var kv in hist)
        {
            int b = kv.Key;
            hist.TryGetValue(b - 1, out int a);
            hist.TryGetValue(b + 1, out int d);
            if (a + kv.Value + d < MinSuelo) continue;
            if (!hay || (masBajo ? b < mejor : b > mejor)) { mejor = b; hay = true; }
        }
        if (!hay) return false;
        float total = 0f;
        int cuenta = 0;
        for (int b = mejor - 1; b <= mejor + 1; b++)
        {
            if (hist.TryGetValue(b, out int k)) { cuenta += k; total += suma[b]; }
        }
        altura = total / Mathf.Max(1, cuenta);
        return true;
    }

    static float DifAngulo(float a, float b)
    {
        float d = Mathf.Abs(a - b) % 360f;
        return d > 180f ? 360f - d : d;
    }

    void Ajustar(Camera cam)
    {
        var arriba = new List<Celda>();
        var abajo = new List<Celda>();
        var verticales = new List<Celda>();
        foreach (var c in celdas.Values)
        {
            if (c.n < 2) continue; // ruido (p. ej. la mano)
            if (c.normal.y > 0.85f) arriba.Add(c);
            else if (c.normal.y < -0.85f) abajo.Add(c);
            else if (Mathf.Abs(c.normal.y) < 0.3f) verticales.Add(c);
        }

        float camY = cam.transform.position.y;
        SueloY = BuscarAltura(arriba, true, -5f, camY - 0.8f, out float s) ? s : float.NaN;
        TechoY = BuscarAltura(abajo, false, camY + 0.3f, 10f, out float t) ? t : float.NaN;

        var nuevas = new List<Pared>();
        AjustarParedes(verticales, nuevas);
        FusionarParalelas(nuevas);
        Reconciliar(nuevas);

        resumen = "Escaneo: " + celdas.Count + " celdas | suelo " + (float.IsNaN(SueloY) ? "?" : SueloY.ToString("0.00")) +
                  " techo " + (float.IsNaN(TechoY) ? "?" : TechoY.ToString("0.00")) + " | paredes " + Paredes.Count;

        // Solo se escribe en el log cuando cambia la sala (o cada 15 s) para no llenarlo.
        string firma = (float.IsNaN(SueloY) ? "?" : SueloY.ToString("0.0")) + "/" + (float.IsNaN(TechoY) ? "?" : TechoY.ToString("0.0"));
        foreach (var p in Paredes)
            firma += "|" + Mathf.RoundToInt(Mathf.Atan2(p.normal.z, p.normal.x) * Mathf.Rad2Deg / 10f) + "," + p.d.ToString("0.0") + "," +
                     Mathf.RoundToInt(p.t0) + "," + Mathf.RoundToInt(p.t1);
        if (firma != ultimaFirma || Time.unscaledTime - ultimoLog > 15f)
        {
            ultimaFirma = firma;
            ultimoLog = Time.unscaledTime;
            Debug.Log("[AR] escaner: " + resumen + " muestras=" + muestras);
            for (int i = 0; i < Paredes.Count; i++)
            {
                var p = Paredes[i];
                Debug.Log("[AR] escaner: pared " + (i + 1) + " n=(" + p.normal.x.ToString("0.00") + "," + p.normal.z.ToString("0.00") + ") d=" +
                          p.d.ToString("0.00") + " t=" + p.t0.ToString("0.0") + ".." + p.t1.ToString("0.0") + " celdas=" + p.celdas);
            }
        }
    }

    // Une paredes casi paralelas y a menos de 35 cm (un hueco o un mueble pegado parte una pared en dos).
    static void FusionarParalelas(List<Pared> lista)
    {
        bool cambio = true;
        while (cambio)
        {
            cambio = false;
            for (int i = 0; i < lista.Count && !cambio; i++)
            {
                for (int j = i + 1; j < lista.Count; j++)
                {
                    var a = lista[i];
                    var b = lista[j];
                    if (Vector3.Angle(a.normal, b.normal) > 12f) continue;
                    if (Mathf.Abs(Vector3.Dot(a.normal, b.Punto(0f, 0f)) - a.d) > 0.35f) continue;
                    if (b.celdas > a.celdas) { var tmp = a; a = b; b = tmp; }
                    var menor = ReferenceEquals(a, lista[i]) ? lista[j] : lista[i];
                    float tb0 = Vector3.Dot(a.tangente, menor.Punto(menor.t0, 0f));
                    float tb1 = Vector3.Dot(a.tangente, menor.Punto(menor.t1, 0f));
                    a.t0 = Mathf.Min(a.t0, Mathf.Min(tb0, tb1));
                    a.t1 = Mathf.Max(a.t1, Mathf.Max(tb0, tb1));
                    a.y0 = Mathf.Min(a.y0, menor.y0);
                    a.y1 = Mathf.Max(a.y1, menor.y1);
                    a.celdas += menor.celdas;
                    lista.Remove(menor);
                    cambio = true;
                    break;
                }
            }
        }
    }

    // Las paredes conservan su numero entre ajustes: cada pared nueva se empareja con la vieja
    // que mira igual y esta en el mismo plano; las que no se emparejan se anaden al final.
    static void Reconciliar(List<Pared> nuevas)
    {
        var usada = new bool[nuevas.Count];
        for (int i = 0; i < Paredes.Count; i++)
        {
            var vieja = Paredes[i];
            int mejor = -1;
            float mejorD = 0.4f;
            for (int j = 0; j < nuevas.Count; j++)
            {
                if (usada[j]) continue;
                if (Vector3.Angle(vieja.normal, nuevas[j].normal) > 15f) continue;
                float dd = Mathf.Abs(Vector3.Dot(vieja.normal, nuevas[j].Punto(0f, 0f)) - vieja.d);
                if (dd < mejorD) { mejorD = dd; mejor = j; }
            }
            if (mejor >= 0) { Paredes[i] = nuevas[mejor]; usada[mejor] = true; }
        }
        for (int j = 0; j < nuevas.Count; j++) if (!usada[j]) Paredes.Add(nuevas[j]);
    }

    void AjustarParedes(List<Celda> verticales, List<Pared> salida)
    {
        int n = verticales.Count;
        if (n < MinPared) return;
        var usado = new bool[n];
        var hist = new float[72];

        for (int iter = 0; iter < 8; iter++)
        {
            Array.Clear(hist, 0, hist.Length);
            for (int i = 0; i < n; i++)
            {
                if (usado[i]) continue;
                float ang = Mathf.Atan2(verticales[i].normal.z, verticales[i].normal.x) * Mathf.Rad2Deg;
                if (ang < 0f) ang += 360f;
                hist[(int)(ang / 5f) % 72]++;
            }
            int mejor = -1;
            float mejorS = 0f;
            for (int b = 0; b < 72; b++)
            {
                float s = 0f;
                for (int k = -2; k <= 2; k++) s += hist[(b + k + 72) % 72];
                if (s > mejorS) { mejorS = s; mejor = b; }
            }
            if (mejor < 0 || mejorS < MinPared) break;
            float ang0 = (mejor + 0.5f) * 5f;

            // Celdas de esa direccion (+-15 grados).
            var grupo = new List<int>();
            Vector3 suma = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                if (usado[i]) continue;
                float ang = Mathf.Atan2(verticales[i].normal.z, verticales[i].normal.x) * Mathf.Rad2Deg;
                if (ang < 0f) ang += 360f;
                if (DifAngulo(ang, ang0) > 15f) continue;
                grupo.Add(i);
                suma += new Vector3(verticales[i].normal.x, 0f, verticales[i].normal.z);
            }
            if (grupo.Count == 0 || suma.sqrMagnitude < 1e-6f) break;
            Vector3 nn = suma.normalized;
            Vector3 tg = new Vector3(nn.z, 0f, -nn.x);

            // Dentro de la direccion, un plano por cada grupo de distancias (bins de 8 cm).
            while (true)
            {
                var hd = new Dictionary<int, int>();
                foreach (int i in grupo)
                {
                    if (usado[i]) continue;
                    float dd = Vector3.Dot(nn, verticales[i].pos);
                    int b = Mathf.RoundToInt(dd / 0.08f);
                    hd.TryGetValue(b, out int k);
                    hd[b] = k + 1;
                }
                int bm = 0;
                int sm = 0;
                foreach (var kv in hd)
                {
                    hd.TryGetValue(kv.Key - 1, out int a);
                    hd.TryGetValue(kv.Key + 1, out int d2);
                    int s = a + kv.Value + d2;
                    if (s > sm) { sm = s; bm = kv.Key; }
                }
                if (sm < MinPared) break;

                float dsum = 0f;
                int dn = 0;
                foreach (int i in grupo)
                {
                    if (usado[i]) continue;
                    int b = Mathf.RoundToInt(Vector3.Dot(nn, verticales[i].pos) / 0.08f);
                    if (Mathf.Abs(b - bm) <= 1) { dsum += Vector3.Dot(nn, verticales[i].pos); dn++; }
                }
                float dc = dsum / Mathf.Max(1, dn);

                var ts = new List<float>();
                var ys = new List<float>();
                var miembros = new List<int>();
                foreach (int i in grupo)
                {
                    if (usado[i]) continue;
                    if (Mathf.Abs(Vector3.Dot(nn, verticales[i].pos) - dc) > 0.15f) continue;
                    miembros.Add(i);
                    ts.Add(Vector3.Dot(tg, verticales[i].pos));
                    ys.Add(verticales[i].pos.y);
                }
                if (miembros.Count < MinPared) { foreach (int i in miembros) usado[i] = true; continue; }
                foreach (int i in miembros) usado[i] = true;

                var p = new Pared
                {
                    normal = nn,
                    tangente = tg,
                    d = dc,
                    t0 = Percentil(ts, 0.03f),
                    t1 = Percentil(ts, 0.97f),
                    y0 = float.IsNaN(SueloY) ? Percentil(ys, 0.03f) : SueloY,
                    y1 = float.IsNaN(TechoY) ? Percentil(ys, 0.97f) : TechoY,
                    celdas = miembros.Count,
                };
                if (p.t1 - p.t0 > 0.3f) salida.Add(p);
            }
            // Lo que quede de esa direccion no forma pared: se descarta para no repetirlo.
            foreach (int i in grupo) usado[i] = true;
        }
    }

    // ---------- Dibujo ----------

    void AsegurarRaiz()
    {
        if (raiz != null) return;
        raiz = new GameObject("RoomScanVista");
        DontDestroyOnLoad(raiz);
        raiz.SetActive(visible);
        matBase = Resources.Load<Material>("RoomMat");
        if (matBase == null) Debug.LogWarning("[AR] escaner: falta Resources/RoomMat");
        for (int i = 0; i < 4; i++)
        {
            var go = new GameObject("Nube" + i);
            go.transform.SetParent(raiz.transform, false);
            nubeMesh[i] = go.AddComponent<MeshFilter>();
            nubeRend[i] = go.AddComponent<MeshRenderer>();
            nubeMesh[i].sharedMesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            nubeRend[i].sharedMaterial = matBase;
            nubeRend[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            nubeRend[i].receiveShadows = false;
            PonerColor(nubeRend[i], colorNube[i], 0.85f);
        }
    }

    static void PonerColor(Renderer r, Color c, float alfa)
    {
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor("_BaseColor", new Color(c.r, c.g, c.b, alfa));
        mpb.SetColor("_Color", new Color(c.r, c.g, c.b, alfa));
        mpb.SetColor("_EmissionColor", c * 0.8f);
        r.SetPropertyBlock(mpb);
    }

    void PlanoQuad(int idx, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
    {
        while (planos.Count <= idx)
        {
            var go = new GameObject("Plano" + planos.Count);
            go.transform.SetParent(raiz.transform, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mf.sharedMesh = new Mesh();
            mr.sharedMaterial = matBase;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            planos.Add(go);
        }
        var obj = planos[idx];
        obj.SetActive(true);
        var mesh = obj.GetComponent<MeshFilter>().sharedMesh;
        mesh.Clear();
        mesh.vertices = new[] { a, b, c, d };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        PonerColor(obj.GetComponent<MeshRenderer>(), color, 0.22f);
    }

    TextMeshPro Etiqueta(int idx)
    {
        while (etiquetas.Count <= idx)
        {
            var go = new GameObject("EtiquetaEscaner" + etiquetas.Count);
            go.transform.SetParent(raiz.transform, false);
            var t = go.AddComponent<TextMeshPro>();
            t.fontSize = 1.2f;
            t.alignment = TextAlignmentOptions.Center;
            t.rectTransform.sizeDelta = new Vector2(3f, 0.6f);
            t.color = Color.white;
            etiquetas.Add(t);
        }
        etiquetas[idx].gameObject.SetActive(true);
        return etiquetas[idx];
    }

    void Dibujar()
    {
        AsegurarRaiz();
        if (matBase == null) return;

        int plano = 0;
        int etiqueta = 0;

        // Paredes.
        for (int i = 0; i < Paredes.Count; i++)
        {
            var p = Paredes[i];
            PlanoQuad(plano++, p.Punto(p.t0, p.y0), p.Punto(p.t1, p.y0), p.Punto(p.t1, p.y1), p.Punto(p.t0, p.y1), colorNube[3]);
            var et = Etiqueta(etiqueta++);
            et.text = "Pared " + (i + 1) + "  " + (p.t1 - p.t0).ToString("0.0") + " m";
            et.transform.position = p.Punto((p.t0 + p.t1) * 0.5f, (p.y0 + p.y1) * 0.5f) + p.normal * 0.05f;
        }

        // Suelo y techo: rectangulo alineado con la pared mas grande.
        Vector3 eje = Vector3.right;
        Vector3 ejeB = Vector3.forward;
        if (Paredes.Count > 0)
        {
            int g = 0;
            for (int i = 1; i < Paredes.Count; i++) if (Paredes[i].celdas > Paredes[g].celdas) g = i;
            eje = Paredes[g].tangente;
            ejeB = Paredes[g].normal;
        }
        RectanguloHorizontal(ref plano, ref etiqueta, SueloY, true, eje, ejeB, colorNube[0], "Suelo");
        RectanguloHorizontal(ref plano, ref etiqueta, TechoY, false, eje, ejeB, colorNube[2], "Techo");

        for (int i = plano; i < planos.Count; i++) planos[i].SetActive(false);
        for (int i = etiqueta; i < etiquetas.Count; i++) etiquetas[i].gameObject.SetActive(false);

        DibujarNube();
    }

    void RectanguloHorizontal(ref int plano, ref int etiqueta, float y, bool suelo, Vector3 eje, Vector3 ejeB, Color color, string nombre)
    {
        if (float.IsNaN(y)) return;
        var us = new List<float>();
        var vs = new List<float>();
        foreach (var c in celdas.Values)
        {
            if (c.n < 2) continue;
            if (Mathf.Abs(c.pos.y - y) > 0.12f) continue;
            if (suelo ? c.normal.y < 0.85f : c.normal.y > -0.85f) continue;
            us.Add(Vector3.Dot(eje, c.pos));
            vs.Add(Vector3.Dot(ejeB, c.pos));
        }
        if (us.Count < MinSuelo) return;
        float u0 = Percentil(us, 0.03f), u1 = Percentil(us, 0.97f);
        float v0 = Percentil(vs, 0.03f), v1 = Percentil(vs, 0.97f);
        Vector3 Punto(float u, float v) { return eje * u + ejeB * v + Vector3.up * y; }
        PlanoQuad(plano++, Punto(u0, v0), Punto(u1, v0), Punto(u1, v1), Punto(u0, v1), color);
        var et = Etiqueta(etiqueta++);
        et.text = nombre + "  y=" + y.ToString("0.00");
        et.transform.position = Punto((u0 + u1) * 0.5f, (v0 + v1) * 0.5f) + Vector3.up * (suelo ? 0.1f : -0.1f);
    }

    void DibujarNube()
    {
        var listas = new List<Celda>[4];
        for (int i = 0; i < 4; i++) listas[i] = new List<Celda>();
        foreach (var c in celdas.Values)
        {
            if (c.n < 2) continue;
            if (c.normal.y > 0.85f)
                listas[!float.IsNaN(SueloY) && c.pos.y < SueloY + 0.15f ? 0 : 1].Add(c);
            else if (c.normal.y < -0.85f) listas[2].Add(c);
            else if (Mathf.Abs(c.normal.y) < 0.3f) listas[3].Add(c);
        }

        for (int k = 0; k < 4; k++)
        {
            var l = listas[k];
            int paso = Mathf.Max(1, Mathf.CeilToInt(l.Count / (float)(MaxPuntosNube / 4)));
            int cuenta = (l.Count + paso - 1) / paso;
            var vert = new Vector3[cuenta * 4];
            var tri = new int[cuenta * 6];
            int q = 0;
            for (int i = 0; i < l.Count; i += paso, q++)
            {
                Vector3 n = l[i].normal;
                Vector3 r = Vector3.Cross(Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up, n).normalized * 0.025f;
                Vector3 u = Vector3.Cross(n, r).normalized * 0.025f;
                Vector3 c = l[i].pos + n * 0.01f;
                int v = q * 4;
                vert[v] = c - r - u;
                vert[v + 1] = c + r - u;
                vert[v + 2] = c + r + u;
                vert[v + 3] = c - r + u;
                int t = q * 6;
                tri[t] = v; tri[t + 1] = v + 1; tri[t + 2] = v + 2;
                tri[t + 3] = v; tri[t + 4] = v + 2; tri[t + 5] = v + 3;
            }
            var mesh = nubeMesh[k].sharedMesh;
            mesh.Clear();
            mesh.vertices = vert;
            mesh.triangles = tri;
            mesh.RecalculateBounds();
        }
    }

    void EtiquetasHaciaCamara(Camera cam)
    {
        for (int i = 0; i < etiquetas.Count; i++)
        {
            if (!etiquetas[i].gameObject.activeSelf) continue;
            var tr = etiquetas[i].transform;
            tr.rotation = Quaternion.LookRotation(tr.position - cam.transform.position);
            float d = Vector3.Distance(cam.transform.position, tr.position);
            tr.localScale = Vector3.one * 0.25f * Mathf.Max(1f, d / 1.5f);
        }
    }

    void ActualizarHud(Camera cam)
    {
        if (hud == null)
        {
            var go = new GameObject("EscanerHUD");
            hud = go.AddComponent<TextMeshPro>();
            hud.fontSize = 0.3f;
            hud.alignment = TextAlignmentOptions.Left;
            hud.rectTransform.sizeDelta = new Vector2(1.2f, 0.3f);
        }
        if (hud.transform.parent != cam.transform)
        {
            hud.transform.SetParent(cam.transform, false);
            hud.transform.localPosition = new Vector3(-0.1f, -0.28f, 0.7f);
            hud.transform.localRotation = Quaternion.identity;
        }
        hud.text = resumen == "" ? "Escaneo: mira alrededor" : resumen;
    }
}
