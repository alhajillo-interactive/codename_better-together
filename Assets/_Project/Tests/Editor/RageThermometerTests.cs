using BetterTogether.Bot.Logic;
using NUnit.Framework;

namespace BetterTogether.Tests
{
    /// <summary>The camper's anger thermometer on the HUD (RageThermometer): marks per act, the cap the liquid presses under, the face.</summary>
    public sealed class RageThermometerTests
    {
        private const byte None = 0;
        private const byte Honey = 1; // act 1 sabotaged
        private const byte Cone = 2;  // act 2 sabotaged

        [TestCase(1, None, 1, ThermoMark.Current)]
        [TestCase(2, None, 1, ThermoMark.Waiting)]
        [TestCase(1, None, 2, ThermoMark.Escaped)]
        [TestCase(2, None, 2, ThermoMark.Current)]
        [TestCase(1, Honey, 2, ThermoMark.Broken)]
        [TestCase(2, Honey, 2, ThermoMark.Current)]
        [TestCase(2, Cone, 2, ThermoMark.Broken)]
        [TestCase(2, None, 0, ThermoMark.Escaped)]
        [TestCase(1, None, 0, ThermoMark.Escaped)]
        public void Mark_FollowsTheActsAndTheirTraps(int act, byte sabotage, int currentAct, ThermoMark expected)
        {
            Assert.AreEqual(expected, RageThermometer.Mark(act, sabotage, currentAct));
        }

        [Test]
        public void Mark_OfAClosedAct_IsOutOfReach_UnlessItBroke()
        {
            // Act 1 closed (the camper ate his honey): its mark is no longer the one to break; act 2's still waits.
            Assert.AreEqual(ThermoMark.Escaped, RageThermometer.Mark(1, None, 1, true));
            Assert.AreEqual(ThermoMark.Waiting, RageThermometer.Mark(2, None, 1, true));
            Assert.AreEqual(ThermoMark.Broken, RageThermometer.Mark(1, Honey, 1, true));
        }

        [Test]
        public void Ceiling_MatchesTheRageCap()
        {
            var rage = new CamperRage(35f, 20f, 2);
            for (var disasters = 0; disasters <= 2; disasters++)
            {
                rage.OnDisaster(disasters);
                Assert.AreEqual(rage.Cap / CamperRage.Max, RageThermometer.Ceiling01(0.35f, disasters, 2), 0.0001f, $"disasters {disasters}");
            }
        }

        [Test]
        public void Liquid_PressesUnderAMark_UntilTheTrapBursts()
        {
            var rage = new CamperRage(35f, 20f, 2);
            rage.Add(500f);
            var ceiling = RageThermometer.Ceiling01(0.35f, rage.Disasters, 2);
            Assert.IsTrue(RageThermometer.Pressing(rage.Value01, ceiling));

            rage.OnDisaster(1);
            ceiling = RageThermometer.Ceiling01(0.35f, rage.Disasters, 2);
            Assert.IsFalse(RageThermometer.Pressing(rage.Value01, ceiling), "the burst lets the liquid jump over the mark");

            rage.OnDisaster(2);
            Assert.IsFalse(RageThermometer.Pressing(rage.Value01, RageThermometer.Ceiling01(0.35f, 2, 2)), "nothing to press at the top");
            Assert.IsTrue(RageThermometer.AtTop(2, 2));
            Assert.IsFalse(RageThermometer.AtTop(1, 2));
        }

        [TestCase(0f, 0)]
        [TestCase(0.17f, 0)]
        [TestCase(0.2f, 1)]
        [TestCase(0.35f, 2)]
        [TestCase(0.69f, 2)]
        [TestCase(0.7f, 3)]
        [TestCase(1f, 3)]
        public void Face_GoesFromCalmToDesperate(float rage01, int face)
        {
            Assert.AreEqual(face, RageThermometer.Face(rage01, 0.35f, 0.7f));
        }
    }
}
