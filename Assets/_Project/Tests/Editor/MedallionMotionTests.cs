using BetterTogether.Bot.Logic;
using NUnit.Framework;

namespace BetterTogether.Tests
{
    /// <summary>The prank medallions' faces and motion (MedallionMotion).</summary>
    public sealed class MedallionMotionTests
    {
        [Test]
        public void FaceFollowsTheRageThePrankIsWorth()
        {
            Assert.AreEqual(0, MedallionMotion.TierOf(6f));   // horn, campfire
            Assert.AreEqual(1, MedallionMotion.TierOf(10f));  // stealing the honey
            Assert.AreEqual(2, MedallionMotion.TierOf(20f));  // honey on the engine, cone in the exhaust
        }

        [Test]
        public void PopInOvershootsThenSettles()
        {
            Assert.AreEqual(0f, MedallionMotion.BackOut(0f, 2f), 1e-4f);
            Assert.AreEqual(1f, MedallionMotion.BackOut(1f, 2f), 1e-4f);
            var peak = 0f;
            for (var k = 0f; k <= 1f; k += 0.01f)
                peak = System.Math.Max(peak, MedallionMotion.BackOut(k, 2f));
            Assert.Greater(peak, 1.05f);
        }

        [Test]
        public void ExitEndsAtOne()
        {
            Assert.AreEqual(0f, MedallionMotion.BackIn(0f, 1.5f), 1e-4f);
            Assert.AreEqual(1f, MedallionMotion.BackIn(1f, 1.5f), 1e-4f);
        }

        [Test]
        public void WobbleStartsStillAndDiesOut()
        {
            Assert.AreEqual(0f, MedallionMotion.Wobble(0f, 14f, 6f, 3f), 1e-4f);
            Assert.Less(System.Math.Abs(MedallionMotion.Wobble(2f, 14f, 6f, 3.1f)), 0.1f);
        }

        [Test]
        public void AnnoyedFaceNeverShakesFuriousAlwaysDoes()
        {
            for (var t = 0f; t < 5f; t += 0.1f)
            {
                Assert.AreEqual(0f, MedallionMotion.Shake(0, t, 2f, 0.3f));
                Assert.GreaterOrEqual(MedallionMotion.Shake(2, t, 2f, 0.3f), 0.45f);
            }
            Assert.Greater(MedallionMotion.Shake(1, 0.05f, 2f, 0.3f), 0f);
            Assert.AreEqual(0f, MedallionMotion.Shake(1, 1f, 2f, 0.3f));
        }

        [Test]
        public void PuffsStayInRangeAndAreSpread()
        {
            for (var t = 0f; t < 10f; t += 0.37f)
            {
                var a = MedallionMotion.PuffPhase(t, 0, 3, 0.8f);
                Assert.GreaterOrEqual(a, 0f);
                Assert.Less(a, 1f);
            }
            Assert.AreNotEqual(MedallionMotion.PuffPhase(1f, 0, 3, 0.8f), MedallionMotion.PuffPhase(1f, 1, 3, 0.8f));
        }
    }
}
