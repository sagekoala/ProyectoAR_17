using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Hands;

// Menu radial con las manos, en tres niveles:
//   Principal (acciones, con iconos): Semillas (lanzar la planta elegida), Regar, Podar,
//   Plantas > y Ajustes > (abren los submenus).
//   Plantas (con una miniatura 3D de cada planta): Auto, Bonsai, Enredadera y los modelos que
//   esten en Resources/Plantas (ver docs/PLANTAS.md). Elegir una deja la mano en modo Semillas.
//   Ajustes: dificultad, escala de las plantas, oclusion, manos que tapan y ver la sala. Cada
//   pellizco pasa al valor siguiente y el menu sigue abierto (ver Ajustes).
// Manejo:
//   - Mira la palma de la mano IZQUIERDA: la rueda aparece delante de ti y se queda quieta.
//   - Lleva la punta del indice DERECHO hacia un sector: se ilumina (centro = zona muerta).
//   - Pellizca con la derecha para elegir. En "Plantas >" y "Ajustes >" tambien basta con
//     quedarse encima un momento. En un submenu, pellizcar en el centro vuelve atras.
//   - Cerrar o girar la mano izquierda cierra el menu (y elige lo iluminado, si es una accion
//     o una planta; los ajustes solo cambian con el pellizco).
// Dibujo: una malla generada cada frame (sectores translucidos con borde e iconos planos) con
// Resources/MenuRadial (shader ProyectoAR/MenuRadial), textos TextMeshPro y las miniaturas.
// No se abre con la partida terminada. Se crea solo al cargar la escena. Ver Seleccion.
// Log: [AR] menu
public class MenuRadial : MonoBehaviour
{
    // Medidas en metros.
    const float Distancia = 0.5f;         // delante de los ojos
    const float Bajada = 0.06f;           // un poco por debajo de la mirada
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
    const float EsperaSubmenu = 0.6f;     // segundos encima de "Plantas >" o "Ajustes >" para abrirlo
    const float PausaTrasCerrar = 0.6f;   // las manos no lanzan ni riegan justo despues de elegir

    static readonly Color Fondo = new Color(0.05f, 0.06f, 0.07f, 0.8f);
    static readonly Color FondoActual = new Color(0.12f, 0.26f, 0.16f, 0.9f);
    static readonly Color FondoIluminado = new Color(0.93f, 0.95f, 0.92f, 0.96f);
    static readonly Color FondoCentro = new Color(0.03f, 0.035f, 0.04f, 0.92f);
    static readonly Color Verde = new Color(0.42f, 0.86f, 0.48f, 1f);
    static readonly Color VerdeClaro = new Color(0.7f, 0.95f, 0.45f, 1f);
    static readonly Color Azul = new Color(0.38f, 0.7f, 1f, 1f);
    static readonly Color Naranja = new Color(1f, 0.62f, 0.25f, 1f);
    static readonly Color Gris = new Color(0.7f, 0.74f, 0.72f, 1f);
    static readonly Color TextoClaro = new Color(0.96f, 0.97f, 0.95f, 1f);
    static readonly Color TextoOscuro = new Color(0.06f, 0.07f, 0.08f, 1f);
    static readonly Color TextoTenue = new Color(0.75f, 0.78f, 0.76f, 0.85f);

    public static bool Abierto { get; private set; }
    // Abierto o recien cerrado: SeedThrower y Regadera esperan (el pellizco de elegir no lanza).
    public static bool Ocupado => Abierto || Time.time < libreDesde;
    static float libreDesde;

    enum Nivel { Principal, Plantas, Ajustes }
    enum Icono { Ninguno, Semilla, Gota, Tijeras, Brote, Auto, Engranaje }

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
    readonly List<Vector3> v = new List<Vector3>();
    readonly List<Color> c = new List<Color>();
    readonly List<Vector2> uv = new List<Vector2>();
    readonly List<Vector2> uv2 = new List<Vector2>();
    readonly List<int> t = new List<int>();

