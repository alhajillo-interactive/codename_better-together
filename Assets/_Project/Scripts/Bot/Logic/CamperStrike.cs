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
        /// <summary>Grab it with his hands and carry it to the cage.</summary>
        Grab,
    }

    /// <summary>
    /// What he does to a gnome he chases (plain C#, unit tested). Within arm's reach he grabs it to take it to the cage, when he
    /// may (the cage is free, the gnome is not just freed or in a tower). Further away the photo, the only one of the match, when
    /// the camera is loaded and not blocked (gaze immune gnomes). Otherwise the kick when close and ready.
    /// </summary>
    public static class CamperStrike
    {
        public static StrikeChoice Choose(bool photoLeft, bool photoAllowed, float distance, float photoRange, bool kickReady, float kickRange) =>
            Choose(photoLeft, photoAllowed, distance, photoRange, false, 0f, kickReady, kickRange);

        public static StrikeChoice Choose(bool photoLeft, bool photoAllowed, float distance, float photoRange, bool grabAllowed, float grabRange,
            bool kickReady, float kickRange)
        {
            if (grabAllowed && distance <= grabRange)
                return StrikeChoice.Grab;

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

        /// <summary>
        /// The camper (person or bot) stands still and uses nothing: the match plays but his routine may not start yet. Before the
        /// match plays the phase itself holds everybody, so this is false there.
        /// </summary>
        public static bool Waits(bool playing, bool tutorialHeld, bool levelHasDoor, bool doorOpen) =>
            playing && !CanWork(true, tutorialHeld, levelHasDoor, doorOpen);
    }
}
