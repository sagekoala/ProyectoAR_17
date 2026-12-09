using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Hands;

// Prueba de superficies sin usar el modelo de escena de Meta.
// Lanza un rayo desde la mirada (o el indice derecho) contra la profundidad del entorno
// (RealidadMeta / EnvironmentRaycastManager) y marca el punto de impacto.
// Color segun la normal: verde = horizontal hacia arriba (suelo/mesa), blanco = techo, cian = pared.
// Se crea sola al cargar la escena.
public class SurfaceProbe : MonoBehaviour
{
    Transform marca;
    TextMeshPro texto;
    TextMeshPro puntoTexto;
    float proximoLog;
    int intentos;
    int aciertos;
    Vector3 normalSuave;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("SurfaceProbe");
        DontDestroyOnLoad(go);
        go.AddComponent<SurfaceProbe>();
    }

    void Update()
    {
        var cam = Camera.main;
        if (cam == null) return;

        if (marca == null) CrearMarca();

        intentos++;
        Vector3 origen = cam.transform.position;
        Vector3 dir = cam.transform.forward;
        bool conMano = DedoDerecho(out Vector3 origenDedo, out Vector3 dirDedo, out bool pellizco);
        if (conMano) { origen = origenDedo; dir = dirDedo; }
        bool hay = Impacto(origen, dir, out Pose centro, out float distancia);
        marca.gameObject.SetActive(hay);
        texto.gameObject.SetActive(hay);

        if (hay)
        {
            aciertos++;

            // Normal calculada con tres impactos cercanos (centro, un poco a la derecha, un poco arriba).
            Vector3 p0 = centro.position;
            Vector3 normal = centro.up;
            string origenNormal = "pose";
            Vector3 dirDer = Quaternion.AngleAxis(4f, cam.transform.up) * dir;
            Vector3 dirArr = Quaternion.AngleAxis(-4f, cam.transform.right) * dir;
            if (Impacto(origen, dirDer, out Pose p1, out _) && Impacto(origen, dirArr, out Pose p2, out _))
            {
                Vector3 n = Vector3.Cross(p1.position - p0, p2.position - p0);
                if (n.sqrMagnitude > 1e-8f)
                {
                    n.Normalize();
                    if (Vector3.Dot(n, origen - p0) < 0f) n = -n;
                    normal = n;
                    origenNormal = "3pts";
                }
            }
            normalSuave = Vector3.Slerp(normalSuave == Vector3.zero ? normal : normalSuave, normal, 0.2f);

            marca.position = p0;

            string tipo;
            Color color;
            if (normalSuave.y > 0.7f)
            {
                if (p0.y < 0.2f) { tipo = "Suelo"; color = Color.green; }
                else { tipo = "Mesa"; color = Color.yellow; }
            }
            else if (normalSuave.y < -0.5f) { tipo = "Techo"; color = Color.magenta; }
            else { tipo = "Pared"; color = Color.cyan; }

            puntoTexto.color = color;
            marca.rotation = Quaternion.LookRotation(marca.position - origen);
            texto.color = color;
            texto.text = (conMano ? (pellizco ? "[PELLIZCO] " : "[mano] ") : "[mirada] ") + tipo + " " + distancia.ToString("0.00") + "m\nn.y=" + normalSuave.y.ToString("0.00") +
                " (" + origenNormal + ") pose.up.y=" + centro.up.y.ToString("0.00");
            texto.transform.position = p0 + Vector3.up * 0.1f;
            texto.transform.rotation = Quaternion.LookRotation(texto.transform.position - origen);
        }

        if (Time.unscaledTime >= proximoLog)
        {
            proximoLog = Time.unscaledTime + 3f;
            Debug.Log("[AR] sonda: aciertos=" + aciertos + "/" + intentos + " rayos=" + RealidadMeta.HayRayos);
        }
    }

    // Rayo desde el indice derecho (de la articulacion proximal a la punta). Pellizco = pulgar e indice juntos.
    bool DedoDerecho(out Vector3 origen, out Vector3 dir, out bool pellizco)
    {
        origen = Vector3.zero;
        dir = Vector3.forward;
        pellizco = false;

        var manos = RealidadMeta.Manos();
        if (manos == null) return false;

        var mano = manos.rightHand;
        if (!mano.isTracked) return false;

        if (!RealidadMeta.Articulacion(mano, XRHandJointID.IndexTip, out Vector3 pPunta)) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.IndexProximal, out Vector3 pBase)) return false;
        if (!RealidadMeta.Articulacion(mano, XRHandJointID.ThumbTip, out Vector3 pPulgar)) return false;

        origen = pPunta;
        dir = (pPunta - pBase).normalized;
        pellizco = Vector3.Distance(pPunta, pPulgar) < 0.025f;
        return true;
    }

    bool Impacto(Vector3 origen, Vector3 dir, out Pose pose, out float distancia)
    {
        pose = default;
        distancia = 0f;
        if (!RealidadMeta.Rayo(origen, dir, out Vector3 punto, out Vector3 normal)) return false;
        // Pose con +Y = normal de Meta, para que 'pose.up' siga siendo la normal del impacto.
        pose = new Pose(punto, normal.sqrMagnitude > 1e-6f ? Quaternion.FromToRotation(Vector3.up, normal) : Quaternion.identity);
        distancia = Vector3.Distance(origen, punto);
        return true;
    }

    void CrearMarca()
    {
        // Marca = un "+" de TextMeshPro (la esfera salia magenta: shader no incluido en el build).
        var punto = new GameObject("MarcaSuperficie");
        DontDestroyOnLoad(punto);
        puntoTexto = punto.AddComponent<TextMeshPro>();
        puntoTexto.text = "+";
        puntoTexto.fontSize = 3f;
        puntoTexto.alignment = TextAlignmentOptions.Center;
        puntoTexto.rectTransform.sizeDelta = new Vector2(1f, 1f);
        marca = punto.transform;

        var go = new GameObject("EtiquetaSuperficie");
        DontDestroyOnLoad(go);
        texto = go.AddComponent<TextMeshPro>();
        texto.fontSize = 1.5f;
        texto.alignment = TextAlignmentOptions.Center;
        texto.rectTransform.sizeDelta = new Vector2(3f, 0.8f);
    }
}
