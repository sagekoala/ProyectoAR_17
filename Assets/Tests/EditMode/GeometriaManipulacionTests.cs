using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Tests de los calculos del modo Mover (GeometriaManipulacion).
// Window > General > Test Runner > EditMode > Run All.
public class GeometriaManipulacionTests
{
    const float Tol = 1e-4f;

    static void Igual(Vector3 esperado, Vector3 real)
    {
        Assert.That((esperado - real).magnitude, Is.LessThan(Tol), "esperado " + esperado + ", real " + real);
    }

    // ---------- Hombro ----------

    [Test]
    public void Hombro_MirandoAlFrente_QuedaDebajoYAlLado()
    {
        var cabeza = new Vector3(0f, 1.6f, 0f);
        Igual(new Vector3(0.17f, 1.4f, 0f), GeometriaManipulacion.Hombro(cabeza, Vector3.forward, Vector3.up, true, 0.2f, 0.17f));
        Igual(new Vector3(-0.17f, 1.4f, 0f), GeometriaManipulacion.Hombro(cabeza, Vector3.forward, Vector3.up, false, 0.2f, 0.17f));
    }

    [Test]
    public void Hombro_GiraConLaCabeza()
    {
        // Mirando hacia +X, la derecha es -Z.
        Igual(new Vector3(0f, -0.2f, -0.17f), GeometriaManipulacion.Hombro(Vector3.zero, Vector3.right, Vector3.up, true, 0.2f, 0.17f));
    }

    [Test]
    public void Hombro_MirandoAbajo_UsaElArribaDeLaCabeza()
    {
        Igual(new Vector3(0.17f, -0.2f, 0f), GeometriaManipulacion.Hombro(Vector3.zero, Vector3.down, Vector3.forward, true, 0.2f, 0.17f));
    }

    [Test]
    public void Hombro_SoloUsaElGiroHorizontal()
    {
        // Mirar hacia arriba o abajo no cambia el hombro.
        var inclinada = new Vector3(0f, -0.7f, 0.7f);
        Igual(GeometriaManipulacion.Hombro(Vector3.zero, Vector3.forward, Vector3.up, true, 0.2f, 0.17f),
              GeometriaManipulacion.Hombro(Vector3.zero, inclinada, Vector3.up, true, 0.2f, 0.17f));
    }

    // ---------- ElegirCaja ----------

    static readonly Ray AlFrente = new Ray(Vector3.zero, Vector3.forward);

    static List<Bounds> Cajas(params Bounds[] cajas) => new List<Bounds>(cajas);

    static Bounds Caja(float x, float y, float z, float lado) => new Bounds(new Vector3(x, y, z), Vector3.one * lado);

    [Test]
    public void ElegirCaja_SinCajas_Ninguna()
    {
        Assert.AreEqual(-1, GeometriaManipulacion.ElegirCaja(AlFrente, Cajas(), 0.03f, 0.02f, 5f));
    }

    [Test]
    public void ElegirCaja_CajaDelante_LaElige()
    {
        Assert.AreEqual(0, GeometriaManipulacion.ElegirCaja(AlFrente, Cajas(Caja(0f, 0f, 2f, 0.2f)), 0.03f, 0.02f, 5f));
    }

    [Test]
    public void ElegirCaja_CajaApartada_NoLaElige()
    {
        Assert.AreEqual(-1, GeometriaManipulacion.ElegirCaja(AlFrente, Cajas(Caja(1f, 0f, 2f, 0.2f)), 0.03f, 0.02f, 5f));
    }

    [Test]
    public void ElegirCaja_DosEnLinea_EligeLaMasCercana()
    {
        var cajas = Cajas(Caja(0f, 0f, 4f, 0.2f), Caja(0f, 0f, 2f, 0.2f));
        Assert.AreEqual(1, GeometriaManipulacion.ElegirCaja(AlFrente, cajas, 0.03f, 0.02f, 5f));
    }

    [Test]
    public void ElegirCaja_MasAllaDelAlcance_NoLaElige()
    {
        Assert.AreEqual(-1, GeometriaManipulacion.ElegirCaja(AlFrente, Cajas(Caja(0f, 0f, 6f, 0.2f)), 0.03f, 0.02f, 5f));
    }

    [Test]
    public void ElegirCaja_Detras_NoLaElige()
    {
        Assert.AreEqual(-1, GeometriaManipulacion.ElegirCaja(AlFrente, Cajas(Caja(0f, 0f, -2f, 0.2f)), 0.03f, 0.02f, 5f));
    }

    [Test]
    public void ElegirCaja_MargenPorMetro_AyudaConLasLejanas()
    {
        // Caja de 10 cm a 20 cm del rayo y a 4 m: sin margen no se toca; con 5 cm por metro, si.
        var cajas = Cajas(Caja(0.2f, 0f, 4f, 0.1f));
        Assert.AreEqual(-1, GeometriaManipulacion.ElegirCaja(AlFrente, cajas, 0f, 0f, 5f));
        Assert.AreEqual(0, GeometriaManipulacion.ElegirCaja(AlFrente, cajas, 0f, 0.05f, 5f));
    }

    [Test]
    public void ElegirCaja_DireccionSinNormalizar_FuncionaIgual()
    {
        var rayo = new Ray(Vector3.zero, Vector3.forward * 3f);
        Assert.AreEqual(0, GeometriaManipulacion.ElegirCaja(rayo, Cajas(Caja(0f, 0f, 2f, 0.2f)), 0.03f, 0.02f, 5f));
    }

    // ---------- GiroAlrededor ----------

