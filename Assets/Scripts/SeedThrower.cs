using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Hands;

// Lanzar semillas con la mano derecha: pellizco = coger, soltar el pellizco = lanzar.
// La semilla vuela con gravedad y choca con la habitacion real usando rayos de profundidad
// del SDK de Meta (ver RealidadMeta; no hay colliders de la habitacion). Al chocar se queda en la superficie y se muestra su tipo.
// Se crea sola al cargar la escena.
public class SeedThrower : MonoBehaviour
{
    const float UmbralAgarrar = 0.035f;
    const float UmbralSoltar = 0.06f;
    const float Gravedad = -9.81f;
    const float TiempoMaximo = 6f;
    const float VelocidadMaxima = 8f;
    const int MaxAterrizadas = 40;
    const float Tam = 0.035f;

    class Semilla
    {
        public Transform t;
        public Vector3 vel;
        public float edad;
        public Vector3 inicio;
    }

    Material material;
    bool materialBuscado;

    Transform enMano;
    float proximoLog;
    float distMin = 1f;
    int lanzadas;
    int aterrizadasTotal;
    bool agarrando;
    readonly List<Semilla> vuelo = new List<Semilla>();
    readonly Queue<Transform> aterrizadas = new Queue<Transform>();
    readonly List<float> histT = new List<float>();
    readonly List<Vector3> histP = new List<Vector3>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("SeedThrower");
        DontDestroyOnLoad(go);
        go.AddComponent<SeedThrower>();
    }

    void OnEnable() { Invernadero.LugarCambiado += QuitarSemillas; }
    void OnDisable() { Invernadero.LugarCambiado -= QuitarSemillas; }

    // Al cambiar de lugar, las semillas del lugar anterior (en vuelo o en el suelo) sobran.
    void QuitarSemillas()
    {
        foreach (var s in vuelo) if (s.t != null) Destroy(s.t.gameObject);
        vuelo.Clear();
        foreach (var t in aterrizadas) if (t != null) Destroy(t.gameObject);
        aterrizadas.Clear();
    }

    void Update()
    {
        bool hayMano = LeerMano(out Vector3 punto, out float dist);
        if (hayMano && dist < distMin) distMin = dist;
        if (Registro.Detallado && Time.unscaledTime >= proximoLog)
        {
            proximoLog = Time.unscaledTime + 2f;
            Debug.Log("[AR] semilla: mano=" + (hayMano ? "si" : "no") + " dist=" + dist.ToString("0.000") +
                " distMin=" + distMin.ToString("0.000") + " agarrando=" + agarrando +
                " lanzadas=" + lanzadas + " aterrizadas=" + aterrizadasTotal + " rayos=" + RealidadMeta.HayRayos);
            distMin = 1f;
        }

        if (hayMano)
        {
            Historial(punto);

            bool puedeCoger = !Partida.Terminada && !MenuRadial.Ocupado && Seleccion.Modo == ModoMano.Semilla;
            if (!agarrando && dist < UmbralAgarrar && puedeCoger)
            {
                agarrando = true;
                enMano = CrearSemilla();
                Sonidos.Sonar(Sonido.SemillaCoger, punto);
                Debug.Log("[AR] semilla: AGARRADA dist=" + dist.ToString("0.000"));
            }
            else if (agarrando && dist > UmbralSoltar)
            {
                agarrando = false;
                Lanzar();
            }

            if (agarrando && enMano != null) enMano.position = punto;
        }
        else
        {
            histT.Clear();
            histP.Clear();
            if (agarrando) { agarrando = false; if (enMano != null) Destroy(enMano.gameObject); enMano = null; }
        }

        MoverSemillas();
    }

    // Punto de pellizco (entre pulgar e indice) y distancia entre las puntas.
    bool LeerMano(out Vector3 punto, out float dist)
    {
        punto = Vector3.zero;
        dist = 1f;

        var manos = RealidadMeta.Manos();
        if (manos == null) return false;

        var mano = manos.rightHand;
        if (!mano.isTracked) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.IndexTip, out Vector3 a)) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.ThumbTip, out Vector3 b)) return false;

        punto = (a + b) * 0.5f;
        dist = Vector3.Distance(a, b);
        return true;
    }

    void Historial(Vector3 p)
    {
        histT.Add(Time.time);
        histP.Add(p);
        while (histT.Count > 2 && Time.time - histT[0] > 0.12f)
        {
            histT.RemoveAt(0);
            histP.RemoveAt(0);
        }
    }

    void Lanzar()
    {
        if (enMano == null) return;

        Vector3 vel = Vector3.zero;
        if (histT.Count >= 2)
        {
            float dt = histT[histT.Count - 1] - histT[0];
            if (dt > 0.01f) vel = (histP[histP.Count - 1] - histP[0]) / dt;
        }
        vel = Vector3.ClampMagnitude(vel * 1.3f, VelocidadMaxima);

        lanzadas++;
        Sonidos.Sonar(Sonido.SemillaLanzar, enMano.position, Mathf.Clamp01(0.3f + vel.magnitude / VelocidadMaxima));
        Debug.Log("[AR] semilla: LANZADA vel=" + vel.magnitude.ToString("0.0") + " m/s");
        vuelo.Add(new Semilla { t = enMano, vel = vel, edad = 0f, inicio = enMano.position });
        enMano = null;
    }

    void MoverSemillas()
    {
        var cam = Camera.main;
        float dt = Time.deltaTime;

        for (int i = vuelo.Count - 1; i >= 0; i--)
        {
            var s = vuelo[i];
            s.edad += dt;
            if (s.t == null) { vuelo.RemoveAt(i); continue; }
            if (s.edad > TiempoMaximo) { Destroy(s.t.gameObject); vuelo.RemoveAt(i); continue; }

            Vector3 prev = s.t.position;
            s.vel.y += Gravedad * dt;
            Vector3 next = prev + s.vel * dt;

            // Colision: rayo desde la cabeza hacia la semilla. Si la semilla esta tan lejos como la
            // superficie que se ve en esa direccion (o mas), ha chocado. Se ignora al principio
            // para no chocar con la propia mano.
            bool choco = false;
            Vector3 puntoChoque = Vector3.zero;
            bool lejosDeMano = Vector3.Distance(next, s.inicio) > 0.3f && s.edad > 0.1f;
            if (cam != null && lejosDeMano)
            {
                Vector3 cabeza = cam.transform.position;
                Vector3 haciaSemilla = next - cabeza;
                float dSemilla = haciaSemilla.magnitude;
                if (dSemilla > 0.3f && Punto(cabeza, haciaSemilla / dSemilla, out Vector3 hit))
                {
                    float dSuperficie = Vector3.Distance(cabeza, hit);
                    if (Registro.Detallado && Time.frameCount % 15 == 0)
                        Debug.Log("[AR] semilla: vuelo dSemilla=" + dSemilla.ToString("0.00") + " dSuperficie=" + dSuperficie.ToString("0.00"));
                    if (dSemilla >= dSuperficie - 0.02f)
                    {
                        choco = true;
                        puntoChoque = hit;
                    }
                }
            }

            if (choco)
            {
                Aterrizar(s.t, puntoChoque, cam);
                vuelo.RemoveAt(i);
            }
            else
            {
                s.t.position = next;
            }
        }
    }

    void Aterrizar(Transform t, Vector3 punto, Camera cam)
    {
        t.position = punto;
        Sonidos.Sonar(Sonido.SemillaCae, punto);
        Invernadero.Adoptar(t.gameObject); // en el invernadero, la semilla se mueve con el
        aterrizadasTotal++;

        string tipo = "?";
        string detalle = "sin normal";
        Color color = Color.yellow;
        Vector3 n = Vector3.up;
        if (cam != null && NormalDesde(cam, punto, out n))
        {
            if (n.y > 0.7f)
            {
                if (punto.y < 0.2f) { tipo = "Suelo"; color = Color.green; }
                else { tipo = "Mesa"; color = Color.yellow; }
            }
            else if (n.y < -0.5f) { tipo = "Techo"; color = Color.magenta; }
            else { tipo = "Pared"; color = Color.cyan; }
            detalle = "n.y=" + n.y.ToString("0.00") + " y=" + punto.y.ToString("0.00");
        }

        // Si las gafas dan la sala escaneada (MRUK), manda su etiqueta (pared, mesa...) sobre la normal.
        string etiqueta = cam != null ? RealidadMeta.AjustarConSala(ref tipo, ref n, punto, cam.transform.position) : null;
        if (etiqueta != null)
        {
            color = ColorDeTipo(tipo);
            detalle += " sala=" + etiqueta;
        }

        Debug.Log("[AR] semilla: ATERRIZO en " + tipo + " " + detalle + " camY=" + (cam != null ? cam.transform.position.y.ToString("0.00") : "?"));

        // Resultado segun la propiedad de la superficie (ver PropiedadesSuperficie).
        string id = tipo;
        Propiedad prop = Propiedad.Roca;
        bool hayProp = tipo != "?";
        if (hayProp)
        {
            id = PropiedadesSuperficie.Id(tipo, n, punto);
            prop = PropiedadesSuperficie.Obtener(id);
        }

        Vector3 nPlanta = tipo == "Pared" ? PropiedadesSuperficie.NormalPared(n) : n;

        // Planta elegida en el menu radial: brota esa en cualquier superficie.
        if (hayProp && Seleccion.Planta != Seleccion.Auto)
        {
            PlantaModelo.Plantar(Seleccion.Planta, punto, nPlanta);
            PropiedadesSuperficie.Aviso(punto, id + ": " + Seleccion.Planta, cam, nPlanta);
            Debug.Log("[AR] planta: " + Seleccion.Planta + " (menu) en " + id);
            Destroy(t.gameObject);
            return;
        }

        if (hayProp && prop == Propiedad.Bonsai)
        {
            Bonsai.Plantar(punto, nPlanta);
            PropiedadesSuperficie.Aviso(punto, id + ": Bonsai", cam, nPlanta);
            Debug.Log("[AR] planta: bonsai en " + id);
            Destroy(t.gameObject);
            return;
        }
        if (hayProp && prop == Propiedad.Enredadera)
        {
            Enredadera.Plantar(punto, nPlanta);
            PropiedadesSuperficie.Aviso(punto, id + ": Enredadera", cam, nPlanta);
            Debug.Log("[AR] planta: enredadera en " + id);
            Destroy(t.gameObject);
            return;
        }
        bool muere = tipo == "Suelo"; // Roca en el suelo: la semilla muere
        if (hayProp) detalle += " [" + id + ": " + prop + "]";

        var r = t.GetComponent<Renderer>();
        if (r != null && r.enabled)
        {
            // Con un bloque de propiedades: r.material crearia una copia del material que no se libera.
            var bloque = new MaterialPropertyBlock();
            r.GetPropertyBlock(bloque);
            bloque.SetColor("_BaseColor", color);
            r.SetPropertyBlock(bloque);
        }

        if (muere)
        {
            Destroy(t.gameObject, 2f);
            return;
        }

        aterrizadas.Enqueue(t);
        while (aterrizadas.Count > MaxAterrizadas)
        {
            var viejo = aterrizadas.Dequeue();
            if (viejo != null) Destroy(viejo.gameObject);
        }
    }

    // Normal de la superficie en 'objetivo' usando tres rayos desde la camara.
    bool NormalDesde(Camera cam, Vector3 objetivo, out Vector3 normal)
    {
        normal = Vector3.up;

        Vector3 origen = cam.transform.position;
        Vector3 dir = (objetivo - origen).normalized;
        float[] angulos = { 4f, 8f, 12f };

        foreach (float ang in angulos)
        {
            Vector3 dirDer = Quaternion.AngleAxis(ang, cam.transform.up) * dir;
            Vector3 dirArr = Quaternion.AngleAxis(-ang, cam.transform.right) * dir;

            if (!Punto(origen, dir, out Vector3 p0)) continue;
            if (!Punto(origen, dirDer, out Vector3 p1)) continue;
            if (!Punto(origen, dirArr, out Vector3 p2)) continue;

            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (n.sqrMagnitude < 1e-8f) continue;
            n.Normalize();
            if (Vector3.Dot(n, origen - p0) < 0f) n = -n;
            normal = n;
            return true;
        }
        return false;
    }

    bool Punto(Vector3 origen, Vector3 dir, out Vector3 punto)
    {
        return RealidadMeta.Rayo(origen, dir, out punto);
    }

    static Color ColorDeTipo(string tipo)
    {
        switch (tipo)
        {
            case "Suelo": return Color.green;
            case "Mesa": return Color.yellow;
            case "Techo": return Color.magenta;
            default: return Color.cyan;
        }
    }

    Transform CrearSemilla()
    {
        if (!materialBuscado)
        {
            materialBuscado = true;
            material = Resources.Load<Material>("SeedMat");
            if (material == null) Debug.LogWarning("[AR] No se pudo cargar Resources/SeedMat, uso texto");
        }

        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Semilla";
        go.transform.localScale = Vector3.one * Tam;
        Destroy(go.GetComponent<Collider>());
        DontDestroyOnLoad(go);

        var r = go.GetComponent<Renderer>();
        if (material != null)
        {
            r.sharedMaterial = material;
        }
        else
        {
            r.enabled = false;
            var txt = new GameObject("o").AddComponent<TextMeshPro>();
            txt.transform.SetParent(go.transform, false);
            txt.text = "o";
            txt.fontSize = 30f;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = new Color(0.6f, 0.4f, 0.15f);
            txt.rectTransform.sizeDelta = new Vector2(10f, 10f);
        }
        return go.transform;
    }
}
