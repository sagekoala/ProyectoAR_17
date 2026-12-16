using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Invernadero virtual: el segundo lugar del juego, en realidad virtual. Se elige en el menu
// (Moverse > Lugar). Al entrar:
//  - Se construye (la primera vez) un invernadero de 8 x 14 m con bancales, mesas, paredes y
//    tejado de cristal, un cielo y hierba alrededor. Es mas grande que una habitacion, asi que para
//    recorrerlo hace falta Navegacion.
//  - Se apaga el passthrough (OVRPassthroughLayer) y la oclusion con la profundidad real, y la
//    malla de la sala deja de tapar (Sala).
//  - Empieza una partida nueva: cada lugar es un jardin distinto.
// Las semillas, el modo Mover y las plantas usan Rayo(), que aqui choca con las cajas del
// invernadero (GeometriaNavegacion) en vez de con la profundidad real (ver RealidadMeta.Rayo).
// Navegar no mueve la camara: mueve la raiz del invernadero alrededor de ti (las plantas
// plantadas aqui cuelgan de ella, ver Adoptar). Al salir se vuelve a la sala real con passthrough.
// Log: [AR] invernadero
public static class Invernadero
{
    public const float Ancho = 8f;          // x
    public const float Largo = 14f;         // z
    public const float AltoPared = 2.5f;
    public const float AltoCumbrera = 3.6f;
    const float MargenInterior = 0.35f;     // lo mas cerca de una pared que te deja la navegacion
    const float Alcance = 30f;
    const float Grueso = 0.03f;             // media del grosor de paredes y tejado
    const float Viga = 0.07f;
    const float RadioCielo = 60f;

    // Donde apareces al entrar, mirando por el pasillo (+Z).
    public static readonly Vector3 Entrada = new Vector3(0f, 0f, -Largo / 2f + 1.3f);

    static readonly Color ColorSuelo = new Color(0.62f, 0.6f, 0.55f);
    static readonly Color ColorTierra = new Color(0.3f, 0.2f, 0.13f);
    static readonly Color ColorMadera = new Color(0.5f, 0.34f, 0.2f);
    static readonly Color ColorMesa = new Color(0.58f, 0.42f, 0.27f);
    static readonly Color ColorMarco = new Color(0.9f, 0.92f, 0.9f);
    static readonly Color ColorMaceta = new Color(0.74f, 0.4f, 0.24f);
    static readonly Color ColorHierba = new Color(0.36f, 0.55f, 0.28f);
    static readonly Color ColorCristal = new Color(0.78f, 0.92f, 0.88f, 0.13f);
    static readonly Color CieloArriba = new Color(0.36f, 0.6f, 0.9f, 1f);
    static readonly Color CieloHorizonte = new Color(0.86f, 0.92f, 0.95f, 1f);

    // Pieza del plano del invernadero, para dibujar la maqueta del Mapa.
    public struct PiezaMapa
    {
        public Caja caja;
        public Color color;
    }

    public static bool Activo { get; private set; }
    public static Transform Raiz { get; private set; }
    // Se ha cambiado de lugar (SeedThrower quita las semillas del lugar anterior, Navegacion se para).
    public static event Action LugarCambiado;

    public static Vector2 InteriorMin => new Vector2(-Ancho / 2f + MargenInterior, -Largo / 2f + MargenInterior);
    public static Vector2 InteriorMax => new Vector2(Ancho / 2f - MargenInterior, Largo / 2f - MargenInterior);
    // Bancales y mesas: no se puede saltar encima de ellos.
    public static IReadOnlyList<Caja> Obstaculos => obstaculos;
    public static IReadOnlyList<PiezaMapa> Plano => plano;
    public static IReadOnlyList<Caja> Solidos => solidos;

    static readonly List<Caja> solidos = new List<Caja>();
    static readonly List<Caja> obstaculos = new List<Caja>();
    static readonly List<PiezaMapa> plano = new List<PiezaMapa>();
    static readonly List<Behaviour> passthroughApagado = new List<Behaviour>();
    static Material opaco;
    static MaterialPropertyBlock bloque;

    // ---------- entrar y salir ----------

    public static void Cambiar()
    {
        if (Activo) Salir();
        else Entrar();
    }

