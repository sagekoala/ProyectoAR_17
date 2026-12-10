using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Hands;

// Menu radial (como la rueda de armas de un shooter) para elegir planta o accion con las manos.
//   1. Mira la palma de la mano IZQUIERDA (gesto Palma): aparece la rueda delante de la mano.
//   2. Mueve la punta del indice DERECHO hacia un sector: se ilumina (en el centro hay una zona
//      muerta, como el stick de un mando).
//   3. Cierra o gira la mano izquierda: se elige lo iluminado. Si no hay nada iluminado, no cambia nada.
// Opciones: Auto (segun superficie), Bonsai, Enredadera, los modelos que esten en
// Resources/Plantas (ver docs/PLANTAS.md), Regar y Podar. Ver Seleccion.
// No se abre con la partida terminada. Se crea solo al cargar la escena.
// Log: [AR] menu
public class MenuRadial : MonoBehaviour
{
    const float Radio = 0.11f;            // metros, del centro a cada opcion
    const float ZonaMuerta = 0.035f;
    const float ProfundidadMax = 0.2f;    // distancia del indice al plano de la rueda
    const float DelanteDePalma = 0.08f;
    const float Suavizado = 15f;
    const float TamDisco = 0.035f;

    static readonly Color ColorOpcion = new Color(0.85f, 0.85f, 0.85f);
    static readonly Color ColorActual = new Color(0.3f, 0.85f, 0.35f);
    static readonly Color ColorIluminada = new Color(1f, 0.85f, 0.1f);

    public static bool Abierto { get; private set; }

    class Opcion
    {
        public string texto;
        public Action elegir;
        public Func<bool> esActual;
        public Transform disco;
        public Renderer render;
        public TextMeshPro etiqueta;
    }

