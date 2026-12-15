using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>How a bot reacts when a human gnome gets close (B3.1). No reaction ever makes a bot run away from a human.</summary>
    public enum CrowdReaction : byte
    {
        /// <summary>Greets with the taunt gesture and "¡Eh!".</summary>
        HighFive,
        /// <summary>Turns, says "Vale" and waits a moment.</summary>
        Nod,
        /// <summary>Says "...", takes at most one walking step back and crouches for a second.</summary>
        Shy,
    }

    /// <summary>
    /// Social profile of a bot personality (B3.1): how far it stays from the human it escorts, whether it comes closer by itself and how
    /// it reacts when the human comes close. One asset per seat in Resources/BotPersona{seat} (optional): without it the defaults of
    /// <see cref="ForSeat"/> apply (seat 1 Ramon, seat 2 Tina, seat 3 Pipo). The persona is chosen by seat, never by the bot's name, so a new
    /// master that rebuilds the brains gets the same persona. Read-only at runtime; the brain only reads it.
    /// </summary>
    [CreateAssetMenu(fileName = "BotPersona", menuName = "Better Together/Bots/Persona")]
    public sealed class BotPersona : ScriptableObject
    {
        private const int KnownSeats = 3;

        [Header("Identity")]
        [Tooltip("Name of the personality (debug overlay only).")]
        public string displayName = "Bot";

        [Header("Distance to the human (hysteresis)")]
        [Tooltip("Closest comfortable distance (m) to the human. Closer than this the bot never walks away: it turns to the human (Shy takes one short step).")]
        [Min(0.5f)] public float minDistance = 2.5f;
        [Tooltip("Farthest comfortable distance (m). Farther than this for 'Hold Seconds' the bot walks back into the band.")]
        [Min(1f)] public float maxDistance = 4.5f;
        [Tooltip("Seconds beyond the far threshold before the bot walks in (stops it dithering at the edge of the band).")]
        [Min(0f)] public float holdSeconds = 1f;
        [Tooltip("The bot closes in on a still human by itself. Off: it only follows once the human walks away.")]
        public bool approachOnOwn;
        [Tooltip("Where the bot stands round the human: degrees away from straight behind (0 = directly behind, 90 = at the side). Never in front.")]
        public Vector2 escortSideRange = new Vector2(40f, 110f);

        [Header("When the human comes close")]
        [Tooltip("How the bot reacts when the human enters 'Min Distance' plus 'Greet Extra Distance'.")]
        public CrowdReaction crowdReaction = CrowdReaction.Nod;
        [Tooltip("Meters added to 'Min Distance' for the greeting to start.")]
        [Min(0f)] public float greetExtraDistance = 1f;
        [Tooltip("Seconds before the same bot greets again.")]
        [Min(0f)] public float greetCooldown = 20f;
        [Tooltip("Shy only: the longest step back (m). Always walking, never a sprint.")]
        [Min(0f)] public float shyStepMax = 1f;
        [Tooltip("Shy only: seconds spent crouched after the step.")]
        [Min(0f)] public float shyCrouchSeconds = 0.8f;
        [Tooltip("Extra meters beyond the greeting range before the bot counts the human as gone (stops a double greeting at the edge).")]
        [Min(0f)] public float greetLeaveMargin = 0.75f;
        [Tooltip("Smallest distance (m) the human must close between two decisions (0.2 s) for the bot to count it as the human approaching.")]
        [Min(0f)] public float greetApproachMin = 0.15f;
        [Tooltip("Seconds the bot stands and looks at the human after a High Five greeting.")]
        [Min(0f)] public float greetWaitSeconds = 0.8f;
        [Tooltip("Seconds the bot stands and looks at the human after a Nod or a Shy greeting.")]
        [Min(0f)] public float nodWaitSeconds = 0.6f;
        [Tooltip("Seconds the bot stands still after a social gesture (high five, nod and point, cover face, shrug...): the one-shot clip is cut by any movement.")]
        [Min(0f)] public float gestureStillSeconds = 1.6f;
        [Tooltip("Longest time (s) a step may last before the bot gives it up.")]
        [Min(0.5f)] public float stepTimeout = 1.5f;
        [Tooltip("Golden rule: when the human walks straight at the bot closer than this (m), the bot steps aside, walking, across the human's heading.")]
        [Min(0f)] public float sideStepTrigger = 2.5f;
        [Tooltip("Length (m) of that side step.")]
        [Min(0.3f)] public float sideStepDistance = 1.2f;
        [Tooltip("Lines the bot may say when it greets (random one). Empty: the default line of its reaction.")]
        public BotBark[] barkLines;

        [Header("Reaction time")]
        [Tooltip("Shortest and longest pause (s) before the bot sets off toward a new goal. Never below 0.35 s, never above 0.8 s.")]
        public Vector2 reactionRange = new Vector2(0.35f, 0.6f);

        [Header("Without a human gnome")]
        [Tooltip("Seat of the bot it clings to while it wanders (0 = wanders alone).")]
        [Min(0)] public int wanderAnchorSeat;
        [Tooltip("Distance (m) to the anchor bot while wandering.")]
        public Vector2 wanderAnchorRange = new Vector2(1.5f, 3.5f);

        [Header("Mischief (used by B3.2 and B3.3)")]
        [Tooltip("How much this bot looks for trouble, 0 to 1.")]
        [Range(0f, 1f)] public float mischiefWeight;
        [Tooltip("How much the other bots like this one as the butt of their gags, 0 to 1 (B3.3).")]
        [Range(0f, 1f)] public float mischiefVictimWeight = 0.5f;
        [Tooltip("Chance that an accepted offer turns into a prank (B3.2).")]
        [Range(0f, 1f)] public float prankChance;
        [Tooltip("Shortest and longest cooldown (s) between pranks (B3.2).")]
        public Vector2 prankCooldownRange = new Vector2(45f, 90f);

        [Header("Prank balance (B3.2)")]
        [Tooltip("Seconds before the same human can be pranked again.")]
        [Min(0f)] public float prankPerHumanCooldown = 60f;
        [Tooltip("Threat (0-1) from which a prank is not started or is dropped.")]
        [Range(0f, 1f)] public float prankMaxThreat = 0.3f;
        [Tooltip("No prank while the camper is closer than this (m).")]
        [Min(0f)] public float prankCamperDistance = 12f;
        [Tooltip("No prank while the camper was noticed less than this many seconds ago.")]
        [Min(0f)] public float prankCamperKnownSeconds = 5f;
        [Tooltip("No prank while the human is within this distance (m) of a point of the active travesura.")]
        [Min(0f)] public float prankPointDistance = 6f;
        [Tooltip("Distance (m) the bot stands from the human to offer; boost reach is 1.1 m, so keep it below that.")]
        [Min(0.3f)] public float prankStandDistance = 0.9f;
        [Tooltip("Distance (m) at which the walk to the human ends and the offer starts.")]
        [Min(0.3f)] public float prankArriveDistance = 1.1f;
        [Tooltip("Seconds the bot may take to reach the human before giving up.")]
        [Min(1f)] public float prankApproachTimeout = 10f;
        [Tooltip("Seconds before the next try after a prank was dropped before the offer.")]
        [Min(0f)] public float prankFailCooldown = 10f;
        [Tooltip("Seconds an offer stays up waiting for the human's key.")]
        [Min(1f)] public float prankOfferSeconds = 4f;
        [Tooltip("The offer is dropped when the human walks farther than this (m).")]
        [Min(1f)] public float prankLeaveDistance = 3.5f;
        [Tooltip("Seconds the carousel lasts.")]
        [Min(0.5f)] public float prankCarouselSeconds = 3f;
        [Tooltip("Radius (m) of the carousel circle.")]
        [Min(0.5f)] public float prankCarouselRadius = 1.5f;
        [Tooltip("Share of pranks that are a carousel instead of the bait and switch (0-1).")]
        [Range(0f, 1f)] public float prankRideChance = 0.4f;
        [Tooltip("Extra metres (air control) added to the boost's horizontal reach when looking for a SafeLanding.")]
        [Min(0f)] public float prankLandingSlack = 0.8f;

        [Header("Live hat (B4.1)")]
        [Tooltip("Chance (0-1) that the joker climbs onto a free human's head once the cooldown is over and the conditions hold. 0 = never (only Ramon has it).")]
        [Range(0f, 1f)] public float hatChance;
        [Tooltip("Shortest and longest cooldown (s) between live hats.")]
        public Vector2 hatCooldownRange = new Vector2(60f, 120f);
        [Tooltip("Shortest and longest time (s) the bot stays on the human's head.")]
        public Vector2 hatDurationRange = new Vector2(6f, 10f);
        [Tooltip("Seconds of 'jeje' before the bot walks to the human's back.")]
        [Min(0f)] public float hatAnticipationSeconds = 0.5f;
        [Tooltip("Seconds before the next roll when the cooldown is over but the dice or the conditions said no.")]
        [Min(1f)] public float hatRetrySeconds = 15f;
        [Tooltip("Seconds the bot may take to reach the human and climb before giving up.")]
        [Min(1f)] public float hatApproachTimeout = 8f;
        [Tooltip("Distance (m) behind the human the bot walks to before trying to climb.")]
        [Min(0.3f)] public float hatBehindDistance = 0.9f;
        [Tooltip("Seconds between climb attempts once close to the human.")]
        [Min(0.1f)] public float hatClimbRetrySeconds = 0.6f;
        [Tooltip("Distance (m) from the human's head at which the bot starts trying to climb.")]
        [Min(0.3f)] public float hatClimbDistance = 1.4f;

        private static readonly BotPersona[] Defaults = new BotPersona[KnownSeats];
        private static readonly BotPersona[] Loaded = new BotPersona[KnownSeats];
        private static readonly bool[] Searched = new bool[KnownSeats];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            for (var i = 0; i < KnownSeats; i++)
            {
                Defaults[i] = null;
                Loaded[i] = null;
                Searched[i] = false;
            }
        }

        /// <summary>The persona of a seat (1-based; seats past the third repeat the three). Never null.</summary>
        public static BotPersona ForSeat(int seat)
        {
            var index = Mathf.Max(0, seat - 1) % KnownSeats;
            if (Loaded[index] == null && !Searched[index])
            {
                Searched[index] = true;
                Loaded[index] = Resources.Load<BotPersona>("BotPersona" + (index + 1));
            }

            if (Loaded[index] != null)
                return Loaded[index];

            if (Defaults[index] == null)
                Defaults[index] = CreateDefault(index);

            return Defaults[index];
        }

        private static BotPersona CreateDefault(int index)
        {
            var p = CreateInstance<BotPersona>();
            p.hideFlags = HideFlags.HideAndDontSave;
            switch (index)
            {
                case 0: // Ramon, the joker: comes looking for you.
                    p.displayName = "Ramón";
                    p.minDistance = 1.5f;
                    p.maxDistance = 3f;
                    p.approachOnOwn = true;
                    p.escortSideRange = new Vector2(40f, 110f);
                    p.crowdReaction = CrowdReaction.HighFive;
                    p.reactionRange = new Vector2(0.35f, 0.5f);
                    p.mischiefWeight = 1f;
                    p.mischiefVictimWeight = 0.15f;
                    p.prankChance = 0.3f;
                    p.hatChance = 0.5f;
                    break;
                case 1: // Tina, the strategist: stands at your side.
                    p.displayName = "Tina";
                    p.minDistance = 2.5f;
                    p.maxDistance = 4.5f;
                    p.approachOnOwn = false;
                    p.escortSideRange = new Vector2(70f, 100f);
                    p.crowdReaction = CrowdReaction.Nod;
                    p.reactionRange = new Vector2(0.45f, 0.65f);
                    p.mischiefWeight = 0.2f;
                    p.mischiefVictimWeight = 0.3f;
                    break;
                default: // Pipo, the shy one: follows, never leaves, keeps close to Tina on his own.
                    p.displayName = "Pipo";
                    p.minDistance = 3.5f;
                    p.maxDistance = 6f;
                    p.approachOnOwn = false;
                    p.escortSideRange = new Vector2(30f, 70f);
                    p.crowdReaction = CrowdReaction.Shy;
                    p.reactionRange = new Vector2(0.6f, 0.8f);
                    p.wanderAnchorSeat = 2;
                    p.mischiefWeight = 0.1f;
                    p.mischiefVictimWeight = 1f;
                    break;
            }

            return p;
        }
    }
}
