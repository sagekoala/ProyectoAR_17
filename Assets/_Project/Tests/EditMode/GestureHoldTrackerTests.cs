using NUnit.Framework;
using ProyectoAR.Hands;

namespace ProyectoAR.Tests
{
    public class GestureHoldTrackerTests
    {
        [Test]
        public void NotPerformedBeforeHoldTimeElapses()
        {
            var tracker = new GestureHoldTracker(0.2f);
            Assert.AreEqual(GestureTransition.None, tracker.Update(true, 0f));
            Assert.AreEqual(GestureTransition.None, tracker.Update(true, 0.1f));
            Assert.IsFalse(tracker.IsPerformed);
        }

        [Test]
        public void PerformedOnceAfterHoldTime()
        {
            var tracker = new GestureHoldTracker(0.2f);
            tracker.Update(true, 0f);
            Assert.AreEqual(GestureTransition.Performed, tracker.Update(true, 0.25f));
            Assert.AreEqual(GestureTransition.None, tracker.Update(true, 0.5f));
            Assert.IsTrue(tracker.IsPerformed);
        }

        [Test]
        public void EndedWhenReleasedAfterPerformed()
        {
            var tracker = new GestureHoldTracker(0.2f);
            tracker.Update(true, 0f);
            tracker.Update(true, 0.3f);
            Assert.AreEqual(GestureTransition.Ended, tracker.Update(false, 0.4f));
            Assert.IsFalse(tracker.IsPerformed);
        }

        [Test]
        public void ReleaseBeforePerformedRaisesNothingAndRestartsTimer()
        {
            var tracker = new GestureHoldTracker(0.2f);
            tracker.Update(true, 0f);
            Assert.AreEqual(GestureTransition.None, tracker.Update(false, 0.1f));
            tracker.Update(true, 0.15f);
            Assert.AreEqual(GestureTransition.None, tracker.Update(true, 0.3f), "Hold time must restart after a release.");
            Assert.AreEqual(GestureTransition.Performed, tracker.Update(true, 0.36f));
        }

        [Test]
        public void ZeroHoldTimePerformsImmediately()
        {
            var tracker = new GestureHoldTracker(0f);
            Assert.AreEqual(GestureTransition.Performed, tracker.Update(true, 1f));
        }

        [Test]
        public void NegativeHoldTimeIsClampedToZero()
        {
            Assert.AreEqual(0f, new GestureHoldTracker(-1f).MinimumHoldTime);
        }
    }
}
