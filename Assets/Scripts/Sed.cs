using System;
using System.Collections.Generic;
using UnityEngine;

// Sed de una planta. Cuando la planta ha crecido, su agua va bajando; a partir de la mitad se va
// poniendo marron y al llegar a 0 se seca para siempre (marron oscuro, ya no se puede regar).
// Se riega con Sed.Regar (lo llama Regadera con el gesto de regar).
// Bonsai y Enredadera anaden este componente al plantarse. Partida usa SeHaSecado, Pausada y QuitarTodas.
// Log: [AR] planta
public class Sed : MonoBehaviour
{
    public static float SegundosHastaSeca => Ajustes.SegundosHastaSeca; // de agua llena a seca (segun la dificultad)
    const float EsperaInicial = 6f;               // no empieza a secarse mientras crece
    const float SegundosParaLlenar = 2f;          // regando sin parar
    const float AguaEmpiezaMarron = 0.5f;         // aviso de sed (Sonidos)
    const float AguaUrgente = 0.2f;               // segundo aviso, mas agudo
    const float AnguloChorro = 25f;               // grados alrededor de la direccion de la palma
    const float AlcanceChorro = 1.5f;             // metros (lo que llegan las gotas de Regadera)

    static readonly Color ColorSeca = new Color(0.45f, 0.3f, 0.1f);
    static readonly Color ColorMuerta = new Color(0.22f, 0.14f, 0.06f);
    // Propiedad de color segun el shader: URP Lit (_BaseColor), glTFast (baseColorFactor), antiguos (_Color).
    static readonly int[] PropiedadesColor =
    {
        Shader.PropertyToID("_BaseColor"), Shader.PropertyToID("baseColorFactor"), Shader.PropertyToID("_Color")
    };
    static readonly List<Sed> todas = new List<Sed>();

    // Con la partida terminada las plantas dejan de gastar agua.
    public static bool Pausada { get; set; }
    public static event Action SeHaSecado;
    // Para el Tutorial: ha brotado una planta / se ha regado alguna en este frame.
    public static event Action PlantaNacida;
    public static event Action PlantaRegada;
    public static int Total => todas.Count;
    // Todas las plantas (el Mapa de Navegacion las dibuja).
    public static IReadOnlyList<Sed> Todas => todas;

    public float Agua { get; private set; } = 1f;
    public bool EstaSeca { get; private set; }
    // Lo rapido que se seca esta planta respecto a la media (ver RitmoDe).
    public float Ritmo { get; set; } = 1f;

    // Cada planta bebe distinto: el cactus casi nada, la seta mucho.
    public static float RitmoDe(string planta)
    {
        switch (planta)
        {
            case "CactusFlores": return 0.45f;
            case "ArbustoBayas": return 0.9f;
            case "Pothos": return 1.1f;
            case "Flores": return 1.2f;
            case "Enredadera": return 1.2f;
            case "Seta": return 1.4f;
            default: return 1f; // Bonsai, ArbustoFlores
        }
    }

    // Le quita sed (p. ej. al podar, ver Podadora). No revive una planta seca.
    public void Aliviar(float agua)
    {
        if (EstaSeca) return;
        Agua = Mathf.Min(1f, Agua + agua);
    }

    Renderer[] piezas;
    Color[] originales;
    int[] propiedad;
    bool[] conColor;          // false = el material no tiene color que tocar
    MaterialPropertyBlock bloque;
    float nacio;
    float marronPintado = -1f;
    int avisoSed;             // 0 nada, 1 tiene sed, 2 urgente (ya ha sonado)

    public static int Vivas
    {
        get
        {
            int n = 0;
            foreach (var s in todas) if (!s.EstaSeca) n++;
            return n;
        }
    }

    public static int Secas
    {
        get
        {
            int n = 0;
            foreach (var s in todas) if (s.EstaSeca) n++;
            return n;
        }
    }

    public static void QuitarTodas()
    {
        foreach (var s in todas.ToArray()) Destroy(s.gameObject);
        todas.Clear();
    }

