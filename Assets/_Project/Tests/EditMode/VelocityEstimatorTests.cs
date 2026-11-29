using NUnit.Framework;
using ProyectoAR.Hands;
using UnityEngine;

namespace ProyectoAR.Tests
{
    public class VelocityEstimatorTests
    {
        const float k_Tolerance = 1e-4f;

        [Test]
        public void ZeroWithFewerThanTwoSamples()
        {
            var estimator = new VelocityEstimator(4);
            Assert.AreEqual(Vector3.zero, estimator.Velocity);
            estimator.AddSample(Vector3.one, 0f);
            Assert.AreEqual(Vector3.zero, estimator.Velocity);
        }

        [Test]
        public void ConstantVelocityIsRecovered()
        {
            var estimator = new VelocityEstimator(4);
            for (var i = 0; i < 4; i++)
                estimator.AddSample(new Vector3(2f, 0f, -1f) * (i * 0.1f), i * 0.1f);
            AssertVector(new Vector3(2f, 0f, -1f), estimator.Velocity);
        }

        [Test]
        public void OnlyRecentSamplesAreUsedOnceBufferIsFull()
        {
            var estimator = new VelocityEstimator(3);
            // Stationary at first, then moving at 1 m/s along X.
            estimator.AddSample(Vector3.zero, 0f);
            estimator.AddSample(Vector3.zero, 0.1f);
            estimator.AddSample(new Vector3(0.1f, 0f, 0f), 0.2f);
            estimator.AddSample(new Vector3(0.2f, 0f, 0f), 0.3f);
            estimator.AddSample(new Vector3(0.3f, 0f, 0f), 0.4f);
            AssertVector(new Vector3(1f, 0f, 0f), estimator.Velocity);
        }

        [Test]
        public void IdenticalTimestampsGiveZero()
        {
            var estimator = new VelocityEstimator(2);
            estimator.AddSample(Vector3.zero, 1f);
            estimator.AddSample(Vector3.one, 1f);
            Assert.AreEqual(Vector3.zero, estimator.Velocity);
        }

        [Test]
        public void ClearResetsSamples()
        {
            var estimator = new VelocityEstimator(2);
            estimator.AddSample(Vector3.zero, 0f);
            estimator.AddSample(Vector3.one, 1f);
            estimator.Clear();
            Assert.AreEqual(0, estimator.Count);
            Assert.AreEqual(Vector3.zero, estimator.Velocity);
        }

        static void AssertVector(Vector3 expected, Vector3 actual)
        {
            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(k_Tolerance), $"Expected {expected}, got {actual}");
        }
    }
}
