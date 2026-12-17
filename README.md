# Jardín RA

Juego de realidad mixta para Meta Quest 3, hecho con Unity y OpenXR para la asignatura Sistemas Gráficos Interactivos (MEI, FIB-UPC).

Autores: Brandon Dukes y Adrià Galdón (grupo 17).

## Qué es

El jugador ve su habitación real a través del passthrough y cultiva plantas virtuales sobre las superficies reales, usando solo las manos. Las semillas se lanzan y se quedan en mesas, paredes o techo, y según la superficie brota un tipo de planta. Las plantas tienen sed: hay que regarlas y podarlas para que no se sequen. Con tres plantas secas se acaba la partida.

El juego usa:

- Passthrough y oclusión con la profundidad del entorno (las plantas quedan detrás de los objetos reales).
- Reconocimiento de la escena: la malla global de la sala (MR Utility Kit) y rayos contra la profundidad para saber si una superficie es suelo, mesa, pared o techo.
- Seguimiento de manos y gestos, sin mandos.
- Un menú en la palma de la mano izquierda para cambiar de herramienta, elegir planta y modificar los ajustes.

## Requisitos

- Unity 6000.5.0f1 (no hace falta actualizar la versión).
- Meta Quest 3 en modo desarrollador.
- Paquetes (se descargan solos al abrir el proyecto): Meta XR SDK 210 (Core, Interaction y MR Utility Kit), OpenXR, XR Hands 1.8.1 y glTFast.

## Cómo compilar y ejecutar

1. Abrir el proyecto con Unity 6000.5.0f1.
2. Abrir la escena `Assets/Scenes/MallaMRUK.unity`.
3. En File → Build Profiles, elegir Android y pulsar Switch Platform.
4. Conectar las gafas por USB, aceptar "Permitir depuración USB" y pulsar Build And Run.

Antes de jugar, hacer la configuración del espacio en las gafas (Ajustes → Espacio físico) en la sala donde se va a jugar, y tener las gafas conectadas a internet. La primera vez que se abre el juego hay que aceptar el permiso de datos espaciales.

## Cómo se juega

| Acción | Gesto |
| --- | --- |
| Abrir el menú | Mirar la palma de la mano izquierda abierta |
| Elegir una opción | Tocar la opción con el índice derecho y pellizcar |
| Lanzar una semilla | Pellizcar con la mano derecha, hacer el gesto de lanzar y soltar |
| Regar | Mano abierta con la palma hacia la planta |
| Podar | Gesto de tijeras (índice y corazón estirados) junto a la planta |
| Mover una planta | Apuntar, pellizcar, llevarla a otra superficie y soltar |
| Girar o escalar una planta | Con la planta cogida, girar la muñeca o pellizcar con las dos manos |
| Cambiar la planta de una superficie | Mirar la superficie y hacer pulgar arriba |

El menú tiene Semillas, Regar, Podar, Mover, Plantas y Ajustes. En Ajustes se cambian la dificultad, el tamaño de las plantas, la oclusión, el sonido, ver la malla de la sala y el tutorial. La primera vez que se juega, un tutorial explica los gestos.

## Estructura

- `Assets/Scenes/MallaMRUK.unity`: la escena del juego.
- `Assets/Scripts`: la lógica del juego (gestos, menú, semillas, plantas, oclusión, partida).
- `Assets/Resources/Plantas`: modelos 3D de las plantas (CC0, de Poly Pizza).
- `Assets/Resources/Fuentes`: fuentes del juego (SIL Open Font License).
- `docs`: documentación técnica más detallada.

## Créditos

Modelos de plantas de Quaternius e Isa Lousberg (CC0, poly.pizza). Fuentes Lilita One y Sniglet (Google Fonts, SIL OFL 1.1). Meta XR SDK de Meta.
