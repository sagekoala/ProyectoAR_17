using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum Propiedad { Bonsai, Enredadera, Roca }

// Propiedades por superficie, cambiables en local mientras se juega.
// Cada superficie tiene un id: "Mesa", "Suelo", "Techo" o "Pared N" (cada pared se distingue
// por hacia donde mira). La propiedad decide que pasa cuando una semilla cae ahi.
public static class PropiedadesSuperficie
{
    const float ToleranciaPared = 20f; // grados para considerar que es la misma pared

    static readonly Dictionary<string, Propiedad> mapa = new Dictionary<string, Propiedad>();
    static readonly List<float> paredes = new List<float>();
    static readonly Propiedad[] ordenParedes = { Propiedad.Bonsai, Propiedad.Enredadera, Propiedad.Roca };

    public static string Id(string tipo, Vector3 normal)
    {
        if (tipo != "Pared") return tipo;

        float yaw = Mathf.Atan2(normal.x, normal.z) * Mathf.Rad2Deg;
        for (int i = 0; i < paredes.Count; i++)
            if (Mathf.Abs(Mathf.DeltaAngle(paredes[i], yaw)) < ToleranciaPared) return "Pared " + (i + 1);

        paredes.Add(yaw);
        return "Pared " + paredes.Count;
    }

    public static Propiedad Obtener(string id)
    {
        if (!mapa.TryGetValue(id, out var p))
        {
            if (id.StartsWith("Pared"))
            {
                int n;
                int.TryParse(id.Substring(6), out n);
                p = ordenParedes[Mathf.Max(0, n - 1) % ordenParedes.Length];
            }
            else if (id == "Techo") p = Propiedad.Enredadera;
            else if (id == "Mesa") p = Propiedad.Bonsai;
            else p = Propiedad.Roca; // Suelo
            mapa[id] = p;
        }
        return p;
    }

    public static Propiedad Ciclar(string id)
    {
        var actual = Obtener(id);
        var nueva = (Propiedad)(((int)actual + 1) % 3);
        mapa[id] = nueva;
        return nueva;
    }

    public static string TipoSegunNormal(Vector3 normal, Vector3 punto)
    {
        if (normal.y > 0.7f) return punto.y < 0.2f ? "Suelo" : "Mesa";
        if (normal.y < -0.5f) return "Techo";
        return "Pared";
    }

    // Texto flotante que se ve unos segundos junto a un punto.
    public static void Aviso(Vector3 punto, string texto, Camera cam, Vector3 normal)
    {
        var go = new GameObject("Aviso");
        var t = go.AddComponent<TextMeshPro>();
        t.text = texto;
        t.fontSize = 1.5f;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.Center;
        t.rectTransform.sizeDelta = new Vector2(4f, 0.8f);

        float d = cam != null ? Vector3.Distance(cam.transform.position, punto) : 1f;
        go.transform.localScale = Vector3.one * 0.25f * Mathf.Max(1f, d / 1.5f);
        go.transform.position = punto + normal.normalized * 0.15f + Vector3.up * 0.1f;
        if (cam != null) go.transform.rotation = Quaternion.LookRotation(go.transform.position - cam.transform.position);
        Object.Destroy(go, 3f);
    }
}
