using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Hands;
using Unity.XR.CoreUtils;

// Menu de mano: abre la palma derecha hacia tu cara y aparece un panel flotando. Se pulsa tocando
// el boton con la punta del indice izquierdo. Controles: vista de la sala, velocidad de lanzamiento,
// estacion (color de las hojas), borrar plantas y reiniciar propiedades de superficies.
// Se crea solo al cargar la escena.
public class HandMenu : MonoBehaviour
{
    // Valores que leen otros scripts
    public static float FactorVelocidad = 1f;
    static int estacion = 1;
    static readonly string[] nombresEstacion = { "Primavera", "Verano", "Otono", "Invierno" };
    static readonly Color[] coloresEstacion =
    {
        new Color(0.40f, 0.72f, 0.25f), new Color(0.15f, 0.55f, 0.20f),
        new Color(0.85f, 0.45f, 0.10f), new Color(0.85f, 0.92f, 0.97f)
    };
    public static Color ColorHoja { get { return coloresEstacion[estacion]; } }

    static readonly float[] velocidades = { 0.7f, 1f, 1.4f };
    int idxVel = 1;

    const int NumBotones = 5;
    const float Ancho = 0.17f;
    const float Alto = 0.04f;
    const float Separacion = 0.046f;
    const float ProfundidadToque = 0.035f;

    XRHandSubsystem manos;
    XROrigin origenXR;
    RoomScanner escaner;
    Material mat;

