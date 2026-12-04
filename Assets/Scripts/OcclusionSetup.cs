using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// Oclusion con la profundidad del entorno de Quest: lo real tapa lo virtual.
// - Pide el modo de profundidad (estaba Disabled) y anade AR Shader Occlusion junto al AR Occlusion Manager.
// - Las plantas y semillas usan el material Resources/OccMat (shader de ejemplo de AR Foundation Samples).
// Se crea solo al cargar la escena.
public class OcclusionSetup : MonoBehaviour
{
    static Material matOclusion;
    static Material matNormal;
    static bool buscado;

    AROcclusionManager manager;
    ARShaderOcclusion sombreado;
    float proximo;
    float proximoLog;
    int intentos;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("OcclusionSetup");
        DontDestroyOnLoad(go);
        go.AddComponent<OcclusionSetup>();
    }

    // Material para plantas y semillas: con oclusion si el shader funciona en este dispositivo, si no el de siempre.
    public static Material MaterialPlantas()
    {
        if (!buscado)
        {
            buscado = true;
            matOclusion = Resources.Load<Material>("OccMat");
            matNormal = Resources.Load<Material>("SeedMat");
            bool ok = matOclusion != null && matOclusion.shader != null && matOclusion.shader.isSupported;
            Debug.Log("[AR] oclusion: material " + (ok ? "OccMat (con oclusion)" : "SeedMat (sin oclusion)") +
                      (matOclusion == null ? " [OccMat no encontrado]" : ""));
            if (!ok) matOclusion = null;
        }
        return matOclusion != null ? matOclusion : matNormal;
    }

    void Update()
    {
        if (Time.unscaledTime < proximo) return;
        proximo = Time.unscaledTime + 1f;

        if (manager == null) manager = FindAnyObjectByType<AROcclusionManager>();
        if (manager == null) return;

        if (manager.requestedOcclusionPreferenceMode != OcclusionPreferenceMode.PreferEnvironmentOcclusion)
            manager.requestedOcclusionPreferenceMode = OcclusionPreferenceMode.PreferEnvironmentOcclusion;

        if (!manager.enabled) manager.enabled = true;
        if (sombreado != null && !sombreado.enabled) sombreado.enabled = true;

        // La profundidad no arranca: se prueban los modos uno a uno (y se reinicia el manager) hasta que el
        // subsistema acepte uno. Se deja de intentar cuando el modo actual deja de ser Disabled.
        try
        {
            var sub = manager.subsystem;
            if (sub != null && sub.currentEnvironmentDepthMode == EnvironmentDepthMode.Disabled && intentos < 9)
            {
                var modos = new[] { EnvironmentDepthMode.Fastest, EnvironmentDepthMode.Medium, EnvironmentDepthMode.Best };
                var m = modos[intentos % 3];
                manager.requestedEnvironmentDepthMode = m;
                sub.requestedEnvironmentDepthMode = m;
                if (intentos >= 3 && intentos % 3 == 0) { manager.enabled = false; manager.enabled = true; }
                Debug.Log("[AR] oclusion: intento " + intentos + " modo " + m + " -> pedido=" + sub.requestedEnvironmentDepthMode +
                          " actual=" + sub.currentEnvironmentDepthMode + " corriendo=" + sub.running);
                intentos++;
            }
        }
        catch (Exception e) { Debug.Log("[AR] oclusion: subsistema no acepta modo: " + e.Message); }

        if (sombreado == null)
        {
            sombreado = manager.GetComponent<ARShaderOcclusion>();
            if (sombreado == null)
            {
                sombreado = manager.gameObject.AddComponent<ARShaderOcclusion>();
                Configurar(sombreado);
                Debug.Log("[AR] oclusion: AR Shader Occlusion anadido a " + manager.gameObject.name);
            }
        }

        if (Time.unscaledTime >= proximoLog)
        {
            proximoLog = Time.unscaledTime + 10f;
            Debug.Log("[AR] oclusion: modo=" + manager.currentEnvironmentDepthMode + " pedido=" + manager.requestedEnvironmentDepthMode +
                      " subsistema=" + (manager.subsystem == null ? "null" : (manager.subsystem.running ? "corriendo" : "parado")));
            try
            {
                var d = manager.descriptor;
                string info = "";
                if (d != null)
                    foreach (var p in d.GetType().GetProperties())
                        if (p.Name.IndexOf("Depth", StringComparison.OrdinalIgnoreCase) >= 0 || p.Name.IndexOf("Hand", StringComparison.OrdinalIgnoreCase) >= 0)
                            info += " " + p.Name + "=" + p.GetValue(d);
                Debug.Log("[AR] oclusion: descriptor" + (d == null ? " null" : info));
            }
            catch (Exception e) { Debug.Log("[AR] oclusion: descriptor error " + e.Message); }
            string kw = "";
            try
            {
                kw = " hard=" + Shader.IsKeywordEnabled("XR_HARD_OCCLUSION") + " soft=" + Shader.IsKeywordEnabled("XR_SOFT_OCCLUSION") +
                     " lineal=" + Shader.IsKeywordEnabled("XR_LINEAR_DEPTH");
            }
            catch (Exception) { }
            Debug.Log("[AR] oclusion: sombreado=" + (sombreado == null ? "null" : (sombreado.enabled ? "on" : "off")) +
                      " manager=" + (manager.enabled ? "on" : "off") +
                      " texProfundidad=" + (manager.environmentDepthTexture != null ? "si" : "no") +
                      " globalTex=" + (Shader.GetGlobalTexture("_EnvironmentDepthTexture") != null ? "si" : "no") + kw);
        }
    }

    // Pone el modo de sombreado en Hard y las fuentes en profundidad del entorno, sin depender de los nombres
    // exactos de las propiedades (se buscan por tipo).
    static void Configurar(ARShaderOcclusion s)
    {
        try
        {
            const BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var t = typeof(ARShaderOcclusion);
            foreach (var p in t.GetProperties(f))
                if (p.CanWrite && p.PropertyType.IsEnum) Fijar(p.PropertyType, v => p.SetValue(s, v));
            foreach (var fi in t.GetFields(f))
                if (fi.FieldType.IsEnum) Fijar(fi.FieldType, v => fi.SetValue(s, v));
        }
        catch (Exception e) { Debug.Log("[AR] oclusion: no se pudo configurar AR Shader Occlusion: " + e.Message); }
    }

    static void Fijar(Type tipo, Action<object> poner)
    {
        if (tipo == typeof(AROcclusionShaderMode))
        {
            poner(AROcclusionShaderMode.HardOcclusion);
            return;
        }
        if (!tipo.Name.Contains("Source")) return;
        foreach (var nombre in new[] { "EnvironmentDepth", "Everything" })
        {
            if (Array.IndexOf(Enum.GetNames(tipo), nombre) >= 0)
            {
                poner(Enum.Parse(tipo, nombre));
                return;
            }
        }
    }
}
