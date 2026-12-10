using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Hands;

// Menu radial (como la rueda de armas de un shooter) para elegir planta o accion con las manos.
//   1. Mira la palma de la mano IZQUIERDA (gesto Palma): la rueda aparece delante de ti y se queda
//      quieta mientras este abierta.
//   2. Lleva la punta del indice DERECHO hacia un sector: se ilumina. En el centro hay una zona
//      muerta, como el stick de un mando.
//   3. Elige con un pellizco de la mano derecha, o cerrando/girando la mano izquierda.
//      Si no hay nada iluminado, se cierra sin cambiar nada.
// Opciones: Auto (segun superficie), Bonsai, Enredadera, los modelos que esten en
// Resources/Plantas (ver docs/PLANTAS.md), Regar y Podar. Ver Seleccion.
// Dibujo: una malla generada (sectores translucidos con borde) con Resources/MenuRadial
// (shader ProyectoAR/MenuRadial) y textos TextMeshPro. No se abre con la partida terminada.
// Se crea solo al cargar la escena.
// Log: [AR] menu
public class MenuRadial : MonoBehaviour
{
    // Medidas en metros.
    const float Distancia = 0.45f;        // delante de los ojos
    const float Bajada = 0.06f;           // un poco por debajo de la mirada
    const float RadioInterior = 0.065f;
    const float RadioExterior = 0.155f;
    const float RadioCentro = 0.055f;
    const float AnchoCategoria = 0.006f;  // franja de color por fuera de cada sector
    const float Hueco = 0.0035f;          // separacion entre sectores
    const float Resalte = 0.012f;         // lo que sale hacia fuera el sector iluminado
    const float ZonaMuerta = 0.035f;
    const float ProfundidadMax = 0.25f;   // distancia del indice al plano de la rueda
    const int PasosArco = 12;
    const int PasosCirculo = 48;
    const float DuracionApertura = 0.15f;
    const float DuracionResalte = 0.08f;
    const float PausaTrasCerrar = 0.6f;   // las manos no lanzan ni riegan justo despues de elegir

    static readonly Color Fondo = new Color(0.05f, 0.06f, 0.07f, 0.78f);
    static readonly Color FondoActual = new Color(0.12f, 0.28f, 0.16f, 0.88f);
    static readonly Color FondoIluminado = new Color(0.93f, 0.95f, 0.92f, 0.96f);
    static readonly Color FondoCentro = new Color(0.03f, 0.035f, 0.04f, 0.9f);
    static readonly Color ColorPlanta = new Color(0.42f, 0.86f, 0.48f, 1f);
    static readonly Color ColorAccion = new Color(0.38f, 0.7f, 1f, 1f);
    static readonly Color TextoClaro = new Color(0.96f, 0.97f, 0.95f, 1f);
    static readonly Color TextoOscuro = new Color(0.06f, 0.07f, 0.08f, 1f);
    static readonly Color TextoTenue = new Color(0.75f, 0.78f, 0.76f, 0.85f);

    public static bool Abierto { get; private set; }
    // Abierto o recien cerrado: SeedThrower y Regadera esperan (el pellizco de elegir no lanza).
    public static bool Ocupado => Abierto || Time.time < libreDesde;
    static float libreDesde;

    class Opcion
    {
        public string nombre;       // como lo guarda Seleccion
        public string texto;        // como se ve en la rueda
        public string categoria;    // texto pequeno del centro
        public bool esAccion;
        public Action elegir;
        public Func<bool> esActual;
        public TextMeshPro etiqueta;
        public float resalte;       // 0..1 animado
    }

    readonly List<Opcion> opciones = new List<Opcion>();
    readonly List<Vector3> v = new List<Vector3>();
    readonly List<Color> c = new List<Color>();
    readonly List<Vector2> uv = new List<Vector2>();
    readonly List<Vector2> uv2 = new List<Vector2>();
    readonly List<int> t = new List<int>();

    Transform rueda;
    Mesh malla;
    TextMeshPro titulo, subtitulo, ayuda;
    Material material;
    int iluminada = -1;
    float abiertoEn;
    bool esperarSoltarPalma;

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

