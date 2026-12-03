using NUnit.Framework;
using UnityEngine;

public class SuperficieTests
{
    [Test]
    public void NormalHaciaArribaEsSuelo()
    {
        Assert.AreEqual(TipoSuperficie.Suelo, Superficie.Clasificar(Vector3.up));
    }

    [Test]
    public void NormalHaciaAbajoEsTecho()
    {
        Assert.AreEqual(TipoSuperficie.Techo, Superficie.Clasificar(Vector3.down));
    }

    [Test]
    public void NormalHorizontalEsPared()
    {
        Assert.AreEqual(TipoSuperficie.Pared, Superficie.Clasificar(Vector3.forward));
        Assert.AreEqual(TipoSuperficie.Pared, Superficie.Clasificar(new Vector3(-1f, 0.3f, 0f)));
    }

    [Test]
    public void NoHaceFaltaNormalizar()
    {
        Assert.AreEqual(TipoSuperficie.Suelo, Superficie.Clasificar(new Vector3(0f, 5f, 0.1f)));
        Assert.AreEqual(TipoSuperficie.Pared, Superficie.Clasificar(new Vector3(10f, 5f, 0f)));
    }

    [Test]
    public void UmbralEstaCercaDe45Grados()
    {
        // n.y = 0.707 queda por encima del umbral 0.7: rampa de 45 grados cuenta como suelo,
        // una un poco mas inclinada ya es pared.
        Assert.AreEqual(TipoSuperficie.Suelo, Superficie.Clasificar(new Vector3(1f, 1f, 0f)));
        Assert.AreEqual(TipoSuperficie.Pared, Superficie.Clasificar(new Vector3(1.1f, 1f, 0f)));
    }

    [Test]
    public void NormalNulaEsPared()
    {
        Assert.AreEqual(TipoSuperficie.Pared, Superficie.Clasificar(Vector3.zero));
    }
}

public class CrecimientoTests
{
    const float Tolerancia = 1e-4f;

    [Test]
    public void EmpiezaEnCeroYAcabaEnUno()
    {
        Assert.AreEqual(0f, Crecimiento.Escala(0f, 1.2f), Tolerancia);
        Assert.AreEqual(1f, Crecimiento.Escala(1.2f, 1.2f), Tolerancia);
        Assert.AreEqual(1f, Crecimiento.Escala(10f, 1.2f), Tolerancia);
    }

    [Test]
    public void EdadNegativaEsCero()
    {
        Assert.AreEqual(0f, Crecimiento.Escala(-1f, 1f), Tolerancia);
    }

    [Test]
    public void DuracionNoPositivaCreceAlInstante()
    {
        Assert.AreEqual(1f, Crecimiento.Escala(0f, 0f));
        Assert.AreEqual(1f, Crecimiento.Escala(0f, -1f));
    }

    [Test]
    public void ReboteEsPequenoYNuncaNegativo()
    {
        for (int i = 0; i <= 100; i++)
        {
            float e = Crecimiento.Escala(i / 100f, 1f);
            Assert.That(e, Is.InRange(0f, 1.06f), "t=" + i / 100f);
        }
    }

    [Test]
    public void FactorEscalaUsaElLadoMasLargo()
    {
        Assert.AreEqual(0.5f, Crecimiento.FactorEscala(new Vector3(0.2f, 2f, 1f), 1f), Tolerancia);
        Assert.AreEqual(3f, Crecimiento.FactorEscala(new Vector3(0.1f, 0.05f, 0.1f), 0.3f), Tolerancia);
    }

    [Test]
    public void FactorEscalaSinTamanoNoEscala()
    {
        Assert.AreEqual(1f, Crecimiento.FactorEscala(Vector3.zero, 0.3f));
        Assert.AreEqual(1f, Crecimiento.FactorEscala(Vector3.one, 0f));
    }
}
