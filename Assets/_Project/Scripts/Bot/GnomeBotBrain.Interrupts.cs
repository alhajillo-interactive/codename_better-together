using BetterTogether.Diagnostics;
using BetterTogether.Environment;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// The three fixed interruptions of a gnome bot (B1.2), in priority order: stone, the camper is a threat, a teammate needs rescue.
    /// Master only (the brain exists only there). Times are the runner's simulation time; nothing is networked.
    /// </summary>
    public sealed partial class GnomeBotBrain
    {
        // ---- Interruption 1: stone (every tick) ----

        // True while the bot is stone: it stands still and mashes the interact key at a human pace until it breaks free.
        // The freeze itself (IsFrozen) is applied by Petrifiable.FixedUpdateNetwork on the owner, bot or not.
        private bool TickStone(float now)
        {
            if (_stone == null || !_stone.IsStone)
            {
                if (_wasStone)
                {
                    _wasStone = false;
                    if (_pressedThisFreeze && _capture != null && !_capture.IsCaged && Telemetry.Enabled)
                        Telemetry.Begin("bot_freed_self", _character).Int("seat", _seat).Send();

                    _pressedThisFreeze = false;
                    ResumeNormal();
                }

                return false;
            }

            if (!_wasStone)
            {
                _wasStone = true;
                _pressedThisFreeze = false;
                CancelInterrupts();
                _nextPress = now + PressDelayMin + (float)_rng.NextDouble() * PressDelayRandom;
                if (Telemetry.Enabled)
                    Telemetry.Begin("bot_interrupt", _character).Str("type", "stone").Int("seat", _seat).Send();
            }

            _intent.Crouch = false;
            _navigator.ZeroIntent();
            _hasGoal = false;
            if (now >= _nextPress)
            {
                if (_stone.BotPress())
                    _pressedThisFreeze = true;

                _nextPress = now + 1f / (PressHzMin + (float)_rng.NextDouble() * PressHzRandom);
            }

            return true;
        }

        // ---- Interruption 2: the camper is a threat (5 Hz) ----

        // Returns true while hiding or fleeing owns the bot.
        private bool UpdateHide(float now, float threat)
        {
            if (!_hiding)
            {
                if (threat < BotTeamSense.ThreatMedium)
                {
                    _threatSince = -1f;
                    return false;
                }

                if (_threatSince < 0f)
                {
                    _threatSince = now;
                    _hideReact = Mathf.Max(BotDifficulty.ReactionFloor, Mathf.Clamp(HideReactBase + (float)_rng.NextDouble() * HideReactRandom + HideReactPerSeat * (_seat - 1), HideReactBase, HideReactMax) * BotDifficulty.Current.reactionMultiplier);
                }

                // The bot keeps doing what it was doing while it "notices".
                if (now - _threatSince < _hideReact)
                    return false;

                EnterHide(now);
                return true;
            }

            if (threat >= HideExitThreat)
                _calmSince = -1f;
            else if (_calmSince < 0f)
                _calmSince = now;

            if (now >= _hideStayUntil && _calmSince >= 0f && now - _calmSince >= HideExitSeconds)
            {
                _hiding = false;
                _threatSince = -1f;
                _calmSince = -1f;
                _intent.Crouch = false;
                ResumeNormal();
                return false;
            }

            return true;
        }

        private void EnterHide(float now)
        {
            EndRescue(now, "abandon", true);
            _hiding = true;
            _hideStayUntil = now + HideMinStay;
            _calmSince = -1f;
            _hasGoal = false;
            _arrivedPause = false;
            _navigator.Stop();
            if (Telemetry.Enabled)
                Telemetry.Begin("bot_interrupt", _character).Str("type", "hide").Int("seat", _seat).Send();

            // Tall grass: crouch right here. Otherwise run to a refuge away from the camper, else freeze and let the ornament disguise happen.
            _state = State.HideStill;
            if (TallGrassField.Contains(_character.transform.position))
                return;

            if (TryGetThreatPosition(out var threatPosition, out var hasForward, out var threatForward)
                && TryPickRefuge(threatPosition, hasForward, threatForward, out var refuge))
            {
                _goal = refuge;
                _hasGoal = true;
                _state = State.Flee;
            }
        }

        // Where the danger is, from what a gnome knows: the remembered camper, else an active camera pointing at the bot.
        private bool TryGetThreatPosition(out Vector3 position, out bool hasForward, out Vector3 forward)
        {
            forward = default;
            hasForward = false;
            if (_team != null && _team.CamperKnown)
            {
                position = _team.LastKnownPosition;
                hasForward = _team.TryGetLastSeenForward(out forward);
                return true;
            }

            var gazes = CamperGaze.All;
            for (var i = 0; i < gazes.Count; i++)
            {
                var gaze = gazes[i];
                if (gaze != null && gaze.Runner == _character.Runner && gaze.IsActive)
                {
                    position = gaze.transform.position;
                    forward = gaze.LookDirection;
                    hasForward = true;
                    return true;
                }
            }

            position = default;
            return false;
        }

        // A point on the Gnomo NavMesh far from the camper, outside his view cone, reached by a line that does not pass near him. Tall grass wins.
        private bool TryPickRefuge(Vector3 threat, bool hasForward, Vector3 threatForward, out Vector3 refuge)
        {
            refuge = default;
            var origin = _character.transform.position;
            var away = Flat(origin - threat);
            if (away.sqrMagnitude < 0.01f)
                away = Flat(_character.transform.forward);
            away.Normalize();
            var found = false;
            var foundGrass = false;
            for (var i = 0; i < FleeTries; i++)
            {
                var angle = Mathf.Lerp(-100f, 100f, (float)_rng.NextDouble());
                var distance = Mathf.Lerp(FleeMinDistance, FleeMaxDistance, (float)_rng.NextDouble());
                var candidate = origin + Quaternion.Euler(0f, angle, 0f) * away * distance;
                if (!_navigator.TrySample(candidate, 2f, out var sampled))
                    continue;

                var fromThreat = Flat(sampled - threat);
                if (fromThreat.magnitude < FleeSafeDistance)
                    continue;

                if (hasForward && Vector3.Angle(Flat(threatForward), fromThreat) < FleeFrontAngle)
                    continue;

                if (DistanceToSegment(Flat(threat), Flat(origin), Flat(sampled)) < FleeKeepOut)
                    continue;

                var grass = TallGrassField.Contains(sampled);
                if (!found || (grass && !foundGrass))
                {
                    refuge = sampled;
                    found = true;
                    foundGrass = grass;
                    if (grass)
                        break;
                }
            }

            return found;
        }

        private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            var lengthSqr = ab.sqrMagnitude;
            var t = lengthSqr > 0.0001f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / lengthSqr) : 0f;
            return (point - (a + ab * t)).magnitude;
        }

        // ---- Interruption 3: rescue a teammate far from the camper (5 Hz) ----

        // Returns true while a rescue owns the bot.
        private bool UpdateRescue(float now, float threat)
        {
            if (_rescue != RescueKind.None)
            {
                // A threat is handled by UpdateHide (which runs first and ends the rescue after the human reaction time).
                if (!RescueTargetValid())
                {
                    // Our hold went through and the target is no longer in trouble: success; otherwise the target was lost (freed by someone else, left).
                    var done = _rescueDoneAt >= 0f;
                    EndRescue(now, done ? "success" : "abandon", !done);
                    return false;
                }

                if (now >= _rescueDeadline || (_rescueDoneAt >= 0f && now - _rescueDoneAt > RescueConfirmSeconds))
                {
                    EndRescue(now, "abandon", true);
                    return false;
                }

                return true;
            }

            if (_team == null || now < _rescueCooldownUntil || !TryFindRescue(now, out var kind, out var cage, out var stone, out var site))
                return false;

            BeginRescue(kind, cage, stone, site, now);
            return true;
        }

        // Starts a rescue (its own, or one ordered with the ping wheel).
        private void BeginRescue(RescueKind kind, GnomeCage cage, Petrifiable stone, Vector3 site, float now)
        {
            ClearOrder();
            _rescue = kind;
            _rescueCage = cage;
            _rescueStone = stone;
            _rescueAction = stone != null ? stone.GetComponentInChildren<StoneRescue>() : null;
            _rescueSite = site;
            _rescueDeadline = now + RescueTimeout;
            _rescueDoneAt = -1f;
            _hasGoal = false;
            _arrivedPause = false;
            _state = State.Rescue;
            React(now);
            if (Telemetry.Enabled)
                Telemetry.Begin("bot_interrupt", _character).Str("type", "rescue").Int("seat", _seat).Send();
        }

        private bool RescueTargetValid()
        {
            switch (_rescue)
            {
                case RescueKind.Cage:
                    return _rescueCage != null && _rescueCage.Occupant != null;
                case RescueKind.Stone:
                    return _rescueStone != null && _rescueAction != null && _rescueStone.IsStone && !_rescueStone.IsLockedInCage;
                default:
                    return false;
            }
        }

        private void EndRescue(float now, string result, bool cooldown)
        {
            if (_rescue == RescueKind.None)
                return;

            if (_interactor != null)
                _interactor.CancelBotHold();

            if (Telemetry.Enabled)
                Telemetry.Begin("bot_rescue", _character).Str("kind", _rescue == RescueKind.Cage ? "cage" : "stone").Str("result", result).Int("seat", _seat).Send();

            _rescue = RescueKind.None;
            _rescueCage = null;
            _rescueStone = null;
            _rescueAction = null;
            _rescueDoneAt = -1f;
            if (cooldown)
                _rescueCooldownUntil = now + RescueCooldown;

            ResumeNormal();
        }

        // The nearest teammate in trouble (caged, or stone and not carried) whose site is calm and for whom this bot is the closest free gnome.
        private bool TryFindRescue(float now, out RescueKind kind, out GnomeCage cage, out Petrifiable stone, out Vector3 site)
        {
            kind = RescueKind.None;
            cage = null;
            stone = null;
            site = default;
            var origin = _character.transform.position;
            var bestSqr = float.MaxValue;

            var cages = GnomeCage.All;
            for (var i = 0; i < cages.Count; i++)
            {
                var candidate = cages[i];
                if (candidate == null || candidate.Runner != _character.Runner || candidate.Occupant == null)
                    continue;

                var position = candidate.ExitPoint.position;
                var sqr = Flat(position - origin).sqrMagnitude;
                if (sqr < bestSqr && IsRescueSiteOpen(position, now) && _navigator.TrySample(position, 2.5f, out var sampled))
                {
                    bestSqr = sqr;
                    kind = RescueKind.Cage;
                    cage = candidate;
                    stone = null;
                    site = sampled;
                }
            }

            var all = Petrifiable.All;
            for (var i = 0; i < all.Count; i++)
            {
                var candidate = all[i];
                if (candidate == null || candidate.Runner != _character.Runner || candidate == _stone || !candidate.IsStone || candidate.IsLockedInCage)
                    continue;

                if (candidate.TryGetComponent<GnomeCapture>(out var capture) && capture.IsCaptured)
                    continue;

                var position = candidate.transform.position;
                var sqr = Flat(position - origin).sqrMagnitude;
                if (sqr < bestSqr && IsRescueSiteOpen(position, now) && _navigator.TrySample(position, 2.5f, out var sampled))
                {
                    bestSqr = sqr;
                    kind = RescueKind.Stone;
                    cage = null;
                    stone = candidate;
                    site = sampled;
                }
            }

            return kind != RescueKind.None;
        }

        // The camper is far from the site (or unknown for a while) and no other free gnome is nearer to it.
        private bool IsRescueSiteOpen(Vector3 position, float now)
        {
            if (_team == null || !_team.IsSiteCalm(position, RescueCamperDistance * BotDifficulty.Current.rescueSafeDistanceMultiplier, RescueUnknownSeconds, now))
                return false;

            var mine = Flat(position - _character.transform.position).sqrMagnitude;
            var myId = _character.Object.Id.Raw;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var other = all[i];
                if (other == null || other == _character || other.Role != PlayerRole.Gnome || other.Runner != _character.Runner || other.Object == null || !other.Object.IsValid)
                    continue;

                if (other.TryGetComponent<Petrifiable>(out var otherStone) && (otherStone.IsStone || !otherStone.IsAvailable))
                    continue;

                if (other.TryGetComponent<GnomeCapture>(out var capture) && capture.IsCaptured)
                    continue;

                // A gnome that is hiding (disguised or crouched in grass) is not going anywhere.
                if (other.TryGetComponent<GardenDisguise>(out var disguise) && (disguise.IsDisguised || disguise.IsHiddenInGrass))
                    continue;

                // A bot already on its way to this very site owns it: nobody else goes, however near.
                if (other.IsBot && _team.IsBotRescuingNear(other, position))
                    return false;

                // A bot that is fleeing, hiding, stone, busy with another rescue or cooling down from one is not going either.
                if (other.IsBot && !_team.IsBotFreeToRescue(other, now))
                    continue;

                var theirs = Flat(position - other.transform.position).sqrMagnitude;
                var closer = theirs < mine || (Mathf.Approximately(theirs, mine) && other.Object.Id.Raw < myId);
                if (!closer)
                    continue;

                // A bot nearer than us takes it. A person only counts when already close to the site (we cannot know his plans).
                if (other.IsBot || theirs < RescueHumanBlock * RescueHumanBlock)
                    return false;
            }

            return true;
        }

        // ---- Execution of the interrupted states (every tick) ----

        private void ExecuteFlee(float now, float dt)
        {
            if (!_hasGoal)
            {
                _state = State.HideStill;
                return;
            }

            _navigator.SetDestination(_goal, true);
            var status = _navigator.Tick(now, dt);
            if (status == BotNavigator.Status.Arrived || status == BotNavigator.Status.Unreachable || status == BotNavigator.Status.GaveUp)
            {
                // Out of road or arrived: stay put, crouched.
                _navigator.Stop();
                _hasGoal = false;
                _state = State.HideStill;
            }
        }

        private void ExecuteRescue(float now, float dt)
        {
            var toSite = Flat(_rescueSite - _character.transform.position);
            if (now < _reactUntil)
            {
                _navigator.Face(YawOf(toSite), dt);
                return;
            }

            if (_interactor != null && _interactor.IsBotHolding)
            {
                // Keep holding, facing the target; the tick completes it (RPC validated by the target's authority) or cancels it.
                _navigator.Face(YawOf(toSite), dt);
                if (!_interactor.BotHoldTick(dt))
                {
                    if (_interactor.BotHoldJustCompleted)
                        _rescueDoneAt = now;
                    else
                        EndRescue(now, "abandon", true);
                }

                return;
            }

            if (_rescueDoneAt >= 0f)
            {
                // Waiting for the authority to confirm the release.
                _navigator.Face(YawOf(toSite), dt);
                return;
            }

            // Close enough: ask the same predicate the human prompt uses; if it says yes, start holding.
            if (_interactor != null && toSite.sqrMagnitude <= RescueStartDistance * RescueStartDistance && TryStartRescueHold())
            {
                _navigator.Stop();
                return;
            }

            _navigator.SetDestination(_rescueSite, true);
            var status = _navigator.Tick(now, dt);
            if (status == BotNavigator.Status.Unreachable || status == BotNavigator.Status.GaveUp
                || (status == BotNavigator.Status.Arrived && !TryStartRescueHold()))
                EndRescue(now, "abandon", true);
        }

        private bool TryStartRescueHold()
        {
            switch (_rescue)
            {
                case RescueKind.Cage:
                    return _rescueCage != null && _rescueCage.CanFree(_interactor) && _interactor.BotHold(_rescueCage, _rescueCage);
                case RescueKind.Stone:
                    return _rescueAction != null && _rescueAction.CanInteract(_interactor) && _interactor.BotHold(_rescueAction, _rescueAction);
                default:
                    return false;
            }
        }

        private static float YawOf(Vector3 flatDirection) =>
            flatDirection.sqrMagnitude > 0.0001f ? Mathf.Atan2(flatDirection.x, flatDirection.z) * Mathf.Rad2Deg : 0f;

        // ---- Shared ----

        private void CancelInterrupts(bool keepOrder = false)
        {
            if (!keepOrder)
                ClearOrder();

            ClearMischiefLocal();
            if (_interactor != null)
                _interactor.CancelBotHold();

            _hiding = false;
            _threatSince = -1f;
            _calmSince = -1f;
            _rescue = RescueKind.None;
            _rescueCage = null;
            _rescueStone = null;
            _rescueAction = null;
            _rescueDoneAt = -1f;
        }

        // After an interruption: the base behaviour picks its goal again (escort target and goal are re-rolled).
        private void ResumeNormal()
        {
            _state = State.Wander;
            _escorted = null;
            _hasGoal = false;
            _arrivedPause = false;
            _nextDecision = 0f;
        }
    }
}