    Nivel nivel;
    Transform rueda;
    Mesh malla;
    TextMeshPro titulo, subtitulo, ayuda;
    Material material;
    int iluminada = -1;
    float iluminadaDesde;
    float abiertoEn;
    bool esperarSoltarPalma;
    bool pellizcoAntes;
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
        bool palma = GestureRecognizer.Izquierda == Gesto.Palma;
        if (!palma) esperarSoltarPalma = false;
        bool quiere = cam != null && palma && !esperarSoltarPalma && !Partida.Terminada;

        bool pellizco = GestureRecognizer.Derecha == Gesto.Pellizco;
        bool pellizcoNuevo = pellizco && !pellizcoAntes;
        pellizcoAntes = pellizco;

        if (quiere && !Abierto) Abrir(cam);
        else if (!quiere && Abierto) { Cerrar(true); return; }
        if (!Abierto) return;

        int antes = iluminada;
        iluminada = OpcionApuntada(out bool enCentro);
        if (iluminada != antes) iluminadaDesde = Time.time;

        if (pellizcoNuevo)
        {
            if (iluminada >= 0) { Activar(opciones[iluminada]); if (!Abierto) return; }
            else if (enCentro && nivel != Nivel.Principal) CambiarNivel(Nivel.Principal);
        }
        else if (iluminada >= 0 && AbreSubmenu(opciones[iluminada]) && Time.time - iluminadaDesde >= EsperaSubmenu)
        {
            CambiarNivel(opciones[iluminada].submenu);
        }

