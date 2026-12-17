namespace BetterTogether.Bot.Logic
{
    /// <summary>The shots of a prank's mini cinematic, in order.</summary>
    public enum PrankShot : byte
    {
        /// <summary>Not started yet.</summary>
        None,

        /// <summary>Close on the camper's face as the prank hits him.</summary>
        Impact,

        /// <summary>A wider shot circling him while the prank's aftermath plays (the bees, for the honey).</summary>
        Aftermath,

        /// <summary>Blending back to the player's own camera.</summary>
        Out,
    }

    /// <summary>
    /// Timing rules of the in-game mini cinematic of a main prank (plain C#, unit tested; Bryan, 2026-12-17: "cuando le explote el
    /// motor en la cara ... una mini cinemática in game donde veamos cómo le explota la cara, se le llena de miel y le siguen abejas").
    /// The cinematic is local presentation started by a replicated counter, so every peer that saw the prank live plays the same
    /// shots; it never touches the simulation or the match clock.
    /// </summary>
    public static class PrankCinematicPlan
    {
        /// <summary>
        /// Whether this peer plays the cinematic for a prank that just happened: the prank has one, it was seen live (a late joiner
        /// gets no replay) and no other cinematic owns the camera.
        /// </summary>
        public static bool ShouldPlay(bool enabledForPrank, bool seenLive, bool otherCinematicRunning) =>
            enabledForPrank && seenLive && !otherCinematicRunning;

        /// <summary>Seconds the camera stays away from the player (both shots, without the blend back).</summary>
        public static float Length(float impactSeconds, float aftermathSeconds) =>
            Positive(impactSeconds) + Positive(aftermathSeconds);

        /// <summary>The shot playing <paramref name="t"/> seconds after the start.</summary>
        public static PrankShot ShotAt(float t, float impactSeconds, float aftermathSeconds)
        {
            if (t < 0f)
                return PrankShot.None;
            var impact = Positive(impactSeconds);
            if (t < impact)
                return PrankShot.Impact;
            return t < impact + Positive(aftermathSeconds) ? PrankShot.Aftermath : PrankShot.Out;
        }

        /// <summary>Skipping is allowed once the hit itself was seen, so a key still held from play doesn't skip it at once.</summary>
        public static bool CanSkip(float t, float minSeconds) => t >= minSeconds;

        /// <summary>Delay before swarm member <paramref name="index"/> leaves the prank's origin: they come out one after another.</summary>
        public static float LaunchDelay(int index, int count, float staggerSeconds)
        {
            if (count <= 1 || index <= 0)
                return 0f;
            if (index >= count)
                index = count - 1;
            return Positive(staggerSeconds) * index / (count - 1);
        }

        /// <summary>
        /// Scale of a blob that splats on: 0 at the start, a quick overshoot past 1, then it settles at 1 (back ease out).
        /// <paramref name="k"/> runs 0..1 over the splat's time.
        /// </summary>
        public static float Splat(float k)
        {
            if (k <= 0f)
                return 0f;
            if (k >= 1f)
                return 1f;
            const float s = 2.2f;
            var u = k - 1f;
            return 1f + (s + 1f) * u * u * u + s * u * u;
        }

        /// <summary>
        /// Share of the way something that lags behind a moving target closes in one frame of <paramref name="dt"/> seconds, at
        /// <paramref name="rate"/> per second (exponential follow, the same feel at any frame rate): 0 with no time or rate, never 1.
        /// </summary>
        public static float FollowFactor(float dt, float rate)
        {
            if (dt <= 0f || rate <= 0f)
                return 0f;
            return 1f - (float)System.Math.Exp(-rate * dt);
        }

        /// <summary>
        /// Height above the straight line of something thrown in an arc that peaks at <paramref name="peak"/> halfway, at
        /// <paramref name="k"/> (0..1) of the way: 0 at both ends.
        /// </summary>
        public static float Arc(float k, float peak)
        {
            if (k <= 0f || k >= 1f)
                return 0f;
            return 4f * peak * k * (1f - k);
        }

        private static float Positive(float value) => value > 0f ? value : 0f;
    }
}
