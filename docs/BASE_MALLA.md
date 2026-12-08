# Base: malla de la sala con Building Blocks (Meta XR SDK)

Rama de base para el juego. Escena `Assets/Scenes/MallaLink.unity` con:

- `[BuildingBlock] Camera Rig` (OVRManager, manos)
- `[BuildingBlock] Passthrough`
- `[BuildingBlock] MR Utility Kit` (fuente de datos: dispositivo, carga la sala al empezar)
- `[BuildingBlock] EffectMesh` (`GLOBAL_MESH`, material propio `Assets/Malla/MallaRoja.mat`: rejilla de rombos roja)
- `[BuildingBlock] Cube` (objeto de prueba para coger con la mano)

`EstadoSala.cs` escribe delante de la vista (texto amarillo) y en el log si ha llegado la sala y la malla global.

Los scripts del juego estan aparcados en `Assets/Scripts~` (Unity ignora las carpetas que acaban en `~`).
Se vuelven a meter cuando la base funcione.

## Configuracion que importa

- Paquetes: Meta XR Core, Interaction y MR Utility Kit **209.0.0**.
- OpenXR (Android): las funciones de Unity `Meta Quest: Session / Camera / Planes / Meshing / Anchors /
  Raycasts / Occlusion / Bounding Boxes` estan **desactivadas**. Si se activan, se pelean con el SDK de Meta
  (pantalla azul, passthrough pausado).
- `Assets/Oculus/OculusProjectConfig.asset`: manos, Scene y Passthrough soportados.
- `Assets/Plugins/Android/AndroidManifest.xml`: permisos `USE_SCENE`, `USE_ANCHOR_API`, `HAND_TRACKING`, passthrough.

## Primera vez en el PC del lab

1. `git fetch` y `git checkout base/malla-link`. Abrir Unity y esperar a que descargue los paquetes de Meta.
2. Si pregunta **Enable Meta XR Feature Set**: **Yes**. Telemetria: **Withhold**.
3. `Meta > Tools > Project Setup Tool`: **Fix All**. Si propone *On-tile post-processing*, marcarla **Ignore**.
4. Comprobar en `Project Settings > XR Plug-in Management > OpenXR` (Android) que `Meta XR Feature` esta activo y
   `Meta Quest: Session` y `Meta Quest: Occlusion` siguen desactivados.
5. Abrir `MallaLink`. Build Profiles: solo `MallaLink` marcada. Build And Run.

## Que mirar

- Texto amarillo: `Sala: ... | malla global SI` -> la malla roja deberia verse sobre paredes, suelo y muebles.
- `MRUK: esperando sala...` todo el rato -> las gafas no dan la sala a la app (mirar `UNTRUSTED` en el log).
- Antes de probar: en las gafas, `Configuracion > Espacio fisico > Configuracion del espacio` hecha en esta sala.
