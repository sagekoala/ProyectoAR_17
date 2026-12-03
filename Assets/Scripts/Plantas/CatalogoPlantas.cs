using System.Collections.Generic;
using UnityEngine;

// Modelos de planta por tipo de superficie, leidos de Resources/Plantas/<Suelo|Pared|Techo>/.
// Basta con soltar ahi prefabs o modelos (.fbx) descargados: no hay que tocar codigo ni escena.
public sealed class CatalogoPlantas
{
    readonly Dictionary<TipoSuperficie, GameObject[]> modelos = new Dictionary<TipoSuperficie, GameObject[]>();

    public static string Carpeta(TipoSuperficie tipo) => "Plantas/" + tipo;

    public CatalogoPlantas()
    {
        foreach (TipoSuperficie tipo in System.Enum.GetValues(typeof(TipoSuperficie)))
        {
            var encontrados = Resources.LoadAll<GameObject>(Carpeta(tipo));
            modelos[tipo] = encontrados;
            Debug.Log("[AR] plantas " + tipo + ": " + encontrados.Length + " modelos en Resources/" + Carpeta(tipo));
        }
    }

    public int Cantidad(TipoSuperficie tipo) => modelos[tipo].Length;

    // Un modelo al azar para ese tipo, o null si la carpeta esta vacia.
    public GameObject Elegir(TipoSuperficie tipo, System.Random azar)
    {
        var lista = modelos[tipo];
        return lista.Length == 0 ? null : lista[azar.Next(lista.Length)];
    }
}
