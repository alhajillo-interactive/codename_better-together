namespace BetterTogether.Bot.Logic
{
    /// <summary>
    /// The "stop it in the green" minigame (plain C#, unit tested): a needle sweeps a bar back and forth; a press with the needle
    /// inside the green zone is a hit and moves the green somewhere else, a miss speeds the needle up. Used by the stone (break
    /// free) and by the cage (escape). Presentation and input stay with the caller; this only keeps the numbers.
    /// </summary>
    public sealed class NeedleGauge
    {
        private float _direction = 1f;

        /// <summary>Where the needle is on the bar (0..1).</summary>
        public float Needle { get; private set; }

        /// <summary>Centre of the green zone on the bar (0..1).</summary>
        public float GreenCenter { get; private set; } = 0.5f;

        /// <summary>Misses since the last reset.</summary>
        public int Misses { get; private set; }

        /// <summary>Hits since the last reset.</summary>
        public int Hits { get; private set; }

        public void Reset(float greenCenter = 0.5f)
        {
            Needle = 0f;
            _direction = 1f;
            GreenCenter = Clamp01(greenCenter);
            Misses = 0;
            Hits = 0;
        }

        /// <summary>Moves the needle: <paramref name="sweepsPerSecond"/> bar widths a second, faster by <paramref name="missSpeedUp"/> per miss.</summary>
        public void Tick(float dt, float sweepsPerSecond, float missSpeedUp)
        {
            var speed = sweepsPerSecond * (1f + missSpeedUp * Misses);
            Needle += _direction * speed * dt;
            if (Needle >= 1f)
            {
                Needle = 1f;
                _direction = -1f;
            }
            else if (Needle <= 0f)
            {
                Needle = 0f;
                _direction = 1f;
            }
        }

        public bool InGreen(float width) => Abs(Needle - GreenCenter) <= width * 0.5f;

        /// <summary>
        /// A press: true on a hit. After a hit the green jumps 35-65 % of the bar away (<paramref name="random01"/> picks where),
        /// never under the needle, and stays whole on the bar.
        /// </summary>
        public bool Press(float width, float random01)
        {
            if (!InGreen(width))
            {
                Misses++;
                return false;
            }

            Hits++;
            var next = Repeat(GreenCenter + 0.35f + Clamp01(random01) * 0.3f);
            var half = width * 0.5f;
            GreenCenter = next < half ? half : next > 1f - half ? 1f - half : next;
            return true;
        }

        private static float Abs(float value) => value < 0f ? -value : value;
        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
        private static float Repeat(float value) => value - (float)System.Math.Floor(value);
    }

    /// <summary>
    /// Mashing a key to break free (plain C#, unit tested): every press fills the meter, which drains by itself, so only quick,
    /// steady mashing fills it. Full = free.
    /// </summary>
    public sealed class StruggleMeter
    {
        /// <summary>0..1.</summary>
        public float Progress { get; private set; }

        public void Reset() => Progress = 0f;

        public void Tick(float dt, float drainPerSecond)
        {
            Progress -= drainPerSecond * dt;
            if (Progress < 0f)
                Progress = 0f;
        }

        /// <summary>A press: true when it fills the meter.</summary>
        public bool Press(float perPress)
        {
            Progress += perPress;
            if (Progress >= 1f)
            {
                Progress = 1f;
                return true;
            }

            return false;
        }
    }
}
