using Meta.XR.MRUtilityKit;
using UnityEngine;

// Malla de la sala de MRUK (bloque 'EffectMesh - Global Mesh' de la escena). Segun los ajustes:
//  - Ver sala: se ensena con su material de la escena (wireframe de MRUK).
//  - Oclusion activa pero sin profundidad del entorno (p. ej. por Link): la malla no se ve pero
//    escribe profundidad (Resources/OcluyeSala), asi que lo virtual que quede detras de una mesa o
//    una pared se esconde igualmente.
//  - Si no, oculta (con profundidad, la oclusion la hace Oclusion con el shader de las plantas).
//  - En el Invernadero, siempre oculta: la sala real no esta.
// Solo funciona si las gafas dan la sala a la app (por Link si; en la build depende del permiso).
// El bloque empieza desactivado en la escena: se activa oculto para que MRUK lo construya.
// Log: [AR] sala
public class Sala : MonoBehaviour
{
    const float Intervalo = 0.5f;

    enum Estado { Oculta, Visible, Ocluye }

    public static bool Ver { get; private set; }
    // La malla de la sala esta tapando lo virtual en lugar de la profundidad.
    public static bool Ocluye { get; private set; }

    static EffectMesh malla;
    static Material matVer;
    static Material matOcluye;

    int aplicado = -1;
    int mallasAplicadas = -1;
    float proximo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        malla = FindAnyObjectByType<EffectMesh>(FindObjectsInactive.Include);
        if (malla == null)
        {
            Debug.LogWarning("[AR] sala: no hay EffectMesh en la escena, ni 'Ver sala' ni oclusion con la sala");
            return;
        }
        matVer = malla.MeshMaterial;
        matOcluye = Resources.Load<Material>("OcluyeSala");
        if (matOcluye == null) Debug.LogError("[AR] sala: falta Resources/OcluyeSala, sin profundidad no habra oclusion");

        malla.HideMesh = true;
        malla.gameObject.SetActive(true);

        var go = new GameObject("Sala");
        DontDestroyOnLoad(go);
        go.AddComponent<Sala>();
    }

    public static void CambiarVer()
    {
        Ver = !Ver;
        bool hay = MRUK.Instance != null && MRUK.Instance.GetCurrentRoom() != null;
        Debug.Log("[AR] sala: ver " + Ver + (hay ? "" : " (MRUK no tiene sala: no se vera nada)"));
    }

    // Se revisa cada poco: la sala puede llegar tarde y la profundidad puede aparecer o perderse.
    void Update()
    {
        if (malla == null || Time.time < proximo) return;
        proximo = Time.time + Intervalo;

        bool sinProfundidad = Oclusion.Modo != ModoOclusion.No && !Oclusion.Disponible;
        var estado = Invernadero.Activo ? Estado.Oculta
                   : Ver ? Estado.Visible
                   : sinProfundidad && matOcluye != null ? Estado.Ocluye
                   : Estado.Oculta;
        int mallas = malla.EffectMeshObjects.Count;
        Ocluye = estado == Estado.Ocluye && mallas > 0;

        // Solo se toca la malla si algo ha cambiado (cambiar el material crea una copia).
        if ((int)estado == aplicado && mallas == mallasAplicadas) return;
        aplicado = (int)estado;
        mallasAplicadas = mallas;

        if (estado == Estado.Oculta)
        {
            malla.HideMesh = true;
        }
        else
        {
            var m = estado == Estado.Visible ? matVer : matOcluye;
            malla.MeshMaterial = m;          // para las mallas que lleguen despues
            malla.OverrideEffectMaterial(m); // para las que ya estan
            malla.HideMesh = false;
        }
        Debug.Log("[AR] sala: " + estado + " (" + mallas + " mallas)");
    }
}
