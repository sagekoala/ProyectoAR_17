using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Tests de los calculos de la navegacion por el Invernadero (GeometriaNavegacion).
public class GeometriaNavegacionTests
{
    const float Tol = 1e-4f;

    static void Igual(Vector3 esperado, Vector3 real)
    {
        Assert.That((esperado - real).magnitude, Is.LessThan(Tol), "esperado " + esperado + ", real " + real);
    }

    static Caja Cubo(Vector3 centro, float lado)
    {
        return new Caja(centro, Quaternion.identity, Vector3.one * (lado * 0.5f));
    }

    // ---------- RayoCaja ----------

    [Test]
    public void RayoCaja_DeFrente_ChocaConLaCaraCercana()
    {
        var caja = Cubo(new Vector3(0f, 0f, 5f), 2f);
        Assert.IsTrue(GeometriaNavegacion.RayoCaja(Vector3.zero, Vector3.forward, caja, 10f, out float d, out Vector3 n));
        Assert.That(d, Is.EqualTo(4f).Within(Tol));
        Igual(Vector3.back, n);
    }

    [Test]
    public void RayoCaja_DesdeArriba_NormalHaciaArriba()
    {
        var caja = Cubo(Vector3.zero, 2f);
        Assert.IsTrue(GeometriaNavegacion.RayoCaja(new Vector3(0.3f, 5f, -0.2f), Vector3.down, caja, 10f, out float d, out Vector3 n));
        Assert.That(d, Is.EqualTo(4f).Within(Tol));
        Igual(Vector3.up, n);
    }

    [Test]
    public void RayoCaja_DireccionSinNormalizar_DistanciaEnMetros()
    {
        var caja = Cubo(new Vector3(0f, 0f, 5f), 2f);
        Assert.IsTrue(GeometriaNavegacion.RayoCaja(Vector3.zero, Vector3.forward * 7f, caja, 10f, out float d, out _));
        Assert.That(d, Is.EqualTo(4f).Within(Tol));
    }

    [Test]
    public void RayoCaja_Fallando_NoChoca()
    {
        var caja = Cubo(new Vector3(0f, 0f, 5f), 2f);
        Assert.IsFalse(GeometriaNavegacion.RayoCaja(new Vector3(3f, 0f, 0f), Vector3.forward, caja, 10f, out _, out _));
    }

    [Test]
    public void RayoCaja_CajaDetras_NoChoca()
    {
        var caja = Cubo(new Vector3(0f, 0f, -5f), 2f);
        Assert.IsFalse(GeometriaNavegacion.RayoCaja(Vector3.zero, Vector3.forward, caja, 10f, out _, out _));
    }

    [Test]
    public void RayoCaja_MasLejosDelAlcance_NoChoca()
    {
        var caja = Cubo(new Vector3(0f, 0f, 5f), 2f);
        Assert.IsFalse(GeometriaNavegacion.RayoCaja(Vector3.zero, Vector3.forward, caja, 3.9f, out _, out _));
    }

    [Test]
    public void RayoCaja_EmpezandoDentro_NoChoca()
    {
        var caja = Cubo(Vector3.zero, 2f);
        Assert.IsFalse(GeometriaNavegacion.RayoCaja(Vector3.zero, Vector3.forward, caja, 10f, out _, out _));
    }

    [Test]
    public void RayoCaja_CajaGirada_UsaSuCara()
    {
        // Tejado inclinado 45 grados alrededor de X: su cara de arriba mira hacia arriba y atras.
        var giro = Quaternion.AngleAxis(-45f, Vector3.right);
        var caja = new Caja(new Vector3(0f, 0f, 0f), giro, new Vector3(1f, 0.05f, 1f));
        Assert.IsTrue(GeometriaNavegacion.RayoCaja(new Vector3(0f, 5f, 0f), Vector3.down, caja, 10f, out _, out Vector3 n));
        Igual(giro * Vector3.up, n);
        Assert.That(n.y, Is.GreaterThan(0.6f));
    }

    [Test]
    public void RayoCaja_ParaleloPorFuera_NoChoca()
    {
        var caja = Cubo(Vector3.zero, 2f);
        Assert.IsFalse(GeometriaNavegacion.RayoCaja(new Vector3(0f, 2f, -5f), Vector3.forward, caja, 10f, out _, out _));
    }

    // ---------- RayoCajas y Arco ----------

    [Test]
    public void RayoCajas_EligeLaMasCercana()
    {
        var cajas = new List<Caja> { Cubo(new Vector3(0f, 0f, 8f), 2f), Cubo(new Vector3(0f, 0f, 4f), 2f) };
        int i = GeometriaNavegacion.RayoCajas(Vector3.zero, Vector3.forward, cajas, 20f, out Vector3 p, out _);
        Assert.That(i, Is.EqualTo(1));
        Igual(new Vector3(0f, 0f, 3f), p);
    }

    [Test]
    public void RayoCajas_SinChoque_DevuelveMenosUno()
    {
        var cajas = new List<Caja> { Cubo(new Vector3(0f, 0f, 8f), 2f) };
        Assert.That(GeometriaNavegacion.RayoCajas(Vector3.zero, Vector3.up, cajas, 20f, out _, out _), Is.EqualTo(-1));
    }

    [Test]
    public void Arco_CaeEnElSuelo()
    {
        var suelo = new List<Caja> { new Caja(new Vector3(0f, -0.05f, 0f), Quaternion.identity, new Vector3(50f, 0.05f, 50f)) };
        var puntos = new List<Vector3>();
        int i = GeometriaNavegacion.Arco(new Vector3(0f, 1.2f, 0f), new Vector3(0f, 2f, 5f), 9.81f, 0.02f, 200,
                                         suelo, puntos, out Vector3 p, out Vector3 n);
        Assert.That(i, Is.EqualTo(0));
        Assert.That(p.y, Is.EqualTo(0f).Within(1e-3f));
        Assert.That(p.z, Is.GreaterThan(2f));
        Igual(Vector3.up, n);
        Igual(p, puntos[puntos.Count - 1]);
    }

