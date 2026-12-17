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
    /// </summary>
    public sealed class CamperRage
    {
        public const float Max = 100f;

        private readonly float _stage;
        private readonly float _disasterBonus;
        private readonly int _disastersToWin;
        private readonly float _annoyanceCeiling;

        /// <param name="annoyanceCeiling">Highest rage the annoyances can reach before the disasters win (0 = one stage per disaster,
        /// as at first).</param>
        public CamperRage(float stageSize = 35f, float disasterBonus = 20f, int disastersToWin = 2, float annoyanceCeiling = 0f)
        {
            _stage = Math.Max(1f, stageSize);
            _disasterBonus = Math.Max(0f, disasterBonus);
            _disastersToWin = Math.Max(1, disastersToWin);
            _annoyanceCeiling = Clamp(annoyanceCeiling, 0f, Max);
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
            : _annoyanceCeiling > 0f ? Math.Min(Max, Math.Max(_annoyanceCeiling, _stage * Disasters))
            : Math.Min(Max, _stage * (Disasters + 1));

        /// <summary>Lowest rage <see cref="Calm"/> can bring him to: what the disasters left (stage × disasters, 100 once they won).</summary>
        public float Floor => Math.Min(Cap, Disasters >= _disastersToWin ? Max : _stage * Disasters);

        /// <summary>0 calm, 1 angry, 2 furious: the stage the meter is in (the walk and idle of the animation).</summary>
        public int Tier => Value >= Threshold(2) ? 2 : Value >= Threshold(1) ? 1 : 0;

        /// <summary>Rage at which milestone <paramref name="k"/> (1..3) is reached: 35, 70, 100 with the default stage.</summary>
        public float Threshold(int k) => k >= 3 ? Max : Math.Min(Max, _stage * k);

        public void Reset()
        {
            Value = 0f;
            Disasters = 0;
            MilestoneMask = 0;
        }

        /// <summary>A new master takes the replicated values back.</summary>
        public void Restore(float value, int disasters, int milestoneMask)
        {
            Disasters = Math.Max(0, disasters);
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
