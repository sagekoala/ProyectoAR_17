# ProyectoAR_17 — Diseño (Idea A: magia con las manos)

> Entrega: **17/12/2026** (Racó) + presentación en clase.
> Plataforma: Unity 6000.5 · Meta Quest 3 · OpenXR · AR Foundation.

## 1. Concepto

El jugador lanza hechizos con las manos contra dianas que aparecen sobre las superficies
reales de la sala (paredes, mesas). Los proyectiles rebotan en el mesh real y quedan
ocultos detrás de los muebles. Un menú en la palma permite cambiar las reglas del juego.

**Loop de juego:** escanear sala → aparecen dianas en superficies reales → gesto para
invocar hechizo → lanzar → rebota en la sala → impacta diana → puntos → aparecen más.

## 2. Cobertura de la rúbrica

| Criterio | Peso | Cómo lo cubrimos |
|---|---|---|
| Passthrough + oclusión | 10% | Passthrough siempre activo. Oclusión de proyectiles y dianas por objetos reales (ver §5). |
| Escena real | 30% | Mesh de la sala con colliders (rebotes reales). Dianas solo en planos clasificados (pared/mesa). Impactos dejan marca sobre la superficie real. |
| Manos | 30% | Sin mandos. Gestos estáticos invocan hechizos distintos; agarrar y lanzar con la mano; gesto de palma abre el menú. |
| Controles | 20% | Menú en la palma: gravedad, rebote, ritmo de aparición, nº máx. de dianas, mostrar/ocultar mesh, activar/desactivar oclusión, reiniciar. |
| Cohesión | 10% | Todo forma un único loop; los ajustes del menú afectan a la física y a las dianas en tiempo real. |

## 3. Stack

Unity 6000.5.0f1 · URP · Android (IL2CPP, ARM64, Vulkan). Paquetes (versiones de la
plantilla Mixed Reality 3.0.0):

| Paquete | Versión | Para qué |
|---|---|---|
| `com.unity.xr.openxr` | 1.17.1 | Runtime OpenXR |
| `com.unity.xr.arfoundation` | 6.5.0 | Planos, mesh, cámara/passthrough |
| `com.unity.xr.meta-openxr` | 2.5.1 | Proveedor Meta Quest de AR Foundation |
| `com.unity.xr.hands` | 1.8.1 | Tracking de manos y formas de mano (gestos) |
| `com.unity.xr.interaction.toolkit` | 3.5.1 | Rig XR con manos (sample Hands Interaction Demo) |
| `com.unity.xr.management` | 4.6.0 | XR Plug-in Management |

Requisitos de Meta (documentación de Unity OpenXR: Meta 2.5):
- Passthrough: `ARCameraManager` en la cámara y fondo *Solid Color* con alfa 0.
- Planos, mesh y oclusión necesitan el permiso `com.oculus.permission.USE_SCENE`; sus
  managers deben estar desactivados hasta que el usuario lo concede.
- La oclusión por profundidad (`AROcclusionManager` + `ARShaderOcclusion`) solo afecta a
  materiales con shaders de oclusión (los de los samples de AR Foundation en GitHub).

## 4. Arquitectura

Todo el código propio está en `Assets/_Project`. Las dependencias van en una dirección:
`Game → Targets → Room`, `Spells → Hands, Settings, Targets`; nadie depende de `Game`.

```
Assets/_Project/
  Scripts/Runtime/              # ensamblado ProyectoAR.Runtime
    Settings/  GameSettings       ajustes en runtime (con límites y evento Changed)
               SettingsHub        dueño de los ajustes en la escena
               GravityApplier     ajuste de gravedad → Physics.gravity
    Room/      ScenePermissionGate  pide USE_SCENE y activa los managers AR
               RoomSurfaces       puntos aleatorios sobre planos clasificados
               Polygon2D          geometría pura (punto en polígono, muestreo)
               RoomMeshVisibility mesh de la sala: oclusión invisible ↔ visible
    Hands/     HandGestureDetector  una forma de mano en una mano + poses en mundo
               GestureHoldTracker   antirrebote del gesto (lógica pura)
               VelocityEstimator    velocidad de la palma (lógica pura)
    Spells/    SpellDefinition    datos del hechizo (ScriptableObject)
               SpellCaster        gesto → proyectil
               Projectile         física, vida, impacto con dianas
    Targets/   Target, TargetSpawner  dianas en paredes/mesas, con fallback
    Game/      Score, ScoreBoard  puntuación y marcador
  Scripts/Editor/MainSceneBuilder   genera escena, prefabs y materiales
  Shaders/     OcclusionDepthOnly, RoomMeshDebug
  Tests/EditMode/                   tests de la lógica pura
  Generated/   (lo crea MainSceneBuilder) materiales, prefabs, hechizos
  Scenes/Main.unity                 (lo crea MainSceneBuilder)
```

