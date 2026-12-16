using System;
using NUnit.Framework;

// Tests de la sintesis de los efectos de sonido (Sintesis).
public class SintesisTests
{
    const int Hz = 48000;

    static int CrucesPorCero(float[] s, int desde, int hasta)
    {
        int n = 0;
        for (int i = desde + 1; i < hasta; i++)
            if ((s[i - 1] < 0f && s[i] >= 0f) || (s[i - 1] >= 0f && s[i] < 0f)) n++;
        return n;
    }

    static float Pico(float[] s)
    {
        float m = 0f;
        foreach (float v in s) m = Math.Max(m, Math.Abs(v));
        return m;
    }

    [Test]
    public void Nota_LaYOctava()
    {
        Assert.AreEqual(440f, Sintesis.Nota(0), 1e-3f);
        Assert.AreEqual(880f, Sintesis.Nota(12), 1e-3f);
        Assert.AreEqual(220f, Sintesis.Nota(-12), 1e-3f);
    }

    [Test]
    public void Muestras_SegunDuracion()
    {
        Assert.AreEqual(4800, Sintesis.Muestras(0.1f, Hz));
        Assert.AreEqual(0, Sintesis.Muestras(0f, Hz));
        Assert.AreEqual(0, Sintesis.Muestras(-1f, Hz));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sintesis.Muestras(1f, 0));
    }

    [Test]
    public void Tono_FrecuenciaCorrecta()
    {
        // 440 Hz durante 1 s cruza el cero unas 880 veces.
        var s = Sintesis.Tono(Hz, 1f, 440f, 440f, Onda.Seno, 0f, 0f, 1f);
        Assert.AreEqual(Hz, s.Length);
        Assert.AreEqual(880, CrucesPorCero(s, 0, s.Length), 3);
    }

    [Test]
    public void Tono_BarridoSube()
    {
        var s = Sintesis.Tono(Hz, 1f, 200f, 800f, Onda.Seno, 0f, 0f, 1f);
        int primera = CrucesPorCero(s, 0, s.Length / 2);
        int segunda = CrucesPorCero(s, s.Length / 2, s.Length);
        Assert.Greater(segunda, primera * 1.5f);
    }

    [Test]
    public void Tono_SinClicAlEmpezarNiAlAcabar()
    {
        foreach (Onda onda in Enum.GetValues(typeof(Onda)))
        {
            var s = Sintesis.Tono(Hz, 0.2f, 600f, 900f, onda, 0f, 0f, 1f);
            Assert.AreEqual(0f, s[0], 1e-6f, onda.ToString());
            Assert.Less(Math.Abs(s[s.Length - 1]), 0.01f, onda.ToString());
            Assert.LessOrEqual(Pico(s), 1f, onda.ToString());
        }
    }

    [Test]
    public void Tono_FrecuenciaNoPositiva_Falla()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Sintesis.Tono(Hz, 1f, 0f, 440f, Onda.Seno, 0f, 0f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sintesis.Tono(Hz, 1f, 440f, -1f, Onda.Seno, 0f, 0f, 1f));
    }

    [Test]
    public void Tono_DuracionCero_Vacio()
    {
        Assert.AreEqual(0, Sintesis.Tono(Hz, 0f, 440f, 440f, Onda.Seno, 0f, 0f, 1f).Length);
    }

    [Test]
    public void Envolvente_AtaqueYCaida()
    {
        Assert.AreEqual(0.0, Sintesis.Envolvente(0.0, 1.0, 0.1, 0.2), 1e-9);
        Assert.AreEqual(0.5, Sintesis.Envolvente(0.05, 1.0, 0.1, 0.2), 1e-9);
        Assert.AreEqual(1.0, Sintesis.Envolvente(0.1, 1.0, 0.1, 0.2), 1e-9);
        Assert.AreEqual(Math.Exp(-1.0), Sintesis.Envolvente(0.3, 1.0, 0.1, 0.2), 1e-9);
        Assert.AreEqual(0.0, Sintesis.Envolvente(1.0, 1.0, 0.1, 0.2), 1e-9);
        Assert.AreEqual(0.0, Sintesis.Envolvente(-0.1, 1.0, 0.1, 0.2), 1e-9);
    }

    [Test]
    public void Ruido_MismaSemillaMismoRuido()
    {
        var a = Sintesis.Ruido(Hz, 0.1f, 7, 2000f, 2000f, 0f, 0f, 1f);
        var b = Sintesis.Ruido(Hz, 0.1f, 7, 2000f, 2000f, 0f, 0f, 1f);
        var c = Sintesis.Ruido(Hz, 0.1f, 8, 2000f, 2000f, 0f, 0f, 1f);
        CollectionAssert.AreEqual(a, b);
        CollectionAssert.AreNotEqual(a, c);
    }

    [Test]
    public void Ruido_PasoBajoMasSuave()
    {
        // Con el corte bajo, el ruido cruza el cero muchas menos veces.
        var grave = Sintesis.Ruido(Hz, 0.5f, 1, 300f, 300f, 0f, 0f, 1f);
        var agudo = Sintesis.Ruido(Hz, 0.5f, 1, 12000f, 12000f, 0f, 0f, 1f);
        Assert.Less(CrucesPorCero(grave, 0, grave.Length) * 3, CrucesPorCero(agudo, 0, agudo.Length));
        Assert.LessOrEqual(Pico(agudo), 1f);
        Assert.AreEqual(0f, agudo[0], 1e-6f);
    }

    [Test]
    public void Mezclar_ConDesfase()
    {
        var r = Sintesis.Mezclar(new[] { 1f, 1f }, new[] { 1f, 1f, 1f }, 1, 0.5f);
        CollectionAssert.AreEqual(new[] { 1f, 1.5f, 0.5f, 0.5f }, r);
    }

    [Test]
    public void Mezclar_NoTocaLasEntradas()
    {
        var a = new[] { 1f, 2f };
        var b = new[] { 3f };
        Sintesis.Mezclar(a, b, 0);
        CollectionAssert.AreEqual(new[] { 1f, 2f }, a);
        Assert.Throws<ArgumentOutOfRangeException>(() => Sintesis.Mezclar(a, b, -1));
    }

    [Test]
    public void Normalizar_AlPico()
    {
        var s = Sintesis.Normalizar(new[] { 0.5f, -2f, 1f }, 0.8f);
        CollectionAssert.AreEqual(new[] { 0.2f, -0.8f, 0.4f }, s);
        CollectionAssert.AreEqual(new[] { 0f, 0f }, Sintesis.Normalizar(new[] { 0f, 0f }, 1f));
    }

    [Test]
    public void Bucle_SinSaltoAlRepetir()
    {
        var s = Sintesis.Tono(Hz, 0.5f, 100f, 100f, Onda.Seno, 0f, 0f, 1f);
        // Quita la rampa anti-clic para comprobar la union con una onda "llena".
        for (int i = 0; i < s.Length; i++) s[i] = (float)Math.Sin(2.0 * Math.PI * 100.0 * i / Hz + 0.3);
        const int fundido = 2000;
        var r = Sintesis.Bucle(s, fundido);
        Assert.AreEqual(s.Length - fundido, r.Length);
        // Del final al principio se avanza como entre dos muestras seguidas del original.
        float salto = Math.Abs(r[0] - r[r.Length - 1]);
        Assert.AreEqual(Math.Abs(s[r.Length] - s[r.Length - 1]), salto, 1e-6f);
        Assert.Less(salto, 0.02f);
    }

    [Test]
    public void Bucle_FundidoInvalido_Falla()
    {
        var s = new float[10];
        Assert.Throws<ArgumentOutOfRangeException>(() => Sintesis.Bucle(s, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sintesis.Bucle(s, 6));
    }
}
