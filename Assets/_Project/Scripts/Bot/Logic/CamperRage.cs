using System;

namespace BetterTogether.Bot.Logic
{
    /// <summary>
    /// The camper's rage meter, 0 to 100 (plain C#, no engine, unit tested). Small annoyances can only fill the current stage: up to
    /// <see cref="StageSize"/> before the first disaster, twice that after it, and 100 once the disasters that win the match have
    /// happened. A disaster adds <see cref="DisasterBonus"/> and never leaves the meter below StageSize × disasters. Each stage edge is
    /// a milestone; reaching one through an annoyance is a tantrum (a disaster plays its own). The owner replicates
    /// <see cref="Value"/> as a byte and calls <see cref="Restore"/> on a new master.
    /// With an annoyance ceiling (the bot camper's default since the dynamic anger meter), small annoyances fill the meter a little at
    /// a time up to that ceiling instead of one stage, so every prank shows; only the disasters that win take it to 100. Left alone,
    /// <see cref="Calm"/> lowers it slowly, never under the floor the disasters left (<see cref="Floor"/>).
    /// With barriers (Bryan, 2026-12-17: "no deberías poder pasar esta barrera lanzándole cosas", then "que la miel sea la primera
    /// barrera y el motor la segunda"), the meter is cut in parts: the annoyances stop at the lowest barrier still standing, and only
    /// <see cref="Break"/> (the big prank the game ties to that barrier) opens it, puts the rage on it and breaks every barrier under it.
    /// </summary>
    public sealed class CamperRage
    {
        public const float Max = 100f;

        private readonly float _stage;
        private readonly float _disasterBonus;
        private readonly int _disastersToWin;
        private readonly float _annoyanceCeiling;
        private readonly float[] _barriers;

        /// <summary>Most barriers a meter can have (their broken state is replicated as a byte).</summary>
        public const int MaxBarriers = 8;

        /// <param name="annoyanceCeiling">Highest rage the annoyances can reach before the disasters win (0 = one stage per disaster,
        /// as at first).</param>
        /// <param name="barriers">Rage of each barrier, lowest first (the caller keeps the same order to name them by index). Values
        /// at or under 0 are skipped, the rest are kept under the ceiling, at most <see cref="MaxBarriers"/>. Only with a ceiling.</param>
        public CamperRage(float stageSize = 35f, float disasterBonus = 20f, int disastersToWin = 2, float annoyanceCeiling = 0f,
            float[] barriers = null)
        {
            _stage = Math.Max(1f, stageSize);
            _disasterBonus = Math.Max(0f, disasterBonus);
            _disastersToWin = Math.Max(1, disastersToWin);
            _annoyanceCeiling = Clamp(annoyanceCeiling, 0f, Max);

            var count = 0;
            if (barriers != null && _annoyanceCeiling > 0f)
                foreach (var b in barriers)
                    if (b > 0f && count < MaxBarriers)
                        count++;
            _barriers = new float[count];
            count = 0;
            if (barriers != null && _annoyanceCeiling > 0f)
                foreach (var b in barriers)
                    if (b > 0f && count < MaxBarriers)
                        _barriers[count++] = Math.Min(b, _annoyanceCeiling);
            // Stable insertion sort (a handful, once): equal rages keep the caller's order, so indices match its own sorted list.
            for (var i = 1; i < _barriers.Length; i++)
            {
                var item = _barriers[i];
                var j = i - 1;
                while (j >= 0 && _barriers[j] > item)
                {
                    _barriers[j + 1] = _barriers[j];
                    j--;
                }

                _barriers[j + 1] = item;
            }
        }

        /// <summary>How many barriers the meter has.</summary>
        public int BarrierCount => _barriers.Length;

        /// <summary>Rage of barrier <paramref name="index"/> (lowest first).</summary>
        public float BarrierAt(int index) => index >= 0 && index < _barriers.Length ? _barriers[index] : 0f;

        /// <summary>Bit i set once barrier i was broken.</summary>
        public int BrokenMask { get; private set; }

        public bool IsBroken(int index) => (BrokenMask & (1 << index)) != 0;

        /// <summary>Index of the lowest barrier still standing, or -1.</summary>
        public int HoldingIndex
        {
            get
            {
                for (var i = 0; i < _barriers.Length; i++)
                    if (!IsBroken(i))
                        return i;
                return -1;
            }
        }

        /// <summary>True while a barrier still stops the annoyances.</summary>
        public bool BarrierHolds => HoldingIndex >= 0;

        // Highest barrier already broken (0 = none): the rage never sits under it again.
        private float HighestBroken
        {
            get
            {
                var high = 0f;
                for (var i = 0; i < _barriers.Length; i++)
                    if (IsBroken(i))
                        high = Math.Max(high, _barriers[i]);
                return high;
            }
        }

        public float StageSize => _stage;
        public float DisasterBonus => _disasterBonus;
        public int DisastersToWin => _disastersToWin;

        /// <summary>Current rage, 0..100.</summary>
        public float Value { get; private set; }

        /// <summary>Disasters counted so far.</summary>
        public int Disasters { get; private set; }

