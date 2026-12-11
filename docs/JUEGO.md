# Juego: mantener vivas las plantas

Rama `feat/juego`. Todo con las manos, sin mandos.

## Objetivo

Lanza semillas a la sala real para que brote una planta. Las plantas gastan agua y se ponen
marrones; si no las riegas se secan. Con **3 plantas secas** se acaba la partida. El marcador
(arriba) muestra plantas vivas, secas, el tiempo y lo que tiene la mano derecha.

Cada planta bebe distinto (`Sed.RitmoDe`): el cactus casi nada (x0,45), la seta mucho (x1,4),
flores y enredadera algo más (x1,2). Podar cualquier planta le quita algo de sed (+15 % de agua por corte). La
dificultad de Ajustes cambia lo que tarda en secarse una planta normal: 70 s, 45 s o 30 s.

## Controles

| Qué | Cómo | Script |
|---|---|---|
| Abrir el menú | Mira la palma de la mano **izquierda** abierta (basta con 3 dedos estirados): la rueda aparece **encima de la palma**, de cara a ti, y sigue a la mano (más despacio mientras apuntas) | `MenuRadial` |
| Elegir en el menú | Lleva la punta del índice **derecho** hacia una opción (se ilumina) y pellizca con la derecha. Cuenta lo que apuntabas antes de juntar los dedos; si el índice sale de la rueda o se pierde la mano un momento (0,6 s), la opción sigue iluminada. Un pellizco = una elección | `MenuRadial` |
| Cerrar el menú | **Gira** la mano izquierda (margen de 0,35 s), **sácala de la vista** (1,5 s; 3 s si estabas apuntando, porque la mano derecha suele taparla), haz **puño** con ella (no cuenta mientras apuntas) o pellizca en el **centro** (menú principal). Cerrar no elige nada | `MenuRadial` |
| Submenú de plantas | En el menú, apunta a **Plantas >** y pellizca. La rueda se ve un 30 % más grande (tiene más opciones). Pellizcar en el centro vuelve atrás | `MenuRadial` |
| Ajustes | En el menú, **Ajustes >**. Cada pellizco pasa al valor siguiente y el menú sigue abierto | `MenuRadial`, `Ajustes` |
| Lanzar semilla (modo Semilla) | Pellizco con la derecha para coger, suelta el pellizco al lanzar | `SeedThrower` |
| Regar (modo Regar) | Mano abierta con la palma hacia la planta (el dorso mira a tu cara) | `Regadera` |
| Podar (modo Podar) | Con el menú cerrado, gesto de tijeras (índice y corazón estirados, anular y meñique doblados) a menos de 12 cm de una planta: el bonsái pierde la copa tocada, la enredadera se corta por ese tramo y los modelos se recortan un poco. Todo vuelve a crecer y caen unas hojas | `Podadora` |
| Cambiar la planta de una superficie (modo Auto) | Mira la superficie y haz pulgar arriba | `ControlSuperficies` |
| Nueva partida (tras el FIN) | Mira tu palma 1,5 s | `Partida` |

## Opciones del menú

**Menú principal (acciones, con iconos):**

- **Semillas** (icono de semilla, verde): la mano derecha lanza la planta elegida.
- **Regar** (gota, azul) y **Podar** (tijeras, naranja): cambian lo que hace la mano derecha.
- **Plantas >** (brote): abre el submenú de plantas.
- **Ajustes >** (engranaje): abre el submenú de ajustes.

**Submenú de plantas (con una miniatura 3D girando de cada una):**

- **Auto**: la planta depende de la superficie (bonsái en mesa, enredadera en paredes y techo,
  nada en el suelo; se cambia con pulgar arriba).
- **Bonsai**, **Enredadera**: plantas hechas con formas simples.
- **Flores**, **Arbusto florido**, **Arbusto de bayas**, **Cactus**, **Seta**, **Pothos**: solo
  aparecen si están sus modelos en `Assets/Resources/Plantas/` (ver `docs/PLANTAS.md`).

