using BetterTogether.Bot.Logic;
using NUnit.Framework;

namespace BetterTogether.Tests
{
    public class PrankCinematicPlanTests
    {
        [Test]
        public void PlaysOnlyWhenEnabledSeenLiveAndCameraFree()
        {
            Assert.IsTrue(PrankCinematicPlan.ShouldPlay(true, true, false));
            Assert.IsFalse(PrankCinematicPlan.ShouldPlay(false, true, false), "prank without a cinematic");
            Assert.IsFalse(PrankCinematicPlan.ShouldPlay(true, false, false), "late joiner: no replay");
            Assert.IsFalse(PrankCinematicPlan.ShouldPlay(true, true, true), "another cinematic owns the camera");
        }

        [Test]
        public void ShotsFollowEachOther()
        {
            Assert.AreEqual(PrankShot.None, PrankCinematicPlan.ShotAt(-0.1f, 1.6f, 2f));
            Assert.AreEqual(PrankShot.Impact, PrankCinematicPlan.ShotAt(0f, 1.6f, 2f));
            Assert.AreEqual(PrankShot.Impact, PrankCinematicPlan.ShotAt(1.59f, 1.6f, 2f));
            Assert.AreEqual(PrankShot.Aftermath, PrankCinematicPlan.ShotAt(1.6f, 1.6f, 2f));
            Assert.AreEqual(PrankShot.Aftermath, PrankCinematicPlan.ShotAt(3.5f, 1.6f, 2f));
            Assert.AreEqual(PrankShot.Out, PrankCinematicPlan.ShotAt(3.6f, 1.6f, 2f));
            Assert.AreEqual(3.6f, PrankCinematicPlan.Length(1.6f, 2f), 1e-5f);
        }

        [Test]
        public void NegativeLengthsCountAsZero()
        {
            Assert.AreEqual(2f, PrankCinematicPlan.Length(-1f, 2f), 1e-5f);
            Assert.AreEqual(PrankShot.Aftermath, PrankCinematicPlan.ShotAt(0f, -1f, 2f));
            Assert.AreEqual(PrankShot.Out, PrankCinematicPlan.ShotAt(0f, 0f, 0f));
        }

        [Test]
        public void SkipWaitsForTheHit()
        {
            Assert.IsFalse(PrankCinematicPlan.CanSkip(0.3f, 0.6f));
            Assert.IsTrue(PrankCinematicPlan.CanSkip(0.6f, 0.6f));
        }

        [Test]
        public void SwarmLeavesOneAfterAnother()
        {
            Assert.AreEqual(0f, PrankCinematicPlan.LaunchDelay(0, 10, 0.9f));
            Assert.AreEqual(0.9f, PrankCinematicPlan.LaunchDelay(9, 10, 0.9f), 1e-5f);
            Assert.AreEqual(0.5f, PrankCinematicPlan.LaunchDelay(5, 11, 1f), 1e-5f);
            Assert.AreEqual(0f, PrankCinematicPlan.LaunchDelay(3, 1, 1f), "a single bee leaves at once");
            Assert.AreEqual(0.9f, PrankCinematicPlan.LaunchDelay(50, 10, 0.9f), 1e-5f, "clamped to the last one");
        }

        [Test]
        public void SplatOvershootsThenSettles()
        {
            Assert.AreEqual(0f, PrankCinematicPlan.Splat(0f));
            Assert.AreEqual(1f, PrankCinematicPlan.Splat(1f));
            var peak = 0f;
            for (var k = 0f; k < 1f; k += 0.01f)
                peak = System.Math.Max(peak, PrankCinematicPlan.Splat(k));
            Assert.Greater(peak, 1.05f, "it should pop past its size");
            Assert.Less(peak, 1.4f);
        }

        [Test]
        public void SwarmFollowsTheSameAtAnyFrameRate()
        {
            Assert.AreEqual(0f, PrankCinematicPlan.FollowFactor(0f, 3f));
            Assert.AreEqual(0f, PrankCinematicPlan.FollowFactor(0.1f, 0f));
            // Two frames of 1/60 s close the same gap as one of 1/30 s.
            var twoFrames = 1f - (1f - PrankCinematicPlan.FollowFactor(1f / 60f, 3.5f)) * (1f - PrankCinematicPlan.FollowFactor(1f / 60f, 3.5f));
            Assert.AreEqual(PrankCinematicPlan.FollowFactor(1f / 30f, 3.5f), twoFrames, 1e-5f);
            Assert.Less(PrankCinematicPlan.FollowFactor(10f, 3.5f), 1.0001f);
        }

        [Test]
        public void JetArcPeaksHalfway()
        {
            Assert.AreEqual(0f, PrankCinematicPlan.Arc(0f, 0.3f));
            Assert.AreEqual(0f, PrankCinematicPlan.Arc(1f, 0.3f));
            Assert.AreEqual(0.3f, PrankCinematicPlan.Arc(0.5f, 0.3f), 1e-5f);
            Assert.Less(PrankCinematicPlan.Arc(0.25f, 0.3f), 0.3f);
        }
    }
}
