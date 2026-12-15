namespace BetterTogether.Bot.Logic
{
    /// <summary>What the camper does to a gnome he sees.</summary>
    public enum StrikeChoice : byte
    {
        /// <summary>Keep running towards it.</summary>
        Approach,
        /// <summary>Raise the camera (the only photo of the match).</summary>
        Photo,
        /// <summary>Kick it.</summary>
        Kick,
    }

    /// <summary>
    /// The photo comes first and there is only one; after it, the kick (plain C#, unit tested). Doors to the photo: the camera is
    /// loaded, the gnome is in range and the camera is not blocked (gaze immune gnomes). Otherwise kick when close and ready.
    /// </summary>
    public static class CamperStrike
    {
        public static StrikeChoice Choose(bool photoLeft, bool photoAllowed, float distance, float photoRange, bool kickReady, float kickRange)
        {
            if (photoLeft && photoAllowed && distance <= photoRange)
                return StrikeChoice.Photo;

            if (kickReady && distance <= kickRange)
                return StrikeChoice.Kick;

            return StrikeChoice.Approach;
        }
    }

    /// <summary>When the camper's routine may run (plain C#, unit tested).</summary>
    public static class CamperRoutineGate
    {
        /// <summary>
        /// He works only while the match plays, the tutorial does not hold him and, in a level with a burrow door, once that door is open
        /// (the gnomes opened it, or P in a development build).
        /// </summary>
        public static bool CanWork(bool playing, bool tutorialHeld, bool levelHasDoor, bool doorOpen) =>
            playing && !tutorialHeld && (!levelHasDoor || doorOpen);
    }
}
