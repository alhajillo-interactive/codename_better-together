using System;

namespace BetterTogether.Bot.Logic
{
    /// <summary>
    /// The camper's wait by his honey (plain C#, unit tested; Docs/propuesta-flujo-campista.md §3): he sits by it until the gnomes
    /// lure him away and steal it, at most <c>maxSeconds</c> seated (only time on the chair counts). Past that he eats it and the
    /// gnomes lose the honey prank; a little before, he warns them.
    /// </summary>
    public static class HoneyWait
    {
        /// <summary>Whether his time on the chair is up: he eats the honey and goes on with the repair.</summary>
        public static bool TimeUp(float seatedSeconds, float maxSeconds) => seatedSeconds >= maxSeconds;

        /// <summary>Whether the warning ("a little longer and I eat it") falls in the step from <paramref name="before"/> to before + step.</summary>
        public static bool WarnNow(float before, float step, float maxSeconds, float warnSeconds)
        {
            var at = Math.Max(0f, maxSeconds - warnSeconds);
            return before < at && before + step >= at;
        }

        /// <summary>Share of the wait left (1 just sat, 0 time up): for a meter over the honey.</summary>
        public static float Left01(float seatedSeconds, float maxSeconds) =>
            maxSeconds <= 0f ? 0f : Math.Max(0f, Math.Min(1f, 1f - seatedSeconds / maxSeconds));
    }
}