    [TestCase(30f)]
    [TestCase(-45f)]
    [TestCase(170f)]
    public void GiroAlrededor_GiroPuro_DevuelveElAngulo(float grados)
    {
        Assert.AreEqual(grados, GeometriaManipulacion.GiroAlrededor(Quaternion.AngleAxis(grados, Vector3.up), Vector3.up), 1e-3f);
    }

    [Test]
    public void GiroAlrededor_MasDe180_SeDevuelveEntreMenos180Y180()
    {
        Assert.AreEqual(-160f, GeometriaManipulacion.GiroAlrededor(Quaternion.AngleAxis(200f, Vector3.up), Vector3.up), 1e-3f);
    }

    [Test]
    public void GiroAlrededor_GiroAlrededorDeOtroEje_EsCero()
    {
        Assert.AreEqual(0f, GeometriaManipulacion.GiroAlrededor(Quaternion.AngleAxis(40f, Vector3.right), Vector3.forward), 1e-3f);
    }

    [Test]
    public void GiroAlrededor_SeparaElGiroDelBalanceo()
    {
        var q = Quaternion.AngleAxis(30f, Vector3.right) * Quaternion.AngleAxis(25f, Vector3.forward);
        Assert.AreEqual(25f, GeometriaManipulacion.GiroAlrededor(q, Vector3.forward), 1e-3f);
    }

    [Test]
    public void GiroAlrededor_CuaternionNegado_MismoGiro()
    {
        var q = Quaternion.AngleAxis(30f, Vector3.up);
        var negado = new Quaternion(-q.x, -q.y, -q.z, -q.w);
        Assert.AreEqual(30f, GeometriaManipulacion.GiroAlrededor(negado, Vector3.up), 1e-3f);
    }

    [Test]
    public void GiroAlrededor_EjeNulo_EsCero()
    {
        Assert.AreEqual(0f, GeometriaManipulacion.GiroAlrededor(Quaternion.AngleAxis(30f, Vector3.up), Vector3.zero));
    }

    // ---------- EscalaDosManos ----------

    [Test]
    public void EscalaDosManos_ProporcionalALaDistancia()
    {
        Assert.AreEqual(2f, GeometriaManipulacion.EscalaDosManos(1f, 0.2f, 0.4f, 0.4f, 2.5f), Tol);
        Assert.AreEqual(1f, GeometriaManipulacion.EscalaDosManos(1.5f, 0.3f, 0.2f, 0.4f, 2.5f), Tol);
    }

    [Test]
    public void EscalaDosManos_SeLimita()
    {
        Assert.AreEqual(2.5f, GeometriaManipulacion.EscalaDosManos(1f, 0.2f, 1f, 0.4f, 2.5f), Tol);
        Assert.AreEqual(0.4f, GeometriaManipulacion.EscalaDosManos(1f, 0.4f, 0.1f, 0.4f, 2.5f), Tol);
    }

    [Test]
    public void EscalaDosManos_ManosJuntasAlEmpezar_NoCambia()
    {
        Assert.AreEqual(1.2f, GeometriaManipulacion.EscalaDosManos(1.2f, 0f, 0.3f, 0.4f, 2.5f), Tol);
    }

    // ---------- NormalDeApoyo ----------

    [Test]
    public void NormalDeApoyo_SueloYMesa_HaciaArriba()
    {
        Igual(Vector3.up, GeometriaManipulacion.NormalDeApoyo(new Vector3(0.1f, 0.99f, 0f)));
    }

    [Test]
    public void NormalDeApoyo_Techo_HaciaAbajo()
    {
        Igual(Vector3.down, GeometriaManipulacion.NormalDeApoyo(new Vector3(0.05f, -0.9f, 0.1f)));
    }

    [Test]
    public void NormalDeApoyo_Pared_HorizontalHaciaFuera()
    {
        Igual(new Vector3(0.6f, 0f, 0.8f), GeometriaManipulacion.NormalDeApoyo(new Vector3(0.6f, 0.3f, 0.8f)));
    }

    [Test]
    public void NormalDeApoyo_Nula_HaciaArriba()
    {
        Igual(Vector3.up, GeometriaManipulacion.NormalDeApoyo(Vector3.zero));
    }

    // ---------- RotacionApoyada ----------

    [Test]
    public void RotacionApoyada_DelSueloALaPared_CreceHaciaFuera()
    {
        var rot = GeometriaManipulacion.RotacionApoyada(Quaternion.identity, Vector3.up, Vector3.right, 0f);
        Igual(Vector3.right, rot * Vector3.up);
    }

    [Test]
    public void RotacionApoyada_ElGiroNoCambiaHaciaDondeCrece()
    {
        var rot = GeometriaManipulacion.RotacionApoyada(Quaternion.identity, Vector3.up, Vector3.right, 90f);
        Igual(Vector3.right, rot * Vector3.up);
    }

    [Test]
    public void RotacionApoyada_MismaSuperficie_SoloGira()
    {
        var rot = GeometriaManipulacion.RotacionApoyada(Quaternion.identity, Vector3.up, Vector3.up, 90f);
        Igual(Vector3.right, rot * Vector3.forward);
        Igual(Vector3.up, rot * Vector3.up);
    }

    [Test]
    public void RotacionApoyada_RotacionInicialGirada_LlegaAlTecho()
    {
        var inicial = Quaternion.Euler(0f, 37f, 0f);
        var rot = GeometriaManipulacion.RotacionApoyada(inicial, inicial * Vector3.up, Vector3.down, 0f);
        Igual(Vector3.down, rot * Vector3.up);
    }
}
