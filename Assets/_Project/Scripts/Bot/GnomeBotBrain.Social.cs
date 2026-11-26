using BetterTogether.Player;
using UnityEngine;
using UnityEngine.AI;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Social profile of the bot (B3.1): the greeting when the escorted human comes close, the shy step, the crouch and the golden-rule
    /// side step. Part of the brain, so it lives only in the master's plain C# object: nothing here is networked (the bark and the
    /// gesture already replicate), and a new master rebuilds it from the seat. No reaction ever runs or flees from the human.
    /// </summary>
    public sealed partial class GnomeBotBrain
    {
        private enum SocialPhase : byte { None, Step, Crouch, Wait }

        private static float HumanMovingSpeed => BotBalance.Current.humanMovingSpeed; // m/s: slower than this the human has no heading to get out of.
        private static float BotStillStep => BotBalance.Current.botStillStep; // m per decision: the bot moved less than this, so it has no goal of its own.
        private static float SideStepCooldown => BotBalance.Current.sideStepCooldown;
        private static float AdvanceConeCos => BotBalance.Current.advanceConeCos; // About 35 degrees either side of the human's heading.

        private static int _gnomeAgentType;
        private static bool _gnomeAgentLooked;

        private readonly BotPersona _persona;
        private float _farSince = -1f;
        private bool _inGreetZone;
        private bool _inCloseZone;
        private float _greetCooldownUntil;
        private float _shyStepCooldownUntil;
        private float _sideStepCooldownUntil;
        private SocialPhase _socialPhase;
        private bool _crouchAfterStep;
        private float _socialUntil;
        private Vector3 _stepGoal;
        private Vector3 _prevHumanPos;
        private Vector3 _prevBotPos;
        private bool _hasPrev;
        private readonly Vector3[] _humanHist = new Vector3[6];
        private int _histHead;
        private int _histCount;

        /// <summary>Persona of this bot's seat (read by the debug overlay and by B3.2/B3.3).</summary>
        public BotPersona Persona => _persona;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSocialStatics()
        {
            _gnomeAgentLooked = false;
            _gnomeAgentType = 0;
        }

        private void ResetSocial()
        {
            _farSince = -1f;
            _inGreetZone = false;
            _inCloseZone = false;
            _hasPrev = false;
            _histCount = 0;
            _socialPhase = SocialPhase.None;
        }

        private void CancelSocial()
        {
            if (_socialPhase != SocialPhase.None)
            {
                _socialPhase = SocialPhase.None;
                _navigator.Stop();
            }
        }

        // 5 Hz, from the escort decision. Greets only when the HUMAN closed the distance (the bot has no goal of its own and the
        // distance to the human's previous position was larger), then applies the golden rule (do not stand in the human's way).
        private void UpdateSocial(PlayerCharacter human, float distance, float now)
        {
            var botPos = _character.transform.position;
            var humanPos = human.transform.position;
            var humanApproached = false;
            if (_hasPrev)
            {
                var botStill = Flat(botPos - _prevBotPos).sqrMagnitude < BotStillStep * BotStillStep;
                var before = Flat(_prevHumanPos - botPos).magnitude; // The human at t-1 against the bot as it is now.
                humanApproached = botStill && before - distance >= _persona.greetApproachMin;
            }

            _prevBotPos = botPos;
            _prevHumanPos = humanPos;
            _hasPrev = true;
            UpdateHeading(humanPos);
            if (_socialPhase != SocialPhase.None)
                return;

            var zone = _persona.minDistance + _persona.greetExtraDistance;
            var inside = distance < zone || (_inGreetZone && distance < zone + _persona.greetLeaveMargin);
            var entered = inside && !_inGreetZone;
            _inGreetZone = inside;
            var close = distance < _persona.minDistance || (_inCloseZone && distance < _persona.minDistance + _persona.greetLeaveMargin);
            var enteredClose = close && !_inCloseZone;
            _inCloseZone = close;

            if (entered && humanApproached && now >= _greetCooldownUntil)
            {
                _greetCooldownUntil = now + _persona.greetCooldown;
                Say(PickGreetBark());
                var highFive = _persona.crowdReaction == CrowdReaction.HighFive;
                // Once per greeting (cooldown above); the wait keeps the bot still while the one-shot plays.
                var gesture = highFive ? PlayerMovement.CoopGesture.HighFive : PlayerMovement.CoopGesture.NodPoint;
                var wait = highFive ? _persona.greetWaitSeconds : _persona.nodWaitSeconds;
                if (_persona.crowdReaction != CrowdReaction.Shy)
                {
                    _movement.PlayCoopGesture(gesture);
                    wait = Mathf.Max(wait, _persona.gestureStillSeconds);
                }

                BeginWait(now, wait);
                return;
            }

            // Shy only: when the human really gets closer than the minimum, one short step aside and a crouch.
            if (_persona.crowdReaction == CrowdReaction.Shy && enteredClose && humanApproached && now >= _shyStepCooldownUntil)
            {
                _shyStepCooldownUntil = now + _persona.greetCooldown;
                BeginShyStep(human, now);
                return;
            }

            TryGoldenRule(human, distance, now);
        }

        // Keeps the last second of the human's positions (one per decision, 5 Hz) to estimate its heading.
        private void UpdateHeading(Vector3 humanPos)
        {
            _humanHist[_histHead] = humanPos;
            _histHead = (_histHead + 1) % _humanHist.Length;
            if (_histCount < _humanHist.Length)
                _histCount++;
        }

        // Heading of the human (unit, flat); false when it is basically standing or there is too little history.
        private bool TryGetHeading(PlayerCharacter human, out Vector3 heading)
        {
            heading = default;
            if (_histCount < 3)
                return false;

            var oldest = _humanHist[(_histHead - _histCount + _humanHist.Length) % _humanHist.Length];
            var delta = Flat(human.transform.position - oldest);
            var seconds = (_histCount - 1) * DecisionInterval;
            if (delta.magnitude / seconds < HumanMovingSpeed)
                return false;

            heading = delta.normalized;
            return true;
        }

        // Golden rule: the human walks straight at the bot and the bot is in the way: step across the heading, walking.
        private void TryGoldenRule(PlayerCharacter human, float distance, float now)
        {
            if (now < _sideStepCooldownUntil || distance > _persona.sideStepTrigger || !TryGetHeading(human, out var heading))
                return;

            var toBot = Flat(_character.transform.position - human.transform.position);
            if (toBot.sqrMagnitude < 0.01f || Vector3.Dot(heading, toBot.normalized) < AdvanceConeCos)
                return;

            _sideStepCooldownUntil = now + SideStepCooldown;
            BeginStep(LateralAxis(heading, toBot), _persona.sideStepDistance, false, now);
        }

        // Axis across the heading, on the side the bot already stands (so the step never brings it closer to the human's line).
        private Vector3 LateralAxis(Vector3 heading, Vector3 toBot)
        {
            var perp = new Vector3(heading.z, 0f, -heading.x);
            var side = Vector3.Dot(perp, toBot);
            if (Mathf.Abs(side) < 0.05f)
                side = (_seat & 1) == 0 ? 1f : -1f;

            return side > 0f ? perp : -perp;
        }

        private BotBark PickGreetBark()
        {
            var lines = _persona.barkLines;
            if (lines != null && lines.Length > 0)
                return lines[_rng.Next(lines.Length)];

            switch (_persona.crowdReaction)
            {
                case CrowdReaction.HighFive: return BotBark.Eh;
                case CrowdReaction.Shy: return BotBark.Puntos;
                default: return BotBark.Vale;
            }
        }

        private void BeginWait(float now, float seconds)
        {
            _socialPhase = SocialPhase.Wait;
            _socialUntil = now + seconds;
            _hasGoal = false;
        }

        // The shy step goes across the human's approach (or across the line between them when it is not moving), then the crouch.
        private void BeginShyStep(PlayerCharacter human, float now)
        {
            var toBot = Flat(_character.transform.position - human.transform.position);
            var heading = toBot.sqrMagnitude > 0.01f ? -toBot.normalized : Vector3.forward;
            if (TryGetHeading(human, out var moving))
                heading = moving;

            if (!BeginStep(LateralAxis(heading, toBot), _persona.shyStepMax, true, now))
            {
                _hasGoal = false;
                BeginCrouch(now);
            }
        }

        // One walking step of at most 'length' along 'axis' with a clear line on the Gnomo NavMesh (shortened to the hit); false when
        // there is no room at all.
        private bool BeginStep(Vector3 axis, float length, bool crouchAfter, float now)
        {
            if (length < 0.1f)
                return false;

            var from = _character.transform.position;
            var filter = new NavMeshQueryFilter { agentTypeID = GnomeAgentType(), areaMask = NavMesh.AllAreas };
            if (!NavMesh.SamplePosition(from, out var start, 0.6f, filter))
                return false;

            var to = start.position + axis.normalized * length;
            if (NavMesh.Raycast(start.position, to, out var hit, filter))
                to = hit.position; // Blocked: the step ends where the NavMesh does.

            if (Flat(to - start.position).magnitude < 0.3f)
                return false;

            _stepGoal = to;
            _crouchAfterStep = crouchAfter;
            _socialPhase = SocialPhase.Step;
            _socialUntil = now + _persona.stepTimeout;
            _hasGoal = false;
            return true;
        }

        private static int GnomeAgentType()
        {
            if (!_gnomeAgentLooked)
            {
                _gnomeAgentLooked = true;
                var count = NavMesh.GetSettingsCount();
                for (var i = 0; i < count; i++)
                {
                    var id = NavMesh.GetSettingsByIndex(i).agentTypeID;
                    if (NavMesh.GetSettingsNameFromID(id) == "Gnomo")
                    {
                        _gnomeAgentType = id;
                        break;
                    }
                }
            }

            return _gnomeAgentType;
        }

        private void BeginCrouch(float now)
        {
            _navigator.Stop();
            _socialPhase = SocialPhase.Crouch; // Phase name kept: the bot now stands still covering its face instead of crouching.
            _socialUntil = now + Mathf.Max(_persona.shyCrouchSeconds, _persona.gestureStillSeconds);
            _movement.PlayCoopGesture(PlayerMovement.CoopGesture.CoverFace); // Once: BeginCrouch runs once per shy step.
        }

        // Every tick while escorting. True when the social reaction drives the bot this tick (the normal escort does not run).
        private bool TickSocial(float now, float dt)
        {
            if (_socialPhase == SocialPhase.None)
                return false;

            if (_escorted == null)
            {
                CancelSocial();
                return false;
            }

            var toHuman = Flat(_escorted.transform.position - _character.transform.position);
            if (_socialPhase == SocialPhase.Step)
            {
                // Always a walk: a single step, then the crouch (shy) or back to the escort.
                _navigator.SetDestination(_stepGoal, false);
                var status = _navigator.Tick(now, dt);
                if (status == BotNavigator.Status.Arrived || status == BotNavigator.Status.Unreachable || status == BotNavigator.Status.GaveUp || now >= _socialUntil)
                {
                    if (_crouchAfterStep)
                        BeginCrouch(now);
                    else
                        CancelSocial();
                }

                return true;
            }

            _navigator.Face(toHuman.sqrMagnitude > 0.04f ? YawOf(toHuman) : _navigator.Yaw, dt);
            if (now >= _socialUntil)
                _socialPhase = SocialPhase.None;

            return true;
        }
    }
}
