using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Hands;

// Seleccionar y manipular plantas con las manos (modo Mover del menu radial):
//  - Seleccion por rayo: sale del hombro derecho (estimado desde la cabeza) y pasa por los
//    nudillos del indice derecho, asi no se mueve al juntar los dedos. La planta que toca se marca
//    con un anillo verde y su nombre.
//  - Pellizco derecho sobre la planta: la coges (anillo ambar).
//  - Trasladar: la planta se desliza hasta la superficie real a la que apuntas (rayos de
//    profundidad, RealidadMeta) y se orienta segun ella: de pie en suelo o mesa, hacia fuera en la
//    pared, colgando del techo. Si el rayo no toca nada, se queda donde estaba.
//  - Rotar: gira la muneca derecha alrededor del antebrazo (como una llave) y la planta gira
//    alrededor de su eje (x1,5).
//  - Escalar: con la planta cogida, pellizca tambien con la izquierda y separa o junta las manos
//    (x0,4 a x2,5). Mientras escalas la planta no se mueve ni gira.
//  - Soltar el pellizco derecho la deja donde esta.
// No hace nada con el menu abierto ni con la partida terminada. Se crea solo al cargar la escena.
// Calculos en GeometriaManipulacion (con tests). Log: [AR] mover
public class Manipulador : MonoBehaviour
{
    const float Alcance = 5f;               // m: las plantas mas lejanas no se eligen
    const float MargenCaja = 0.03f;         // m que se agranda la caja de cada planta para elegirla
    const float MargenPorMetro = 0.02f;     // y ademas esto por cada metro de distancia
    const float BajadaHombro = 0.2f;        // hombro respecto a la cabeza
    const float LadoHombro = 0.17f;
    const float SalidaRayo = 0.1f;          // el rayo de profundidad empieza delante de la mano para no chocar con ella
    const float LargoSinObjetivo = 2.5f;    // largo del rayo dibujado si no toca nada
    const float SuavizadoRayo = 0.05f;      // s, filtro de la direccion del rayo (temblor del tracking)
    const float SuavizadoPlanta = 0.08f;    // s, lo que tarda la planta en seguir al punto apuntado
    const float PegajosoApuntar = 0.25f;    // s que la planta sigue elegida si el rayo sale un momento
    const float PellizcoCierra = 0.035f;    // pulgar-indice (como SeedThrower y MenuRadial)
    const float PellizcoAbre = 0.05f;       // histeresis para soltar
    const float GraciaSinMano = 0.5f;       // s sin ver una mano antes de dar su pellizco por suelto
    const float GananciaGiro = 1.5f;        // grados de la planta por grado de la muneca
    const float EscalaMin = 0.4f;
    const float EscalaMax = 2.5f;
    const float AnchoRayo = 0.004f;
    const float AnchoAnillo = 0.008f;
    const int PasosAnillo = 40;
    // Lo minimo para que soltar una planta cuente como moverla (Tutorial): 5 cm, 10 grados o 0,05 de escala.
    const float MovidaMinima = 0.05f;
    const float GiroMinimo = 10f;
    const float EscalaMinimaCambio = 0.05f;

    // Para el Tutorial: se ha soltado una planta tras moverla, girarla o escalarla de verdad.
    public static event System.Action PlantaMovida;

    static readonly Color ColorRayo = new Color(1f, 1f, 1f, 0.35f);
    static readonly Color ColorApuntada = new Color(0.42f, 0.86f, 0.48f, 0.9f);
    static readonly Color ColorCogida = new Color(1f, 0.75f, 0.3f, 0.95f);
    static readonly Color ColorEscala = new Color(0.78f, 0.6f, 1f, 0.95f);

    enum Estado { Libre, Cogida, Escalando }

    // Hay una planta cogida: Navegacion no usa el pellizco izquierdo (aqui sirve para escalar).
    public static bool Sujetando { get; private set; }

    struct Mano
    {
        public bool vista;
        public Vector3 nudillo;     // base del indice: de aqui sale el rayo
        public Vector3 pellizco;    // entre las puntas del pulgar y el indice
        public float dedos;         // distancia entre esas puntas
        public Vector3 adelante;    // de la muneca hacia los dedos
        public Quaternion giro;     // orientacion de la mano (Z = adelante, Y = dorso)
    }

    Estado estadoActual = Estado.Libre;
    Estado estado
    {
        get => estadoActual;
        set { estadoActual = value; Sujetando = value != Estado.Libre; }
    }
    Mano der, izq;
    bool pellizcoDer, pellizcoIzq, pellizcoDerAntes;
    float derVistaEn = -10f, izqVistaEn = -10f;

