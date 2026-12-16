namespace BetterTogether.Bot.Logic
{
    /// <summary>How a match by acts ends: undecided yet, or one of the three results.</summary>
    public enum ActOutcome : byte
    {
        /// <summary>The match goes on.</summary>
        Undecided,
        /// <summary>No act sabotaged and the car left.</summary>
        CamperWins,
        /// <summary>One act sabotaged, the other clean.</summary>
        Draw,
        /// <summary>Both acts sabotaged.</summary>
        GnomesWin,
    }

    /// <summary>
    /// The two acts of a match (plain C#, unit tested). Act 1 is the engine (take it out, repair it: the honey) and act 2 the
    /// exhaust (mount the engine, start: the pine cone). Each act is sabotaged at most once; one bit per act in a mask. The match
    /// always reaches act 2: it ends when act 2 is sabotaged (2 acts = gnomes, 1 = draw) or when the car has left (1 act = draw,
    /// 0 = camper). Steps are the int values of <c>RepairStep</c>: TakeEngine 0, Repair 1, MountEngine 2, Start 3, Gone 4.
    /// </summary>
    public static class ActRules
    {
        public const int ActCount = 2;

        private const int MountEngineStep = 2;
        private const int GoneStep = 4;

        /// <summary>1 or 2 for a repair step, 0 once the car is gone.</summary>
        public static int ActForStep(int step)
        {
            if (step < 0 || step >= GoneStep)
                return 0;

            return step < MountEngineStep ? 1 : 2;
        }

        public static bool IsSabotaged(byte mask, int act) => act >= 1 && act <= ActCount && (mask & Bit(act)) != 0;

        /// <summary>The mask with that act marked; an act outside 1..2 leaves it as it was.</summary>
        public static byte MarkSabotaged(byte mask, int act) =>
            act >= 1 && act <= ActCount ? (byte)(mask | Bit(act)) : mask;

        public static int SabotagedCount(byte mask) => (IsSabotaged(mask, 1) ? 1 : 0) + (IsSabotaged(mask, 2) ? 1 : 0);

        public static ActOutcome Outcome(byte mask, bool carLeft)
        {
            if (IsSabotaged(mask, 2))
                return IsSabotaged(mask, 1) ? ActOutcome.GnomesWin : ActOutcome.Draw;

            if (carLeft)
                return IsSabotaged(mask, 1) ? ActOutcome.Draw : ActOutcome.CamperWins;

            return ActOutcome.Undecided;
        }

        private static int Bit(int act) => 1 << (act - 1);
    }
}
