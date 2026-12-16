using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Tutorial guiado la primera vez que se juega: un panel delante de ti explica un gesto cada vez y
// pasa solo al siguiente cuando el juego ve que lo has hecho (con un "Bien hecho" en verde):
//   1. Abrir el menu (MenuRadial.Abierto)      4. Podar (Podadora.PlantaPodada)
//   2. Plantar una semilla (Sed.PlantaNacida)  5. Mover una planta (Manipulador.PlantaMovida)
//   3. Regar (Sed.PlantaRegada)                6. Resumen de la partida (se cierra solo)
// Mientras dura, las plantas no se secan (Sed.Pausada) y la partida no empieza a contar
// (Partida). Al acabar o saltarlo se guarda en PlayerPrefs y no vuelve a salir; desde
// Ajustes > Tutorial se salta o se repite (repetirlo empieza una partida nueva).
// El panel sigue a la cabeza "con pereza" (GeometriaPanel): se queda quieto hasta que giras la
// cabeza o te alejas, y mirar las manos no lo mueve. Avance en SecuenciaTutorial.
// Se crea solo al cargar la escena. Log: [AR] tutorial
public class Tutorial : MonoBehaviour
{
    const string ClaveHecho = "ProyectoAR.TutorialHecho";
    const float Celebracion = 1.2f;         // s con "Bien hecho" antes del paso siguiente
    const float DuracionResumen = 8f;       // s que se ve el ultimo paso
    const float Distancia = 1.1f;           // m delante de la cabeza
    const float Altura = -0.05f;            // m respecto a los ojos
    const float AnguloSeguir = 25f;         // grados que puede quedarse de lado antes de seguirte
    const float MargenDistancia = 0.5f;     // m que te puedes acercar o alejar antes de que te siga
    const float SuavizadoSeguir = 0.35f;    // s
    const float Ancho = 0.5f;
    const float Alto = 0.22f;

    static readonly Color Fondo = new Color(0.05f, 0.06f, 0.07f, 0.85f);
    static readonly Color Verde = new Color(0.42f, 0.86f, 0.48f, 1f);
    static readonly Color TextoClaro = new Color(0.96f, 0.97f, 0.95f, 1f);
    static readonly Color TextoTenue = new Color(0.75f, 0.78f, 0.76f, 0.85f);
    static readonly Color PuntoPendiente = new Color(1f, 1f, 1f, 0.25f);

    class Paso
    {
        public readonly string titulo;
        public readonly string texto;
        public readonly Func<bool> hecho;

        public Paso(string titulo, string texto, Func<bool> hecho)
        {
            this.titulo = titulo;
            this.texto = texto;
            this.hecho = hecho;
        }
    }

    public static bool Activo { get; private set; }
    static Tutorial instancia;

    Paso[] pasos;
    SecuenciaTutorial secuencia;
    // Lo que ha pasado desde que empezo el paso actual.
    bool abrioMenu, nacio, rego, podo, movio;
    bool menuAbiertoAntes;

