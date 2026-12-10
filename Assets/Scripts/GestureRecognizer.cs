using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Hands;

public enum Gesto { Ninguno, Pellizco, Tijeras, Palma, Dorso, Puno, PulgarArriba }

// Reconoce gestos de las dos manos con XR Hands (sin controladores).
//   Pellizco     = pulgar e indice juntos
//   Tijeras      = indice y corazon estirados, anular y menique doblados
//   Palma        = mano abierta, la palma mira a tu cara
//   Dorso        = mano abierta, el dorso (parte de arriba de la mano) mira a tu cara
//   Puno         = todos los dedos doblados
//   PulgarArriba = puno con el pulgar hacia arriba
// Un gesto solo cuenta si se mantiene un instante (anti-parpadeo).
// Otros scripts pueden leer GestureRecognizer.Derecha / Izquierda o suscribirse a GestoCambiado.
// Se crea solo al cargar la escena y muestra un texto de prueba delante de la camara.
public class GestureRecognizer : MonoBehaviour
{
    public static event Action<Gesto, bool> GestoCambiado; // (gesto, esManoDerecha)
    public static Gesto Derecha { get; private set; }
    public static Gesto Izquierda { get; private set; }
    public static Vector3 PuntaTijerasDer { get; private set; }
    public static Vector3 PuntaTijerasIzq { get; private set; }
    // Centro de la palma y hacia donde mira (sale de la palma). Validos mientras la mano se ve.
    public static Vector3 PalmaDer { get; private set; }
    public static Vector3 PalmaIzq { get; private set; }
    public static Vector3 NormalPalmaDer { get; private set; }
    public static Vector3 NormalPalmaIzq { get; private set; }

    const float TiempoEstable = 0.12f;
    const float UmbralPellizco = 0.03f;
    const float RatioEstirado = 1.5f;

    TextMeshPro hud;

