using System.Collections.Generic;
using Meta.XR.EnvironmentDepth;
using UnityEngine;
using UnityEngine.XR.Management;

public enum ModoOclusion { Suave, Dura, No }

// Oclusion: las plantas, semillas y gotas quedan detras de los objetos reales (muebles, paredes y,
// si se quiere, las manos).
//  - Crea el EnvironmentDepthManager de Meta cuando el XR ya esta en marcha. Su IsSupported se
//    decide una sola vez, asi que no se pregunta antes de tiempo.
//  - Los materiales usan el shader ProyectoAR/Oclusion: SeedMat ya lo lleva, y Convertir() pasa a
//    el los materiales de los modelos descargados.
//  - Modo (suave/dura/no) y ManosTapan se cambian desde Ajustes del menu.
//  - En el Invernadero no hay oclusion (lo real no se ve): Invernadero llama a Refrescar.
// Requisitos (Project Setup Tool de Meta): features de OpenXR 'Meta Quest: Occlusion' y
// 'Meta Quest: Session', Vulkan, render mode Single Pass Instanced y permiso de escena. Por Link,
// ademas, 'Spatial Data over Meta Quest Link' en la app de Link del PC.
// Log: [AR] oclusion
public class Oclusion : MonoBehaviour
{
    const float EsperaEditor = 3f;

    static EnvironmentDepthManager profundidad;
    // Dura por defecto: la suave hace cada frame una pasada extra de preprocesado de la profundidad
    // (EnvironmentDepthManager.PreprocessDepthTexture) y va peor de rendimiento, sobre todo por Link.
    static ModoOclusion modo = ModoOclusion.Dura;
    static bool manosTapan;
    static Material plantilla;
    static readonly Dictionary<Material, Material> convertidos = new Dictionary<Material, Material>();

    // Nombres de color y textura segun el shader de origen: URP Lit, glTFast y antiguos.
    static readonly string[] Colores = { "_BaseColor", "baseColorFactor", "_Color" };
    static readonly string[] Texturas = { "_BaseMap", "baseColorTexture", "_MainTex" };
    static readonly int IdColor = Shader.PropertyToID("_BaseColor");
    static readonly int IdTextura = Shader.PropertyToID("_BaseMap");
    static readonly int IdRecorte = Shader.PropertyToID("_Cutoff");

    bool intentado;
    bool avisoLista;

    public static ModoOclusion Modo
    {
        get => modo;
        set { modo = value; Aplicar(); Debug.Log("[AR] oclusion: modo " + modo); }
    }

    // true: las manos reales tapan lo virtual. false: Meta las quita de la profundidad, y la semilla
    // que se tiene pellizcada se sigue viendo entre los dedos.
    public static bool ManosTapan
    {
        get => manosTapan;
        set { manosTapan = value; Aplicar(); Debug.Log("[AR] oclusion: manos tapan " + manosTapan); }
    }

