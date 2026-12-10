# Juego: mantener vivas las plantas

Rama `feat/juego`. Todo con las manos, sin mandos.

## Objetivo

Lanza semillas a la sala real para que brote una planta. Las plantas gastan agua y se ponen
marrones; si no las riegas se secan. Con **3 plantas secas** se acaba la partida. El marcador
(arriba) muestra plantas vivas, secas, el tiempo y lo que tiene la mano derecha.

## Controles

| Qué | Cómo | Script |
|---|---|---|
| Abrir el menú | Mira la palma de la mano **izquierda**: la rueda aparece delante de ti y se queda quieta | `MenuRadial` |
| Elegir en el menú | Lleva la punta del índice **derecho** hacia una opción (se ilumina) y pellizca con la derecha, o cierra la mano izquierda | `MenuRadial` |
| Lanzar semilla (modo Semilla) | Pellizco con la derecha para coger, suelta el pellizco al lanzar | `SeedThrower` |
| Regar (modo Regar) | Mano abierta con la palma hacia la planta (el dorso mira a tu cara) | `Regadera` |
| Podar (modo Podar) | Gesto de tijeras sobre la copa de un bonsái | `BonsaiCortador` |
| Cambiar la planta de una superficie (modo Auto) | Mira la superficie y haz pulgar arriba | `ControlSuperficies` |
| Nueva partida (tras el FIN) | Mira tu palma 1,5 s | `Partida` |

## Opciones del menú

- **Auto**: la planta depende de la superficie (bonsái en mesa, enredadera en paredes y techo,
  nada en el suelo; se cambia con pulgar arriba).
- **Bonsai**, **Enredadera**: plantas hechas con formas simples.
- **Flores**, **ArbustoFlores**, **ArbustoBayas**, **CactusFlores**, **Seta**, **Pothos**: solo
  aparecen si están sus modelos en `Assets/Resources/Plantas/` (ver `docs/PLANTAS.md`).
- **Regar**, **Podar**: cambian lo que hace la mano derecha.

## Qué se quitó en esta rama

Para centrarse en el juego, `feat/juego` no lleva nada de la malla de la sala:

- Fuera los scripts `MallaRespaldo`, `MallaProfundidad`, `AlinearSala`, `GuardarSala`,
  `EstadoSala` (texto amarillo), `ConfigurarMallaMRUK` y la sala guardada `SalaGafas.json`.
- En `MallaMRUK.unity`: el bloque *EffectMesh - Global Mesh* está desactivado, MRUK carga la sala
  solo del dispositivo (sin JSON) y el origen de seguimiento vuelve a *Floor Level*.
- Fuera los textos de depuración: `SurfaceProbe`, el texto de gestos y las etiquetas de las
  semillas. Los datos siguen en el log.

Las semillas siguen chocando con la sala real gracias a los rayos de profundidad
(`RealidadMeta`), que no dependen de la malla. Todo esto sigue en `base/malla-mruk`.

## Log (adb logcat)

`[AR] menu`, `[AR] planta`, `[AR] regando`, `[AR] partida`, `[AR] semilla`, `[AR] gesto`.
