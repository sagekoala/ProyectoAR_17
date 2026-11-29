# ProyectoAR_17

Aplicación de realidad mixta para Meta Quest 3 (Unity 6000.5 + OpenXR + AR Foundation):
se lanzan hechizos con gestos de la mano contra dianas que aparecen en las paredes y mesas
reales; los proyectiles rebotan en el mesh escaneado de la sala y quedan ocultos tras los
muebles. Diseño completo en [docs/DISENO.md](docs/DISENO.md).

## Puesta en marcha

1. Abrir el proyecto con **Unity 6000.5.0f1** (plataforma Android).
2. Menú **ProyectoAR > Generar escena principal**. Crea `Assets/_Project/Scenes/Main.unity`,
   sus prefabs/materiales en `Assets/_Project/Generated/` y la pone la primera en Build Profiles.
   Volver a ejecutarlo tras cada `git pull` que cambie la escena. `Generated/` y `Scenes/`
   no se suben a git (están en `.gitignore`): se regeneran siempre desde el código.
3. En el Quest 3: tener hecho el *Space Setup* (Ajustes > Espacio físico).
4. *Build And Run*. La primera vez la app pide permiso de **datos espaciales**: aceptarlo,
   sin él no hay planos ni mesh (el juego funciona igualmente con dianas delante del jugador).

## Cómo se juega

| Gesto | Efecto |
|---|---|
| Cerrar el puño | Aparece una bola de fuego en la mano; abrir la mano mientras se mueve la lanza |
| Señalar con el índice | Dispara un orbe que rebota por la sala |

Los ajustes (gravedad, rebote, ritmo y número de dianas, mostrar el mesh de la sala) están
en el componente `SettingsHub` del objeto **Game**; el menú en la palma está pendiente.

## Tests

*Window > General > Test Runner > EditMode > Run All*. Cubren la lógica pura (antirrebote de
gestos, velocidad de la mano, geometría de planos, ajustes y puntuación).

## Estructura

```
Assets/_Project/Scripts/Runtime   código del juego (ensamblado ProyectoAR.Runtime)
Assets/_Project/Scripts/Editor    generador de la escena
Assets/_Project/Shaders           shaders del mesh de la sala (oclusión / debug)
Assets/_Project/Tests/EditMode    tests
docs/                             diseño
```
