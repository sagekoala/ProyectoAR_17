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
| Submenú de plantas | En el menú, apunta a **Plantas >** y pellizca (o quédate encima un momento). Pellizcar en el centro vuelve atrás | `MenuRadial` |
| Lanzar semilla (modo Semilla) | Pellizco con la derecha para coger, suelta el pellizco al lanzar | `SeedThrower` |
| Regar (modo Regar) | Mano abierta con la palma hacia la planta (el dorso mira a tu cara) | `Regadera` |
| Podar (modo Podar) | Gesto de tijeras sobre la copa de un bonsái | `BonsaiCortador` |
| Cambiar la planta de una superficie (modo Auto) | Mira la superficie y haz pulgar arriba | `ControlSuperficies` |
| Nueva partida (tras el FIN) | Mira tu palma 1,5 s | `Partida` |

## Opciones del menú

**Menú principal (acciones, con iconos):**

- **Semillas** (icono de semilla, verde): la mano derecha lanza la planta elegida.
- **Regar** (gota, azul) y **Podar** (tijeras, naranja): cambian lo que hace la mano derecha.
- **Plantas >** (brote): abre el submenú de plantas.

**Submenú de plantas (con una miniatura 3D girando de cada una):**

- **Auto**: la planta depende de la superficie (bonsái en mesa, enredadera en paredes y techo,
  nada en el suelo; se cambia con pulgar arriba).
- **Bonsai**, **Enredadera**: plantas hechas con formas simples.
- **Flores**, **Arbusto florido**, **Arbusto de bayas**, **Cactus**, **Seta**, **Pothos**: solo
  aparecen si están sus modelos en `Assets/Resources/Plantas/` (ver `docs/PLANTAS.md`).

Elegir una planta deja la mano en modo Semillas. El centro de la rueda muestra lo que se está
apuntando o, si no, lo que tiene la mano.

## Oclusión

Las plantas, semillas y gotas se esconden detrás de los objetos reales usando la profundidad del
entorno de Meta (Depth API):

- `Oclusion.cs` crea el `EnvironmentDepthManager` del SDK cuando el XR ya está en marcha.
- `Assets/Shaders/Oclusion.shader` (*ProyectoAR/Oclusion*): luz de URP más las macros de oclusión
  del SDK. Lo usa `SeedMat` (semillas, gotas, bonsái, enredadera); los modelos descargados se
  pasan a él al plantarlos (`Oclusion.Convertir`, copia color y textura).
- Requisitos que pide el Project Setup Tool de Meta: features de OpenXR **Meta Quest: Occlusion**
  y **Meta Quest: Session** (activadas para Android y PC), Vulkan, *Single Pass Instanced* y
  permiso de escena.
- Por Link hace falta además activar *Spatial Data over Meta Quest Link* en la app de Link del PC.
  Sin profundidad, todo se pinta normal (sin oclusión).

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

`[AR] menu`, `[AR] planta`, `[AR] regando`, `[AR] partida`, `[AR] semilla`, `[AR] gesto`,
`[AR] oclusion`.