    Gesto candDer, candIzq;
    float desdeDer, desdeIzq;
    string infoDer = "", infoIzq = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("GestureRecognizer");
        DontDestroyOnLoad(go);
        go.AddComponent<GestureRecognizer>();
    }

    void Update()
    {
        var manos = RealidadMeta.Manos();
        var cam = Camera.main;

        if (manos != null && cam != null)
        {
            Procesar(manos.rightHand, true, cam, ref candDer, ref desdeDer, ref infoDer);
            Procesar(manos.leftHand, false, cam, ref candIzq, ref desdeIzq, ref infoIzq);
        }

        ActualizarHud(cam);
    }

    void Procesar(XRHand mano, bool derecha, Camera cam, ref Gesto candidato, ref float desde, ref string info)
    {
        Gesto g = mano.isTracked ? Clasificar(mano, derecha, cam, out info) : Gesto.Ninguno;
        if (!mano.isTracked) info = "sin mano";

        if (g != candidato)
        {
            candidato = g;
            desde = Time.time;
        }

        Gesto actual = derecha ? Derecha : Izquierda;
        if (candidato != actual && Time.time - desde >= TiempoEstable)
        {
            if (derecha) Derecha = candidato; else Izquierda = candidato;
            Debug.Log("[AR] gesto: " + (derecha ? "Derecha" : "Izquierda") + "=" + candidato + " (" + info + ")");
            GestoCambiado?.Invoke(candidato, derecha);
        }
    }

    bool Punto(XRHand mano, XRHandJointID id, out Vector3 p)
    {
        return RealidadMeta.Articulacion(mano, id, out p);
    }

    static bool Estirado(Vector3 nudillo, Vector3 punta, Vector3 muneca)
    {
        float baseDist = Vector3.Distance(nudillo, muneca);
        if (baseDist < 1e-4f) return false;
        return Vector3.Distance(punta, muneca) > RatioEstirado * baseDist;
    }

    Gesto Clasificar(XRHand mano, bool derecha, Camera cam, out string info)
    {
        info = "faltan articulaciones";
        if (!Punto(mano, XRHandJointID.Wrist, out Vector3 muneca)) return Gesto.Ninguno;
        if (!Punto(mano, XRHandJointID.ThumbTip, out Vector3 pulgar)) return Gesto.Ninguno;
        if (!Punto(mano, XRHandJointID.IndexProximal, out Vector3 iBase)) return Gesto.Ninguno;
        if (!Punto(mano, XRHandJointID.IndexTip, out Vector3 iPunta)) return Gesto.Ninguno;
        if (!Punto(mano, XRHandJointID.MiddleProximal, out Vector3 mBase)) return Gesto.Ninguno;
        if (!Punto(mano, XRHandJointID.MiddleTip, out Vector3 mPunta)) return Gesto.Ninguno;
        if (!Punto(mano, XRHandJointID.RingProximal, out Vector3 rBase)) return Gesto.Ninguno;
        if (!Punto(mano, XRHandJointID.RingTip, out Vector3 rPunta)) return Gesto.Ninguno;
        if (!Punto(mano, XRHandJointID.LittleProximal, out Vector3 lBase)) return Gesto.Ninguno;
        if (!Punto(mano, XRHandJointID.LittleTip, out Vector3 lPunta)) return Gesto.Ninguno;

        Vector3 puntaTijeras = (iPunta + mPunta) * 0.5f;
        if (derecha) PuntaTijerasDer = puntaTijeras; else PuntaTijerasIzq = puntaTijeras;

        bool ei = Estirado(iBase, iPunta, muneca);
        bool em = Estirado(mBase, mPunta, muneca);
        bool er = Estirado(rBase, rPunta, muneca);
        bool el = Estirado(lBase, lPunta, muneca);
        string dedos = (ei ? "1" : "0") + (em ? "1" : "0") + (er ? "1" : "0") + (el ? "1" : "0");

        // Normal de la palma. cross(indice, menique) apunta al dorso en la mano derecha.
        Vector3 dorso = Vector3.Cross(iBase - muneca, lBase - muneca).normalized;
        Vector3 normalPalma = derecha ? -dorso : dorso;
        Vector3 centro = (muneca + mBase) * 0.5f;
        if (derecha) { PalmaDer = centro; NormalPalmaDer = normalPalma; }
        else { PalmaIzq = centro; NormalPalmaIzq = normalPalma; }
        float haciaCara = Vector3.Dot(normalPalma, (cam.transform.position - centro).normalized);

        info = "dedos=" + dedos + " palma.cara=" + haciaCara.ToString("0.00");

        if (Vector3.Distance(pulgar, iPunta) < UmbralPellizco) return Gesto.Pellizco;
        if (ei && em && !er && !el) return Gesto.Tijeras;

        if (ei && em && er && el)
        {
            if (haciaCara > 0.5f) return Gesto.Palma;
            if (haciaCara < -0.5f) return Gesto.Dorso;
            return Gesto.Ninguno;
        }

        if (!ei && !em && !er && !el)
        {
            bool pulgarArriba = pulgar.y > muneca.y + 0.05f && Vector3.Distance(pulgar, iBase) > 0.06f;
            return pulgarArriba ? Gesto.PulgarArriba : Gesto.Puno;
        }

        return Gesto.Ninguno;
    }

    void ActualizarHud(Camera cam)
    {
        if (cam == null) return;
        if (hud == null)
        {
            var go = new GameObject("GestosHUD");
            hud = go.AddComponent<TextMeshPro>();
            hud.fontSize = 0.35f;
            hud.alignment = TextAlignmentOptions.Left;
            hud.rectTransform.sizeDelta = new Vector2(1.2f, 0.3f);
        }
        if (hud.transform.parent != cam.transform)
        {
            hud.transform.SetParent(cam.transform, false);
            hud.transform.localPosition = new Vector3(-0.1f, -0.2f, 0.7f);
            hud.transform.localRotation = Quaternion.identity;
        }
        hud.text = "Der: " + Derecha + "  [" + infoDer + "]\nIzq: " + Izquierda + "  [" + infoIzq + "]";
    }
}
