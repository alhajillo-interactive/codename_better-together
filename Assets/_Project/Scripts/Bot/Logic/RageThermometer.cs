using System;

namespace BetterTogether.Bot.Logic
{
    /// <summary>State of one mark of the camper's anger thermometer (the trap of an act).</summary>
    public enum ThermoMark : byte
    {
        /// <summary>Its act has not started yet: the icon is dark.</summary>
        Waiting,
        /// <summary>Its act is being played now: the icon is lit and the liquid stops under it.</summary>
        Current,
        /// <summary>Its trap burst: the glass is cracked and the icon crossed out.</summary>
        Broken,
        /// <summary>Its act ended without the trap: the icon is grey.</summary>
        Escaped,
    }

    /// <summary>
    /// Rules of the camper's anger thermometer on the HUD (plain C#, no engine, unit tested). It reads the existing rage
    /// (<see cref="CamperRage"/>, replicated by CampistaBot) and the acts (<see cref="ActRules"/>); it keeps no count of its own.
    /// One mark per act at the rage's stage edges: the rage cannot pass the next mark until a trap bursts, so the liquid presses
    /// under it; the top is reached only when the gnomes win.
    /// </summary>
    public static class RageThermometer
    {
        /// <summary>
        /// How the mark of <paramref name="act"/> (1 or 2) looks, from the acts sabotaged (<paramref name="sabotage"/>, ActRules bits)
        /// and the act being played (<paramref name="currentAct"/>: 1, 2, or 0 once the car has left). <paramref name="currentActClosed"/>:
        /// the act being played can no longer be sabotaged (the camper ate his honey), so its mark is already out of reach.
        /// </summary>
        public static ThermoMark Mark(int act, byte sabotage, int currentAct, bool currentActClosed = false)
        {
            if (ActRules.IsSabotaged(sabotage, act))
                return ThermoMark.Broken;
            if (currentAct == act)
                return currentActClosed ? ThermoMark.Escaped : ThermoMark.Current;
            if (currentAct <= 0 || currentAct > act)
                return ThermoMark.Escaped;
            return ThermoMark.Waiting;
        }

        /// <summary>
        /// Highest fill (0..1) the rage can reach now: the same cap as <see cref="CamperRage.Cap"/>, one stage per disaster and the
        /// top once the disasters that win have happened.
        /// </summary>
        public static float Ceiling01(float stage01, int disasters, int disastersToWin)
        {
            if (disasters >= Math.Max(1, disastersToWin))
                return 1f;
            return Math.Min(1f, Math.Max(0f, stage01) * (Math.Max(0, disasters) + 1));
        }

        /// <summary>True while the liquid is stuck under a mark it cannot pass yet (it trembles there).</summary>
        public static bool Pressing(float fill01, float ceiling01, float margin = 0.02f) =>
            ceiling01 < 1f && fill01 >= ceiling01 - margin;

        /// <summary>True once the liquid reaches the top: the camper's cap flies off and the gnomes win.</summary>
        public static bool AtTop(int disasters, int disastersToWin) => disasters >= Math.Max(1, disastersToWin);

        /// <summary>
        /// Face of the camper's portrait: 0 calm, 1 annoyed, 2 angry, 3 desperate, from the rage (0..1) and the two marks.
        /// </summary>
        public static int Face(float rage01, float edge1, float edge2)
        {
            if (rage01 >= edge2)
                return 3;
            if (rage01 >= edge1)
                return 2;
            return rage01 >= edge1 * 0.5f ? 1 : 0;
        }
    }
}