Elegir una planta deja la mano en modo Semillas. El centro de la rueda muestra lo que se está
apuntando (en las plantas, si beben poco o mucho) o, si no, lo que tiene la mano.

**Submenú de ajustes** (cada uno muestra su valor debajo del nombre):

| Ajuste | Valores | Qué hace |
|---|---|---|
| Dificultad | Fácil / Normal / Difícil | Segundos hasta secarse: 70 / 45 / 30 |
| Escala | Pequeñas / Normales / Grandes | x0,6 / x1 / x1,6, también las ya plantadas |
| Oclusión | Dura (por defecto) / No / Suave | Cómo se esconde lo virtual detrás de lo real. La suave tiene bordes más bonitos pero hace una pasada extra cada frame y va más lenta, sobre todo por Link. "(sala)" = no llega profundidad y tapa la malla de la sala; "(sin prof.)" = no hay ni profundidad ni sala, no se esconde nada |
| Manos tapan | Sí / No | Si las manos reales esconden lo virtual. Por defecto No, para ver la semilla entre los dedos |
| Ver sala | Sí / No | Enseña la malla de la sala de MRUK (`EffectMesh - Global Mesh`), si las gafas dan la sala (`Sala`) |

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
- **Sin profundidad** (por Link, o mientras arranca), tapa la **malla de la sala** de MRUK: `Sala`
  la pinta con `Resources/OcluyeSala` (*ProyectoAR/OcluyeSala*), que no se ve pero escribe
  profundidad, así que lo que queda detrás de una mesa o pared no se dibuja. La malla se empuja
  3 cm hacia atrás para no comerse la base de las plantas. Necesita que haya sala (por Link sí).
- Para saber qué está pasando: en *Ajustes*, el valor de *Oclusión* dice "(sala)" o "(sin prof.)"
  si no llega profundidad, y el log muestra `[AR] oclusion: profundidad lista …` (con el estado
  de las palabras clave de los shaders) y `[AR] sala: Ocluye/Visible/Oculta`.

## Qué se quitó en esta rama

Para centrarse en el juego, `feat/juego` no lleva nada de la malla de la sala:

- Fuera los scripts `MallaRespaldo`, `MallaProfundidad`, `AlinearSala`, `GuardarSala`,
  `EstadoSala` (texto amarillo), `ConfigurarMallaMRUK` y la sala guardada `SalaGafas.json`.
- En `MallaMRUK.unity`: el bloque *EffectMesh - Global Mesh* está desactivado, MRUK carga la sala
  solo del dispositivo (sin JSON) y el origen de seguimiento vuelve a *Floor Level*. Al arrancar,
  `Sala` lo activa oculto para **Ver sala** y para tapar sin profundidad.
- Fuera los textos de depuración: `SurfaceProbe`, el texto de gestos y las etiquetas de las
  semillas. Los datos siguen en el log.

Las semillas siguen chocando con la sala real gracias a los rayos de profundidad
(`RealidadMeta`), que no dependen de la malla. Todo esto sigue en `base/malla-mruk`.

## Log (adb logcat)

`[AR] menu`, `[AR] planta`, `[AR] regando`, `[AR] partida`, `[AR] semilla`, `[AR] gesto`,
`[AR] oclusion`, `[AR] sala`, `[AR] ajustes`, `[AR] poda`.

Para saber por qué algo no responde:

- Cada pellizco con el menú abierto escribe `[AR] menu: pellizco -> <opción>` con la posición del
  índice en la rueda, o `pellizco ignorado (no se solto el anterior)`. Si sale `-> nada`, el
  índice no estaba sobre la rueda; si no sale ninguna línea, las gafas no vieron el pellizco.
- Cada gesto de tijeras que no corta nada escribe `[AR] poda:` con el motivo (otro modo, o ninguna
  planta lo bastante cerca).

Los logs muy frecuentes (cada cambio de gesto, el vuelo de las semillas, la mano cada 2 s y el
riego cada segundo) están apagados por defecto: en el editor, miles de líneas en la consola hacen
que el Play vaya cada vez más lento. Para verlos, `Registro.Detallado = true` en
`Assets/Scripts/Registro.cs`.
