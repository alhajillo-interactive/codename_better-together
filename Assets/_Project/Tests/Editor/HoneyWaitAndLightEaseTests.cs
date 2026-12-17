using BetterTogether.Bot.Logic;
using NUnit.Framework;

namespace BetterTogether.Tests
{
    /// <summary>The camper's wait by his honey (HoneyWait) and the eased scene light (LightEase).</summary>
    public sealed class HoneyWaitAndLightEaseTests
    {
        [Test]
        public void TimeUp_OnlyAtTheMaximumSeated()
        {
            // Bryan, 2026-12-17: five minutes in the chair.
            Assert.IsFalse(HoneyWait.TimeUp(0f, 300f));
            Assert.IsFalse(HoneyWait.TimeUp(299.9f, 300f));
            Assert.IsTrue(HoneyWait.TimeUp(300f, 300f));
            Assert.IsTrue(HoneyWait.TimeUp(310f, 300f));
        }

        [Test]
        public void WarnNow_FiresOnceInTheStepThatCrossesIt()
        {
            const float step = 1f / 60f;
            var fired = 0;
            for (var t = 0f; t < 300f; t += step)
                if (HoneyWait.WarnNow(t, step, 300f, 30f))
                    fired++;
            Assert.AreEqual(1, fired);
            Assert.IsTrue(HoneyWait.WarnNow(269.99f, step, 300f, 30f));
            Assert.IsFalse(HoneyWait.WarnNow(270.5f, step, 300f, 30f));
        }

        [Test]
        public void WarnNow_LongerThanTheWait_NeverFires()
        {
            Assert.IsFalse(HoneyWait.WarnNow(0f, 0.1f, 10f, 30f));
            Assert.IsFalse(HoneyWait.WarnNow(5f, 0.1f, 10f, 30f));
        }

        [Test]
        public void Left01_GoesFromOneToZero()
        {
            Assert.AreEqual(1f, HoneyWait.Left01(0f, 300f), 1e-5f);
            Assert.AreEqual(0.5f, HoneyWait.Left01(150f, 300f), 1e-5f);
            Assert.AreEqual(0f, HoneyWait.Left01(400f, 300f), 1e-5f);
            Assert.AreEqual(0f, HoneyWait.Left01(0f, 0f), 1e-5f);
        }

        [Test]
        public void Toward_NeverJumps_AndArrivesInAboutItsSeconds()
        {
            var value = 0f;
            const float dt = 1f / 60f;
            var biggest = 0f;
            for (var i = 0; i < 6 * 60; i++)
            {
                var next = LightEase.Toward(value, 1f, dt, 4f);
                biggest = System.Math.Max(biggest, next - value);
                value = next;
            }

            Assert.Less(biggest, 0.02f, "one frame must never move the light much");
            Assert.Greater(value, 0.95f);
        }

        [Test]
        public void Toward_SameResultAtAnyFrameRate()
        {
            var fast = 0f;
            for (var i = 0; i < 120; i++)
                fast = LightEase.Toward(fast, 1f, 1f / 120f, 2f);
            var slow = 0f;
            for (var i = 0; i < 30; i++)
                slow = LightEase.Toward(slow, 1f, 1f / 30f, 2f);
            Assert.AreEqual(fast, slow, 1e-3f);
        }

        [Test]
        public void Toward_ZeroSeconds_IsTheTarget_AndNoTimeIsNoChange()
        {
            Assert.AreEqual(0.7f, LightEase.Toward(0.1f, 0.7f, 0.016f, 0f));
            Assert.AreEqual(0.1f, LightEase.Toward(0.1f, 0.7f, 0f, 2f));
        }
    }
}
