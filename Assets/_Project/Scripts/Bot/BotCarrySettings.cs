using System;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Balance values of the two-gnome carry of the bots (B2.4), tuned in the inspector of the MatchManager (Bots).
    /// Read by the <see cref="BotCoordinator"/> and the brains on the master; nothing here is networked.
    /// </summary>
    [Serializable]
    public sealed class BotCarrySettings
    {
        [Header("Signals from the human (a bot never helps without one)")]
        [Tooltip("Seconds a human must have carried a heavy item alone before a ping or a look at a bot counts as a request.")]
        [Min(0f)] public float soloSeconds = 2f;
        [Tooltip("Seconds a ping of the human (any ping) counts as a request while they carry a heavy item alone.")]
        [Min(0f)] public float pingWindow = 8f;
        [Tooltip("A ping on the carried item counts when it lands within this distance (m) of the item's far edge.")]
        [Min(0f)] public float pingOnItemMargin = 0.9f;
        [Tooltip("Distance (m) within which a bot looked at by the human counts as the 'look at the bot' signal.")]
        [Min(0f)] public float lookRange = 10f;
        [Tooltip("Half-angle (degrees) of the human's view that counts as looking at a bot.")]
        [Range(1f, 60f)] public float lookAngle = 15f;
        [Tooltip("Seconds the human must keep looking at the bot for it to count.")]
        [Min(0f)] public float lookSeconds = 0.75f;
        [Tooltip("Seconds before an inferred signal (ping or look) may start another help after one ended badly.")]
        [Min(0f)] public float helpCooldown = 8f;
        [Tooltip("A bot farther than this (m) from the item is not asked to help.")]
        [Min(1f)] public float helpMaxDistance = 40f;

        [Header("Approach and grab")]
        [Tooltip("Distance (m) beyond the item's end where the bot stands to grab it.")]
        [Min(0f)] public float standoff = 0.45f;
        [Tooltip("A CarryEnd spot within this distance (m) of the computed end is used instead of it.")]
        [Min(0f)] public float carryEndSnap = 1.5f;
        [Tooltip("Seconds between grab attempts.")]
        [Min(0.05f)] public float grabRetry = 0.3f;
        [Tooltip("Seconds the bot gives a grab before giving up.")]
        [Min(1f)] public float grabTimeout = 8f;
        [Tooltip("Seconds the bot waits at the item for the human to pick it up (request made while only looking at it).")]
        [Min(1f)] public float awaitHumanSeconds = 8f;
        [Tooltip("Seconds the follower waits for the leader to hold the item (bot pair), and the leader for the follower.")]
        [Min(1f)] public float pairFormTimeout = 10f;

        [Header("Following")]
        [Tooltip("Degrees the human's view may differ from the pair axis before the bot helps turning.")]
        [Min(1f)] public float turnEngageAngle = 30f;
        [Tooltip("Degrees under which the bot stops helping turning again (hysteresis).")]
        [Min(0f)] public float turnReleaseAngle = 12f;
        [Tooltip("Strength of the sideways input (0..1) the bot gives to help turning.")]
        [Range(0.1f, 1f)] public float turnStrength = 0.6f;
        [Tooltip("Degrees of difference that give the full strength.")]
        [Min(1f)] public float turnFullAngle = 60f;
        [Tooltip("How fast (1/s) the sideways input follows its target, so it is smooth.")]
        [Min(0.5f)] public float turnSharpness = 4f;

        [Header("Tension")]
        [Tooltip("Span ratio (distance / MaxGnomeSpan, as CarryTension) above which the pair counts as strained. The authority drops the item at about 1.19, so keep this between the resting ratio (about 0.9) and that.")]
        [Range(0.5f, 1.5f)] public float tensionRatio = 1.05f;
        [Tooltip("Seconds strained before the follower lets go.")]
        [Min(0f)] public float tensionSeconds = 1f;
        [Tooltip("Seconds after a strained release before the bot grabs again, if the request still stands.")]
        [Min(0f)] public float regrabDelay = 0.5f;
        [Tooltip("Times a bot lets go and grabs again in one job before the job is dropped.")]
        [Min(0)] public int maxRegrabs = 3;

        [Header("Ending")]
        [Tooltip("Seconds a bot keeps trying to let go of the item when the job ended.")]
        [Min(0.5f)] public float releaseTimeout = 3f;
        [Tooltip("Longest a help job may last (s); the human decides when to put the item down, so this is long.")]
        [Min(10f)] public float helpMaxSeconds = 300f;

        [Header("Bot pair (B3, debug F9)")]
        [Tooltip("The leader waits while the span ratio exceeds the one it had when the pair formed by more than this margin.")]
        [Range(0.02f, 0.5f)] public float leaderWaitMargin = 0.1f;
        [Tooltip("A grab is only tried within this fraction of MaxGnomeSpan (horizontal) of the other holder, so it never breaks the pair.")]
        [Range(0.3f, 1f)] public float grabSpanFraction = 0.9f;
        [Tooltip("Metres from the destination at which the leader counts as arrived (flat distance).")]
        [Min(0.3f)] public float arriveRadius = 1.2f;
        [Tooltip("Longest a bot pair carry may last (s).")]
        [Min(10f)] public float pairMaxSeconds = 120f;
        [Tooltip("F9 debug: the destination is this far (m) from the item, in front of the local player.")]
        [Min(1f)] public float debugCarryDistance = 6f;

        [Header("Recovery after a master change")]
        [Tooltip("Seconds a bot must have been out of any carry job, still holding a heavy item, before it is adopted again or lets go.")]
        [Min(0.5f)] public float orphanSeconds = 1.5f;
    }
}