    // Riega las plantas vivas que caen dentro del chorro (cono desde 'origen' hacia 'direccion').
    // Devuelve cuantas ha regado.
    public static int Regar(Vector3 origen, Vector3 direccion, float dt)
    {
        if (direccion.sqrMagnitude < 1e-8f) return 0;
        direccion.Normalize();
        int regadas = 0;
        foreach (var s in todas)
        {
            if (s.EstaSeca) continue;
            Vector3 hacia = s.transform.position - origen;
            float dist = hacia.magnitude;
            if (dist > AlcanceChorro || dist < 1e-4f) continue;
            if (Vector3.Angle(direccion, hacia) > AnguloChorro) continue;
            bool llena = s.Agua >= 1f;
            s.Agua = Mathf.Min(1f, s.Agua + dt / SegundosParaLlenar);
            if (!llena && s.Agua >= 1f) Sonidos.Sonar(Sonido.PlantaLlena, s.transform.position);
            regadas++;
        }
        if (regadas > 0) PlantaRegada?.Invoke();
        return regadas;
    }

    void Awake()
    {
        nacio = Time.time;
        bloque = new MaterialPropertyBlock();
        todas.Add(this);
        PlantaNacida?.Invoke();
    }

    void Start()
    {
        // Las piezas ya estan creadas (Construir se llama antes de anadir este componente).
        // Algunas pueden estar ocultas todavia (la enredadera las va mostrando), por eso 'true'.
        piezas = GetComponentsInChildren<Renderer>(true);
        originales = new Color[piezas.Length];
        propiedad = new int[piezas.Length];
        conColor = new bool[piezas.Length];
        for (int i = 0; i < piezas.Length; i++)
        {
            var mat = piezas[i].sharedMaterial;
            if (mat == null) continue;
            foreach (int id in PropiedadesColor)
                if (mat.HasProperty(id)) { propiedad[i] = id; conColor[i] = true; break; }
            if (!conColor[i]) continue;
            // Bonsai y Enredadera ponen su color con un MaterialPropertyBlock; los modelos, en el material.
            piezas[i].GetPropertyBlock(bloque);
            originales[i] = bloque.HasColor(propiedad[i]) ? bloque.GetColor(propiedad[i]) : mat.GetColor(propiedad[i]);
        }
        Sonidos.Sonar(Sonido.Brote, transform.position);
    }

    void OnDestroy()
    {
        todas.Remove(this);
    }

    void Update()
    {
        if (EstaSeca || Pausada) return;

        if (Time.time - nacio > EsperaInicial)
            Agua = Mathf.Max(0f, Agua - Time.deltaTime * Ritmo / SegundosHastaSeca);

        if (Agua <= 0f)
        {
            EstaSeca = true;
            Pintar(1f, ColorMuerta);
            Sonidos.Sonar(Sonido.Seca, transform.position);
            Debug.Log("[AR] planta: " + name + " se ha secado (vivas " + Vivas + ", secas " + Secas + ")");
            SeHaSecado?.Invoke();
            return;
        }

        // Aviso con sonido en la planta: se oye de donde viene aunque este detras.
        int nivelSed = Agua < AguaUrgente ? 2 : Agua < AguaEmpiezaMarron ? 1 : 0;
        if (nivelSed > avisoSed) Sonidos.Sonar(Sonido.Sed, transform.position, 1f, nivelSed == 2 ? 1.25f : 1f);
        avisoSed = nivelSed;

        float marron = Mathf.InverseLerp(AguaEmpiezaMarron, 0f, Agua);
        if (Mathf.Abs(marron - marronPintado) > 0.02f) Pintar(marron, ColorSeca);
    }

    void Pintar(float cuanto, Color destino)
    {
        marronPintado = cuanto;
        if (piezas == null) return;
        for (int i = 0; i < piezas.Length; i++)
        {
            if (piezas[i] == null || !conColor[i]) continue;
            piezas[i].GetPropertyBlock(bloque);
            bloque.SetColor(propiedad[i], Color.Lerp(originales[i], destino, cuanto));
            piezas[i].SetPropertyBlock(bloque);
        }
    }
}
