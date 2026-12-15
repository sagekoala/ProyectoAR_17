using System.Collections.Generic;
using UnityEngine;

// Caja orientada: centro, giro y media medida en cada eje. El Invernadero esta hecho de cajas asi
// (suelo, bancales, mesas, paredes, tejado) y los rayos chocan con ellas sin usar la fisica.
public struct Caja
{
    public Vector3 centro;
    public Quaternion giro;
    public Vector3 mitad;

    public Caja(Vector3 centro, Quaternion giro, Vector3 mitad)
    {
        this.centro = centro;
        this.giro = giro;
        this.mitad = mitad;
    }
}

// Calculos de la navegacion por el Invernadero (Navegacion e Invernadero). Sin estado y sin el
// SDK de Meta, para poder probarlos con tests de EditMode (Assets/Tests/EditMode).
// La navegacion mueve el invernadero alrededor de la cabeza en vez de mover el rig de la camara:
// para quien lo ve es lo mismo, y asi no se toca el seguimiento de Meta ni el anclaje de la sala.
public static class GeometriaNavegacion
{
    // Rayo contra una caja orientada. Solo cuenta si entra por fuera de la caja (un rayo que
    // empieza dentro no choca con ella) y a menos de 'alcance' metros. 'distancia' va en metros
    // aunque 'dir' no este normalizado; 'normal' es la de la cara por la que entra.
    public static bool RayoCaja(Vector3 origen, Vector3 dir, Caja caja, float alcance, out float distancia, out Vector3 normal)
    {
        distancia = 0f;
        normal = Vector3.up;
        if (dir.sqrMagnitude < 1e-12f) return false;
        dir.Normalize();

        Quaternion inversa = Quaternion.Inverse(caja.giro);
        Vector3 o = inversa * (origen - caja.centro);
        Vector3 d = inversa * dir;

        float entrada = float.NegativeInfinity;
        float salida = float.PositiveInfinity;
        int eje = -1;
        float signo = 0f;
        for (int i = 0; i < 3; i++)
        {
            float m = caja.mitad[i];
            if (Mathf.Abs(d[i]) < 1e-9f)
            {
                // Paralelo a estas caras: o pasa entre ellas o no toca la caja.
                if (o[i] < -m || o[i] > m) return false;
                continue;
            }
            float t1 = (-m - o[i]) / d[i];
            float t2 = (m - o[i]) / d[i];
            float s = -1f; // entra por la cara -m
            if (t1 > t2)
            {
                float tmp = t1; t1 = t2; t2 = tmp;
                s = 1f;    // entra por la cara +m
            }
            if (t1 > entrada) { entrada = t1; eje = i; signo = s; }
            if (t2 < salida) salida = t2;
            if (entrada > salida) return false;
        }
        if (eje < 0 || entrada < 0f || entrada > alcance) return false;

        Vector3 local = Vector3.zero;
        local[eje] = signo;
        distancia = entrada;
        normal = caja.giro * local;
        return true;
    }

    // La caja mas cercana que toca el rayo. -1 si ninguna a menos de 'alcance'.
    public static int RayoCajas(Vector3 origen, Vector3 dir, IReadOnlyList<Caja> cajas, float alcance,
                                out Vector3 punto, out Vector3 normal)
    {
        punto = Vector3.zero;
        normal = Vector3.up;
        int mejor = -1;
        float mejorDist = alcance;
        for (int i = 0; i < cajas.Count; i++)
        {
            if (!RayoCaja(origen, dir, cajas[i], mejorDist, out float d, out Vector3 n)) continue;
            mejor = i;
            mejorDist = d;
            normal = n;
        }
        if (mejor >= 0) punto = origen + dir.normalized * mejorDist;
        return mejor;
    }

