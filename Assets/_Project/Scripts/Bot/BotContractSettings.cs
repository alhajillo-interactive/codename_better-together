using System;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Balance values of the contract between bots and humans (B2.3), tuned in the inspector of the MatchManager (Bots).
    /// Read by the <see cref="BotCoordinator"/> on the master; nothing here is networked.
    /// </summary>
    [Serializable]
    public sealed class BotContractSettings
    {
        [Tooltip("A free human gnome within this distance (m) of its place is offered the place before two bots are used.")]
        [Min(0f)] public float offerRange = 15f;
        [Tooltip("Minimum seconds the bot waits for the human once it stands at its spot with the offer up.")]
        [Min(0f)] public float offerWaitMin = 3f;
        [Tooltip("Maximum seconds of that wait (a random value in between, so bots do not all wait the same).")]
        [Min(0f)] public float offerWaitMax = 5f;
        [Tooltip("Seconds before the same offer may be made again after the human ignored it.")]
        [Min(0f)] public float offerCooldown = 25f;
        [Tooltip("Distance (m) from the complementary spot at which the human counts as taking the place.")]
        [Min(0f)] public float assumeRadius = 1.2f;
        [Tooltip("Seconds a human who took a place waits for the bot before it says 'Ya voy' and another bot is looked for.")]
        [Min(0f)] public float humanMaxWait = 3f;
        [Tooltip("Distance (m) from a spot at which a human gnome reserves it: no bot uses it.")]
        [Min(0f)] public float reserveRadius = 1.5f;
        [Tooltip("Vertical tolerance (m) of a reservation: a human on another floor does not reserve the spot.")]
        [Min(0f)] public float reserveHeight = 2f;
        [Tooltip("Seconds a spot stays reserved after the human moved away from it.")]
        [Min(0f)] public float reserveLingerSeconds = 3f;
        [Tooltip("Seconds a human can be caged or stone before its reservations expire and the bots may finish their own work.")]
        [Min(0f)] public float frozenExpireSeconds = 20f;
    }
}
