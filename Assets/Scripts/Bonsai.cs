using System.Collections.Generic;
using UnityEngine;

// Un bonsai hecho con formas simples: tronco en 3 tramos y copas verdes.
// Crece en unos segundos. Se puede podar con el gesto de tijeras: la copa cortada vuelve a crecer
// y la poda le quita algo de sed.
public class Bonsai : MonoBehaviour
{
    const float DuracionCrecer = 6f;
    const float EsperaRebrote = 8f;
    const float DuracionRebrote = 4f;
    const float AguaAlPodar = 0.15f;  // agua que se ahorra cada vez que se poda
    const int MaxBonsais = 8;

    class Hoja
    {
        public Transform t;
        public Vector3 escalaFinal;
        public float cortadaEn = -1000f;
    }

    static readonly List<Bonsai> todos = new List<Bonsai>();
    static Material baseMat;
    static bool matBuscado;

    readonly List<Hoja> hojas = new List<Hoja>();
    float nacio;

    public static Bonsai Plantar(Vector3 punto)
    {
        return Plantar(punto, Vector3.up);
    }

    public static Bonsai Plantar(Vector3 punto, Vector3 normal)
    {
        todos.RemoveAll(b => b == null);
        while (todos.Count >= MaxBonsais)
        {
            Destroy(todos[0].gameObject);
            todos.RemoveAt(0);
        }

        var go = new GameObject("Bonsai");
        go.transform.position = punto;
        if (normal.sqrMagnitude > 1e-8f)
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal.normalized) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        var b = go.AddComponent<Bonsai>();
        b.Construir();
        go.AddComponent<Sed>().Ritmo = Sed.RitmoDe("Bonsai");
        todos.Add(b);
        return b;
    }

    // Copia quieta para ensenarla (menu): ya crecida, sin sed, no cuenta como planta ni se poda.
    public static GameObject Vista()
    {
        var go = new GameObject("Vista Bonsai");
        var b = go.AddComponent<Bonsai>();
        b.Construir();
        Destroy(b);
        go.transform.localScale = Vector3.one;
        return go;
    }

    // Poda: quita la copa que este cerca de 'punto'. Devuelve true si corto algo.
    public static bool Podar(Vector3 punto, float radio)
    {
        bool corto = false;
        foreach (var b in todos)
        {
            if (b == null) continue;
            bool esteBonsai = false;
            foreach (var h in b.hojas)
            {
                if (h.t == null || b.Rebrote(h) < 0.5f) continue;
                if (Vector3.Distance(h.t.position, punto) < radio)
                {
                    h.cortadaEn = Time.time;
                    esteBonsai = true;
                }
            }
            if (!esteBonsai) continue;
            corto = true;
            // Podado gasta menos agua: le quita algo de sed.
            var sed = b.GetComponent<Sed>();
            if (sed != null) sed.Aliviar(AguaAlPodar);
        }
        return corto;
    }

    void Construir()
    {
        nacio = Time.time;
        Color madera = new Color(0.35f, 0.2f, 0.08f);
        Color hoja = new Color(0.15f, 0.55f, 0.2f);

        Vector3 pos = Vector3.zero;
        Quaternion rot = Quaternion.identity;
        float[] largos = { 0.09f, 0.08f, 0.07f };

        for (int i = 0; i < largos.Length; i++)
        {
            rot = rot * Quaternion.Euler(Random.Range(-16f, 16f), 0f, Random.Range(-16f, 16f));
            Vector3 dir = rot * Vector3.up;
            float grosor = 0.02f - 0.004f * i;

            var tronco = Forma(PrimitiveType.Cylinder, madera);
            tronco.localPosition = pos + dir * (largos[i] * 0.5f);
            tronco.localRotation = rot;
            tronco.localScale = new Vector3(grosor, largos[i] * 0.5f, grosor);

            if (i == 1)
            {
                AnadirHoja(pos + dir * (largos[i] * 0.6f) + rot * Vector3.right * 0.07f, new Vector3(0.09f, 0.045f, 0.09f), hoja);
                AnadirHoja(pos + dir * (largos[i] * 0.4f) - rot * Vector3.right * 0.07f, new Vector3(0.08f, 0.04f, 0.08f), hoja);
            }
            pos += dir * largos[i];
        }

        AnadirHoja(pos + Vector3.up * 0.02f, new Vector3(0.14f, 0.07f, 0.14f), hoja);
        transform.localScale = Vector3.one * 0.05f;
    }

    void AnadirHoja(Vector3 posLocal, Vector3 escala, Color color)
    {
        var t = Forma(PrimitiveType.Sphere, color);
        t.localPosition = posLocal;
        t.localScale = escala;
        hojas.Add(new Hoja { t = t, escalaFinal = escala });
    }

    Transform Forma(PrimitiveType tipo, Color color)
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
        return go.transform;
    }

    float Rebrote(Hoja h)
    {
        if (h.cortadaEn < 0f) return 1f;
        return Mathf.Clamp01((Time.time - (h.cortadaEn + EsperaRebrote)) / DuracionRebrote);
    }

    void Update()
    {
        float t = Mathf.Clamp01((Time.time - nacio) / DuracionCrecer);
        float suave = t * t * (3f - 2f * t);
        transform.localScale = Vector3.one * (Mathf.Lerp(0.05f, 1f, suave) * Ajustes.EscalaPlantas);

        foreach (var h in hojas)
        {
            if (h.t == null) continue;
            h.t.localScale = h.escalaFinal * Rebrote(h);
        }
    }
}

// Poda con el gesto de tijeras (modo Podar del menu radial): la punta del indice y el corazon corta copas cercanas.
public class BonsaiCortador : MonoBehaviour
{
    const float Radio = 0.12f;
    const float Espera = 0.4f;
    float proximo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("BonsaiCortador");
        DontDestroyOnLoad(go);
        go.AddComponent<BonsaiCortador>();
    }

    void Update()
    {
        if (Time.time < proximo || Seleccion.Modo != ModoMano.Podar) return;

        bool corto = false;
        if (GestureRecognizer.Derecha == Gesto.Tijeras) corto |= Bonsai.Podar(GestureRecognizer.PuntaTijerasDer, Radio);
        if (GestureRecognizer.Izquierda == Gesto.Tijeras) corto |= Bonsai.Podar(GestureRecognizer.PuntaTijerasIzq, Radio);

        if (corto)
        {
            proximo = Time.time + Espera;
            Debug.Log("[AR] bonsai: podado");
        }
    }
}
