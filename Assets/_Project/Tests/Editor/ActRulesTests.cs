using BetterTogether.Bot.Logic;
using NUnit.Framework;

namespace BetterTogether.Tests
{
    /// <summary>The two acts of a match by car repair (ActRules): which act each repair step is, the sabotage mask and the 2/1/0 result.</summary>
    public sealed class ActRulesTests
    {
        // RepairStep as ints: TakeEngine 0, Repair 1, MountEngine 2, Start 3, Gone 4.
        [TestCase(0, 1)]
        [TestCase(1, 1)]
        [TestCase(2, 2)]
        [TestCase(3, 2)]
        [TestCase(4, 0)]
        [TestCase(-1, 0)]
        public void ActForStep_SplitsTheRepairInTwo(int step, int act)
        {
            Assert.AreEqual(act, ActRules.ActForStep(step));
        }

        [Test]
        public void MarkSabotaged_SetsOnlyItsBit_AndRepeatingChangesNothing()
        {
            var mask = ActRules.MarkSabotaged(0, 1);
            Assert.IsTrue(ActRules.IsSabotaged(mask, 1));
            Assert.IsFalse(ActRules.IsSabotaged(mask, 2));
            Assert.AreEqual(mask, ActRules.MarkSabotaged(mask, 1));
            Assert.AreEqual(1, ActRules.SabotagedCount(mask));

            mask = ActRules.MarkSabotaged(mask, 2);
            Assert.AreEqual(2, ActRules.SabotagedCount(mask));
        }

        [Test]
        public void MarkSabotaged_OutsideTheActs_LeavesTheMask()
        {
            Assert.AreEqual((byte)0, ActRules.MarkSabotaged(0, 0));
            Assert.AreEqual((byte)0, ActRules.MarkSabotaged(0, 3));
            Assert.IsFalse(ActRules.IsSabotaged(0xFF, 0));
        }

        [Test]
        public void Outcome_BothActs_GnomesWin_AsSoonAsAct2Blows()
        {
            var both = ActRules.MarkSabotaged(ActRules.MarkSabotaged(0, 1), 2);
            Assert.AreEqual(ActOutcome.GnomesWin, ActRules.Outcome(both, false));
        }

        [Test]
        public void Outcome_OnlyAct2_IsADraw_AsSoonAsItBlows()
        {
            Assert.AreEqual(ActOutcome.Draw, ActRules.Outcome(ActRules.MarkSabotaged(0, 2), false));
        }

        [Test]
        public void Outcome_OnlyAct1_GoesOn_ThenIsADrawWhenTheCarLeaves()
        {
            var act1 = ActRules.MarkSabotaged(0, 1);
            Assert.AreEqual(ActOutcome.Undecided, ActRules.Outcome(act1, false), "the match always reaches act 2");
            Assert.AreEqual(ActOutcome.Draw, ActRules.Outcome(act1, true));
        }

        [Test]
        public void Outcome_NoAct_CamperWinsWhenTheCarLeaves()
        {
            Assert.AreEqual(ActOutcome.Undecided, ActRules.Outcome(0, false));
            Assert.AreEqual(ActOutcome.CamperWins, ActRules.Outcome(0, true));
        }
    }
}
