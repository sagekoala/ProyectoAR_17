using Meta.XR.MRUtilityKit;
using UnityEngine;

// Muestra (texto delante de la vista) y escribe en el log si MR Utility Kit ha recibido la sala
// escaneada por las gafas y su malla global (GLOBAL_MESH). Se crea solo al cargar la escena.
// Log: adb logcat -d Unity:I *:S | Select-String "\[Sala\]"
public class EstadoSala : MonoBehaviour
{
    TextMesh texto;
    bool pedida;
    static string respuestaGafas = "";

    async void PedirSala(MRUK mruk)
    {
        respuestaGafas = "pidiendo sala a las gafas...";
        Debug.Log("[Sala] pidiendo sala a las gafas (LoadSceneFromDevice)");
        try
        {
            var resultado = await mruk.LoadSceneFromDevice();
            respuestaGafas = "respuesta gafas: " + resultado;
        }
        catch (System.Exception e)
        {
            respuestaGafas = "respuesta gafas: error " + e.GetType().Name + " " + e.Message;
        }
        Debug.Log("[Sala] " + respuestaGafas);
    }
    string ultimo = "";
    float proximo;
    float inicio;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("EstadoSala");
        DontDestroyOnLoad(go);
        go.AddComponent<EstadoSala>();
    }

    void Start()
    {
        inicio = Time.time;
        var t = new GameObject("TextoEstadoSala");
        t.transform.SetParent(transform, false);
        texto = t.AddComponent<TextMesh>();
        texto.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.GetComponent<MeshRenderer>().sharedMaterial = texto.font.material;
        texto.fontSize = 48;
        texto.characterSize = 0.0045f;
        texto.anchor = TextAnchor.MiddleCenter;
        texto.alignment = TextAlignment.Center;
        texto.color = Color.yellow;
    }

    void Update()
    {
        var cam = Camera.main;
        if (cam != null && texto != null)
        {
            var tr = texto.transform;
            tr.position = cam.transform.position + cam.transform.forward * 1.2f - cam.transform.up * 0.35f;
            tr.rotation = Quaternion.LookRotation(tr.position - cam.transform.position, Vector3.up);
        }

        if (Time.time < proximo) return;
        proximo = Time.time + 2f;

        string estado;
        var mruk = MRUK.Instance;
        // Si tras 10 s no hay sala, se la pide a las gafas directamente una vez y se muestra la respuesta.
        if (mruk != null && (mruk.Rooms == null || mruk.Rooms.Count == 0) && !pedida && Time.time - inicio > 10f)
        {
            pedida = true;
            PedirSala(mruk);
        }

        if (mruk == null) estado = "MRUK: no esta en la escena";
        else if (mruk.Rooms == null || mruk.Rooms.Count == 0)
            estado = "MRUK: esperando sala... (" + Mathf.RoundToInt(Time.time - inicio) + " s)";
        else
        {
            var sala = mruk.GetCurrentRoom() ?? mruk.Rooms[0];
            bool malla = sala.GlobalMeshAnchor != null;
            // cuenta las anclas por tipo, para ver si las gafas dan la malla global (GLOBAL_MESH)
            var tipos = new System.Collections.Generic.SortedDictionary<string, int>();
            foreach (var a in sala.Anchors)
            {
                if (a == null) continue;
                string t = a.Label.ToString();
                tipos[t] = tipos.TryGetValue(t, out int c) ? c + 1 : 1;
            }
            var lista = new System.Text.StringBuilder();
            foreach (var kv in tipos) lista.Append(kv.Key).Append(" x").Append(kv.Value).Append("\n");
            int triangulos = 0;
            if (malla && sala.GlobalMeshAnchor.GlobalMesh != null) triangulos = sala.GlobalMeshAnchor.GlobalMesh.triangles.Length / 3;
            estado = "Sala: " + sala.name + (sala.IsLocal ? " (de las gafas)" : (malla ? " (guardada)" : " (de ejemplo)")) +
                     "\nanclas " + sala.Anchors.Count + " | malla global " + (malla ? "SI, " + triangulos + " triangulos" : "NO") +
                     "\n" + lista;
        }

        if (respuestaGafas.Length > 0) estado += "\n" + respuestaGafas;
        estado += "\nrespaldo rojo: " + MallaRespaldo.Estado;
        estado += "\nmalla profundidad: " + MallaProfundidad.Estado;
        estado += "\nalineacion: " + AlinearSala.Estado;
        if (texto != null) texto.text = estado;
        if (estado != ultimo && !estado.StartsWith("MRUK: esperando"))
        {
            ultimo = estado;
            Debug.Log("[Sala] " + estado);
        }
        else if (estado.StartsWith("MRUK: esperando") && Mathf.RoundToInt(Time.time - inicio) % 10 == 0)
            Debug.Log("[Sala] " + estado);
    }
}
