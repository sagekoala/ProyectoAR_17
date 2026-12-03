using System.Collections.Generic;
using UnityEngine;

// Hace crecer una planta donde cae una semilla. La planta depende de la superficie:
// suelo/mesa, pared o techo (por la normal). Usa los modelos de Resources/Plantas/<tipo>/
// y, si no hay, una planta hecha con primitivas. Se crea sola al cargar la escena.
public class Jardin : MonoBehaviour
{
    const int MaxPlantas = 30;
    const float DuracionCrecimiento = 1.2f;
    const float VariacionTamano = 0.2f; // +-20 %
    const string RutaSonido = "Sonidos/Brote"; // opcional: Resources/Sonidos/Brote.(wav|ogg)

    static Jardin instancia;

    readonly Queue<GameObject> plantas = new Queue<GameObject>();
    readonly System.Random azar = new System.Random();
    CatalogoPlantas catalogo;
    AudioClip sonido;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Jardin");
        DontDestroyOnLoad(go);
        go.AddComponent<Jardin>();
    }

    void Awake()
    {
        instancia = this;
        catalogo = new CatalogoPlantas();
        sonido = Resources.Load<AudioClip>(RutaSonido);
    }

    void OnDestroy()
    {
        if (instancia == this) instancia = null;
    }

    // Lado mas largo de la planta en metros, segun donde crece.
    static float TamanoObjetivo(TipoSuperficie tipo)
    {
        switch (tipo)
        {
            case TipoSuperficie.Pared: return 0.30f;
            case TipoSuperficie.Techo: return 0.35f;
            default: return 0.30f;
        }
    }

    // 'normal' apunta hacia fuera de la superficie (hacia el jugador). Devuelve la planta o null.
    public static GameObject Plantar(Vector3 punto, Vector3 normal)
    {
        if (instancia == null)
        {
            Debug.LogWarning("[AR] No hay Jardin en la escena, no se planta nada");
            return null;
        }
        return instancia.CrearPlanta(punto, normal);
    }

    GameObject CrearPlanta(Vector3 punto, Vector3 normal)
    {
        normal = normal.sqrMagnitude > 1e-8f ? normal.normalized : Vector3.up;
        var tipo = Superficie.Clasificar(normal);

        // La raiz queda en el punto de impacto con +Y = normal; el modelo va dentro, escalado
        // y desplazado para que su base toque la raiz sea cual sea su pivote original.
        var raiz = new GameObject("Planta " + tipo);
        var modelo = catalogo.Elegir(tipo, azar);
        var visual = modelo != null ? Instantiate(modelo) : PlantaProcedural.Crear(tipo, azar);
        Encajar(visual.transform, raiz.transform, TamanoObjetivo(tipo) * Variacion());

        float giro = (float)azar.NextDouble() * 360f;
        var rot = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.AngleAxis(giro, Vector3.up);
        raiz.transform.SetPositionAndRotation(punto, rot);
        raiz.AddComponent<Planta>().Iniciar(DuracionCrecimiento);

        if (sonido != null) AudioSource.PlayClipAtPoint(sonido, punto);

        plantas.Enqueue(raiz);
        while (plantas.Count > MaxPlantas)
        {
            var vieja = plantas.Dequeue();
            if (vieja != null) Destroy(vieja);
        }
        return raiz;
    }

    float Variacion() => 1f + ((float)azar.NextDouble() * 2f - 1f) * VariacionTamano;

    // Mete 'visual' en 'raiz' (que esta en el origen sin rotar) con su lado mayor = 'tamano'
    // y la base de sus bounds centrada en el origen de la raiz.
    static void Encajar(Transform visual, Transform raiz, float tamano)
    {
        visual.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var renderers = visual.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            visual.SetParent(raiz, false);
            return;
        }

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

        float factor = Crecimiento.FactorEscala(b.size, tamano);
        visual.SetParent(raiz, false);
        visual.localScale *= factor;
        visual.localPosition = -new Vector3(b.center.x, b.min.y, b.center.z) * factor;
    }
}
