using UnityEngine;

// Calculos puros del crecimiento y el tamano de las plantas (sin escena, se pueden testear).
public static class Crecimiento
{
    // Cuanto rebota la planta al terminar de crecer (0 = sin rebote).
    const float Rebote = 1.2f;

    // Fraccion de la escala final [0, ~1.053] tras 'edad' segundos de un crecimiento de
    // 'duracion' segundos. Curva ease-out-back: sale rapido, se pasa un poco y vuelve a 1.
    public static float Escala(float edad, float duracion)
    {
        if (duracion <= 0f) return 1f;
        float t = Mathf.Clamp01(edad / duracion);
        float u = t - 1f;
        return 1f + (Rebote + 1f) * u * u * u + Rebote * u * u;
    }

    // Factor para que un objeto de tamano 'tamano' (bounds) mida 'objetivo' en su lado mas largo.
    // Si el objeto no tiene tamano (sin renderers) no se escala.
    public static float FactorEscala(Vector3 tamano, float objetivo)
    {
        float lado = Mathf.Max(Mathf.Abs(tamano.x), Mathf.Abs(tamano.y), Mathf.Abs(tamano.z));
        if (lado < 1e-6f || objetivo <= 0f) return 1f;
        return objetivo / lado;
    }
}
