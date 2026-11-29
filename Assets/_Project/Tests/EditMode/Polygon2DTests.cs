using NUnit.Framework;
using ProyectoAR.Room;
using UnityEngine;

namespace ProyectoAR.Tests
{
    public class Polygon2DTests
    {
        static readonly Vector2[] k_Square =
        {
            new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f),
        };

        // An L shape: the square [0,2]x[0,2] minus its top-right quadrant [1,2]x[1,2].
        static readonly Vector2[] k_LShape =
        {
            new Vector2(0f, 0f), new Vector2(2f, 0f), new Vector2(2f, 1f),
            new Vector2(1f, 1f), new Vector2(1f, 2f), new Vector2(0f, 2f),
        };

        [Test]
        public void ContainsPointsInsideConvexPolygon()
        {
            Assert.IsTrue(Polygon2D.Contains(k_Square, Vector2.zero));
            Assert.IsTrue(Polygon2D.Contains(k_Square, new Vector2(0.9f, -0.9f)));
        }

        [Test]
        public void RejectsPointsOutside()
        {
            Assert.IsFalse(Polygon2D.Contains(k_Square, new Vector2(1.5f, 0f)));
            Assert.IsFalse(Polygon2D.Contains(k_Square, new Vector2(0f, -2f)));
        }

        [Test]
        public void HandlesConcavePolygons()
        {
            Assert.IsTrue(Polygon2D.Contains(k_LShape, new Vector2(0.5f, 1.5f)));
            Assert.IsFalse(Polygon2D.Contains(k_LShape, new Vector2(1.5f, 1.5f)));
        }

        [Test]
        public void DegeneratePolygonsContainNothing()
        {
            Assert.IsFalse(Polygon2D.Contains(null, Vector2.zero));
            Assert.IsFalse(Polygon2D.Contains(new[] { Vector2.zero, Vector2.one }, Vector2.zero));
        }

        [Test]
        public void SampledPointsAreInsideAndRespectMargin()
        {
            var random = new System.Random(1234);
            for (var i = 0; i < 100; i++)
            {
                Assert.IsTrue(Polygon2D.TrySamplePoint(k_LShape, 0.1f, random, 32, out var point));
                Assert.IsTrue(Polygon2D.Contains(k_LShape, point), $"{point} is outside the polygon");
                Assert.That(point.x, Is.InRange(0.1f, 1.9f));
                Assert.That(point.y, Is.InRange(0.1f, 1.9f));
            }
        }

        [Test]
        public void SamplingFailsWhenMarginIsLargerThanPolygon()
        {
            Assert.IsFalse(Polygon2D.TrySamplePoint(k_Square, 1.5f, new System.Random(1), 32, out _));
        }
    }
}
