using System.Collections.Generic;
using UnityEngine;

// Plantas hechas con primitivas, para cuando no hay modelos descargados en Resources/Plantas.
// Todas crecen hacia +Y local (la normal de la superficie) con la base en el origen.
// Usan copias de Resources/SeedMat: asi el shader va seguro en el build (con el material por
// defecto de las primitivas salia magenta en el Quest).
public static class PlantaProcedural
{
    static readonly Color Tallo = new Color(0.20f, 0.45f, 0.15f);
    static readonly Color Hoja = new Color(0.30f, 0.70f, 0.25f);
    static readonly Color HojaOscura = new Color(0.15f, 0.50f, 0.20f);
    static readonly Color[] Flores =
    {
        new Color(0.95f, 0.30f, 0.40f),
        new Color(1.00f, 0.80f, 0.20f),
        new Color(0.60f, 0.40f, 0.95f),
        new Color(1.00f, 0.55f, 0.15f),
        new Color(0.95f, 0.95f, 0.95f),
    };

    static Material baseMaterial;
    static bool baseBuscada;
    static readonly Dictionary<Color, Material> materiales = new Dictionary<Color, Material>();

    public static GameObject Crear(TipoSuperficie tipo, System.Random azar)
    {
        var raiz = new GameObject("PlantaProcedural");
        Color flor = Flores[azar.Next(Flores.Length)];
        switch (tipo)
        {
            case TipoSuperficie.Pared: Hiedra(raiz.transform, flor, azar); break;
            case TipoSuperficie.Techo: Colgante(raiz.transform, azar); break;
            default: Flor(raiz.transform, flor, azar); break;
        }
        return raiz;
    }

    // Tallo con dos hojas y una flor.
    static void Flor(Transform raiz, Color flor, System.Random azar)
    {
        float alto = Rango(azar, 0.7f, 1f);
        Pieza(raiz, PrimitiveType.Cylinder, Tallo, new Vector3(0f, alto * 0.5f, 0f), new Vector3(0.06f, alto * 0.5f, 0.06f), Quaternion.identity);
        for (int i = 0; i < 2; i++)
        {
            float giro = i * 180f + Rango(azar, -20f, 20f);
            var rot = Quaternion.Euler(0f, giro, 25f);
            Vector3 pos = Quaternion.Euler(0f, giro, 0f) * new Vector3(0.12f, alto * (0.3f + 0.2f * i), 0f);
            Pieza(raiz, PrimitiveType.Sphere, Hoja, pos, new Vector3(0.25f, 0.04f, 0.12f), rot);
        }
        Pieza(raiz, PrimitiveType.Sphere, flor, new Vector3(0f, alto, 0f), new Vector3(0.28f, 0.10f, 0.28f), Quaternion.identity);
        Pieza(raiz, PrimitiveType.Sphere, new Color(1f, 0.85f, 0.2f), new Vector3(0f, alto + 0.04f, 0f), Vector3.one * 0.09f, Quaternion.identity);
    }

    // Mancha de hojas planas pegada a la superficie, con un par de flores.
    static void Hiedra(Transform raiz, Color flor, System.Random azar)
    {
        for (int i = 0; i < 9; i++)
        {
            Vector2 p = Disco(azar, 0.45f);
            var rot = Quaternion.Euler(Rango(azar, -10f, 10f), Rango(azar, 0f, 360f), 0f);
            Color c = i % 2 == 0 ? Hoja : HojaOscura;
            Pieza(raiz, PrimitiveType.Sphere, c, new Vector3(p.x, 0.02f, p.y), new Vector3(0.22f, 0.03f, 0.14f), rot);
        }
        for (int i = 0; i < 2; i++)
        {
            Vector2 p = Disco(azar, 0.3f);
            Pieza(raiz, PrimitiveType.Sphere, flor, new Vector3(p.x, 0.06f, p.y), new Vector3(0.12f, 0.06f, 0.12f), Quaternion.identity);
        }
    }

    // Hebras que cuelgan (en el techo +Y local apunta hacia abajo) con una hoja al final.
    static void Colgante(Transform raiz, System.Random azar)
    {
        for (int i = 0; i < 6; i++)
        {
            Vector2 p = Disco(azar, 0.2f);
            float largo = Rango(azar, 0.4f, 1f);
            Pieza(raiz, PrimitiveType.Cylinder, Tallo, new Vector3(p.x, largo * 0.5f, p.y), new Vector3(0.025f, largo * 0.5f, 0.025f), Quaternion.identity);
            Pieza(raiz, PrimitiveType.Sphere, Hoja, new Vector3(p.x, largo, p.y), new Vector3(0.09f, 0.14f, 0.09f), Quaternion.identity);
        }
    }

    static void Pieza(Transform padre, PrimitiveType forma, Color color, Vector3 pos, Vector3 escala, Quaternion rot)
    {
        var go = GameObject.CreatePrimitive(forma);
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = escala;
        var mat = MaterialDe(color);
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static Material MaterialDe(Color color)
    {
        if (!baseBuscada)
        {
            baseBuscada = true;
            baseMaterial = Resources.Load<Material>("SeedMat");
            if (baseMaterial == null) Debug.LogWarning("[AR] No se pudo cargar Resources/SeedMat para las plantas");
        }
        if (baseMaterial == null) return null;
        if (!materiales.TryGetValue(color, out var mat))
        {
            mat = new Material(baseMaterial) { name = "Planta " + color };
            mat.SetColor("_BaseColor", color);
            materiales[color] = mat;
        }
        return mat;
    }

    static float Rango(System.Random azar, float min, float max) => min + (float)azar.NextDouble() * (max - min);

    static Vector2 Disco(System.Random azar, float radio)
    {
        float a = Rango(azar, 0f, Mathf.PI * 2f);
        float r = radio * Mathf.Sqrt((float)azar.NextDouble());
        return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
    }
}
