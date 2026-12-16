using System.Collections.Generic;
using UnityEngine;

public enum Sonido
{
    MenuAbrir, MenuCerrar, MenuApuntar, MenuElegir,
    SemillaCoger, SemillaLanzar, SemillaCae, Brote, PlantaLlena, Sed, Seca, Poda,
    MoverApuntar, MoverCoger, MoverSoltar,
    Salto, Viaje, MapaAbrir, Error, Lugar,
    PasoTutorial, Fanfarria, FinPartida
}

public enum VolumenSonido { Alto, Medio, Bajo, No }

// Efectos de sonido del juego. No hay archivos de audio: todos se sintetizan al arrancar
// (Sintesis) y se guardan como AudioClip. Se crea solo al cargar la escena.
//  - Sonar(sonido, donde): suena en ese punto del mundo (sonido 3D: se oye hacia donde esta y
//    mas flojo lejos). Asi una planta que tiene sed se puede encontrar de oido aunque este detras.
//  - Sonar(sonido): suena "en la cabeza" (avisos de partida, tutorial, saltos).
//  - Regando(donde) y Viento(nivel): sonidos continuos (agua, aire al deslizarse); hay que
//    llamarlos cada frame mientras duran y se apagan solos.
// Volumen: Alto / Medio / Bajo / No, desde Ajustes del menu (AudioListener.volume).
// Log: [AR] sonido
public class Sonidos : MonoBehaviour
{
    const int Voces = 12;                 // sonidos a la vez
    const float DistanciaMin = 1.2f;      // hasta aqui, volumen entero
    const float DistanciaMax = 20f;
    const float MismoSonidoMin = 0.04f;   // s entre dos iguales (p. ej. varias plantas a la vez)
    const float Variacion = 0.05f;        // +-5 % de tono en los sonidos de objetos, para no cansar
    const float ContinuoDura = 0.12f;     // s que sigue sonando el agua o el viento sin llamarlo
    const float SuavizadoContinuo = 0.08f;

    static Sonidos instancia;
    public static VolumenSonido Volumen { get; private set; } = VolumenSonido.Alto;

