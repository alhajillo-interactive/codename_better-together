using System;

namespace BetterTogether.Bot.Logic
{
    /// <summary>
    /// Eases a presentation value toward its target instead of jumping (plain C#, unit tested). Used where a game step changes the
    /// scene's light: the sky follows the repair's progress, the camper's torch follows his rage. Frame-rate independent: about 95 %
    /// of the way is covered in <c>seconds</c>, whatever the frame time.
    /// </summary>
    public static class LightEase
    {
        /// <summary>The value one frame of <paramref name="deltaSeconds"/> later. <paramref name="seconds"/> 0 or less: the target at once.</summary>
        public static float Toward(float current, float target, float deltaSeconds, float seconds)
        {
            if (seconds <= 0f)
                return target;
            if (deltaSeconds <= 0f)
                return current;

            var k = 1f - (float)Math.Exp(-3.0 * deltaSeconds / seconds);
            var next = current + (target - current) * k;
            return Math.Abs(target - next) < 0.0001f ? target : next;
        }
    }
}
