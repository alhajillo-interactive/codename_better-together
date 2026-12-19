namespace BetterTogether.Bot.Logic
{
    /// <summary>The shots of a prank's mini cinematic, in order.</summary>
    public enum PrankShot : byte
    {
        /// <summary>Not started yet.</summary>
        None,

        /// <summary>Shot 1: close-up of the camper's face as the honey splashes all over it.</summary>
        Close,

        /// <summary>Shot 2: a little wider (head and shoulders) while the bees fly in to him.</summary>
        Medium,

        /// <summary>Shot 3: wide, from a fixed place, while he runs from side to side with the bees after him.</summary>
        Wide,

        /// <summary>Fading out and back to the player's own camera.</summary>
        Out,
    }

    /// <summary>
    /// Timing rules of the in-game mini cinematic of a main prank (plain C#, unit tested). Rebuilt from scratch on Bryan's brief
    /// (2026-12-17, Docs/cinematica-miel.md): three clean shots, each wider than the last, with eased moves and no jerks: the honey
    /// splashing his face in close-up, the bees arriving in a medium shot, and a wide shot of him running from side to side with the
    /// bees after him. The cinematic is local presentation started by a replicated counter, so every peer that saw the prank live
    /// plays the same shots; it never touches the simulation or the match clock. The camper bot reads <see cref="ChaseStartSeconds"/>
    /// so he starts running when the wide shot starts.
    /// </summary>
    public static class PrankCinematicPlan
    {
        /// <summary>Default seconds of shot 1 (the honey in his face).</summary>
        public const float CloseSeconds = 2.8f; // 1 s more on the honeyed face (Bryan, 2026-12-19).

        /// <summary>Default seconds of shot 2 (the bees arrive).</summary>
        public const float MediumSeconds = 1.9f;

        /// <summary>Default seconds of shot 3 (the chase).</summary>
        public const float WideSeconds = 4f;

        /// <summary>
        /// Seconds after the burst when the camper starts running from the bees: just before the wide shot, so he is already on the
        /// move when the camera opens up (shot 2 shows him standing there, honey on his face, while the bees come).
        /// </summary>
        public const float ChaseStartSeconds = CloseSeconds + MediumSeconds - 0.2f;

        /// <summary>
        /// Whether this peer plays the cinematic for a prank that just happened: the prank has one, it was seen live (a late joiner
        /// gets no replay) and no other cinematic owns the camera.
        /// </summary>
        public static bool ShouldPlay(bool enabledForPrank, bool seenLive, bool otherCinematicRunning) =>
            enabledForPrank && seenLive && !otherCinematicRunning;

        /// <summary>Seconds the camera stays on the shots (all three, without the fade back).</summary>
        public static float Length(float closeSeconds, float mediumSeconds, float wideSeconds) =>
            Positive(closeSeconds) + Positive(mediumSeconds) + Positive(wideSeconds);

        /// <summary>The shot playing <paramref name="t"/> seconds after the start.</summary>
        public static PrankShot ShotAt(float t, float closeSeconds, float mediumSeconds, float wideSeconds)
        {
            if (t < 0f)
                return PrankShot.None;
            var close = Positive(closeSeconds);
            if (t < close)
                return PrankShot.Close;
            var medium = close + Positive(mediumSeconds);
            if (t < medium)
                return PrankShot.Medium;
            return t < medium + Positive(wideSeconds) ? PrankShot.Wide : PrankShot.Out;
        }

        /// <summary>Seconds after the start when <paramref name="shot"/> begins (the end of the shots for Out).</summary>
        public static float ShotStart(PrankShot shot, float closeSeconds, float mediumSeconds, float wideSeconds)
        {
            switch (shot)
            {
                case PrankShot.None:
                case PrankShot.Close:
                    return 0f;
                case PrankShot.Medium:
                    return Positive(closeSeconds);
                case PrankShot.Wide:
                    return Positive(closeSeconds) + Positive(mediumSeconds);
                default:
                    return Length(closeSeconds, mediumSeconds, wideSeconds);
            }
        }

        /// <summary>
        /// Share (0..1) of the way through a move that started at <paramref name="start"/> and lasts <paramref name="seconds"/>,
        /// eased in and out (smootherstep): every move of the camera starts and stops at rest, never with a jerk.
        /// </summary>
        public static float Progress(float t, float start, float seconds)
        {
            if (seconds <= 0f)
                return t >= start ? 1f : 0f;
            return SmootherStep((t - start) / seconds);
        }

        /// <summary>Ken Perlin's smootherstep: 0 at 0, 1 at 1, with no speed and no acceleration at either end.</summary>
        public static float SmootherStep(float k)
        {
            if (k <= 0f)
                return 0f;
            if (k >= 1f)
                return 1f;
            return k * k * k * (k * (k * 6f - 15f) + 10f);
        }

        /// <summary>
        /// Value of an eased fade from <paramref name="from"/> to <paramref name="to"/> that started at <paramref name="start"/> and
        /// lasts <paramref name="seconds"/>, read at <paramref name="t"/>.
        /// </summary>
        public static float Fade(float t, float start, float seconds, float from, float to) =>
            from + (to - from) * Progress(t, start, seconds);

        /// <summary>Skipping is allowed once the hit itself was seen, so a key still held from play doesn't skip it at once.</summary>
        public static bool CanSkip(float t, float minSeconds) => t >= minSeconds;

        /// <summary>
        /// Which side (+1 his right, -1 his left) the camper runs to on leg <paramref name="leg"/> of his run from the bees: the first
        /// leg to his right, then from side to side.
        /// </summary>
        public static int ChaseSide(int leg) => (leg & 1) == 0 ? 1 : -1;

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

        /// <summary>
        /// Speed (0..1) of the honey show's own clock around the hit, for a short local slow motion ("hit-stop") on the splat: 1
        /// before the hit, <paramref name="slowRate"/> for <paramref name="holdSeconds"/> after it, then eased back to 1 over
        /// <paramref name="recoverSeconds"/>. Presentation only: Time.timeScale is never touched (the match and the network run on).
        /// </summary>
        public static float ShowRate(float sinceHit, float holdSeconds, float recoverSeconds, float slowRate)
        {
            if (sinceHit < 0f)
                return 1f;
            var hold = Positive(holdSeconds);
            var recover = Positive(recoverSeconds);
            var slow = slowRate < 0f ? 0f : slowRate > 1f ? 1f : slowRate;
            if (sinceHit < hold)
                return slow;
            if (recover <= 0f)
                return 1f;
            return slow + (1f - slow) * SmootherStep((sinceHit - hold) / recover);
        }

        /// <summary>
        /// A quick punch (0..1) that rises over <paramref name="attackSeconds"/> after the hit and eases back to 0 over
        /// <paramref name="releaseSeconds"/>: drives the lens zoom kick at the splat (a zoom, not a shake: the frame never jerks).
        /// </summary>
        public static float Punch(float sinceHit, float attackSeconds, float releaseSeconds)
        {
            if (sinceHit < 0f)
                return 0f;
            var attack = Positive(attackSeconds);
            if (sinceHit < attack)
                return SmootherStep(sinceHit / attack);
            var release = Positive(releaseSeconds);
            if (release <= 0f)
                return 0f;
            return 1f - SmootherStep((sinceHit - attack) / release);
        }

        /// <summary>
        /// A damped wobble (-1..1) for squash and stretch: 1 at the hit, swinging <paramref name="cycles"/> times while it dies out over
        /// <paramref name="seconds"/>; 0 before and after.
        /// </summary>
        public static float Wobble(float t, float seconds, float cycles)
        {
            if (t < 0f || seconds <= 0f || t >= seconds)
                return 0f;
            var k = t / seconds;
            var envelope = (1f - k) * (1f - k);
            return envelope * (float)System.Math.Cos(k * Positive(cycles) * 2.0 * System.Math.PI);
        }

        /// <summary>
        /// Weight (0..1) of a moment that lasts <paramref name="seconds"/> from <paramref name="start"/>, eased in and out over
        /// <paramref name="edgeSeconds"/> at each end (the bees' stare before the chase).
        /// </summary>
        public static float Window(float t, float start, float seconds, float edgeSeconds)
        {
            if (seconds <= 0f || t <= start || t >= start + seconds)
                return 0f;
            var edge = edgeSeconds < seconds * 0.5f ? edgeSeconds : seconds * 0.5f;
            if (edge <= 0f)
                return 1f;
            var rise = SmootherStep((t - start) / edge);
            var fall = SmootherStep((start + seconds - t) / edge);
            return rise < fall ? rise : fall;
        }

        /// <summary>
        /// Scale of the comic stamp that slams onto the screen at the end: <paramref name="from"/> times its size at the start, past 1
        /// (a little smaller) on the slam, settling at 1. <paramref name="k"/> runs 0..1 over the slam.
        /// </summary>
        public static float StampScale(float k, float from) => 1f + (from - 1f) * (1f - Splat(k));

        private static float Positive(float value) => value > 0f ? value : 0f;
    }
}
