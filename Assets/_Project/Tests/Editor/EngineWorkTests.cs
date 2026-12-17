using BetterTogether.Bot.Logic;
using NUnit.Framework;

namespace BetterTogether.Tests
{
    /// <summary>The camper's long work on the engine in Act 1 (EngineWork): when it applies and when the honey can go on.</summary>
    public sealed class EngineWorkTests
    {
        [Test]
        public void IsLong_OnlyWhileTheHoneyPrankCanStillHappen()
        {
            Assert.IsTrue(EngineWork.IsLong(true, true, false));
            // Eaten or blown: the act is over, a short hold.
            Assert.IsFalse(EngineWork.IsLong(true, false, false));
            // Already on the engine: the short hold makes it blow soon.
            Assert.IsFalse(EngineWork.IsLong(true, true, true));
            // Turned off in the Inspector.
            Assert.IsFalse(EngineWork.IsLong(false, true, false));
        }

        [Test]
        public void HoneyWindow_ShutWhileHeWorksAtTheEngine()
        {
            Assert.IsTrue(EngineWork.HoneyWindow(true, false));
            Assert.IsFalse(EngineWork.HoneyWindow(true, true));
            Assert.IsFalse(EngineWork.HoneyWindow(false, false));
        }

        [Test]
        public void TheWorkClock_FiveMinutesWithAWarningAt30Seconds()
        {
            // The same clock as the honey wait: only time at the bench counts.
            Assert.IsFalse(HoneyWait.TimeUp(299.9f, 300f));
            Assert.IsTrue(HoneyWait.TimeUp(300f, 300f));
            Assert.IsTrue(HoneyWait.WarnNow(269.99f, 1f / 60f, 300f, 30f));
            Assert.IsFalse(HoneyWait.WarnNow(270.5f, 1f / 60f, 300f, 30f));
        }
    }
}
