using System.Collections.Generic;
using UnityEngine;

// Poda con el gesto de tijeras (modo Podar del menu radial). Corta lo que este cerca de la punta
// del indice y el corazon, en cualquier planta:
//  - Bonsai: la copa tocada desaparece y vuelve a crecer (Bonsai.Podar).
//  - Enredadera: el tallo se corta por el tramo tocado y vuelve a crecer desde ahi (Enredadera.Podar).
//  - Modelos descargados: se recortan (encogen un poco) y recuperan su tamano (PlantaModelo.Podar).
// Cada corte le quita algo de sed a la planta (Sed.Aliviar) y suelta unas hojas que caen.
// Log: [AR] poda
public class Podadora : MonoBehaviour
{
    const float Radio = 0.12f;
    const float Espera = 0.4f;            // entre dos cortes
    const float AguaAlPodar = 0.15f;      // agua que se ahorra la planta en cada corte
    const int HojasPorCorte = 8;
    const float VidaHoja = 0.9f;
    const float TamHoja = 0.014f;

    class Hoja
    {
        public Transform t;
        public Vector3 vel;
        public Vector3 giro;
        public float nace;
    }

    // Para el Tutorial: se ha podado alguna planta.
    public static event System.Action PlantaPodada;

    static Podadora instancia;
    static Material mat;
    readonly List<Hoja> hojas = new List<Hoja>();
    float proximo;
    bool tijerasAntes;     // habia tijeras el frame anterior (para el log de cada gesto)
    bool cortoEnGesto;     // este gesto de tijeras ya ha cortado algo

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Podadora");
        DontDestroyOnLoad(go);
        instancia = go.AddComponent<Podadora>();
    }

    void Update()
    {
        MoverHojas(Time.deltaTime);
        Diagnostico();
        // Con el menu abierto no se corta: la mano derecha esta apuntando a la rueda.
        if (Time.time < proximo || Seleccion.Modo != ModoMano.Podar || MenuRadial.Abierto) return;

        bool corto = false;
        if (GestureRecognizer.Derecha == Gesto.Tijeras) corto |= Cortar(GestureRecognizer.PuntaTijerasDer);
        if (GestureRecognizer.Izquierda == Gesto.Tijeras) corto |= Cortar(GestureRecognizer.PuntaTijerasIzq);
        if (corto)
        {
            proximo = Time.time + Espera;
            cortoEnGesto = true;
        }
    }

    // Una linea por gesto de tijeras que no corta nada, con el motivo (no cada frame).
    void Diagnostico()
    {
        bool tijeras = GestureRecognizer.Derecha == Gesto.Tijeras || GestureRecognizer.Izquierda == Gesto.Tijeras;
        if (tijeras && !tijerasAntes)
        {
            cortoEnGesto = false;
            if (Seleccion.Modo != ModoMano.Podar)
                Debug.Log("[AR] poda: tijeras en modo " + Seleccion.Modo + " (elige Podar en el menu)");
        }
        else if (!tijeras && tijerasAntes && !cortoEnGesto && Seleccion.Modo == ModoMano.Podar && !MenuRadial.Abierto)
            Debug.Log("[AR] poda: tijeras sin tocar ninguna planta (la punta de los dedos a menos de " + Radio + " m)");
        tijerasAntes = tijeras;
    }

    static bool Cortar(Vector3 punta)
    {
        bool corto = Bonsai.Podar(punta, Radio);
        corto |= Enredadera.Podar(punta, Radio);
        corto |= PlantaModelo.Podar(punta, Radio);
        return corto;
    }

    // Lo llama cada planta al cortarse: menos sed y hojas que caen en 'punto'.
    public static void Cortada(Component planta, Vector3 punto, Color color)
    {
        var sed = planta.GetComponent<Sed>();
        if (sed != null) sed.Aliviar(AguaAlPodar);
        if (instancia != null) instancia.Soltar(punto, color, planta.transform.lossyScale.x);
        Sonidos.Sonar(Sonido.Poda, punto);
        Debug.Log("[AR] poda: " + planta.name);
        PlantaPodada?.Invoke();
    }

    void Soltar(Vector3 punto, Color color, float escala)
    {
        if (mat == null) mat = Resources.Load<Material>("SeedMat");
        if (mat == null) return;

        var bloque = new MaterialPropertyBlock();
        bloque.SetColor("_BaseColor", color);
        float tam = TamHoja * Mathf.Clamp(escala, 0.6f, 1.6f);
        for (int i = 0; i < HojasPorCorte; i++)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "Hoja podada";
            go.transform.SetParent(transform, false);
            go.transform.position = punto + Random.insideUnitSphere * 0.02f;
            go.transform.localScale = new Vector3(tam, tam * 0.3f, tam * 0.7f);
            go.transform.rotation = Random.rotation;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.SetPropertyBlock(bloque);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var v = Random.insideUnitSphere * 0.25f;
            v.y = Mathf.Abs(v.y) * 0.5f;
            hojas.Add(new Hoja { t = go.transform, vel = v, giro = Random.insideUnitSphere * 360f, nace = Time.time });
        }
    }

    // Caen despacio, dando vueltas, y encogen al final.
    void MoverHojas(float dt)
    {
        for (int i = hojas.Count - 1; i >= 0; i--)
        {
            var h = hojas[i];
            float edad = Time.time - h.nace;
            if (h.t == null || edad > VidaHoja)
            {
                if (h.t != null) Destroy(h.t.gameObject);
                hojas.RemoveAt(i);
                continue;
            }
            h.vel += Physics.gravity * (0.25f * dt);
            h.vel *= 1f - 2f * dt; // rozamiento del aire
            h.t.position += h.vel * dt;
            h.t.Rotate(h.giro * dt, Space.Self);
            float fin = Mathf.InverseLerp(VidaHoja * 0.7f, VidaHoja, edad);
            if (fin > 0f) h.t.localScale *= 1f - fin * 0.2f;
        }
    }
}
