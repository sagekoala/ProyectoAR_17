using TMPro;
using UnityEngine;

// Partida: mantener vivas las plantas regandolas.
//  - El tiempo empieza a contar cuando aparece la primera planta.
//  - Si se secan MaxSecas plantas, se acaba: las plantas dejan de gastar agua y no se pueden coger
//    semillas. Se muestra cuanto has aguantado y el maximo de plantas vivas a la vez.
//  - Para volver a jugar: mira tu palma (gesto Palma) durante SegundosReiniciar.
//  - Durante el Tutorial no cuenta el tiempo y no se ve el marcador (el Tutorial pausa la sed).
// Marcador arriba en el centro de la vista. Se crea sola al cargar la escena.
// Log: [AR] partida
public class Partida : MonoBehaviour
{
    public const int MaxSecas = 3;
    const float SegundosReiniciar = 1.5f;

    public static bool Terminada { get; private set; }

    static Partida instancia;

    TextMeshPro marcador;
    int secas;
    bool empezada;
    float inicio;
    float aguantado;
    int maxVivas;
    float palmaDesde = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Partida");
        DontDestroyOnLoad(go);
        instancia = go.AddComponent<Partida>();
    }

    // Empieza de cero: quita las plantas y pone el marcador a 0 (el Tutorial, al repetirlo).
    public static void NuevaPartida()
    {
        if (instancia != null) instancia.Reiniciar();
    }

    void OnEnable() { Sed.SeHaSecado += AlSecarse; }
    void OnDisable() { Sed.SeHaSecado -= AlSecarse; }

    void AlSecarse()
    {
        if (Terminada) return;
        secas++;
        Debug.Log("[AR] partida: planta seca " + secas + "/" + MaxSecas);
        if (secas >= MaxSecas) Terminar();
    }

    void Terminar()
    {
        Terminada = true;
        Sed.Pausada = true;
        aguantado = Time.time - inicio;
        Sonidos.Sonar(Sonido.FinPartida);
        Debug.Log("[AR] partida: FIN, aguantado " + Reloj(aguantado) + ", max vivas " + maxVivas);
    }

    void Reiniciar()
    {
        Sed.QuitarTodas();
        Sed.Pausada = false;
        Terminada = false;
        empezada = false;
        secas = 0;
        maxVivas = 0;
        palmaDesde = -1f;
        Debug.Log("[AR] partida: nueva partida");
    }

    void Update()
    {
        if (!empezada && Sed.Total > 0 && !Tutorial.Activo)
        {
            empezada = true;
            inicio = Time.time;
            Debug.Log("[AR] partida: empieza");
        }
        if (empezada && !Terminada) maxVivas = Mathf.Max(maxVivas, Sed.Vivas);

        if (Terminada) ComprobarReinicio();

        Pintar();
    }

    void ComprobarReinicio()
    {
        bool palma = GestureRecognizer.Derecha == Gesto.Palma || GestureRecognizer.Izquierda == Gesto.Palma;
        if (!palma) { palmaDesde = -1f; return; }
        if (palmaDesde < 0f) palmaDesde = Time.time;
        if (Time.time - palmaDesde >= SegundosReiniciar)
        {
            Sonidos.Sonar(Sonido.Fanfarria);
            Reiniciar();
        }
    }

    void Pintar()
    {
        var cam = Camera.main;
        if (cam == null) return;
        if (marcador == null)
        {
            var go = new GameObject("Marcador");
            marcador = go.AddComponent<TextMeshPro>();
            Letras.Aplicar(marcador, Letra.Titulo);
            marcador.fontSize = 0.5f;
            marcador.alignment = TextAlignmentOptions.Center;
            marcador.rectTransform.sizeDelta = new Vector2(1.2f, 0.4f);
        }
        if (marcador.transform.parent != cam.transform)
        {
            marcador.transform.SetParent(cam.transform, false);
            marcador.transform.localPosition = new Vector3(0f, 0.22f, 0.9f);
            marcador.transform.localRotation = Quaternion.identity;
        }

        // Con el menu abierto el marcador se aparta para no taparlo.
        // Durante el Tutorial su panel ocupa ese sitio.
        marcador.gameObject.SetActive(!MenuRadial.Abierto && !Tutorial.Activo);

        if (Terminada)
        {
            marcador.color = new Color(1f, 0.45f, 0.35f);
            string barra = palmaDesde < 0f ? "" :
                "\n" + new string('|', Mathf.RoundToInt(10f * Mathf.Clamp01((Time.time - palmaDesde) / SegundosReiniciar)));
            marcador.text = "FIN: se han secado " + MaxSecas + " plantas\n" +
                            "Aguantado " + Reloj(aguantado) + "  |  max " + maxVivas + " vivas a la vez\n" +
                            "Mira tu palma para jugar otra vez" + barra;
        }
        else if (!empezada)
        {
            marcador.color = Color.white;
            marcador.text = "Lanza una semilla para empezar\nMenu: mira la palma izquierda\nMano: " + Seleccion.Descripcion;
        }
        else
        {
            marcador.color = Color.white;
            marcador.text = "Vivas " + Sed.Vivas + "   Secas " + secas + "/" + MaxSecas + "   " + Reloj(Time.time - inicio) +
                            "\nMano: " + Seleccion.Descripcion;
        }
    }

    static string Reloj(float segundos)
    {
        int s = Mathf.Max(0, Mathf.FloorToInt(segundos));
        return (s / 60) + ":" + (s % 60).ToString("00");
    }
}
