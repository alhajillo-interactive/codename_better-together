namespace BetterTogether.Bot.Logic
{
    /// <summary>
    /// The camper's work on the engine in Act 1 (plain C#, unit tested; Bryan, 2026-12-17): after his honey break he spends up to five
    /// minutes at the bench trying to repair the engine (only the time at the bench counts, the same clock as <see cref="HoneyWait"/>).
    /// While he works at it nobody can pour honey on it: the gnomes have to lure him away first. When his time is up with no honey on
    /// it, the engine is repaired and the gnomes lose the honey prank.
    /// </summary>
    public static class EngineWork
    {
        /// <summary>
        /// Whether his repair is the long work (the clock) rather than a short hold: only while the honey prank can still happen
        /// (not eaten, not blown, not already on the engine). Once the honey is on it, the short hold makes it blow soon.
        /// </summary>
        public static bool IsLong(bool enabled, bool honeyActOn, bool honeyArmed) => enabled && honeyActOn && !honeyArmed;

        /// <summary>The honey's window on the engine: open as the car says, and shut while he works at the engine himself.</summary>
        public static bool HoneyWindow(bool openByStep, bool camperWorkingOnIt) => openByStep && !camperWorkingOnIt;
    }
}