        /// <summary>Bit k-1 set once milestone k (1, 2 or 3) was reached.</summary>
        public int MilestoneMask { get; private set; }

        /// <summary>0..1, for presentation and the effects of rage.</summary>
        public float Value01 => Value / Max;

        /// <summary>Highest rage reachable now: one stage per disaster, 100 once the match is lost for the camper.</summary>
        public float Cap => Disasters >= _disastersToWin ? Max
            : HoldingIndex >= 0 ? _barriers[HoldingIndex]
            : _annoyanceCeiling > 0f ? Math.Min(Max, Math.Max(_annoyanceCeiling, _stage * Disasters))
            : Math.Min(Max, _stage * (Disasters + 1));

        /// <summary>Lowest rage <see cref="Calm"/> can bring him to: what the disasters left (stage × disasters, 100 once they won).</summary>
        public float Floor => Math.Min(Cap, Disasters >= _disastersToWin ? Max
            : Math.Max(HighestBroken, _stage * Disasters));

        /// <summary>0 calm, 1 angry, 2 furious: the stage the meter is in (the walk and idle of the animation).</summary>
        public int Tier => Value >= Threshold(2) ? 2 : Value >= Threshold(1) ? 1 : 0;

        /// <summary>Rage at which milestone <paramref name="k"/> (1..3) is reached: 35, 70, 100 with the default stage.</summary>
        public float Threshold(int k) => k >= 3 ? Max : Math.Min(Max, _stage * k);

        public void Reset()
        {
            Value = 0f;
            Disasters = 0;
            MilestoneMask = 0;
            BrokenMask = 0;
        }

        /// <summary>A new master takes the replicated values back.</summary>
        public void Restore(float value, int disasters, int milestoneMask, int brokenMask = 0)
        {
            Disasters = Math.Max(0, disasters);
            BrokenMask = brokenMask & ((1 << _barriers.Length) - 1);
            Value = Clamp(value, 0f, Cap);
            MilestoneMask = milestoneMask & 7;
        }

        /// <summary>
        /// An annoyance (or a dance in sight) adds <paramref name="amount"/>, up to the cap of the stage. Returns the milestone (1..3)
        /// reached for the first time by this addition, or 0.
        /// </summary>
        public int Add(float amount)
        {
            if (amount <= 0f)
                return 0;

            Value = Clamp(Value + amount, 0f, Cap);
            return MarkMilestones();
        }

        /// <summary>
        /// Left alone he calms down: lowers the rage by <paramref name="amount"/>, never under <see cref="Floor"/>. The milestones
        /// reached stay reached (a tantrum never plays twice).
        /// </summary>
        public void Calm(float amount)
        {
            if (amount <= 0f || Value <= Floor)
                return;

            Value = Math.Max(Floor, Value - amount);
        }

        /// <summary>
        /// The disasters counted by the car went up to <paramref name="disasters"/>. Returns the milestone reached by it (for logs:
        /// the disaster plays its own tantrum), or 0. A count that did not grow changes nothing.
        /// </summary>
        public int OnDisaster(int disasters)
        {
            if (disasters <= Disasters)
                return 0;

            Disasters = disasters;
            Value = disasters >= _disastersToWin
                ? Max
                : Clamp(Math.Max(Value + _disasterBonus, _stage * disasters), 0f, Cap);
            return MarkMilestones();
        }

        /// <summary>
        /// A big prank opens barrier <paramref name="index"/> and every one under it: the rage goes up to it at least (call before the
        /// prank's own points, so they land past it). Returns the milestone reached by it, or 0. Out of range or already broken: nothing.
        /// </summary>
        public int Break(int index)
        {
            if (index < 0 || index >= _barriers.Length || IsBroken(index))
                return 0;

            BrokenMask |= (1 << (index + 1)) - 1;
            Value = Clamp(Math.Max(Value, _barriers[index]), 0f, Cap);
            return MarkMilestones();
        }

        // Marks every milestone at or under the value; returns the highest one that was new.
        private int MarkMilestones()
        {
            var reached = 0;
            for (var k = 1; k <= 3; k++)
            {
                var bit = 1 << (k - 1);
                if (Value + 0.0001f < Threshold(k) || (MilestoneMask & bit) != 0)
                    continue;

                MilestoneMask |= bit;
                reached = k;
            }

            return reached;
        }

        private static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;
    }

    /// <summary>What rage does to the camper's body (plain C#): faster and rougher as it grows.</summary>
    public static class RageEffects
    {
        /// <summary>Multiplier of the walk and run speed: 1 calm, up to 1 + <paramref name="maxBoost"/> at full rage.</summary>
        public static float SpeedFactor(float rage01, float maxBoost = 0.3f) => 1f + Math.Max(0f, maxBoost) * Clamp01(rage01);

        /// <summary>Multiplier of the kick's strength.</summary>
        public static float KickFactor(float rage01, float maxBoost = 0.5f) => 1f + Math.Max(0f, maxBoost) * Clamp01(rage01);

        /// <summary>Multiplier of how long he keeps chasing before he gives up.</summary>
        public static float PersistenceFactor(float rage01, float maxBoost = 0.5f) => 1f + Math.Max(0f, maxBoost) * Clamp01(rage01);

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
