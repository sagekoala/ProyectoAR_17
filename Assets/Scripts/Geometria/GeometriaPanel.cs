using UnityEngine;

// Colocacion de paneles que siguen a la cabeza "con pereza" (el del Tutorial): el panel se queda
// quieto mientras lo tengas mas o menos delante y solo se recoloca cuando giras la cabeza o te
// mueves, asi se puede leer sin que tiemble con cada movimiento.
public static class GeometriaPanel
{
    // Punto 'distancia' m delante de la cabeza (solo el giro horizontal) y 'altura' m por encima
    // de los ojos (negativa: por debajo).
    public static Vector3 Delante(Vector3 cabeza, Vector3 adelante, Vector3 arriba, float distancia, float altura)
    {
        return cabeza + GeometriaManipulacion.AdelanteHorizontal(adelante, arriba) * distancia + Vector3.up * altura;
    }

    // true si el panel se ha quedado a mas de 'angulo' grados (en horizontal) de donde miras, o su
    // distancia a la cabeza (en horizontal) se aleja de 'distancia' mas de 'margen' metros. Mirar
    // hacia abajo, a las manos, no cuenta.
    public static bool DebeSeguir(Vector3 cabeza, Vector3 adelante, Vector3 arriba, Vector3 panel,
                                  float angulo, float distancia, float margen)
    {
        Vector3 hacia = panel - cabeza;
        hacia.y = 0f;
        if (hacia.sqrMagnitude < 1e-6f) return true;
        Vector3 frente = GeometriaManipulacion.AdelanteHorizontal(adelante, arriba);
        if (Vector3.Angle(frente, hacia) > angulo) return true;
        return Mathf.Abs(hacia.magnitude - distancia) > margen;
    }
}
