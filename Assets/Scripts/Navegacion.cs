using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

public enum MetodoNavegacion { Salto, Tirar, Mapa }

// Navegacion por el Invernadero con la mano IZQUIERDA (la derecha sigue con las herramientas).
// Tres metodos, a elegir en el menu (Moverse > Metodo); todos se hacen con un pellizco izquierdo:
//  - Salto (teletransporte): al pellizcar sale un arco de la mano. Apunta al suelo: un circulo
//    verde marca donde apareceras (rojo si no se puede: pared, mesa, bancal). Gira la muneca como
//    una llave para elegir hacia donde mirar al llegar (flecha del circulo). Suelta para saltar;
//    la vista se funde a negro un momento.
//  - Tirar del mundo: pellizca el aire y tira, como si fuera una cuerda: el mundo viene con tu
//    mano. Al soltar sigues un poco y frenas. Velocidad x1,5 / x2,5 / x4.
//  - Mapa (seleccion sobre plano): al pellizcar aparece una maqueta del invernadero (1:30) con tu
//    figurita justo bajo los dedos. Arrastrala hasta donde quieras ir y suelta: vas hasta alli
//    por el camino recto. La maqueta ensena tambien las plantas (verdes, marrones si tienen sed).
// Opciones: giro con la muneca al saltar, velocidad de tirar, vineta de comodidad (Vineta).
// La navegacion mueve el invernadero alrededor de ti (Invernadero.Colocar), nunca te saca de el.
// No hace nada fuera del invernadero, con el menu abierto o con una planta cogida en modo Mover
// (alli el pellizco izquierdo escala). Calculos en GeometriaNavegacion (con tests).
// Log: [AR] navegacion
public class Navegacion : MonoBehaviour
{
    // Salto
    const float VelocidadArco = 7f;         // m/s al salir de la mano: llega a unos 6 m
    const float Gravedad = 9.81f;
    const float PasoArco = 0.03f;           // s por tramo del arco
    const int MaxPasosArco = 70;
    const float GananciaGiro = 2f;          // grados de giro por grado de muneca
    const float NormalSuelo = 0.7f;         // y minima de la normal para poder caer ahi
    const float FundidoBajar = 0.12f;       // s hasta negro
    const float FundidoSubir = 0.2f;        // s de negro a ver
    const float RadioDestino = 0.25f;
    // Tirar
    static readonly float[] Ganancias = { 1.5f, 2.5f, 4f };
    const float SuavizadoVelocidad = 0.08f;
    const float FrenadoTirar = 0.35f;       // s de frenado al soltar
    const float VelocidadParada = 0.05f;    // m/s
    const float VinetaPorVelocidad = 0.35f; // intensidad de la vineta por m/s
    // Mapa
    const float EscalaMapa = 1f / 30f;
    const float BajoPellizco = 0.02f;       // el suelo de la maqueta queda un poco por debajo de los dedos
    const float AlturaMapaMax = 0.12f;      // dedos mas lejos de la maqueta: no se elige nada
    const float VelocidadViaje = 3.5f;      // m/s
    const float ViajeMin = 0.6f, ViajeMax = 2f;
    const float VinetaViaje = 0.7f;
    // Mano izquierda (como Manipulador)
    const float PellizcoCierra = 0.035f;
    const float PellizcoAbre = 0.05f;
    const float GraciaSinMano = 0.4f;
    const float BajadaHombro = 0.2f;
    const float LadoHombro = 0.17f;
    const float SuavizadoRayo = 0.05f;
    const float Ancho = 0.012f;

    static readonly Color ColorBien = new Color(0.42f, 0.86f, 0.48f, 0.9f);
    static readonly Color ColorMal = new Color(1f, 0.45f, 0.35f, 0.9f);
    static readonly Color ColorAgarre = new Color(0.38f, 0.7f, 1f, 0.9f);
    static readonly Color ColorTu = new Color(1f, 1f, 1f, 0.95f);
    static readonly Color ColorPlantaSana = new Color(0.3f, 0.85f, 0.35f, 1f);
    static readonly Color ColorPlantaSed = new Color(0.75f, 0.5f, 0.2f, 1f);
    static readonly Color ColorPlantaSeca = new Color(0.25f, 0.17f, 0.08f, 1f);
    static readonly Color ColorParedMapa = new Color(0.9f, 0.92f, 0.9f);

