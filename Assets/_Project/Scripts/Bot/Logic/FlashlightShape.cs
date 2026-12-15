using System;

namespace BetterTogether.Bot.Logic
{
    /// <summary>Sizes of the camper's flashlight look: the beam stops at the ground and leaves a pool of light there (plain C#, unit tested).</summary>
    public static class FlashlightShape
    {
        /// <summary>Uniform scale of the beam so it ends where it hits something (a cone scaled from its tip keeps its angle).</summary>
        public static float BeamScale(bool hit, float hitDistance, float length, float minScale)
        {
            if (!hit || length <= 0f)
                return 1f;
            return Math.Max(minScale, Math.Min(1f, hitDistance / length));
        }

        /// <summary>Width (m) of the pool of light at <paramref name="distance"/> for a beam of that half angle, plus a small margin.</summary>
        public static float PoolWidth(float distance, float halfAngleDegrees, float margin)
        {
            var tan = (float)Math.Tan(halfAngleDegrees * Math.PI / 180.0);
            return 2f * tan * Math.Max(0f, distance) + margin;
        }

        /// <summary>
        /// How much longer than wide the pool gets on a slanted surface: 1 when the beam hits it head on, longer as it grazes it,
        /// never more than <paramref name="maxStretch"/>. <paramref name="cosIncidence"/> is the cosine between the beam and the normal.
        /// </summary>
        public static float Stretch(float cosIncidence, float maxStretch)
        {
            var cos = Math.Abs(cosIncidence);
            return cos * maxStretch <= 1f ? maxStretch : 1f / cos;
        }

        /// <summary>The pool fades out over the last part of the reach, so it never pops in or out.</summary>
        public static float PoolFade(float distance, float reach)
        {
            if (reach <= 0f)
                return 0f;
            var t = distance / reach;
            return t <= 0.7f ? 1f : Math.Max(0f, (1f - t) / 0.3f);
        }

        /// <summary>The beam breathes with the rage: steady when calm, up to ±<paramref name="amount"/> at full rage.</summary>
        public static float RagePulse(float rage01, float amount, float wave) =>
            1f + amount * Math.Max(0f, Math.Min(1f, rage01)) * Math.Max(-1f, Math.Min(1f, wave));
    }
}
