using System;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>Order kinds of the ping wheel, as sent in <c>MatchManager.RPC_BotOrder</c> (B2.5).</summary>
    public static class BotOrderKind
    {
        /// <summary>"¡Ayuda!": contextual. The best bot does the complementary thing to what the human looks at.</summary>
        public const byte Help = 0;
        /// <summary>"Torre aquí": a bot goes to the point and stands there as the base of a tower.</summary>
        public const byte Tower = 1;
        /// <summary>"Ven": a bot goes to the point.</summary>
        public const byte Come = 2;
        /// <summary>"Distrae": a bot goes to the point and taunts, when the camper is known and the risk is low.</summary>
        public const byte Distract = 3;
        /// <summary>Not a wheel option: the human repeated a ping on the marker of its last order, which cancels it.</summary>
        public const byte Cancel = 255;
    }

    /// <summary>
    /// Balance values of the orders a human gives a bot with the ping wheel (B2.5), tuned in the inspector of the MatchManager (Bots).
    /// Read by the master (RPC validation, coordinator and brains); nothing here is networked.
    /// </summary>
    [Serializable]
    public sealed class BotOrderSettings
    {
        [Tooltip("Farthest (m) an order point may be from the human that gives it. Anything beyond is ignored (the RPC is untrusted).")]
        [Min(1f)] public float maxOrderRange = 60f;
        [Tooltip("Minimum seconds between two orders handled by the master, whoever sends them.")]
        [Min(0f)] public float minOrderInterval = 0.25f;
        [Tooltip("Seconds a bot keeps walking to an order point before it gives up (it says nothing: it just goes back to its business).")]
        [Min(1f)] public float comeTimeoutSeconds = 25f;
        [Tooltip("Distance (m) from the order point at which the bot counts as arrived.")]
        [Min(0.2f)] public float arriveRadius = 1.2f;
        [Tooltip("Seconds a bot stands at the order point as the base of a tower (offering itself) before it gives up.")]
        [Min(1f)] public float towerWaitSeconds = 12f;
        [Tooltip("Seconds a bot taunts near the camper after reaching the point of a Distrae order.")]
        [Min(1f)] public float distractSeconds = 6f;
        [Tooltip("Seconds between taunts of a bot that is distracting.")]
        [Min(0.5f)] public float distractTauntInterval = 2.5f;
        [Tooltip("A Distrae order is refused ('No puedo') when its point is closer than this (m) to the camper's last known position.")]
        [Min(0f)] public float distractMinCamperDistance = 8f;
        [Tooltip("A Distrae order is refused when the camper is not known or the bot's own threat is above this value (0..1).")]
        [Range(0f, 1f)] public float distractMaxThreat = 0.3f;
        [Tooltip("Distance (m) around the point of '¡Ayuda!' within which a cage, a stone gnome, a heavy item or a coop spot counts as its context.")]
        [Min(0.5f)] public float helpContextRadius = 3f;
        [Tooltip("Farthest (m) a bot may be from the order point to take it. Beyond that the closest bot says 'No llego'.")]
        [Min(1f)] public float maxBotDistance = 45f;
        [Tooltip("An order is kept while the bot's threat is under this value (0..1); above it the bot hides and forgets the order.")]
        [Range(0f, 1f)] public float keepOrderBelowThreat = 0.85f;
        [Tooltip("A busy bot (a joke, a prank, a trap, a job among bots) is taken for an order when it is this many metres closer than the closest free bot, or when no free bot is in reach.")]
        [Min(0f)] public float preemptCloserBy = 10f;
    }
}
