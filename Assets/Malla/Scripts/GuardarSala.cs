using Meta.XR.MRUtilityKit;
using UnityEngine;

// Guarda la sala de las gafas (paredes, muebles y la MALLA GLOBAL real de Meta) en un archivo JSON
// dentro del proyecto, para poder usarla despues en la build instalada (sin PC), donde las gafas
// gestionadas no dan la sala a la app.
// Solo actua en el Editor (Play con Link): cuando MRUK carga la sala de las gafas con malla global,
// escribe Assets/Malla/Salas/SalaGafas.json una vez. Luego: MR Utility Kit > Data Source =
// "Device With Json Fallback" y arrastrar ese archivo a Scene Jsons.
// Log: [Malla] sala guardada
public class GuardarSala : MonoBehaviour
{
#if UNITY_EDITOR
    bool hecho;
    float proximo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("GuardarSala");
        DontDestroyOnLoad(go);
        go.AddComponent<GuardarSala>();
    }

    void Update()
    {
        if (hecho || Time.unscaledTime < proximo) return;
        proximo = Time.unscaledTime + 2f;
        var mruk = MRUK.Instance;
        if (mruk == null || mruk.Rooms == null || mruk.Rooms.Count == 0) return;
        var sala = mruk.GetCurrentRoom() ?? mruk.Rooms[0];
        if (sala == null || !sala.IsLocal || sala.GlobalMeshAnchor == null) return;

        string json = mruk.SaveSceneToJsonString(true);
        if (string.IsNullOrEmpty(json)) return;
        string carpeta = System.IO.Path.Combine(Application.dataPath, "Malla/Salas");
        System.IO.Directory.CreateDirectory(carpeta);
        string ruta = System.IO.Path.Combine(carpeta, "SalaGafas.json");
        System.IO.File.WriteAllText(ruta, json);
        hecho = true;
        Debug.Log("[Malla] sala guardada (con malla global) en Assets/Malla/Salas/SalaGafas.json, " +
                  (json.Length / 1024) + " KB. Para la build: MR Utility Kit > Data Source = Device With Json Fallback, y ese archivo en Scene Jsons.");
        UnityEditor.AssetDatabase.Refresh();
    }
#endif
}
