using Meta.XR.MRUtilityKit;
using UnityEngine;

// Respaldo de la malla roja: si la sala de las gafas llega SIN malla global (GLOBAL_MESH), crea un
// segundo Effect Mesh que dibuja paredes, suelo, techo y muebles de esa sala con la rejilla roja
// (Resources/MallaRespaldo, shader ProyectoAR/MallaRombos). Si hay malla global no hace nada: ya la
// dibuja el Effect Mesh de la escena con el Wireframe. Con la sala de ejemplo tampoco hace nada,
// porque no coincide con la sala real. Se crea solo al cargar la escena.
// Log: adb logcat -d Unity:I *:S | Select-String "\[Malla\]"
public class MallaRespaldo : MonoBehaviour
{
    const string RutaMaterial = "MallaRespaldo";

    // Superficies que se dibujan. Sin marcos de puertas/ventanas ni cuadros: van pegados a las
    // paredes y se solaparian con ellas.
    const MRUKAnchor.SceneLabels Superficies =
        MRUKAnchor.SceneLabels.FLOOR | MRUKAnchor.SceneLabels.CEILING |
        MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INVISIBLE_WALL_FACE |
        MRUKAnchor.SceneLabels.INNER_WALL_FACE |
        MRUKAnchor.SceneLabels.TABLE | MRUKAnchor.SceneLabels.COUCH | MRUKAnchor.SceneLabels.STORAGE |
        MRUKAnchor.SceneLabels.BED | MRUKAnchor.SceneLabels.SCREEN | MRUKAnchor.SceneLabels.LAMP |
        MRUKAnchor.SceneLabels.PLANT | MRUKAnchor.SceneLabels.OTHER;

    bool creada;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("MallaRespaldo");
        DontDestroyOnLoad(go);
        go.AddComponent<MallaRespaldo>();
    }

    void Start()
    {
        if (MRUK.Instance == null)
        {
            Debug.LogWarning("[Malla] respaldo: no hay MRUK en la escena");
            return;
        }
        // Si la sala ya esta cargada, se llama en el acto.
        MRUK.Instance.RegisterSceneLoadedCallback(AlCargarSala);
    }

    void OnDestroy()
    {
        if (MRUK.Instance != null) MRUK.Instance.SceneLoadedEvent.RemoveListener(AlCargarSala);
    }

    void AlCargarSala()
    {
        if (creada) return;
        var mruk = MRUK.Instance;
        if (mruk == null || mruk.Rooms == null || mruk.Rooms.Count == 0) return;
        var sala = mruk.GetCurrentRoom() ?? mruk.Rooms[0];
        if (sala == null) return;

        if (!sala.IsLocal)
        {
            Debug.Log("[Malla] respaldo: la sala es de ejemplo, no se dibuja");
            return;
        }
        if (sala.GlobalMeshAnchor != null)
        {
            Debug.Log("[Malla] respaldo: hay malla global, no hace falta");
            return;
        }

        var material = Resources.Load<Material>(RutaMaterial);
        if (material == null)
        {
            Debug.LogWarning("[Malla] respaldo: falta Resources/" + RutaMaterial + ".mat");
            return;
        }

        // Los campos se ponen antes de su Start (el frame siguiente): ahi se registra en MRUK y,
        // como la sala ya esta cargada, crea la malla de la sala actual en el acto.
        var go = new GameObject("EffectMesh - Respaldo (paredes y muebles)");
        go.transform.SetParent(transform, false);
        var malla = go.AddComponent<EffectMesh>();
        malla.SpawnOnStart = MRUK.RoomFilter.CurrentRoomOnly;
        malla.MeshMaterial = material;
        malla.Labels = Superficies;
        malla.Colliders = false; // el juego choca con la profundidad, no con colliders
        creada = true;
        Debug.Log("[Malla] respaldo: sin malla global, se dibujan paredes, suelo, techo y muebles en rojo");
    }
}