    public static MetodoNavegacion Metodo { get; private set; } = MetodoNavegacion.Salto;
    public static bool GiroConMuneca { get; private set; } = true;
    public static int Velocidad { get; private set; } = 1;   // indice en Ganancias
    public static bool ConVineta { get; private set; } = true;
    // El pellizco izquierdo es ahora de la navegacion (Manipulador no escala con el).
    public static bool Activa { get; private set; }

    enum Accion { Nada, Apuntando, Tirando, Mapa }

    Accion accion;
    // Mano izquierda.
    bool vista;
    Vector3 nudillo, pellizco, adelante;
    Quaternion giroMano;
    float dedos;
    bool pellizcando, pellizcoAntes;
    float vistaEn = -10f;
    bool hayDir;
    Vector3 dirSuave;
    // Salto.
    readonly List<Vector3> arco = new List<Vector3>();
    bool hayChoque, destinoValido;
    Vector3 destino;
    Quaternion giroMano0;
    float giroSalto;
    bool saltando, saltoHecho;
    float saltoDesde;
    Vector3 saltoDestinoLocal;
    float saltoGiro;
    // Tirar.
    Vector3 manoAntes;
    Vector3 velocidad;
    // Mapa.
    Transform mapa;
    Vector3 destinoMapa;     // coordenadas locales del invernadero
    bool destinoMapaValido;
    bool viajando;
    float viajeDesde, viajeDuracion;
    Vector3 posDesde, posHasta;
    Quaternion giroViaje;