    bool hayDir;
    Vector3 dirSuave;

    Manipulable apuntada;
    float apuntadaEn = -10f;
    Manipulable cogida;
    readonly List<Bounds> cajas = new List<Bounds>();

    // Estado al coger (o al terminar de escalar, para el giro).
    Quaternion rotPlanta0;
    Vector3 apoyo0;
    Quaternion rotMano0;
    float giroBase;
    // A donde va la planta.
    Vector3 posObjetivo;
    Vector3 apoyoObjetivo;
    float giro;
    string superficie = "?";
    float escala0, distManos0;
    Vector3 posAlCoger;
    float escalaAlCoger;

    Mesh malla;
    MeshRenderer dibujo;
    TextMeshPro etiqueta;
    readonly List<Vector3> v = new List<Vector3>();
    readonly List<Color> c = new List<Color>();
    readonly List<Vector2> uv = new List<Vector2>();
    readonly List<Vector2> uv2 = new List<Vector2>();
    readonly List<int> t = new List<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Manipulador");
        DontDestroyOnLoad(go);
        go.AddComponent<Manipulador>();
    }

    void Start()
    {
        // Este objeto queda en el origen sin girar: lo que se dibuja va en coordenadas del mundo.
        var mat = Resources.Load<Material>("MenuRadial");
        if (mat == null) Debug.LogError("[AR] mover: falta Resources/MenuRadial, no se veran el rayo ni el anillo");

        var forma = new GameObject("Dibujo");
        forma.transform.SetParent(transform, false);
        malla = new Mesh { name = "Manipulador" };
        malla.MarkDynamic();
        forma.AddComponent<MeshFilter>().sharedMesh = malla;
        dibujo = forma.AddComponent<MeshRenderer>();
        dibujo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        dibujo.receiveShadows = false;
        dibujo.sharedMaterial = mat;
        dibujo.enabled = false;

        var texto = new GameObject("Etiqueta");
        texto.transform.SetParent(transform, false);
        etiqueta = texto.AddComponent<TextMeshPro>();
        Letras.Aplicar(etiqueta, Letra.Negrita);
        etiqueta.fontSize = 0.35f;
        etiqueta.alignment = TextAlignmentOptions.Center;
        etiqueta.rectTransform.sizeDelta = new Vector2(1.4f, 0.3f);
        etiqueta.color = Color.white;
        texto.SetActive(false);
    }

    void Update()
    {
        LeerManos(RealidadMeta.Manos());
        bool empiezaPellizco = pellizcoDer && !pellizcoDerAntes;
        pellizcoDerAntes = pellizcoDer;

        var cam = Camera.main;
        if (cam == null || Seleccion.Modo != ModoMano.Mover || Partida.Terminada)
        {
            if (estado != Estado.Libre) Soltar(Partida.Terminada ? "partida terminada" : "otro modo");
            apuntada = null;
            Ocultar();
            return;
        }

        if (estado != Estado.Libre && cogida == null)
        {
            // Sed.QuitarTodas o el limite de plantas de cada tipo la han quitado.
            Debug.Log("[AR] mover: la planta cogida ha desaparecido");
            estado = Estado.Libre;
        }

        bool hayRayo = CalcularRayo(cam, out Vector3 origen, out Vector3 dir);

        if (estado == Estado.Libre)
        {
            // Con el menu abierto (o recien cerrado, con el pellizco de elegir aun puesto) la mano
            // derecha esta eligiendo en la rueda.
            if (MenuRadial.Ocupado || !hayRayo)
            {
                apuntada = null;
                Ocultar();
                return;
            }
            Apuntar(origen, dir);
            if (empiezaPellizco && apuntada != null) Coger(apuntada);
        }
        else
        {
            if (!pellizcoDer) Soltar("pellizco suelto");
            else if (estado == Estado.Cogida && pellizcoIzq && !Navegacion.Activa) EmpezarEscala();
            else if (estado == Estado.Escalando && !pellizcoIzq) TerminarEscala();

            if (estado == Estado.Cogida) Trasladar(cam, hayRayo, origen, dir);
            else if (estado == Estado.Escalando) Escalar();
        }

        Dibujar(cam);
    }

    // ---------- manos ----------

    void LeerManos(XRHandSubsystem manos)
    {
        bool vistaDer = manos != null && LeerMano(manos.rightHand, true, ref der);
        bool vistaIzq = manos != null && LeerMano(manos.leftHand, false, ref izq);
        der.vista = vistaDer;
        izq.vista = vistaIzq;

        // Si una mano se pierde un momento (la otra la tapa) su pellizco se mantiene un poco.
        if (vistaDer) { derVistaEn = Time.time; pellizcoDer = Pellizco(pellizcoDer, der.dedos); }
        else if (Time.time - derVistaEn > GraciaSinMano) pellizcoDer = false;
        if (vistaIzq) { izqVistaEn = Time.time; pellizcoIzq = Pellizco(pellizcoIzq, izq.dedos); }
        else if (Time.time - izqVistaEn > GraciaSinMano) pellizcoIzq = false;
    }

    static bool Pellizco(bool antes, float dedos) => antes ? dedos < PellizcoAbre : dedos < PellizcoCierra;

    static bool LeerMano(XRHand mano, bool derecha, ref Mano m)
    {
        if (!mano.isTracked) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.Wrist, out Vector3 muneca)) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.ThumbTip, out Vector3 pulgar)) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.IndexTip, out Vector3 indice)) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.IndexProximal, out Vector3 iBase)) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.MiddleProximal, out Vector3 mBase)) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.LittleProximal, out Vector3 lBase)) return false;

        Vector3 adelante = mBase - muneca;
        // cross(indice, menique) apunta al dorso en la mano derecha (ver GestureRecognizer).
        Vector3 dorso = Vector3.Cross(iBase - muneca, lBase - muneca);
        if (!derecha) dorso = -dorso;
        if (adelante.sqrMagnitude < 1e-8f || dorso.sqrMagnitude < 1e-8f) return false;

        m.nudillo = iBase;
        m.pellizco = (pulgar + indice) * 0.5f;
        m.dedos = Vector3.Distance(pulgar, indice);
        m.adelante = adelante.normalized;
        m.giro = Quaternion.LookRotation(m.adelante, dorso.normalized);
        return true;
    }

    // Rayo de seleccion: del hombro derecho a los nudillos, suavizado. Empieza en los nudillos.
    bool CalcularRayo(Camera cam, out Vector3 origen, out Vector3 dir)
    {
        origen = Vector3.zero;
        dir = Vector3.forward;
        if (!der.vista) { hayDir = false; return false; }

        var ct = cam.transform;
        Vector3 hombro = GeometriaManipulacion.Hombro(ct.position, ct.forward, ct.up, true, BajadaHombro, LadoHombro);
        Vector3 d = der.nudillo - hombro;
        if (d.sqrMagnitude < 1e-6f) { hayDir = false; return false; }
        d.Normalize();

        float k = 1f - Mathf.Exp(-Time.deltaTime / SuavizadoRayo);
        dirSuave = hayDir ? Vector3.Slerp(dirSuave, d, k).normalized : d;
        hayDir = true;
        origen = der.nudillo;
        dir = dirSuave;
        return true;
    }

    // ---------- seleccion y manipulacion ----------

    void Apuntar(Vector3 origen, Vector3 dir)
    {
        var plantas = Manipulable.Todas;
        cajas.Clear();
        for (int i = 0; i < plantas.Count; i++) cajas.Add(plantas[i].Limites());

        int elegida = GeometriaManipulacion.ElegirCaja(new Ray(origen, dir), cajas, MargenCaja, MargenPorMetro, Alcance);
        if (elegida >= 0)
        {
            if (plantas[elegida] != apuntada) Sonidos.Sonar(Sonido.MoverApuntar, plantas[elegida].transform.position);
            apuntada = plantas[elegida];
            apuntadaEn = Time.time;
        }
        else if (apuntada != null && Time.time - apuntadaEn > PegajosoApuntar)
        {
            apuntada = null;
        }
    }

    void Coger(Manipulable planta)
    {
        cogida = planta;
        estado = Estado.Cogida;
        var tr = planta.transform;
        rotPlanta0 = tr.rotation;
        apoyo0 = planta.Apoyo;
        apoyoObjetivo = apoyo0;
        posObjetivo = tr.position;
        posAlCoger = tr.position;
        escalaAlCoger = planta.Escala;
        rotMano0 = der.giro;
        giroBase = 0f;
        giro = 0f;
        superficie = "?";
        Sonidos.Sonar(Sonido.MoverCoger, tr.position);
        Debug.Log("[AR] mover: cogida " + planta.Nombre + " a " +
                  Vector3.Distance(der.nudillo, tr.position).ToString("0.00") + " m");
    }

    void Trasladar(Camera cam, bool hayRayo, Vector3 origen, Vector3 dir)
    {
        if (hayRayo)
        {
            Vector3 desde = origen + dir * SalidaRayo;
            if (RealidadMeta.Rayo(desde, dir, out Vector3 punto, out Vector3 normal))
            {
                // La normal, hacia el lado desde el que se mira (como en SeedThrower).
                if (Vector3.Dot(normal, desde - punto) < 0f) normal = -normal;
                string tipo = PropiedadesSuperficie.TipoSegunNormal(normal, punto);
                RealidadMeta.AjustarConSala(ref tipo, ref normal, punto, cam.transform.position);
                posObjetivo = punto;
                apoyoObjetivo = GeometriaManipulacion.NormalDeApoyo(normal);
                superficie = tipo;
            }
            // Giro de la muneca alrededor del antebrazo desde que se cogio. Girarla en el sentido
            // de las agujas del reloj (vista desde detras de la mano) gira la planta igual vista
            // desde arriba.
            float muneca = GeometriaManipulacion.GiroAlrededor(der.giro * Quaternion.Inverse(rotMano0), der.adelante);
            giro = giroBase - GananciaGiro * muneca;
        }

        var tr = cogida.transform;
        float k = 1f - Mathf.Exp(-Time.deltaTime / SuavizadoPlanta);
        tr.position = Vector3.Lerp(tr.position, posObjetivo, k);
        tr.rotation = Quaternion.Slerp(tr.rotation, RotacionObjetivo(), k);
    }

    Quaternion RotacionObjetivo() => GeometriaManipulacion.RotacionApoyada(rotPlanta0, apoyo0, apoyoObjetivo, giro);

    void EmpezarEscala()
    {
        estado = Estado.Escalando;
        escala0 = cogida.Escala;
        distManos0 = Vector3.Distance(der.pellizco, izq.pellizco);
        Debug.Log("[AR] mover: escalando " + cogida.Nombre + " desde x" + escala0.ToString("0.00"));
    }

    void Escalar()
    {
        if (!der.vista || !izq.vista) return; // una mano tapada: se queda la escala que habia
        float dist = Vector3.Distance(der.pellizco, izq.pellizco);
        cogida.Escala = GeometriaManipulacion.EscalaDosManos(escala0, distManos0, dist, EscalaMin, EscalaMax);
    }

    void TerminarEscala()
    {
        estado = Estado.Cogida;
        // La muneca se ha movido al escalar: el giro se sigue contando desde ahora.
        giroBase = giro;
        rotMano0 = der.giro;
        Debug.Log("[AR] mover: escala x" + cogida.Escala.ToString("0.00"));
    }

    void Soltar(string motivo)
    {
        if (cogida != null)
        {
            // Termina el deslizamiento: queda apoyada en la ultima superficie apuntada.
            var tr = cogida.transform;
            tr.SetPositionAndRotation(posObjetivo, RotacionObjetivo());
            Sonidos.Sonar(Sonido.MoverSoltar, posObjetivo);
            Debug.Log("[AR] mover: soltada " + cogida.Nombre + " en " + superficie + ", giro " + giro.ToString("0") +
                      ", escala x" + cogida.Escala.ToString("0.00") + " (" + motivo + ")");
            bool cambio = Vector3.Distance(posObjetivo, posAlCoger) > MovidaMinima || Mathf.Abs(giro) > GiroMinimo
                          || Mathf.Abs(cogida.Escala - escalaAlCoger) > EscalaMinimaCambio;
            if (cambio) PlantaMovida?.Invoke();
        }
        cogida = null;
        estado = Estado.Libre;
    }

    // ---------- feedback ----------

    void Ocultar()
    {
        if (dibujo != null) dibujo.enabled = false;
        if (etiqueta != null) etiqueta.gameObject.SetActive(false);
    }

    void Dibujar(Camera cam)
    {
        if (malla == null) return;
        v.Clear(); c.Clear(); uv.Clear(); uv2.Clear(); t.Clear();
        Vector3 ojo = cam.transform.position;
        Manipulable foco = cogida != null ? cogida : apuntada;
        Color color = estado == Estado.Escalando ? ColorEscala
                    : estado == Estado.Cogida ? ColorCogida
                    : apuntada != null ? ColorApuntada : ColorRayo;

        if (estado == Estado.Escalando)
        {
            // Linea entre los dos pellizcos.
            if (der.vista && izq.vista) Linea(der.pellizco, izq.pellizco, AnchoRayo * 1.5f, color, ojo);
        }
        else if (hayDir && der.vista)
        {
            Vector3 inicio = der.nudillo + dirSuave * 0.03f;
            Vector3 fin;
            if (cogida != null) fin = posObjetivo;
            else if (apuntada != null) fin = apuntada.Limites().center;
            else if (!RealidadMeta.Rayo(der.nudillo + dirSuave * SalidaRayo, dirSuave, out fin))
                fin = inicio + dirSuave * LargoSinObjetivo;
            Linea(inicio, fin, AnchoRayo, color, ojo);
        }

        if (foco != null)
        {
            Bounds b = foco.Limites();
            Vector3 apoyo = foco.Apoyo;
            float radio = Mathf.Clamp(b.extents.magnitude * 0.7f, 0.06f, 0.6f);
            Anillo(foco.transform.position + apoyo * 0.005f, apoyo, radio, radio + AnchoAnillo, color);
            PonerEtiqueta(cam, b, TextoEtiqueta(foco));
        }
        else
        {
            etiqueta.gameObject.SetActive(false);
        }

        malla.Clear();
        malla.SetVertices(v);
        malla.SetColors(c);
        malla.SetUVs(0, uv);
        malla.SetUVs(1, uv2);
        malla.SetTriangles(t, 0);
        malla.RecalculateBounds();
        dibujo.enabled = v.Count > 0 && dibujo.sharedMaterial != null;
    }

    string TextoEtiqueta(Manipulable foco)
    {
        switch (estado)
        {
            case Estado.Escalando:
                return "x" + foco.Escala.ToString("0.00") + "\n<size=70%>Separa o junta las manos</size>";
            case Estado.Cogida:
                return foco.Nombre + "\n<size=70%>Apunta a otra superficie y suelta\n" +
                       "Gira la muneca: rotar  -  pellizco izquierdo: escalar</size>";
            default:
                return foco.Nombre + "\n<size=70%>Pellizca para cogerla</size>";
        }
    }

    void PonerEtiqueta(Camera cam, Bounds b, string texto)
    {
        etiqueta.gameObject.SetActive(true);
        etiqueta.text = texto;
        Vector3 pos = b.center + Vector3.up * (b.extents.y + 0.08f);
        Vector3 ojo = cam.transform.position;
        var tr = etiqueta.transform;
        tr.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - ojo, cam.transform.up));
        // Mismo tamano aparente a cualquier distancia (pensado para leerse bien a 0,9 m).
        tr.localScale = Vector3.one * Mathf.Clamp(Vector3.Distance(ojo, pos) / 0.9f, 0.5f, 4f);
    }

    // Tira plana de 'ancho' de 'a' a 'b', de cara al ojo. Se desvanece un poco hacia 'b'.
    void Linea(Vector3 a, Vector3 b, float ancho, Color col, Vector3 ojo)
    {
        Vector3 d = b - a;
        if (d.sqrMagnitude < 1e-8f) return;
        Vector3 lado = Vector3.Cross(d, ojo - (a + b) * 0.5f);
        if (lado.sqrMagnitude < 1e-12f) return;
        lado = lado.normalized * (ancho * 0.5f);
        Color final = col;
        final.a *= 0.5f;
        int i = v.Count;
        Vert(a - lado, col);
        Vert(a + lado, col);
        Vert(b + lado, final);
        Vert(b - lado, final);
        t.Add(i); t.Add(i + 1); t.Add(i + 2);
        t.Add(i); t.Add(i + 2); t.Add(i + 3);
    }

    // Corona plana entre rIn y rOut alrededor de 'centro', perpendicular a 'normal'.
    void Anillo(Vector3 centro, Vector3 normal, float rIn, float rOut, Color col)
    {
        if (normal.sqrMagnitude < 1e-8f) normal = Vector3.up;
        normal.Normalize();
        Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 w = Vector3.Cross(normal, u);
        int b = v.Count;
        for (int k = 0; k <= PasosAnillo; k++)
        {
            float a = k * 2f * Mathf.PI / PasosAnillo;
            Vector3 dir = u * Mathf.Cos(a) + w * Mathf.Sin(a);
            Vert(centro + dir * rIn, col);
            Vert(centro + dir * rOut, col);
            if (k > 0)
            {
                int p = b + (k - 1) * 2;
                t.Add(p); t.Add(p + 1); t.Add(p + 3);
                t.Add(p); t.Add(p + 3); t.Add(p + 2);
            }
        }
    }

    // Vertice de relleno liso para el shader ProyectoAR/MenuRadial (uv fijo, sin borde claro).
    void Vert(Vector3 pos, Color col)
    {
        v.Add(pos);
        c.Add(col);
        uv.Add(new Vector2(0.5f, 0.5f));
        uv2.Add(Vector2.zero);
    }
}
