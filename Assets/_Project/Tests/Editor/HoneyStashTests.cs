using BetterTogether.Bot.Logic;
using NUnit.Framework;

namespace BetterTogether.Tests
{
    /// <summary>The honey act's new order (HoneyStash): the gnomes' hiding place and when the honey may go on the engine.</summary>
    public sealed class HoneyStashTests
    {
        [Test]
        public void InHidingPlace_InsideTheCircleAndNearItsHeight()
        {
            Assert.IsTrue(HoneyStash.InHidingPlace(0f, 0f, 0f, 1.5f, 1f));
            Assert.IsTrue(HoneyStash.InHidingPlace(1f, 0.2f, 1f, 1.5f, 1f));
            // Just outside the circle.
            Assert.IsFalse(HoneyStash.InHidingPlace(1.2f, 0f, 1.2f, 1.5f, 1f));
            // Above it (on a gnome's tower, on a branch) or below it does not count.
            Assert.IsFalse(HoneyStash.InHidingPlace(0f, 1.5f, 0f, 1.5f, 1f));
            Assert.IsFalse(HoneyStash.InHidingPlace(0f, -1.5f, 0f, 1.5f, 1f));
            // No radius: no hiding place.
            Assert.IsFalse(HoneyStash.InHidingPlace(0f, 0f, 0f, 0f, 1f));
        }

        [Test]
        public void EngineTakesHoney_OnlyOnTheBenchWhenTheHoneyComesFirst()
        {
            Assert.IsTrue(HoneyStash.EngineTakesHoney(true, false, true));
            Assert.IsFalse(HoneyStash.EngineTakesHoney(true, true, false));
            // A scene without the honey break keeps the old rule: in the car too.
            Assert.IsTrue(HoneyStash.EngineTakesHoney(false, true, false));
            Assert.IsTrue(HoneyStash.EngineTakesHoney(false, false, true));
            Assert.IsFalse(HoneyStash.EngineTakesHoney(false, false, false));
        }

        [Test]
        public void GoesBackToTable_UnlessHidden()
        {
            Assert.IsTrue(HoneyStash.GoesBackToTable(false, 20f, 20f));
            Assert.IsFalse(HoneyStash.GoesBackToTable(false, 19.9f, 20f));
            Assert.IsFalse(HoneyStash.GoesBackToTable(true, 600f, 20f));
        }

        [Test]
        public void WorthTaking_AHiddenJarWaitsForTheEngineOnTheBench()
        {
            // On his table or dropped somewhere: steal it.
            Assert.IsTrue(HoneyStash.WorthTaking(false, true, false, false));
            // Hidden: leave it there until the engine is on the bench.
            Assert.IsFalse(HoneyStash.WorthTaking(false, true, true, false));
            Assert.IsTrue(HoneyStash.WorthTaking(false, true, true, true));
            // The act is over (eaten, repaired): nothing to take.
            Assert.IsFalse(HoneyStash.WorthTaking(false, false, false, true));
            // The window is open: always.
            Assert.IsTrue(HoneyStash.WorthTaking(true, true, true, false));
        }

        [Test]
        public void CarryToHidingPlace_UntilTheEngineIsOnTheBench()
        {
            Assert.IsTrue(HoneyStash.CarryToHidingPlace(true, false, false));
            Assert.IsFalse(HoneyStash.CarryToHidingPlace(true, false, true));
            Assert.IsFalse(HoneyStash.CarryToHidingPlace(true, true, false));
            // A level without a hiding place: straight to the engine, as before.
            Assert.IsFalse(HoneyStash.CarryToHidingPlace(false, false, false));
        }
    }
}