    Mesh malla;
    MeshRenderer dibujo;
    Material opaco;
    readonly List<Vector3> v = new List<Vector3>();
    readonly List<Color> c = new List<Color>();
    readonly List<Vector2> uv = new List<Vector2>();
    readonly List<int> t = new List<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Navegacion");
        DontDestroyOnLoad(go);
        go.AddComponent<Navegacion>();
    }

    // ---------- ajustes (menu Moverse) ----------

    public static void SiguienteMetodo()
    {
        Metodo = (MetodoNavegacion)(((int)Metodo + 1) % 3);
        Debug.Log("[AR] navegacion: metodo " + Metodo);
    }

    public static void CambiarGiro()
    {
        GiroConMuneca = !GiroConMuneca;
        Debug.Log("[AR] navegacion: giro con la muneca " + GiroConMuneca);
    }

    public static void SiguienteVelocidad()
    {
        Velocidad = (Velocidad + 1) % Ganancias.Length;
        Debug.Log("[AR] navegacion: velocidad x" + Ganancias[Velocidad]);
    }

    public static void CambiarVineta()
    {
        ConVineta = !ConVineta;
        Debug.Log("[AR] navegacion: vineta " + ConVineta);
    }

    public static string TextoMetodo => Metodo switch
    {
        MetodoNavegacion.Tirar => "Tirar",
        MetodoNavegacion.Mapa => "Mapa",
        _ => "Salto",
    };

    public static string TextoVelocidad => Velocidad switch
    {
        0 => "Lenta",
        2 => "Rapida",
        _ => "Media",
    };

    // ---------- bucle ----------

    void OnEnable() { Invernadero.LugarCambiado += Parar; }
    void OnDisable() { Invernadero.LugarCambiado -= Parar; }

    void Start()
    {
        var mat = Resources.Load<Material>("MenuRadial");
        if (mat == null) Debug.LogError("[AR] navegacion: falta Resources/MenuRadial, no se veran el arco ni las marcas");
        opaco = Resources.Load<Material>("SeedMat");

        var forma = new GameObject("Dibujo");
        forma.transform.SetParent(transform, false);
        malla = new Mesh { name = "Navegacion" };
        malla.MarkDynamic();
        forma.AddComponent<MeshFilter>().sharedMesh = malla;
        dibujo = forma.AddComponent<MeshRenderer>();
        dibujo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        dibujo.receiveShadows = false;
        dibujo.sharedMaterial = mat;
        dibujo.enabled = false;
    }

    void Update()
    {
        LeerMano(RealidadMeta.Manos());
        bool empieza = pellizcando && !pellizcoAntes;
        pellizcoAntes = pellizcando;

        var cam = Camera.main;
        if (!Invernadero.Activo || cam == null || Invernadero.Raiz == null)
        {
            if (accion != Accion.Nada || viajando || saltando) Parar();
            Vineta.Intensidad = 0f;
            Vineta.Fundido = 0f;
            if (dibujo != null) dibujo.enabled = false;
            return;
        }

        float vineta = 0f;
        Saltar(cam);
        Viajar(cam, ref vineta);

        if (accion == Accion.Nada)
        {
            bool libre = !MenuRadial.Ocupado && !Manipulador.Sujetando && !viajando && !saltando;
            if (libre && empieza && vista) Empezar(cam);
        }
        else if (MenuRadial.Abierto)
        {
            Terminar(cam, true);
        }
        else if (!pellizcando)
        {
            Terminar(cam, false);
        }
        else
        {
            Seguir(cam, ref vineta);
        }

        if (accion == Accion.Nada && !viajando) Frenar(cam, ref vineta);

        Activa = accion != Accion.Nada;
        if (vineta > 0.02f) Sonidos.Viento(vineta / VinetaViaje); // aire al deslizarse
        Vineta.Intensidad = ConVineta ? vineta : 0f;
        Dibujar(cam);
    }

    // Lo deja todo quieto (al cambiar de lugar o salir del invernadero).
    void Parar()
    {
        accion = Accion.Nada;
        Activa = false;
        viajando = false;
        saltando = false;
        velocidad = Vector3.zero;
        Vineta.Fundido = 0f;
        Vineta.Intensidad = 0f;
        if (mapa != null) mapa.gameObject.SetActive(false);
    }

    // ---------- mano izquierda ----------

    void LeerMano(XRHandSubsystem manos)
    {
        bool ahora = manos != null && LeerIzquierda(manos.leftHand);
        vista = ahora;
        if (ahora)
        {
            vistaEn = Time.time;
            pellizcando = pellizcando ? dedos < PellizcoAbre : dedos < PellizcoCierra;
        }
        else if (Time.time - vistaEn > GraciaSinMano)
        {
            pellizcando = false;
        }
    }

    bool LeerIzquierda(XRHand mano)
    {
        if (!mano.isTracked) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.Wrist, out Vector3 muneca)) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.ThumbTip, out Vector3 pulgar)) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.IndexTip, out Vector3 indice)) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.IndexProximal, out Vector3 iBase)) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.MiddleProximal, out Vector3 mBase)) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.LittleProximal, out Vector3 lBase)) return false;

        Vector3 hacia = mBase - muneca;
        // En la mano izquierda cross(menique, indice) apunta al dorso (al reves que en la derecha).
        Vector3 dorso = -Vector3.Cross(iBase - muneca, lBase - muneca);
        if (hacia.sqrMagnitude < 1e-8f || dorso.sqrMagnitude < 1e-8f) return false;

        nudillo = iBase;
        pellizco = (pulgar + indice) * 0.5f;
        dedos = Vector3.Distance(pulgar, indice);
        adelante = hacia.normalized;
        giroMano = Quaternion.LookRotation(adelante, dorso.normalized);
        return true;
    }

    // ---------- acciones ----------

    void Empezar(Camera cam)
    {
        velocidad = Vector3.zero; // un pellizco nuevo para la inercia de tirar
        switch (Metodo)
        {
            case MetodoNavegacion.Salto:
                accion = Accion.Apuntando;
                giroMano0 = giroMano;
                giroSalto = 0f;
                hayDir = false;
                break;
            case MetodoNavegacion.Tirar:
                accion = Accion.Tirando;
                manoAntes = pellizco;
                velocidad = Vector3.zero;
                break;
            case MetodoNavegacion.Mapa:
                accion = Accion.Mapa;
                AbrirMapa(cam);
                Sonidos.Sonar(Sonido.MapaAbrir, pellizco);
                break;
        }
        Debug.Log("[AR] navegacion: empieza " + Metodo);
    }

    void Seguir(Camera cam, ref float vineta)
    {
        switch (accion)
        {
            case Accion.Apuntando: Apuntar(cam); break;
            case Accion.Tirando: Tirar(cam, ref vineta); break;
            case Accion.Mapa: ElegirEnMapa(); break;
        }
    }

    void Terminar(Camera cam, bool cancelar)
    {
        var era = accion;
        accion = Accion.Nada;
        switch (era)
        {
            case Accion.Apuntando:
                if (!cancelar && hayChoque && destinoValido) EmpezarSalto();
                else
                {
                    if (!cancelar) Sonidos.Sonar(Sonido.Error);
                    Debug.Log("[AR] navegacion: salto cancelado" + (cancelar ? " (menu)" : hayChoque ? " (ahi no se puede)" : " (el arco no toca nada)"));
                }
                break;
            case Accion.Tirando:
                if (cancelar) velocidad = Vector3.zero;
                break;
            case Accion.Mapa:
                if (mapa != null) mapa.gameObject.SetActive(false);
                if (!cancelar && destinoMapaValido) EmpezarViaje(cam);
                else
                {
                    if (!cancelar) Sonidos.Sonar(Sonido.Error);
                    Debug.Log("[AR] navegacion: mapa sin destino");
                }
                break;
        }
    }

    // ---------- salto ----------

    void Apuntar(Camera cam)
    {
        var ct = cam.transform;
        Vector3 hombro = GeometriaManipulacion.Hombro(ct.position, ct.forward, ct.up, false, BajadaHombro, LadoHombro);
        Vector3 d = nudillo - hombro;
        if (d.sqrMagnitude < 1e-6f) { hayChoque = false; return; }
        d.Normalize();
        float k = 1f - Mathf.Exp(-Time.deltaTime / SuavizadoRayo);
        dirSuave = hayDir ? Vector3.Slerp(dirSuave, d, k).normalized : d;
        hayDir = true;

        hayChoque = Invernadero.Arco(nudillo, dirSuave * VelocidadArco, Gravedad, PasoArco, MaxPasosArco,
                                     arco, out destino, out Vector3 normal);
        destinoValido = hayChoque && normal.y > NormalSuelo && Invernadero.SueloLibre(destino);

        giroSalto = 0f;
        if (GiroConMuneca)
        {
            float muneca = GeometriaManipulacion.GiroAlrededor(giroMano * Quaternion.Inverse(giroMano0), adelante);
            giroSalto = Mathf.Clamp(-GananciaGiro * muneca, -180f, 180f);
        }
    }

    void EmpezarSalto()
    {
        saltando = true;
        saltoHecho = false;
        saltoDesde = Time.time;
        saltoDestinoLocal = Invernadero.Raiz.InverseTransformPoint(destino);
        saltoGiro = giroSalto;
        Sonidos.Sonar(Sonido.Salto);
    }

    // Fundido a negro, salto en el momento mas oscuro y vuelta a ver.
    void Saltar(Camera cam)
    {
        if (!saltando) return;
        float tiempo = Time.time - saltoDesde;
        if (tiempo < FundidoBajar)
        {
            Vineta.Fundido = tiempo / FundidoBajar;
            return;
        }
        if (!saltoHecho)
        {
            saltoHecho = true;
            var raiz = Invernadero.Raiz;
            Vector3 cabeza = cam.transform.position;
            GeometriaNavegacion.Teletransportar(raiz.position, raiz.rotation, cabeza, raiz.TransformPoint(saltoDestinoLocal),
                                                saltoGiro, out Vector3 pos, out Quaternion giro);
            Invernadero.Colocar(pos, giro, cabeza);
            Debug.Log("[AR] navegacion: salto a " + saltoDestinoLocal.ToString("0.0") + " girando " + saltoGiro.ToString("0") + " grados");
        }
        float vuelta = (tiempo - FundidoBajar) / FundidoSubir;
        Vineta.Fundido = 1f - Mathf.Clamp01(vuelta);
        if (vuelta >= 1f) saltando = false;
    }

    // ---------- tirar del mundo ----------

    void Tirar(Camera cam, ref float vineta)
    {
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        if (vista)
        {
            Vector3 delta = GeometriaNavegacion.Arrastre(manoAntes, pellizco, Ganancias[Velocidad]);
            manoAntes = pellizco;
            Mover(cam, delta);
            float k = 1f - Mathf.Exp(-dt / SuavizadoVelocidad);
            velocidad = Vector3.Lerp(velocidad, delta / dt, k);
        }
        vineta = Mathf.Max(vineta, velocidad.magnitude * VinetaPorVelocidad);
    }

    // Al soltar sigues un poco y frenas.
    void Frenar(Camera cam, ref float vineta)
    {
        if (velocidad.magnitude < VelocidadParada) { velocidad = Vector3.zero; return; }
        float dt = Time.deltaTime;
        velocidad = GeometriaNavegacion.Inercia(velocidad, dt, FrenadoTirar);
        Mover(cam, velocidad * dt);
        vineta = Mathf.Max(vineta, velocidad.magnitude * VinetaPorVelocidad);
    }

    static void Mover(Camera cam, Vector3 delta)
    {
        var raiz = Invernadero.Raiz;
        Invernadero.Colocar(raiz.position + delta, raiz.rotation, cam.transform.position);
    }

    // ---------- mapa ----------

    // La maqueta aparece con tu posicion justo bajo los dedos y orientada como el invernadero.
    void AbrirMapa(Camera cam)
    {
        if (mapa == null) ConstruirMapa();
        var raiz = Invernadero.Raiz;
        Vector3 tuLocal = raiz.InverseTransformPoint(cam.transform.position);
        tuLocal.y = 0f;
        Vector3 suelo = pellizco + Vector3.down * BajoPellizco;
        mapa.SetPositionAndRotation(suelo - raiz.rotation * (tuLocal * EscalaMapa), raiz.rotation);
        mapa.localScale = Vector3.one * EscalaMapa;
        mapa.gameObject.SetActive(true);
        destinoMapaValido = false;
    }

    void ElegirEnMapa()
    {
        if (mapa == null) return;
        Vector3 local = mapa.InverseTransformPoint(pellizco);
        float altura = Mathf.Abs(local.y) * EscalaMapa;
        local.y = 0f;
        destinoMapa = local;
        destinoMapaValido = altura < AlturaMapaMax + BajoPellizco &&
            GeometriaNavegacion.PuntoLibre(local, Invernadero.InteriorMin, Invernadero.InteriorMax, Invernadero.Obstaculos, 0.15f);
    }

    void EmpezarViaje(Camera cam)
    {
        var raiz = Invernadero.Raiz;
        Vector3 cabeza = cam.transform.position;
        Vector3 hasta = raiz.TransformPoint(destinoMapa);
        GeometriaNavegacion.Teletransportar(raiz.position, raiz.rotation, cabeza, hasta, 0f, out Vector3 pos, out Quaternion giro);
        posDesde = raiz.position;
        posHasta = pos;
        giroViaje = giro;
        float distancia = Vector3.Distance(posDesde, posHasta);
        viajeDuracion = Mathf.Clamp(distancia / VelocidadViaje, ViajeMin, ViajeMax);
        viajeDesde = Time.time;
        viajando = true;
        Sonidos.Sonar(Sonido.Viaje);
        Debug.Log("[AR] navegacion: viaje de " + distancia.ToString("0.0") + " m en " + viajeDuracion.ToString("0.0") + " s");
    }

    void Viajar(Camera cam, ref float vineta)
    {
        if (!viajando) return;
        float f = Mathf.Clamp01((Time.time - viajeDesde) / viajeDuracion);
        Vector3 pos = Vector3.Lerp(posDesde, posHasta, GeometriaNavegacion.Suave(f));
        Invernadero.Colocar(pos, giroViaje, cam.transform.position);
        vineta = Mathf.Max(vineta, VinetaViaje * Mathf.Sin(Mathf.PI * f));
        if (f >= 1f) viajando = false;
    }

    // Maqueta: suelo, bancales y mesas del plano del invernadero, y el borde de las paredes. Las
    // piezas van en coordenadas del invernadero; la escala la pone la raiz de la maqueta.
    void ConstruirMapa()
    {
        mapa = new GameObject("Mapa").transform;
        mapa.SetParent(transform, false);
        var bloque = new MaterialPropertyBlock();
        foreach (var pieza in Invernadero.Plano)
            CuboMapa(pieza.caja.centro, pieza.caja.giro, pieza.caja.mitad, pieza.color, bloque);

        float mx = Invernadero.Ancho / 2f, mz = Invernadero.Largo / 2f;
        const float alto = 0.3f, grueso = 0.06f;
        foreach (float lado in new[] { -1f, 1f })
        {
            CuboMapa(new Vector3(lado * mx, alto, 0f), Quaternion.identity, new Vector3(grueso, alto, mz), ColorParedMapa, bloque);
            CuboMapa(new Vector3(0f, alto, lado * mz), Quaternion.identity, new Vector3(mx, alto, grueso), ColorParedMapa, bloque);
        }
        mapa.gameObject.SetActive(false);
    }

    void CuboMapa(Vector3 centro, Quaternion giro, Vector3 mitad, Color color, MaterialPropertyBlock bloque)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(mapa, false);
        go.transform.localPosition = centro;
        go.transform.localRotation = giro;
        go.transform.localScale = mitad * 2f;
        var r = go.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (opaco == null) { r.enabled = false; return; }
        r.sharedMaterial = opaco;
        r.GetPropertyBlock(bloque);
        bloque.SetColor("_BaseColor", color);
        r.SetPropertyBlock(bloque);
    }

    // ---------- dibujo ----------

    void Dibujar(Camera cam)
    {
        v.Clear(); c.Clear(); uv.Clear(); t.Clear();
        Vector3 ojo = cam.transform.position;

        if (accion == Accion.Apuntando) DibujarSalto(cam, ojo);
        else if (accion == Accion.Tirando && vista) Anillo(pellizco, ojo - pellizco, 0.012f, 0.02f, ColorAgarre);
        else if (accion == Accion.Mapa && mapa != null) DibujarMapa(cam, ojo);

        if (dibujo == null) return;
        dibujo.enabled = v.Count > 0 && dibujo.sharedMaterial != null;
        if (!dibujo.enabled) return;
        malla.Clear();
        malla.SetVertices(v);
        malla.SetColors(c);
        malla.SetUVs(0, uv);
        malla.SetTriangles(t, 0);
        malla.RecalculateBounds();
    }

    void DibujarSalto(Camera cam, Vector3 ojo)
    {
        Color color = destinoValido ? ColorBien : ColorMal;
        // Arco a trazos.
        for (int i = 1; i < arco.Count; i += 2) Cinta(arco[i - 1], arco[i], Ancho * 0.5f, color, ojo);
        if (!hayChoque) return;

        Vector3 arriba = Vector3.up;
        Vector3 centro = destino + arriba * 0.01f;
        Anillo(centro, arriba, RadioDestino * 0.82f, RadioDestino, color);
        if (!destinoValido) return;

        // Flecha: hacia donde miraras al llegar.
        Vector3 frente = GeometriaManipulacion.AdelanteHorizontal(cam.transform.forward, cam.transform.up);
        frente = Quaternion.AngleAxis(giroSalto, Vector3.up) * frente;
        Vector3 lado = Vector3.Cross(Vector3.up, frente) * 0.09f;
        Tri(centro + frente * 0.2f, centro + frente * 0.04f - lado, centro + frente * 0.04f + lado, color);
    }

    void DibujarMapa(Camera cam, Vector3 ojo)
    {
        var raiz = Invernadero.Raiz;
        Vector3 arriba = mapa.up;
        const float sobre = 0.003f;

        // Plantas: verdes, marrones con sed, oscuras si estan secas.
        foreach (var s in Sed.Todas)
        {
            if (s == null || !s.isActiveAndEnabled) continue;
            Vector3 local = raiz.InverseTransformPoint(s.transform.position);
            Vector3 p = mapa.TransformPoint(new Vector3(local.x, Mathf.Max(0f, local.y), local.z)) + arriba * sobre;
            Color col = s.EstaSeca ? ColorPlantaSeca : Color.Lerp(ColorPlantaSed, ColorPlantaSana, Mathf.InverseLerp(0.1f, 0.6f, s.Agua));
            Disco(p, arriba, 0.006f, col);
        }

        // Tu: un triangulo mirando hacia donde miras.
        Vector3 tuLocal = raiz.InverseTransformPoint(cam.transform.position);
        Vector3 tu = mapa.TransformPoint(new Vector3(tuLocal.x, 0f, tuLocal.z)) + arriba * (sobre * 2f);
        Vector3 frente = GeometriaManipulacion.AdelanteHorizontal(cam.transform.forward, cam.transform.up);
        Vector3 lado = Vector3.Cross(Vector3.up, frente);
        Tri(tu + frente * 0.014f, tu - frente * 0.008f - lado * 0.008f, tu - frente * 0.008f + lado * 0.008f, ColorTu);

        // Destino y camino recto hasta el.
        Color color = destinoMapaValido ? ColorBien : ColorMal;
        Vector3 donde = mapa.TransformPoint(destinoMapa) + arriba * (sobre * 2f);
        Anillo(donde, arriba, 0.007f, 0.011f, color);
        if (destinoMapaValido) Cinta(tu, donde, 0.003f, color, ojo);
    }

    // Tira plana entre a y b, de cara a la camara.
    void Cinta(Vector3 a, Vector3 b, float ancho, Color color, Vector3 ojo)
    {
        Vector3 d = b - a;
        if (d.sqrMagnitude < 1e-10f) return;
        Vector3 lado = Vector3.Cross(d, ojo - (a + b) * 0.5f);
        if (lado.sqrMagnitude < 1e-10f) return;
        lado = lado.normalized * (ancho * 0.5f);
        int i = v.Count;
        Vert(a - lado, color); Vert(a + lado, color); Vert(b + lado, color); Vert(b - lado, color);
        t.Add(i); t.Add(i + 1); t.Add(i + 2);
        t.Add(i); t.Add(i + 2); t.Add(i + 3);
    }

    void Anillo(Vector3 centro, Vector3 normal, float rIn, float rOut, Color color)
    {
        if (normal.sqrMagnitude < 1e-8f) return;
        var giro = Mirando(normal);
        const int pasos = 32;
        int b = v.Count;
        for (int k = 0; k <= pasos; k++)
        {
            float a = k * 2f * Mathf.PI / pasos;
            var dir = giro * new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
            Vert(centro + dir * rIn, color);
            Vert(centro + dir * rOut, color);
            if (k > 0)
            {
                int p = b + (k - 1) * 2;
                t.Add(p); t.Add(p + 1); t.Add(p + 3);
                t.Add(p); t.Add(p + 3); t.Add(p + 2);
            }
        }
    }

    void Disco(Vector3 centro, Vector3 normal, float radio, Color color)
    {
        var giro = Mirando(normal);
        const int pasos = 12;
        int b = v.Count;
        Vert(centro, color);
        for (int k = 0; k <= pasos; k++)
        {
            float a = k * 2f * Mathf.PI / pasos;
            Vert(centro + giro * new Vector3(Mathf.Sin(a) * radio, Mathf.Cos(a) * radio, 0f), color);
            if (k > 0) { t.Add(b); t.Add(b + k); t.Add(b + k + 1); }
        }
    }

    // Giro cuyo eje Z es 'normal' (los circulos se dibujan en su plano XY).
    static Quaternion Mirando(Vector3 normal)
    {
        Vector3 n = normal.normalized;
        Vector3 arriba = Mathf.Abs(n.y) > 0.99f ? Vector3.forward : Vector3.up;
        return Quaternion.LookRotation(n, arriba);
    }

    void Tri(Vector3 a, Vector3 b, Vector3 d, Color color)
    {
        int i = v.Count;
        Vert(a, color); Vert(b, color); Vert(d, color);
        t.Add(i); t.Add(i + 1); t.Add(i + 2);
    }

    void Vert(Vector3 p, Color color)
    {
        v.Add(p);
        c.Add(color);
        uv.Add(new Vector2(0.5f, 0.5f));
    }
}
