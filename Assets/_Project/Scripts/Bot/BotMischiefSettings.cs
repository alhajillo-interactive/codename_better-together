using System;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Balance values of the mischief between bots (B3.3), tuned in the inspector of the MatchManager (Bots). Read by the master only;
    /// nothing here is networked.
    /// </summary>
    [Serializable]
    public sealed class BotMischiefSettings
    {
        [Header("When")]
        [Tooltip("Master switch of the gags between bots.")]
        public bool enabled = true;
        [Tooltip("Highest threat (0-1) any bot may have for a gag to start or go on. Above it the gag is cut at once.")]
        [Range(0f, 1f)] public float maxThreat = 0.3f;
        [Tooltip("Seconds of calm (no threat, nobody stone or caged) until the chance of a gag is at its peak. It starts again from zero after every gag or any action.")]
        [Min(1f)] public float calmRampSeconds = 20f;
        [Tooltip("Chance per second of a gag starting at peak calm for a bot with 'Mischief Weight' 1.")]
        [Range(0f, 1f)] public float chancePerSecond = 0.12f;
        [Tooltip("Seconds after a gag during which no other starts.")]
        [Min(0f)] public float cooldownSeconds = 8f;
        [Tooltip("A bot with a 'Mischief Weight' below this never starts a gag (it can still be the victim).")]
        [Range(0f, 1f)] public float starterMinWeight = 0.15f;
        [Tooltip("Only a bot with a 'Mischief Weight' at least this high plays the imitator.")]
        [Range(0f, 1f)] public float imitatorMinWeight = 0.5f;

        [Header("Audience and places")]
        [Tooltip("A human must see the gag: it has to stand inside this horizontal half angle (degrees) of the human's view...")]
        [Range(10f, 90f)] public float witnessHalfAngle = 55f;
        [Tooltip("... and within this many meters of the gag.")]
        [Min(1f)] public float witnessDistance = 12f;
        [Tooltip("Seconds without a witness after which a running gag ends.")]
        [Min(0.5f)] public float witnessLostSeconds = 3f;
        [Tooltip("No gag this close (m) to a prank point, to the cage or to a human that is at a prank point.")]
        [Min(0f)] public float keepOutDistance = 6f;
        [Tooltip("Most gags on the same victim inside 'Victim Window Seconds'.")]
        [Min(1)] public int maxPerVictim = 2;
        [Tooltip("Window (s) of the per-victim limit.")]
        [Min(1f)] public float victimWindowSeconds = 60f;

        [Header("Three beats")]
        [Tooltip("Anticipation (s): the joker looks at the victim, laughs and walks up slowly.")]
        [Min(0.2f)] public float anticipationSeconds = 0.5f;
        [Tooltip("Walking speed (0-1 of a walk) while the joker sneaks up.")]
        [Range(0.2f, 1f)] public float sneakSpeed = 0.5f;
        [Tooltip("Longest time (s) any gag stays on its approach before it is dropped.")]
        [Min(2f)] public float approachTimeout = 8f;
        [Tooltip("Reaction: the victim chases the joker for a random time between these seconds.")]
        public Vector2 chaseSeconds = new Vector2(3f, 5f);
        [Tooltip("Chance that Tina steps in and scolds instead of the victim chasing (only when she is free and is not the victim).")]
        [Range(0f, 1f)] public float scoldChance = 0.4f;
        [Tooltip("Seconds Tina stands between them and scolds.")]
        [Min(0.5f)] public float scoldSeconds = 2.2f;

        [Header("Gags")]
        [Tooltip("Imitator: distance (m) behind the human.")]
        [Min(0.5f)] public float imitatorDistance = 1.5f;
        [Tooltip("Imitator: seconds the copy lags behind the human.")]
        [Min(0.2f)] public float imitatorLagSeconds = 0.8f;
        [Tooltip("Imitator: the human looking this close (degrees) to the direction of the joker freezes it in a pose.")]
        [Range(10f, 90f)] public float imitatorTurnAngle = 90f;
        [Tooltip("Imitator: the human looking at the joker freezes it only inside this distance (m).")]
        [Min(1f)] public float imitatorWatchDistance = 8f;
        [Tooltip("Imitator: seconds the joker stays frozen.")]
        [Min(0.2f)] public float imitatorFreezeSeconds = 1f;
        [Tooltip("Imitator: how long the gag lasts (s).")]
        public Vector2 imitatorSeconds = new Vector2(8f, 12f);
        [Tooltip("Throw: how far (m) from the victim a free landing must be to launch it that way.")]
        [Min(1f)] public float throwLandingDistance = 3.5f;
        [Tooltip("Throw: no landing with a human closer than this (m) to the spot or to the flight line.")]
        [Min(0.5f)] public float landingHumanClearance = 1.5f;
        [Tooltip("Seconds a bot stays still for a one-shot gesture (shake fist, stiff, wag finger): any movement cuts the clip.")]
        [Min(0.2f)] public float gestureStillSeconds = 1.6f;
        [Tooltip("Throw: seconds the victim stands stiff after landing.")]
        [Min(0.2f)] public float throwStiffSeconds = 1f;
        [Tooltip("Look-at-me: how far (m) in front of the human the two bots build their tower.")]
        [Min(1f)] public float towerFrontDistance = 3f;
        [Tooltip("Look-at-me: sideways shift (m) of the tower so it does not block the human's way.")]
        public float towerSideOffset = 1.5f;
        [Tooltip("Look-at-me: seconds the one on top shows off before jumping.")]
        [Min(0.3f)] public float towerShowSeconds = 1.6f;
        [Tooltip("Ride-on: seconds the bot below lets the other one ride before it turns and drops it.")]
        [Min(0.5f)] public float rideSeconds = 2f;
        [Tooltip("Ride-on: spin speed (deg/s) of the bot below while it shakes the rider off.")]
        [Min(0f)] public float rideSpinSpeed = 540f;
        [Tooltip("Taunt: distance (m) to the victim.")]
        [Min(1f)] public float tauntDistance = 2f;
        [Tooltip("Pass-by: how close (m) the joker brushes the victim.")]
        [Min(0.2f)] public float brushDistance = 0.55f;
        [Tooltip("Pass-by: how far (m) past the victim the joker walks.")]
        [Min(1f)] public float passBeyond = 3f;
        [Tooltip("Reach (m) from which the joker starts the verb on the victim (boost, climb).")]
        [Min(0.5f)] public float verbReach = 1.1f;
        [Tooltip("Longest time (s) the verb of a gag may take before the gag is dropped.")]
        [Min(1f)] public float verbTimeout = 4f;

        [Header("Dance round")]
        [Tooltip("The free bots dance around a human that finished something when it is this close (m).")]
        [Min(1f)] public float danceHumanDistance = 12f;
        [Tooltip("Radius (m) of the ring they dance on.")]
        [Min(1f)] public float danceRingRadius = 2f;
        [Tooltip("Seconds of dancing.")]
        [Min(0.5f)] public float danceSeconds = 2f;
    }
}