Reglas:
- **La escena se genera por código** (`ProyectoAR > Generar escena principal`), así se puede
  rehacer tras un `git pull` sin editarla a mano.
- **Nada se coloca en posiciones fijas**: las dianas salen de lo que detecta la sala
  (la presentación es en el aula, no en casa).
- **Fallback**: sin permiso, sin *Space Setup* o sin paredes/mesas, las dianas aparecen
  delante del jugador; el juego nunca se queda bloqueado.
- La UI no toca la física directamente: pasa por `GameSettings`.

## 5. Mecánicas en detalle

**Sala.** `ARMeshManager` instancia un prefab con `MeshCollider` por cada trozo de mesh →
los proyectiles rebotan en la geometría real. `ARPlaneManager` aporta la clasificación
(pared, mesa…) para colocar dianas.

**Oclusión (dos niveles).**
1. Hecho: el mesh de la sala usa un material que solo escribe profundidad → los objetos
   virtuales quedan ocultos tras paredes y muebles escaneados (estático).
2. Pendiente: oclusión por profundidad en tiempo real (`AROcclusionManager` +
   `ARShaderOcclusion`), que además oculta lo que se mueve; requiere shaders de oclusión.

**Gestos (formas de mano del sample Gestures de XR Hands).**

| Gesto | Acción | Estado |
|---|---|---|
| Puño cerrado | Bola de fuego en la palma; al abrir la mano se lanza con la velocidad de la mano | Hecho |
| Señalar (índice) | Orbe rebotador disparado desde la punta del índice | Hecho |
| Palma hacia arriba | Abrir/cerrar el menú | Pendiente |

Los proyectiles usan detección de colisiones continua para no atravesar el mesh.

**Dianas.** Aparecen en paredes y mesas (entre 1 y 6 m del jugador, separadas entre sí),
orientadas según la normal de la superficie. Al impactar: se encogen, desaparecen y suman
puntos al marcador, que sigue la vista del jugador con retraso.

**Menú (palma), pendiente.** Gravedad · rebote · ritmo de aparición · nº máx. dianas ·
mostrar mesh · reiniciar. Los ajustes ya existen en `GameSettings` y se pueden cambiar
desde el Inspector del objeto `Game` mientras tanto.

## 6. Reparto (2 personas)

- **Persona 1 — Sala:** `Room/`, `Targets/`, oclusión.
- **Persona 2 — Manos:** `Hands/`, `Spells/`, `UI/`.
- **Juntos:** base XR, `Settings/`, `Game/`, vídeo y documento.

Los módulos solo se tocan por sus interfaces públicas, así que se pueden desarrollar en
paralelo con pocos conflictos (evitad editar la misma escena a la vez: usad prefabs).

## 7. Calendario

| Hasta | Hito | "Hecho" significa |
|---|---|---|
| 03/12 | Base XR | Build en el Quest: passthrough + planos/mesh visibles + manos visibles |
| 10/12 | Loop jugable | Gestos invocan hechizos, rebotan en la sala, dianas en paredes, oclusión |
| 15/12 | Menú y pulido | Menú en la palma funcionando, vídeo grabado, documento redactado |
| 17/12 | Entrega | Zip con `Assets`, `Packages`, `ProjectSettings`, **`UserSettings`** |

Probar al menos en dos salas distintas y, si es posible, en el aula antes del día 17.

## 8. Notas de entrega

- El `.gitignore` excluye `UserSettings/`, pero la entrega la pide: incluirla en el zip.
- El documento debe incluir el disclaimer de fuentes externas (tutoriales, IA generativa).
