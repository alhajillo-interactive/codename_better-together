using UnityEngine;

namespace BetterTogether.Cinematics.Intro
{
    /// <summary>Easing curves of the intro tracks. Cartoon motion never runs linear unless it is a mechanical slide.</summary>
    public enum IntroEase { Linear, In, Out, InOut, OutBack, OutElastic, OutBounce, Hold, Snap }

    public static class IntroEasing
    {
        /// <summary>Maps 0..1 to the eased 0..1 (OutBack and OutElastic overshoot past 1; Hold stays 0, Snap jumps to 1).</summary>
        public static float Evaluate(IntroEase ease, float t)
        {
            t = Mathf.Clamp01(t);
            switch (ease)
            {
                case IntroEase.In: return t * t * t;
                case IntroEase.Out: { var u = 1f - t; return 1f - u * u * u; }
                case IntroEase.InOut: return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
                case IntroEase.OutBack:
                {
                    const float c1 = 1.70158f, c3 = c1 + 1f;
                    var u = t - 1f;
                    return 1f + c3 * u * u * u + c1 * u * u;
                }
                case IntroEase.OutElastic:
                    if (t <= 0f || t >= 1f)
                        return t;
                    return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;
                case IntroEase.OutBounce: return Bounce(t);
                case IntroEase.Hold: return 0f;
                case IntroEase.Snap: return t > 0f ? 1f : 0f;
                default: return t;
            }
        }

        private static float Bounce(float t)
        {
            const float n1 = 7.5625f, d1 = 2.75f;
            if (t < 1f / d1) return n1 * t * t;
            if (t < 2f / d1) { t -= 1.5f / d1; return n1 * t * t + 0.75f; }
            if (t < 2.5f / d1) { t -= 2.25f / d1; return n1 * t * t + 0.9375f; }
            t -= 2.625f / d1;
            return n1 * t * t + 0.984375f;
        }
    }
}
