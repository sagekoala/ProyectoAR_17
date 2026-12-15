using System.Collections.Generic;
using UnityEngine;

// Plantas con modelo descargado (ver docs/PLANTAS.md): Assets/Resources/Plantas/<Nombre>.glb.
// Cada modelo se escala a ~Tamano en su lado mayor, se apoya por la base en la superficie
// (girado segun la normal: en la pared sale hacia fuera, en el techo cuelga) y crece en unos
// segundos. Si el modelo no esta, sale un bonsai (suelo/mesa) o una enredadera (pared/techo).
// Lleva Sed como las demas plantas. Se poda con el gesto de tijeras (Podadora): al ser una sola
// malla, se recorta (encoge un poco) y recupera su tamano en unos segundos.
// Log: [AR] planta
public class PlantaModelo : MonoBehaviour
{
    public static readonly string[] Modelos = { "Flores", "ArbustoFlores", "ArbustoBayas", "CactusFlores", "Seta", "Pothos" };

    const string Carpeta = "Plantas/";
    const float Tamano = 0.3f;
    const float DuracionCrecer = 4f;
    const int MaxPlantas = 12;
    const float Recorte = 0.82f;           // tamano justo despues de podar
    const float DuracionCorte = 0.15f;
    const float DuracionRecuperar = 5f;
    const float EsperaPoda = 1.2f;         // entre dos podas de la misma planta
    static readonly Color ColorHoja = new Color(0.25f, 0.6f, 0.2f);

    static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
    static readonly List<PlantaModelo> todas = new List<PlantaModelo>();

    float nacio;
    float podadaEn = -100f;
    Renderer[] renderers;

    public static bool Hay(string nombre) => Cargar(nombre) != null;

    static GameObject Cargar(string nombre)
    {
        if (!cache.TryGetValue(nombre, out var prefab))
        {
            prefab = Resources.Load<GameObject>(Carpeta + nombre);
            cache[nombre] = prefab;
            if (prefab == null) Debug.LogWarning("[AR] planta: falta Resources/" + Carpeta + nombre + " (ver docs/PLANTAS.md)");
        }
        return prefab;
    }

    // Planta 'nombre' (un modelo, "Bonsai" o "Enredadera") en 'punto' con la normal de la superficie.
    public static void Plantar(string nombre, Vector3 punto, Vector3 normal)
    {
        if (normal.sqrMagnitude < 1e-8f) normal = Vector3.up;
        normal.Normalize();

        if (nombre == "Bonsai") { Bonsai.Plantar(punto, normal); return; }
        if (nombre == "Enredadera") { Enredadera.Plantar(punto, normal); return; }

        var prefab = Cargar(nombre);
        if (prefab == null)
        {
            if (normal.y > 0.7f) Bonsai.Plantar(punto, normal);
            else Enredadera.Plantar(punto, normal);
            return;
        }

        todas.RemoveAll(x => x == null);
        while (todas.Count >= MaxPlantas)
        {
            Destroy(todas[0].gameObject);
            todas.RemoveAt(0);
        }

        var raiz = new GameObject("Planta " + nombre);
        raiz.transform.SetPositionAndRotation(punto,
            Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));

        // 'ajuste' escala el modelo y lo coloca con el centro de su base en el origen de 'raiz'.
        var ajuste = new GameObject("Ajuste").transform;
        ajuste.SetParent(raiz.transform, false);
        var modelo = Instantiate(prefab, ajuste, false);
        modelo.transform.localPosition = Vector3.zero;
        foreach (var c in modelo.GetComponentsInChildren<Collider>()) Destroy(c);
        // Materiales que se esconden detras de los objetos reales (antes de Sed, que lee sus colores).
        Oclusion.Convertir(modelo);

        if (LimitesLocales(raiz.transform, modelo, out Bounds b))
        {
            float lado = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float s = lado > 1e-4f ? Tamano / lado : 1f;
            ajuste.localScale = Vector3.one * s;
            ajuste.localPosition = -new Vector3(b.center.x, b.min.y, b.center.z) * s;
        }
        else
        {
            Debug.LogWarning("[AR] planta: " + nombre + " no tiene renderers");
        }