    Transform panel;
    bool panelColocado, siguiendo;
    Mesh malla;
    TextMeshPro titulo, cuerpo, pie;
    readonly List<Vector3> v = new List<Vector3>();
    readonly List<Color> c = new List<Color>();
    readonly List<Vector2> uv = new List<Vector2>();
    readonly List<Vector2> uv2 = new List<Vector2>();
    readonly List<int> t = new List<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Tutorial");
        DontDestroyOnLoad(go);
        instancia = go.AddComponent<Tutorial>();
    }

    // Desde Ajustes > Tutorial: si esta en marcha lo salta; si no, lo repite con una partida nueva.
    public static void CambiarDesdeMenu()
    {
        if (instancia == null) return;
        if (Activo) instancia.Terminar("saltado");
        else instancia.Empezar(true);
    }

    void OnEnable()
    {
        Sed.PlantaNacida += AlNacer;
        Sed.PlantaRegada += AlRegar;
        Podadora.PlantaPodada += AlPodar;
        Manipulador.PlantaMovida += AlMover;
    }

    void OnDisable()
    {
        Sed.PlantaNacida -= AlNacer;
        Sed.PlantaRegada -= AlRegar;
        Podadora.PlantaPodada -= AlPodar;
        Manipulador.PlantaMovida -= AlMover;
    }

    void AlNacer() => nacio = true;
    void AlRegar() => rego = true;
    void AlPodar() => podo = true;
    void AlMover() => movio = true;

    void Start()
    {
        pasos = new[]
        {
            new Paso("Abre el menu",
                "Mira la palma de tu mano IZQUIERDA, abierta. Encima aparece una rueda con las acciones.",
                () => abrioMenu),
            new Paso("Planta una semilla",
                "Cierra el menu pellizcando en el centro (o elige Semillas). Pellizca con la derecha para coger una semilla, " +
                "lanzala hacia una mesa o una pared y separa los dedos.",
                () => nacio),
            new Paso("Riega",
                "En el menu elige Regar. Abre la mano con la palma hacia la planta (el dorso mira a tu cara).",
                () => rego),
            new Paso("Poda",
                "En el menu elige Podar. Estira el indice y el corazon como unas tijeras y acercalos a la planta.",
                () => podo),
            new Paso("Mueve una planta",
                "En el menu elige Mover. Apunta a una planta, pellizca con la derecha y llevala a otra superficie. " +
                "Gira la muneca para rotarla; pellizca tambien con la izquierda para escalarla.",
                () => movio),
            new Paso("A jugar",
                "Las plantas se secan si no las riegas: si se secan 3, se acaba la partida. " +
                "En Plantas > eliges que sembrar y en Ajustes > la dificultad.",
                () => Time.time - secuencia.InicioPaso >= DuracionResumen),
        };

        CrearPanel();
        if (PlayerPrefs.GetInt(ClaveHecho, 0) == 0) Empezar(false);
        else Debug.Log("[AR] tutorial: ya hecho (Ajustes > Tutorial para repetirlo)");
    }

    void Empezar(bool partidaNueva)
    {
        if (partidaNueva) Partida.NuevaPartida(); // quita la pausa de la sed: se vuelve a poner aqui
        secuencia = new SecuenciaTutorial(pasos.Length, Celebracion, Time.time);
        Activo = true;
        Sed.Pausada = true;
        Olvidar();
        menuAbiertoAntes = false; // repetido desde Ajustes, el menu ya esta abierto: el paso 1 cuenta como hecho
        panelColocado = false;
        Debug.Log("[AR] tutorial: empieza, paso 1 " + pasos[0].titulo);
    }

    void Terminar(string motivo)
    {
        secuencia.Saltar();
        Activo = false;
        Sed.Pausada = false;
        PlayerPrefs.SetInt(ClaveHecho, 1);
        PlayerPrefs.Save();
        panel.gameObject.SetActive(false);
        Debug.Log("[AR] tutorial: fin (" + motivo + ")");
    }

    void Olvidar()
    {
        abrioMenu = nacio = rego = podo = movio = false;
    }

    void Update()
    {
        bool menu = MenuRadial.Abierto;
        if (menu && !menuAbiertoAntes) abrioMenu = true;
        menuAbiertoAntes = menu;
        if (!Activo) return;

        bool celebrabaAntes = secuencia.Celebrando;
        if (secuencia.Actualizar(Time.time, pasos[secuencia.Paso].hecho()))
        {
            Olvidar();
            if (secuencia.Terminada)
            {
                Sonidos.Sonar(Sonido.Fanfarria);
                Terminar("completado");
                return;
            }
            Debug.Log("[AR] tutorial: paso " + (secuencia.Paso + 1) + " " + pasos[secuencia.Paso].titulo);
        }
        else if (secuencia.Celebrando && !celebrabaAntes) Sonidos.Sonar(Sonido.PasoTutorial);

        var cam = Camera.main;
        if (cam == null)
        {
            panel.gameObject.SetActive(false);
            return;
        }
        panel.gameObject.SetActive(true);
        Colocar(cam.transform);
        Pintar();
    }

    // ---------- panel ----------

    void CrearPanel()
    {
        panel = new GameObject("Panel").transform;
        panel.SetParent(transform, false);

        var mat = Resources.Load<Material>("MenuRadial");
        if (mat == null) Debug.LogError("[AR] tutorial: falta Resources/MenuRadial, el panel no tendra fondo");
        var fondo = new GameObject("Fondo");
        fondo.transform.SetParent(panel, false);
        malla = new Mesh { name = "Tutorial" };
        malla.MarkDynamic();
        fondo.AddComponent<MeshFilter>().sharedMesh = malla;
        var mr = fondo.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.sharedMaterial = mat;
        mr.enabled = mat != null;

        titulo = Texto(new Vector2(0f, 0.052f), new Vector2(Ancho - 0.04f, 0.045f), 0.4f, 0.2f, Letra.Titulo);
        cuerpo = Texto(new Vector2(0f, -0.022f), new Vector2(Ancho - 0.04f, 0.1f), 0.24f, 0.12f, Letra.Texto);
        pie = Texto(new Vector2(0f, -0.088f), new Vector2(Ancho - 0.04f, 0.025f), 0.15f, 0.08f, Letra.Texto);
        pie.color = TextoTenue;

        panel.gameObject.SetActive(false);
    }

    TextMeshPro Texto(Vector2 pos, Vector2 tam, float max, float min, Letra letra)
    {
        var tx = new GameObject("Texto").AddComponent<TextMeshPro>();
        tx.transform.SetParent(panel, false);
        tx.transform.localPosition = new Vector3(pos.x, pos.y, -0.002f);
        tx.rectTransform.sizeDelta = tam;
        tx.enableAutoSizing = true;
        tx.fontSizeMax = max;
        tx.fontSizeMin = min;
        tx.alignment = TextAlignmentOptions.Center;
        Letras.Aplicar(tx, letra);
        tx.color = TextoClaro;
        return tx;
    }

    // Seguimiento perezoso: el panel solo se mueve si se queda de lado o lejos, y entonces se
    // desliza hasta delante de ti.
    void Colocar(Transform cabeza)
    {
        Vector3 objetivo = GeometriaPanel.Delante(cabeza.position, cabeza.forward, cabeza.up, Distancia, Altura);
        if (!panelColocado)
        {
            panel.position = objetivo;
            panelColocado = true;
            siguiendo = false;
        }
        else
        {
            if (GeometriaPanel.DebeSeguir(cabeza.position, cabeza.forward, cabeza.up, panel.position,
                                          AnguloSeguir, Distancia, MargenDistancia))
                siguiendo = true;
            if (siguiendo)
            {
                float k = 1f - Mathf.Exp(-Time.deltaTime / SuavizadoSeguir);
                panel.position = Vector3.Lerp(panel.position, objetivo, k);
                if ((panel.position - objetivo).sqrMagnitude < 0.02f * 0.02f) siguiendo = false;
            }
        }
        // De cara a ti y derecho (sin inclinarse con la cabeza).
        panel.rotation = Quaternion.LookRotation(panel.position - cabeza.position, Vector3.up);
    }

    void Pintar()
    {
        int i = secuencia.Paso;
        var paso = pasos[i];
        bool ultimo = i == pasos.Length - 1;
        bool bien = secuencia.Celebrando && !ultimo;

        titulo.text = bien ? "Bien hecho" : paso.titulo;
        titulo.color = bien || ultimo ? Verde : TextoClaro;
        cuerpo.text = paso.texto;
        pie.text = ultimo
            ? "Repetir el tutorial: Ajustes > Tutorial"
            : "Paso " + (i + 1) + " de " + (pasos.Length - 1) + "   -   Mano: " + Seleccion.Descripcion +
              "   -   Saltar: Ajustes > Tutorial";

        v.Clear(); c.Clear(); uv.Clear(); uv2.Clear(); t.Clear();
        // Fondo con borde claro (el shader lo dibuja con uv de 0 a 1 en cada eje).
        Rect(Vector2.zero, new Vector2(Ancho, Alto), Fondo, true);
        // Un punto por paso (sin el resumen): hechos en verde, el actual en blanco.
        int n = pasos.Length - 1;
        const float anchoPunto = 0.03f, separacion = 0.04f;
        for (int k = 0; k < n; k++)
        {
            Color col = k < i || (k == i && bien) ? Verde : k == i ? TextoClaro : PuntoPendiente;
            float x = (k - (n - 1) * 0.5f) * separacion;
            Rect(new Vector2(x, Alto * 0.5f - 0.018f), new Vector2(anchoPunto, 0.007f), col, false);
        }

        malla.Clear();
        malla.SetVertices(v);
        malla.SetColors(c);
        malla.SetUVs(0, uv);
        malla.SetUVs(1, uv2);
        malla.SetTriangles(t, 0);
        malla.RecalculateBounds();
    }

    // Rectangulo en el plano del panel, un poco por detras del texto. 'borde': contorno claro y
    // suavizado (uv 0..1); si no, relleno liso (uv fijo), como los iconos del menu radial.
    void Rect(Vector2 centro, Vector2 tam, Color col, bool borde)
    {
        int b = v.Count;
        Vector2 h = tam * 0.5f;
        Vector2[] esquinas = { new Vector2(-h.x, -h.y), new Vector2(h.x, -h.y), new Vector2(h.x, h.y), new Vector2(-h.x, h.y) };
        Vector2[] coords = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        for (int k = 0; k < 4; k++)
        {
            v.Add(new Vector3(centro.x + esquinas[k].x, centro.y + esquinas[k].y, borde ? 0f : -0.001f));
            c.Add(col);
            uv.Add(borde ? coords[k] : new Vector2(0.5f, 0.5f));
            uv2.Add(new Vector2(borde ? 0.6f : 0f, 0f));
        }
        t.Add(b); t.Add(b + 1); t.Add(b + 2);
        t.Add(b); t.Add(b + 2); t.Add(b + 3);
    }
}
