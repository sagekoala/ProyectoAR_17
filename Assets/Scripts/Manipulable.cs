using System.Collections.Generic;
using UnityEngine;

// Marca una planta que se puede seleccionar y manipular con Manipulador (modo Mover).
// Lo anaden Bonsai, Enredadera y PlantaModelo al plantar (Manipulable.Anadir); las miniaturas del
// menu no lo llevan.
//  - Apoyo: hacia donde crece la planta (la normal de la superficie en la que esta), en el mundo.
//    En el bonsai y los modelos es su eje Y; la enredadera no gira su raiz, asi que se guarda.
//  - Escala: la que pone el usuario con las dos manos. Las plantas fijan su localScale en Update
//    cada frame (crecimiento, poda, Ajustes.EscalaPlantas); aqui se multiplica en LateUpdate,
//    que va despues de todos los Update, asi que no se acumula y no hay que tocar cada planta.
public class Manipulable : MonoBehaviour
{
    static readonly List<Manipulable> todas = new List<Manipulable>();

    public static IReadOnlyList<Manipulable> Todas => todas;

    Vector3 apoyoLocal = Vector3.up;
    Renderer[] piezas;

    public float Escala { get; set; } = 1f;

    public Vector3 Apoyo => transform.rotation * apoyoLocal;

    // 'apoyo' es la normal (en el mundo) de la superficie en la que se acaba de plantar.
    public static Manipulable Anadir(GameObject planta, Vector3 apoyo)
    {
        var m = planta.AddComponent<Manipulable>();
        if (apoyo.sqrMagnitude < 1e-8f) apoyo = Vector3.up;
        m.apoyoLocal = Quaternion.Inverse(planta.transform.rotation) * apoyo.normalized;
        return m;
    }

    void Awake()
    {
        // Las piezas ya estan creadas al anadir el componente; algunas aun ocultas (la
        // enredadera las va mostrando), por eso 'true'.
        piezas = GetComponentsInChildren<Renderer>(true);
        todas.Add(this);
    }

    void OnDestroy()
    {
        todas.Remove(this);
    }

    void LateUpdate()
    {
        if (!Mathf.Approximately(Escala, 1f)) transform.localScale *= Escala;
    }

    // Caja en el mundo de las piezas que se ven. Sin ninguna (enredadera recien plantada), una
    // caja pequena en la base.
    public Bounds Limites()
    {
        Bounds b = new Bounds(transform.position, Vector3.one * 0.05f);
        bool hay = false;
        foreach (var r in piezas)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!hay) { b = r.bounds; hay = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    // Nombre para ensenar: "Planta Flores" -> "Flores".
    public string Nombre => name.StartsWith("Planta ") ? name.Substring("Planta ".Length) : name;
}
