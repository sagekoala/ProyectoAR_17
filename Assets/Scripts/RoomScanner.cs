using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Hands;
using Unity.XR.CoreUtils;

// Escaner de sala propio, sin el modelo de escena de Meta.
// Mientras juegas, lanza rayos contra la profundidad del entorno hacia donde miras y guarda
// los impactos (con su normal) en celdas de 8 cm. Cada segundo ajusta la sala:
//   - suelo y techo (altura)
//   - paredes (un plano por pared: direccion, distancia, extension)
// Y la dibuja como depuracion: planos transparentes + nube de puntos por tipo.
//   Verde = suelo, amarillo = superficie horizontal alta (mesas), magenta = techo, cian = pared medida, naranja = pared estimada.
// Mano izquierda: dorso hacia la cara 0.7 s = mostrar/ocultar. Pellizco izquierdo 1 s tocando una pared = colocarla ahi. Puno izquierdo 1.2 s = borrar el escaneo.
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
        public bool colocada;    // pared colocada a mano con la mano izquierda
        public bool estimada;    // pared que no se pudo medir (p. ej. cristal): se deduce de la sala
        public Vector3 Punto(float t, float y) { return normal * d + tangente * t + Vector3.up * y; }
    }

    public static float SueloY { get; private set; } = float.NaN;
    public static float TechoY { get; private set; } = float.NaN;
    public static readonly List<Pared> Paredes = new List<Pared>();      // paredes medidas (planos sueltos)
    public static readonly List<Pared> ParedesSala = new List<Pared>();  // las 4 paredes de la sala completa
    public static bool SalaValida { get; private set; }
    static Vector3 salaA = Vector3.zero;   // eje fijo de la sala (normal de la primera pared grande)
    static Vector3 salaB;
    static float salaALo, salaAHi, salaBLo, salaBHi;
    // Paredes colocadas a mano: 0 = alfa min, 1 = beta min, 2 = alfa max, 3 = beta max (NaN = sin colocar).
    static readonly float[] manual = { float.NaN, float.NaN, float.NaN, float.NaN };

    struct Celda { public Vector3 pos; public Vector3 normal; public int n; }
    static List<Celda> ultimasVerticales = new List<Celda>();

    [Serializable]
    class Guardado
    {
        public float ax, az, aLo, aHi, bLo, bHi, suelo, techo;
        public float[] manual = new float[4]; // 1e9 = sin colocar a mano
        public int estimadas;                  // bits 0..3: pared estimada
    }
    const float SinManual = 1e9f;
    static bool salaCargada;                   // sala cargada del disco: no se recalcula hasta reiniciar
    static float proxGuardado;
    static string ultimoGuardado = "";
    static float guardadoSuelo = float.NaN, guardadoTecho = float.NaN;
    static string RutaGuardado { get { return System.IO.Path.Combine(Application.persistentDataPath, "sala.json"); } }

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
    bool visible = false; // la sala se calcula siempre, pero no se dibuja hasta pedirlo (dorso izquierdo o menu)
    float dorsoDesde = -1f;
    float pelliscoDesde = -1f;
    XRHandSubsystem manos;
    XROrigin origenXR;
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

    void Awake() { CargarSala(); }

    // Para el menu de mano: mostrar u ocultar la vista de la sala.
    public bool VistaVisible { get { return visible; } }
    public void AlternarVista()
    {
        visible = !visible;
        if (raiz != null) raiz.SetActive(visible);
        if (visible) sucio = true;
        Debug.Log("[AR] escaner: vista " + (visible ? "visible" : "oculta") + " (menu)");
    }


    // Guarda la sala (ejes, 4 limites, suelo, techo, paredes colocadas a mano) para no tener que volver a escanear.
    static void GuardarSala()
    {
        if (SalaFija) return;
        if (!SalaValida || float.IsNaN(SueloY) && float.IsNaN(guardadoSuelo)) return;
        var g = new Guardado
        {
            ax = salaA.x, az = salaA.z, aLo = salaALo, aHi = salaAHi, bLo = salaBLo, bHi = salaBHi,
            suelo = float.IsNaN(SueloY) ? guardadoSuelo : SueloY,
            techo = float.IsNaN(TechoY) ? guardadoTecho : TechoY,
        };
        for (int i = 0; i < 4; i++)
        {
            g.manual[i] = float.IsNaN(manual[i]) ? SinManual : manual[i];
            if (i < ParedesSala.Count && ParedesSala[i].estimada) g.estimadas |= 1 << i;
        }
        string firma = string.Format("{0:0.00}|{1:0.00}|{2:0.00}|{3:0.00}|{4:0.00}|{5:0.00}|{6:0.00}|{7:0.00}|{8}",
            g.ax, g.az, g.aLo, g.aHi, g.bLo, g.bHi, g.suelo, g.techo, g.estimadas);
        for (int i = 0; i < 4; i++) firma += "|" + g.manual[i].ToString("0.00");
        if (firma == ultimoGuardado || Time.unscaledTime < proxGuardado) return;
        try
        {
            System.IO.File.WriteAllText(RutaGuardado, JsonUtility.ToJson(g));
            ultimoGuardado = firma;
            proxGuardado = Time.unscaledTime + 5f;
            Debug.Log("[AR] escaner: sala guardada (" + (g.aHi - g.aLo).ToString("0.0") + " x " + (g.bHi - g.bLo).ToString("0.0") + " m)");
        }
        catch (Exception e) { Debug.Log("[AR] escaner: no se pudo guardar la sala: " + e.Message); }
    }

    // true: al reiniciar (puno 1.2 s) y cuando no hay sala guardada se usa la sala predefinida
    // (Resources/SalaPredefinida.json). false: se empieza a escanear desde cero.
    // true: la sala predefinida manda siempre: se carga al arrancar, no se guarda ni se corrige con el escaneo.
    const bool SalaFija = true;
    const bool UsarSalaPredefinida = true; // prueba en la sala del examen: empezar sin sala cargada

    static void CargarSala()
    {
        string json = null;
        string origen = "disco";
        if (SalaFija)
        {
            json = TextoPredefinida();
            if (json != null) { AplicarGuardado(json, "predefinida fija"); return; }
        }
        try { if (System.IO.File.Exists(RutaGuardado)) json = System.IO.File.ReadAllText(RutaGuardado); }
        catch (Exception e) { Debug.Log("[AR] escaner: no se pudo leer la sala guardada: " + e.Message); }
        if (json == null && UsarSalaPredefinida) { json = TextoPredefinida(); origen = "predefinida"; }
        if (json != null) AplicarGuardado(json, origen);
    }

    static string TextoPredefinida()
    {
        var ta = Resources.Load<TextAsset>("SalaPredefinida");
        return ta != null ? ta.text : null;
    }

    static void AplicarGuardado(string json, string origen)
    {
        try
        {
            var g = JsonUtility.FromJson<Guardado>(json);
            if (g == null || g.manual == null || g.manual.Length != 4) return;
            salaA = new Vector3(g.ax, 0f, g.az).normalized;
            if (salaA == Vector3.zero) return;
            salaB = new Vector3(salaA.z, 0f, -salaA.x);
            salaALo = g.aLo; salaAHi = g.aHi; salaBLo = g.bLo; salaBHi = g.bHi;
            guardadoSuelo = g.suelo; guardadoTecho = g.techo;
            SueloY = g.suelo; TechoY = g.techo;
            for (int i = 0; i < 4; i++) manual[i] = g.manual[i] >= SinManual * 0.5f ? float.NaN : g.manual[i];
            cargadasEstimadas = g.estimadas;
            salaCargada = true;
            Debug.Log("[AR] escaner: sala cargada (" + origen + ") " + (g.aHi - g.aLo).ToString("0.0") + " x " + (g.bHi - g.bLo).ToString("0.0") + " m");
        }
        catch (Exception e) { Debug.Log("[AR] escaner: no se pudo cargar la sala: " + e.Message); salaCargada = false; }
    }
    static int cargadasEstimadas;

    // Si una semilla choca contra (o cerca de, o por detras de) una pared de la sala, la coloca justo en el plano
    // de esa pared. Arregla las plantas "en el aire": el cristal no se mide y la profundidad lejana tiene ruido.
    // Detras o delante (hasta 1.5 m) de una pared estimada o colocada a mano tambien se corrige; en una medida manda la profundidad.
    public static bool AjustarAParedSala(Vector3 cabeza, ref Vector3 punto, ref Vector3 normal)
    {
        if (!SalaValida) return false;
        Vector3 v = punto - cabeza;
        float dProf = v.magnitude;
        if (dProf < 0.5f) return false;
        Vector3 dir = v / dProf;

        Pared mejor = null;
        float mejorT = float.MaxValue;
        foreach (var w in ParedesSala)
        {
            float den = Vector3.Dot(w.normal, dir);
            if (den > -0.05f) continue; // el rayo no va hacia esta pared
            float t = (w.d - Vector3.Dot(w.normal, cabeza)) / den;
            if (t < 0.3f) continue;
            Vector3 p = cabeza + dir * t;
            float tg = Vector3.Dot(w.tangente, p);
            if (tg < w.t0 - 0.3f || tg > w.t1 + 0.3f) continue;
            if (p.y < w.y0 - 0.3f || p.y > w.y1 + 0.3f) continue;
            if (t < mejorT) { mejorT = t; mejor = w; }
        }
        if (mejor == null) return false;

        bool pareceTecho = normal.y > 0.7f || normal.y < -0.5f; // una mesa delante de la pared no se mueve a la pared
        bool sinMedir = mejor.estimada || mejor.colocada; // pared que el sensor no ve bien (cristal) o colocada a mano
        bool cerca = !pareceTecho && Mathf.Abs(dProf - mejorT) < 0.4f;
        bool detras = sinMedir && dProf > mejorT + 0.4f;
        // Delante: el sensor da puntos falsos a medio camino delante del cristal. Hasta 1.5 m antes de esa pared se corrigen.
        bool delante = sinMedir && !pareceTecho && dProf < mejorT - 0.4f && dProf > mejorT - 1.5f;
        if (!cerca && !detras && !delante) return false;

        Debug.Log("[AR] semilla: ajustada a pared " + (ParedesSala.IndexOf(mejor) + 1) + " (" + (cerca ? "cerca" : detras ? "detras" : "delante") +
                  ") dProf=" + dProf.ToString("0.00") + " dPared=" + mejorT.ToString("0.00") + (mejor.colocada ? " a mano" : mejor.estimada ? " estimada" : " medida"));
        punto = cabeza + dir * mejorT;
        normal = mejor.normal;
        return true;
    }

    // La sala guardada es un punto de partida: el escaneo en vivo la corrige pared a pared.
    // Una pared grande medida cerca de un limite guardado (a menos de 0.8 m) mueve ese limite.
    // Solo se descarta todo si la orientacion no coincide o si varias paredes grandes no encajan con ningun limite.
    // Fraccion de celdas de pared vistas que encajan con alguna de las 4 paredes de la sala guardada.
    // Con pocas celdas devuelve 1 (todavia no se puede juzgar).
    static float EncajeConLoVisto()
    {
        int n = 0, ok = 0;
        foreach (var c in ultimasVerticales)
        {
            if (c.n < 3) continue;
            n++;
            float al = Vector3.Dot(salaA, c.pos), be = Vector3.Dot(salaB, c.pos);
            float da = Vector3.Dot(salaA, c.normal), db = Vector3.Dot(salaB, c.normal);
            bool enA = al > salaALo - 0.5f && al < salaAHi + 0.5f;
            bool enB = be > salaBLo - 0.5f && be < salaBHi + 0.5f;
            bool encaja =
                (enB && Mathf.Abs(al - salaALo) < 0.3f && da > 0.8f) || (enB && Mathf.Abs(al - salaAHi) < 0.3f && da < -0.8f) ||
                (enA && Mathf.Abs(be - salaBLo) < 0.3f && db > 0.8f) || (enA && Mathf.Abs(be - salaBHi) < 0.3f && db < -0.8f);
            if (encaja) ok++;
        }
        return n < 300 ? 1f : (float)ok / n;
    }

    static bool AjustarGuardadoConEscaneo()
    {
        float encaje = EncajeConLoVisto();
        if (encaje < 0.3f)
        {
            Debug.Log("[AR] escaner: la sala guardada solo encaja con el " + (encaje * 100f).ToString("0") + "% de lo que se ve");
            return true;
        }
        int lejos = 0;
        var celdasMejor = new int[4];
        var posMejor = new float[4];
        foreach (var w in Paredes)
        {
            if (w.celdas < 400) continue;
            float da = Mathf.Abs(Vector3.Dot(w.normal, salaA));
            float db = Mathf.Abs(Vector3.Dot(w.normal, salaB));
            if (da < 0.95f && db < 0.95f) return true; // otra orientacion: es otra sala
            bool enA = da > db;
            float pos = Vector3.Dot(enA ? salaA : salaB, w.Punto((w.t0 + w.t1) * 0.5f, 0f));
            float lo = enA ? salaALo : salaBLo, hi = enA ? salaAHi : salaBHi;
            float dLo = Mathf.Abs(pos - lo), dHi = Mathf.Abs(pos - hi);
            int idx = dLo <= dHi ? (enA ? 0 : 1) : (enA ? 2 : 3);
            float dist = Mathf.Min(dLo, dHi);
            if (dist > 0.8f) { lejos++; continue; }
            if (dist > 0.15f && w.celdas > celdasMejor[idx]) { celdasMejor[idx] = w.celdas; posMejor[idx] = pos; }
        }
        if (lejos >= 2) return true;
        for (int i = 0; i < 4; i++)
        {
            if (celdasMejor[i] == 0 || !float.IsNaN(manual[i])) continue; // lo colocado a mano no se toca
            if (i == 0) salaALo = posMejor[i];
            else if (i == 1) salaBLo = posMejor[i];
            else if (i == 2) salaAHi = posMejor[i];
            else salaBHi = posMejor[i];
            Debug.Log("[AR] escaner: limite " + (i + 1) + " de la sala guardada ajustado a " + posMejor[i].ToString("0.00"));
        }
        return false;
    }

    static void BorrarGuardado()
    {
        try { if (System.IO.File.Exists(RutaGuardado)) System.IO.File.Delete(RutaGuardado); } catch (Exception) { }
        ultimoGuardado = "";
        guardadoSuelo = float.NaN; guardadoTecho = float.NaN;
        salaCargada = false;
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
        ComprobarPellizco(cam);
        ComprobarEsquinas(cam);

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

    // Pellizco izquierdo mantenido 1 s con la mano tocando una pared = esa pared pasa por ese punto.
    // Sirve para las paredes que el sensor no puede medir (cristal).
    // Alineacion por dos esquinas: mano izquierda abierta (palma hacia la cara) 1.5 s con la punta del indice tocando
    // una esquina vertical entre dos paredes (a cualquier altura); luego la otra esquina de esa misma pared.
    // Coloca la sala predefinida (medidas ya conocidas) en esas dos esquinas, sin escanear.
    float palmaDesde = -1f;
    int esquinasFijadas;
    Vector3 esquina1, cabeza1;
    float esquinaTiempo;
    string mensajeCal = "";
    float mensajeHasta;

    void Mensaje(string t)
    {
        mensajeCal = t;
        mensajeHasta = Time.unscaledTime + 6f;
        Debug.Log("[AR] escaner: " + t);
    }

    bool PuntaIndiceIzquierda(out Vector3 punto)
    {
        punto = Vector3.zero;
        if (manos == null)
        {
            var lista = new List<XRHandSubsystem>();
            SubsystemManager.GetSubsystems(lista);
            if (lista.Count > 0) manos = lista[0];
        }
        if (manos == null || !manos.running) return false;
        if (origenXR == null) origenXR = FindAnyObjectByType<XROrigin>();
        if (origenXR == null) return false;
        var mano = manos.leftHand;
        if (!mano.isTracked) return false;
        if (!mano.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose indice)) return false;
        punto = origenXR.transform.TransformPoint(indice.position);
        return true;
    }

    // Medidas de la sala predefinida: largo (la mayor), ancho, alto y altura del suelo.
    static bool MedidasPredefinidas(out float largo, out float ancho, out float alto, out float suelo)
    {
        largo = ancho = alto = suelo = 0f;
        var json = TextoPredefinida();
        if (json == null) return false;
        var g = JsonUtility.FromJson<Guardado>(json);
        if (g == null) return false;
        float a = g.aHi - g.aLo, b = g.bHi - g.bLo;
        largo = Mathf.Max(a, b);
        ancho = Mathf.Min(a, b);
        suelo = g.suelo;
        alto = g.techo - g.suelo;
        return largo > 1f && ancho > 1f;
    }

    void ComprobarEsquinas(Camera cam)
    {
        if (esquinasFijadas == 1 && Time.unscaledTime - esquinaTiempo > 25f)
        {
            esquinasFijadas = 0;
            Mensaje("Esquinas: cancelado (pasaron 25 s)");
        }
        if (GestureRecognizer.Izquierda != Gesto.Palma) { palmaDesde = -1f; return; }
        if (palmaDesde < 0f) { palmaDesde = Time.unscaledTime; return; }
        if (palmaDesde == float.MaxValue || Time.unscaledTime - palmaDesde < 1.5f) return;
        palmaDesde = float.MaxValue;
        if (!PuntaIndiceIzquierda(out Vector3 p)) return;

        if (esquinasFijadas == 0)
        {
            esquina1 = p;
            cabeza1 = cam.transform.position;
            esquinaTiempo = Time.unscaledTime;
            esquinasFijadas = 1;
            Mensaje("Esquina 1 fijada. Ahora otra esquina de la misma pared");
            PropiedadesSuperficie.Aviso(p, "Esquina 1", cam, -cam.transform.forward);
            return;
        }

        Vector3 cabeza = (cabeza1 + cam.transform.position) * 0.5f;
        if (AlinearSala(esquina1, p, cabeza)) esquinasFijadas = 0;
        else esquinaTiempo = Time.unscaledTime; // la segunda esquina no valio: se puede repetir sin volver a fijar la primera
        PropiedadesSuperficie.Aviso(p, "Esquina 2", cam, -cam.transform.forward);
    }

    bool AlinearSala(Vector3 c1, Vector3 c2, Vector3 cabeza)
    {
        if (!MedidasPredefinidas(out float largo, out float ancho, out float alto, out float suelo))
        {
            Mensaje("Esquinas: no hay medidas de la sala predefinida");
            return false;
        }
        Vector3 d = c2 - c1;
        d.y = 0f;
        float len = d.magnitude;
        if (len < 1f)
        {
            Mensaje("Esquinas: muy juntas (" + len.ToString("0.0") + " m), prueba otra esquina");
            return false;
        }

        // La distancia entre las dos esquinas dice si es la pared larga o la corta.
        float lenA = Mathf.Abs(len - largo) <= Mathf.Abs(len - ancho) ? largo : ancho;
        float lenB = lenA == largo ? ancho : largo;
        Vector3 a = d / len;
        Vector3 b = new Vector3(a.z, 0f, -a.x);
        Vector3 haciaCabeza = new Vector3(cabeza.x - c1.x, 0f, cabeza.z - c1.z);
        float lado = Vector3.Dot(b, haciaCabeza) >= 0f ? 1f : -1f; // la sala queda del lado donde estas
        Vector3 centro = c1 + a * (lenA * 0.5f) + b * (lado * lenB * 0.5f);
        float ca = Vector3.Dot(a, centro), cb = Vector3.Dot(b, centro);

        salaA = a;
        salaB = b;
        salaALo = ca - lenA * 0.5f; salaAHi = ca + lenA * 0.5f;
        salaBLo = cb - lenB * 0.5f; salaBHi = cb + lenB * 0.5f;
        for (int i = 0; i < 4; i++) manual[i] = float.NaN;
        cargadasEstimadas = 0;
        guardadoSuelo = suelo; guardadoTecho = suelo + alto;
        SueloY = suelo; TechoY = suelo + alto;
        salaCargada = true;
        ultimoGuardado = "";
        proxGuardado = 0f;
        sucio = true;
        proximoAjuste = 0f;
        Mensaje("Sala colocada: " + lenA.ToString("0.0") + " x " + lenB.ToString("0.0") + " m (esquinas a " + len.ToString("0.0") + " m)");
        return true;
    }

    void ComprobarPellizco(Camera cam)
    {
        if (GestureRecognizer.Izquierda != Gesto.Pellizco) { pelliscoDesde = -1f; return; }
        if (pelliscoDesde < 0f) { pelliscoDesde = Time.unscaledTime; return; }
        if (pelliscoDesde == float.MaxValue || Time.unscaledTime - pelliscoDesde < 1f) return;
        pelliscoDesde = float.MaxValue;
        if (!SalaValida || !PuntoMano(out Vector3 p)) return;

        float al = Vector3.Dot(salaA, p);
        float be = Vector3.Dot(salaB, p);
        float[] dist = { Mathf.Abs(al - salaALo), Mathf.Abs(be - salaBLo), Mathf.Abs(al - salaAHi), Mathf.Abs(be - salaBHi) };
        int mejor = 0;
        for (int i = 1; i < 4; i++) if (dist[i] < dist[mejor]) mejor = i;
        if (dist[mejor] > 2f) return;

        manual[mejor] = mejor % 2 == 0 ? al : be;
        sucio = true;
        proximoAjuste = 0f;
        Debug.Log("[AR] escaner: pared " + (mejor + 1) + " colocada a mano en " + manual[mejor].ToString("0.00"));
        PropiedadesSuperficie.Aviso(p, "Pared " + (mejor + 1) + " colocada aqui", cam, ParedesSala.Count > mejor ? ParedesSala[mejor].normal : Vector3.up);
    }

    // Punto medio entre pulgar e indice de la mano izquierda.
    bool PuntoMano(out Vector3 punto)
    {
        punto = Vector3.zero;
        if (manos == null)
        {
            var lista = new List<XRHandSubsystem>();
            SubsystemManager.GetSubsystems(lista);
            if (lista.Count > 0) manos = lista[0];
        }
        if (manos == null || !manos.running) return false;
        if (origenXR == null) origenXR = FindAnyObjectByType<XROrigin>();
        if (origenXR == null) return false;
        var mano = manos.leftHand;
        if (!mano.isTracked) return false;
        if (!mano.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose indice)) return false;
        if (!mano.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose pulgar)) return false;
        punto = origenXR.transform.TransformPoint((indice.position + pulgar.position) * 0.5f);
        return true;
    }

    void Reiniciar()
    {
        celdas.Clear();
        Paredes.Clear();
        ParedesSala.Clear();
        SalaValida = false;
        salaA = Vector3.zero;
        BorrarGuardado();
        for (int i = 0; i < 4; i++) manual[i] = float.NaN;
        SueloY = float.NaN;
        TechoY = float.NaN;
        muestras = 0;
        resumen = "";
        sucio = true;
        proximoAjuste = 0f;
        if (UsarSalaPredefinida) { var pre = TextoPredefinida(); if (pre != null) AplicarGuardado(pre, "predefinida (reinicio)"); }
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
        if (!salaCargada)
        {
            SueloY = BuscarAltura(arriba, true, -5f, camY - 0.8f, out float s) ? s : float.NaN;
            TechoY = BuscarAltura(abajo, false, camY + 0.3f, 10f, out float t) ? t : float.NaN;
        }

        var nuevas = new List<Pared>();
        ultimasVerticales = verticales;
        AjustarParedes(verticales, nuevas);
        FusionarParalelas(nuevas);
        Reconciliar(nuevas);
        ConstruirSala();

        resumen = "Escaneo: " + celdas.Count + " celdas | suelo " + (float.IsNaN(SueloY) ? "?" : SueloY.ToString("0.00")) +
                  " techo " + (float.IsNaN(TechoY) ? "?" : TechoY.ToString("0.00")) + " | paredes " + Paredes.Count;
        if (SalaValida)
        {
            int est = 0;
            foreach (var w in ParedesSala) if (w.estimada) est++;
            resumen += "\nSala " + (salaAHi - salaALo).ToString("0.0") + " x " + (salaBHi - salaBLo).ToString("0.0") + " m" +
                       (est > 0 ? " (" + est + " pared estimada)" : "");
        }

        // Solo se escribe en el log cuando cambia la sala (o cada 15 s) para no llenarlo.
        string firma = (float.IsNaN(SueloY) ? "?" : SueloY.ToString("0.0")) + "/" + (float.IsNaN(TechoY) ? "?" : TechoY.ToString("0.0"));
        if (SalaValida) firma += "|sala" + (salaAHi - salaALo).ToString("0.0") + "x" + (salaBHi - salaBLo).ToString("0.0");
        foreach (var p in Paredes)
            firma += "|" + Mathf.RoundToInt(Mathf.Atan2(p.normal.z, p.normal.x) * Mathf.Rad2Deg / 10f) + "," + p.d.ToString("0.0") + "," +
                     Mathf.RoundToInt(p.t0) + "," + Mathf.RoundToInt(p.t1);
        if (firma != ultimaFirma || Time.unscaledTime - ultimoLog > 15f)
        {
            ultimaFirma = firma;
            ultimoLog = Time.unscaledTime;
            Debug.Log("[AR] escaner: " + resumen + " muestras=" + muestras);
            if (SalaValida)
            {
                for (int i = 0; i < ParedesSala.Count; i++)
                    Debug.Log("[AR] escaner: sala pared " + (i + 1) + (ParedesSala[i].estimada ? " (estimada)" : " (medida)") + " d=" +
                              ParedesSala[i].d.ToString("0.00") + " t=" + ParedesSala[i].t0.ToString("0.0") + ".." + ParedesSala[i].t1.ToString("0.0"));
            }
            for (int i = 0; i < Paredes.Count; i++)
            {
                var p = Paredes[i];
                Debug.Log("[AR] escaner: pared " + (i + 1) + " n=(" + p.normal.x.ToString("0.00") + "," + p.normal.z.ToString("0.00") + ") d=" +
                          p.d.ToString("0.00") + " t=" + p.t0.ToString("0.0") + ".." + p.t1.ToString("0.0") + " celdas=" + p.celdas);
            }
        }
    }

    // Ajusta los ejes de la sala a la orientacion dominante de TODAS las celdas verticales
    // (media circular con periodo de 90 grados, ponderada por muestras). Asi la sala no queda girada
    // por una primera pared mal medida. Conserva el mismo eje A (no cambia la numeracion).
    void RefinarEjes()
    {
        for (int i = 0; i < 4; i++) if (!float.IsNaN(manual[i])) return; // con paredes a mano, los ejes ya no se mueven
        double sc = 0, ss = 0, peso = 0;
        foreach (var c in ultimasVerticales)
        {
            float h = Mathf.Sqrt(c.normal.x * c.normal.x + c.normal.z * c.normal.z);
            if (h < 0.5f) continue;
            float ang = Mathf.Atan2(c.normal.z, c.normal.x);
            sc += c.n * Math.Cos(4.0 * ang);
            ss += c.n * Math.Sin(4.0 * ang);
            peso += c.n;
        }
        if (peso < 50) return;
        double m = Math.Atan2(ss, sc) / 4.0; // orientacion dominante, modulo 90 grados
        if (Math.Sqrt(sc * sc + ss * ss) / peso < 0.3) return; // sin orientacion clara
        Vector3 mejor = salaA;
        float mejorDot = -2f;
        for (int k = 0; k < 4; k++)
        {
            double ang = m + k * Math.PI * 0.5;
            Vector3 cand = new Vector3((float)Math.Cos(ang), 0f, (float)Math.Sin(ang));
            float d = Vector3.Dot(cand, salaA);
            if (d > mejorDot) { mejorDot = d; mejor = cand; }
        }
        if (mejorDot < 0.5f) return; // no saltar a otro eje
        salaA = mejor.normalized;
        salaB = new Vector3(salaA.z, 0f, -salaA.x);
    }

    // Convierte los planos medidos en una sala rectangular completa de 4 paredes.
    // Los ejes se fijan con la primera pared grande y no cambian (los numeros de pared se mantienen).
    // Si una pared no se ha podido medir (cristal, puerta), se estima en el extremo de las paredes perpendiculares.
    void ConstruirSala()
    {
        SalaValida = false;
        ParedesSala.Clear();
        if (salaCargada)
        {
            if (SalaFija || !AjustarGuardadoConEscaneo()) { ConstruirDesdeGuardado(); return; }
            // Otra sala (o el origen del visor cambio): se descarta lo guardado y se usa el escaneo en vivo.
            salaCargada = false;
            salaA = Vector3.zero;
            for (int i = 0; i < 4; i++) manual[i] = float.NaN;
            guardadoSuelo = float.NaN; guardadoTecho = float.NaN;
            ultimoGuardado = "";
            Debug.Log("[AR] escaner: sala guardada descartada, no coincide con lo que se ve");
        }
        if (Paredes.Count < 2) return;

        if (salaA == Vector3.zero)
        {
            int g = 0;
            for (int i = 1; i < Paredes.Count; i++) if (Paredes[i].celdas > Paredes[g].celdas) g = i;
            Vector3 a0 = Paredes[g].normal;
            bool hayPerpendicular = false;
            foreach (var w in Paredes) if (Mathf.Abs(Vector3.Dot(w.normal, a0)) < 0.3f) hayPerpendicular = true;
            if (!hayPerpendicular) return;
            salaA = a0;
            salaB = new Vector3(a0.z, 0f, -a0.x);
        }
        RefinarEjes();
        Vector3 a = salaA;
        Vector3 b = salaB;

        // Extremos de las paredes de cada tipo (para estimar las que faltan y descartar lo que queda fuera de la sala).
        var extA = new List<float>(); // alfa de los extremos de paredes con normal +-b
        var extB = new List<float>(); // beta de los extremos de paredes con normal +-a
        foreach (var w in Paredes)
        {
            Vector3 p0 = w.Punto(w.t0, 0f);
            Vector3 p1 = w.Punto(w.t1, 0f);
            if (Mathf.Abs(Vector3.Dot(w.normal, a)) > 0.85f) { extB.Add(Vector3.Dot(b, p0)); extB.Add(Vector3.Dot(b, p1)); }
            else if (Mathf.Abs(Vector3.Dot(w.normal, b)) > 0.85f) { extA.Add(Vector3.Dot(a, p0)); extA.Add(Vector3.Dot(a, p1)); }
        }

        Pared aMinW = null, aMaxW = null, bMinW = null, bMaxW = null;
        const float Margen = 1.2f;
        foreach (var w in Paredes)
        {
            Vector3 pm = w.Punto((w.t0 + w.t1) * 0.5f, 0f);
            float da = Vector3.Dot(w.normal, a);
            float db = Vector3.Dot(w.normal, b);
            // Una pared grande y bien medida es de la sala aunque las paredes perpendiculares se hayan medido a medias.
            bool grande = w.celdas >= 300 && (w.t1 - w.t0) >= 4f;
            if (Mathf.Abs(da) > 0.85f)
            {
                float al = Vector3.Dot(a, pm);
                if (!grande && extA.Count > 0 && (al < Min(extA) - Margen || al > Max(extA) + Margen)) continue; // fuera de la sala (p. ej. pasillo visto a traves del cristal)
                if (da > 0) { if (aMinW == null || w.celdas > aMinW.celdas) aMinW = w; }
                else { if (aMaxW == null || w.celdas > aMaxW.celdas) aMaxW = w; }
            }
            else if (Mathf.Abs(db) > 0.85f)
            {
                float be = Vector3.Dot(b, pm);
                if (!grande && extB.Count > 0 && (be < Min(extB) - Margen || be > Max(extB) + Margen)) continue;
                if (db > 0) { if (bMinW == null || w.celdas > bMinW.celdas) bMinW = w; }
                else { if (bMaxW == null || w.celdas > bMaxW.celdas) bMaxW = w; }
            }
        }

        bool eAMin = aMinW == null, eAMax = aMaxW == null, eBMin = bMinW == null, eBMax = bMaxW == null;
        if ((eAMin || eAMax) && extA.Count == 0) return;
        if ((eBMin || eBMax) && extB.Count == 0) return;

        float aLo = eAMin ? Min(extA) - 0.05f : Vector3.Dot(a, aMinW.Punto((aMinW.t0 + aMinW.t1) * 0.5f, 0f));
        float aHi = eAMax ? Max(extA) + 0.05f : Vector3.Dot(a, aMaxW.Punto((aMaxW.t0 + aMaxW.t1) * 0.5f, 0f));
        float bLo = eBMin ? Min(extB) - 0.05f : Vector3.Dot(b, bMinW.Punto((bMinW.t0 + bMinW.t1) * 0.5f, 0f));
        float bHi = eBMax ? Max(extB) + 0.05f : Vector3.Dot(b, bMaxW.Punto((bMaxW.t0 + bMaxW.t1) * 0.5f, 0f));
        if (!float.IsNaN(manual[0])) aLo = manual[0];
        if (!float.IsNaN(manual[1])) bLo = manual[1];
        if (!float.IsNaN(manual[2])) aHi = manual[2];
        if (!float.IsNaN(manual[3])) bHi = manual[3];
        if (aHi - aLo < 1f || bHi - bLo < 1f) return;

        float y0 = SueloY, y1 = TechoY;
        if (float.IsNaN(y0) || float.IsNaN(y1))
        {
            float mn = float.MaxValue, mx = float.MinValue;
            foreach (var w in Paredes) { mn = Mathf.Min(mn, w.y0); mx = Mathf.Max(mx, w.y1); }
            if (float.IsNaN(y0)) y0 = mn;
            if (float.IsNaN(y1)) y1 = mx;
        }

        salaALo = aLo; salaAHi = aHi; salaBLo = bLo; salaBHi = bHi;

        AnadirParedesSala(a, b, aLo, aHi, bLo, bHi, y0, y1,
            new[] { eAMin, eBMin, eAMax, eBMax },
            new[] { aMinW != null ? aMinW.celdas : 0, bMinW != null ? bMinW.celdas : 0, aMaxW != null ? aMaxW.celdas : 0, bMaxW != null ? bMaxW.celdas : 0 });
        SalaValida = true;
        GuardarSala();
    }

    void AnadirParedesSala(Vector3 a, Vector3 b, float aLo, float aHi, float bLo, float bHi, float y0, float y1, bool[] sinMedir, int[] cel)
    {
        ParedesSala.Add(new Pared { normal = a, tangente = b, d = aLo, t0 = bLo, t1 = bHi, y0 = y0, y1 = y1, estimada = sinMedir[0] && float.IsNaN(manual[0]), colocada = !float.IsNaN(manual[0]), celdas = cel[0] });
        ParedesSala.Add(new Pared { normal = b, tangente = -a, d = bLo, t0 = -aHi, t1 = -aLo, y0 = y0, y1 = y1, estimada = sinMedir[1] && float.IsNaN(manual[1]), colocada = !float.IsNaN(manual[1]), celdas = cel[1] });
        ParedesSala.Add(new Pared { normal = -a, tangente = -b, d = -aHi, t0 = -bHi, t1 = -bLo, y0 = y0, y1 = y1, estimada = sinMedir[2] && float.IsNaN(manual[2]), colocada = !float.IsNaN(manual[2]), celdas = cel[2] });
        ParedesSala.Add(new Pared { normal = -b, tangente = a, d = -bHi, t0 = aLo, t1 = aHi, y0 = y0, y1 = y1, estimada = sinMedir[3] && float.IsNaN(manual[3]), colocada = !float.IsNaN(manual[3]), celdas = cel[3] });
    }

    // Sala cargada del disco: se usan los limites guardados (mas lo que se coloque a mano despues).
    void ConstruirDesdeGuardado()
    {
        if (!float.IsNaN(manual[0])) salaALo = manual[0];
        if (!float.IsNaN(manual[1])) salaBLo = manual[1];
        if (!float.IsNaN(manual[2])) salaAHi = manual[2];
        if (!float.IsNaN(manual[3])) salaBHi = manual[3];
        float y0 = float.IsNaN(SueloY) ? guardadoSuelo : SueloY;
        float y1 = float.IsNaN(TechoY) ? guardadoTecho : TechoY;
        var est = new bool[4];
        for (int i = 0; i < 4; i++) est[i] = (cargadasEstimadas & (1 << i)) != 0;
        AnadirParedesSala(salaA, salaB, salaALo, salaAHi, salaBLo, salaBHi, y0, y1, est, new int[4]);
        SalaValida = true;
        GuardarSala();
    }

    static float Min(List<float> l) { float m = float.MaxValue; foreach (float v in l) if (v < m) m = v; return m; }
    static float Max(List<float> l) { float m = float.MinValue; foreach (float v in l) if (v > m) m = v; return m; }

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

        // Paredes: las 4 de la sala si esta completa; si no, los planos medidos.
        var lista = SalaValida ? ParedesSala : Paredes;
        for (int i = 0; i < lista.Count; i++)
        {
            var p = lista[i];
            PlanoQuad(plano++, p.Punto(p.t0, p.y0), p.Punto(p.t1, p.y0), p.Punto(p.t1, p.y1), p.Punto(p.t0, p.y1),
                      p.colocada ? new Color(1f, 1f, 1f) : p.estimada ? new Color(1f, 0.6f, 0.1f) : colorNube[3]);
            var et = Etiqueta(etiqueta++);
            et.text = "Pared " + (i + 1) + (p.colocada ? " (manual)" : p.estimada ? " (estimada)" : "") + "  " + (p.t1 - p.t0).ToString("0.0") + " m";
            et.transform.position = p.Punto((p.t0 + p.t1) * 0.5f, (p.y0 + p.y1) * 0.5f) + p.normal * 0.05f;
        }

        if (SalaValida)
        {
            // Suelo y techo ocupan toda la sala.
            Vector3 a = salaA, b = salaB;
            Vector3 P(float al, float be, float y) { return a * al + b * be + Vector3.up * y; }
            if (!float.IsNaN(SueloY))
            {
                PlanoQuad(plano++, P(salaALo, salaBLo, SueloY), P(salaAHi, salaBLo, SueloY), P(salaAHi, salaBHi, SueloY), P(salaALo, salaBHi, SueloY), colorNube[0]);
                var et = Etiqueta(etiqueta++);
                et.text = "Suelo  y=" + SueloY.ToString("0.00");
                et.transform.position = P((salaALo + salaAHi) * 0.5f, (salaBLo + salaBHi) * 0.5f, SueloY + 0.1f);
            }
            if (!float.IsNaN(TechoY))
            {
                PlanoQuad(plano++, P(salaALo, salaBLo, TechoY), P(salaAHi, salaBLo, TechoY), P(salaAHi, salaBHi, TechoY), P(salaALo, salaBHi, TechoY), colorNube[2]);
                var et = Etiqueta(etiqueta++);
                et.text = "Techo  y=" + TechoY.ToString("0.00");
                et.transform.position = P((salaALo + salaAHi) * 0.5f, (salaBLo + salaBHi) * 0.5f, TechoY - 0.1f);
            }
        }
        else
        {
            // Sin sala completa: rectangulo alineado con la pared mas grande, segun los puntos medidos.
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
        }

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
                Vector3 r = Vector3.Cross(Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up, n).normalized * 0.035f;
                Vector3 u = Vector3.Cross(n, r).normalized * 0.035f;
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
        hud.text = (Time.unscaledTime < mensajeHasta ? mensajeCal + "\n" : "") + (resumen == "" ? "Escaneo: mira alrededor" : resumen);
    }
}
