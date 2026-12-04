using System.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

// Pide el permiso de escena (planos, cajas y malla) al abrir la app.
// Se crea solo al cargar la escena, no hay que ponerlo en ningun objeto.
public class ScenePermissionRequester : MonoBehaviour
{
    const string ScenePermission = "com.oculus.permission.USE_SCENE";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("ScenePermissionRequester");
        DontDestroyOnLoad(go);
        go.AddComponent<ScenePermissionRequester>();
    }

    IEnumerator Start()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!Permission.HasUserAuthorizedPermission(ScenePermission))
        {
            Debug.Log("[AR] Pidiendo permiso de escena");
            Permission.RequestUserPermission(ScenePermission);

            float espera = 0f;
            while (!Permission.HasUserAuthorizedPermission(ScenePermission) && espera < 60f)
            {
                espera += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        bool concedido = Permission.HasUserAuthorizedPermission(ScenePermission);
        Debug.Log("[AR] Permiso de escena concedido: " + concedido);

        if (concedido)
        {
            yield return null;
            yield return StartCoroutine(ReiniciarManagers());
        }
#else
        yield break;
#endif
    }

    // Apaga y vuelve a encender los managers para que empiecen a detectar con el permiso ya dado.
    IEnumerator ReiniciarManagers()
    {
        var planos = FindAnyObjectByType<ARPlaneManager>();
        var cajas = FindAnyObjectByType<ARBoundingBoxManager>();
        var malla = FindAnyObjectByType<ARMeshManager>();
        // La profundidad (rayos de las semillas y escaner de sala) tambien necesita el permiso: sin reiniciarla,
        // tras dar el permiso por primera vez las semillas atraviesan las paredes hasta volver a abrir la app.
        var oclusion = FindAnyObjectByType<AROcclusionManager>();
        var rayos = FindAnyObjectByType<ARRaycastManager>();

        if (planos != null) planos.enabled = false;
        if (cajas != null) cajas.enabled = false;
        if (malla != null) malla.enabled = false;
        if (oclusion != null) oclusion.enabled = false;
        if (rayos != null) rayos.enabled = false;

        yield return null;

        if (planos != null) planos.enabled = true;
        if (cajas != null) cajas.enabled = true;
        if (malla != null) malla.enabled = true;
        if (oclusion != null) oclusion.enabled = true;
        if (rayos != null) rayos.enabled = true;

        Debug.Log("[AR] Managers reiniciados: planos=" + (planos != null) +
                  " cajas=" + (cajas != null) + " malla=" + (malla != null) + " profundidad=" + (oclusion != null));
    }
}
