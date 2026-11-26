using System;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Balance values of how the bots play the list of pranks (B3.4), tuned in the inspector of the MatchManager (Bots).
    /// Read by the <see cref="BotCoordinator"/> on the master; nothing here is networked.
    /// </summary>
    [Serializable]
    public sealed class BotPrankSettings
    {
        [Tooltip("Off: the bots never start a prank on their own (they still answer a human's offer and orders).")]
        public bool enabled = true;
        [Tooltip("Minimum seconds a prank is active before the bots go for it, so the humans get the first chance.")]
        [Min(0f)] public float startDelayMin = 6f;
        [Tooltip("Maximum seconds of that delay (a random value in between).")]
        [Min(0f)] public float startDelayMax = 12f;
        [Tooltip("Seconds between two attempts to start the active prank (no free bots, a human at one of its spots, a cancelled job...).")]
        [Min(0.5f)] public float retrySeconds = 4f;
        [Tooltip("Seconds the bots stay on the ledge after a prank, before they walk down.")]
        [Min(0f)] public float dwellSeconds = 2.5f;
    }
}
