using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Hands;

// Menu radial con las manos, en cuatro niveles:
//   Principal (acciones, con iconos): Semillas (lanzar la planta elegida), Regar, Podar, Mover,
//   Plantas >, Moverse > y Ajustes > (abren los submenus).
//   Plantas (con una miniatura 3D de cada planta): Auto, Bonsai, Enredadera y los modelos que
//   esten en Resources/Plantas (ver docs/PLANTAS.md). Elegir una deja la mano en modo Semillas.
//   Moverse: lugar (sala real o Invernadero virtual), metodo de navegacion (salto, tirar del
//   mundo, mapa), giro con la muneca, velocidad, vineta y volver a la entrada (ver Navegacion).
//   Ajustes: dificultad, escala de las plantas, oclusion, manos que tapan, ver la sala, el
//   tutorial (saltarlo o repetirlo) y el volumen del sonido. En estos dos, cada pellizco pasa al
//   valor siguiente y el menu sigue abierto (ver Ajustes y Tutorial).
// Manejo (pensado para que no haya aperturas ni elecciones sin querer):
//   - Mira la palma de la mano IZQUIERDA abierta (3 de 4 dedos estirados bastan): la rueda aparece
//     encima de ella, mirandote, y la sigue (suavizada, mas aun mientras apuntas). Girar la mano
//     cierra el menu enseguida; si la mano deja de verse (lo normal es que la tape la derecha al
//     apuntar) la rueda se queda quieta y se espera bastante antes de cerrar.
//   - Con muchas opciones (submenu de plantas) la rueda es mas grande. Las miniaturas se crean
//     poco a poco con el menu cerrado.
//   - Lleva la punta del indice DERECHO hacia un sector: se ilumina. La punta se suaviza y hay
//     margen entre sectores, asi que el temblor del tracking no hace saltar la iluminacion.
//   - Pellizca con la derecha para elegir. El pellizco se mide aqui (pulgar-indice, con
//     histeresis) y se elige lo que apuntabas antes de empezar a juntar los dedos. Un pellizco =
//     una eleccion. En el centro: cierra (menu principal) o vuelve atras (submenus). Si el indice
//     sale de la rueda o se pierde un momento, la opcion iluminada se mantiene (Pegajoso).
//     Cada pellizco deja una linea en el log con lo elegido y donde estaba el indice.
//   - Tambien se cierra con el puno izquierdo (no mientras apuntas). Cerrar nunca elige nada.
//   - Tras cerrar, ni las semillas ni el riego reaccionan hasta soltar el pellizco.
// Dibujo: una malla generada cada frame (sectores translucidos con borde e iconos planos) con
// Resources/MenuRadial (shader ProyectoAR/MenuRadial), textos TextMeshPro y las miniaturas.
// No se abre con la partida terminada ni con el gesto de tijeras. Se crea solo al cargar la escena. Ver Seleccion.
// Log: [AR] menu
public class MenuRadial : MonoBehaviour
{
    // Medidas en metros, de la rueda sin escalar (se dibuja a Escala).
    const float Escala = 0.6f;            // en la mano: unos 10 cm de radio
    const float SobrePalma = 0.1f;        // separacion de la palma, hacia ti
    const float SuavizadoMano = 0.05f;    // s, filtro de la posicion de la mano
    const float PalmaMinima = 0.15f;      // cos: la palma tiene que mirarte al menos esto para seguir abierta
    const float GraciaSinPalma = 0.35f;   // s con la mano a la vista pero girada antes de cerrar
    const float GraciaSinMano = 1.5f;     // s sin ver la mano izquierda (tapada, fallo de tracking)
    const float GraciaApuntando = 3f;     // igual, mientras el indice derecho esta sobre la rueda
    const float ApuntandoReciente = 0.5f; // s que se considera que sigues apuntando
    const float SuavizadoApuntando = 0.2f; // s, la rueda sigue a la mano mas despacio mientras apuntas
    const float PalmaParaAbrir = 0.45f;   // cos: lo que tiene que mirarte la palma para abrir
    const int DedosParaAbrir = 3;         // dedos estirados (de 4, sin el pulgar) para abrir
    const float EsperaAbrir = 0.08f;      // s con la palma abierta antes de abrir
    const int FramesPalmaFresca = 2;      // datos de la palma con mas frames que esto: mano perdida
    const int MuchasOpciones = 6;         // con mas opciones la rueda se dibuja mas grande
    const float EscalaMuchas = 1.3f;
    const float EsperaPrecarga = 3f;      // s desde el inicio antes de precargar miniaturas
    const float RadioInterior = 0.07f;
    const float RadioExterior = 0.17f;
    const float RadioCentro = 0.06f;
    const float RadioIcono = 0.135f;
    const float RadioEtiqueta = 0.09f;
    const float TamIcono = 0.042f;
    const float TamVista = 0.04f;
    const float AnchoCategoria = 0.006f;  // franja de color por fuera de cada sector
    const float Hueco = 0.0035f;          // separacion entre sectores
    const float Resalte = 0.012f;         // lo que sale hacia fuera el sector iluminado
    const float ZonaMuerta = 0.04f;
    const float ProfundidadMax = 0.25f;   // distancia del indice al plano de la rueda
    const int PasosArco = 12;
    const int PasosCirculo = 48;
    const float DuracionApertura = 0.15f;
    const float DuracionResalte = 0.08f;
    const float PausaTrasCerrar = 0.4f;   // las manos no lanzan ni riegan justo despues de cerrar
    const float SinPalmaParaReabrir = 0.3f; // tras cerrar, la palma tiene que bajar este tiempo
    const float EsperaPuno = 0.25f;       // puno izquierdo para cerrar
    const float PellizcoCierra = 0.035f;  // pulgar-indice: pellizco (como al coger semillas)
    const float PellizcoAbre = 0.045f;    // pulgar-indice: soltado (histeresis corta: pellizcos seguidos)
    const float SinDerechaSuelta = 0.3f;  // s sin ver la mano derecha: el pellizco se da por soltado
    const float Pegajoso = 0.6f;          // s que la opcion iluminada aguanta si el indice sale o se pierde
    const float MaxAntesDelPellizco = 0.3f; // como mucho se mira tan atras para saber que se apuntaba
    const float Suavizado = 0.05f;        // s, filtro de la punta del indice
    const float MargenSector = 8f;        // grados que hay que entrar en otro sector para cambiar (como mucho)
    const float MargenSectorRel = 0.2f;   // y como mucho esta fraccion del sector (sectores estrechos)
    const float MargenCentro = 0.006f;    // histeresis del centro
    const float FueraMax = 0.08f;         // mas alla del borde exterior no se apunta a nada
    const int Centro = -2;                // en el historial: el indice estaba en el centro

