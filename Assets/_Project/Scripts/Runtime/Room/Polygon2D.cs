using System.Collections.Generic;
using UnityEngine;

namespace ProyectoAR.Room
{
    /// <summary>Pure geometry helpers for plane boundaries (plane-space XZ polygons).</summary>
    public static class Polygon2D
    {
        /// <summary>
        /// Even-odd point-in-polygon test. Returns false for polygons with fewer than 3 vertices.
        /// </summary>
        public static bool Contains(IReadOnlyList<Vector2> polygon, Vector2 point)
        {
            if (polygon == null || polygon.Count < 3)
                return false;

            var inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                var a = polygon[i];
                var b = polygon[j];
                var crosses = (a.y > point.y) != (b.y > point.y);
                if (crosses && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }

            return inside;
        }

        /// <summary>
        /// Samples a random point inside the polygon by rejection inside its bounding box,
        /// shrunk by <paramref name="margin"/> so the point keeps some distance from the edges.
        /// Returns false if no point was found within <paramref name="maxAttempts"/>.
        /// </summary>
        public static bool TrySamplePoint(IReadOnlyList<Vector2> polygon, float margin, System.Random random,
            int maxAttempts, out Vector2 point)
        {
            point = default;
            if (polygon == null || polygon.Count < 3 || random == null)
                return false;

            var min = polygon[0];
            var max = polygon[0];
            for (var i = 1; i < polygon.Count; i++)
            {
                min = Vector2.Min(min, polygon[i]);
                max = Vector2.Max(max, polygon[i]);
            }

            min += Vector2.one * margin;
            max -= Vector2.one * margin;
            if (min.x > max.x || min.y > max.y)
                return false;

            for (var attempt = 0; attempt < maxAttempts; attempt++)
            {
                var candidate = new Vector2(
                    Mathf.Lerp(min.x, max.x, (float)random.NextDouble()),
                    Mathf.Lerp(min.y, max.y, (float)random.NextDouble()));
                if (Contains(polygon, candidate))
                {
                    point = candidate;
                    return true;
                }
            }

            return false;
        }
    }
}
