using BetterTogether.Diagnostics;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Execution of a cooperative job (B2.2): the bot walks its own steps of a <see cref="CoopRecipe"/> with the public verbs of B2.1
    /// (TryBoost, TryClimbOnto, RequestDismount, ThrowRider). Runs in the master tick, below the stone interruption; the coordinator
    /// cancels the job when a place becomes invalid (threat, stone, cage, leaving), and the brain then gets down from the ledge and
    /// goes back to escorting or wandering. Plain C# state, nothing networked, a new master simply starts without jobs.
    /// </summary>
    public sealed partial class GnomeBotBrain
    {
        // Balance values.
        private static float PlaceRadius => BotBalance.Current.placeRadius; // Final distance to the true spot (the route aims a little off it first).
        private static float PlaceJitter => BotBalance.Current.placeJitter; // Human-like placement error of the route target.
        private static float LandRadius => BotBalance.Current.landRadius;
        private static float FaceTolerance => BotBalance.Current.faceTolerance;
        private static float BarrierSettle => BotBalance.Current.barrierSettle; // Both partners in place and still this long before acting.
        private static float GlanceMin => BotBalance.Current.glanceMin; // Look at the partner before boosting.
        private static float GlanceRandom => BotBalance.Current.glanceRandom;
        private static float VerbRetry => BotBalance.Current.verbRetry;
        private static float ClimbRetry => BotBalance.Current.climbRetry;
        private static float MountSettle => BotBalance.Current.mountSettle; // Let the climb blend finish before hopping off.
        private static float MountSettleRandom => BotBalance.Current.mountSettleRandom;
        private static float PullReachSlack => BotBalance.Current.pullReachSlack;
        private static float AirGrace => BotBalance.Current.airGrace;
        private static float DescentSeconds => BotBalance.Current.descentSeconds;
        private static float DwellRandom => BotBalance.Current.dwellRandom;
        private static float MissedLedgeHeight => BotBalance.Current.missedLedgeHeight;
        private static float UseConfirmSeconds => BotBalance.Current.useConfirmSeconds; // After holding a mischief point, wait this long for the master before holding it again.

        private CoopJob _job;
        private int _jobGeneration;
        private int _jobSlot;
        private GnomeAssist _assist;
        private PlayerCharacter _partner;
        private GnomeAssist _partnerAssist;
        private GnomeStack _partnerStack;

        private int _stepIndex;
        private bool _stepBegan;
        private float _stepStart;
        private int _phase;
        private float _phaseStart;
        private float _nextTry;
        private float _glanceSeconds;
        private float _settleSeconds;
        private Vector3 _stepTarget;
        private CoopSpot _stepSpot;
        private CoopSpot _placeSpot;
        private int _barriersReached;
        private TravesuraPoint _usePoint;      // The point of the UsePoint step being run.
        private TravesuraPoint _partnerPoint;  // The point the partner's UsePoint step uses (null if it has none).
        private float _barrierMetAt;
        private bool _sawRider;
        private float _throwLostAt = -1f; // B6: simulation time the rider of a Throw job left the seat (it was thrown).
        private float _mountedAt;
        private float _lastAirTime = -10f;
        private bool _endBegan;
        private bool _endElevated;
        private float _endStart;
        private float _dwellUntil;

        // Contract with a human (B2.3).
        private byte _offerValue;        // What this place offers a human partner: 1 hands to boost from, 2 tower base, 0 nothing.
        private bool _offering;
        private int _servedAtStep;
        private int _pullsServedAtStep;
        private bool _pullRetried;
        private GnomePing _ping;

        /// <summary>The job this bot is executing (or finishing), or null.</summary>
        public CoopJob Job => _job;

        /// <summary>This bot is in a cooperative job.</summary>
        public bool InJob => _job != null;

        /// <summary>Index of the step being run (for the overlay).</summary>
        public int JobStepIndex => _stepIndex;

        /// <summary>The coordinator may hand this bot a job: escorting or wandering, no interruption pending, free hands and feet.</summary>
        public bool IsFreeForJob(float now)
        {
            // A bot walking to an order but stranded (B5.1) takes the place of the climber; the order resumes when the job ends.
            var strandedOrder = _state == State.Order && _orderActive && !_orderArrived && _rescue == RescueKind.None && !_hiding
                && (_stone == null || !_stone.IsStone) && (_capture == null || !_capture.IsCaptured) && _navigator.TryGetNeededLink(now, out _, out _);
            if (_job != null || _carry != null || _prPhase != PrankPhase.None || (!strandedOrder && !CanTakeRescue(now)))
                return false;

            // On a trap run (even before it holds the ingredient) or luring the camper off his honey: the claim must not be orphaned.
            if (_trap >= 0 || IsHoneyLurer)
                return false;

            if (_movement != null && (_movement.IsStunned || _movement.IsFrozen || _movement.IsAirborne))
                return false;

            return _interactor == null || _interactor.Carried == null;
        }

        /// <summary>Coordinator: the bot takes place <paramref name="slot"/> (0 = A, 1 = B) of a job that has just begun.</summary>
        public void StartJob(CoopJob job, int slot, float now)
        {
            _job = job;
            _jobGeneration = job.Generation;
            _jobSlot = slot;
            job.BrainsInside++;
            _partner = null;
            _partnerAssist = null;
            _partnerStack = null;
            CancelInterrupts(slot == 1 && _state == State.Order && _orderActive && _navigator.TryGetNeededLink(now, out _, out _));
            _state = State.Job;
            _hasGoal = false;
            _arrivedPause = false;
            _navigator.Stop();
            _intent.Crouch = false;
            _stepIndex = 0;
            _stepBegan = false;
            _barriersReached = 0;
            _placeSpot = null;
            _endBegan = false;
            _sawRider = false;
            _offerValue = OfferFor(job.Recipe, slot);
            _offering = false;
            React(now);
        }

        /// <summary>The bot stops being part of its job at once (a swapped-out place, the end of the job, or the brain being released).</summary>
        public void LeaveJob()
        {
            if (_job == null)
                return;

            if (_job.Generation == _jobGeneration && _job.BrainsInside > 0)
                _job.BrainsInside--;

            _job = null;
            ClearOffer();
            if (_interactor != null)
                _interactor.CancelBotHold(); // A point being held when the job ends.
            _usePoint = null;
            _partnerPoint = null;
            _partner = null;
            _partnerAssist = null;
            _partnerStack = null;
            _endBegan = false;
            _state = _orderActive ? State.Order : State.Wander; // An order kept through a stranded job (B5.1) goes on.
            _hasGoal = false;
            _arrivedPause = false;
            _nextDecision = 0f; // decide again at the next tick (the threat interruption gets its say)
            _intent.Crouch = false;
            _navigator.Stop();
        }

        private void RefreshPartner(CoopJob job)
        {
            var other = job.GetSlot(1 - _jobSlot);
            if (other == _partner)
                return;

            _partner = other;
            _partnerAssist = other != null ? other.GetComponent<GnomeAssist>() : null;
            _partnerStack = other != null ? other.GetComponent<GnomeStack>() : null;
        }

        // What a place offers a human who takes the other one. The climber (Climb step) never goes to a human: it is never offered.
        internal static byte OfferFor(CoopRecipe recipe, int slot)
        {
            var steps = recipe.Steps;
            byte offer = 0;
            for (var i = 0; i < steps.Length; i++)
            {
                if ((int)steps[i].slot != slot)
                    continue;

                if (steps[i].verb == CoopVerb.Climb)
                    return 0;

                if (steps[i].verb == CoopVerb.Boost || steps[i].verb == CoopVerb.PullUp)
                    offer = 1;
                else if (offer == 0 && (steps[i].verb == CoopVerb.Hold || steps[i].verb == CoopVerb.Throw))
                    offer = 2;
            }

            return offer;
        }

        // The bot stands at its spot: puts the offer up (replicated), pings the human's spot and starts the wait.
        private void BeginOffer(CoopJob job, float now)
        {
            if (_offering || _offerValue == 0)
                return;

            _offering = true;
            _servedAtStep = Assist.RequestedBoostsServed; // A request accepted while waiting at the rendezvous counts.
            _pullsServedAtStep = Assist.RequestedPullsServed;
            job.OfferStart = now;
            _character.SetBotOffer(_offerValue);
            Say(BotBark.Vienes);
            if (BotCoordinator.TryFirstGoTo(job.Recipe, (CoopSlot)(1 - _jobSlot), out var spot))
            {
                _ping ??= _character.GetComponent<GnomePing>();
                if (_ping != null)
                    _ping.PingAt(spot, GnomePing.KindPlace);
            }

            if (Telemetry.Enabled)
                Telemetry.Begin("bot_offer", _character).Str("stage", "offer").Int("kind", _offerValue).Send();
        }

        private void ClearOffer()
        {
            if (!_offering)
                return;

            _offering = false;
            _character.SetBotOffer(0);
        }

        // A human gnome stands on this bot: the bot must not move at all (turning on the spot is fine).
        private bool HasHumanRider()
        {
            var rider = _stack != null ? _stack.Rider : null;
            return rider != null && rider.TryGetComponent<PlayerCharacter>(out var character) && !character.IsBot;
        }

        private GnomeAssist Assist => _assist != null ? _assist : (_assist = _character.GetComponent<GnomeAssist>());

        // ---- Execution (every tick, master only) ----

        private void TickJob(float now, float dt)
        {
            var job = _job;
            if (job.Generation != _jobGeneration || job.Recipe == null)
            {
                // The pooled job was reused (generation mismatch): LeaveJob forgets it without touching the counter of the new one.
                LeaveJob();
                return;
            }

            RefreshPartner(job);
            if (_offering && job.HumanSlot < 0)
                ClearOffer(); // The place went to a bot (the human did not come): nothing to offer any more.

            if (_movement.IsAirborne)
                _lastAirTime = now;

            if (job.Status != CoopJob.JobStatus.Running)
            {
                TickJobEnd(now, dt, job);
                return;
            }

            if (now < _reactUntil)
            {
                FaceToward(_partner != null ? _partner.transform.position : _character.transform.position + _character.transform.forward, dt);
                return;
            }

            var steps = job.Recipe.Steps;
            while (_stepIndex < steps.Length && (int)steps[_stepIndex].slot != _jobSlot)
                _stepIndex++;

            if (_stepIndex >= steps.Length)
            {
                job.SlotDone[_jobSlot] = true;
                if (_partner != null)
                    FaceToward(_partner.transform.position, dt);
                return;
            }

            var step = steps[_stepIndex];
            if (HasHumanRider() && (step.verb == CoopVerb.GoTo || step.verb == CoopVerb.Climb || step.verb == CoopVerb.DismountJump))
            {
                // Somebody is standing on us: never walk off from under them.
                _navigator.ZeroIntent();
                _navigator.Face(_navigator.Yaw, dt);
                return;
            }

            if (!_stepBegan && !BeginStep(step, now))
            {
                job.Cancel("spot_missing", now);
                return;
            }

            if (now - _stepStart > Mathf.Max(1f, step.timeout))
            {
                job.Cancel("timeout", now);
                return;
            }

            if (RunStep(step, now, dt, job))
            {
                _stepIndex++;
                _stepBegan = false;
            }
        }

        private bool BeginStep(in CoopRecipe.Step step, float now)
        {
            _stepBegan = true;
            _stepStart = now;
            _phase = 0;
            _phaseStart = now;
            _nextTry = 0f;
            _barrierMetAt = -1f;
            _stepSpot = CoopSpot.Find(step.spotId);
            if (_stepSpot == null && step.verb != CoopVerb.WaitPartner)
                return false;

            switch (step.verb)
            {
                case CoopVerb.GoTo:
                    var angle = (float)(_rng.NextDouble() * Mathf.PI * 2.0);
                    var radius = (float)_rng.NextDouble() * PlaceJitter;
                    _stepTarget = _stepSpot.transform.position + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
                    _placeSpot = _stepSpot;
                    break;
                case CoopVerb.WaitPartner:
                    _barriersReached++;
                    _job.Barrier[_jobSlot] = _barriersReached;
                    if (_job.HumanSlot == 1 - _jobSlot)
                        BeginOffer(_job, now);
                    break;
                case CoopVerb.Boost:
                    _glanceSeconds = GlanceMin + (float)_rng.NextDouble() * GlanceRandom;
                    // With a human, BeginOffer already took it: an R accepted while waiting must still count.
                    if (_job == null || _job.HumanSlot < 0)
                        _servedAtStep = Assist.RequestedBoostsServed;
                    break;
                case CoopVerb.PullUp:
                    _glanceSeconds = GlanceMin + (float)_rng.NextDouble() * GlanceRandom;
                    if (_job == null || _job.HumanSlot < 0)
                        _pullsServedAtStep = Assist.RequestedPullsServed;
                    break;
                case CoopVerb.DismountJump:
                    _settleSeconds = MountSettle + (float)_rng.NextDouble() * MountSettleRandom;
                    break;
                case CoopVerb.Hold:
                case CoopVerb.Throw:
                    _sawRider = false;
                    _throwLostAt = -1f;
                    _pullRetried = false;
                    break;
                case CoopVerb.UsePoint:
                    ResolvePoints(_job.Recipe, _stepSpot, now);
                    break;
            }

            return true;
        }

        // True when the step is done.
        private bool RunStep(in CoopRecipe.Step step, float now, float dt, CoopJob job)
        {
            switch (step.verb)
            {
                case CoopVerb.GoTo: return StepGoTo(now, dt, job);
                case CoopVerb.Face: return FaceToward(_stepSpot.transform.position, dt);
                case CoopVerb.WaitPartner: return StepWait(now, dt, job);
                case CoopVerb.Boost: return StepBoost(now, dt, job);
                case CoopVerb.PullUp: return StepPullUp(now, dt, job);
                case CoopVerb.Hold: return StepHold(now, dt, job);
                case CoopVerb.Climb: return StepClimb(now, dt);
                case CoopVerb.DismountJump: return StepDismount(now, dt, job);
                case CoopVerb.Throw: return StepThrow(now, dt);
                case CoopVerb.UsePoint: return StepUsePoint(now, dt, job);
                default: return true;
            }
        }

        // UsePoint: the TravesuraPoint of the recipe's prank nearest to the spot, and the one the partner uses (to wait for a human's).
        private void ResolvePoints(CoopRecipe recipe, CoopSpot spot, float now)
        {
            _usePoint = BotCoordinator.FindPointNear(recipe.Travesura, spot.transform.position);
            _partnerPoint = null;
            var steps = recipe.Steps;
            for (var i = 0; i < steps.Length && _partnerPoint == null; i++)
            {
                if (steps[i].verb != CoopVerb.UsePoint || (int)steps[i].slot == _jobSlot)
                    continue;

                var other = CoopSpot.Find(steps[i].spotId);
                if (other != null)
                    _partnerPoint = BotCoordinator.FindPointNear(recipe.Travesura, other.transform.position);
            }

            if (_usePoint == null && _job != null)
                _job.Cancel("point_missing", now);
        }

        // Hold the interact key on the mischief point, exactly as a human does: the same CanUsePoint predicate as the prompt, then the
        // hold completes into the RPC the master validates again. Both bots of a two-bot prank arrive here after the rendezvous; a human
        // partner is waited for (the bot never uses its point before theirs: the window of a prank starts at the first use).
        private bool StepUsePoint(float now, float dt, CoopJob job)
        {
            var match = MatchManager.Instance;
            if (match == null || _usePoint == null || _interactor == null || job.Recipe == null)
                return false;

            var travesura = job.Recipe.Travesura;
            if (!match.IsPointNeeded(travesura, _usePoint.Point))
            {
                // Used (by us, or by somebody else): this half is done.
                _interactor.CancelBotHold();
                return true;
            }

            var target = _usePoint.Position;
            if (_interactor.IsBotHolding)
            {
                FaceToward(target, dt);
                if (!_interactor.BotHoldTick(dt) && _interactor.BotHoldJustCompleted)
                {
                    _phase = 2; // Sent: wait for the master to confirm it.
                    _phaseStart = now;
                }

                return false;
            }

            FaceToward(target, dt);
            if (_phase == 2)
            {
                if (now - _phaseStart < UseConfirmSeconds)
                    return false;

                _phase = 0; // Not confirmed (refused or lost): try again until the step times out.
            }

            if (job.HumanSlot == 1 - _jobSlot && _partnerPoint != null && match.IsPointNeeded(travesura, _partnerPoint.Point))
            {
                // Waiting for the human's half (never steal it, never start a window they cannot meet).
                if (_partner != null)
                    FaceToward(_partner.transform.position, dt);

                return false;
            }

            // A human stands at one of the points of the prank (the coordinator cancels the job if it lasts): never use it meanwhile.
            if (job.PointReserved)
                return false;

            if (now < _nextTry)
                return false;

            _nextTry = now + VerbRetry;
            if (match.CanUsePoint(_interactor, _usePoint))
                _interactor.BotHold(_usePoint, _usePoint);

            return false;
        }

        private bool StepGoTo(float now, float dt, CoopJob job)
        {
            var spot = _stepSpot;
            var position = _character.transform.position;
            var air = _movement.IsAirborne || now - _lastAirTime < AirGrace;
            if (air || spot.Kind == CoopSpotKind.Landing)
            {
                // Mid-air or already on the ledge: no route, steer straight. Coming down short of the ledge is a missed jump.
                if (!air && Mathf.Abs(position.y - spot.transform.position.y) > MissedLedgeHeight && now - _stepStart > 1f)
                {
                    job.Cancel("ledge_missed", now);
                    return false;
                }

                return _navigator.Nudge(spot.transform.position, LandRadius, dt, air);
            }

            if (_phase == 0)
            {
                _navigator.SetDestination(_stepTarget, false);
                switch (_navigator.Tick(now, dt))
                {
                    case BotNavigator.Status.Arrived:
                        _phase = 1;
                        break;
                    case BotNavigator.Status.Unreachable:
                    case BotNavigator.Status.GaveUp:
                        job.Cancel("unreachable", now);
                        break;
                }

                return false;
            }

            return _navigator.Nudge(spot.transform.position, PlaceRadius, dt, false);
        }

        // Rendezvous: stay in place (correcting drift), and move on once the partner is at its own matching step for a moment.
        private bool StepWait(float now, float dt, CoopJob job)
        {
            if (_placeSpot != null && Flat(_placeSpot.transform.position - _character.transform.position).sqrMagnitude > PlaceRadius * PlaceRadius * 2.25f)
            {
                _barrierMetAt = -1f;
                _navigator.Nudge(_placeSpot.transform.position, PlaceRadius, dt, false);
                return false;
            }

            // With a human partner the bot looks at them while it waits (they are the one we are waiting for).
            if (job.HumanSlot == 1 - _jobSlot && _partner != null)
                FaceToward(_partner.transform.position, dt);
            else
                _navigator.Face(_navigator.Yaw, dt);

            if (job.Barrier[1 - _jobSlot] < _barriersReached)
            {
                _barrierMetAt = -1f;
                return false;
            }

            if (_barrierMetAt < 0f)
                _barrierMetAt = now;

            return now - _barrierMetAt >= BarrierSettle;
        }

        // Slot A: glance at the partner, face the ledge, then boost (the verb checks the same predicate as the R key of a human).
        private bool StepBoost(float now, float dt, CoopJob job)
        {
            if (_partner == null || _partnerAssist == null)
                return false;

            // A human is never boosted on the bot's own initiative: the human asks with R (RPC_RequestBoost) and its authority serves it.
            if (job.HumanSlot == 1 - _jobSlot)
            {
                FaceToward(_partner.transform.position, dt);
                if (Assist.RequestedBoostsServed <= _servedAtStep || Assist.LastServedRequester != _partnerAssist)
                    return false;

                job.BoostSentAt = now;
                ClearOffer();
                return true;
            }

            if (_phase == 0)
            {
                var looking = FaceToward(_partner.transform.position, dt);
                if (looking && now - _phaseStart >= _glanceSeconds)
                    _phase = 1;

                return false;
            }

            var aligned = FaceToward(_stepSpot.transform.position, dt);
            if (!aligned || now < _nextTry)
                return false;

            _nextTry = now + VerbRetry;
            var direction = Flat(_stepSpot.transform.position - _partner.transform.position);
            if (!Assist.TryBoost(_partnerAssist, direction))
                return false;

            job.BoostSentAt = now;
            return true;
        }

        private static bool HasVerb(CoopRecipe recipe, CoopVerb verb)
        {
            var steps = recipe.Steps;
            for (var i = 0; i < steps.Length; i++)
            {
                if (steps[i].verb == verb)
                    return true;
            }

            return false;
        }

        // Slot A on the ledge: glance at the partner below, face it, then pull it up (the verb checks the same predicate as the R key of a
        // human). A human below is only pulled when it asks with R (RPC_RequestPullUp); BoostSentAt is set to the time of the yank so the
        // partner's Hold step stands still until it flies.
        private bool StepPullUp(float now, float dt, CoopJob job)
        {
            if (_partner == null || _partnerAssist == null)
                return false;

            var yank = GnomeAnimationTimings.PullUpYank;
            if (job.HumanSlot == 1 - _jobSlot)
            {
                FaceToward(_partner.transform.position, dt);
                if (Assist.RequestedPullsServed <= _pullsServedAtStep || Assist.LastServedRequester != _partnerAssist)
                    return false;

                job.BoostSentAt = now + yank;
                ClearOffer();
                return true;
            }

            var looking = FaceToward(_partner.transform.position, dt);
            if (_phase == 0)
            {
                if (looking && now - _phaseStart >= _glanceSeconds)
                    _phase = 1;

                return false;
            }

            if (!looking || now < _nextTry)
                return false;

            _nextTry = now + VerbRetry;
            if (!Assist.TryPullUp(_partnerAssist, PullReachSlack))
                return false;

            job.BoostSentAt = now + yank;
            return true;
        }

        // Stand still facing the spot. Boosted: push towards it in the air and finish when landed. Carrying: finish when the rider left.
        private bool StepHold(float now, float dt, CoopJob job)
        {
            var spot = _stepSpot.transform.position;
            if (job.ForHuman)
                return StepHoldTower3(now, dt, job, spot);

            if (_jobSlot == 1 && HasVerb(job.Recipe, CoopVerb.Throw))
                return StepThrown(now, dt, spot);

            if (job.BoostSentAt >= 0f)
            {
                // Pulled up: the launch comes at the yank of the gesture (BoostSentAt is in the future), so stand still until then.
                if (now < job.BoostSentAt)
                {
                    FaceToward(spot, dt);
                    return false;
                }

                if (now - job.BoostSentAt < AirGrace || _movement.IsAirborne)
                {
                    // A pull goes straight up and over the edge on its own (GnomeAssist): steering in before the feet clear the ledge
                    // put the head under its lip. Only once above it does the bot steer onto the spot.
                    if (HasVerb(job.Recipe, CoopVerb.PullUp) && _character.transform.position.y < spot.y + 0.05f)
                    {
                        _navigator.ZeroIntent();
                        return false;
                    }

                    // Above the ledge the pull carries the bot onto its spot: only a gentle correction, no forward push.
                    _navigator.Nudge(spot, PlaceRadius, dt, !HasVerb(job.Recipe, CoopVerb.PullUp));
                    return false;
                }

                // Pulled but still below the ledge: the helper tries once more.
                if (!_pullRetried && _partnerAssist != null && spot.y - _character.transform.position.y > 0.3f && HasVerb(job.Recipe, CoopVerb.PullUp))
                {
                    _pullRetried = true;
                    if (_partnerAssist.TryPullUp(Assist, PullReachSlack))
                    {
                        job.BoostSentAt = now + GnomeAnimationTimings.PullUpYank;
                        return false;
                    }
                }

                return true;
            }

            var rider = _stack != null ? _stack.Rider : null;
            if (rider != null)
                _sawRider = true;

            FaceToward(spot, dt);
            return _sawRider && rider == null;
        }

        // B6, Throw job, slot B (the rider): stand still on the seat; once thrown steer in the air towards the ledge; done when it has landed.
        private bool StepThrown(float now, float dt, Vector3 spot)
        {
            if (_stack != null && _stack.IsRiding)
            {
                _sawRider = true;
                FaceToward(spot, dt);
                return false;
            }

            if (!_sawRider)
            {
                FaceToward(spot, dt);
                return false;
            }

            if (_throwLostAt < 0f)
                _throwLostAt = now;

            if (_movement.IsAirborne || now - _throwLostAt < AirGrace)
            {
                _navigator.Nudge(spot, PlaceRadius, dt, true);
                return false;
            }

            return true;
        }

        // B6, tower of three with a human on top. Slot A (base) and slot B (middle) hold the tower: B until the human has climbed on it and
        // left again (or tower3HoldSeconds pass without a climb: the job is cancelled and the tower comes down), A until B is done.
        private bool StepHoldTower3(float now, float dt, CoopJob job, Vector3 spot)
        {
            FaceToward(spot, dt);
            if (_jobSlot == 0)
                return job.SlotDone[1];

            var rider = _stack != null ? _stack.Rider : null;
            if (rider != null)
                _sawRider = true;

            if (!_sawRider && now - _stepStart > BotBalance.Current.tower3HoldSeconds)
            {
                job.Cancel("no_climb", now);
                return false;
            }

            return _sawRider && rider == null;
        }

        private bool StepClimb(float now, float dt)
        {
            if (_partner == null || _partnerStack == null || _stack == null)
                return false;

            FaceToward(_partner.transform.position, dt);
            if (now < _nextTry)
                return false;

            _nextTry = now + ClimbRetry;
            if (!_stack.TryClimbOnto(_partnerStack))
                return false;

            _mountedAt = now;
            return true;
        }

        private bool StepDismount(float now, float dt, CoopJob job)
        {
            if (_stack == null)
                return false;

            if (!_stack.IsRiding)
            {
                if (now - _stepStart > 1.5f)
                    job.Cancel("not_mounted", now);

                return false;
            }

            var spot = _stepSpot.transform.position;
            FaceToward(spot, dt);
            if (now - _mountedAt < _settleSeconds || now < _nextTry)
                return false;

            _nextTry = now + VerbRetry;
            return _stack.RequestDismount(true, Flat(spot - _character.transform.position));
        }

        private bool StepThrow(float now, float dt)
        {
            if (_stack == null)
                return false;

            // A human rider is only thrown on its own request (T, RPC_RequestThrow): the bot waits for it to leave, as in StepHold.
            if (HasHumanRider() || (_job != null && _job.HumanSlot == 1 - _jobSlot))
            {
                var humanRider = _stack.Rider;
                if (humanRider != null)
                    _sawRider = true;

                FaceToward(_stepSpot.transform.position, dt);
                return _sawRider && humanRider == null;
            }

            var spot = _stepSpot.transform.position;
            FaceToward(spot, dt);
            if (now < _nextTry)
                return false;

            _nextTry = now + VerbRetry;
            return _stack.CanThrowRider(out _) && _stack.ThrowRider(Flat(spot - _character.transform.position));
        }

        // Turns on the spot towards a point; true when aligned.
        private bool FaceToward(Vector3 point, float dt)
        {
            var to = Flat(point - _character.transform.position);
            if (to.sqrMagnitude < 0.0004f)
            {
                _navigator.Face(_navigator.Yaw, dt);
                return true;
            }

            var yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            _navigator.Face(yaw, dt);
            return Mathf.Abs(Mathf.DeltaAngle(_navigator.Yaw, yaw)) <= FaceTolerance;
        }

        // ---- End of a job (success or cancel): get off the tower, stay a moment if up on the ledge, walk back down ----

        private void TickJobEnd(float now, float dt, CoopJob job)
        {
            if (!_endBegan)
            {
                ClearOffer();
                if (_interactor != null)
                    _interactor.CancelBotHold();
                _endBegan = true;
                _endStart = now;
                var position = _character.transform.position;
                _endElevated = Flat(position - job.LandingPosition).sqrMagnitude < 12f && Mathf.Abs(position.y - job.LedgeY) < 0.35f;
                // A job made from a height link (stranded bot, tower of three) ends where it is: no dwell and no walk off the ledge
                // (the descent started a loop of launches); the gnome goes back to its normal behaviour.
                if (job.LinkIndex >= 0)
                    _endElevated = false;

                _dwellUntil = now + (job.Status == CoopJob.JobStatus.Succeeded && _endElevated ? job.DwellSeconds + (float)_rng.NextDouble() * DwellRandom : 0f);
                _nextTry = 0f;
            }

            if (_stack != null && _stack.IsRiding)
            {
                // Step off the tower (a plain step, no hop).
                _navigator.ZeroIntent();
                if (now >= _nextTry)
                {
                    _nextTry = now + ClimbRetry;
                    _stack.RequestDismount(false, Vector3.zero);
                }

                return;
            }

            if (_stack != null && _stack.RidersAbove > 0 && now - _endStart < 4f)
            {
                _navigator.Face(_navigator.Yaw, dt);
                return;
            }

            if (!_endElevated)
            {
                LeaveJob();
                return;
            }

            // A human riding on top is never walked off a ledge without its own key.
            if (now < _dwellUntil || HasHumanRider())
            {
                _navigator.Face(LookYaw(now), dt);
                return;
            }

            var feet = _character.transform.position;
            if ((!_movement.IsAirborne && feet.y < job.LedgeY - 0.35f) || now - _dwellUntil > DescentSeconds)
            {
                LeaveJob();
                return;
            }

            // Walk off the edge on the approach side.
            _navigator.Nudge(feet + job.DescentDirection * 2f, 0.05f, dt, true);
        }
    }
}
