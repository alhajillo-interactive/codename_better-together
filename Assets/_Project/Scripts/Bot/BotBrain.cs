using BetterTogether.Bot.Logic;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>What the bot is trying to do now.</summary>
    public enum BotGoal : byte
    {
        /// <summary>The level's job: the car repair (or the old campfire dinner on levels without it).</summary>
        Cook,
        Eat,
        Investigate,
        Chase,
        Carry,
        Recover,
    }

    /// <summary>What the brain needs to know, measured in 0..1 by the bot's body every decision.</summary>
    public struct BotSituation
    {
        public bool SausageReady;
        public bool CarryingGnome;
        public bool Stunned;
        public float ChaseCertainty;
        public bool CageFree;
        public float InvestigateInterest;
        public float ListProgress;
        public float CookProgress;
        public bool InRecovery;
        public bool ChaseOnCooldown;
        /// <summary>Metres to the gnome it would chase (a large number when none).</summary>
        public float ChaseDistance;
        /// <summary>That gnome is next to the job (the engine, the exhaust): it is probably setting a trap.</summary>
        public bool GnomeAtWork;
        /// <summary>It carries something heavy (the engine): chasing means dropping it.</summary>
        public bool HoldingHeavy;
        /// <summary>Something thrown just hit him: he leaves the job to go and see where it came from.</summary>
        public bool Alerted;
    }

    /// <summary>
    /// Utility AI: gives every goal a score from the weights in <see cref="Settings"/> (Inspector of the bot) and takes the best. Momentum, a margin and a minimum time keep the bot from dithering,
    /// and <see cref="Pressure"/>, a small director inspired by Alien: Isolation, makes it calm down after a burst of action. Master
    /// only; it can be rebuilt from nothing after a master change.
    /// </summary>
    public class BotBrain
    {
        [System.Serializable]
        public class Settings
        {
            [Header("Weights: the score of each goal (the highest one wins)")]
            [Tooltip("Score of doing the job (the car repair) when nothing else calls.")]
            public float WorkBase = 0.45f;
            [Tooltip("Extra score of the job as it nears the end (times the progress 0..1): close to leaving, he focuses.")]
            public float WorkProgressWeight = 0.2f;
            [Tooltip("Score of chasing a gnome he sees, before the bonuses below.")]
            public float ChaseBase = 0.5f;
            [Tooltip("Extra score of the chase times the certainty (1 = in plain sight, 0.4 = lost behind something).")]
            public float ChaseCertaintyWeight = 0.4f;
            [Tooltip("Extra score of the chase when the gnome is close (full at 0 m, none at Chase Near Distance).")]
            public float ChaseNearWeight = 0.35f;
            [Tooltip("Metres under which a gnome counts as close for Chase Near Weight.")]
            public float ChaseNearDistance = 6f;
            [Tooltip("Extra score of the chase when the gnome is right by the engine or the exhaust (a trap is coming).")]
            public float ChaseAtWorkWeight = 0.4f;
            [Tooltip("Score taken from the chase while he carries the engine (he would have to drop it).")]
            public float ChaseHeavyPenalty = 0.25f;
            [Tooltip("Score taken from the chase during the calm after caging a gnome.")]
            public float ChaseRecoveryPenalty = 0.3f;
            [Tooltip("How much curiosity (a noise, a half-seen gnome, a new statue) is worth.")]
            public float InvestigateWeight = 0.7f;
            [Tooltip("How much less curious he is as the job nears the end (times the progress).")]
            public float InvestigateHurry = 0.15f;
            [Tooltip("How far over the job going to see who threw something at him stands (he drops the job for it; a gnome he can chase may still win).")]
            public float AlertOverWork = 0.3f;
            [Tooltip("Score of eating the cooked sausage (levels with the campfire dinner).")]
            public float EatScore = 1.3f;

            [Header("Priorities: these win over everything below them")]
            [Tooltip("Score of carrying a caught gnome to the cage.")]
            public float CarryScore = 0.95f;
            [Tooltip("Score of getting up after a blast (always first).")]
            public float RecoverScore = 2f;

            [Header("Mission first: the job comes before the gnomes")]
            [Tooltip("On: a gnome only pulls him off the job when it is at the job or within Mission Chase Distance; other gnomes, noises and statues stay just under the job (he notices them and keeps working). Off: the weights above decide alone.")]
            public bool MissionFirst = true;
            [Tooltip("Metres: a gnome closer than this may pull him off the job even if it is not touching it.")]
            public float MissionChaseDistance = 3f;
            [Tooltip("A chase already running goes on out to Mission Chase Distance times this.")]
            public float MissionChaseKeep = 2f;
            [Tooltip("How far under the job a held distraction stays.")]
            public float MissionMargin = 0.05f;

            [Header("Stability")]
            [Tooltip("Score added to the current goal, so it is not dropped for a tiny difference.")]
            public float Momentum = 0.15f;
            [Tooltip("How much better another goal must be.")]
            public float SwitchMargin = 0.1f;
            [Tooltip("Seconds a goal lasts at least, unless something urgent appears.")]
            public float MinGoalSeconds = 1f;

            [Header("Pressure (calms him down after a burst of action)")]
            [Tooltip("Pressure gained per second of chase.")]
            public float PressureGain = 0.08f;
            [Tooltip("Pressure lost per second otherwise.")]
            public float PressureLoss = 0.04f;
            [Tooltip("How much a full pressure lowers the wish to chase, leaving the gnomes room to breathe.")]
            public float PressureDamping = 0.35f;
        }

        private static readonly BotGoal[] Goals = { BotGoal.Cook, BotGoal.Eat, BotGoal.Investigate, BotGoal.Chase, BotGoal.Carry, BotGoal.Recover };

        private readonly Settings _settings;
        private readonly float[] _scores = new float[Goals.Length];
        // Goals held under the job by Mission First: they get no momentum either, so a chase that is no longer allowed ends.
        private readonly bool[] _held = new bool[Goals.Length];
        private float _goalSince;

        public BotGoal Goal { get; private set; } = BotGoal.Cook;

        /// <summary>0 calm, 1 worn out by the action.</summary>
        public float Pressure { get; private set; }

        public BotBrain(Settings settings) => _settings = settings;

        /// <summary>Score of a goal in the last decision, for the debug overlay.</summary>
        public float ScoreOf(BotGoal goal) => _scores[(int)goal];

        public void Reset()
        {
            Goal = BotGoal.Cook;
            Pressure = 0f;
        }

        public void Decide(in BotSituation s, float now, float deltaTime)
        {
            var delta = Goal == BotGoal.Chase ? _settings.PressureGain : -_settings.PressureLoss;
            Pressure = Mathf.Clamp01(Pressure + delta * deltaTime);

            Score(s);

            // A gnome in his arms goes to the cage, always: the gnome is still in sight and close, so the chase would outscore
            // the carry and the bot would stand there holding it until the stone wears off.
            if (s.CarryingGnome && !s.Stunned)
            {
                if (Goal != BotGoal.Carry)
                {
                    Goal = BotGoal.Carry;
                    _goalSince = now;
                }

                return;
            }

            var best = Goal;
            var bestScore = _scores[(int)Goal] + (_held[(int)Goal] ? 0f : _settings.Momentum);
            var urgent = s.Stunned || s.CarryingGnome || s.SausageReady || s.Alerted;
            // A goal the mission holds down (capped under the job) gives way without the usual margin: otherwise a held chase or
            // investigation could never lose to the job (the cap is smaller than the margin).
            var margin = urgent || _held[(int)Goal] ? 0f : _settings.SwitchMargin;
            for (var i = 0; i < Goals.Length; i++)
            {
                if (_scores[i] > bestScore + margin)
                {
                    best = Goals[i];
                    bestScore = _scores[i];
                }
            }

            if (best == Goal || (!urgent && now - _goalSince < _settings.MinGoalSeconds))
                return;

            Goal = best;
            _goalSince = now;
        }

        private void Score(in BotSituation s)
        {
            var w = _settings;
            // Finishing the job makes the bot hurry: less curiosity, more focus.
            var hurry = Mathf.Max(s.ListProgress, s.CookProgress);
            _scores[(int)BotGoal.Cook] = w.WorkBase + w.WorkProgressWeight * s.CookProgress;
            _scores[(int)BotGoal.Eat] = s.SausageReady ? w.EatScore : 0f;
            _scores[(int)BotGoal.Carry] = s.CarryingGnome ? w.CarryScore : 0f;
            _scores[(int)BotGoal.Recover] = s.Stunned ? w.RecoverScore : 0f;

            var chase = 0f;
            if (s.ChaseCertainty > 0f && s.CageFree && !s.ChaseOnCooldown)
            {
                chase = w.ChaseBase + w.ChaseCertaintyWeight * s.ChaseCertainty;
                if (w.ChaseNearDistance > 0f)
                    chase += w.ChaseNearWeight * Mathf.Clamp01(1f - s.ChaseDistance / w.ChaseNearDistance);
                if (s.GnomeAtWork)
                    chase += w.ChaseAtWorkWeight;
                if (s.HoldingHeavy)
                    chase -= w.ChaseHeavyPenalty;
                chase -= Pressure * w.PressureDamping;
                if (s.InRecovery)
                    chase -= w.ChaseRecoveryPenalty;
            }

            _scores[(int)BotGoal.Chase] = Mathf.Max(0f, chase);
            _scores[(int)BotGoal.Investigate] = Mathf.Max(0f, s.InvestigateInterest * (w.InvestigateWeight - w.InvestigateHurry * hurry));
            // Hit by something thrown: finding the thrower comes before the job, whatever the mission says.
            if (s.Alerted)
                _scores[(int)BotGoal.Investigate] = Mathf.Max(_scores[(int)BotGoal.Investigate], _scores[(int)BotGoal.Cook] + w.AlertOverWork);

            // Mission first: the job wins over a gnome that is not at the job nor in his face, and over any curiosity.
            System.Array.Clear(_held, 0, _held.Length);
            if (!w.MissionFirst)
                return;

            var work = _scores[(int)BotGoal.Cook];
            var chaseAllowed = MissionPriority.ChaseAllowed(s.GnomeAtWork, s.ChaseDistance, w.MissionChaseDistance, Goal == BotGoal.Chase, w.MissionChaseKeep);
            Hold(BotGoal.Chase, work, chaseAllowed, w.MissionMargin);
            Hold(BotGoal.Investigate, work, s.Alerted, w.MissionMargin);
        }

        private void Hold(BotGoal goal, float work, bool allowed, float margin)
        {
            var i = (int)goal;
            var capped = MissionPriority.Cap(_scores[i], work, allowed, margin);
            _held[i] = capped < _scores[i] || (!allowed && _scores[i] > 0f);
            _scores[i] = capped;
        }
    }
}