        if (quiere && !Abierto) Abrir(cam);
        else if (!quiere && Abierto) Cerrar(true);
        if (!Abierto) return;

        iluminada = OpcionApuntada();
        if (iluminada >= 0 && GestureRecognizer.Derecha == Gesto.Pellizco)
        {
            // Elegido con pellizco: no se vuelve a abrir hasta bajar la palma izquierda.
            esperarSoltarPalma = true;
            Cerrar(true);
            return;
        }

        Animar(Time.deltaTime);
        Dibujar();
    }

    void Abrir(Camera cam)
    {
        Construir();
        Abierto = true;
        abiertoEn = Time.time;
        iluminada = -1;

        // Fija en el mundo mientras esta abierta: delante de los ojos, de cara a la camara.
        var ct = cam.transform;
        Vector3 pos = ct.position + ct.forward * Distancia - ct.up * Bajada;
        rueda.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - ct.position, ct.up));
        rueda.gameObject.SetActive(true);
        Debug.Log("[AR] menu: abierto (" + opciones.Count + " opciones)");
    }

    void Cerrar(bool elegir)
    {
        Abierto = false;
        libreDesde = Time.time + PausaTrasCerrar;
        if (rueda != null) rueda.gameObject.SetActive(false);
        if (elegir && iluminada >= 0 && iluminada < opciones.Count)
        {
            Debug.Log("[AR] menu: elegido " + opciones[iluminada].nombre);
            opciones[iluminada].elegir();
        }
        else
        {
            Debug.Log("[AR] menu: cerrado sin elegir");
        }
        iluminada = -1;
    }

    // Rehace la rueda cada vez que se abre: asi aparecen los modelos que se hayan anadido.
    void Construir()
    {
        if (rueda != null) Destroy(rueda.gameObject);
        opciones.Clear();

        AnadirPlanta(Seleccion.Auto, "Auto", "SEGUN SUPERFICIE");
        AnadirPlanta("Bonsai", "Bonsai", "PLANTA");
        AnadirPlanta("Enredadera", "Enredadera", "PLANTA");
        foreach (var m in PlantaModelo.Modelos)
            if (PlantaModelo.Hay(m)) AnadirPlanta(m, Bonito(m), "PLANTA");
        AnadirModo("Regar", ModoMano.Regar);
        AnadirModo("Podar", ModoMano.Podar);

        rueda = new GameObject("Rueda").transform;
        rueda.SetParent(transform, false);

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

        float medio = (RadioInterior + RadioExterior) * 0.5f;
        float arco = 2f * Mathf.PI * medio / opciones.Count;
        foreach (var o in opciones)
            o.etiqueta = Texto(rueda, 0.11f, 0.06f, Mathf.Min(arco * 0.92f, RadioExterior - RadioInterior), 0.035f, true);

        titulo = Texto(rueda, 0.16f, 0.08f, RadioCentro * 1.8f, 0.03f, true);
        titulo.transform.localPosition = new Vector3(0f, 0.006f, -0.003f);
        subtitulo = Texto(rueda, 0.07f, 0.05f, RadioCentro * 1.8f, 0.014f, false);
        subtitulo.transform.localPosition = new Vector3(0f, -0.019f, -0.003f);
        subtitulo.color = TextoTenue;
        subtitulo.characterSpacing = 8f;
        ayuda = Texto(rueda, 0.075f, 0.05f, 0.4f, 0.02f, false);
        ayuda.transform.localPosition = new Vector3(0f, -(RadioExterior + 0.03f), -0.003f);
        ayuda.color = TextoTenue;
        ayuda.text = "Apunta con el indice derecho  -  pellizca o cierra la mano izquierda";

        rueda.gameObject.SetActive(false);
    }

    static string Bonito(string modelo)
    {
        switch (modelo)
        {
            case "ArbustoFlores": return "Arbusto\nflorido";
            case "ArbustoBayas": return "Arbusto\nde bayas";
            case "CactusFlores": return "Cactus";
            default: return modelo;
        }
    }

    void AnadirPlanta(string planta, string texto, string categoria)
    {
        opciones.Add(new Opcion
        {
            nombre = planta,
            texto = texto,
            categoria = categoria,
            elegir = () => Seleccion.ElegirPlanta(planta),
            esActual = () => Seleccion.Modo == ModoMano.Semilla && Seleccion.Planta == planta
        });
    }

    void AnadirModo(string texto, ModoMano modo)
    {
        opciones.Add(new Opcion
        {
            nombre = texto,
            texto = texto,
            categoria = "ACCION",
            esAccion = true,
            elegir = () => Seleccion.ElegirModo(modo),
            esActual = () => Seleccion.Modo == modo
        });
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

    // Sector al que apunta el indice derecho, o -1 (zona muerta, lejos de la rueda o sin mano).
    int OpcionApuntada()
    {
        var manos = RealidadMeta.Manos();
        if (manos == null || !manos.rightHand.isTracked) return -1;
        if (!RealidadMeta.Articulacion(manos.rightHand, XRHandJointID.IndexTip, out Vector3 punta)) return -1;

        Vector3 local = rueda.InverseTransformPoint(punta);
        if (Mathf.Abs(local.z) > ProfundidadMax) return -1;
        var d = new Vector2(local.x, local.y);
        if (d.magnitude < ZonaMuerta) return -1;

        float angulo = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; // 0 = arriba, sentido horario
        if (angulo < 0f) angulo += 360f;
        float sector = 360f / opciones.Count;
        return Mathf.RoundToInt(angulo / sector) % opciones.Count;
    }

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
            float borde = Mathf.Max(actual ? 0.55f : 0.12f, r);
            Arco(i * paso, paso, rIn, rOut, fondo, borde);

            Color cat = o.esAccion ? ColorAccion : ColorPlanta;
            cat.a = Mathf.Lerp(actual ? 0.95f : 0.45f, 1f, r);
            Arco(i * paso, paso, rOut + 0.002f, rOut + 0.002f + AnchoCategoria, cat, 0f);

            float medio = (rIn + rOut) * 0.5f;
            o.etiqueta.transform.localPosition = new Vector3(Mathf.Sin(i * paso) * medio, Mathf.Cos(i * paso) * medio, -0.003f);
            o.etiqueta.text = o.texto;
            o.etiqueta.color = Color.Lerp(TextoClaro, TextoOscuro, r);
        }

        Circulo(RadioCentro, FondoCentro, 0.18f);

        if (iluminada >= 0)
        {
            titulo.text = opciones[iluminada].texto.Replace("\n", " ");
            subtitulo.text = opciones[iluminada].categoria;
        }
        else
        {
            titulo.text = Seleccion.Modo == ModoMano.Semilla ? Bonito(Seleccion.Planta).Replace("\n", " ") : Seleccion.Modo.ToString();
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
            v.Add(dir * rIn + lado); uv.Add(new Vector2(0f, f));
            v.Add(dir * rOut + lado); uv.Add(new Vector2(1f, f));
            c.Add(color); c.Add(color);
            uv2.Add(new Vector2(borde, 0f)); uv2.Add(new Vector2(borde, 0f));
            if (k > 0)
            {
                int p = b + (k - 1) * 2;
                t.Add(p); t.Add(p + 1); t.Add(p + 3);
                t.Add(p); t.Add(p + 3); t.Add(p + 2);
            }
        }
    }

    // Circulo central. uv.x va de 0.5 (centro) a 1 (borde) para que solo el contorno tenga borde.
    void Circulo(float radio, Color color, float borde)
    {
        int b = v.Count;
        v.Add(Vector3.zero); uv.Add(new Vector2(0.5f, 0.5f)); c.Add(color); uv2.Add(new Vector2(borde, 0f));
        for (int k = 0; k <= PasosCirculo; k++)
        {
            float a = k * 2f * Mathf.PI / PasosCirculo;
            v.Add(new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * radio);
            uv.Add(new Vector2(1f, 0.5f)); c.Add(color); uv2.Add(new Vector2(borde, 0f));
            if (k > 0) { t.Add(b); t.Add(b + k); t.Add(b + k + 1); }
        }
    }
}