    [Test]
    public void Arco_SinNadaDelante_RecorreTodosLosPasos()
    {
        var puntos = new List<Vector3>();
        int i = GeometriaNavegacion.Arco(Vector3.zero, Vector3.forward, 9.81f, 0.1f, 10,
                                         new List<Caja>(), puntos, out _, out _);
        Assert.That(i, Is.EqualTo(-1));
        Assert.That(puntos.Count, Is.EqualTo(11));
    }

    // ---------- Teletransportar ----------

    [Test]
    public void Teletransportar_SinGiro_DestinoBajoLaCabeza()
    {
        var cabeza = new Vector3(0.5f, 1.6f, -1f);
        var destino = new Vector3(2f, 0f, 3f);
        GeometriaNavegacion.Teletransportar(Vector3.zero, Quaternion.identity, cabeza, destino, 0f,
                                            out Vector3 pos, out Quaternion giro);
        Igual(new Vector3(cabeza.x, 0f, cabeza.z), pos + giro * destino);
        Assert.That(pos.y, Is.EqualTo(0f).Within(Tol));
    }

    [Test]
    public void Teletransportar_ConGiro_DestinoBajoLaCabezaYMiraALaDerecha()
    {
        var cabeza = new Vector3(0f, 1.6f, 0f);
        var destino = new Vector3(2f, 0f, 3f);
        GeometriaNavegacion.Teletransportar(Vector3.zero, Quaternion.identity, cabeza, destino, 90f,
                                            out Vector3 pos, out Quaternion giro);
        Igual(Vector3.zero, pos + giro * destino);
        // Lo que ahora tienes delante (+Z del mundo) es lo que antes estaba a tu derecha (+X).
        Igual(Vector3.right, Quaternion.Inverse(giro) * Vector3.forward);
    }

    [Test]
    public void Teletransportar_RespetaElGiroQueYaTenia()
    {
        var raizGiro = Quaternion.AngleAxis(30f, Vector3.up);
        var raizPos = new Vector3(1f, 0f, 2f);
        var cabeza = new Vector3(0f, 1.6f, 0f);
        var destinoLocal = new Vector3(-1f, 0f, 4f);
        Vector3 destino = raizPos + raizGiro * destinoLocal;
        GeometriaNavegacion.Teletransportar(raizPos, raizGiro, cabeza, destino, -45f, out Vector3 pos, out Quaternion giro);
        Igual(Vector3.zero, pos + giro * destinoLocal);
    }

    // ---------- Arrastre, inercia y limites ----------

    [Test]
    public void Arrastre_IgnoraLaAlturaYAplicaLaGanancia()
    {
        Igual(new Vector3(0f, 0f, -0.6f), GeometriaNavegacion.Arrastre(new Vector3(0f, 1f, 0.5f), new Vector3(0f, 1.3f, 0.2f), 2f));
    }

    [Test]
    public void Inercia_SeReduceConElTiempo()
    {
        Vector3 v = GeometriaNavegacion.Inercia(Vector3.forward * 2f, 0.3f, 0.3f);
        Assert.That(v.z, Is.EqualTo(2f * Mathf.Exp(-1f)).Within(Tol));
        Igual(Vector3.zero, GeometriaNavegacion.Inercia(Vector3.forward, 0.1f, 0f));
    }

    [Test]
    public void MantenerDentro_DentroNoCambia()
    {
        Igual(Vector3.zero, GeometriaNavegacion.MantenerDentro(new Vector3(1f, 1.6f, 2f), new Vector2(-4f, -6f), new Vector2(4f, 6f)));
    }

    [Test]
    public void MantenerDentro_FueraVuelveAlBorde()
    {
        Igual(new Vector3(-1f, 0f, 2f), GeometriaNavegacion.MantenerDentro(new Vector3(5f, 1.6f, -8f), new Vector2(-4f, -6f), new Vector2(4f, 6f)));
    }

    [Test]
    public void PuntoLibre_FueraDelRectangulo_NoVale()
    {
        Assert.IsFalse(GeometriaNavegacion.PuntoLibre(new Vector3(5f, 0f, 0f), new Vector2(-4f, -6f), new Vector2(4f, 6f), new List<Caja>(), 0.2f));
    }

    [Test]
    public void PuntoLibre_EncimaDeUnaMesa_NoVale()
    {
        var mesas = new List<Caja> { new Caja(new Vector3(0f, 0.4f, 0f), Quaternion.identity, new Vector3(1f, 0.4f, 0.5f)) };
        Assert.IsFalse(GeometriaNavegacion.PuntoLibre(new Vector3(0.5f, 0f, 0.6f), new Vector2(-4f, -6f), new Vector2(4f, 6f), mesas, 0.2f));
        Assert.IsTrue(GeometriaNavegacion.PuntoLibre(new Vector3(0.5f, 0f, 1f), new Vector2(-4f, -6f), new Vector2(4f, 6f), mesas, 0.2f));
    }

    [Test]
    public void Suave_EmpiezaYAcabaEnSuSitio()
    {
        Assert.That(GeometriaNavegacion.Suave(-1f), Is.EqualTo(0f));
        Assert.That(GeometriaNavegacion.Suave(0.5f), Is.EqualTo(0.5f).Within(Tol));
        Assert.That(GeometriaNavegacion.Suave(2f), Is.EqualTo(1f));
    }
}