    // Arco del salto: tiro parabolico desde 'origen' con 'velocidad' y gravedad hacia abajo. Guarda
    // en 'puntos' el recorrido hasta el choque (incluido) o hasta 'maxPasos' tramos de 'paso'
    // segundos. Devuelve la caja con la que choca, o -1.
    public static int Arco(Vector3 origen, Vector3 velocidad, float gravedad, float paso, int maxPasos,
                           IReadOnlyList<Caja> cajas, List<Vector3> puntos, out Vector3 punto, out Vector3 normal)
    {
        puntos.Clear();
        puntos.Add(origen);
        punto = origen;
        normal = Vector3.up;
        Vector3 antes = origen;
        for (int k = 1; k <= maxPasos; k++)
        {
            float t = k * paso;
            Vector3 ahora = origen + velocidad * t + Vector3.down * (0.5f * gravedad * t * t);
            Vector3 tramo = ahora - antes;
            float largo = tramo.magnitude;
            if (largo > 1e-6f)
            {
                int caja = RayoCajas(antes, tramo, cajas, largo, out Vector3 p, out Vector3 n);
                if (caja >= 0)
                {
                    puntos.Add(p);
                    punto = p;
                    normal = n;
                    return caja;
                }
            }
            puntos.Add(ahora);
            antes = ahora;
        }
        return -1;
    }

    // Nueva pose del mundo (la raiz del invernadero) para que 'destino' quede justo debajo de la
    // cabeza y la vista gire 'giroGrados' (positivo = hacia la derecha). El mundo se desplaza en
    // horizontal y gira al reves alrededor de la cabeza; la altura no cambia.
    public static void Teletransportar(Vector3 raizPos, Quaternion raizGiro, Vector3 cabeza, Vector3 destino,
                                       float giroGrados, out Vector3 nuevaPos, out Quaternion nuevoGiro)
    {
        Vector3 desplazamiento = cabeza - destino;
        desplazamiento.y = 0f;
        Vector3 pos = raizPos + desplazamiento;

        Quaternion vuelta = Quaternion.AngleAxis(-giroGrados, Vector3.up);
        Vector3 pivote = new Vector3(cabeza.x, pos.y, cabeza.z);
        nuevaPos = pivote + vuelta * (pos - pivote);
        nuevoGiro = vuelta * raizGiro;
    }

    // Lo que se mueve el mundo al tirar de el: lo mismo que la mano, en horizontal, por 'ganancia'.
    // Al traer la mano hacia ti el mundo viene contigo, asi que avanzas.
    public static Vector3 Arrastre(Vector3 manoAntes, Vector3 manoAhora, float ganancia)
    {
        Vector3 d = (manoAhora - manoAntes) * ganancia;
        d.y = 0f;
        return d;
    }

    // Velocidad que queda tras 'dt' segundos de frenado exponencial ('tau' = tiempo de frenado).
    public static Vector3 Inercia(Vector3 velocidad, float dt, float tau)
    {
        if (tau <= 0f) return Vector3.zero;
        return velocidad * Mathf.Exp(-dt / tau);
    }

    // Correccion (en coordenadas locales del invernadero, solo x y z) que devuelve 'local' al
    // rectangulo [min, max]. Cero si ya esta dentro.
    public static Vector3 MantenerDentro(Vector3 local, Vector2 min, Vector2 max)
    {
        float x = Mathf.Clamp(local.x, min.x, max.x);
        float z = Mathf.Clamp(local.z, min.y, max.y);
        return new Vector3(x - local.x, 0f, z - local.z);
    }

    // true si el punto (coordenadas locales) esta en el rectangulo [min, max] y fuera de la planta
    // de todas las cajas de 'obstaculos', agrandadas 'margen' metros. Para saber donde se puede
    // estar de pie.
    public static bool PuntoLibre(Vector3 local, Vector2 min, Vector2 max, IReadOnlyList<Caja> obstaculos, float margen)
    {
        if (local.x < min.x || local.x > max.x || local.z < min.y || local.z > max.y) return false;
        for (int i = 0; i < obstaculos.Count; i++)
        {
            Caja c = obstaculos[i];
            Vector3 p = Quaternion.Inverse(c.giro) * (local - c.centro);
            if (Mathf.Abs(p.x) <= c.mitad.x + margen && Mathf.Abs(p.z) <= c.mitad.z + margen) return false;
        }
        return true;
    }

    // Curva suave de 0 a 1 (empieza y acaba despacio) para los viajes del mapa.
    public static float Suave(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
