using Meta.XR.MRUtilityKit;
using UnityEngine;

public enum Dificultad { Facil, Normal, Dificil }
public enum TamanoPlantas { Pequeno, Normal, Grande }

// Ajustes del juego que se cambian desde el submenu "Ajustes" del menu radial. Cada opcion pasa
// al valor siguiente al elegirla y se aplica al momento:
//  - Dificultad: lo que tarda una planta regada en secarse (Sed).
//  - Tamano: escala de las plantas, tambien las que ya estan plantadas.
//  - Oclusion: suave / dura / no (Oclusion).
//  - Manos tapan: si las manos reales esconden lo virtual (Oclusion).
//  - Ver sala: ensena la malla de la sala que da MRUK (EffectMesh de la escena). Sin sala (las
//    gafas no la dan a la app) no se ve nada y se avisa en el log.
// Log: [AR] ajustes
public static class Ajustes
{
    public static Dificultad Dificultad { get; private set; } = Dificultad.Normal;
    public static TamanoPlantas Tamano { get; private set; } = TamanoPlantas.Normal;
    public static bool VerSala { get; private set; }

    static EffectMesh sala;

    public static float SegundosHastaSeca => Dificultad switch
    {
        Dificultad.Facil => 70f,
        Dificultad.Dificil => 30f,
        _ => 45f,
    };

    public static float EscalaPlantas => Tamano switch
    {
        TamanoPlantas.Pequeno => 0.6f,
        TamanoPlantas.Grande => 1.6f,
        _ => 1f,
    };

    // La malla de la sala de la escena empieza desactivada: se activa oculta para que MRUK la
    // construya en cuanto tenga la sala, y "Ver sala" solo la ensena o la esconde.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Preparar()
    {
        sala = Object.FindAnyObjectByType<EffectMesh>(FindObjectsInactive.Include);
        if (sala == null)
        {
            Debug.LogWarning("[AR] ajustes: no hay EffectMesh en la escena, 'Ver sala' no hara nada");
            return;
        }
        sala.HideMesh = true;
        sala.gameObject.SetActive(true);
    }

    public static void SiguienteDificultad()
    {
        Dificultad = (Dificultad)(((int)Dificultad + 1) % 3);
        Debug.Log("[AR] ajustes: dificultad " + Dificultad + " (" + SegundosHastaSeca + " s hasta secarse)");
    }

    public static void SiguienteTamano()
    {
        Tamano = (TamanoPlantas)(((int)Tamano + 1) % 3);
        Debug.Log("[AR] ajustes: tamano " + Tamano + " (x" + EscalaPlantas + ")");
    }

    public static void SiguienteOclusion()
    {
        Oclusion.Modo = (ModoOclusion)(((int)Oclusion.Modo + 1) % 3);
    }

    public static void CambiarManos()
    {
        Oclusion.ManosTapan = !Oclusion.ManosTapan;
    }

    public static void CambiarSala()
    {
        VerSala = !VerSala;
        if (sala == null)
        {
            Debug.LogWarning("[AR] ajustes: no hay malla de la sala que ensenar");
            return;
        }
        sala.HideMesh = !VerSala;
        bool hay = MRUK.Instance != null && MRUK.Instance.GetCurrentRoom() != null;
        Debug.Log("[AR] ajustes: ver sala " + VerSala + (hay ? "" : " (MRUK no tiene sala: no se vera nada)"));
    }

    // Textos para el menu.
    public static string TextoDificultad => Dificultad switch
    {
        Dificultad.Facil => "Facil",
        Dificultad.Dificil => "Dificil",
        _ => "Normal",
    };

    public static string TextoTamano => Tamano switch
    {
        TamanoPlantas.Pequeno => "Pequenas",
        TamanoPlantas.Grande => "Grandes",
        _ => "Normales",
    };

    public static string TextoOclusion
    {
        get
        {
            string modo = Oclusion.Modo switch
            {
                ModoOclusion.Dura => "Dura",
                ModoOclusion.No => "No",
                _ => "Suave",
            };
            // Sin profundidad (p. ej. por Link sin 'Spatial Data') el modo no tiene efecto.
            return Oclusion.Modo != ModoOclusion.No && !Oclusion.Disponible ? modo + " (sin prof.)" : modo;
        }
    }

    public static string SiNo(bool b) => b ? "Si" : "No";
}
