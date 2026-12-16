namespace BetterTogether.Bot.Logic
{
    /// <summary>
    /// The "stop it in the green" minigame (plain C#, unit tested): a needle sweeps a bar back and forth; a press with the needle
    /// inside the green zone is a hit and moves the green somewhere else, a miss speeds the needle up (up to a cap; a hit brings
    /// it back to its base speed). Used by the stone (break free) and by the cage (escape). Presentation and input stay with the
    /// caller; this only keeps the numbers.
    /// </summary>
    public sealed class NeedleGauge
    {
        private float _direction = 1f;
        // Stretch of the bar the needle covered in the last Tick: a press is judged on it, so a needle that crossed the green
        // between two frames (fast needle, low frame rate) still counts as in the green.
        private float _sweptLow;
        private float _sweptHigh;

        /// <summary>Where the needle is on the bar (0..1).</summary>
        public float Needle { get; private set; }

        /// <summary>Centre of the green zone on the bar (0..1).</summary>
        public float GreenCenter { get; private set; } = 0.5f;

        /// <summary>Misses since the last reset.</summary>
        public int Misses { get; private set; }

        /// <summary>Misses since the last hit: only these speed the needle up, so a hit brings it back to its base speed.</summary>
        public int MissStreak { get; private set; }

        /// <summary>Hits since the last reset.</summary>
        public int Hits { get; private set; }

        public void Reset(float greenCenter = 0.5f)
        {
            Needle = 0f;
            _sweptLow = _sweptHigh = 0f;
            _direction = 1f;
            GreenCenter = Clamp01(greenCenter);
            Misses = 0;
            MissStreak = 0;
            Hits = 0;
        }

        /// <summary>
        /// Moves the needle: <paramref name="sweepsPerSecond"/> bar widths a second, faster by <paramref name="missSpeedUp"/> per
        /// miss since the last hit, never by more than <paramref name="maxSpeedUp"/> in all (fractions of the base speed).
        /// </summary>
        public void Tick(float dt, float sweepsPerSecond, float missSpeedUp, float maxSpeedUp = float.MaxValue)
        {
            var extra = missSpeedUp * MissStreak;
            if (extra > maxSpeedUp)
                extra = maxSpeedUp;

            var previous = Needle;
            Needle += _direction * sweepsPerSecond * (1f + extra) * dt;
            _sweptLow = previous < Needle ? previous : Needle;
            _sweptHigh = previous < Needle ? Needle : previous;
            if (Needle >= 1f)
            {
                Needle = 1f;
                _direction = -1f;
                _sweptHigh = 1f;
            }
            else if (Needle <= 0f)
            {
                Needle = 0f;
                _direction = 1f;
                _sweptLow = 0f;
            }
        }

        /// <summary>
        /// The needle is in the green, or crossed it in the last Tick. <paramref name="grace"/> widens the zone on both sides
        /// (fraction of the bar) for the frame or two between what the player saw and the press.
        /// </summary>
        public bool InGreen(float width, float grace = 0f)
        {
            var low = _sweptLow < Needle ? _sweptLow : Needle;
            var high = _sweptHigh > Needle ? _sweptHigh : Needle;
            var nearest = GreenCenter < low ? low : GreenCenter > high ? high : GreenCenter;
            return Abs(nearest - GreenCenter) <= width * 0.5f + grace;
        }

        /// <summary>
        /// A press: true on a hit. After a hit the green jumps 35-65 % of the bar away (<paramref name="random01"/> picks where),
        /// never under the needle, and stays whole on the bar; the miss streak clears.
        /// </summary>
        public bool Press(float width, float random01, float grace = 0f)
        {
            if (!InGreen(width, grace))
            {
                Misses++;
                MissStreak++;
                return false;
            }

            Hits++;
            MissStreak = 0;
            var next = Repeat(GreenCenter + 0.35f + Clamp01(random01) * 0.3f);
            var half = width * 0.5f;
            GreenCenter = next < half ? half : next > 1f - half ? 1f - half : next;
            // The stretch already swept stays behind: the next press is judged from the needle on.
            _sweptLow = _sweptHigh = Needle;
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
