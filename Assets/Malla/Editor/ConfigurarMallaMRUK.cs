using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Pone el material "Wireframe" del paquete MR Utility Kit en el Effect Mesh de la escena MallaMRUK
// (malla global de la sala, como en el bloque "EffectMesh - Global Mesh").
// Se ejecuta solo una vez al abrir el proyecto; tambien desde el menu Proyecto > Configurar malla MRUK.
[InitializeOnLoad]
static class ConfigurarMallaMRUK
{
    const string Escena = "Assets/Scenes/MallaMRUK.unity";
    const string Paquete = "Packages/com.meta.xr.mrutilitykit";
    static string Clave => "MallaMRUK.hecho." + Application.dataPath;

    static ConfigurarMallaMRUK()
    {
        EditorApplication.delayCall += () =>
        {
            if (!EditorPrefs.GetBool(Clave, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                Configurar(false);
        };
    }

    [MenuItem("Proyecto/Configurar malla MRUK (Wireframe)")]
    static void Menu() => Configurar(true);

    static void Configurar(bool desdeMenu)
    {
        var mat = BuscarWireframe();
        if (mat == null)
        {
            Debug.LogWarning("[Malla] No se encuentra Wireframe.mat en " + Paquete +
                             " (puede que el paquete aun se este importando). Usa el menu Proyecto > Configurar malla MRUK.");
            return;
        }

        var activa = EditorSceneManager.GetActiveScene();
        if (activa.path != Escena)
        {
            if (!desdeMenu && activa.isDirty) return; // no tocar una escena con cambios sin guardar
            if (desdeMenu && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Escena, OpenSceneMode.Single);
        }

        int n = 0;
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mb == null || mb.GetType().Name != "EffectMesh") continue;
            var so = new SerializedObject(mb);
            Poner(so, "MeshMaterial", mat);
            Poner(so, "BarycentricCoordinatesEnabled", true);
            Poner(so, "Colliders", true);
            Poner(so, "castShadows", true);
            Poner(so, "hideMesh", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            n++;
        }

        if (n == 0) { Debug.LogWarning("[Malla] No hay Effect Mesh en " + Escena); return; }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        EditorPrefs.SetBool(Clave, true);
        Debug.Log("[Malla] Effect Mesh configurado con " + AssetDatabase.GetAssetPath(mat) + " (" + n + ")");
    }

    static Material BuscarWireframe()
    {
        Material primero = null;
        foreach (var guid in AssetDatabase.FindAssets("Wireframe t:Material", new[] { Paquete }))
        {
            var ruta = AssetDatabase.GUIDToAssetPath(guid);
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m == null) continue;
            if (Path.GetFileNameWithoutExtension(ruta) == "Wireframe") return m;
            if (primero == null) primero = m;
        }
        return primero;
    }

    static void Poner(SerializedObject so, string nombre, Object valor)
    {
        var p = so.FindProperty(nombre);
        if (p != null) p.objectReferenceValue = valor;
    }

    static void Poner(SerializedObject so, string nombre, bool valor)
    {
        var p = so.FindProperty(nombre);
        if (p != null && p.propertyType == SerializedPropertyType.Boolean) p.boolValue = valor;
    }
}
