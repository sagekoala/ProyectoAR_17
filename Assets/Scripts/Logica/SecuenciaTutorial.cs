using System;

// Avance de un tutorial por pasos, sin Unity (para probarlo con tests de EditMode).
// Cada paso se da por hecho la primera vez que Actualizar recibe 'hecho' = true; entonces hay una
// pausa de 'celebracion' segundos (el panel dice "Bien hecho") y se pasa al siguiente. Despues
// del ultimo paso, Terminada.
public sealed class SecuenciaTutorial
{
    readonly int pasos;
    readonly float celebracion;
    float hechoEn = -1f;

    public int Paso { get; private set; }
    public float InicioPaso { get; private set; }
    public bool Celebrando => hechoEn >= 0f;
    public bool Terminada => Paso >= pasos;
    public int Total => pasos;

    public SecuenciaTutorial(int pasos, float celebracion, float ahora)
    {
        if (pasos <= 0) throw new ArgumentOutOfRangeException(nameof(pasos), pasos, "hace falta al menos un paso");
        if (celebracion < 0f) throw new ArgumentOutOfRangeException(nameof(celebracion), celebracion, "no puede ser negativa");
        this.pasos = pasos;
        this.celebracion = celebracion;
        InicioPaso = ahora;
    }

    // Llamar cada frame. Devuelve true en el frame en que empieza el paso siguiente (o se termina),
    // para que quien lo usa olvide lo que habia hecho en el paso anterior.
    public bool Actualizar(float ahora, bool hecho)
    {
        if (Terminada) return false;
        if (!Celebrando)
        {
            if (hecho) hechoEn = ahora;
            return false;
        }
        if (ahora - hechoEn < celebracion) return false;
        Paso++;
        hechoEn = -1f;
        InicioPaso = ahora;
        return true;
    }

    public void Saltar()
    {
        Paso = pasos;
        hechoEn = -1f;
    }
}