    static readonly Color Fondo = new Color(0.05f, 0.06f, 0.07f, 0.8f);
    static readonly Color FondoActual = new Color(0.12f, 0.26f, 0.16f, 0.9f);
    static readonly Color FondoIluminado = new Color(0.93f, 0.95f, 0.92f, 0.96f);
    static readonly Color FondoCentro = new Color(0.03f, 0.035f, 0.04f, 0.92f);
    static readonly Color Verde = new Color(0.42f, 0.86f, 0.48f, 1f);
    static readonly Color VerdeClaro = new Color(0.7f, 0.95f, 0.45f, 1f);
    static readonly Color Azul = new Color(0.38f, 0.7f, 1f, 1f);
    static readonly Color Naranja = new Color(1f, 0.62f, 0.25f, 1f);
    static readonly Color Gris = new Color(0.7f, 0.74f, 0.72f, 1f);
    static readonly Color Lila = new Color(0.78f, 0.6f, 1f, 1f);
    static readonly Color TextoClaro = new Color(0.96f, 0.97f, 0.95f, 1f);
    static readonly Color TextoOscuro = new Color(0.06f, 0.07f, 0.08f, 1f);
    static readonly Color TextoTenue = new Color(0.75f, 0.78f, 0.76f, 0.85f);

    public static bool Abierto { get; private set; }
    // Abierto, recien cerrado o con el pellizco de elegir aun cerrado: SeedThrower y Regadera
    // esperan (el pellizco de elegir no coge semilla).
    public static bool Ocupado => Abierto || Time.time < libreDesde || esperarSoltarPellizco;
    static float libreDesde;
    static bool esperarSoltarPellizco;

    enum Nivel { Principal, Plantas, Moverse, Ajustes }
    enum Icono { Ninguno, Semilla, Gota, Tijeras, Mover, Brote, Auto, Engranaje, Pasos }

    class Opcion
    {
        public string nombre;       // para el log
        public string texto;        // como se ve en la rueda
        public string categoria;    // texto pequeno del centro
        public Color acento;
        public Icono icono;
        public string vista;        // planta de la que ensenar una miniatura (o null)
        public Nivel submenu = Nivel.Principal; // distinto de Principal: abre ese submenu
        public bool seQueda;        // ajuste: cambia de valor y el menu sigue abierto
        public Func<string> valor;  // valor actual del ajuste (o null)
        public Action elegir;
        public Func<bool> esActual;
        public TextMeshPro etiqueta;
        public Transform miniatura;
        public float resalte;       // 0..1 animado
    }

    readonly List<Opcion> opciones = new List<Opcion>();
    readonly Dictionary<string, Transform> vistas = new Dictionary<string, Transform>();
    readonly List<Vector3> v = new List<Vector3>();
    readonly List<Color> c = new List<Color>();
    readonly List<Vector2> uv = new List<Vector2>();
    readonly List<Vector2> uv2 = new List<Vector2>();
    readonly List<int> t = new List<int>();

    Nivel nivel;
    Transform rueda;
    float escalaNivel = Escala;
    float apuntadoEn = -10f;   // ultima vez que el indice derecho estaba sobre un sector o el centro
    bool precargaHecha;
    Mesh malla;
    TextMeshPro titulo, subtitulo, ayuda;
    Material material;
    struct Muestra
    {
        public float t;
        public int i;   // sector, -1 (nada) o Centro
    }

