using UnityEngine;

public enum TipoSuperficie
{
    Suelo, // suelo o mesa: normal hacia arriba
    Pared,
    Techo,
}

// Clasifica una superficie real a partir de su normal (logica pura, sin AR).
public static class Superficie
{
    // Mismo umbral que SeedThrower y SurfaceProbe: |n.y| > 0.7 es casi horizontal.
    public const float UmbralHorizontal = 0.7f;

    // 'normal' no necesita venir normalizada. Un vector nulo se trata como pared.
    public static TipoSuperficie Clasificar(Vector3 normal)
    {
        float y = normal.sqrMagnitude > 1e-12f ? normal.normalized.y : 0f;
        if (y > UmbralHorizontal) return TipoSuperficie.Suelo;
        if (y < -UmbralHorizontal) return TipoSuperficie.Techo;
        return TipoSuperficie.Pared;
    }
}
