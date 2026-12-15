using UnityEngine;

public enum Dificultad { Facil, Normal, Dificil }
public enum TamanoPlantas { Pequeno, Normal, Grande }

// Ajustes del juego que se cambian desde el submenu "Ajustes" del menu radial. Cada opcion pasa
// al valor siguiente al elegirla y se aplica al momento:
//  - Dificultad: lo que tarda una planta regada en secarse (Sed).
//  - Tamano: escala de las plantas, tambien las que ya estan plantadas.
//  - Oclusion: suave / dura / no (Oclusion).
//  - Manos tapan: si las manos reales esconden lo virtual (Oclusion).
//  - Ver sala: ensena la malla de la sala que da MRUK (Sala). Sin sala (las gafas no la dan a la
//    app) no se ve nada y se avisa en el log.
// Log: [AR] ajustes
public static class Ajustes
{
    public static Dificultad Dificultad { get; private set; } = Dificultad.Normal;
    public static TamanoPlantas Tamano { get; private set; } = TamanoPlantas.Normal;
    public static bool VerSala => Sala.Ver;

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
        Sala.CambiarVer();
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
            // Sin profundidad (p. ej. por Link) tapa la malla de la sala, si la hay; si no, nada.
            if (Invernadero.Activo) return modo + " (fuera)";
            if (Oclusion.Modo == ModoOclusion.No || Oclusion.Disponible) return modo;
            return Sala.Ocluye ? modo + " (sala)" : modo + " (sin prof.)";
        }
    }

    public static string SiNo(bool b) => b ? "Si" : "No";
}