    int iluminada = -1;
    int iluminadaSonada = -1;  // para el clic al pasar de una opcion a otra
    float elegidoEn = -1f;
    bool enCentro;
    float abiertoEn;
    float conPalmaHasta;      // ultima vez que la palma izquierda se veia y te miraba
    float palmaDesde = -1f;
    float sinPalmaDesde;
    float punoDesde = -1f;
    bool esperarSoltarPalma;
    bool pellizcando;
    bool pellizcoArmado = true;
    float ultimoAbierto;       // ultima vez con pulgar e indice bien separados
    float derechaVistaEn;      // ultima vez que se vieron el pulgar y el indice derechos
    bool pellizcoAhora;        // la mano derecha se ve y esta pellizcando en este frame
    int pegada = -1;           // ultima opcion (o Centro) apuntada de verdad
    float pegadaEn = -10f;
    Vector3 ultimoLocal;       // punta del indice en la rueda (para el log del pellizco)
    bool hayLocal;
    bool haySuave;
    Vector3 puntaSuave;
    readonly List<Muestra> historial = new List<Muestra>();
    Vector3 posRueda;
    Quaternion rotRueda;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("MenuRadial");
        DontDestroyOnLoad(go);
        go.AddComponent<MenuRadial>();
    }

    void Start()
    {
        material = Resources.Load<Material>("MenuRadial");
        if (material == null) Debug.LogError("[AR] menu: falta Resources/MenuRadial, solo se veran los textos");
    }

    void Update()
    {
        var cam = Camera.main;
        bool pellizcoNuevo = ActualizarPellizco();
        if (esperarSoltarPellizco && !pellizcando) esperarSoltarPellizco = false;

        if (!Abierto)
        {
            EsperarParaAbrir(cam);
            if (!Abierto) Precargar();
            return;
        }

        if (cam == null || Partida.Terminada || DebeCerrarse(cam))
        {
            Cerrar();
            return;
        }
        SeguirMano(cam, false);

        iluminada = OpcionApuntada(out enCentro);
        if (iluminada >= 0 || enCentro)
        {
            apuntadoEn = Time.time;
            pegada = iluminada >= 0 ? iluminada : Centro;
            pegadaEn = Time.time;
        }
        else if (pegada != -1 && Time.time - pegadaEn < Pegajoso)
        {
            // El indice ha salido un momento (o se ha perdido la mano): sigue valiendo lo de antes.
            if (pegada >= 0) iluminada = pegada; else enCentro = true;
        }
        Guardar(iluminada >= 0 ? iluminada : enCentro ? Centro : -1);
        if (iluminada >= 0 && iluminada != iluminadaSonada) Sonidos.Sonar(Sonido.MenuApuntar, posRueda);
        iluminadaSonada = iluminada;

        if (pellizcoNuevo)
        {
            int elegida = ApuntadaAlPellizcar();
            Debug.Log("[AR] menu: pellizco -> " + NombreDe(elegida) + (hayLocal
                ? " (indice en r=" + new Vector2(ultimoLocal.x, ultimoLocal.y).magnitude.ToString("0.00") + " z=" + ultimoLocal.z.ToString("0.00") + ")"
                : " (sin indice derecho)"));
            if (elegida >= 0) Activar(opciones[elegida]);
            else if (elegida == Centro)
            {
                if (nivel == Nivel.Principal) { Debug.Log("[AR] menu: cerrado desde el centro"); Cerrar(); }
                else { Elegido(); CambiarNivel(Nivel.Principal); }
            }
            if (!Abierto) return;
        }

        Animar(Time.deltaTime);
        Dibujar();
    }

    // Abre con la palma izquierda abierta (no hace falta estirar los cuatro dedos del todo)
    // mirandote un momento. Despues de cerrar hay que bajarla antes.
    void EsperarParaAbrir(Camera cam)
    {
        bool palma = cam != null && PalmaParaAbrirMenu(cam);
        if (palma) sinPalmaDesde = Time.time;
        else if (esperarSoltarPalma && Time.time - sinPalmaDesde >= SinPalmaParaReabrir) esperarSoltarPalma = false;

        // Podando con tijeras (de cualquier mano) no se abre: la izquierda puede parecer abierta.
        // Tampoco con la derecha pellizcando de verdad ahora (cogiendo una semilla); una mano
        // derecha relajada o perdida ya no bloquea la apertura.
        bool tijeras = Seleccion.Modo == ModoMano.Podar
            && (GestureRecognizer.Derecha == Gesto.Tijeras || GestureRecognizer.Izquierda == Gesto.Tijeras);
        if (!palma || tijeras || esperarSoltarPalma || pellizcoAhora || cam == null || Partida.Terminada)
        {
            palmaDesde = -1f;
            return;
        }
        if (palmaDesde < 0f) palmaDesde = Time.time;
        if (Time.time - palmaDesde >= EsperaAbrir) Abrir(cam);
    }

    bool Apuntando => Time.time - apuntadoEn < ApuntandoReciente;

    bool DebeCerrarse(Camera cam)
    {
        // Puno izquierdo: cerrar sin elegir. Mientras apuntas no cuenta: con la mano derecha encima,
        // el tracking a veces ve la izquierda cerrada.
        if (GestureRecognizer.Izquierda == Gesto.Puno && !Apuntando)
        {
            if (punoDesde < 0f) punoDesde = Time.time;
            if (Time.time - punoDesde >= EsperaPuno) { Debug.Log("[AR] menu: cerrado con el puno"); return true; }
        }
        else punoDesde = -1f;

        // Palma izquierda a la vista y mirandote (mas permisivo que para abrir). Si se ve girada,
        // cierra enseguida; si no se ve (p. ej. la tapa la mano derecha al apuntar) la rueda se
        // queda quieta y se espera bastante mas.
        bool vista = PalmaVista();
        if (vista && PalmaHaciaCara(cam) > PalmaMinima) conPalmaHasta = Time.time;
        float gracia = vista ? GraciaSinPalma : Apuntando ? GraciaApuntando : GraciaSinMano;
        if (Time.time - conPalmaHasta > gracia)
        {
            Debug.Log(vista ? "[AR] menu: cerrado (bajaste la mano)" : "[AR] menu: cerrado (no se ve la mano izquierda)");
            return true;
        }
        return false;
    }

    // La mano izquierda se ve y el reconocedor acaba de calcular su palma (sin datos viejos).
    static bool PalmaVista()
    {
        var manos = RealidadMeta.Manos();
        return manos != null && manos.leftHand.isTracked
            && Time.frameCount - GestureRecognizer.FramePalmaIzq <= FramesPalmaFresca;
    }

    // cos del angulo entre la normal de la palma izquierda y la direccion a tus ojos.
    static float PalmaHaciaCara(Camera cam)
    {
        Vector3 haciaCara = (cam.transform.position - GestureRecognizer.PalmaIzq).normalized;
        return Vector3.Dot(GestureRecognizer.NormalPalmaIzq, haciaCara);
    }

    static bool PalmaPresente(Camera cam) => PalmaVista() && PalmaHaciaCara(cam) > PalmaMinima;

    static bool PalmaParaAbrirMenu(Camera cam)
    {
        return PalmaVista() && GestureRecognizer.EstiradosIzq >= DedosParaAbrir
            && PalmaHaciaCara(cam) > PalmaParaAbrir;
    }

    // Coloca la rueda encima de la palma izquierda, de cara a ti. Sin palma se queda donde estaba.
    void SeguirMano(Camera cam, bool deGolpe)
    {
        if (PalmaPresente(cam))
        {
            Vector3 objetivo = GestureRecognizer.PalmaIzq + GestureRecognizer.NormalPalmaIzq * SobrePalma;
            float suavizado = Apuntando ? SuavizadoApuntando : SuavizadoMano;
            float k = deGolpe ? 1f : 1f - Mathf.Exp(-Time.deltaTime / suavizado);
            posRueda = Vector3.Lerp(posRueda, objetivo, k);
        }
        var ct = cam.transform;
        rotRueda = Quaternion.LookRotation(posRueda - ct.position, ct.up);
        if (rueda != null) rueda.SetPositionAndRotation(posRueda, rotRueda);
    }

    // Pellizco de la mano derecha medido aqui, sin el retardo del reconocedor de gestos y con
    // histeresis. true solo en el frame en que empieza un pellizco "armado" (tras soltar el anterior).
    bool ActualizarPellizco()
    {
        var manos = RealidadMeta.Manos();
        Vector3 pulgar = default, indice = default;
        bool vista = manos != null && manos.rightHand.isTracked
            && RealidadMeta.Articulacion(manos.rightHand, XRHandJointID.ThumbTip, out pulgar)
            && RealidadMeta.Articulacion(manos.rightHand, XRHandJointID.IndexTip, out indice);
        pellizcoAhora = false;
        if (!vista)
        {
            // Mano derecha perdida (fuera de la vista o cruzada con la izquierda): antes, un pellizco
            // que no se veia soltar se quedaba "puesto" para siempre y no dejaba abrir el menu.
            // Se da por soltado, pero hay que ver los dedos separados antes de que cuente otro.
            if (pellizcando && Time.time - derechaVistaEn > SinDerechaSuelta)
            {
                pellizcando = false;
                pellizcoArmado = false;
            }
            return false;
        }
        derechaVistaEn = Time.time;

        float d = Vector3.Distance(pulgar, indice);
        pellizcoAhora = d < PellizcoCierra;
        if (d > PellizcoAbre)
        {
            ultimoAbierto = Time.time;
            pellizcando = false;
            pellizcoArmado = true;
            return false;
        }

        if (!pellizcando && d < PellizcoCierra)
        {
            pellizcando = true;
            if (!pellizcoArmado)
            {
                if (Abierto) Debug.Log("[AR] menu: pellizco ignorado (no se solto el anterior)");
                return false;
            }
            pellizcoArmado = false;
            return true;
        }
        return false;
    }

    void Guardar(int valor)
    {
        historial.Add(new Muestra { t = Time.time, i = valor });
        while (historial.Count > 0 && historial[0].t < Time.time - 2f * MaxAntesDelPellizco) historial.RemoveAt(0);
    }

    // Al juntar los dedos la punta del indice se mueve: se usa lo apuntado justo antes de empezar
    // a cerrarlos (como mucho MaxAntesDelPellizco atras). Si entonces no apuntaba a nada, lo de ahora.
    int ApuntadaAlPellizcar()
    {
        float momento = Mathf.Max(ultimoAbierto, Time.time - MaxAntesDelPellizco);
        int antes = -1, despues = -1;
        foreach (var m in historial)
        {
            if (m.i == -1) continue;
            if (m.t <= momento) antes = m.i;   // lo ultimo apuntado antes de juntar los dedos
            else if (despues == -1) despues = m.i; // si no, lo primero apuntado mientras los juntabas
        }
        if (antes != -1) return antes;
        if (despues != -1) return despues;
        return iluminada >= 0 ? iluminada : enCentro ? Centro : -1;
    }

    string NombreDe(int i)
    {
        if (i >= 0 && i < opciones.Count) return opciones[i].nombre;
        return i == Centro ? "centro" : "nada";
    }

    void Abrir(Camera cam)
    {
        posRueda = GestureRecognizer.PalmaIzq + GestureRecognizer.NormalPalmaIzq * SobrePalma;
        SeguirMano(cam, true);
        conPalmaHasta = Time.time;
        Abierto = true;
        palmaDesde = -1f;
        punoDesde = -1f;
        CambiarNivel(Nivel.Principal);
        Sonidos.Sonar(Sonido.MenuAbrir, posRueda);
        Debug.Log("[AR] menu: abierto");
    }

    void CambiarNivel(Nivel nuevo)
    {
        nivel = nuevo;
        Construir();
        abiertoEn = Time.time;
        iluminada = -1;
        iluminadaSonada = -1;
        enCentro = false;
        haySuave = false;
        pegada = -1;
        hayLocal = false;
        historial.Clear();
        pellizcoArmado = !pellizcando; // el pellizco que ha cambiado de nivel no cuenta otra vez
        Debug.Log("[AR] menu: nivel " + nivel + " (" + opciones.Count + " opciones)");
    }

    void Activar(Opcion o)
    {
        Elegido();
        if (AbreSubmenu(o)) { CambiarNivel(o.submenu); return; }
        Debug.Log("[AR] menu: elegido " + o.nombre);
        o.elegir();
        if (!o.seQueda) Cerrar();
    }

    void Elegido()
    {
        elegidoEn = Time.time;
        Sonidos.Sonar(Sonido.MenuElegir, posRueda);
    }

    void Cerrar()
    {
        // Al elegir una opcion ya ha sonado la eleccion: no suena tambien el cierre.
        if (Time.time - elegidoEn > 0.2f) Sonidos.Sonar(Sonido.MenuCerrar, posRueda);
        Abierto = false;
        libreDesde = Time.time + PausaTrasCerrar;
        esperarSoltarPellizco = pellizcando;
        esperarSoltarPalma = true; // no se vuelve a abrir hasta bajar la palma izquierda
        sinPalmaDesde = Time.time;
        QuitarRueda();
        iluminada = -1;
        enCentro = false;
        Debug.Log("[AR] menu: cerrado");
    }

    // ---------- opciones ----------

    // Destruye la rueda, pero guarda las miniaturas (crearlas otra vez cada vez que se abre el
    // submenu de plantas da un tiron).
    void QuitarRueda()
    {
        foreach (var o in opciones)
        {
            if (o.miniatura == null) continue;
            o.miniatura.SetParent(transform, false);
            o.miniatura.gameObject.SetActive(false);
            o.miniatura = null;
        }
        if (rueda != null) Destroy(rueda.gameObject);
        rueda = null;
    }

    Transform Miniatura(string planta)
    {
        if (vistas.TryGetValue(planta, out var t) && t != null)
        {
            t.gameObject.SetActive(true);
            return t;
        }
        t = PlantaModelo.Vista(planta, TamVista);
        if (t != null) vistas[planta] = t;
        return t;
    }

    // Mientras el menu esta cerrado crea las miniaturas que falten, una por frame, para que la
    // primera apertura del submenu de plantas no de un tiron.
    void Precargar()
    {
        if (precargaHecha || Time.time < EsperaPrecarga) return;
        string falta = null;
        if (!vistas.ContainsKey("Bonsai")) falta = "Bonsai";
        else if (!vistas.ContainsKey("Enredadera")) falta = "Enredadera";
        else
            foreach (var m in PlantaModelo.Modelos)
                if (!vistas.ContainsKey(m) && PlantaModelo.Hay(m)) { falta = m; break; }
        if (falta == null) { precargaHecha = true; return; }

        var vista = PlantaModelo.Vista(falta, TamVista);
        if (vista != null)
        {
            vista.SetParent(transform, false);
            vista.gameObject.SetActive(false);
        }
        vistas[falta] = vista; // null tambien, para no reintentarlo cada frame (Miniatura lo reintenta)
    }

    void Construir()
    {
        QuitarRueda();
        opciones.Clear();

        if (nivel == Nivel.Principal)
        {
            opciones.Add(new Opcion
            {
                nombre = "Semillas", texto = "Semillas", categoria = "LANZAR " + Bonito(Seleccion.Planta).ToUpper(),
                acento = Verde, icono = Icono.Semilla,
                elegir = () => Seleccion.ElegirModo(ModoMano.Semilla),
                esActual = () => Seleccion.Modo == ModoMano.Semilla
            });
            opciones.Add(new Opcion
            {
                nombre = "Regar", texto = "Regar", categoria = "MANO ABIERTA HACIA LA PLANTA",
                acento = Azul, icono = Icono.Gota,
                elegir = () => Seleccion.ElegirModo(ModoMano.Regar),
                esActual = () => Seleccion.Modo == ModoMano.Regar
            });
            opciones.Add(new Opcion
            {
                nombre = "Podar", texto = "Podar", categoria = "TIJERAS SOBRE UNA PLANTA",
                acento = Naranja, icono = Icono.Tijeras,
                elegir = () => Seleccion.ElegirModo(ModoMano.Podar),
                esActual = () => Seleccion.Modo == ModoMano.Podar
            });
            opciones.Add(new Opcion
            {
                nombre = "Mover", texto = "Mover", categoria = "APUNTA, PELLIZCA Y ARRASTRA",
                acento = Lila, icono = Icono.Mover,
                elegir = () => Seleccion.ElegirModo(ModoMano.Mover),
                esActual = () => Seleccion.Modo == ModoMano.Mover
            });
            opciones.Add(new Opcion
            {
                nombre = "Plantas", texto = "Plantas  >", categoria = "ELEGIR PLANTA",
                acento = VerdeClaro, icono = Icono.Brote, submenu = Nivel.Plantas,
                esActual = () => false
            });
            opciones.Add(new Opcion
            {
                nombre = "Moverse", texto = "Moverse  >",
                categoria = Invernadero.Activo ? "EN EL INVERNADERO" : "SALA REAL O INVERNADERO",
                acento = Azul, icono = Icono.Pasos, submenu = Nivel.Moverse,
                esActual = () => false
            });
            opciones.Add(new Opcion
            {
                nombre = "Ajustes", texto = "Ajustes  >", categoria = "DIFICULTAD, OCLUSION, SALA",
                acento = Gris, icono = Icono.Engranaje, submenu = Nivel.Ajustes,
                esActual = () => false
            });
        }
        else if (nivel == Nivel.Plantas)
        {
            AnadirPlanta(Seleccion.Auto, Gris, Icono.Auto, null, "SEGUN LA SUPERFICIE");
            AnadirPlanta("Bonsai", Verde, Icono.Ninguno, "Bonsai", Sedienta("Bonsai"));
            AnadirPlanta("Enredadera", Verde, Icono.Ninguno, "Enredadera", Sedienta("Enredadera"));
            foreach (var m in PlantaModelo.Modelos)
                if (PlantaModelo.Hay(m)) AnadirPlanta(m, Verde, Icono.Ninguno, m, Sedienta(m));
        }
        else if (nivel == Nivel.Moverse)
        {
            AnadirAjuste("Lugar", "CAMBIAR EMPIEZA PARTIDA NUEVA", VerdeClaro,
                Invernadero.Cambiar, () => Invernadero.Activo ? "Invernadero" : "Sala real");
            AnadirAjuste("Metodo", "CON EL PELLIZCO IZQUIERDO", Azul,
                Navegacion.SiguienteMetodo, () => Navegacion.TextoMetodo);
            AnadirAjuste("Giro", "AL SALTAR, GIRA LA MUNECA", Azul,
                Navegacion.CambiarGiro, () => Ajustes.SiNo(Navegacion.GiroConMuneca));
            AnadirAjuste("Velocidad", "AL TIRAR DEL MUNDO", Naranja,
                Navegacion.SiguienteVelocidad, () => Navegacion.TextoVelocidad);
            AnadirAjuste("Vineta", "OSCURECE LOS LADOS AL MOVERTE", Gris,
                Navegacion.CambiarVineta, () => Ajustes.SiNo(Navegacion.ConVineta));
            AnadirAjuste("Entrada", "VUELVE A LA PUERTA", Verde,
                Invernadero.VolverALaEntrada, () => Invernadero.Activo ? "Ir" : "-");
        }
        else
        {
            AnadirAjuste("Dificultad", "LO QUE TARDAN EN SECARSE", Naranja,
                Ajustes.SiguienteDificultad, () => Ajustes.TextoDificultad);
            AnadirAjuste("Escala", "TAMANO DE LAS PLANTAS", Verde,
                Ajustes.SiguienteTamano, () => Ajustes.TextoTamano);
            AnadirAjuste("Oclusion", "LO REAL TAPA LO VIRTUAL", Azul,
                Ajustes.SiguienteOclusion, () => Ajustes.TextoOclusion);
            AnadirAjuste("Manos tapan", "TUS MANOS ESCONDEN LO VIRTUAL", Azul,
                Ajustes.CambiarManos, () => Ajustes.SiNo(Oclusion.ManosTapan));
            AnadirAjuste("Ver sala", "MALLA DE LA SALA (MRUK)", VerdeClaro,
                Ajustes.CambiarSala, () => Ajustes.SiNo(Ajustes.VerSala));
            AnadirAjuste("Tutorial", "GUIA PASO A PASO", Verde,
                Tutorial.CambiarDesdeMenu, () => Tutorial.Activo ? "Saltar" : "Repetir");
            AnadirAjuste("Sonido", "VOLUMEN DE LOS EFECTOS", Naranja,
                Sonidos.SiguienteVolumen, () => Sonidos.TextoVolumen);
        }

        // Con muchas opciones (submenu de plantas) los sectores son estrechos: rueda mas grande.
        escalaNivel = Escala * (opciones.Count > MuchasOpciones ? EscalaMuchas : 1f);
        rueda = new GameObject("Rueda").transform;
        rueda.SetParent(transform, false);
        rueda.SetPositionAndRotation(posRueda, rotRueda);
        rueda.localScale = Vector3.one * (escalaNivel * 0.8f); // como al empezar la animacion de abrir

        var forma = new GameObject("Forma");
        forma.transform.SetParent(rueda, false);
        // Una sola malla para siempre: una nueva en cada apertura no se liberaria al destruir la rueda.
        if (malla == null)
        {
            malla = new Mesh { name = "MenuRadial" };
            malla.MarkDynamic();
        }
        forma.AddComponent<MeshFilter>().sharedMesh = malla;
        var mr = forma.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        if (material != null) mr.sharedMaterial = material;
        else mr.enabled = false;

        float arco = 2f * Mathf.PI * RadioEtiqueta / opciones.Count;
        float paso = 2f * Mathf.PI / opciones.Count;
        for (int i = 0; i < opciones.Count; i++)
        {
            var o = opciones[i];
            o.etiqueta = Texto(rueda, 0.1f, 0.05f, Mathf.Min(arco * 0.92f, 0.085f), o.valor != null ? 0.045f : 0.03f, Letra.Negrita);
            o.etiqueta.text = Etiqueta(o);
            if (o.vista != null)
            {
                o.miniatura = Miniatura(o.vista);
                if (o.miniatura != null)
                {
                    o.miniatura.SetParent(rueda, false);
                    o.miniatura.localPosition = Polar(i * paso, RadioIcono, -0.025f);
                }
            }
        }

        titulo = Texto(rueda, 0.15f, 0.07f, RadioCentro * 1.8f, 0.03f, Letra.Titulo);
        titulo.transform.localPosition = new Vector3(0f, 0.008f, -0.003f);
        subtitulo = Texto(rueda, 0.06f, 0.035f, RadioCentro * 1.7f, 0.018f, Letra.Texto);
        subtitulo.transform.localPosition = new Vector3(0f, -0.02f, -0.003f);
        subtitulo.color = TextoTenue;
        subtitulo.characterSpacing = 6f;
        ayuda = Texto(rueda, 0.075f, 0.05f, 0.45f, 0.02f, Letra.Texto);
        ayuda.transform.localPosition = new Vector3(0f, -(RadioExterior + 0.032f), -0.003f);
        ayuda.color = TextoTenue;
        ayuda.text = nivel == Nivel.Principal ? "Apunta con el indice derecho y pellizca  -  centro: cerrar"
                   : nivel == Nivel.Plantas ? "Apunta y pellizca  -  centro: volver"
                   : "Pellizca para cambiar  -  centro: volver";
    }

    static bool AbreSubmenu(Opcion o) => o.submenu != Nivel.Principal;

    static string Etiqueta(Opcion o)
    {
        return o.valor == null ? o.texto : o.texto + "\n<size=80%>" + o.valor() + "</size>";
    }

    void AnadirAjuste(string texto, string categoria, Color acento, Action cambiar, Func<string> valor)
    {
        opciones.Add(new Opcion
        {
            nombre = texto, texto = texto, categoria = categoria,
            acento = acento, icono = Icono.Ninguno, seQueda = true, valor = valor,
            elegir = () => { cambiar(); Debug.Log("[AR] menu: " + texto + " = " + valor()); },
            esActual = () => false
        });
    }

    // Texto del centro para una planta: cuanto bebe (Sed.RitmoDe).
    static string Sedienta(string planta)
    {
        float ritmo = Sed.RitmoDe(planta);
        return ritmo < 0.7f ? "BEBE POCO" : ritmo > 1.15f ? "BEBE MUCHO" : "PLANTA";
    }

    void AnadirPlanta(string planta, Color acento, Icono icono, string vista, string categoria)
    {
        opciones.Add(new Opcion
        {
            nombre = planta, texto = Bonito(planta), categoria = categoria,
            acento = acento, icono = icono, vista = vista,
            elegir = () => Seleccion.ElegirPlanta(planta),
            esActual = () => Seleccion.Planta == planta
        });
    }

    static string Bonito(string planta)
    {
        switch (planta)
        {
            case "ArbustoFlores": return "Arbusto florido";
            case "ArbustoBayas": return "Arbusto de bayas";
            case "CactusFlores": return "Cactus";
            default: return planta;
        }
    }

    static TextMeshPro Texto(Transform padre, float tamMax, float tamMin, float ancho, float alto, Letra letra)
    {
        var tx = new GameObject("Texto").AddComponent<TextMeshPro>();
        tx.transform.SetParent(padre, false);
        tx.enableAutoSizing = true;
        tx.fontSizeMax = tamMax;
        tx.fontSizeMin = tamMin;
        tx.alignment = TextAlignmentOptions.Center;
        tx.rectTransform.sizeDelta = new Vector2(ancho, alto);
        Letras.Aplicar(tx, letra);
        tx.color = TextoClaro;
        return tx;
    }

    static Vector3 Polar(float angulo, float radio, float z)
    {
        return new Vector3(Mathf.Sin(angulo) * radio, Mathf.Cos(angulo) * radio, z);
    }

    // Sector al que apunta el indice derecho, o -1. 'centro' = el indice esta en la zona muerta.
    // La punta se suaviza; para cambiar de sector hay que entrar MargenSector grados en el nuevo y
    // el centro tiene histeresis, asi que el temblor del tracking no hace saltar la iluminacion.
    int OpcionApuntada(out bool centro)
    {
        bool estabaEnCentro = enCentro; // 'centro' puede ser el propio campo enCentro
        centro = false;
        var manos = RealidadMeta.Manos();
        if (manos == null || !manos.rightHand.isTracked) { haySuave = false; hayLocal = false; return -1; }
        if (!RealidadMeta.Articulacion(manos.rightHand, XRHandJointID.IndexTip, out Vector3 punta)) { haySuave = false; hayLocal = false; return -1; }

        float k = 1f - Mathf.Exp(-Time.deltaTime / Suavizado);
        puntaSuave = haySuave ? Vector3.Lerp(puntaSuave, punta, k) : punta;
        haySuave = true;

        Vector3 local = rueda.InverseTransformPoint(puntaSuave); // ya en medidas de la rueda (incluye su escala)
        ultimoLocal = local;
        hayLocal = true;
        if (Mathf.Abs(local.z) > ProfundidadMax) return -1;
        var d = new Vector2(local.x, local.y);
        float r = d.magnitude;
        if (r > RadioExterior + FueraMax) return -1;

        float limiteCentro = estabaEnCentro ? ZonaMuerta + MargenCentro : ZonaMuerta - MargenCentro;
        if (r < limiteCentro) { centro = true; return -1; }

        int n = opciones.Count;
        float sector = 360f / n;
        float angulo = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; // 0 = arriba, sentido horario
        if (angulo < 0f) angulo += 360f;
        int nuevo = Mathf.RoundToInt(angulo / sector) % n;

        if (iluminada >= 0 && iluminada < n && nuevo != iluminada)
        {
            float desdeActual = Mathf.Abs(Mathf.DeltaAngle(angulo, iluminada * sector));
            float margen = Mathf.Min(MargenSector, sector * MargenSectorRel);
            if (desdeActual < sector * 0.5f + margen) return iluminada;
        }
        return nuevo;
    }

    // ---------- animacion y dibujo ----------

    void Animar(float dt)
    {
        for (int i = 0; i < opciones.Count; i++)
        {
            float objetivo = i == iluminada ? 1f : 0f;
            opciones[i].resalte = Mathf.MoveTowards(opciones[i].resalte, objetivo, dt / DuracionResalte);
        }
        float a = Mathf.Clamp01((Time.time - abiertoEn) / DuracionApertura);
        float s = 1f - (1f - a) * (1f - a);                 // sale rapido y frena
        rueda.localScale = Vector3.one * (escalaNivel * Mathf.Lerp(0.8f, 1f, s));
    }

    void Dibujar()
    {
        v.Clear(); c.Clear(); uv.Clear(); uv2.Clear(); t.Clear();

        int n = opciones.Count;
        float paso = 2f * Mathf.PI / n;
        for (int i = 0; i < n; i++)
        {
            var o = opciones[i];
            bool actual = o.esActual();
            float r = Mathf.SmoothStep(0f, 1f, o.resalte);
            float sale = Resalte * r;
            float rIn = RadioInterior + sale;
            float rOut = RadioExterior + sale;

            Color fondo = Color.Lerp(actual ? FondoActual : Fondo, FondoIluminado, r);
            Arco(i * paso, paso, rIn, rOut, fondo, Mathf.Max(actual ? 0.55f : 0.12f, r));

            // Franja de color por fuera; mas ancha en el sector iluminado.
            Color acento = o.acento;
            acento.a = Mathf.Lerp(actual ? 0.95f : 0.5f, 1f, r);
            Arco(i * paso, paso, rOut + 0.002f, rOut + 0.002f + AnchoCategoria * (1f + r), acento, 0f);

            Vector3 centroIcono = Polar(i * paso, RadioIcono + sale, -0.001f);
            Color tinta = Color.Lerp(o.icono == Icono.Ninguno ? TextoClaro : o.acento, TextoOscuro, r);
            DibujarIcono(o.icono, centroIcono, TamIcono * (1f + 0.15f * r), tinta);

            if (o.miniatura != null)
            {
                o.miniatura.localPosition = Polar(i * paso, RadioIcono + sale, -0.025f);
                o.miniatura.localRotation = Quaternion.Euler(-20f, Time.time * 45f + i * 40f, 0f);
                o.miniatura.localScale = Vector3.one * (1f + 0.25f * r);
            }

            o.etiqueta.transform.localPosition = Polar(i * paso, RadioEtiqueta + sale, -0.003f);
            if (o.valor != null) o.etiqueta.text = Etiqueta(o);
            o.etiqueta.color = Color.Lerp(TextoClaro, TextoOscuro, r);
        }

        Circulo(Vector3.zero, RadioCentro, enCentro ? FondoActual : FondoCentro, enCentro ? 0.55f : 0.18f, true);

        if (iluminada >= 0)
        {
            titulo.text = opciones[iluminada].texto.Replace("  >", "");
            subtitulo.text = opciones[iluminada].categoria;
        }
        else if (enCentro && nivel == Nivel.Principal)
        {
            titulo.text = "Cerrar";
            subtitulo.text = "PELLIZCA PARA CERRAR";
        }
        else if (nivel == Nivel.Plantas)
        {
            titulo.text = "< Volver";
            subtitulo.text = "ELEGIDA: " + Bonito(Seleccion.Planta).ToUpper();
        }
        else if (nivel == Nivel.Ajustes)
        {
            titulo.text = "< Volver";
            subtitulo.text = "AJUSTES";
        }
        else if (nivel == Nivel.Moverse)
        {
            titulo.text = "< Volver";
            subtitulo.text = Invernadero.Activo ? "INVERNADERO" : "SALA REAL";
        }
        else
        {
            titulo.text = Seleccion.Modo == ModoMano.Semilla ? Bonito(Seleccion.Planta) : Seleccion.Modo.ToString();
            subtitulo.text = "EN LA MANO";
        }

        malla.Clear();
        malla.SetVertices(v);
        malla.SetColors(c);
        malla.SetUVs(0, uv);
        malla.SetUVs(1, uv2);
        malla.SetTriangles(t, 0);
        malla.RecalculateBounds();
    }

    // Iconos planos hechos con formas simples, centrados en 'p' y de unos 's' metros.
    void DibujarIcono(Icono icono, Vector3 p, float s, Color col)
    {
        switch (icono)
        {
            case Icono.Gota:
                Circulo(p + new Vector3(0f, -0.12f * s, 0f), 0.28f * s, col, 0f, false);
                Tri(p + new Vector3(0f, 0.44f * s, 0f), p + new Vector3(-0.265f * s, -0.03f * s, 0f), p + new Vector3(0.265f * s, -0.03f * s, 0f), col);
                break;
            case Icono.Tijeras:
                Anillo(p + new Vector3(-0.17f * s, -0.3f * s, 0f), 0.07f * s, 0.13f * s, col);
                Anillo(p + new Vector3(0.17f * s, -0.3f * s, 0f), 0.07f * s, 0.13f * s, col);
                Barra(p + new Vector3(-0.1f * s, -0.2f * s, 0f), p + new Vector3(0.24f * s, 0.46f * s, 0f), 0.085f * s, col);
                Barra(p + new Vector3(0.1f * s, -0.2f * s, 0f), p + new Vector3(-0.24f * s, 0.46f * s, 0f), 0.085f * s, col);
                break;
            case Icono.Mover:
                // Cruz con cuatro flechas.
                Barra(p + new Vector3(-0.3f * s, 0f, 0f), p + new Vector3(0.3f * s, 0f, 0f), 0.075f * s, col);
                Barra(p + new Vector3(0f, -0.3f * s, 0f), p + new Vector3(0f, 0.3f * s, 0f), 0.075f * s, col);
                Tri(p + new Vector3(0f, 0.46f * s, 0f), p + new Vector3(-0.14f * s, 0.28f * s, 0f), p + new Vector3(0.14f * s, 0.28f * s, 0f), col);
                Tri(p + new Vector3(0f, -0.46f * s, 0f), p + new Vector3(0.14f * s, -0.28f * s, 0f), p + new Vector3(-0.14f * s, -0.28f * s, 0f), col);
                Tri(p + new Vector3(0.46f * s, 0f, 0f), p + new Vector3(0.28f * s, 0.14f * s, 0f), p + new Vector3(0.28f * s, -0.14f * s, 0f), col);
                Tri(p + new Vector3(-0.46f * s, 0f, 0f), p + new Vector3(-0.28f * s, -0.14f * s, 0f), p + new Vector3(-0.28f * s, 0.14f * s, 0f), col);
                break;
            case Icono.Brote:
                Brote(p, s, col);
                break;
            case Icono.Semilla:
                Elipse(p + new Vector3(-0.08f * s, -0.1f * s, 0f), 0.17f * s, 0.27f * s, -35f, col);
                Barra(p + new Vector3(0.12f * s, 0.16f * s, 0f), p + new Vector3(0.38f * s, 0.4f * s, 0f), 0.045f * s, col);
                Barra(p + new Vector3(0.22f * s, 0.02f * s, 0f), p + new Vector3(0.46f * s, 0.22f * s, 0f), 0.045f * s, col);
                break;
            case Icono.Auto:
                Anillo(p, 0.4f * s, 0.47f * s, col);
                Brote(p + new Vector3(0f, -0.02f * s, 0f), s * 0.6f, col);
                break;
            case Icono.Pasos:
                // Dos huellas de pie, una adelantada.
                Elipse(p + new Vector3(-0.17f * s, -0.16f * s, 0f), 0.12f * s, 0.21f * s, -8f, col);
                Circulo(p + new Vector3(-0.2f * s, 0.12f * s, 0f), 0.075f * s, col, 0f, false);
                Elipse(p + new Vector3(0.17f * s, 0.06f * s, 0f), 0.12f * s, 0.21f * s, 8f, col);
                Circulo(p + new Vector3(0.2f * s, 0.34f * s, 0f), 0.075f * s, col, 0f, false);
                break;
            case Icono.Engranaje:
                Anillo(p, 0.15f * s, 0.31f * s, col);
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f;
                    var d = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                    Barra(p + d * (0.27f * s), p + d * (0.43f * s), 0.11f * s, col);
                }
                break;
        }
    }

    void Brote(Vector3 p, float s, Color col)
    {
        Barra(p + new Vector3(-0.3f * s, -0.42f * s, 0f), p + new Vector3(0.3f * s, -0.42f * s, 0f), 0.06f * s, col);
        Barra(p + new Vector3(0f, -0.42f * s, 0f), p + new Vector3(0f, 0.14f * s, 0f), 0.065f * s, col);
        Elipse(p + new Vector3(-0.17f * s, 0.1f * s, 0f), 0.2f * s, 0.09f * s, 30f, col);
        Elipse(p + new Vector3(0.17f * s, 0.24f * s, 0f), 0.2f * s, 0.09f * s, -30f, col);
    }

    // Sector de corona entre rIn y rOut centrado en 'centro' (radianes, 0 = arriba, sentido horario).
    void Arco(float centro, float ancho, float rIn, float rOut, Color color, float borde)
    {
        int b = v.Count;
        for (int k = 0; k <= PasosArco; k++)
        {
            float f = k / (float)PasosArco;
            float a = centro - ancho * 0.5f + ancho * f;
            var dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
            // El hueco entre sectores es de anchura constante (no un angulo fijo).
            var lado = new Vector3(dir.y, -dir.x, 0f) * (Hueco * 0.5f) * (k == 0 ? 1f : (k == PasosArco ? -1f : 0f));
            Vert(dir * rIn + lado, new Vector2(0f, f), color, borde);
            Vert(dir * rOut + lado, new Vector2(1f, f), color, borde);
            if (k > 0)
            {
                int p = b + (k - 1) * 2;
                t.Add(p); t.Add(p + 1); t.Add(p + 3);
                t.Add(p); t.Add(p + 3); t.Add(p + 2);
            }
        }
    }

    // Circulo. Con 'contorno', uv.x va de 0.5 (centro) a 1 (borde): solo el contorno lleva borde y
    // suavizado. Sin el, uv fijo: relleno liso (iconos).
    void Circulo(Vector3 centro, float radio, Color color, float borde, bool contorno)
    {
        Elipse(centro, radio, radio, 0f, color, borde, contorno);
    }

    void Elipse(Vector3 centro, float rx, float ry, float grados, Color color)
    {
        Elipse(centro, rx, ry, grados, color, 0f, false);
    }

    void Elipse(Vector3 centro, float rx, float ry, float grados, Color color, float borde, bool contorno)
    {
        int b = v.Count;
        var giro = Quaternion.Euler(0f, 0f, -grados);
        var liso = new Vector2(0.5f, 0.5f);
        Vert(centro, liso, color, borde);
        int pasos = contorno ? PasosCirculo : 20;
        for (int k = 0; k <= pasos; k++)
        {
            float a = k * 2f * Mathf.PI / pasos;
            Vert(centro + giro * new Vector3(Mathf.Sin(a) * rx, Mathf.Cos(a) * ry, 0f), contorno ? new Vector2(1f, 0.5f) : liso, color, borde);
            if (k > 0) { t.Add(b); t.Add(b + k); t.Add(b + k + 1); }
        }
    }

    void Anillo(Vector3 centro, float rIn, float rOut, Color color)
    {
        int b = v.Count;
        var liso = new Vector2(0.5f, 0.5f);
        const int pasos = 24;
        for (int k = 0; k <= pasos; k++)
        {
            float a = k * 2f * Mathf.PI / pasos;
            var dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
            Vert(centro + dir * rIn, liso, color, 0f);
            Vert(centro + dir * rOut, liso, color, 0f);
            if (k > 0)
            {
                int p = b + (k - 1) * 2;
                t.Add(p); t.Add(p + 1); t.Add(p + 3);
                t.Add(p); t.Add(p + 3); t.Add(p + 2);
            }
        }
    }

    void Barra(Vector3 a, Vector3 b, float grosor, Color color)
    {
        Vector3 d = b - a;
        if (d.sqrMagnitude < 1e-12f) return;
        Vector3 lado = new Vector3(-d.y, d.x, 0f).normalized * (grosor * 0.5f);
        int i = v.Count;
        var liso = new Vector2(0.5f, 0.5f);
        Vert(a - lado, liso, color, 0f);
        Vert(a + lado, liso, color, 0f);
        Vert(b + lado, liso, color, 0f);
        Vert(b - lado, liso, color, 0f);
        t.Add(i); t.Add(i + 1); t.Add(i + 2);
        t.Add(i); t.Add(i + 2); t.Add(i + 3);
    }

    void Tri(Vector3 a, Vector3 b, Vector3 d, Color color)
    {
        int i = v.Count;
        var liso = new Vector2(0.5f, 0.5f);
        Vert(a, liso, color, 0f);
        Vert(b, liso, color, 0f);
        Vert(d, liso, color, 0f);
        t.Add(i); t.Add(i + 1); t.Add(i + 2);
    }

    void Vert(Vector3 pos, Vector2 coord, Color color, float borde)
    {
        v.Add(pos);
        uv.Add(coord);
        c.Add(color);
        uv2.Add(new Vector2(borde, 0f));
    }
}
