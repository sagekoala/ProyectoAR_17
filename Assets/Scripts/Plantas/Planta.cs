using UnityEngine;

// Hace crecer el objeto desde escala 0 hasta la escala que tenia al llamar a Iniciar.
public class Planta : MonoBehaviour
{
    // Escala minima mientras crece: evita escala 0 exacta (bounds degenerados).
    const float EscalaMinima = 0.001f;

    Vector3 escalaFinal;
    float duracion;
    float edad;

    public bool Crecida => edad >= duracion;

    public void Iniciar(float duracionCrecimiento)
    {
        escalaFinal = transform.localScale;
        duracion = duracionCrecimiento;
        edad = 0f;
        Aplicar();
    }

    void Update()
    {
        if (Crecida) return;
        edad += Time.deltaTime;
        Aplicar();
    }

    void Aplicar()
    {
        transform.localScale = escalaFinal * Mathf.Max(Crecimiento.Escala(edad, duracion), EscalaMinima);
    }
}