    // Hay profundidad del entorno llegando a los shaders. Si no, Sala tapa con la malla de la sala.
    public static bool Disponible => profundidad != null && profundidad.IsDepthAvailable;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        var go = new GameObject("Oclusion");
        DontDestroyOnLoad(go);
        go.AddComponent<Oclusion>();
    }

    void Update()
    {
        if (!intentado)
        {
            if (!XRListo()) return;
            // Por Link el runtime tarda un poco mas en arrancar tras darle a Play.
            if (Application.isEditor && Time.unscaledTime < EsperaEditor) return;
            intentado = true;
            Iniciar();
        }

        if (!avisoLista && Disponible)
        {
            avisoLista = true;
            Debug.Log("[AR] oclusion: profundidad lista (modo " + modo + ", manos tapan " + manosTapan +
                      ", HARD_OCCLUSION " + Shader.IsKeywordEnabled(EnvironmentDepthManager.HardOcclusionKeyword) +
                      ", SOFT_OCCLUSION " + Shader.IsKeywordEnabled(EnvironmentDepthManager.SoftOcclusionKeyword) + ")");
        }
    }

    static bool XRListo()
    {
        var ajustes = XRGeneralSettings.Instance;
        return ajustes != null && ajustes.Manager != null && ajustes.Manager.activeLoader != null;
    }

    static void Iniciar()
    {
        // Solo puede haber uno: si la escena ya lo trae, se usa ese.
        profundidad = FindAnyObjectByType<EnvironmentDepthManager>(FindObjectsInactive.Include);
        if (profundidad == null)
        {
            if (!EnvironmentDepthManager.IsSupported)
            {
                Debug.LogWarning(Application.isEditor
                    ? "[AR] oclusion: sin profundidad por Link, las plantas no se esconden detras de los objetos reales. " +
                      "En la app Meta Quest Link del PC activa 'Spatial Data over Meta Quest Link' y vuelve a darle a Play."
                    : "[AR] oclusion: este dispositivo no da profundidad del entorno, no hay oclusion");
                return;
            }
            var go = new GameObject("EnvironmentDepthManager");
            DontDestroyOnLoad(go);
            profundidad = go.AddComponent<EnvironmentDepthManager>();
        }
        Aplicar();
        Debug.Log("[AR] oclusion: EnvironmentDepthManager en marcha, esperando la profundidad");
    }

    // Vuelve a aplicar el modo (al entrar o salir del Invernadero).
    public static void Refrescar() => Aplicar();

    static void Aplicar()
    {
        if (profundidad == null) return;
        var efectivo = Invernadero.Activo ? ModoOclusion.No : modo;
        profundidad.OcclusionShadersMode = efectivo switch
        {
            ModoOclusion.Dura => OcclusionShadersMode.HardOcclusion,
            ModoOclusion.No => OcclusionShadersMode.None,
            _ => OcclusionShadersMode.SoftOcclusion,
        };
        profundidad.RemoveHands = !manosTapan;
    }

    // Pasa los materiales de un modelo (p. ej. glTF) al shader de oclusion, copiando color y textura.
    // Los materiales compartidos se convierten una sola vez.
    public static void Convertir(GameObject raiz)
    {
        if (plantilla == null) plantilla = Resources.Load<Material>("SeedMat");
        if (plantilla == null)
        {
            Debug.LogWarning("[AR] oclusion: falta Resources/SeedMat, el modelo no se escondera detras de lo real");
            return;
        }

        foreach (var r in raiz.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = Convertido(mats[i]);
            r.sharedMaterials = mats;
        }
    }

    static Material Convertido(Material origen)
    {
        if (origen == null || origen.shader == plantilla.shader) return origen;
        if (convertidos.TryGetValue(origen, out var hecho) && hecho != null) return hecho;

        var m = new Material(plantilla) { name = origen.name + " (oclusion)" };
        m.SetColor(IdColor, Color.white);
        m.SetTexture(IdTextura, null);

        foreach (var nombre in Colores)
        {
            if (!origen.HasColor(nombre)) continue;
            m.SetColor(IdColor, origen.GetColor(nombre));
            break;
        }
        foreach (var nombre in Texturas)
        {
            if (!origen.HasTexture(nombre)) continue;
            var t = origen.GetTexture(nombre);
            if (t != null)
            {
                m.SetTexture(IdTextura, t);
                m.SetTextureScale(IdTextura, origen.GetTextureScale(nombre));
                m.SetTextureOffset(IdTextura, origen.GetTextureOffset(nombre));
            }
            break;
        }
        // Hojas y petalos con alfa (glTF alphaMode MASK o BLEND, p. ej. Flores y ArbustoFlores): el
        // shader es opaco, asi que se recortan. Se detecta por la cola de render (AlphaTest = 2450,
        // Transparent = 3000), que no depende de los nombres que use cada shader.
        if (origen.IsKeywordEnabled("_ALPHATEST_ON") || origen.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.AlphaTest)
        {
            float recorte = origen.HasFloat("alphaCutoff") ? origen.GetFloat("alphaCutoff")
                          : origen.HasFloat("_Cutoff") ? origen.GetFloat("_Cutoff") : 0.5f;
            m.SetFloat(IdRecorte, recorte);
        }

        convertidos[origen] = m;
        return m;
    }
}