        var planta = raiz.AddComponent<PlantaModelo>();
        planta.nacio = Time.time;
        raiz.transform.localScale = Vector3.one * 0.05f;
        raiz.AddComponent<Sed>().Ritmo = Sed.RitmoDe(nombre);
        Manipulable.Anadir(raiz, normal);
        Invernadero.Adoptar(raiz);
        todas.Add(planta);
        Debug.Log("[AR] planta: " + nombre + " (modelo)");
    }

    // Copia quieta de una planta para el menu, centrada en el origen y de 'tam' metros en su lado
    // mayor. Sin sed ni colliders, no cuenta como planta. null si el modelo no esta.
    public static Transform Vista(string nombre, float tam)
    {
        GameObject obj;
        if (nombre == "Bonsai") obj = Bonsai.Vista();
        else if (nombre == "Enredadera") obj = Enredadera.Vista();
        else
        {
            var prefab = Cargar(nombre);
            if (prefab == null) return null;
            obj = Instantiate(prefab);
            obj.transform.localPosition = Vector3.zero;
        }
        foreach (var c in obj.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (var r in obj.GetComponentsInChildren<Renderer>())
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var raiz = new GameObject("Vista " + nombre).transform;
        var ajuste = new GameObject("Ajuste").transform;
        ajuste.SetParent(raiz, false);
        obj.transform.SetParent(ajuste, false);
        if (LimitesLocales(raiz, obj, out Bounds b))
        {
            float lado = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float s = lado > 1e-4f ? tam / lado : 1f;
            ajuste.localScale = Vector3.one * s;
            ajuste.localPosition = -b.center * s;
        }
        return raiz;
    }

    // Caja de los renderers del modelo en el espacio local de 'raiz' (que aun tiene escala 1).
    static bool LimitesLocales(Transform raiz, GameObject modelo, out Bounds b)
    {
        b = default;
        bool hay = false;
        foreach (var r in modelo.GetComponentsInChildren<Renderer>())
        {
            Bounds w = r.bounds;
            Vector3 min = w.min, max = w.max;
            for (int i = 0; i < 8; i++)
            {
                var esquina = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                Vector3 local = raiz.InverseTransformPoint(esquina);
                if (!hay) { b = new Bounds(local, Vector3.zero); hay = true; }
                else b.Encapsulate(local);
            }
        }
        return hay;
    }

    // Recorta los modelos ya crecidos que esten a menos de 'radio' de 'punto'. true si corto alguno.
    public static bool Podar(Vector3 punto, float radio)
    {
        bool corto = false;
        foreach (var p in todas)
        {
            if (p == null || Time.time - p.nacio < DuracionCrecer || Time.time - p.podadaEn < EsperaPoda) continue;
            if (!p.Cerca(punto, radio)) continue;
            p.podadaEn = Time.time;
            Podadora.Cortada(p, punto, ColorHoja);
            corto = true;
        }
        return corto;
    }

    bool Cerca(Vector3 punto, float radio)
    {
        if (renderers == null) renderers = GetComponentsInChildren<Renderer>();
        foreach (var r in renderers)
            if (r != null && r.bounds.SqrDistance(punto) < radio * radio) return true;
        return false;
    }

    // 1 sin podar; al podar baja rapido a Recorte y vuelve poco a poco.
    float FactorPoda()
    {
        float k = Time.time - podadaEn;
        if (k < DuracionCorte) return Mathf.Lerp(1f, Recorte, k / DuracionCorte);
        return Mathf.Lerp(Recorte, 1f, Mathf.SmoothStep(0f, 1f, (k - DuracionCorte) / DuracionRecuperar));
    }

    void Update()
    {
        float t = Mathf.Clamp01((Time.time - nacio) / DuracionCrecer);
        float suave = t * t * (3f - 2f * t);
        transform.localScale = Vector3.one * (Mathf.Lerp(0.05f, 1f, suave) * Ajustes.EscalaPlantas * FactorPoda());
    }
}
