using System;

namespace BetterTogether.Bot.Logic
{
    /// <summary>
    /// The motion of the prank medallions (plain C#, unit tested; Bryan, 2026-12-17: "agrégale game feeling a estos medallones, que no
    /// estén tan estáticos, algo de juice"): the camper's face in a stone medallion that pops in over a prank the local gnome can do
    /// right now. The face says how much rage the prank is worth (annoyed, angry, furious) and so does its motion: the angrier, the
    /// more it shakes. All functions are pure functions of time, so the motion is the same at any frame rate.
    /// </summary>
    public static class MedallionMotion
    {
        /// <summary>Rage points up to which the medallion shows the annoyed face (the horn, the campfire).</summary>
        public const float AnnoyedUpTo = 8f;
        /// <summary>Rage points up to which it shows the angry face (stealing the honey); above, the furious one (the big pranks).</summary>
        public const float AngryUpTo = 15f;

        /// <summary>0 annoyed, 1 angry, 2 furious: the face of a prank worth <paramref name="points"/> rage.</summary>
        public static int TierOf(float points) => points <= AnnoyedUpTo ? 0 : points <= AngryUpTo ? 1 : 2;

        /// <summary>
        /// Ease that overshoots and settles (0 → 1 with a bump over 1): the pop-in. <paramref name="overshoot"/> 0 is a plain ease
        /// out; around 2 gives a clear bounce.
        /// </summary>
        public static float BackOut(float k, float overshoot)
        {
            k = Clamp01(k) - 1f;
            return 1f + k * k * ((overshoot + 1f) * k + overshoot);
        }

        /// <summary>Ease in that pulls back first (1 → 0 for the exit, read as 1 - BackIn): used to shrink away.</summary>
        public static float BackIn(float k, float overshoot)
        {
            k = Clamp01(k);
            return k * k * ((overshoot + 1f) * k - overshoot);
        }

        /// <summary>A damped wobble (degrees): starts at 0, swings with <paramref name="amplitude"/> and dies out.</summary>
        public static float Wobble(float age, float amplitude, float decayPerSecond, float hertz)
        {
            if (age <= 0f)
                return 0f;
            return amplitude * (float)(Math.Exp(-decayPerSecond * age) * Math.Sin(2.0 * Math.PI * hertz * age));
        }

        /// <summary>
        /// How hard the medallion shakes now (0..1) for its face: annoyed never, angry in short bursts (a huff every
        /// <paramref name="period"/> s), furious all the time with a stronger burst on top.
        /// </summary>
        public static float Shake(int tier, float time, float period, float burst)
        {
            if (tier <= 0 || period <= 0f || burst <= 0f)
                return 0f;
            var phase = time % period;
            if (phase < 0f)
                phase += period;
            var inBurst = phase < burst ? 1f - phase / burst : 0f;
            return tier == 1 ? inBurst : Math.Min(1f, 0.45f + 0.55f * inBurst);
        }

        /// <summary>Phase (0..1) of steam puff <paramref name="index"/> of <paramref name="count"/>, rising at <paramref name="rate"/> per second.</summary>
        public static float PuffPhase(float time, int index, int count, float rate)
        {
            if (count <= 0)
                return 0f;
            var p = time * rate + (float)index / count;
            return p - (float)Math.Floor(p);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
