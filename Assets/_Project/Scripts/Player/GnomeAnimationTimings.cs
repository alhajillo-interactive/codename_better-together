namespace BetterTogether.Player
{
    /// <summary>
    /// Moments inside the gnome's procedural clips (seconds from the start of the clip) that both the pose generator
    /// (Editor/V2/GnomeCoopAnimations.Cartoon.cs) and the effects (GnomeCartoonFx) use, so a retimed pose never leaves its
    /// dust or its word behind. Also the thresholds both sides agree on.
    /// </summary>
    public static class GnomeAnimationTimings
    {
        /// <summary>Gnome gravity in a match (m/s², PlayerMovement._gravity), for the visual hang at the top of a big fall.</summary>
        public const float Gravity = 20f;

        /// <summary>Ground further below than this (m) makes a fall "big": the cartoon hang, and a splat on landing.</summary>
        public const float BigFallHeight = 1.2f;

        /// <summary>Seconds the gnome hangs in the air when it realises it is falling.</summary>
        public const float FallHang = 0.15f;

        /// <summary>Two-frame grid at 30 fps for tremors, so they read the same at any frame rate.</summary>
        public const float Grid = 1f / 15f;

        // Impatience: six foot taps, the odd ones put the foot down; then a sigh.
        public const float FidgetTapStart = 1.35f;
        public const float FidgetTapStep = 0.13f;
        public const int FidgetTaps = 6;
        public const float FidgetSigh = 2.2f;

        // Laugh: the head thrown back ("HA!"), then a hiccup near the end.
        public const float LaughHa = 0.06f;
        public const float LaughHiccup = 1.13f;

        // Taunt: the raspberry; the mirrored echo starts this much later.
        public const float TauntRaspberry = 1.35f;
        public const float TauntEchoDelay = 0.065f;

        // Cooperation: the push of a boost and the shove of a throw.
        public const float BoostPush = 0.42f;
        public const float ThrowShove = 0.38f;

        // Kicked: the impact cloud lands with the accordion squash, after the two frames of the take.
        public const float KickCloud = 0.1f;

        // Double take: the second look.
        public const float DoubleTake = 0.38f;

        // Social gestures (B4.3): the punchline of each one, for any effect or bark that wants to land on it.
        public const float HighFiveSlap = 0.3f;
        public const float NodPointJab = 0.66f;
        public const float CoverFaceSlap = 0.2f;
        public const float ShakeFistStart = 0.32f;
        public const float WagFingerStart = 0.36f;
        public const float ShrugPop = 0.2f;
        public const float GiddyupYell = 0.26f;

        // Pull up from a ledge: the yank, shared by the puller (PullUp) and the one pulled (PulledUp) so they land together.
        public const float PullUpYank = 0.68f;
    }
}
