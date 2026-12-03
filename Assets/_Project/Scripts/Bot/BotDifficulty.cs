using BetterTogether.Localization;
using System;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>Bot difficulty level chosen in the lobby (B4.2). The value is the byte replicated by MatchManager.</summary>
    public enum BotDifficultyLevel : byte
    {
        Easy = 0,
        Normal = 1,
        Hard = 2,
    }

    /// <summary>
    /// Multipliers of one difficulty level. Normal is all ones (the behaviour the bots had before B4.2). None of them changes hidden
    /// information or movement speed: bots only think slower or faster, see a bit less or more and take more or less risk.
    /// </summary>
    [Serializable]
    public struct BotDifficultyProfile
    {
        [Tooltip("Multiplies every reaction delay (goal changes, hiding). Never below 0.35 s in absolute terms.")]
        [Min(0.1f)] public float reactionMultiplier;
        [Tooltip("Multiplies how far the bots notice the camper (sight and hearing range).")]
        [Min(0.1f)] public float perceptionRangeMultiplier;
        [Tooltip("Multiplies the distances at which the camper counts as a threat to hide from. Above 1 the bots are more fearful.")]
        [Min(0.1f)] public float fearDistanceMultiplier;
        [Tooltip("Multiplies the distance from a known camper below which a rescue is not started. Below 1 the bots accept more risk.")]
        [Min(0.1f)] public float rescueSafeDistanceMultiplier;
        [Tooltip("Multiplies the chance per second of a gag between bots; its cooldown is divided by it. Above 1 means more chaos.")]
        [Min(0.1f)] public float mischiefFrequencyMultiplier;
        [Tooltip("Multiplies the wait before the bots do a travesura on their own. Above 1 gives the human more time to arrive first.")]
        [Min(0.1f)] public float soloDelayMultiplier;

        public static BotDifficultyProfile Normal => new BotDifficultyProfile
        {
            reactionMultiplier = 1f,
            perceptionRangeMultiplier = 1f,
            fearDistanceMultiplier = 1f,
            rescueSafeDistanceMultiplier = 1f,
            mischiefFrequencyMultiplier = 1f,
            soloDelayMultiplier = 1f,
        };

        public static BotDifficultyProfile Easy => new BotDifficultyProfile
        {
            reactionMultiplier = 1.3f,
            perceptionRangeMultiplier = 0.8f,
            fearDistanceMultiplier = 1.4f,
            rescueSafeDistanceMultiplier = 1.4f,
            mischiefFrequencyMultiplier = 1.5f,
            soloDelayMultiplier = 1.5f,
        };

        public static BotDifficultyProfile Hard => new BotDifficultyProfile
        {
            reactionMultiplier = 0.8f,
            perceptionRangeMultiplier = 1.2f,
            fearDistanceMultiplier = 0.8f,
            rescueSafeDistanceMultiplier = 0.7f,
            mischiefFrequencyMultiplier = 0.6f,
            soloDelayMultiplier = 0.7f,
        };
    }

    /// <summary>
    /// Difficulty profiles of the bots (B4.2), one per level. Optional asset in Resources/BotDifficulty: without it the defaults in code apply.
    /// <see cref="Current"/> is the active profile of this peer; MatchManager sets it from the replicated level (lobby only), so it is fixed
    /// during a match and a new master after a migration already has it. Read-only at runtime.
    /// </summary>
    [CreateAssetMenu(fileName = "BotDifficulty", menuName = "Better Together/Bots/Difficulty")]
    public sealed class BotDifficulty : ScriptableObject
    {
        /// <summary>Absolute lower bound (s) of any bot reaction, whatever the difficulty.</summary>
        public const float ReactionFloor = 0.35f;

        [Tooltip("Profile of the Easy level.")]
        public BotDifficultyProfile easy = BotDifficultyProfile.Easy;
        [Tooltip("Profile of the Normal level (all ones keeps the original behaviour).")]
        public BotDifficultyProfile normal = BotDifficultyProfile.Normal;
        [Tooltip("Profile of the Hard level.")]
        public BotDifficultyProfile hard = BotDifficultyProfile.Hard;

        private static BotDifficulty _asset;
        private static bool _searched;
        private static BotDifficultyProfile _current = BotDifficultyProfile.Normal;
        private static BotDifficultyLevel _level = BotDifficultyLevel.Normal;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _asset = null;
            _searched = false;
            _level = BotDifficultyLevel.Normal;
            _current = BotDifficultyProfile.Normal;
        }

        /// <summary>Active profile of this peer.</summary>
        public static BotDifficultyProfile Current => _current;

        /// <summary>Active level of this peer.</summary>
        public static BotDifficultyLevel Level => _level;

        /// <summary>Makes <paramref name="level"/> (clamped to 0-2) the active one.</summary>
        public static void SetLevel(byte level)
        {
            _level = (BotDifficultyLevel)Mathf.Min(level, (byte)BotDifficultyLevel.Hard);
            if (!_searched)
            {
                _searched = true;
                _asset = Resources.Load<BotDifficulty>("BotDifficulty");
            }

            switch (_level)
            {
                case BotDifficultyLevel.Easy:
                    _current = _asset != null ? _asset.easy : BotDifficultyProfile.Easy;
                    break;
                case BotDifficultyLevel.Hard:
                    _current = _asset != null ? _asset.hard : BotDifficultyProfile.Hard;
                    break;
                default:
                    _current = _asset != null ? _asset.normal : BotDifficultyProfile.Normal;
                    break;
            }
        }

        /// <summary>Spanish name of a level for the lobby.</summary>
        public static string LevelName(byte level)
        {
            switch ((BotDifficultyLevel)Mathf.Min(level, (byte)BotDifficultyLevel.Hard))
            {
                case BotDifficultyLevel.Easy: return Loc.T("bots.facil");
                case BotDifficultyLevel.Hard: return Loc.T("bots.dificil");
                default: return Loc.T("bots.normal");
            }
        }
    }
}
