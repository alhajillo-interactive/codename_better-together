using BetterTogether.Repair;

namespace BetterTogether.Match
{
    /// <summary>
    /// The act a repair step belongs to. Derived, never replicated (like <see cref="MatchStage"/>): every peer reads the same
    /// networked step, so late joiners and a new master agree by construction. What each act ended with is networked in
    /// <see cref="CarRepair.Sabotage"/> (see <see cref="BetterTogether.Bot.Logic.ActRules"/>). The mapping is written on the enum
    /// itself, not on its int values, so reordering <see cref="RepairStep"/> cannot silently move a step to the other act.
    /// </summary>
    public static class MatchAct
    {
        /// <summary>1 (engine: take it out, repair it; the honey), 2 (exhaust: mount it, start; the pine cone), 0 once the car is gone.</summary>
        public static int ForStep(RepairStep step) => step switch
        {
            RepairStep.TakeEngine or RepairStep.Repair => 1,
            RepairStep.MountEngine or RepairStep.Start => 2,
            _ => 0,
        };
    }
}
