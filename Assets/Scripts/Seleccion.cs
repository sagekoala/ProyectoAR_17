using UnityEngine;

// Lo que hace la mano derecha, elegido en el menu radial (MenuRadial).
//   Semilla = pellizco para coger y lanzar semillas (SeedThrower); brota 'Planta'.
//   Regar   = mano abierta con la palma hacia las plantas (Regadera).
//   Podar   = gesto de tijeras sobre cualquier planta (Podadora).
//   Mover   = apuntar a una planta y pellizcar para moverla, girarla y escalarla (Manipulador).
public enum ModoMano { Semilla, Regar, Podar, Mover }

public static class Seleccion
{
    // "Auto": la planta depende de la superficie (PropiedadesSuperficie), como antes del menu.
    public const string Auto = "Auto";

    public static ModoMano Modo { get; private set; } = ModoMano.Semilla;
    public static string Planta { get; private set; } = Auto;

    public static void ElegirPlanta(string planta)
    {
        Planta = planta;
        Modo = ModoMano.Semilla;
        Debug.Log("[AR] menu: semilla de " + planta);
    }

    public static void ElegirModo(ModoMano modo)
    {
        Modo = modo;
        Debug.Log("[AR] menu: modo " + modo);
    }

    public static string Descripcion => Modo == ModoMano.Semilla ? "Semilla (" + Planta + ")" : Modo.ToString();
}
