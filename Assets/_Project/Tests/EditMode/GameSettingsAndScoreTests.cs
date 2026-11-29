using System;
using NUnit.Framework;
using ProyectoAR.Game;
using ProyectoAR.Settings;

namespace ProyectoAR.Tests
{
    public class GameSettingsTests
    {
        [Test]
        public void SettersClampToValidRange()
        {
            var settings = new GameSettings
            {
                GravityScale = 99f,
                Bounciness = -1f,
                SpawnInterval = 0f,
                MaxTargets = 100,
            };

            Assert.AreEqual(GameSettings.MaxGravityScale, settings.GravityScale);
            Assert.AreEqual(GameSettings.MinBounciness, settings.Bounciness);
            Assert.AreEqual(GameSettings.MinSpawnInterval, settings.SpawnInterval);
            Assert.AreEqual(GameSettings.MaxMaxTargets, settings.MaxTargets);
        }

        [Test]
        public void ChangedIsRaisedOnlyWhenValueChanges()
        {
            var settings = new GameSettings();
            var calls = 0;
            settings.Changed += _ => calls++;

            settings.GravityScale = settings.GravityScale;
            settings.RoomMeshVisible = settings.RoomMeshVisible;
            Assert.AreEqual(0, calls);

            settings.GravityScale = 0.5f;
            settings.RoomMeshVisible = !settings.RoomMeshVisible;
            settings.MaxTargets = settings.MaxTargets + 1;
            Assert.AreEqual(3, calls);
        }

        [Test]
        public void ValidateAlwaysNotifies()
        {
            var settings = new GameSettings();
            var calls = 0;
            settings.Changed += _ => calls++;
            settings.Validate();
            Assert.AreEqual(1, calls);
        }
    }

    public class ScoreTests
    {
        [Test]
        public void AddHitAccumulatesPointsAndHits()
        {
            var score = new Score();
            score.AddHit(1);
            score.AddHit(3);
            Assert.AreEqual(4, score.Value);
            Assert.AreEqual(2, score.TargetsHit);
        }

        [Test]
        public void ResetClearsAndNotifies()
        {
            var score = new Score();
            var notified = false;
            score.AddHit(2);
            score.Changed += _ => notified = true;
            score.Reset();
            Assert.AreEqual(0, score.Value);
            Assert.AreEqual(0, score.TargetsHit);
            Assert.IsTrue(notified);
        }

        [Test]
        public void NegativePointsAreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new Score().AddHit(-1));
        }
    }
}