        Animar(Time.deltaTime);
        Dibujar();
    }

    void Abrir(Camera cam)
    {
        var ct = cam.transform;
        posRueda = ct.position + ct.forward * Distancia - ct.up * Bajada;
        rotRueda = Quaternion.LookRotation(posRueda - ct.position, ct.up);
        Abierto = true;
        CambiarNivel(Nivel.Principal);
        Debug.Log("[AR] menu: abierto");
    }

    void CambiarNivel(Nivel nuevo)
    {
        nivel = nuevo;
        Construir();
        abiertoEn = Time.time;
        iluminada = -1;
        iluminadaDesde = Time.time;
        Debug.Log("[AR] menu: nivel " + nivel + " (" + opciones.Count + " opciones)");
    }

    void Activar(Opcion o)
    {
        if (AbreSubmenu(o)) { CambiarNivel(o.submenu); return; }
        Debug.Log("[AR] menu: elegido " + o.nombre);
        if (o.seQueda) { o.elegir(); return; }
        o.elegir();
        esperarSoltarPalma = true; // no se vuelve a abrir hasta bajar la palma izquierda
        Cerrar(false);
    }

    void Cerrar(bool elegirIluminada)
    {
        Abierto = false;
        libreDesde = Time.time + PausaTrasCerrar;
        if (elegirIluminada && iluminada >= 0 && iluminada < opciones.Count
            && !AbreSubmenu(opciones[iluminada]) && !opciones[iluminada].seQueda)
        {
            Debug.Log("[AR] menu: elegido " + opciones[iluminada].nombre + " (al cerrar la mano)");
            opciones[iluminada].elegir();
        }
        if (rueda != null) Destroy(rueda.gameObject);
        rueda = null;
        iluminada = -1;
        Debug.Log("[AR] menu: cerrado");
    }

    // ---------- opciones ----------

    void Construir()
    {
        if (rueda != null) Destroy(rueda.gameObject);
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
                nombre = "Plantas", texto = "Plantas  >", categoria = "ELEGIR PLANTA",
                acento = VerdeClaro, icono = Icono.Brote, submenu = Nivel.Plantas,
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
        }

        rueda = new GameObject("Rueda").transform;
        rueda.SetParent(transform, false);
        rueda.SetPositionAndRotation(posRueda, rotRueda);

        var forma = new GameObject("Forma");
        forma.transform.SetParent(rueda, false);
        malla = new Mesh { name = "MenuRadial" };
        malla.MarkDynamic();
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
            o.etiqueta = Texto(rueda, 0.1f, 0.05f, Mathf.Min(arco * 0.92f, 0.085f), o.valor != null ? 0.045f : 0.03f, true);
            o.etiqueta.text = Etiqueta(o);
            if (o.vista != null)
            {
                o.miniatura = PlantaModelo.Vista(o.vista, TamVista);
                if (o.miniatura != null)
                {
                    o.miniatura.SetParent(rueda, false);
                    o.miniatura.localPosition = Polar(i * paso, RadioIcono, -0.025f);
                }
            }
        }

        titulo = Texto(rueda, 0.15f, 0.07f, RadioCentro * 1.8f, 0.03f, true);
        titulo.transform.localPosition = new Vector3(0f, 0.008f, -0.003f);
        subtitulo = Texto(rueda, 0.06f, 0.035f, RadioCentro * 1.7f, 0.018f, false);
        subtitulo.transform.localPosition = new Vector3(0f, -0.02f, -0.003f);
        subtitulo.color = TextoTenue;
        subtitulo.characterSpacing = 6f;
        ayuda = Texto(rueda, 0.075f, 0.05f, 0.45f, 0.02f, false);
        ayuda.transform.localPosition = new Vector3(0f, -(RadioExterior + 0.032f), -0.003f);
        ayuda.color = TextoTenue;
        ayuda.text = nivel == Nivel.Principal ? "Apunta con el indice derecho y pellizca"
                   : nivel == Nivel.Plantas ? "Apunta y pellizca  -  pellizca en el centro para volver"
                   : "Pellizca para cambiar  -  pellizca en el centro para volver";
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

    static TextMeshPro Texto(Transform padre, float tamMax, float tamMin, float ancho, float alto, bool negrita)
    {
        var tx = new GameObject("Texto").AddComponent<TextMeshPro>();
        tx.transform.SetParent(padre, false);
        tx.enableAutoSizing = true;
        tx.fontSizeMax = tamMax;
        tx.fontSizeMin = tamMin;
        tx.alignment = TextAlignmentOptions.Center;
        tx.rectTransform.sizeDelta = new Vector2(ancho, alto);
        tx.fontStyle = negrita ? FontStyles.Bold : FontStyles.Normal;
        tx.color = TextoClaro;
        return tx;
    }

    static Vector3 Polar(float angulo, float radio, float z)
    {
        return new Vector3(Mathf.Sin(angulo) * radio, Mathf.Cos(angulo) * radio, z);
    }

    // Sector al que apunta el indice derecho, o -1. 'enCentro' = el indice esta en la zona muerta.
    int OpcionApuntada(out bool enCentro)
    {
        enCentro = false;
        var manos = RealidadMeta.Manos();
        if (manos == null || !manos.rightHand.isTracked) return -1;
        if (!RealidadMeta.Articulacion(manos.rightHand, XRHandJointID.IndexTip, out Vector3 punta)) return -1;

        Vector3 local = rueda.InverseTransformPoint(punta); // ya en medidas de la rueda (incluye su escala)
        if (Mathf.Abs(local.z) > ProfundidadMax) return -1;
        var d = new Vector2(local.x, local.y);
        if (d.magnitude < ZonaMuerta) { enCentro = true; return -1; }

        float angulo = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; // 0 = arriba, sentido horario
        if (angulo < 0f) angulo += 360f;
        float sector = 360f / opciones.Count;
        return Mathf.RoundToInt(angulo / sector) % opciones.Count;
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
        rueda.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, s);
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

            // Franja de color; en "Plantas >" crece mientras se espera para abrir el submenu.
            float espera = AbreSubmenu(o) && i == iluminada ? Mathf.Clamp01((Time.time - iluminadaDesde) / EsperaSubmenu) : 0f;
            Color acento = o.acento;
            acento.a = Mathf.Lerp(actual ? 0.95f : 0.5f, 1f, r);
            Arco(i * paso, paso, rOut + 0.002f, rOut + 0.002f + AnchoCategoria * (1f + 2f * espera), acento, 0f);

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

        Circulo(Vector3.zero, RadioCentro, FondoCentro, 0.18f, true);

        if (iluminada >= 0)
        {
            titulo.text = opciones[iluminada].texto.Replace("  >", "");
            subtitulo.text = opciones[iluminada].categoria;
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