    GameObject panel;
    readonly Renderer[] fondos = new Renderer[NumBotones];
    readonly TextMeshPro[] textos = new TextMeshPro[NumBotones];
    readonly float[] ultimoToque = new float[NumBotones];
    float ocultarEn;
    Vector3 posSuave;
    bool tienePos;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("HandMenu");
        DontDestroyOnLoad(go);
        go.AddComponent<HandMenu>();
    }

    void Update()
    {
        var cam = Camera.main;
        if (cam == null) return;
        if (manos == null)
        {
            var lista = new List<XRHandSubsystem>();
            SubsystemManager.GetSubsystems(lista);
            if (lista.Count > 0) manos = lista[0];
        }
        if (origenXR == null) origenXR = FindAnyObjectByType<XROrigin>();
        if (manos == null || !manos.running || origenXR == null) { Ocultar(); return; }

        bool palma = GestureRecognizer.Derecha == Gesto.Palma;
        if (palma && Centro(manos.rightHand, out Vector3 centro))
        {
            ocultarEn = Time.unscaledTime + 0.5f;
            if (panel == null) Construir();
            Vector3 haciaCam = (cam.transform.position - centro).normalized;
            Vector3 objetivo = centro + haciaCam * 0.11f + Vector3.up * 0.02f;
            posSuave = tienePos ? Vector3.Lerp(posSuave, objetivo, 0.25f) : objetivo;
            tienePos = true;
            panel.transform.position = posSuave;
            Vector3 dir = posSuave - cam.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-4f) panel.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            if (!panel.activeSelf) { panel.SetActive(true); Refrescar(); }
        }
        else if (Time.unscaledTime > ocultarEn)
        {
            Ocultar();
            return;
        }

        if (panel != null && panel.activeSelf) Pulsar();
    }

    void Ocultar()
    {
        if (panel != null && panel.activeSelf) panel.SetActive(false);
        tienePos = false;
    }

    bool Centro(XRHand mano, out Vector3 c)
    {
        c = Vector3.zero;
        if (!mano.isTracked) return false;
        if (!mano.GetJoint(XRHandJointID.Wrist).TryGetPose(out Pose m)) return false;
        if (!mano.GetJoint(XRHandJointID.MiddleProximal).TryGetPose(out Pose d)) return false;
        c = origenXR.transform.TransformPoint((m.position + d.position) * 0.5f);
        return true;
    }

    void Construir()
    {
        mat = Resources.Load<Material>("SeedMat");
        panel = new GameObject("MenuMano");
        panel.transform.SetParent(transform, false);
        float y0 = (NumBotones - 1) * 0.5f * Separacion;
        for (int i = 0; i < NumBotones; i++)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(panel.transform, false);
            q.transform.localPosition = new Vector3(0f, y0 - i * Separacion, 0f);
            q.transform.localScale = new Vector3(Ancho, Alto, 1f);
            var r = q.GetComponent<Renderer>();
            if (mat != null) r.sharedMaterial = mat; else r.enabled = false;
            fondos[i] = r;

            var t = new GameObject("Texto" + i);
            t.transform.SetParent(panel.transform, false);
            t.transform.localPosition = new Vector3(0f, y0 - i * Separacion, -0.002f);
            var tm = t.AddComponent<TextMeshPro>();
            tm.fontSize = 0.7f;
            tm.alignment = TextAlignmentOptions.Center;
            tm.color = Color.white;
            tm.rectTransform.sizeDelta = new Vector2(Ancho, Alto);
            textos[i] = tm;
            Colorear(i, false);
        }
        panel.SetActive(false);
    }

    void Colorear(int i, bool activo)
    {
        if (fondos[i] == null || mat == null) return;
        var b = new MaterialPropertyBlock();
        b.SetColor("_BaseColor", activo ? new Color(0.2f, 0.7f, 0.3f) : new Color(0.1f, 0.12f, 0.2f));
        fondos[i].SetPropertyBlock(b);
    }

    void Refrescar()
    {
        if (escaner == null) escaner = FindAnyObjectByType<RoomScanner>();
        bool vista = escaner != null && escaner.VistaVisible;
        textos[0].text = "Vista sala: " + (vista ? "SI" : "NO");
        textos[1].text = "Velocidad: x" + velocidades[idxVel].ToString("0.0").Replace(',', '.');
        textos[2].text = "Estacion: " + nombresEstacion[estacion];
        textos[3].text = "Borrar plantas";
        textos[4].text = "Reiniciar superficies";
    }

    void Pulsar()
    {
        var izq = manos.leftHand;
        if (!izq.isTracked) { for (int i = 0; i < NumBotones; i++) Colorear(i, false); return; }
        if (!izq.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose p)) return;
        Vector3 punta = origenXR.transform.TransformPoint(p.position);
        Vector3 local = panel.transform.InverseTransformPoint(punta);
        float y0 = (NumBotones - 1) * 0.5f * Separacion;

        for (int i = 0; i < NumBotones; i++)
        {
            float cy = y0 - i * Separacion;
            bool dentro = Mathf.Abs(local.x) < Ancho * 0.5f && Mathf.Abs(local.y - cy) < Alto * 0.5f &&
                          Mathf.Abs(local.z) < ProfundidadToque;
            Colorear(i, dentro);
            if (dentro && Time.unscaledTime - ultimoToque[i] > 0.8f)
            {
                ultimoToque[i] = Time.unscaledTime;
                Accion(i);
                Refrescar();
            }
        }
    }

    void Accion(int i)
    {
        switch (i)
        {
            case 0:
                if (escaner == null) escaner = FindAnyObjectByType<RoomScanner>();
                if (escaner != null) escaner.AlternarVista();
                break;
            case 1:
                idxVel = (idxVel + 1) % velocidades.Length;
                FactorVelocidad = velocidades[idxVel];
                break;
            case 2:
                estacion = (estacion + 1) % nombresEstacion.Length;
                Bonsai.AplicarEstacion();
                break;
            case 3:
                Bonsai.BorrarTodos();
                Enredadera.BorrarTodas();
                break;
            case 4:
                PropiedadesSuperficie.Reiniciar();
                break;
        }
        Debug.Log("[AR] menu: boton " + i + " vel=" + FactorVelocidad.ToString("0.0") + " estacion=" + nombresEstacion[estacion]);
    }
}
