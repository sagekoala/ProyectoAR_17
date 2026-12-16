using System.Collections.Generic;
using UnityEngine;

// Regar con la mano (modo Regar del menu radial): abre la mano con la palma hacia las plantas (gesto Dorso: el dorso mira a tu
// cara). Sale un chorro de gotas desde la palma y riega las plantas que caen dentro (Sed.Regar).
// Funciona con las dos manos a la vez. Se crea sola al cargar la escena.
// Log: [AR] regando
public class Regadera : MonoBehaviour
{
    const float GotasPorSegundo = 40f;
    const int MaxGotas = 80;
    const float VidaGota = 0.5f;
    const float GravedadGota = 0.4f;    // fraccion de la gravedad: chorro de spray, casi recto
    const float VelocidadGota = 3f;
    const float Dispersion = 0.25f;     // desviacion lateral de cada gota (fraccion de la velocidad)
    const float SalidaDesdePalma = 0.05f;
    const float TamanoGota = 0.012f;

    static readonly Color Agua = new Color(0.25f, 0.55f, 1f);

    class Gota
    {
        public Transform t;
        public Vector3 vel;
        public float vida;
    }

    readonly List<Gota> gotas = new List<Gota>();
    Material baseMat;
    float acumDer, acumIzq;
    float proximoLog;
    int regadasLog;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Regadera");
        DontDestroyOnLoad(go);
        go.AddComponent<Regadera>();
    }

    void Start()
    {
        baseMat = Resources.Load<Material>("SeedMat");
        if (baseMat == null) Debug.LogError("[AR] regando: falta Resources/SeedMat, no se veran las gotas");
    }

    void Update()
    {
        float dt = Time.deltaTime;
        bool regar = Seleccion.Modo == ModoMano.Regar && !MenuRadial.Ocupado;
        bool der = regar && GestureRecognizer.Derecha == Gesto.Dorso;
        bool izq = regar && GestureRecognizer.Izquierda == Gesto.Dorso;

        if (der) Chorro(GestureRecognizer.PalmaDer, GestureRecognizer.NormalPalmaDer, dt, ref acumDer);
        if (izq) Chorro(GestureRecognizer.PalmaIzq, GestureRecognizer.NormalPalmaIzq, dt, ref acumIzq);
        if (der) Sonidos.Regando(GestureRecognizer.PalmaDer);
        else if (izq) Sonidos.Regando(GestureRecognizer.PalmaIzq);

        MoverGotas(dt);

        if (Registro.Detallado && (der || izq) && Time.time >= proximoLog)
        {
            proximoLog = Time.time + 1f;
            Debug.Log("[AR] regando: " + (der ? "der " : "") + (izq ? "izq " : "") + regadasLog +
                      " riegos en 1 s, plantas vivas " + Sed.Vivas + ", secas " + Sed.Secas);
            regadasLog = 0;
        }
    }

    void Chorro(Vector3 palma, Vector3 normal, float dt, ref float acum)
    {
        if (normal.sqrMagnitude < 1e-8f) return;
        Vector3 origen = palma + normal * SalidaDesdePalma;
        regadasLog += Sed.Regar(origen, normal, dt);

        acum += GotasPorSegundo * dt;
        while (acum >= 1f)
        {
            acum -= 1f;
            Vector3 vel = (normal + Random.insideUnitSphere * Dispersion).normalized * VelocidadGota;
            Soltar(origen, vel);
        }
    }

    void Soltar(Vector3 pos, Vector3 vel)
    {
        if (baseMat == null) return;
        Gota g = null;
        foreach (var o in gotas)
            if (o.vida <= 0f) { g = o; break; }
        if (g == null)
        {
            if (gotas.Count >= MaxGotas) return;
            g = new Gota { t = CrearGota() };
            gotas.Add(g);
        }
        g.t.position = pos;
        g.vel = vel;
        g.vida = VidaGota;
        g.t.gameObject.SetActive(true);
    }

    Transform CrearGota()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(go.GetComponent<Collider>());
        go.name = "Gota";
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * TamanoGota;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = baseMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var bloque = new MaterialPropertyBlock();
        bloque.SetColor("_BaseColor", Agua);
        r.SetPropertyBlock(bloque);
        return go.transform;
    }

    void MoverGotas(float dt)
    {
        foreach (var g in gotas)
        {
            if (g.vida <= 0f) continue;
            g.vida -= dt;
            if (g.vida <= 0f)
            {
                g.t.gameObject.SetActive(false);
                continue;
            }
            g.vel += Physics.gravity * (GravedadGota * dt);
            g.t.position += g.vel * dt;
        }
    }
}
