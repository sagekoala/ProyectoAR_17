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

    // Que ha decidido el respaldo; EstadoSala lo muestra en el texto amarillo.
    public static string Estado { get; private set; } = "esperando sala";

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
            Poner("no hay MRUK en la escena", true);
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
            Poner("NO (la sala es de ejemplo, no la de las gafas)", false);
            return;
        }
        if (sala.GlobalMeshAnchor != null)
        {
            Poner("no hace falta (hay malla global)", false);
            return;
        }

        var material = Resources.Load<Material>(RutaMaterial);
        if (material == null)
        {
            Poner("NO (falta Resources/" + RutaMaterial + ".mat)", true);
            return;
        }

        // SpawnOnStart = None y CreateMesh(sala) a mano: en modo "sala actual" el Effect Mesh usa
        // GetCurrentRoom(), que es null si las gafas no se ven dentro de la sala, y entonces no dibuja nada.
        var go = new GameObject("EffectMesh - Respaldo (paredes y muebles)");
        go.transform.SetParent(transform, false);
        var malla = go.AddComponent<EffectMesh>();
        malla.SpawnOnStart = MRUK.RoomFilter.None;
        malla.MeshMaterial = material;
        malla.Labels = Superficies;
        malla.Colliders = false; // el juego choca con la profundidad, no con colliders
        creada = true;
        try
        {
            malla.CreateMesh(sala);
        }
        catch (System.Exception e)
        {
            Poner("ERROR al crear la malla: " + e.Message, true);
            Debug.LogException(e);
            return;
        }

        int piezas = 0;
        foreach (var ancla in sala.Anchors)
            if (ancla != null && ancla.HasAnyLabel(Superficies)) piezas++;
        Poner("SI, rejilla roja en " + piezas + " superficies de la sala", false);
    }

    static void Poner(string estado, bool aviso)
    {
        Estado = estado;
        if (aviso) Debug.LogWarning("[Malla] respaldo: " + estado);
        else Debug.Log("[Malla] respaldo: " + estado);
    }
}
