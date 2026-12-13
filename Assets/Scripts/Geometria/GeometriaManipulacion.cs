using System.Collections.Generic;
using UnityEngine;

// Calculos de la seleccion y manipulacion de plantas (Manipulador). Sin estado y sin el SDK de
// Meta: esta en su propio ensamblado (ProyectoAR.Geometria) para poder probarlo con tests de
// EditMode (Assets/Tests/EditMode).
public static class GeometriaManipulacion
{
    // Hombro aproximado a partir de la cabeza: el rayo de seleccion sale de aqui y pasa por los
    // nudillos del indice. Asi apunta hacia donde va el brazo y no se mueve al juntar los dedos.
    // 'adelante' y 'arriba' son los ejes de la cabeza; solo se usa su giro horizontal.
    public static Vector3 Hombro(Vector3 cabeza, Vector3 adelante, Vector3 arriba, bool derecha, float bajada, float lado)
    {
        Vector3 plano = AdelanteHorizontal(adelante, arriba);
        Vector3 derechaPlano = Vector3.Cross(Vector3.up, plano); // en Unity: up x forward = right
        return cabeza + Vector3.down * bajada + derechaPlano * (derecha ? lado : -lado);
    }

    // Hacia donde mira la cabeza en horizontal (normalizado). Mirando justo hacia abajo (o arriba),
    // lo que apunta al frente es el 'arriba' de la cabeza.
    public static Vector3 AdelanteHorizontal(Vector3 adelante, Vector3 arriba)
    {
        Vector3 plano = new Vector3(adelante.x, 0f, adelante.z);
        if (plano.sqrMagnitude < 1e-6f) plano = new Vector3(arriba.x, 0f, arriba.z);
        if (plano.sqrMagnitude < 1e-6f) plano = Vector3.forward;
        return plano.normalized;
    }

    // Indice de la caja que toca el rayo, la mas cercana a su origen, o -1 si no toca ninguna a
    // menos de 'alcance'. Cada caja se agranda 'margen' metros por cada lado, mas 'margenPorMetro'
    // por cada metro de distancia, para que las plantas lejanas (que se ven pequenas) sean faciles
    // de elegir. Las cajas que estan detras del origen no cuentan.
    public static int ElegirCaja(Ray rayo, IReadOnlyList<Bounds> cajas, float margen, float margenPorMetro, float alcance)
    {
        int mejor = -1;
        float mejorDist = alcance;
        Vector3 dir = rayo.direction.normalized;
        for (int i = 0; i < cajas.Count; i++)
        {
            Bounds b = cajas[i];
            Vector3 hacia = b.center - rayo.origin;
            if (Vector3.Dot(hacia, dir) <= 0f) continue;
            b.Expand(2f * (margen + margenPorMetro * hacia.magnitude)); // Expand suma al tamano total
            if (!b.IntersectRay(new Ray(rayo.origin, dir), out float d)) continue;
            d = Mathf.Max(0f, d);
            if (d < mejorDist)
            {
                mejorDist = d;
                mejor = i;
            }
        }
        return mejor;
    }

    // Giro, en grados entre -180 y 180, de la rotacion 'q' alrededor de 'eje' (la parte "twist" de
    // la descomposicion swing-twist). Para la rotacion de la muneca alrededor del antebrazo.
    public static float GiroAlrededor(Quaternion q, Vector3 eje)
    {
        if (eje.sqrMagnitude < 1e-8f) return 0f;
        eje.Normalize();
        float p = q.x * eje.x + q.y * eje.y + q.z * eje.z;
        return Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(p, q.w) * Mathf.Rad2Deg);
    }

    // Escala con las dos manos: proporcional a la distancia entre los dos pellizcos, entre min y max.
    public static float EscalaDosManos(float escalaInicial, float distInicial, float distActual, float min, float max)
    {
        if (distInicial < 1e-4f) return Mathf.Clamp(escalaInicial, min, max);
        return Mathf.Clamp(escalaInicial * distActual / distInicial, min, max);
    }

    // Hacia donde crece una planta apoyada en una superficie de normal 'n', con los mismos umbrales
    // que las semillas (SeedThrower): en suelo o mesa hacia arriba, en el techo hacia abajo y en la
    // pared hacia fuera en horizontal. Redondear asi evita que tiemble con el ruido de la normal.
    public static Vector3 NormalDeApoyo(Vector3 n)
    {
        if (n.sqrMagnitude < 1e-8f) return Vector3.up;
        n.Normalize();
        if (n.y > 0.7f) return Vector3.up;
        if (n.y < -0.5f) return Vector3.down;
        var h = new Vector3(n.x, 0f, n.z);
        return h.sqrMagnitude > 1e-6f ? h.normalized : n;
    }

    // Rotacion de una planta llevada a otra superficie: lo que apuntaba a 'apoyoInicial' (hacia
    // donde crecia) pasa a apuntar a 'apoyoNuevo', y ademas gira 'giro' grados alrededor de el.
    public static Quaternion RotacionApoyada(Quaternion rotInicial, Vector3 apoyoInicial, Vector3 apoyoNuevo, float giro)
    {
        return Quaternion.AngleAxis(giro, apoyoNuevo) * Quaternion.FromToRotation(apoyoInicial, apoyoNuevo) * rotInicial;
    }
}