    static void Entrar()
    {
        var cam = Camera.main;
        if (cam == null)
        {
            Debug.LogWarning("[AR] invernadero: no hay camara, no se puede entrar");
            return;
        }
        if (Raiz == null) Construir();

        Activo = true;
        Raiz.gameObject.SetActive(true);
        AlInicio(cam.transform);
        Passthrough(false);
        Oclusion.Refrescar();
        EmpezarPartida();
        Sonidos.Sonar(Sonido.Lugar);
        Debug.Log("[AR] invernadero: dentro (passthrough apagado, " + solidos.Count + " superficies)");
        LugarCambiado?.Invoke();
    }

    static void Salir()
    {
        Activo = false;
        if (Raiz != null) Raiz.gameObject.SetActive(false);
        Passthrough(true);
        Oclusion.Refrescar();
        EmpezarPartida();
        Sonidos.Sonar(Sonido.Lugar);
        Debug.Log("[AR] invernadero: de vuelta en la sala real");
        LugarCambiado?.Invoke();
    }

    // Cada lugar es un jardin distinto. Si el Tutorial esta en marcha, las plantas siguen sin secarse.
    static void EmpezarPartida()
    {
        Partida.NuevaPartida();
        if (Tutorial.Activo) Sed.Pausada = true;
    }

    // Coloca el invernadero para que estes en la Entrada mirando por el pasillo.
    public static void VolverALaEntrada()
    {
        var cam = Camera.main;
        if (!Activo || cam == null) return;
        AlInicio(cam.transform);
        Debug.Log("[AR] invernadero: de vuelta a la entrada");
    }

    static void AlInicio(Transform cabeza)
    {
        Vector3 adelante = GeometriaManipulacion.AdelanteHorizontal(cabeza.forward, cabeza.up);
        Quaternion giro = Quaternion.LookRotation(adelante, Vector3.up);
        Vector3 pie = new Vector3(cabeza.position.x, RealidadMeta.AlturaSuelo, cabeza.position.z);
        Raiz.SetPositionAndRotation(pie - giro * Entrada, giro);
    }