    readonly List<Opcion> opciones = new List<Opcion>();
    readonly MaterialPropertyBlock bloque = new MaterialPropertyBlock();
    Transform rueda;
    TextMeshPro centro;
    Material baseMat;
    int iluminada = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("MenuRadial");
        DontDestroyOnLoad(go);
        go.AddComponent<MenuRadial>();
    }

    void Start()
    {
        baseMat = Resources.Load<Material>("SeedMat");
        if (baseMat == null) Debug.LogError("[AR] menu: falta Resources/SeedMat, no se veran los discos");
    }

    void Update()
    {
        var cam = Camera.main;
        bool quiere = cam != null && !Partida.Terminada && GestureRecognizer.Izquierda == Gesto.Palma;

        if (quiere && !Abierto) Abrir(cam);
        else if (!quiere && Abierto) Cerrar();

        if (!Abierto) return;

        Colocar(cam, Time.deltaTime);
        iluminada = OpcionApuntada();
        Pintar();
    }

    void Abrir(Camera cam)
    {
        Construir();
        Abierto = true;
        iluminada = -1;
        Colocar(cam, -1f);
        rueda.gameObject.SetActive(true);
        Debug.Log("[AR] menu: abierto (" + opciones.Count + " opciones)");
    }

    void Cerrar()
    {
        Abierto = false;
        if (rueda != null) rueda.gameObject.SetActive(false);
        if (iluminada >= 0 && iluminada < opciones.Count)
        {
            Debug.Log("[AR] menu: elegido " + opciones[iluminada].texto);
            opciones[iluminada].elegir();
        }
        else
        {
            Debug.Log("[AR] menu: cerrado sin elegir");
        }
        iluminada = -1;
    }

    // Rehace la rueda cada vez que se abre: asi aparecen los modelos que se hayan anadido.
    void Construir()
    {
        if (rueda != null) Destroy(rueda.gameObject);
        opciones.Clear();

        AnadirPlanta(Seleccion.Auto);
        AnadirPlanta("Bonsai");
        AnadirPlanta("Enredadera");
        foreach (var m in PlantaModelo.Modelos)
            if (PlantaModelo.Hay(m)) AnadirPlanta(m);
        AnadirModo("Regar", ModoMano.Regar);
        AnadirModo("Podar", ModoMano.Podar);

        rueda = new GameObject("Rueda").transform;
        rueda.SetParent(transform, false);

        centro = Texto(rueda, Vector3.zero, 0.22f);

        for (int i = 0; i < opciones.Count; i++)
        {
            float a = i * Mathf.PI * 2f / opciones.Count;
            var pos = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * Radio;
            var o = opciones[i];

            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.name = "Opcion " + o.texto;
            o.disco = go.transform;
            o.disco.SetParent(rueda, false);
            o.disco.localPosition = pos;
            o.disco.localRotation = Quaternion.Euler(90f, 0f, 0f); // el disco mira a la camara
            o.render = go.GetComponent<Renderer>();
            o.render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (baseMat != null) o.render.sharedMaterial = baseMat;
            else o.render.enabled = false;

            o.etiqueta = Texto(rueda, pos + new Vector3(0f, -0.032f, -0.002f), 0.16f);
            o.etiqueta.text = o.texto;
        }
        rueda.gameObject.SetActive(false);
    }

    void AnadirPlanta(string planta)
    {
        opciones.Add(new Opcion
        {
            texto = planta,
            elegir = () => Seleccion.ElegirPlanta(planta),
            esActual = () => Seleccion.Modo == ModoMano.Semilla && Seleccion.Planta == planta
        });
    }

    void AnadirModo(string texto, ModoMano modo)
    {
        opciones.Add(new Opcion
        {
            texto = texto,
            elegir = () => Seleccion.ElegirModo(modo),
            esActual = () => Seleccion.Modo == modo
        });
    }

    static TextMeshPro Texto(Transform padre, Vector3 pos, float tam)
    {
        var t = new GameObject("Texto").AddComponent<TextMeshPro>();
        t.transform.SetParent(padre, false);
        t.transform.localPosition = pos;
        t.fontSize = tam;
        t.alignment = TextAlignmentOptions.Center;
        t.rectTransform.sizeDelta = new Vector2(0.2f, 0.04f); // ancho de sobra para que no parta el texto
        return t;
    }

    // La rueda flota delante de la palma izquierda, de cara a la camara. dt < 0 = sin suavizar.
    void Colocar(Camera cam, float dt)
    {
        Vector3 n = GestureRecognizer.NormalPalmaIzq;
        Vector3 objetivo = GestureRecognizer.PalmaIzq + (n.sqrMagnitude > 1e-8f ? n.normalized * DelanteDePalma : Vector3.zero);
        Vector3 pos = dt < 0f ? objetivo : Vector3.Lerp(rueda.position, objetivo, 1f - Mathf.Exp(-Suavizado * dt));
        Vector3 haciaFuera = pos - cam.transform.position;
        if (haciaFuera.sqrMagnitude < 1e-6f) haciaFuera = cam.transform.forward;
        rueda.SetPositionAndRotation(pos, Quaternion.LookRotation(haciaFuera, cam.transform.up));
    }

    // Sector al que apunta el indice derecho, o -1 (zona muerta, lejos de la rueda o sin mano).
    int OpcionApuntada()
    {
        var manos = RealidadMeta.Manos();
        if (manos == null || !manos.rightHand.isTracked) return -1;
        if (!RealidadMeta.Articulacion(manos.rightHand, XRHandJointID.IndexTip, out Vector3 punta)) return -1;

        Vector3 local = rueda.InverseTransformPoint(punta);
        if (Mathf.Abs(local.z) > ProfundidadMax) return -1;
        var v = new Vector2(local.x, local.y);
        if (v.magnitude < ZonaMuerta) return -1;

        float angulo = Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg; // 0 = arriba, sentido horario
        if (angulo < 0f) angulo += 360f;
        float sector = 360f / opciones.Count;
        return Mathf.RoundToInt(angulo / sector) % opciones.Count;
    }

    void Pintar()
    {
        for (int i = 0; i < opciones.Count; i++)
        {
            var o = opciones[i];
            bool ilum = i == iluminada;
            Color c = ilum ? ColorIluminada : (o.esActual() ? ColorActual : ColorOpcion);
            float tam = ilum ? TamDisco * 1.4f : TamDisco;
            o.disco.localScale = new Vector3(tam, 0.002f, tam);
            o.render.GetPropertyBlock(bloque);
            bloque.SetColor("_BaseColor", c);
            o.render.SetPropertyBlock(bloque);
            o.etiqueta.color = ilum ? ColorIluminada : Color.white;
        }
        centro.text = iluminada >= 0 ? opciones[iluminada].texto : Seleccion.Descripcion;
        centro.color = iluminada >= 0 ? ColorIluminada : Color.white;
    }
}
