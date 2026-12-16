using System;

public enum Onda { Seno, Triangulo, Cuadrada }

// Sintesis de efectos de sonido sencillos, sin archivos de audio y sin Unity (para probarla con
// tests de EditMode; Sonidos convierte las muestras en AudioClip):
//  - Tono: onda con barrido exponencial de frecuencia y envolvente (ataque lineal, caida exponencial).
//  - Ruido: ruido blanco con semilla, pasado por un filtro paso bajo de un polo que puede barrer.
//  - Mezclar, Normalizar y Bucle (une el final con el principio para que no se oiga el corte).
// Todo es mono, con valores en [-1, 1]. Cada sonido empieza en 0 y acaba casi en 0 (rampa de
// RampaAntiClic segundos), para que no haga "clic" al empezar o al cortarse.
public static class Sintesis
{
    public const double RampaAntiClic = 0.004; // segundos

    // Nota de la escala temperada: 0 = La4 (440 Hz), 12 = una octava mas arriba.
    public static float Nota(int semitonos) => (float)(440.0 * Math.Pow(2.0, semitonos / 12.0));

    public static int Muestras(float segundos, int frecuencia)
    {
        if (frecuencia <= 0) throw new ArgumentOutOfRangeException(nameof(frecuencia), frecuencia, "tiene que ser positiva");
        return segundos <= 0f ? 0 : (int)Math.Round(segundos * (double)frecuencia);
    }

    // Tono de 'desde' a 'hasta' Hz. 'ataque' y 'caida' en segundos (caida = constante de tiempo de
    // la exponencial; 0 = sin caida).
    public static float[] Tono(int frecuencia, float segundos, float desde, float hasta, Onda onda,
                               float ataque, float caida, float volumen)
    {
        if (desde <= 0f) throw new ArgumentOutOfRangeException(nameof(desde), desde, "tiene que ser positiva");
        if (hasta <= 0f) throw new ArgumentOutOfRangeException(nameof(hasta), hasta, "tiene que ser positiva");
        int n = Muestras(segundos, frecuencia);
        var s = new float[n];
        double fase = 0.0;
        double razon = hasta / (double)desde;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)frecuencia;
            s[i] = (float)(volumen * Forma(onda, fase) * Envolvente(t, segundos, ataque, caida));
            double f = desde * Math.Pow(razon, t / segundos);
            fase += 2.0 * Math.PI * f / frecuencia;
        }
        return s;
    }

    // Ruido filtrado: el corte del paso bajo va de 'corteDesde' a 'corteHasta' Hz. Misma semilla,
    // mismo ruido.
    public static float[] Ruido(int frecuencia, float segundos, int semilla, float corteDesde, float corteHasta,
                                float ataque, float caida, float volumen)
    {
        if (corteDesde <= 0f) throw new ArgumentOutOfRangeException(nameof(corteDesde), corteDesde, "tiene que ser positivo");
        if (corteHasta <= 0f) throw new ArgumentOutOfRangeException(nameof(corteHasta), corteHasta, "tiene que ser positivo");
        int n = Muestras(segundos, frecuencia);
        var s = new float[n];
        var azar = new Random(semilla);
        double filtrado = 0.0;
        double razon = corteHasta / (double)corteDesde;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)frecuencia;
            double corte = corteDesde * Math.Pow(razon, t / segundos);
            double alfa = 1.0 - Math.Exp(-2.0 * Math.PI * corte / frecuencia);
            filtrado += alfa * (azar.NextDouble() * 2.0 - 1.0 - filtrado);
            s[i] = (float)(volumen * filtrado * Envolvente(t, segundos, ataque, caida));
        }
        return s;
    }

    // Ganancia en el instante t (0..1) de un sonido de 'total' segundos.
    public static double Envolvente(double t, double total, double ataque, double caida)
    {
        if (t < 0.0 || t > total) return 0.0;
        double g;
        if (ataque > 0.0 && t < ataque) g = t / ataque;
        else if (caida > 0.0) g = Math.Exp(-(t - Math.Max(0.0, ataque)) / caida);
        else g = 1.0;
        double borde = Math.Min(t, total - t) / RampaAntiClic;
        return g * Math.Min(1.0, borde);
    }

    // Suma 'b' (por 'volumenB') a 'a' empezando en la muestra 'desfase'. Devuelve un array nuevo.
    public static float[] Mezclar(float[] a, float[] b, int desfase, float volumenB = 1f)
    {
        if (a == null) throw new ArgumentNullException(nameof(a));
        if (b == null) throw new ArgumentNullException(nameof(b));
        if (desfase < 0) throw new ArgumentOutOfRangeException(nameof(desfase), desfase, "no puede ser negativo");
        var s = new float[Math.Max(a.Length, desfase + b.Length)];
        Array.Copy(a, s, a.Length);
        for (int i = 0; i < b.Length; i++) s[desfase + i] += volumenB * b[i];
        return s;
    }

    // Escala las muestras (en el mismo array) para que el pico valga 'pico'. Un silencio se queda igual.
    public static float[] Normalizar(float[] s, float pico)
    {
        if (s == null) throw new ArgumentNullException(nameof(s));
        float max = 0f;
        foreach (float v in s) max = Math.Max(max, Math.Abs(v));
        if (max <= 0f) return s;
        float k = pico / max;
        for (int i = 0; i < s.Length; i++) s[i] *= k;
        return s;
    }

    // Para sonidos en bucle (agua, viento): funde las ultimas 'fundido' muestras con las primeras.
    // El resultado tiene 'fundido' muestras menos, y su ultima muestra va seguida de la primera
    // igual que eran seguidas en el original, asi que al repetirse no hay salto.
    public static float[] Bucle(float[] s, int fundido)
    {
        if (s == null) throw new ArgumentNullException(nameof(s));
        if (fundido <= 0 || fundido > s.Length / 2)
            throw new ArgumentOutOfRangeException(nameof(fundido), fundido, "entre 1 y la mitad de las muestras");
        int n = s.Length - fundido;
        var r = new float[n];
        Array.Copy(s, r, n);
        for (int i = 0; i < fundido; i++)
        {
            float w = i / (float)fundido;
            r[i] = s[i] * w + s[n + i] * (1f - w);
        }
        return r;
    }

    static double Forma(Onda onda, double fase)
    {
        switch (onda)
        {
            case Onda.Triangulo:
                double x = fase / (2.0 * Math.PI);
                x -= Math.Floor(x);
                return x < 0.25 ? 4.0 * x : x < 0.75 ? 2.0 - 4.0 * x : 4.0 * x - 4.0;
            case Onda.Cuadrada:
                // Suavizada (solo los tres primeros armonicos) para que no suene aspera.
                return (Math.Sin(fase) + Math.Sin(3.0 * fase) / 3.0 + Math.Sin(5.0 * fase) / 5.0) * 0.9;
            default:
                return Math.Sin(fase);
        }
    }
}
