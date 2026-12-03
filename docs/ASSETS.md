# Assets externos

Lista de assets candidatos para las plantas y el sonido, y registro de lo que se usa
(para el disclaimer de fuentes externas del documento de entrega).

## Dónde van

| Carpeta | Qué poner | Cuándo sale |
|---|---|---|
| `Assets/Resources/Plantas/Suelo/` | flores, arbustos, setas | la semilla cae en suelo o mesa |
| `Assets/Resources/Plantas/Pared/` | hiedra, hojas, setas de repisa (crecen **hacia fuera** de la pared) | cae en una pared |
| `Assets/Resources/Plantas/Techo/` | plantas colgantes | cae en el techo |
| `Assets/Resources/Sonidos/Brote.wav` (u `.ogg`) | sonido corto tipo "pop" | cada vez que brota una planta (opcional) |

- Vale el `.fbx` tal cual o un prefab. El tamaño y el pivote no importan: `Jardin` escala
  cada modelo a ~30 cm en su lado mayor y lo apoya por la base.
- Si una carpeta está vacía, sale una planta hecha con primitivas (funciona sin descargar nada).
- Copiad **solo los modelos que vayáis a usar** (y sus texturas), no el pack entero: todo lo
  que hay en `Resources/` entra en el build. Los `.fbx`, `.png`, `.wav` y `.ogg` van por Git LFS
  (ya configurado en `.gitattributes`).
- Al importar, comprobad en el editor que el material no sale rosa/magenta. Si sale, en el
  Inspector del modelo: *Materials > Extract Materials* y poner el shader *Universal Render
  Pipeline/Lit*.

## Candidatos

| Asset | Licencia | Qué tiene | Notas |
|---|---|---|---|
| [Quaternius — Stylized Nature MegaKit](https://quaternius.com/packs/stylizednaturemegakit.html) ([itch.io](https://quaternius.itch.io/stylized-nature-megakit)) | CC0 | ~116 modelos, 35 plantas y flores, 40 árboles; FBX, OBJ, glTF | **Recomendado.** La versión Standard es gratis (zip de ~99 MB); Pro y Source son de pago voluntario. |
| [Kenney — Nature Kit](https://kenney.nl/assets/nature-kit) | CC0 | ~330 objetos de naturaleza (árboles, rocas, plantas…) | Estilo low-poly muy simple. Revisar en la página qué formatos trae. |
| [Kenney — Impact Sounds](https://kenney.nl/assets/impact-sounds) | CC0 | 130 sonidos de impacto | Para `Sonidos/Brote`. |
| [Unity Asset Store — Simple Low-Poly Decorative Plant Assets](https://assetstore.unity.com/packages/3d/vegetation/simple-low-poly-decora-tive-plant-assets-252714) | Licencia estándar del Asset Store | 14 plantas, gratis | No he podido confirmar si es compatible con URP. |

Con CC0 no hace falta atribución, pero igualmente hay que citarlos en el documento de entrega.

## Usados en el proyecto

_(Rellenar al añadir cada asset: nombre, autor, enlace, licencia y qué ficheros se copiaron.)_

| Asset | Autor | Enlace | Licencia | Ficheros |
|---|---|---|---|---|
