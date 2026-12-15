using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

// Manos virtuales (guantes de jardinero) en el Invernadero. En la sala real se ven las manos de
// verdad por el passthrough; en el invernadero el passthrough esta apagado y, sin esto, no verias
// con que apuntas ni pellizcas. Una bola en cada articulacion y un hueso entre cada par, con las
// poses de XR Hands (RealidadMeta.Articulacion). Se crea solo al cargar la escena.
public class Guantes : MonoBehaviour
{
    const float RadioArticulacion = 0.0095f;
    const float GrosorHueso = 0.015f;
    static readonly Color ColorGuante = new Color(0.47f, 0.7f, 0.38f);

    class Mano
    {
        public Transform raiz;
        public readonly List<XRHandJointID> articulaciones = new List<XRHandJointID>();
        public readonly List<Transform> bolas = new List<Transform>();
        public readonly List<int> desde = new List<int>();  // indices en 'articulaciones'
        public readonly List<int> hasta = new List<int>();
        public readonly List<Transform> huesos = new List<Transform>();
        public Vector3[] posiciones;
    }

    Mano izquierda, derecha;
    Material material;
    MaterialPropertyBlock bloque;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        var go = new GameObject("Guantes");
        DontDestroyOnLoad(go);
        go.AddComponent<Guantes>();
    }

    void LateUpdate()
    {
        if (!Invernadero.Activo)
        {
            Ocultar(izquierda);
            Ocultar(derecha);
            return;
        }
        if (izquierda == null)
        {
            material = Resources.Load<Material>("SeedMat");
            if (material == null)
            {
                Debug.LogError("[AR] invernadero: falta Resources/SeedMat, no se veran las manos");
                enabled = false;
                return;
            }
            bloque = new MaterialPropertyBlock();
            izquierda = Construir("Guante izquierdo");
            derecha = Construir("Guante derecho");
        }

        var manos = RealidadMeta.Manos();
        if (manos == null)
        {
            Ocultar(izquierda);
            Ocultar(derecha);
            return;
        }
        Colocar(izquierda, manos.leftHand);
        Colocar(derecha, manos.rightHand);
    }

    Mano Construir(string nombre)
    {
        var m = new Mano { raiz = new GameObject(nombre).transform };
        m.raiz.SetParent(transform, false);

        // Muneca y, por cada dedo, sus articulaciones de la base a la punta (como el ejemplo
        // HandVisualizer de XR Hands).
        m.articulaciones.Add(XRHandJointID.Wrist);
        for (int f = (int)XRHandFingerID.Thumb; f <= (int)XRHandFingerID.Little; f++)
        {
            var dedo = (XRHandFingerID)f;
            int anterior = 0; // muneca
            int ultima = dedo.GetBackJointID().ToIndex();
            for (int j = dedo.GetFrontJointID().ToIndex(); j <= ultima; j++)
            {
                m.articulaciones.Add(XRHandJointIDUtility.FromIndex(j));
                int actual = m.articulaciones.Count - 1;
                m.desde.Add(anterior);
                m.hasta.Add(actual);
                anterior = actual;
            }
        }
        m.posiciones = new Vector3[m.articulaciones.Count];
        for (int i = 0; i < m.articulaciones.Count; i++)
            m.bolas.Add(Pieza(PrimitiveType.Sphere, m.raiz, Vector3.one * (2f * RadioArticulacion)));
        for (int i = 0; i < m.desde.Count; i++)
            m.huesos.Add(Pieza(PrimitiveType.Capsule, m.raiz, Vector3.one));
        m.raiz.gameObject.SetActive(false);
        return m;
    }

    Transform Pieza(PrimitiveType tipo, Transform padre, Vector3 escala)
    {
        var go = GameObject.CreatePrimitive(tipo);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(padre, false);
        go.transform.localScale = escala;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.GetPropertyBlock(bloque);
        bloque.SetColor("_BaseColor", ColorGuante);
        r.SetPropertyBlock(bloque);
        return go.transform;
    }

    static void Ocultar(Mano m)
    {
        if (m != null && m.raiz.gameObject.activeSelf) m.raiz.gameObject.SetActive(false);
    }

    static void Colocar(Mano m, XRHand mano)
    {
        if (!mano.isTracked) { Ocultar(m); return; }
        for (int i = 0; i < m.articulaciones.Count; i++)
        {
            if (!RealidadMeta.Articulacion(mano, m.articulaciones[i], out m.posiciones[i])) { Ocultar(m); return; }
        }
        if (!m.raiz.gameObject.activeSelf) m.raiz.gameObject.SetActive(true);

        for (int i = 0; i < m.bolas.Count; i++) m.bolas[i].position = m.posiciones[i];
        for (int i = 0; i < m.huesos.Count; i++)
        {
            Vector3 a = m.posiciones[m.desde[i]];
            Vector3 b = m.posiciones[m.hasta[i]];
            Vector3 d = b - a;
            float largo = d.magnitude;
            var hueso = m.huesos[i];
            if (largo < 1e-4f) { hueso.localScale = Vector3.zero; continue; }
            hueso.position = (a + b) * 0.5f;
            hueso.rotation = Quaternion.FromToRotation(Vector3.up, d / largo);
            // La capsula de Unity mide 2 de alto y 1 de ancho.
            hueso.localScale = new Vector3(GrosorHueso, largo * 0.5f, GrosorHueso);
        }
    }
}