    // Apaga (o vuelve a encender) las capas de passthrough de la escena. Solo se encienden las que
    // se apagaron aqui. Aunque alguna siguiera encendida, el cielo es opaco y la tapa.
    static void Passthrough(bool encender)
    {
        if (encender)
        {
            foreach (var capa in passthroughApagado) if (capa != null) capa.enabled = true;
            passthroughApagado.Clear();
            return;
        }
        var capas = UnityEngine.Object.FindObjectsByType<OVRPassthroughLayer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var capa in capas)
        {
            if (!capa.enabled) continue;
            capa.enabled = false;
            passthroughApagado.Add(capa);
        }
        if (capas.Length == 0) Debug.Log("[AR] invernadero: no hay OVRPassthroughLayer en la escena");
    }

    // ---------- consultas (coordenadas del mundo) ----------

    // Lo que se planta en el invernadero se mueve con el: cuelga de su raiz.
    public static void Adoptar(GameObject go)
    {
        if (Activo && go != null && Raiz != null) go.transform.SetParent(Raiz, true);
    }

    // Rayo contra las superficies del invernadero. Normal hacia fuera de la superficie.
    public static bool Rayo(Vector3 origen, Vector3 dir, out Vector3 punto, out Vector3 normal)
    {
        punto = Vector3.zero;
        normal = Vector3.up;
        if (Raiz == null) return false;
        Vector3 o = Raiz.InverseTransformPoint(origen);
        Vector3 d = Raiz.InverseTransformDirection(dir);
        if (GeometriaNavegacion.RayoCajas(o, d, solidos, Alcance, out Vector3 p, out Vector3 n) < 0) return false;
        punto = Raiz.TransformPoint(p);
        normal = Raiz.TransformDirection(n);
        return true;
    }

    // Arco del salto contra el invernadero. 'puntos' sale en coordenadas del mundo.
    public static bool Arco(Vector3 origen, Vector3 velocidad, float gravedad, float paso, int maxPasos,
                            List<Vector3> puntos, out Vector3 punto, out Vector3 normal)
    {
        punto = origen;
        normal = Vector3.up;
        puntos.Clear();
        if (Raiz == null) return false;
        Vector3 o = Raiz.InverseTransformPoint(origen);
        Vector3 v = Raiz.InverseTransformDirection(velocidad);
        int caja = GeometriaNavegacion.Arco(o, v, gravedad, paso, maxPasos, solidos, puntos, out Vector3 p, out Vector3 n);
        for (int i = 0; i < puntos.Count; i++) puntos[i] = Raiz.TransformPoint(puntos[i]);
        if (caja < 0) return false;
        punto = Raiz.TransformPoint(p);
        normal = Raiz.TransformDirection(n);
        return true;
    }

    // Se puede estar de pie aqui: suelo del invernadero, lejos de paredes, bancales y mesas.
    public static bool SueloLibre(Vector3 punto)
    {
        if (Raiz == null) return false;
        Vector3 local = Raiz.InverseTransformPoint(punto);
        return local.y < 0.2f && GeometriaNavegacion.PuntoLibre(local, InteriorMin, InteriorMax, obstaculos, 0.15f);
    }

    // Mueve el mundo y te mantiene dentro del invernadero (no atraviesas las paredes navegando;
    // andando de verdad si se puede salir).
    public static void Colocar(Vector3 posicion, Quaternion giro, Vector3 cabeza)
    {
        if (Raiz == null) return;
        Raiz.SetPositionAndRotation(posicion, giro);
        Vector3 local = Raiz.InverseTransformPoint(cabeza);
        Vector3 correccion = GeometriaNavegacion.MantenerDentro(local, InteriorMin, InteriorMax);
        if (correccion.sqrMagnitude > 0f) Raiz.position -= Raiz.rotation * correccion;
    }

    // ---------- construccion ----------

    static void Construir()
    {
        Raiz = new GameObject("Invernadero").transform;
        UnityEngine.Object.DontDestroyOnLoad(Raiz.gameObject);
        opaco = Resources.Load<Material>("SeedMat");
        if (opaco == null) Debug.LogError("[AR] invernadero: falta Resources/SeedMat, no se vera el invernadero");
        bloque = new MaterialPropertyBlock();

        float mx = Ancho / 2f, mz = Largo / 2f;

        // Suelo.
        Solido(new Vector3(0f, -0.05f, 0f), Quaternion.identity, new Vector3(mx, 0.05f, mz), ColorSuelo, true, false);

        // Bancales de tierra a los dos lados, con borde de madera.
        float xBancal = mx - 0.85f;
        float zBancal = 0.3f;
        var mitadBancal = new Vector3(0.55f, 0.225f, mz - 0.9f);
        foreach (float lado in new[] { -1f, 1f })
        {
            var c = new Vector3(lado * xBancal, mitadBancal.y, zBancal);
            Solido(c, Quaternion.identity, mitadBancal, ColorTierra, true, true);
            Borde(c + Vector3.up * mitadBancal.y, mitadBancal, ColorMadera);
        }

        // Mesas de cultivo en el centro, con dos pasillos a los lados.
        foreach (float z in new[] { -2f, 2.6f })
        {
            var tablero = new Vector3(0f, 0.78f, z);
            var mitadTablero = new Vector3(0.6f, 0.03f, 1f);
            Solido(tablero, Quaternion.identity, mitadTablero, ColorMesa, true, true);
            foreach (float px in new[] { -0.52f, 0.52f })
                foreach (float pz in new[] { -0.92f, 0.92f })
                    Visual(new Vector3(px, 0.375f, z + pz), Quaternion.identity, new Vector3(0.03f, 0.375f, 0.03f), ColorMadera);
            Maceta(new Vector3(-0.35f, 0.81f, z + 0.75f));
            Maceta(new Vector3(0.35f, 0.81f, z - 0.75f));
        }

        // Paredes y tejado: chocan (cristal), pero se dibujan aparte como cristal.
        float yPared = AltoPared / 2f;
        foreach (float lado in new[] { -1f, 1f })
        {
            Solido(new Vector3(lado * mx, yPared, 0f), Quaternion.identity, new Vector3(Grueso, yPared, mz), Color.clear, false, false);
            Solido(new Vector3(0f, yPared, lado * mz), Quaternion.identity, new Vector3(mx, yPared, Grueso), Color.clear, false, false);
        }
        float subida = AltoCumbrera - AltoPared;
        float largoFaldon = Mathf.Sqrt(mx * mx + subida * subida);
        float angulo = Mathf.Atan2(subida, mx) * Mathf.Rad2Deg;
        foreach (float lado in new[] { -1f, 1f })
        {
            var centro = new Vector3(lado * mx / 2f, (AltoPared + AltoCumbrera) / 2f, 0f);
            // Faldon izquierdo: sube hacia +X (giro positivo en Z); el derecho, al reves.
            var giro = Quaternion.Euler(0f, 0f, -lado * angulo);
            Solido(centro, giro, new Vector3(largoFaldon / 2f, Grueso, mz), Color.clear, false, false);
        }

        Cristales(mx, mz);
        Estructura(mx, mz);
        Letrero(mz);
        Exterior();
        Raiz.gameObject.SetActive(false);
    }

    // Caja que choca con los rayos. 'dibujar' = con su cubo opaco; 'obstaculo' = no se salta encima.
    static void Solido(Vector3 centro, Quaternion giro, Vector3 mitad, Color color, bool dibujar, bool obstaculo)
    {
        var caja = new Caja(centro, giro, mitad);
        solidos.Add(caja);
        if (obstaculo) obstaculos.Add(caja);
        if (!dibujar) return;
        Visual(centro, giro, mitad, color);
        plano.Add(new PiezaMapa { caja = caja, color = color });
    }

    // Cubo opaco sin colision.
    static void Visual(Vector3 centro, Quaternion giro, Vector3 mitad, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        UnityEngine.Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(Raiz, false);
        go.transform.localPosition = centro;
        go.transform.localRotation = giro;
        go.transform.localScale = mitad * 2f;
        Pintar(go.GetComponent<Renderer>(), color);
    }

    static void Pintar(Renderer r, Color color)
    {
        if (opaco == null) { r.enabled = false; return; }
        r.sharedMaterial = opaco;
        r.GetPropertyBlock(bloque);
        bloque.SetColor("_BaseColor", color);
        r.SetPropertyBlock(bloque);
    }

    // Viga entre dos puntos (locales).
    static void Barra(Vector3 a, Vector3 b, float grosor, Color color)
    {
        Vector3 d = b - a;
        if (d.sqrMagnitude < 1e-8f) return;
        // Para los postes verticales, 'arriba' no puede ser Vector3.up (LookRotation no lo admite).
        Vector3 arriba = Mathf.Abs(d.normalized.y) > 0.99f ? Vector3.forward : Vector3.up;
        Visual((a + b) * 0.5f, Quaternion.LookRotation(d, arriba), new Vector3(grosor / 2f, grosor / 2f, d.magnitude / 2f), color);
    }

    // Listones de madera alrededor de la parte de arriba de un bancal.
    static void Borde(Vector3 arriba, Vector3 mitad, Color color)
    {
        const float g = 0.05f;
        float y = arriba.y + g / 2f;
        Barra(new Vector3(arriba.x - mitad.x, y, arriba.z - mitad.z), new Vector3(arriba.x - mitad.x, y, arriba.z + mitad.z), g, color);
        Barra(new Vector3(arriba.x + mitad.x, y, arriba.z - mitad.z), new Vector3(arriba.x + mitad.x, y, arriba.z + mitad.z), g, color);
        Barra(new Vector3(arriba.x - mitad.x, y, arriba.z - mitad.z), new Vector3(arriba.x + mitad.x, y, arriba.z - mitad.z), g, color);
        Barra(new Vector3(arriba.x - mitad.x, y, arriba.z + mitad.z), new Vector3(arriba.x + mitad.x, y, arriba.z + mitad.z), g, color);
    }

    static void Maceta(Vector3 baseLocal)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        UnityEngine.Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(Raiz, false);
        go.transform.localScale = new Vector3(0.16f, 0.07f, 0.16f); // el cilindro mide 2 de alto
        go.transform.localPosition = baseLocal + Vector3.up * 0.07f;
        Pintar(go.GetComponent<Renderer>(), ColorMaceta);
    }

    // Postes, vigas y marco de la puerta (blancos, como un invernadero de verdad).
    static void Estructura(float mx, float mz)
    {
        for (float z = -mz; z <= mz + 0.01f; z += 2f)
        {
            foreach (float lado in new[] { -1f, 1f })
            {
                var pie = new Vector3(lado * mx, 0f, z);
                var alero = new Vector3(lado * mx, AltoPared, z);
                Barra(pie, alero, Viga, ColorMarco);
                Barra(alero, new Vector3(0f, AltoCumbrera, z), Viga * 0.8f, ColorMarco);
            }
        }
        foreach (float lado in new[] { -1f, 1f })
        {
            Barra(new Vector3(lado * mx, AltoPared, -mz), new Vector3(lado * mx, AltoPared, mz), Viga, ColorMarco);
            Barra(new Vector3(lado * mx, 0.02f, -mz), new Vector3(lado * mx, 0.02f, mz), Viga, ColorMarco);
            Barra(new Vector3(-mx, AltoPared, lado * mz), new Vector3(mx, AltoPared, lado * mz), Viga, ColorMarco);
            foreach (float x in new[] { -2f, 2f })
                Barra(new Vector3(x, 0f, lado * mz), new Vector3(x, AltoPared + SubidaEn(x, mx), lado * mz), Viga * 0.8f, ColorMarco);
        }
        Barra(new Vector3(0f, AltoCumbrera, -mz), new Vector3(0f, AltoCumbrera, mz), Viga, ColorMarco);
        // Puerta en la pared de la entrada.
        Barra(new Vector3(-0.6f, 0f, -mz), new Vector3(-0.6f, 2.1f, -mz), Viga, ColorMarco);
        Barra(new Vector3(0.6f, 0f, -mz), new Vector3(0.6f, 2.1f, -mz), Viga, ColorMarco);
        Barra(new Vector3(-0.6f, 2.1f, -mz), new Vector3(0.6f, 2.1f, -mz), Viga, ColorMarco);
    }

    // Altura del tejado sobre el alero en la posicion x.
    static float SubidaEn(float x, float mx) => (AltoCumbrera - AltoPared) * (1f - Mathf.Abs(x) / mx);

    // Paredes y tejado de cristal: una sola malla translucida (material del menu, color por vertice).
    static void Cristales(float mx, float mz)
    {
        var v = new List<Vector3>();
        var c = new List<Color>();
        var t = new List<int>();
        float h = AltoPared, k = AltoCumbrera;
        foreach (float lado in new[] { -1f, 1f })
        {
            Cuadro(v, c, t, new Vector3(lado * mx, 0f, -mz), new Vector3(lado * mx, 0f, mz), new Vector3(lado * mx, h, mz), new Vector3(lado * mx, h, -mz));
            Cuadro(v, c, t, new Vector3(-mx, 0f, lado * mz), new Vector3(mx, 0f, lado * mz), new Vector3(mx, h, lado * mz), new Vector3(-mx, h, lado * mz));
            Triangulo(v, c, t, new Vector3(-mx, h, lado * mz), new Vector3(mx, h, lado * mz), new Vector3(0f, k, lado * mz));
            Cuadro(v, c, t, new Vector3(lado * mx, h, -mz), new Vector3(lado * mx, h, mz), new Vector3(0f, k, mz), new Vector3(0f, k, -mz));
        }
        var malla = new Mesh { name = "Cristales" };
        malla.SetVertices(v);
        malla.SetColors(c);
        malla.SetUVs(0, Lisos(v.Count));
        malla.SetTriangles(t, 0);
        malla.RecalculateBounds();
        Translucido("Cristales", malla, -1);
    }

    static void Cuadro(List<Vector3> v, List<Color> c, List<int> t, Vector3 a, Vector3 b, Vector3 d, Vector3 e)
    {
        int i = v.Count;
        v.Add(a); v.Add(b); v.Add(d); v.Add(e);
        for (int k = 0; k < 4; k++) c.Add(ColorCristal);
        t.Add(i); t.Add(i + 1); t.Add(i + 2);
        t.Add(i); t.Add(i + 2); t.Add(i + 3);
    }

    static void Triangulo(List<Vector3> v, List<Color> c, List<int> t, Vector3 a, Vector3 b, Vector3 d)
    {
        int i = v.Count;
        v.Add(a); v.Add(b); v.Add(d);
        for (int k = 0; k < 3; k++) c.Add(ColorCristal);
        t.Add(i); t.Add(i + 1); t.Add(i + 2);
    }

    // uv (0,5; 0,5) en todos los vertices: relleno liso en el shader del menu.
    static List<Vector2> Lisos(int n)
    {
        var uv = new List<Vector2>(n);
        for (int i = 0; i < n; i++) uv.Add(new Vector2(0.5f, 0.5f));
        return uv;
    }

    // Objeto con el material translucido del menu. 'cola' >= 0 cambia su orden de dibujo.
    static void Translucido(string nombre, Mesh malla, int cola)
    {
        var mat = Resources.Load<Material>("MenuRadial");
        if (mat == null)
        {
            Debug.LogError("[AR] invernadero: falta Resources/MenuRadial, no se veran " + nombre);
            return;
        }
        var go = new GameObject(nombre);
        go.transform.SetParent(Raiz, false);
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        var r = go.AddComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (cola >= 0) r.sharedMaterial = new Material(mat) { name = nombre, renderQueue = cola };
        else r.sharedMaterial = mat;
    }

    // Cartel de madera encima de la puerta, por dentro.
    static void Letrero(float mz)
    {
        var centro = new Vector3(0f, 2.35f, -mz + 0.08f);
        Visual(centro, Quaternion.identity, new Vector3(0.75f, 0.14f, 0.02f), ColorMadera);
        var texto = new GameObject("Letrero").AddComponent<TextMeshPro>();
        Letras.Aplicar(texto, Letra.Titulo);
        texto.transform.SetParent(Raiz, false);
        // El texto mira hacia -Z; se gira para que se lea desde dentro.
        texto.transform.localPosition = centro + new Vector3(0f, 0f, 0.025f);
        texto.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        texto.rectTransform.sizeDelta = new Vector2(1.4f, 0.26f);
        texto.enableAutoSizing = true;
        texto.fontSizeMax = 2f;
        texto.fontSizeMin = 0.5f;
        texto.alignment = TextAlignmentOptions.Center;
        texto.color = new Color(1f, 0.96f, 0.85f);
        texto.text = "INVERNADERO";
    }

    // Cielo (una esfera con degradado que se dibuja antes que todo) y hierba hasta el horizonte.
    static void Exterior()
    {
        // Hierba: un disco grande.
        const int lados = 48;
        const float radioHierba = 55f;
        var v = new List<Vector3> { new Vector3(0f, -0.02f, 0f) };
        var t = new List<int>();
        for (int i = 0; i <= lados; i++)
        {
            float a = i * 2f * Mathf.PI / lados;
            v.Add(new Vector3(Mathf.Sin(a) * radioHierba, -0.02f, Mathf.Cos(a) * radioHierba));
            if (i > 0) { t.Add(0); t.Add(i); t.Add(i + 1); }
        }
        var hierba = new Mesh { name = "Hierba" };
        hierba.SetVertices(v);
        hierba.SetTriangles(t, 0);
        hierba.RecalculateNormals();
        hierba.RecalculateBounds();
        var go = new GameObject("Hierba");
        go.transform.SetParent(Raiz, false);
        go.AddComponent<MeshFilter>().sharedMesh = hierba;
        var r = go.AddComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Pintar(r, ColorHierba);

        // Cielo: esfera por dentro, azul arriba y claro en el horizonte. Cola 1000 (fondo): se dibuja
        // antes que lo opaco y no escribe profundidad, asi que todo lo demas queda delante.
        const int paralelos = 12, meridianos = 24;
        var vc = new List<Vector3>();
        var cc = new List<Color>();
        var tc = new List<int>();
        for (int p = 0; p <= paralelos; p++)
        {
            float alt = Mathf.Lerp(-0.25f, 1f, p / (float)paralelos) * Mathf.PI / 2f;
            Color col = Color.Lerp(CieloHorizonte, CieloArriba, Mathf.Clamp01(Mathf.Sin(alt) * 1.6f));
            for (int m = 0; m <= meridianos; m++)
            {
                float az = m * 2f * Mathf.PI / meridianos;
                vc.Add(new Vector3(Mathf.Cos(alt) * Mathf.Sin(az), Mathf.Sin(alt), Mathf.Cos(alt) * Mathf.Cos(az)) * RadioCielo);
                cc.Add(col);
                if (p > 0 && m > 0)
                {
                    int a = p * (meridianos + 1) + m;
                    int b = a - 1;
                    int d = a - (meridianos + 1);
                    int e = d - 1;
                    tc.Add(e); tc.Add(b); tc.Add(a);
                    tc.Add(e); tc.Add(a); tc.Add(d);
                }
            }
        }
        var cielo = new Mesh { name = "Cielo" };
        cielo.SetVertices(vc);
        cielo.SetColors(cc);
        cielo.SetUVs(0, Lisos(vc.Count));
        cielo.SetTriangles(tc, 0);
        cielo.RecalculateBounds();
        Translucido("Cielo", cielo, 1000);
    }
}
