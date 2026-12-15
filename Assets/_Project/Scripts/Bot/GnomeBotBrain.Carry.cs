using BetterTogether.Diagnostics;
using BetterTogether.Interaction;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Execution of a two-gnome carry (B2.4) with the public verbs of B2.1 (<c>TryInteract</c>, <c>TryRelease</c>). Roles: Helper (takes the
    /// free end of a heavy item a human holds and follows: it never leads), Leader and Follower (a bot pair; the leader walks the NavMesh
    /// route, the follower acts as the one who turns). Below the stone interruption and above everything else; the coordinator cancels the
    /// job on a threat, a frozen human or a lost place, and the brain then lets go. Plain C# state, nothing networked: after a master change
    /// the coordinator adopts a bot that still holds a heavy item (the pair itself is kept by <see cref="Carryable"/>).
    /// </summary>
    public sealed partial class GnomeBotBrain
    {
        private const int PhaseApproach = 0;
        private const int PhaseGrab = 1;
        private const int PhaseCarry = 2;
        private static float CarryRetargetSeconds => BotBalance.Current.carryRetargetSeconds;
        private static float CarryRetargetDistance => BotBalance.Current.carryRetargetDistance;
        private static float CarryRegrabBack => BotBalance.Current.carryRegrabBack; // Farther than this (m) from its end the bot walks back before grabbing.
        private static float CarryGrabConfirm => BotBalance.Current.carryGrabConfirm; // Seconds before a grab that was accepted is tried again.
        private static float CarryReleaseRetry => BotBalance.Current.carryReleaseRetry;

        private CarryJob _carry;
        private int _carryGen;
        private CarryRole _carryRole;
        private BotCarrySettings _cs = new();
        private Carryable _cItem;
        private int _cPhase;
        private float _cPhaseStart;
        private float _cNextTry;
        private float _cGrabStart = -1f;
        private float _cWaitStart;
        private Vector3 _cTarget;
        private bool _cHasTarget;
        private float _cNextRetarget;
        private float _cHeldSeconds;
        private float _cStrainSince = -1f;
        private int _cRegrabs;
        private float _cRegrabAt;
        private float _cTurnInput;
        private bool _cTurning;
        private bool _cHumanHeldOnce;
        private bool _cEndBegan;
        private float _cEndStart;
        private bool _cReported;
        private float _cStrainedWait = -1f;
        private float _nowSeen;
        private bool _cPrevTeleport = true;
        private bool _cClose;
        private float _cPairBase = -1f;
        private float _carryLeftAt = -999f;

        /// <summary>The interactor of this bot (what it holds is read from the replicated holders).</summary>
        public PlayerInteractor Interactor => _interactor;

        /// <summary>The carry job this bot is executing (or finishing), or null.</summary>
        public CarryJob CarryJob => _carry;

        /// <summary>This bot is in a carry job.</summary>
        public bool InCarry => _carry != null;

        /// <summary>Simulation time the bot last left a carry job (for the recovery after a master change).</summary>
        public float CarryLeftAt => _carryLeftAt;

        /// <summary>Role of the bot in its carry job (valid while <see cref="InCarry"/>).</summary>
        public CarryRole CarryRole => _carryRole;

        /// <summary>Coordinator: the bot takes part in a carry job that has just begun.</summary>
        public void StartCarry(CarryJob job, CarryRole role, BotCarrySettings settings, float now)
        {
            if (_carry != null)
                LeaveCarry();

            _carry = job;
            _carryGen = job.Generation;
            _carryRole = role;
            _cs = settings ?? new BotCarrySettings();
            _cItem = job.Item;
            job.BrainsInside++;
            CancelInterrupts();
            _state = State.Carry;
            _hasGoal = false;
            _arrivedPause = false;
            _navigator.Stop();
            _cPrevTeleport = _navigator.AllowTeleport;
            _navigator.AllowTeleport = false;
            _intent.Crouch = false;
            _cClose = false;
            _cPairBase = -1f;
            _cPhase = job.Recovered ? PhaseCarry : PhaseApproach;
            _cPhaseStart = now;
            _cNextTry = 0f;
            _cGrabStart = -1f;
            _cWaitStart = now;
            _cHasTarget = false;
            _cNextRetarget = 0f;
            _cHeldSeconds = 0f;
            _cStrainSince = -1f;
            _cStrainedWait = -1f;
            _cRegrabs = 0;
            _cRegrabAt = 0f;
            _cTurnInput = 0f;
            _cTurning = false;
            _cHumanHeldOnce = job.Recovered;
            _cEndBegan = false;
            _cReported = false;
            if (!job.Recovered)
                React(now);
        }

        /// <summary>The bot stops being part of its carry job at once; it lets go of the item if it still holds it.</summary>
        public void LeaveCarry()
        {
            if (_carry == null)
                return;

            ReportCarry();
            if (_carry.Generation == _carryGen && _carry.BrainsInside > 0)
                _carry.BrainsInside--;

            if (_cItem != null && _interactor != null && _cItem.IsHeldBy(_interactor))
                _interactor.TryRelease();

            _carry = null;
            _cItem = null;
            _cHasTarget = false;
            _cTurnInput = 0f;
            _carryLeftAt = _nowSeen;
            _state = State.Wander;
            _hasGoal = false;
            _arrivedPause = false;
            _nextDecision = 0f; // decide again at the next tick (the threat interruption gets its say)
            _intent.Crouch = false;
            _navigator.Stop();
            _navigator.AllowTeleport = _cPrevTeleport;
        }

        private void ReportCarry()
        {
            if (_cReported || _carry == null)
                return;

            _cReported = true;
            if (!Telemetry.Enabled)
                return;

            var result = "left";
            if (_carry.Generation == _carryGen)
            {
                if (_carry.Status == CarryJob.CarryStatus.Succeeded)
                    result = _carry.Reason ?? "ok";
                else if (_carry.Status == CarryJob.CarryStatus.Cancelled)
                    result = _carry.Reason ?? "cancel";
            }

            Telemetry.Begin("bot_carry", _character)
                .Str("role", _carryRole == CarryRole.Helper ? "help" : _carryRole == CarryRole.Leader ? "lead" : "follow")
                .Str("result", result)
                .Float("seconds", _cHeldSeconds)
                .Send();
        }

        // ---- Execution (every tick, master only) ----

        private void TickCarry(float now, float dt)
        {
            var job = _carry;
            var item = _cItem;
            if (job.Generation != _carryGen || item == null || item.Object == null || !item.Object.IsValid)
            {
                // The pooled job was reused (generation mismatch) or the item is gone: forget it without touching the new job's counter.
                LeaveCarry();
                return;
            }

            if (job.Status != CarryJob.CarryStatus.Running)
            {
                TickCarryEnd(now, dt, item);
                return;
            }

            var holding = item.IsHeldBy(_interactor);
            if (holding)
                _cHeldSeconds += dt;

            if (_carryRole == CarryRole.Helper && !CheckHuman(job, item, holding, now))
                return;

            if (now < _reactUntil && _cPhase != PhaseCarry)
            {
                FaceToward(ItemCenter(item), dt);
                return;
            }

            if (_cPhase == PhaseCarry && !holding)
            {
                // The authority dropped it (span, a kick...) or a release of ours went through: grab again a bounded number of times.
                if (!BeginRegrab(job, now, false))
                    return;
            }

            switch (_cPhase)
            {
                case PhaseApproach:
                    TickCarryApproach(now, dt, job, item);
                    break;
                case PhaseGrab:
                    TickCarryGrab(now, dt, job, item, holding);
                    break;
                default:
                    TickCarryHold(now, dt, job, item);
                    break;
            }
        }

        // The human being helped: gone or no longer holding ends the job and the bot lets go this same tick. False when the job ended.
        private bool CheckHuman(CarryJob job, Carryable item, bool holding, float now)
        {
            var human = job.Human;
            var humanInteractor = job.HumanInteractor;
            if (human == null || humanInteractor == null || human.Object == null || !human.Object.IsValid)
            {
                job.Cancel("human_left", now);
                ReleaseNow(item);
                return false;
            }

            if (item.IsHeldBy(humanInteractor))
            {
                _cHumanHeldOnce = true;
                return true;
            }

            if (_cHumanHeldOnce)
            {
                job.Succeed(now, "human_released");
                ReleaseNow(item);
                return false;
            }

            return true;
        }

        private void ReleaseNow(Carryable item)
        {
            if (item != null && _interactor != null && item.IsHeldBy(_interactor))
                _interactor.TryRelease();
        }

        // Lets go and (a bounded number of times) comes back to grab again after a short pause. False when the job was dropped.
        private bool BeginRegrab(CarryJob job, float now, bool release)
        {
            if (_cRegrabs >= _cs.maxRegrabs)
            {
                job.Cancel(release ? "tension" : "lost_item", now);
                if (release)
                    ReleaseNow(_cItem);

                return false;
            }

            if (release)
                ReleaseNow(_cItem);

            _cRegrabs++;
            _cPhase = PhaseGrab;
            _cPhaseStart = now;
            _cGrabStart = -1f;
            _cWaitStart = now;
            _cRegrabAt = now + _cs.regrabDelay;
            _cStrainSince = -1f;
            _cStrainedWait = -1f;
            _cPairBase = -1f;
            _cTurnInput = 0f;
            _cTurning = false;
            return true;
        }

        private static Vector3 ItemCenter(Carryable item) => item.transform.position + item.transform.rotation * item.HoldCenter;

        // The end of the item this role takes (never a magic offset: it comes from the item's own geometry), on the NavMesh.
        private void UpdateCarryTarget(float now, bool force, CarryJob job, Carryable item)
        {
            if (!force && now < _cNextRetarget)
                return;

            _cNextRetarget = now + CarryRetargetSeconds;
            CarryGeometry.GetAxis(item, out var center, out var axis, out var half);
            int sign;
            switch (_carryRole)
            {
                case CarryRole.Leader:
                    sign = job.LeaderSign;
                    break;
                case CarryRole.Follower:
                    sign = -job.LeaderSign;
                    break;
                default:
                    var human = job.Human;
                    sign = CarryGeometry.EndSign(center, axis, human != null ? human.transform.position : _character.transform.position, false);
                    break;
            }

            var point = SnapToCarryEnd(CarryGeometry.EndPoint(center, axis, half, sign, _cClose ? -half * 0.6f : _cs.standoff));
            if (!_navigator.TrySample(point, 2.5f, out var sampled))
            {
                if (force)
                    _cHasTarget = false;

                return;
            }

            if (!_cHasTarget || Flat(sampled - _cTarget).sqrMagnitude > CarryRetargetDistance * CarryRetargetDistance)
            {
                _cTarget = sampled;
                _cHasTarget = true;
            }
        }

        // A hand-placed CarryEnd spot near the computed end wins (the level designer knows the real standing place).
        private Vector3 SnapToCarryEnd(Vector3 point)
        {
            var spots = CoopSpot.All;
            var best = point;
            var bestSqr = _cs.carryEndSnap * _cs.carryEndSnap;
            for (var i = 0; i < spots.Count; i++)
            {
                var spot = spots[i];
                if (spot == null || spot.Kind != CoopSpotKind.CarryEnd)
                    continue;

                var sqr = Flat(spot.transform.position - point).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = spot.transform.position;
                }
            }

            return best;
        }

        private void TickCarryApproach(float now, float dt, CarryJob job, Carryable item)
        {
            UpdateCarryTarget(now, !_cHasTarget, job, item);
            if (!_cHasTarget)
            {
                _navigator.Face(_navigator.Yaw, dt);
                if (now - _cPhaseStart > 2f)
                    job.Cancel("no_end", now);

                return;
            }

            _navigator.SetDestination(_cTarget, false);
            switch (_navigator.Tick(now, dt))
            {
                case BotNavigator.Status.Arrived:
                    _cPhase = PhaseGrab;
                    _cPhaseStart = now;
                    _cGrabStart = -1f;
                    _cWaitStart = now;
                    break;
                case BotNavigator.Status.Unreachable:
                case BotNavigator.Status.GaveUp:
                    job.Cancel("unreachable", now);
                    break;
            }
        }

        private void TickCarryGrab(float now, float dt, CarryJob job, Carryable item, bool holding)
        {
            if (holding)
            {
                _cPhase = PhaseCarry;
                _cPhaseStart = now;
                _cWaitStart = now;
                _cStrainSince = -1f;
                return;
            }

            FaceToward(ItemCenter(item), dt);
            UpdateCarryTarget(now, false, job, item);
            if (_cHasTarget && Flat(_cTarget - _character.transform.position).sqrMagnitude > CarryRegrabBack * CarryRegrabBack)
            {
                // The item moved or the human changed side: walk to the right end again.
                _cPhase = PhaseApproach;
                _cPhaseStart = now;
                return;
            }

            // What has to be true before the bot may take its end.
            bool canGrab;
            switch (_carryRole)
            {
                case CarryRole.Helper:
                    canGrab = item.HolderCount == 1 && item.IsHeldBy(job.HumanInteractor);
                    if (!canGrab && !_cHumanHeldOnce && now - _cWaitStart > _cs.awaitHumanSeconds)
                    {
                        job.Cancel("human_never_grabbed", now);
                        return;
                    }

                    break;
                case CarryRole.Leader:
                    canGrab = item.HolderCount == 0;
                    break;
                default:
                    canGrab = item.HolderCount == 1 && item.IsHeldBy(job.LeaderInteractor);
                    if (!canGrab && now - _cWaitStart > _cs.pairFormTimeout)
                    {
                        job.Cancel("leader_never_held", now);
                        return;
                    }

                    break;
            }

            if (!canGrab)
            {
                _cGrabStart = -1f;
                return;
            }

            if (_cGrabStart < 0f)
                _cGrabStart = now;
            else if (now - _cGrabStart > _cs.grabTimeout)
            {
                job.Cancel("grab_failed", now);
                return;
            }

            if (now < _cNextTry || now < _cRegrabAt)
                return;

            // Never a grab that would break the pair: stay within the span the authority accepts of the other holder.
            var other = _carryRole == CarryRole.Helper ? job.Human : _carryRole == CarryRole.Follower ? job.Leader : null;
            if (other != null && Flat(other.transform.position - _character.transform.position).magnitude > item.MaxGnomeSpan * _cs.grabSpanFraction)
            {
                if (_cClose)
                {
                    job.Cancel("too_far", now);
                    return;
                }

                _cClose = true;
                _cHasTarget = false;
                _cPhase = PhaseApproach;
                _cPhaseStart = now;
                _cGrabStart = -1f;
                return;
            }

            _cNextTry = now + _cs.grabRetry;
            if (_interactor != null && _interactor.TryInteract(item))
                _cNextTry = now + CarryGrabConfirm; // Accepted: wait for the replicated holder before asking again.
        }

        private void TickCarryHold(float now, float dt, CarryJob job, Carryable item)
        {
            if (_carryRole == CarryRole.Leader)
            {
                TickCarryLead(now, dt, job, item);
                return;
            }

            // Helper or follower: the one who turns. A pair carry needs the other holder to be the first one (who moves).
            if (!item.TryGetPairLeaderFor(_interactor, out var leader))
            {
                // Alone with the item (the partner has not come or already let go), or first holder with a partner: a bot never leads
                // a human, so it lets go and takes the second place.
                _navigator.Face(_navigator.Yaw, dt);
                _cTurnInput = 0f;
                if (item.IsPairLeader(_interactor))
                {
                    BeginRegrab(job, now, true);
                    return;
                }

                if (now - _cWaitStart > _cs.pairFormTimeout)
                    job.Cancel("no_partner", now);

                return;
            }

            _cWaitStart = now;
            if (_carryRole == CarryRole.Follower && job.LeaderInteractor != null && leader != job.LeaderInteractor)
            {
                job.Cancel("partner_changed", now);
                return;
            }

            // Tension: strained for too long, so it lets go and (if the request still stands) comes back after a pause.
            if (item.TryGetPair(out _, out _, out var ratio) && ratio > _cs.tensionRatio)
            {
                if (_cStrainSince < 0f)
                    _cStrainSince = now;
                else if (now - _cStrainSince >= _cs.tensionSeconds)
                {
                    BeginRegrab(job, now, true);
                    return;
                }
            }
            else
            {
                _cStrainSince = -1f;
            }

            // Help turning when the leader looks off the pair axis: the leader's view should point from the follower to the leader,
            // so the follower swings round behind the direction they look. Otherwise no input: never push along its own route.
            var offset = Flat(_character.transform.position - leader.transform.position);
            var target = 0f;
            if (offset.sqrMagnitude > 0.04f)
            {
                var view = Flat(leader.transform.forward);
                if (view.sqrMagnitude > 0.01f)
                {
                    var actual = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
                    var wanted = Mathf.Atan2(-view.x, -view.z) * Mathf.Rad2Deg;
                    // The pair axis is a line: either side of the leader is right, so the difference is folded to +-90 degrees.
                    var delta = Mathf.DeltaAngle(actual, wanted);
                    if (Mathf.Abs(delta) > 90f)
                        delta = Mathf.DeltaAngle(actual, wanted + 180f);
                    var abs = Mathf.Abs(delta);
                    if (!_cTurning && abs > _cs.turnEngageAngle)
                        _cTurning = true;
                    else if (_cTurning && abs < _cs.turnReleaseAngle)
                        _cTurning = false;

                    if (_cTurning)
                        target = Mathf.Sign(delta) * Mathf.Clamp01(abs / _cs.turnFullAngle) * _cs.turnStrength;
                }
            }

            _cTurnInput = Mathf.Lerp(_cTurnInput, target, 1f - Mathf.Exp(-_cs.turnSharpness * dt));
            FaceToward(ItemCenter(item), dt);
            _intent.Move = new Vector2(_cTurnInput, 0f);
        }

        // Bot pair, leader: waits for the follower, then walks the NavMesh route to the destination (the speed of a pair is set by
        // PlayerMovement itself) and stops while the pair is strained; on arrival the job succeeds and both let go.
        private void TickCarryLead(float now, float dt, CarryJob job, Carryable item)
        {
            if (!item.TryGetPair(out _, out _, out var ratio))
            {
                _navigator.Face(_navigator.Yaw, dt);
                if (now - _cWaitStart > _cs.pairFormTimeout)
                    job.Cancel("no_partner", now);

                return;
            }

            if (job.FollowerInteractor != null && !item.IsHeldBy(job.FollowerInteractor))
            {
                job.Cancel("partner_changed", now);
                return;
            }

            _cWaitStart = now;
            if (_cPairBase < 0f)
                _cPairBase = ratio; // The ratio a heavy item has at rest (about 0.9 for the logs): the leader waits only above it by a margin.

            var toDestination = Flat(job.Destination - _character.transform.position);
            if (toDestination.sqrMagnitude <= _cs.arriveRadius * _cs.arriveRadius)
            {
                job.Succeed(now, "arrived");
                ReleaseNow(item);
                return;
            }

            if (ratio > _cPairBase + _cs.leaderWaitMargin)
            {
                _navigator.ZeroIntent();
                if (_cStrainedWait < 0f)
                    _cStrainedWait = now;
                else if (now - _cStrainedWait > _cs.pairFormTimeout)
                    job.Cancel("partner_stuck", now);

                return;
            }

            _cStrainedWait = -1f;
            _navigator.SetDestination(job.Destination, false);
            switch (_navigator.Tick(now, dt))
            {
                case BotNavigator.Status.Arrived:
                    job.Succeed(now, "arrived");
                    ReleaseNow(item);
                    break;
                case BotNavigator.Status.Unreachable:
                case BotNavigator.Status.GaveUp:
                    job.Cancel("unreachable", now);
                    break;
            }
        }

        // The job ended: let go (retrying until the replicated state shows it, bounded), then forget the job.
        private void TickCarryEnd(float now, float dt, Carryable item)
        {
            if (!_cEndBegan)
            {
                _cEndBegan = true;
                _cEndStart = now;
                _cNextTry = 0f;
            }

            if (_interactor != null && item.IsHeldBy(_interactor) && now - _cEndStart < _cs.releaseTimeout)
            {
                _navigator.Face(_navigator.Yaw, dt);
                if (now >= _cNextTry)
                {
                    _cNextTry = now + CarryReleaseRetry;
                    _interactor.TryRelease();
                }

                return;
            }

            LeaveCarry();
        }
    }
}
