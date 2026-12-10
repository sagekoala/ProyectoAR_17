# Modelos de plantas a descargar

Plantas para el juego (rama `feat/juego`). Todas son de [Poly Pizza](https://poly.pizza) con
licencia **CC0** (dominio público: no hace falta atribución, pero se citan en el documento de
entrega). Licencia, autor y tamaño comprobados en la página de cada modelo el 10/12/2026.

## Qué descargar

En la página de cada modelo, botón **Download** → formato **GLB**. También vale el enlace
directo de la última columna.

| Guardar como | Modelo | Autor | Para | Página | GLB directo | Tamaño |
|---|---|---|---|---|---|---|
| `Flores.glb` | Flowers | Quaternius | suelo | [poly.pizza/m/NBUxHir6FJ](https://poly.pizza/m/NBUxHir6FJ) | [glb](https://static.poly.pizza/c25cb5dc-3cd3-470c-a08c-045af0c0fe3d.glb) | 364 KB |
| `ArbustoFlores.glb` | Bush with Flowers | Quaternius | suelo | [poly.pizza/m/U1ymDy8tbY](https://poly.pizza/m/U1ymDy8tbY) | [glb](https://static.poly.pizza/af83abca-9b41-4229-9652-e336a5f5eaba.glb) | 791 KB |
| `ArbustoBayas.glb` | Bush with Berries | Quaternius | suelo / mesa | [poly.pizza/m/TSbIxkDtxF](https://poly.pizza/m/TSbIxkDtxF) | [glb](https://static.poly.pizza/30a7c72d-c014-40c4-8e1d-aaa949ebc465.glb) | 45 KB |
| `CactusFlores.glb` | Cactus Flowers | Quaternius | mesa | [poly.pizza/m/Da39rzd54k](https://poly.pizza/m/Da39rzd54k) | [glb](https://static.poly.pizza/380be193-f268-4c87-9ad7-af1070f3448a.glb) | 45 KB |
| `Seta.glb` | Mushroom | Quaternius | pared | [poly.pizza/m/db1tjMhmiA](https://poly.pizza/m/db1tjMhmiA) | [glb](https://static.poly.pizza/c30dcc3b-c43d-4ce8-9b2d-6dd942b81fd7.glb) | 10 KB |
| `Pothos.glb` | Pothos Plant Medium | Isa Lousberg | techo (colgante) | [poly.pizza/m/7gVHXckx8I](https://poly.pizza/m/7gVHXckx8I) | [glb](https://static.poly.pizza/0a165074-66d3-4f7e-8ad5-31266c2ff6d0.glb) | 161 KB |

Total: unos 1,4 MB.

## Dónde ponerlos

`Assets/Resources/Plantas/`, con **exactamente** los nombres de la primera columna. El código
del juego los cargará por ese nombre (`Resources.Load<GameObject>("Plantas/Flores")`). Todo lo
que hay en `Resources/` entra en el build, así que solo estos ficheros.

## Paquete necesario: glTFast

Unity no importa `.glb` sin este paquete oficial de Unity:

1. *Window > Package Manager* → **+** → *Add package by name…*
2. Nombre: `com.unity.cloud.gltfast` — versión: `6.21.0` (la última en el registro de Unity el
   10/12/2026; pide Unity 6000.0 o superior).

## Por qué GLB y no FBX

En este repo los `.fbx`, `.obj` y `.png` van por Git LFS (ver `.gitattributes`); los `.glb` no,
así que se suben a Git sin necesitar LFS.

## Comprobar en el editor (sin verificar todavía)

- Cada `.glb` debe aparecer en el Project con un hijo de tipo modelo y poder arrastrarse a la
  escena.
- Que no salga rosa/magenta. Si sale, revisar los materiales que genera glTFast (deben usar un
  shader de URP).
- Si `Resources.Load<GameObject>` no devuelve el modelo, crear un prefab de cada uno con el
  mismo nombre en `Assets/Resources/Plantas/` y avisar para ajustar el código.

## Notas

- Desde la red de la empresa, kenney.nl, quaternius.com e itch.io salen bloqueadas (categoría
  "juegos"); poly.pizza sí funciona. Muchos modelos de Quaternius y Kenney están ahí sueltos.
- La lista de packs completos (Quaternius Stylized Nature MegaKit, Kenney Nature Kit) está en
  `docs/ASSETS.md` de la rama `feat/plantas`.
