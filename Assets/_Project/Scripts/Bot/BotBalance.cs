using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Balance values of the bots that used to be constants (B4.2). Optional asset in Resources/BotBalance: without it the defaults below
    /// apply (they are the original values). Read-only at runtime. Difficulty (<see cref="BotDifficulty"/>) multiplies on top of these.
    /// </summary>
    [CreateAssetMenu(fileName = "BotBalance", menuName = "Better Together/Bots/Balance")]
    public sealed class BotBalance : ScriptableObject
    {
        [Header("GnomeBotBrain")]
        [Tooltip("Balance value: Escort repick distance.")] public float escortRepickDistance = 1.5f;
        [Tooltip("Balance value: Run speed on.")] public float runSpeedOn = 2.8f;
        [Tooltip("Balance value: Run speed off.")] public float runSpeedOff = 2.2f;
        [Tooltip("Balance value: Catch up distance.")] public float catchUpDistance = 9f;
        [Tooltip("Balance value: Wander min.")] public float wanderMin = 6f;
        [Tooltip("Balance value: Wander max.")] public float wanderMax = 15f;
        [Tooltip("Balance value: Camper avoid.")] public float camperAvoid = 8f;
        [Tooltip("Balance value: Pause min.")] public float pauseMin = 1f;
        [Tooltip("Balance value: Pause max.")] public float pauseMax = 3f;
        [Tooltip("per decision (0.2 s).")] public float hesitateChance = 0.01f;
        [Tooltip("Balance value: Hesitate seconds.")] public float hesitateSeconds = 0.3f;
        [Tooltip("Seconds after turning to stone before the first press.")] public float pressDelayMin = 0.35f;
        [Tooltip("Balance value: Press delay random.")] public float pressDelayRandom = 0.35f;
        [Tooltip("Balance value: Press hz min.")] public float pressHzMin = 5f;
        [Tooltip("5-8 presses per second.")] public float pressHzRandom = 3f;
        [Tooltip("Balance value: Hide react random.")] public float hideReactRandom = 0.3f;
        [Tooltip("Balance value: Hide react per seat.")] public float hideReactPerSeat = 0.075f;
        [Tooltip("Balance value: Hide react max.")] public float hideReactMax = 0.8f;
        [Tooltip("An interruption is never left sooner than this.")] public float hideMinStay = 1f;
        [Tooltip("Balance value: Hide exit threat.")] public float hideExitThreat = 0.3f;
        [Tooltip("Balance value: Hide exit seconds.")] public float hideExitSeconds = 1.5f;
        [Tooltip("Balance value: Flee min distance.")] public float fleeMinDistance = 5f;
        [Tooltip("Balance value: Flee max distance.")] public float fleeMaxDistance = 12f;
        [Tooltip("The refuge is at least this far from the camper.")] public float fleeSafeDistance = 8f;
        [Tooltip("The way there never passes closer than this to the camper.")] public float fleeKeepOut = 3f;
        [Tooltip("Nor does the refuge sit inside this cone in front of him.")] public float fleeFrontAngle = 45f;
        [Tooltip("Balance value: Rescue camper distance.")] public float rescueCamperDistance = 12f;
        [Tooltip("Balance value: Rescue unknown seconds.")] public float rescueUnknownSeconds = 4f;
        [Tooltip("A free human this close to the site counts as the one going.")] public float rescueHumanBlock = 6f;
        [Tooltip("Balance value: Rescue timeout.")] public float rescueTimeout = 25f;
        [Tooltip("Balance value: Rescue cooldown.")] public float rescueCooldown = 8f;
        [Tooltip("Balance value: Rescue start distance.")] public float rescueStartDistance = 2.6f;
        [Tooltip("Balance value: Rescue confirm seconds.")] public float rescueConfirmSeconds = 1.5f;
        [Header("GnomeBotBrain.Carry")]
        [Tooltip("Balance value: Carry retarget seconds.")] public float carryRetargetSeconds = 1f;
        [Tooltip("Balance value: Carry retarget distance.")] public float carryRetargetDistance = 1f;
        [Tooltip("Farther than this (m) from its end the bot walks back before grabbing.")] public float carryRegrabBack = 1.5f;
        [Tooltip("Seconds before a grab that was accepted is tried again.")] public float carryGrabConfirm = 1f;
        [Tooltip("Balance value: Carry release retry.")] public float carryReleaseRetry = 0.25f;
        [Header("GnomeBotBrain.Job")]
        [Tooltip("Final distance to the true spot (the route aims a little off it first).")] public float placeRadius = 0.1f;
        [Tooltip("Human-like placement error of the route target.")] public float placeJitter = 0.12f;
        [Tooltip("Balance value: Land radius.")] public float landRadius = 0.2f;
        [Tooltip("Balance value: Face tolerance.")] public float faceTolerance = 6f;
        [Tooltip("Both partners in place and still this long before acting.")] public float barrierSettle = 0.5f;
        [Tooltip("Look at the partner before boosting.")] public float glanceMin = 0.4f;
        [Tooltip("Balance value: Glance random.")] public float glanceRandom = 0.4f;
        [Tooltip("Balance value: Verb retry.")] public float verbRetry = 0.25f;
        [Tooltip("Balance value: Climb retry.")] public float climbRetry = 0.3f;
        [Tooltip("Let the climb blend finish before hopping off.")] public float mountSettle = 0.5f;
        [Tooltip("Balance value: Mount settle random.")] public float mountSettleRandom = 0.3f;
        [Tooltip("Balance value: Air grace.")] public float airGrace = 0.3f;
        [Tooltip("Balance value: Descent seconds.")] public float descentSeconds = 6f;
        [Tooltip("Balance value: Dwell random.")] public float dwellRandom = 1.5f;
        [Tooltip("Balance value: Missed ledge height.")] public float missedLedgeHeight = 0.5f;
        [Tooltip("After holding a mischief point, wait this long for the master before holding it again.")] public float useConfirmSeconds = 1.5f;
        [Header("GnomeBotBrain.Order")]
        [Tooltip("Balance value: Order sprint distance.")] public float orderSprintDistance = 6f;
        [Header("GnomeBotBrain.Social")]
        [Tooltip("m/s: slower than this the human has no heading to get out of.")] public float humanMovingSpeed = 1f;
        [Tooltip("m per decision: the bot moved less than this, so it has no goal of its own.")] public float botStillStep = 0.1f;
        [Tooltip("Balance value: Side step cooldown.")] public float sideStepCooldown = 1.5f;
        [Tooltip("About 35 degrees either side of the human's heading.")] public float advanceConeCos = 0.82f;
        [Header("BotNavigator")]
        [Tooltip("Balance value: Corner radius.")] public float cornerRadius = 0.3f;
        [Tooltip("Balance value: Arrive radius.")] public float arriveRadius = 0.8f;
        [Tooltip("Balance value: Repath seconds.")] public float repathSeconds = 0.4f;
        [Tooltip("Balance value: Repath distance.")] public float repathDistance = 1f;
        [Tooltip("Balance value: Turn speed.")] public float turnSpeed = 280f;
        [Tooltip("Balance value: Turn in place angle.")] public float turnInPlaceAngle = 60f;
        [Tooltip("Balance value: Step min height.")] public float stepMinHeight = 0.1f;
        [Tooltip("Balance value: Step max height.")] public float stepMaxHeight = 0.45f;
        [Tooltip("Balance value: Jump cooldown.")] public float jumpCooldown = 0.6f;
        [Tooltip("Balance value: Stuck window.")] public float stuckWindow = 2f;
        [Tooltip("Balance value: Stuck progress.")] public float stuckProgress = 0.3f;
        [Tooltip("Balance value: Recovery progress.")] public float recoveryProgress = 1f;
        [Tooltip("after the 2 s window: 4 s stuck in total.")] public float giveUpAfterStuck = 2f;
        [Tooltip("Balance value: Separation radius.")] public float separationRadius = 0.6f;
        [Tooltip("Balance value: Seen half angle.")] public float seenHalfAngle = 55f;
        [Tooltip("Balance value: Seen max distance.")] public float seenMaxDistance = 40f;
        [Tooltip("Balance value: Teleport safe distance.")] public float teleportSafeDistance = 8f;
        [Tooltip("Balance value: Teleport radius.")] public float teleportRadius = 3f;
        [Tooltip("Balance value: Teleport cooldown.")] public float teleportCooldown = 15f;
        [Tooltip("Balance value: Teleport max rise.")] public float teleportMaxRise = 0.45f;
        [Header("BotCoordinator.Pranks")]
        [Tooltip("A human at a point of the prank for longer than this cancels the bots' job.")] public float pointReservedGrace = 3f;
        [Tooltip("A spot and \"its\" TravesuraPoint are never farther apart than this (m).")] public float pointNearest = 2f;
        [Header("BotCoordinator")]
        [Tooltip("Balance value: Min stay seconds.")] public float minStaySeconds = 3f;
        [Tooltip("Balance value: Swap margin.")] public float swapMargin = 0.15f;
        [Tooltip("A bot with more threat than this is not offered a job.")] public float startThreatMax = 0.3f;
        [Tooltip("Balance value: Distance scale.")] public float distanceScale = 3f;
        [Tooltip("On the ledge island this long means success.")] public float ledgeSeconds = 1f;
        [Tooltip("Balance value: Ledge tolerance.")] public float ledgeTolerance = 0.2f;
        [Tooltip("Balance value: Ledge radius.")] public float ledgeRadius = 1.5f;
        [Tooltip("Balance value: Job max seconds.")] public float jobMaxSeconds = 90f;
        [Tooltip("After the end, brains have this long to get down before being let go.")] public float endedGrace = 12f;
        [Tooltip("Balance value: All done grace.")] public float allDoneGrace = 6f;
        [Tooltip("Balance value: Watch check seconds.")] public float watchCheckSeconds = 10f;
        [Tooltip("Balance value: Watch dwell seconds.")] public float watchDwellSeconds = 6f;
        [Tooltip("A stored reservation matches a position this close.")] public float reserveMatch = 0.3f;
        [Header("BotTeamSense")]
        [Tooltip("Balance value: Sight range.")] public float sightRange = 25f;
        [Tooltip("Balance value: Hear range.")] public float hearRange = 9f;
        [Tooltip("Balance value: Forget seconds.")] public float forgetSeconds = 6f;
        [Tooltip("Balance value: Close threat distance.")] public float closeThreatDistance = 6f;
        [Tooltip("Balance value: Facing threat distance.")] public float facingThreatDistance = 10f;
        [Tooltip("Balance value: Facing threat angle.")] public float facingThreatAngle = 40f;
        [Tooltip("Gnome eye above the feet.")] public float eyeHeight = 0.4f;
        [Tooltip("Camper chest above the feet.")] public float chestHeight = 1.2f;

        [Header("BotIntentReader")]
        [Tooltip("Seconds between reads of the intent of each human (5 Hz).")] public float intentTickInterval = 0.2f;
        [Tooltip("A human this close (m) to an active prank point for dwellSeconds counts as going for it.")] public float intentDwellRadius = 4f;
        [Tooltip("Seconds a human must stay near an active point to count as on a mission.")] public float intentDwellSeconds = 2f;
        [Tooltip("Seconds a new state must hold before it is entered (hysteresis).")] public float intentEnterSeconds = 2f;
        [Tooltip("Seconds a state must stop holding before it is left (hysteresis).")] public float intentExitSeconds = 5f;
        [Tooltip("A known camper this close (m) to the human reads as Fleeing.")] public float intentCamperDistance = 8f;
        [Tooltip("A ping within this distance (m) of an active point reads as a mission.")] public float intentPingRadius = 5f;
        [Tooltip("Seconds a ping or a used point stays as evidence of a mission.")] public float intentMissionEvidenceSeconds = 6f;
        [Tooltip("Seconds a taunt or a dance stays as evidence of clowning around.")] public float intentClowningEvidenceSeconds = 6f;
        [Tooltip("Seconds standing within intentIdleMove (m) before the human reads as Idle.")] public float intentIdleSeconds = 6f;
        [Tooltip("Distance (m) the human may drift and still count as standing.")] public float intentIdleMove = 1f;
        [Tooltip("AskTeam: the human counts as saying yes when this close (m) to the place, or after getting this much closer.")] public float askYesDistance = 3f;
        [Tooltip("AskTeam: seconds the human has to answer before it counts as a no.")] public float askWaitSeconds = 8f;
        [Tooltip("AskTeam: seconds without asking again after a no.")] public float askNoCooldown = 45f;
        [Tooltip("AskTeam: seconds without asking again after a yes.")] public float askYesCooldown = 10f;

        [Header("Height graph (B5.1)")]
        [Tooltip("Route cost of a drop.")] public float linkCostDrop = 1f;
        [Tooltip("Route cost of a one-gnome jump.")] public float linkCostJump = 3f;
        [Tooltip("Route cost of a boost (two gnomes).")] public float linkCostBoost = 12f;
        [Tooltip("Route cost of a tower of two.")] public float linkCostTower = 15f;
        [Tooltip("Route cost of a pull-up (B5.2).")] public float linkCostPullUp = 15f;
        [Tooltip("A bot higher than its goal by more than this walks off the nearest edge.")] public float dropMinHeight = 0.05f;
        [Tooltip("Seconds a link a bot needs help with stays valid after the bot asked.")] public float linkNeedSeconds = 3f;
        [Tooltip("Seconds before the same stranded bot asks for help again.")] public float linkCooldown = 6f;
        [Tooltip("A helper farther than this (m) from the link is not asked.")] public float linkHelperMaxDistance = 15f;
        [Tooltip("Seconds before a stranded bot with no free helper asks again.")] public float linkNoHelperRetry = 1.5f;
        [Tooltip("Margin (m) added to an island's bounds when finding which island a point is on.")] public float islandBoundsMargin = 0.3f;
        [Tooltip("Radius (m) of the landing check before a bot drops down.")] public float dropLandingRadius = 0.3f;
        [Tooltip("Generic route: the flyer stands this far back from the link origin.")] public float linkFlyerBack = 0.15f;
        [Tooltip("Generic route: the helper stands this far behind the flyer.")] public float linkBaseToFlyer = 0.65f;
        [Tooltip("Generic route: the tower base stands this far back from the link origin.")] public float linkTowerBase = 0.2f;
        [Tooltip("Generic route: the tower climber waits this far behind the base.")] public float linkClimbBehind = 0.65f;
        [Tooltip("Generic route: the tower base steps this far aside once its rider is up.")] public float linkClearOffset = 1f;
        [Tooltip("Generic route (pull-up): the pulled gnome lands this far past the helper. Keep equal to GnomeAssist _pullInset.")] public float linkPullInset = 0.5f;
        [Tooltip("Pull-up: extra reach (m) a bot accepts between itself and the gnome below, for the jitter of its waiting places.")] public float pullReachSlack = 0.3f;

        [Header("Heights B6: throw, pads, tower of three")]
        [Tooltip("Pad link: extra route cost (s) on top of a jump.")] public float linkCostPadExtra = 2f;
        [Tooltip("Throw link: extra route cost (s) on top of a boost.")] public float linkCostThrowExtra = 3f;
        [Tooltip("Tower of three with a human: extra route cost on top of a tower of two (only searched with allowHuman).")] public float linkCostTower3Extra = 3f;
        [Tooltip("Throw route: the rider waits this far behind the thrower.")] public float linkThrowRiderBehind = 0.65f;
        [Tooltip("Pad: attempts per pad inside padAttemptWindow before the link is marked failed.")] public int padMaxAttempts = 2;
        [Tooltip("Pad: window (s) in which padMaxAttempts are counted.")] public float padAttemptWindow = 20f;
        [Tooltip("Pad: seconds a failed pad link is ignored by the route search.")] public float padBlockSeconds = 60f;
        [Tooltip("Pad: a bot this far (m) above the pad is on the flight (no steering in the air).")] public float padFlightHeight = 0.6f;
        [Tooltip("Tower of three: the human must stand this close (m) to the link origin to trigger it.")] public float tower3Radius = 1.5f;
        [Tooltip("Tower of three: seconds the human must stand there before the bots build the tower.")] public float tower3DwellSeconds = 1.5f;
        [Tooltip("Tower of three: seconds the tower waits for the human to climb before it is undone.")] public float tower3HoldSeconds = 8f;
        [Tooltip("Tower of three: seconds before it is offered again when the human did not climb.")] public float tower3Cooldown = 30f;
        [Tooltip("Tower of three: a ping this close (m) to the destination of the link also triggers it.")] public float tower3PingRadius = 3f;
        [Tooltip("Tower of three: seconds a ping of the human stays valid as a trigger.")] public float tower3PingSeconds = 4f;
        [Tooltip("Lookout: the bot left below stands this far (m) from the link origin (minimum).")] public float lookoutMinDistance = 2f;
        [Tooltip("Lookout: the bot left below stands this far (m) from the link origin (maximum).")] public float lookoutMaxDistance = 4f;
        [Tooltip("Lookout: the watched gnome farther than this (m) from the link destination (the ledge) ends the role.")] public float lookoutReleaseDistance = 6f;
        [Tooltip("Lookout: longest time (s) the role lasts.")] public float lookoutMaxSeconds = 60f;
        [Tooltip("Tower of three: height difference (m) between the human and the link origin that still counts as standing at it.")] public float tower3HeightTolerance = 0.6f;
        [Tooltip("Tower of three: a human farther than this (m) from the link origin does not trigger it with a ping.")] public float tower3PingHumanRange = 6f;
        [Tooltip("Tower of three: seconds before the next offer after the human climbed.")] public float tower3SuccessCooldown = 5f;
        [Tooltip("Lookout: seconds the left-below bot waits for the watched gnome to be up before the role is dropped.")] public float lookoutPendingSeconds = 30f;
        [Tooltip("Lookout: seconds the watched gnome may be off the ledge before the role ends.")] public float lookoutNotUpSeconds = 3f;
        [Tooltip("Lookout: the watched gnome counts as up when it is above the link destination height minus this (m).")] public float lookoutUpTolerance = 0.5f;
        [Tooltip("Lookout: stop radius (m) of the walk to the lookout place.")] public float lookoutStopRadius = 0.8f;
        [Tooltip("Lookout: seconds between two turns to face outwards.")] public float lookoutFaceSeconds = 1f;
        [Tooltip("Lookout: distance (m) of the point the lookout looks at.")] public float lookoutFaceDistance = 5f;
        [Tooltip("Lookout: radius (m) used to snap the lookout place to the NavMesh.")] public float lookoutSampleRadius = 1.5f;
        [Tooltip("Pad: seconds after the last route to a pad before a new route counts as a new attempt.")] public float padFreshSeconds = 4f;
        [Tooltip("Pad: stop radius (m) of the steering in the air towards the landing point.")] public float padSteerStopRadius = 0.3f;
        [Tooltip("Pad: radius (m) used to snap the pad centre to the NavMesh.")] public float padSampleRadius = 1.5f;

        [Header("Team director (B5.4)")]
        [Tooltip("Seconds from the start of the match during which the bots stand in a circle around the human (minimum of the roll).")] public float directorCircleMin = 20f;
        [Tooltip("Same, maximum of the roll.")] public float directorCircleMax = 25f;
        [Tooltip("Seconds into the match when Tina pings the first prank.")] public float directorFirstPingAt = 10f;
        [Tooltip("Radius (m) of the circle around the human.")] public float directorCircleRadius = 2.4f;
        [Tooltip("Late initiative: seconds without a human mission (and since the last initiative) before the bots take it.")] public float directorInitiativeSeconds = 90f;
        [Tooltip("Late initiative: proposals the human must have ignored.")] public int directorInitiativeIgnored = 2;
        [Tooltip("Late initiative: progress (done / needed) must trail the fraction of elapsed time by more than this.")] public float directorBehindMargin = 0.1f;
        [Tooltip("Late initiative: seconds the armed initiative waits for free bots before giving up.")] public float directorInitiativeArmSeconds = 10f;
        [Tooltip("Seconds the human reads as free before Tina proposes a mission.")] public float directorAskDelay = 8f;
        [Tooltip("Accompany: the bots only start the prank when the human is this close (m) to its point; before that Tina guides.")] public float directorJoinDistance = 6f;
        [Tooltip("Guide: Tina walks this far (m) ahead of the human towards the point.")] public float directorGuideAhead = 5f;
        [Tooltip("Guide: seconds between two 'Por aquí' pings of Tina.")] public float directorGuidePingSeconds = 20f;
        [Tooltip("Watch: the lookout stands this far (m) from the prank point.")] public float directorWatchDistance = 5f;
        [Tooltip("Watch and bait: a known camper this close (m) to the prank point or the human counts as near.")] public float directorCamperNear = 14f;
        [Tooltip("Watch: seconds between two warnings '¡Viene!'.")] public float directorWatchBarkSeconds = 12f;
        [Tooltip("Regroup: when every bot is farther than this (m) from the human for regroupSeconds, Tina pings the human's place.")] public float directorRegroupDistance = 14f;
        [Tooltip("Regroup: seconds the bots must be far.")] public float directorRegroupSeconds = 6f;
        [Tooltip("Regroup: seconds between two regroup pings.")] public float directorRegroupCooldown = 25f;
        [Tooltip("Director-owned bots give up their role above this threat (0-1).")] public float directorMaxThreat = 0.4f;
        [Tooltip("Seconds a yes to Tina's question keeps the team accompanying the human.")] public float directorAskYesSeconds = 12f;
        [Tooltip("Mimic: bots within this distance (m) and in line of sight join the human's taunt or dance.")] public float mimicRange = 12f;
        [Tooltip("Mimic: minimum delay (s) before a bot joins.")] public float mimicDelayMin = 0.3f;
        [Tooltip("Mimic: maximum delay (s) before a bot joins.")] public float mimicDelayMax = 0.8f;
        [Tooltip("Mimic: seconds between two rounds of bots joining.")] public float mimicRoundCooldown = 20f;
        [Tooltip("Mimic: seconds a bot dances when it joins a dance.")] public float mimicDanceSeconds = 4f;
        [Tooltip("Mimic: seconds before Pipo laughs again at a failed jump.")] public float mimicLaughCooldown = 10f;
        [Tooltip("Tina's arc: seconds she holds out before pulling towards the mission.")] public float tinaHoldSeconds = 15f;
        [Tooltip("Tina's arc: further seconds of clowning before she gives up and joins.")] public float tinaGiveUpSeconds = 20f;
        [Tooltip("Seconds between two tries to give an order (bait, rescue).")] public float directorOrderRetry = 3f;

        [Header("Tutorial of the mushroom house (BotDirector.Tutorial)")]
        [Tooltip("Seconds after the clock is held before the bots show the first station.")] public float tutorialFirstDemo = 4f;
        [Tooltip("Seconds between two demonstrations of a station by the bots.")] public float tutorialDemoEvery = 14f;
        [Tooltip("Seconds the demonstrating bot stays on top of the station before coming down.")] public float tutorialDemoDwell = 2.5f;
        [Tooltip("A human this close (m, flat) to the foot of a tower or boost link is offered a hand by a bot.")] public float tutorialFootRadius = 1.1f;
        [Tooltip("Seconds between two offers of a hand to the human in the house.")] public float tutorialOfferCooldown = 6f;
        [Tooltip("A human this close (m, flat) to the foot of the way out is going out: the bots stop showing and get ready to help.")] public float tutorialExitNear = 2f;
        [Tooltip("Seconds between two 'Se sale por arriba' pings of the way out.")] public float tutorialExitPingSeconds = 25f;
        [Tooltip("Seconds a demonstration walk may take before the bot gives up.")] public float tutorialShowTimeout = 12f;
        [Tooltip("Seconds between two 'Tira de mí' requests of the last bot left on the pillar.")] public float tutorialPullAskSeconds = 6f;
        [Tooltip("A bot this much lower (m) than the human on the way out climbs after them.")] public float tutorialFollowBelow = 0.4f;

        [Header("Key of the burrow's door (BotDirector.Key)")]
        [Tooltip("Seconds of tutorial after which the bots go for the key on their own, even if the human has not.")] public float keyAutoSeconds = 45f;
        [Tooltip("Seconds between two requests of the bots to the human (carry it to the trunk, climb to the top, put it in).")] public float keyAskSeconds = 7f;
        [Tooltip("Flat distance (m) from the tower foot within which the base of the tower counts as in place.")] public float keyFootTolerance = 0.3f;
        [Tooltip("A human holding the key this close (m, flat) to the trunk's axis is the base: the bots climb onto them.")] public float keyHumanBaseRadius = 1.25f;
        [Tooltip("Flat distance (m) from which a bot picks the key up or climbs onto the base.")] public float keyReach = 0.55f;
        [Tooltip("Seconds a bot walks out of the open door before it is given back to its normal behaviour.")] public float keyExitSeconds = 20f;

        private static BotBalance _current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _current = null;

        /// <summary>Active balance (the Resources asset, or the defaults in code). Never null.</summary>
        public static BotBalance Current
        {
            get
            {
                // Plain reference check: Unity's overloaded == would call into the engine on every one of ~100 reads per tick.
                if (!ReferenceEquals(_current, null))
                    return _current;

                _current = Resources.Load<BotBalance>("BotBalance");
                if (_current == null)
                {
                    _current = CreateInstance<BotBalance>();
                    _current.hideFlags = HideFlags.HideAndDontSave;
                }

                return _current;
            }
        }
    }
}
