using NUnit.Framework;
using UnityEngine;

// Tests de la colocacion del panel del Tutorial (GeometriaPanel) y del frente horizontal.
public class GeometriaPanelTests
{
    const float Tol = 1e-4f;
    static readonly Vector3 Cabeza = new Vector3(0f, 1.6f, 0f);

    static void Igual(Vector3 esperado, Vector3 real)
    {
        Assert.That((esperado - real).magnitude, Is.LessThan(Tol), "esperado " + esperado + ", real " + real);
    }

    [Test]
    public void AdelanteHorizontal_QuitaLaInclinacion()
    {
        Igual(Vector3.forward, GeometriaManipulacion.AdelanteHorizontal(new Vector3(0f, -0.8f, 0.6f), Vector3.up));
    }

    [Test]
    public void AdelanteHorizontal_MirandoAbajo_UsaElArriba()
    {
        Igual(Vector3.right, GeometriaManipulacion.AdelanteHorizontal(Vector3.down, Vector3.right));
    }

    [Test]
    public void Delante_ADistanciaYAltura()
    {
        Igual(new Vector3(0f, 1.55f, 1.1f), GeometriaPanel.Delante(Cabeza, Vector3.forward, Vector3.up, 1.1f, -0.05f));
    }

    [Test]
    public void Delante_MirandoAbajo_SigueALaAlturaDeLosOjos()
    {
        var abajo = new Vector3(0f, -0.8f, 0.6f);
        Igual(new Vector3(0f, 1.55f, 1.1f), GeometriaPanel.Delante(Cabeza, abajo, Vector3.up, 1.1f, -0.05f));
    }

    [Test]
    public void DebeSeguir_PanelDelante_No()
    {
        var panel = new Vector3(0f, 1.55f, 1.1f);
        Assert.IsFalse(GeometriaPanel.DebeSeguir(Cabeza, Vector3.forward, Vector3.up, panel, 25f, 1.1f, 0.5f));
    }

    [Test]
    public void DebeSeguir_CabezaGirada_Si()
    {
        var panel = new Vector3(0f, 1.55f, 1.1f);
        var girada = Quaternion.Euler(0f, 40f, 0f) * Vector3.forward;
        Assert.IsTrue(GeometriaPanel.DebeSeguir(Cabeza, girada, Vector3.up, panel, 25f, 1.1f, 0.5f));
    }

    [Test]
    public void DebeSeguir_MirandoLasManos_No()
    {
        var panel = new Vector3(0f, 1.55f, 1.1f);
        var abajo = new Vector3(0f, -0.8f, 0.6f);
        Assert.IsFalse(GeometriaPanel.DebeSeguir(Cabeza, abajo, Vector3.up, panel, 25f, 1.1f, 0.5f));
    }

    [Test]
    public void DebeSeguir_TeHasAlejado_Si()
    {
        var panel = new Vector3(0f, 1.55f, 2f);
        Assert.IsTrue(GeometriaPanel.DebeSeguir(Cabeza, Vector3.forward, Vector3.up, panel, 25f, 1.1f, 0.5f));
    }

    [Test]
    public void DebeSeguir_PanelEnLaCabeza_Si()
    {
        Assert.IsTrue(GeometriaPanel.DebeSeguir(Cabeza, Vector3.forward, Vector3.up, Cabeza, 25f, 1.1f, 0.5f));
    }
}
