using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum Propiedad { Bonsai, Enredadera, Roca }

// Propiedades por superficie, cambiables en local mientras se juega.
// Cada superficie tiene un id: "Mesa", "Suelo", "Techo" o "Pared N" (cada pared se distingue
// por hacia donde mira). La propiedad decide que pasa cuando una semilla cae ahi.
public static class PropiedadesSuperficie
{
    const float ToleranciaGiro = 30f;      // grados para considerar que es la misma pared
    const float ToleranciaPlano = 0.6f;    // metros de diferencia de plano
    const float DistanciaAjuste = 0.8f;    // un impacto dudoso se asigna a la pared mas cercana si esta a menos de esto

    class Pared
    {
        public Vector3 nh; // normal horizontal
        public float d;    // distancia del plano: dot(nh, punto)
    }

    static readonly Dictionary<string, Propiedad> mapa = new Dictionary<string, Propiedad>();
    static readonly List<Pared> paredes = new List<Pared>();
    static readonly Propiedad[] ordenParedes = { Propiedad.Bonsai, Propiedad.Enredadera, Propiedad.Roca };

    // Normal horizontal de una pared (para orientar plantas y para identificarla).
    public static Vector3 NormalPared(Vector3 normal)
    {
        var h = new Vector3(normal.x, 0f, normal.z);
        return h.sqrMagnitude > 1e-6f ? h.normalized : normal.normalized;
    }

    // Una pared se identifica por su plano. Solo los impactos fiables (normal casi horizontal)
    // crean paredes nuevas; los dudosos (cerca del suelo o el techo) se asignan a la mas cercana.
    // Altura del suelo: la medida por el escaner de sala si existe, si no 0 (el origen del visor esta en el suelo).
    public static float AlturaSuelo { get { return float.IsNaN(RoomScanner.SueloY) ? 0f : RoomScanner.SueloY; } }

    // Si el escaner tiene la sala de 4 paredes, cada pared tiene un numero fijo (1..4) y una propiedad propia.
    static bool ParedDeSala(Vector3 normal, Vector3 punto, out int indice)
    {
        indice = -1;
        if (!RoomScanner.SalaValida) return false;
        var h = new Vector3(normal.x, 0f, normal.z);
        if (h.sqrMagnitude < 1e-6f) return false;
        h.Normalize();
        float mejor = 1.5f;
        for (int i = 0; i < RoomScanner.ParedesSala.Count; i++)
        {
            var w = RoomScanner.ParedesSala[i];
            if (Vector3.Dot(w.normal, h) < 0.5f) continue; // la pared tiene que mirar hacia donde mira la superficie
            float dist = Mathf.Abs(Vector3.Dot(w.normal, punto) - w.d);
            if (dist < mejor) { mejor = dist; indice = i; }
        }
        return indice >= 0;
    }

    public static string Id(string tipo, Vector3 normal, Vector3 punto)
    {
        if (tipo != "Pared") return tipo;
        if (ParedDeSala(normal, punto, out int idx)) return "Pared " + (idx + 1);

        var h = new Vector3(normal.x, 0f, normal.z);
        bool fiable = h.magnitude > 0.9f;
        Vector3 nh = h.sqrMagnitude > 1e-6f ? h.normalized : Vector3.forward;
        float d = Vector3.Dot(nh, punto);

        if (fiable)
        {
            for (int i = 0; i < paredes.Count; i++)
            {
                if (Vector3.Angle(paredes[i].nh, nh) < ToleranciaGiro &&
                    Mathf.Abs(paredes[i].d - d) < ToleranciaPlano)
                    return "Pared " + (i + 1);
            }
            paredes.Add(new Pared { nh = nh, d = d });
            return "Pared " + paredes.Count;
        }

        // Dudoso: la pared cuyo plano pasa mas cerca del punto.
        int mejor = -1;
        float mejorDist = DistanciaAjuste;
        for (int i = 0; i < paredes.Count; i++)
        {
            float dist = Mathf.Abs(Vector3.Dot(paredes[i].nh, punto) - paredes[i].d);
            if (dist < mejorDist) { mejorDist = dist; mejor = i; }
        }
        if (mejor >= 0) return "Pared " + (mejor + 1);

        paredes.Add(new Pared { nh = nh, d = d });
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

    public static void Reiniciar()
    {
        mapa.Clear();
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
        if (normal.y > 0.7f) return punto.y < AlturaSuelo + 0.2f ? "Suelo" : "Mesa";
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