    readonly Dictionary<Sonido, AudioClip> clips = new Dictionary<Sonido, AudioClip>();
    readonly Dictionary<Sonido, float> ultimaVez = new Dictionary<Sonido, float>();
    AudioSource[] voces;
    int siguienteVoz;
    AudioSource agua, viento;
    float aguaHasta = -1f, vientoHasta = -1f, vientoNivel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        var go = new GameObject("Sonidos");
        DontDestroyOnLoad(go);
        instancia = go.AddComponent<Sonidos>();
    }

    // ---------- API ----------

    public static void Sonar(Sonido sonido, Vector3 donde, float volumen = 1f, float tono = 1f)
    {
        if (instancia != null) instancia.Reproducir(sonido, donde, false, volumen, tono);
    }

    public static void Sonar(Sonido sonido, float volumen = 1f, float tono = 1f)
    {
        if (instancia != null) instancia.Reproducir(sonido, Vector3.zero, true, volumen, tono);
    }

    public static void Regando(Vector3 donde)
    {
        if (instancia == null || instancia.agua == null) return; // aun sin preparar (Start)
        instancia.aguaHasta = Time.time + ContinuoDura;
        instancia.agua.transform.position = donde;
    }

    // nivel 0..1 (lo rapido que se desliza el mundo).
    public static void Viento(float nivel)
    {
        if (instancia == null) return;
        instancia.vientoHasta = Time.time + ContinuoDura;
        instancia.vientoNivel = Mathf.Clamp01(nivel);
    }

    public static void SiguienteVolumen()
    {
        Volumen = (VolumenSonido)(((int)Volumen + 1) % 4);
        AudioListener.volume = Ganancia;
        Debug.Log("[AR] sonido: volumen " + Volumen + " (x" + Ganancia + ")");
    }

    public static string TextoVolumen => Volumen switch
    {
        VolumenSonido.Medio => "Medio",
        VolumenSonido.Bajo => "Bajo",
        VolumenSonido.No => "No",
        _ => "Alto",
    };

    static float Ganancia => Volumen switch
    {
        VolumenSonido.Medio => 0.55f,
        VolumenSonido.Bajo => 0.25f,
        VolumenSonido.No => 0f,
        _ => 1f,
    };

    // ---------- reproducir ----------

    void Start()
    {
        float inicio = Time.realtimeSinceStartup;
        int hz = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
        foreach (Sonido s in System.Enum.GetValues(typeof(Sonido)))
            clips[s] = Clip(s.ToString(), Disenar(s, hz), hz);

        voces = new AudioSource[Voces];
        for (int i = 0; i < Voces; i++) voces[i] = Fuente("Voz" + i, false);
        agua = Fuente("Agua", true);
        agua.clip = Clip("Agua", Agua(hz), hz);
        viento = Fuente("Viento", true);
        viento.clip = Clip("Viento", Aire(hz), hz);
        viento.spatialBlend = 0f;
        AudioListener.volume = Ganancia;
        Debug.Log("[AR] sonido: " + clips.Count + " efectos sintetizados a " + hz + " Hz en " +
                  ((Time.realtimeSinceStartup - inicio) * 1000f).ToString("0") + " ms");
    }

    void Update()
    {
        if (voces == null) return;
        float k = 1f - Mathf.Exp(-Time.deltaTime / SuavizadoContinuo);
        Continuo(agua, Time.time < aguaHasta ? 0.6f : 0f, k);
        Continuo(viento, Time.time < vientoHasta ? 0.15f + 0.6f * vientoNivel : 0f, k);
    }

    static void Continuo(AudioSource fuente, float objetivo, float k)
    {
        fuente.volume = Mathf.Lerp(fuente.volume, objetivo, k);
        if (fuente.volume > 0.01f && !fuente.isPlaying) fuente.Play();
        else if (fuente.volume <= 0.01f && fuente.isPlaying) fuente.Stop();
    }

    void Reproducir(Sonido sonido, Vector3 donde, bool enCabeza, float volumen, float tono)
    {
        if (voces == null || Volumen == VolumenSonido.No) return;
        if (ultimaVez.TryGetValue(sonido, out float antes) && Time.time - antes < MismoSonidoMin) return;
        ultimaVez[sonido] = Time.time;

        var voz = LibreOMasVieja();
        var cam = Camera.main;
        voz.transform.position = enCabeza && cam != null ? cam.transform.position : donde;
        voz.spatialBlend = enCabeza ? 0f : 1f;
        voz.clip = clips[sonido];
        voz.volume = Mathf.Clamp01(volumen);
        voz.pitch = tono * (Varia(sonido) ? 1f + Random.Range(-Variacion, Variacion) : 1f);
        voz.Play();
    }

    AudioSource LibreOMasVieja()
    {
        for (int i = 0; i < Voces; i++)
        {
            var v = voces[(siguienteVoz + i) % Voces];
            if (!v.isPlaying) { siguienteVoz = (siguienteVoz + i + 1) % Voces; return v; }
        }
        var vieja = voces[siguienteVoz]; // todas ocupadas: corta la que se uso hace mas tiempo
        siguienteVoz = (siguienteVoz + 1) % Voces;
        return vieja;
    }

    AudioSource Fuente(string nombre, bool bucle)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(transform, false);
        var f = go.AddComponent<AudioSource>();
        f.playOnAwake = false;
        f.loop = bucle;
        f.spatialBlend = 1f;
        f.rolloffMode = AudioRolloffMode.Logarithmic;
        f.minDistance = DistanciaMin;
        f.maxDistance = DistanciaMax;
        f.dopplerLevel = 0f;
        f.volume = bucle ? 0f : 1f;
        return f;
    }

    static AudioClip Clip(string nombre, float[] muestras, int hz)
    {
        var clip = AudioClip.Create(nombre, Mathf.Max(1, muestras.Length), 1, hz, false);
        if (muestras.Length > 0) clip.SetData(muestras, 0);
        return clip;
    }

    // Los sonidos de cosas (no los de menu ni las melodias) cambian un poco cada vez.
    static bool Varia(Sonido s) => s switch
    {
        Sonido.SemillaCoger or Sonido.SemillaLanzar or Sonido.SemillaCae or Sonido.Brote or Sonido.Poda
            or Sonido.MoverCoger or Sonido.MoverSoltar or Sonido.Salto or Sonido.Viaje => true,
        _ => false,
    };

    // ---------- diseno de cada sonido ----------

    static float[] Disenar(Sonido s, int hz)
    {
        switch (s)
        {
            case Sonido.MenuAbrir: return Notas(hz, new[] { 3, 10 }, 0.07f, 0.18f, Onda.Triangulo, 0.08f, 0.35f);
            case Sonido.MenuCerrar: return Notas(hz, new[] { 10, 3 }, 0.07f, 0.18f, Onda.Triangulo, 0.08f, 0.25f);
            case Sonido.MenuApuntar: return Sintesis.Tono(hz, 0.03f, 1800f, 2200f, Onda.Seno, 0f, 0.01f, 0.15f);
            case Sonido.MenuElegir:
                return Juntar(hz, Sintesis.Tono(hz, 0.09f, 500f, 1100f, Onda.Seno, 0f, 0.03f, 0.45f),
                              Sintesis.Ruido(hz, 0.02f, 1, 6000f, 6000f, 0f, 0.005f, 0.2f), 0f);

            case Sonido.SemillaCoger: return Sintesis.Tono(hz, 0.06f, 700f, 900f, Onda.Triangulo, 0f, 0.02f, 0.3f);
            case Sonido.SemillaLanzar: return Sintesis.Ruido(hz, 0.3f, 2, 600f, 3000f, 0.08f, 0.08f, 0.7f);
            case Sonido.SemillaCae:
                return Juntar(hz, Sintesis.Tono(hz, 0.15f, 180f, 90f, Onda.Seno, 0f, 0.04f, 0.6f),
                              Sintesis.Ruido(hz, 0.06f, 3, 1500f, 800f, 0f, 0.015f, 0.4f), 0f);
            case Sonido.Brote:
            {
                var b = Sintesis.Tono(hz, 0.25f, 300f, 900f, Onda.Seno, 0.01f, 0.1f, 0.45f);
                b = Juntar(hz, b, Sintesis.Tono(hz, 0.2f, Sintesis.Nota(19), Sintesis.Nota(19), Onda.Triangulo, 0f, 0.06f, 0.15f), 0.12f);
                return Juntar(hz, b, Sintesis.Tono(hz, 0.25f, Sintesis.Nota(24), Sintesis.Nota(24), Onda.Triangulo, 0f, 0.08f, 0.15f), 0.18f);
            }
            case Sonido.PlantaLlena:
                return Juntar(hz, Sintesis.Tono(hz, 0.5f, Sintesis.Nota(15), Sintesis.Nota(15), Onda.Seno, 0.005f, 0.15f, 0.3f),
                              Sintesis.Tono(hz, 0.5f, Sintesis.Nota(22), Sintesis.Nota(22), Onda.Seno, 0.005f, 0.15f, 0.25f), 0.06f);
            case Sonido.Sed:
                return Juntar(hz, Sintesis.Tono(hz, 0.3f, 660f, 440f, Onda.Triangulo, 0.01f, 0.1f, 0.35f),
                              Sintesis.Tono(hz, 0.35f, 520f, 330f, Onda.Triangulo, 0.01f, 0.12f, 0.35f), 0.16f);
            case Sonido.Seca: return Sintesis.Tono(hz, 0.8f, 220f, 100f, Onda.Cuadrada, 0.01f, 0.3f, 0.4f);
            case Sonido.Poda:
            {
                var tijera = Sintesis.Ruido(hz, 0.03f, 4, 9000f, 9000f, 0f, 0.006f, 0.9f);
                var p = Juntar(hz, tijera, Sintesis.Tono(hz, 0.03f, 3000f, 2500f, Onda.Seno, 0f, 0.008f, 0.2f), 0f);
                return Juntar(hz, p, Sintesis.Ruido(hz, 0.03f, 5, 7000f, 7000f, 0f, 0.006f, 0.7f), 0.07f);
            }

            case Sonido.MoverApuntar: return Sintesis.Tono(hz, 0.035f, 1400f, 1400f, Onda.Seno, 0f, 0.01f, 0.15f);
            case Sonido.MoverCoger: return Sintesis.Tono(hz, 0.1f, 400f, 650f, Onda.Triangulo, 0f, 0.04f, 0.35f);
            case Sonido.MoverSoltar:
                return Juntar(hz, Sintesis.Tono(hz, 0.12f, 650f, 350f, Onda.Triangulo, 0f, 0.05f, 0.3f),
                              Sintesis.Tono(hz, 0.1f, 160f, 90f, Onda.Seno, 0f, 0.03f, 0.4f), 0.05f);

            case Sonido.Salto:
                return Juntar(hz, Sintesis.Ruido(hz, 0.35f, 6, 400f, 5000f, 0.15f, 0.1f, 0.6f),
                              Sintesis.Tono(hz, 0.3f, 300f, 900f, Onda.Seno, 0.1f, 0.1f, 0.15f), 0f);
            case Sonido.Viaje: return Sintesis.Ruido(hz, 0.6f, 7, 300f, 1500f, 0.2f, 0.3f, 0.5f);
            case Sonido.MapaAbrir:
                return Juntar(hz, Sintesis.Ruido(hz, 0.12f, 8, 3000f, 1500f, 0f, 0.04f, 0.4f),
                              Sintesis.Tono(hz, 0.08f, 900f, 900f, Onda.Triangulo, 0f, 0.03f, 0.15f), 0.02f);
            case Sonido.Error: return Notas(hz, new[] { -21, -22 }, 0.12f, 0.12f, Onda.Cuadrada, 0.05f, 0.3f);
            case Sonido.Lugar: return Notas(hz, new[] { 3, 10, 15, 22 }, 0.07f, 0.5f, Onda.Seno, 0.2f, 0.25f);

            case Sonido.PasoTutorial: return Notas(hz, new[] { 10, 15 }, 0.09f, 0.3f, Onda.Seno, 0.1f, 0.35f);
            case Sonido.Fanfarria: return Notas(hz, new[] { 3, 7, 10, 15 }, 0.1f, 0.4f, Onda.Triangulo, 0.15f, 0.3f);
            case Sonido.FinPartida: return Notas(hz, new[] { 7, 3, 0, -5 }, 0.18f, 0.45f, Onda.Triangulo, 0.2f, 0.3f);
            default: return new float[0];
        }
    }

    // Notas seguidas (semitonos desde La4), cada una 'separacion' s despues de la anterior.
    static float[] Notas(int hz, int[] semitonos, float separacion, float duracion, Onda onda, float caida, float volumen)
    {
        var s = new float[0];
        for (int i = 0; i < semitonos.Length; i++)
        {
            float f = Sintesis.Nota(semitonos[i]);
            s = Sintesis.Mezclar(s, Sintesis.Tono(hz, duracion, f, f, onda, 0.005f, caida, volumen),
                                 Sintesis.Muestras(i * separacion, hz));
        }
        return SinSaturar(s);
    }

    static float[] Juntar(int hz, float[] a, float[] b, float despues)
    {
        return SinSaturar(Sintesis.Mezclar(a, b, Sintesis.Muestras(despues, hz)));
    }

    static float[] SinSaturar(float[] s)
    {
        float max = 0f;
        foreach (float v in s) max = Mathf.Max(max, Mathf.Abs(v));
        return max > 0.95f ? Sintesis.Normalizar(s, 0.95f) : s;
    }

    // Agua: ruido brillante y otro mas grave, en bucle (el filtro baja mucho el volumen: se normaliza).
    static float[] Agua(int hz)
    {
        var s = Sintesis.Mezclar(Sintesis.Ruido(hz, 1.4f, 11, 3500f, 3500f, 0f, 0f, 0.6f),
                                 Sintesis.Ruido(hz, 1.4f, 12, 700f, 700f, 0f, 0f, 0.6f), 0);
        return Sintesis.Bucle(Sintesis.Normalizar(s, 0.8f), Sintesis.Muestras(0.25f, hz));
    }

    // Aire al deslizarse: ruido grave, en bucle.
    static float[] Aire(int hz)
    {
        var s = Sintesis.Ruido(hz, 2.2f, 13, 350f, 350f, 0f, 0f, 1f);
        return Sintesis.Bucle(Sintesis.Normalizar(s, 0.8f), Sintesis.Muestras(0.4f, hz));
    }
}
