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
        [Test]
        public void HitStopSlowsThenEasesBack()
        {
            Assert.AreEqual(1f, PrankCinematicPlan.ShowRate(-0.01f, 0.12f, 0.2f, 0.15f), 1e-5f, "before the hit");
            Assert.AreEqual(0.15f, PrankCinematicPlan.ShowRate(0f, 0.12f, 0.2f, 0.15f), 1e-5f, "on the hit");
            Assert.AreEqual(0.15f, PrankCinematicPlan.ShowRate(0.11f, 0.12f, 0.2f, 0.15f), 1e-5f);
            var mid = PrankCinematicPlan.ShowRate(0.22f, 0.12f, 0.2f, 0.15f);
            Assert.Greater(mid, 0.15f);
            Assert.Less(mid, 1f);
            Assert.AreEqual(1f, PrankCinematicPlan.ShowRate(0.4f, 0.12f, 0.2f, 0.15f), 1e-5f, "back to normal");
            Assert.AreEqual(1f, PrankCinematicPlan.ShowRate(0.05f, 0f, 0f, 0.15f), 1e-5f, "off");
            Assert.AreEqual(0f, PrankCinematicPlan.ShowRate(0.05f, 0.1f, 0.1f, -2f), 1e-5f, "rate clamped");
        }

        [Test]
        public void ZoomPunchRisesAndReleases()
        {
            Assert.AreEqual(0f, PrankCinematicPlan.Punch(-0.1f, 0.05f, 0.45f), 1e-5f);
            Assert.AreEqual(1f, PrankCinematicPlan.Punch(0.05f, 0.05f, 0.45f), 1e-5f, "peak at the end of the attack");
            Assert.Greater(PrankCinematicPlan.Punch(0.2f, 0.05f, 0.45f), 0f);
            Assert.AreEqual(0f, PrankCinematicPlan.Punch(0.5f, 0.05f, 0.45f), 1e-5f, "released");
            Assert.AreEqual(1f, PrankCinematicPlan.Punch(0f, 0f, 0.45f), 1e-5f, "no attack: full at once");
        }

        [Test]
        public void WobbleDiesOut()
        {
            Assert.AreEqual(1f, PrankCinematicPlan.Wobble(0f, 0.45f, 2.5f), 1e-5f);
            Assert.AreEqual(0f, PrankCinematicPlan.Wobble(0.45f, 0.45f, 2.5f), 1e-5f);
            Assert.AreEqual(0f, PrankCinematicPlan.Wobble(-0.1f, 0.45f, 2.5f), 1e-5f);
            Assert.Less(PrankCinematicPlan.Wobble(0.09f, 0.45f, 2.5f), 0f, "swings past rest");
            Assert.LessOrEqual(System.Math.Abs(PrankCinematicPlan.Wobble(0.4f, 0.45f, 2.5f)), 0.02f);
        }

        [Test]
        public void WindowEasesInAndOut()
        {
            Assert.AreEqual(0f, PrankCinematicPlan.Window(2.9f, 3f, 0.5f, 0.12f), 1e-5f);
            Assert.AreEqual(1f, PrankCinematicPlan.Window(3.25f, 3f, 0.5f, 0.12f), 1e-5f);
            var rising = PrankCinematicPlan.Window(3.05f, 3f, 0.5f, 0.12f);
            Assert.Greater(rising, 0f);
            Assert.Less(rising, 1f);
            Assert.AreEqual(0f, PrankCinematicPlan.Window(3.5f, 3f, 0.5f, 0.12f), 1e-5f);
            Assert.AreEqual(1f, PrankCinematicPlan.Window(3.2f, 3f, 0.5f, 0f), 1e-5f, "hard edges");
            Assert.AreEqual(0f, PrankCinematicPlan.Window(3.2f, 3f, 0f, 0.12f), 1e-5f, "no window");
        }

        [Test]
        public void StampSlamsAndSettles()
        {
            Assert.AreEqual(2.4f, PrankCinematicPlan.StampScale(0f, 2.4f), 1e-5f, "starts big");
            Assert.AreEqual(1f, PrankCinematicPlan.StampScale(1f, 2.4f), 1e-5f, "settles at 1");
            var least = 2.4f;
            for (var k = 0f; k <= 1f; k += 0.01f)
                least = System.Math.Min(least, PrankCinematicPlan.StampScale(k, 2.4f));
            Assert.Less(least, 1f, "the slam goes past its size");
            Assert.Greater(least, 0.5f, "but not by much");
        }
    }
}
