using System;
using NUnit.Framework;

// Tests del avance del Tutorial (SecuenciaTutorial).
public class SecuenciaTutorialTests
{
    [Test]
    public void AlEmpezar_PrimerPasoSinCelebrar()
    {
        var s = new SecuenciaTutorial(3, 1f, 10f);
        Assert.AreEqual(0, s.Paso);
        Assert.AreEqual(10f, s.InicioPaso);
        Assert.IsFalse(s.Celebrando);
        Assert.IsFalse(s.Terminada);
        Assert.AreEqual(3, s.Total);
    }

    [Test]
    public void SinHacerlo_NoAvanza()
    {
        var s = new SecuenciaTutorial(3, 1f, 0f);
        Assert.IsFalse(s.Actualizar(5f, false));
        Assert.AreEqual(0, s.Paso);
        Assert.IsFalse(s.Celebrando);
    }

    [Test]
    public void AlHacerlo_CelebraAntesDeAvanzar()
    {
        var s = new SecuenciaTutorial(3, 1f, 0f);
        Assert.IsFalse(s.Actualizar(2f, true));
        Assert.IsTrue(s.Celebrando);
        Assert.AreEqual(0, s.Paso);
        // Durante la celebracion da igual si sigue hecho o no.
        Assert.IsFalse(s.Actualizar(2.5f, false));
        Assert.AreEqual(0, s.Paso);
    }

    [Test]
    public void TrasLaCelebracion_PasaAlSiguiente()
    {
        var s = new SecuenciaTutorial(3, 1f, 0f);
        s.Actualizar(2f, true);
        Assert.IsTrue(s.Actualizar(3f, false));
        Assert.AreEqual(1, s.Paso);
        Assert.AreEqual(3f, s.InicioPaso);
        Assert.IsFalse(s.Celebrando);
    }

    [Test]
    public void TodosLosPasos_Terminada()
    {
        var s = new SecuenciaTutorial(2, 0.5f, 0f);
        s.Actualizar(1f, true);
        Assert.IsTrue(s.Actualizar(2f, false));
        s.Actualizar(3f, true);
        Assert.IsTrue(s.Actualizar(4f, false));
        Assert.IsTrue(s.Terminada);
        Assert.IsFalse(s.Actualizar(5f, true));
        Assert.AreEqual(2, s.Paso);
    }

    [Test]
    public void Saltar_Terminada()
    {
        var s = new SecuenciaTutorial(3, 1f, 0f);
        s.Actualizar(1f, true);
        s.Saltar();
        Assert.IsTrue(s.Terminada);
        Assert.IsFalse(s.Celebrando);
    }

    [Test]
    public void SinPasos_Error()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SecuenciaTutorial(0, 1f, 0f));
    }

    [Test]
    public void CelebracionNegativa_Error()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SecuenciaTutorial(2, -1f, 0f));
    }
}
