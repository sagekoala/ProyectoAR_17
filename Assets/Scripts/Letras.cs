using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

// Tipo de letra de un texto del juego.
public enum Letra
{
    Titulo,  // Lilita One: gruesa y redondeada, de juego. Titulos, marcador y avisos cortos.
    Texto,   // Sniglet: redondeada y legible. Explicaciones y ayudas.
    Negrita, // Sniglet ExtraBold: etiquetas que tienen que leerse de un vistazo.
}

// Letras con tematica de jardin para todos los textos. Los .ttf estan en Resources/Fuentes junto a
// su licencia (SIL Open Font License, se pueden redistribuir). Los font assets de TextMeshPro se
// crean en tiempo de ejecucion la primera vez que se piden, en modo dinamico (los glifos se anaden
// al atlas segun se usan), asi que no hay que generar atlas en el editor.
// Todas llevan un contorno oscuro fino: el texto flota sobre el passthrough, que puede ser una
// pared blanca o una ventana, y sin contorno las letras claras se pierden.
// Si una fuente no carga, el texto se queda con la fuente por defecto de TextMeshPro y se avisa en
// el log con la etiqueta [AR] letras.
public static class Letras
{
    const string Carpeta = "Fuentes/";
    const int PuntosMuestreo = 90;
    const int Relleno = 9;      // pixeles alrededor de cada glifo; deja sitio al contorno
    const int LadoAtlas = 1024;
    const float AnchoContorno = 0.12f;
    static readonly Color ColorContorno = new Color(0.04f, 0.08f, 0.03f, 0.9f); // verde muy oscuro

    static readonly int IdAnchoContorno = Shader.PropertyToID("_OutlineWidth");
    static readonly int IdColorContorno = Shader.PropertyToID("_OutlineColor");

    // Tambien guarda los null: si una fuente falla no se reintenta en cada texto.
    static readonly Dictionary<Letra, TMP_FontAsset> fuentes = new Dictionary<Letra, TMP_FontAsset>();

    public static void Aplicar(TMP_Text texto, Letra letra)
    {
        if (texto == null) return;
        var fuente = Fuente(letra);
        if (fuente != null) texto.font = fuente;
        // Las fuentes gruesas ya son gruesas; la negrita sintetica solo hace falta si no han cargado.
        texto.fontStyle = fuente == null && letra != Letra.Texto ? FontStyles.Bold : FontStyles.Normal;
    }

    static TMP_FontAsset Fuente(Letra letra)
    {
        if (fuentes.TryGetValue(letra, out var fuente)) return fuente;
        fuente = Crear(Archivo(letra));
        fuentes[letra] = fuente;
        return fuente;
    }

    static string Archivo(Letra letra)
    {
        switch (letra)
        {
            case Letra.Titulo: return "LilitaOne-Regular";
            case Letra.Negrita: return "Sniglet-ExtraBold";
            default: return "Sniglet-Regular";
        }
    }

    static TMP_FontAsset Crear(string archivo)
    {
        var ttf = Resources.Load<Font>(Carpeta + archivo);
        if (ttf == null)
        {
            Debug.LogWarning("[AR] letras: no encuentro Resources/" + Carpeta + archivo + ", uso la fuente por defecto");
            return null;
        }

        TMP_FontAsset fuente;
        try
        {
            fuente = TMP_FontAsset.CreateFontAsset(ttf, PuntosMuestreo, Relleno, GlyphRenderMode.SDFAA,
                LadoAtlas, LadoAtlas, AtlasPopulationMode.Dynamic, true);
        }
        catch (Exception e)
        {
            // Una fuente que no carga no debe dejar el juego sin textos: se sigue con la de por defecto.
            Debug.LogWarning("[AR] letras: no se pudo crear " + archivo + " (" + e.Message + "), uso la fuente por defecto");
            return null;
        }
        if (fuente == null || fuente.material == null || fuente.material.shader == null)
        {
            Debug.LogWarning("[AR] letras: " + archivo + " sin material, uso la fuente por defecto");
            return null;
        }

        fuente.name = archivo + " (dinamica)";
        // Si falta algun glifo se busca en la fuente por defecto en vez de pintar un cuadrado.
        var defecto = TMP_Settings.defaultFontAsset;
        if (defecto != null) fuente.fallbackFontAssetTable = new List<TMP_FontAsset> { defecto };

        // El material es compartido por todos los textos con esta fuente, asi el contorno no crea
        // un material por texto.
        fuente.material.SetFloat(IdAnchoContorno, AnchoContorno);
        fuente.material.SetColor(IdColorContorno, ColorContorno);

        Debug.Log("[AR] letras: " + archivo + " lista");
        return fuente;
    }
}
