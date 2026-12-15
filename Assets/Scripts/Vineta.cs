using UnityEngine;

// Comodidad al navegar (ver Navegacion):
//  - Intensidad: vineta, oscurece los lados de la vista mientras el mundo se desliza (tirar del
//    mundo, viajes del mapa). Ver movimiento en la periferia es lo que mas marea.
//  - Fundido: la vista se va a negro y vuelve, para que el salto no sea un corte brusco.
// Navegacion pone los dos valores (0..1) cada frame. Se dibujan pegados a la camara, delante del
// plano cercano, con el material del menu (color por vertice) en la cola Overlay.
public class Vineta : MonoBehaviour
{
    const float Distancia = 0.15f;      // delante de los ojos (el plano cercano esta a 0,1 m)
    const float RadioLibre = 0.06f;     // centro de la vista sin oscurecer (unos 22 grados)
    const float RadioOscuro = 0.11f;    // a partir de aqui, oscuro del todo
    const float RadioFuera = 0.6f;      // mas alla del campo de vision
    const float LadoVelo = 1f;
    const int Pasos = 40;
    const int ColaOverlay = 4000;

    public static float Intensidad { get; set; }
    public static float Fundido { get; set; }

    Transform visual;
    MeshRenderer rAnillo, rVelo;
    Mesh anillo, velo;
    Color[] coloresAnillo, coloresVelo;
    float pintadaIntensidad = -1f, pintadoFundido = -1f;
    bool sinMaterial;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        var go = new GameObject("Vineta");
        DontDestroyOnLoad(go);
        go.AddComponent<Vineta>();
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null || sinMaterial) return;
        if (visual == null && !Construir()) return;
        if (visual.parent != cam.transform)
        {
            visual.SetParent(cam.transform, false);
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
        }

        float i = Mathf.Clamp01(Intensidad);
        float f = Mathf.Clamp01(Fundido);
        rAnillo.enabled = i > 0.01f;
        rVelo.enabled = f > 0.01f;
        if (Mathf.Abs(i - pintadaIntensidad) > 0.01f) PintarAnillo(i);
        if (Mathf.Abs(f - pintadoFundido) > 0.01f) PintarVelo(f);
    }

    bool Construir()
    {
        var mat = Resources.Load<Material>("MenuRadial");
        if (mat == null)
        {
            sinMaterial = true;
            Debug.LogError("[AR] navegacion: falta Resources/MenuRadial, sin vineta ni fundido");
            return false;
        }
        var encima = new Material(mat) { name = "Vineta", renderQueue = ColaOverlay };

        visual = new GameObject("VinetaVisual").transform;

        // Anillo: tres circulos (transparente, oscuro, oscuro) unidos por bandas.
        var v = new Vector3[3 * (Pasos + 1)];
        var uv = new Vector2[v.Length];
        var t = new int[Pasos * 12];
        float[] radios = { RadioLibre, RadioOscuro, RadioFuera };
        for (int anilloN = 0; anilloN < 3; anilloN++)
            for (int k = 0; k <= Pasos; k++)
            {
                float a = k * 2f * Mathf.PI / Pasos;
                v[anilloN * (Pasos + 1) + k] = new Vector3(Mathf.Sin(a) * radios[anilloN], Mathf.Cos(a) * radios[anilloN], Distancia);
            }
        for (int k = 0; k < uv.Length; k++) uv[k] = new Vector2(0.5f, 0.5f);
        int n = 0;
        for (int banda = 0; banda < 2; banda++)
            for (int k = 0; k < Pasos; k++)
            {
                int a = banda * (Pasos + 1) + k;
                int b = a + Pasos + 1;
                t[n++] = a; t[n++] = b; t[n++] = b + 1;
                t[n++] = a; t[n++] = b + 1; t[n++] = a + 1;
            }
        coloresAnillo = new Color[v.Length];
        anillo = new Mesh { name = "Vineta" };
        anillo.vertices = v;
        anillo.uv = uv;
        anillo.colors = coloresAnillo;
        anillo.triangles = t;
        anillo.bounds = new Bounds(Vector3.forward * Distancia, Vector3.one * 2f);
        rAnillo = Pieza("Anillo", anillo, encima);

        // Velo: un cuadrado negro que tapa toda la vista.
        float l = LadoVelo;
        velo = new Mesh { name = "Fundido" };
        velo.vertices = new[]
        {
            new Vector3(-l, -l, Distancia), new Vector3(-l, l, Distancia), new Vector3(l, l, Distancia), new Vector3(l, -l, Distancia)
        };
        velo.uv = new[] { new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f) };
        coloresVelo = new Color[4];
        velo.colors = coloresVelo;
        velo.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        velo.bounds = new Bounds(Vector3.forward * Distancia, Vector3.one * 2f);
        rVelo = Pieza("Velo", velo, encima);
        return true;
    }

    MeshRenderer Pieza(string nombre, Mesh malla, Material mat)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(visual, false);
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.enabled = false;
        return r;
    }

    void PintarAnillo(float intensidad)
    {
        pintadaIntensidad = intensidad;
        for (int k = 0; k < coloresAnillo.Length; k++)
        {
            bool centro = k <= Pasos; // primer circulo: transparente
            coloresAnillo[k] = new Color(0f, 0f, 0f, centro ? 0f : intensidad * 0.95f);
        }
        anillo.colors = coloresAnillo;
    }

    void PintarVelo(float fundido)
    {
        pintadoFundido = fundido;
        for (int k = 0; k < 4; k++) coloresVelo[k] = new Color(0f, 0f, 0f, fundido);
        velo.colors = coloresVelo;
    }
}
