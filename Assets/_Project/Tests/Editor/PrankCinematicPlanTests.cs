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
            Assert.AreEqual(PrankShot.None, PrankCinematicPlan.ShotAt(-0.1f, 1.8f, 1.9f, 4f));
            Assert.AreEqual(PrankShot.Close, PrankCinematicPlan.ShotAt(0f, 1.8f, 1.9f, 4f));
            Assert.AreEqual(PrankShot.Close, PrankCinematicPlan.ShotAt(1.79f, 1.8f, 1.9f, 4f));
            Assert.AreEqual(PrankShot.Medium, PrankCinematicPlan.ShotAt(1.8f, 1.8f, 1.9f, 4f));
            Assert.AreEqual(PrankShot.Medium, PrankCinematicPlan.ShotAt(3.69f, 1.8f, 1.9f, 4f));
            Assert.AreEqual(PrankShot.Wide, PrankCinematicPlan.ShotAt(3.7f, 1.8f, 1.9f, 4f));
            Assert.AreEqual(PrankShot.Out, PrankCinematicPlan.ShotAt(7.7f, 1.8f, 1.9f, 4f));
            Assert.AreEqual(7.7f, PrankCinematicPlan.Length(1.8f, 1.9f, 4f), 1e-5f);
            Assert.AreEqual(1.8f, PrankCinematicPlan.ShotStart(PrankShot.Medium, 1.8f, 1.9f, 4f), 1e-5f);
            Assert.AreEqual(3.7f, PrankCinematicPlan.ShotStart(PrankShot.Wide, 1.8f, 1.9f, 4f), 1e-5f);
            Assert.AreEqual(7.7f, PrankCinematicPlan.ShotStart(PrankShot.Out, 1.8f, 1.9f, 4f), 1e-5f);
        }

        [Test]
        public void NegativeLengthsCountAsZero()
        {
            Assert.AreEqual(5.9f, PrankCinematicPlan.Length(-1f, 1.9f, 4f), 1e-5f);
            Assert.AreEqual(PrankShot.Medium, PrankCinematicPlan.ShotAt(0f, -1f, 1.9f, 4f));
            Assert.AreEqual(PrankShot.Out, PrankCinematicPlan.ShotAt(0f, 0f, 0f, 0f));
        }

        [Test]
        public void TheCamperRunsJustBeforeTheWideShot()
        {
            var wide = PrankCinematicPlan.ShotStart(PrankShot.Wide, PrankCinematicPlan.CloseSeconds, PrankCinematicPlan.MediumSeconds,
                PrankCinematicPlan.WideSeconds);
            Assert.Less(PrankCinematicPlan.ChaseStartSeconds, wide);
            Assert.Greater(PrankCinematicPlan.ChaseStartSeconds, wide - 0.5f, "he stands there while the bees arrive");
        }

        [Test]
        public void MovesStartAndStopAtRest()
        {
            Assert.AreEqual(0f, PrankCinematicPlan.SmootherStep(0f));
            Assert.AreEqual(1f, PrankCinematicPlan.SmootherStep(1f));
            Assert.AreEqual(0.5f, PrankCinematicPlan.SmootherStep(0.5f), 1e-5f);
            // Barely moving right after the start and right before the end (no jerk).
            Assert.Less(PrankCinematicPlan.SmootherStep(0.05f), 0.002f);
            Assert.Greater(PrankCinematicPlan.SmootherStep(0.95f), 0.998f);
            Assert.AreEqual(0f, PrankCinematicPlan.Progress(1f, 2f, 1f), "not started yet");
            Assert.AreEqual(1f, PrankCinematicPlan.Progress(5f, 2f, 1f), "finished");
            Assert.AreEqual(1f, PrankCinematicPlan.Progress(2f, 2f, 0f), "no time: done at once");
            Assert.AreEqual(0.5f, PrankCinematicPlan.Fade(2.5f, 2f, 1f, 1f, 0f), 1e-5f);
        }

        [Test]
        public void HeRunsFromSideToSide()
        {
            Assert.AreEqual(1, PrankCinematicPlan.ChaseSide(0));
            Assert.AreEqual(-1, PrankCinematicPlan.ChaseSide(1));
            Assert.AreEqual(1, PrankCinematicPlan.ChaseSide(2));
            Assert.AreEqual(-1, PrankCinematicPlan.ChaseSide(7));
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
