using System.Collections.Generic;
using UnityEngine;

// Enredadera hecha con formas simples. En paredes trepa hacia arriba, en el techo cuelga hacia
// abajo y en suelo o mesa crece hacia arriba. Va apareciendo tramo a tramo.
// Se poda con el gesto de tijeras (Podadora): el tallo se corta por el tramo tocado y, tras una
// pausa, vuelve a crecer desde ahi.
public class Enredadera : MonoBehaviour
{
    const int Tramos = 16;
    const float Largo = 0.04f;
    const float Intervalo = 0.07f;
    const int MaxEnredaderas = 10;
    const int PiezasBase = 3;          // la base no se corta
    const float EsperaRebrote = 6f;
    static readonly Color ColorHoja = new Color(0.2f, 0.6f, 0.2f);

    static readonly List<Enredadera> todas = new List<Enredadera>();
    static Material baseMat;
    static bool matBuscado;

    readonly List<GameObject> piezas = new List<GameObject>();
    float nacio;
    int activas;

    public static Enredadera Plantar(Vector3 punto, Vector3 normal)
    {
        todas.RemoveAll(e => e == null);
        while (todas.Count >= MaxEnredaderas)
        {
            Destroy(todas[0].gameObject);
            todas.RemoveAt(0);
        }

        var go = new GameObject("Enredadera");
        go.transform.position = punto;
        var e = go.AddComponent<Enredadera>();
        e.Construir(normal.sqrMagnitude > 1e-8f ? normal.normalized : Vector3.up);
        go.AddComponent<Sed>().Ritmo = Sed.RitmoDe("Enredadera");
        Manipulable.Anadir(go, normal);
        Invernadero.Adoptar(go);
        todas.Add(e);
        return e;
    }

    // Corta las enredaderas que tengan un tramo a menos de 'radio' de 'punto': desaparece ese tramo
    // y todo lo que cuelga de el. true si corto alguna.
    public static bool Podar(Vector3 punto, float radio)
    {
        bool corto = false;
        foreach (var e in todas)
        {
            if (e == null) continue;
            int corte = -1;
            for (int i = PiezasBase; i < e.activas && i < e.piezas.Count; i++)
            {
                var p = e.piezas[i];
                if (p == null || !p.activeSelf) continue;
                if (Vector3.Distance(p.transform.position, punto) < radio) { corte = i; break; }
            }
            if (corte < 0) continue;

            Vector3 donde = e.piezas[corte].transform.position;
            for (int i = corte; i < e.piezas.Count; i++)
                if (e.piezas[i] != null) e.piezas[i].SetActive(false);
            e.activas = corte;
            // Update vuelve a sacar tramos cuando el tiempo desde 'nacio' pasa de 'corte': se mueve
            // 'nacio' para que eso ocurra justo al acabar la pausa.
            e.nacio = Time.time + EsperaRebrote - (corte - 1) * Intervalo / 1.5f;
            Podadora.Cortada(e, donde, ColorHoja);
            corto = true;
        }
        return corto;
    }

    // Copia quieta para ensenarla (menu): ya crecida, sin sed y no cuenta como planta.
    public static GameObject Vista()
    {
        var go = new GameObject("Vista Enredadera");
        var e = go.AddComponent<Enredadera>();
        e.Construir(Vector3.up);
        foreach (var p in e.piezas) p.SetActive(true);
        Destroy(e);
        return go;
    }

    void Construir(Vector3 n)
    {
        nacio = Time.time;

        Vector3 dir0, tangente;
        if (Mathf.Abs(n.y) > 0.7f)
        {
            dir0 = n; // suelo/mesa: hacia arriba; techo: hacia abajo
            tangente = Vector3.Cross(dir0, Vector3.right);
            if (tangente.sqrMagnitude < 1e-4f) tangente = Vector3.Cross(dir0, Vector3.forward);
        }
        else
        {
            dir0 = Vector3.up - n * Vector3.Dot(Vector3.up, n); // trepa por la pared
            tangente = Vector3.Cross(n, dir0);
        }
        dir0.Normalize();
        tangente.Normalize();

        Color tallo = new Color(0.2f, 0.4f, 0.12f);
        float fase = Random.Range(0f, 6.28f);
        Vector3 pos = n * 0.01f;

        for (int i = 0; i < Tramos; i++)
        {
            Vector3 dir = dir0 + tangente * Mathf.Sin(i * 0.8f + fase) * 0.6f;
            if (Mathf.Abs(n.y) <= 0.7f) dir += n * 0.15f; // un poco hacia fuera de la pared
            dir.Normalize();
            Vector3 sig = pos + dir * Largo;

            var seg = Forma(PrimitiveType.Cylinder, tallo);
            seg.transform.localPosition = (pos + sig) * 0.5f;
            seg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
            seg.transform.localScale = new Vector3(0.008f, Largo * 0.55f, 0.008f);
            piezas.Add(seg);

            if (i % 2 == 1)
            {
                float lado = (i % 4 == 1) ? 1f : -1f;
                Color verde = new Color(0.1f + Random.Range(0f, 0.15f), 0.5f + Random.Range(0f, 0.25f), 0.15f);
                var hoja = Forma(PrimitiveType.Sphere, verde);
                hoja.transform.localPosition = sig + tangente * lado * 0.025f;
                hoja.transform.localScale = new Vector3(0.05f, 0.014f, 0.035f);
                hoja.transform.localRotation = Quaternion.FromToRotation(Vector3.right, tangente * lado);
                piezas.Add(hoja);
            }
            pos = sig;
        }

        foreach (var p in piezas) p.SetActive(false);
    }

    GameObject Forma(PrimitiveType tipo, Color color)
    {
        var go = GameObject.CreatePrimitive(tipo);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);

        if (!matBuscado)
        {
            matBuscado = true;
            baseMat = Resources.Load<Material>("SeedMat");
        }

        var r = go.GetComponent<Renderer>();
        if (baseMat != null)
        {
            r.sharedMaterial = baseMat;
            var bloque = new MaterialPropertyBlock();
            bloque.SetColor("_BaseColor", color);
            r.SetPropertyBlock(bloque);
        }
        else
        {
            r.enabled = false;
        }
        return go;
    }

    void Update()
    {
        transform.localScale = Vector3.one * Ajustes.EscalaPlantas;
        int objetivo = Mathf.Min(piezas.Count, Mathf.FloorToInt((Time.time - nacio) / Intervalo * 1.5f) + 1);
        while (activas < objetivo)
        {
            if (piezas[activas] != null) piezas[activas].SetActive(true);
            activas++;
        }
    }
}
