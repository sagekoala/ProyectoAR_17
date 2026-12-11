// Logs de depuracion muy frecuentes: cada cambio de gesto, el vuelo de cada semilla, el estado de
// la mano cada 2 s y el riego cada segundo. Estan apagados por defecto porque en el editor (Play
// por Link) miles de lineas en la consola hacen que todo vaya cada vez mas lento, y montar esos
// textos cada frame genera basura para el recolector. Los eventos importantes ([AR] menu, planta,
// partida, oclusion, sala, poda...) se registran siempre. Para depurar gestos o semillas, poner
// Detallado a true.
public static class Registro
{
    public static readonly bool Detallado = false;
}
