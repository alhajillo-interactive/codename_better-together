using BetterTogether.Diagnostics;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Orders of the ping wheel (B2.5) and the speech of the bot. An order sits above escorting and wandering and below every interruption
    /// (stone, threat): a threat ends it silently, like it ends anything else. "Ven" walks to the point, "Torre aquí" walks there and
    /// stands as the base of a tower, "Distrae" walks there and taunts; "¡Ayuda!" is decided by the coordinator, which may also send a
    /// rescue order (<see cref="TryOrderRescue"/>). Nothing here is networked except the lines and the verb icon written through
    /// <see cref="PlayerCharacter.SetBotBark"/> and <see cref="PlayerCharacter.SetBotJobIcon"/>. A new master starts with no order.
    /// </summary>
    public sealed partial class GnomeBotBrain
    {
        private static float OrderSprintDistance => BotBalance.Current.orderSprintDistance;

        private byte _orderKind;
        private bool _orderActive;
        private bool _orderArrived;
        private float _orderUntil;
        private float _orderNextTaunt;
        private int _orderSenderRaw;
        private Vector3 _orderPoint;
        private BotOrderSettings _orderSettings = new();
        private byte _shownIcon = 255;
        private bool _wasThrowCount;

        /// <summary>This bot follows an order of the wheel (not a job, not a rescue).</summary>
        public bool HasOrder => _orderActive;

        /// <summary>Participant (<c>ParticipantId.Raw</c>) of the human that gave the current order, or 0.</summary>
        public int OrderSenderRaw => _orderActive ? _orderSenderRaw : 0;

        /// <summary>The bot says a line (replicated; every human gnome that can see it shows a bubble).</summary>
        public void Say(BotBark line, int toRaw = 0)
        {
            if (_character != null)
                _character.SetBotBark((byte)line, toRaw);
        }

        /// <summary>
        /// Coordinator: the bot takes an order to a point. False (nothing changed) when it is busy, the point is not on its NavMesh, or a
        /// Distrae order is not safe: the camper is unknown, too close to the point, or this bot is under threat.
        /// </summary>
        public bool TryOrder(byte kind, Vector3 point, int senderRaw, BotOrderSettings settings, float now)
        {
            if (kind != BotOrderKind.Come && kind != BotOrderKind.Tower && kind != BotOrderKind.Distract)
                return false;

            if (!IsFreeForJob(now) || !CanAct() || !_navigator.TrySample(point, 2.5f, out var sampled))
                return false;

            var s = settings ?? new BotOrderSettings();
            if (kind == BotOrderKind.Distract)
            {
                if (_team == null || !_team.CamperKnown || Flat(sampled - _team.LastKnownPosition).sqrMagnitude < s.distractMinCamperDistance * s.distractMinCamperDistance)
                    return false;

                if (_team.ThreatFor(_character, _stone) > s.distractMaxThreat)
                    return false;
            }

            BeginOrder(kind, sampled, senderRaw, s, now);
            return true;
        }

        /// <summary>True while this bot walks to, or taunts at, the point of a Distrae order.</summary>
        public bool IsDistracting => _orderActive && _orderKind == BotOrderKind.Distract;

        /// <summary>
        /// Coordinator: an order of the wheel may take this busy bot (Docs/plan-bots-ia.md: the player's orders come first). True for a bot
        /// in a joke, a prank, a trap run or a job among bots; never for a stone or caged bot, one in a two-gnome carry, one in a job with a
        /// human, one with a human on top, or one stunned, frozen or in the air.
        /// </summary>
        public bool CanBePreemptedForOrder(float now)
        {
            if (_character == null || IsStoneOrCaptured || _carry != null || HasHumanRider())
                return false;

            if (_job != null && _job.HumanSlot >= 0)
                return false;

            if (_movement != null && (_movement.IsStunned || _movement.IsFrozen || _movement.IsAirborne))
                return false;

            return _job != null || _prPhase != PrankPhase.None || _miMode != MischiefMode.None || _trap >= 0 || IsHoneyLurer
                   || (_interactor != null && _interactor.Carried != null) || IsFreeForJob(now);
        }

        /// <summary>Coordinator: frees a busy bot for an order (see <see cref="CanBePreemptedForOrder"/>). The job among bots is cancelled for both.</summary>
        public void PreemptForOrder(float now)
        {
            if (_job != null && _job.HumanSlot < 0)
            {
                _job.Cancel("order", now);
                LeaveJob();
            }

            if (_prPhase != PrankPhase.None)
                EndPrank(now, false, _persona.prankFailCooldown);

            DropTrap("order");
            if (IsHoneyLurer)
                EndLure(now, LureCooldown);
            ClearMischiefLocal();
            if (_interactor != null && _interactor.Carried != null)
                _interactor.TryRelease();
        }

        /// <summary>
        /// Coordinator: the bot goes to free the caged or stone gnome nearest to <paramref name="near"/> (within <paramref name="radius"/>),
        /// without the "is the site calm" check of its own rescue (a human asked). False when it is busy or there is nothing to free.
        /// </summary>
        public bool TryOrderRescue(Vector3 near, float radius, float now)
        {
            if (!IsFreeForJob(now) || !CanAct())
                return false;

            var kind = RescueKind.None;
            GnomeCage cage = null;
            Petrifiable stone = null;
            var site = default(Vector3);
            var bestSqr = radius * radius;
            var cages = GnomeCage.All;
            for (var i = 0; i < cages.Count; i++)
            {
                var candidate = cages[i];
                if (candidate == null || candidate.Runner != _character.Runner || candidate.Occupant == null)
                    continue;

                var position = candidate.ExitPoint.position;
                var sqr = Flat(position - near).sqrMagnitude;
                if (sqr < bestSqr && _navigator.TrySample(position, 2.5f, out var sampled))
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
                var sqr = Flat(position - near).sqrMagnitude;
                if (sqr < bestSqr && _navigator.TrySample(position, 2.5f, out var sampled))
                {
                    bestSqr = sqr;
                    kind = RescueKind.Stone;
                    cage = null;
                    stone = candidate;
                    site = sampled;
                }
            }

            if (kind == RescueKind.None)
                return false;

            BeginRescue(kind, cage, stone, site, now);
            return true;
        }

        /// <summary>Coordinator: the human cancelled the order (a repeated ping on its marker). The bot goes back to its business at once.</summary>
        public void CancelOrder(int senderRaw)
        {
            if (!_orderActive || (senderRaw != 0 && _orderSenderRaw != senderRaw))
                return;

            EndOrder("cancel", true);
        }

        private void BeginOrder(byte kind, Vector3 point, int senderRaw, BotOrderSettings settings, float now)
        {
            CancelInterrupts();
            _orderActive = true;
            _orderKind = kind;
            _orderArrived = false;
            _orderPoint = point;
            _orderSenderRaw = senderRaw;
            _orderSettings = settings;
            _orderUntil = now + settings.comeTimeoutSeconds;
            _orderNextTaunt = 0f;
            _goal = point;
            _hasGoal = true;
            _arrivedPause = false;
            _state = State.Order;
            _navigator.Stop();
            _intent.Crouch = false;
            React(now);
            if (Telemetry.Enabled)
                Telemetry.Begin("bot_order", _character).Int("kind", kind).Int("seat", _seat).Send();
        }

        // Silent: forgets the order without choosing the next behaviour (used when something else takes over the bot).
        private void ClearOrder()
        {
            if (!_orderActive)
                return;

            if (_orderArrived && _orderKind == BotOrderKind.Tower)
                _character.SetBotOffer(0);

            _orderActive = false;
            _orderArrived = false;
            _orderKind = 0;
        }

        private void EndOrder(string result, bool resume)
        {
            if (!_orderActive)
                return;

            ClearOrder();
            if (Telemetry.Enabled)
                Telemetry.Begin("bot_order_end", _character).Str("result", result).Int("seat", _seat).Send();

            if (resume)
            {
                _navigator.Stop();
                ResumeNormal();
            }
        }

        // 5 Hz: only the time limit; the walking and the arrival are checked every tick by ExecuteOrder.
        private void DecideOrder(float now)
        {
            if (now >= _orderUntil)
                EndOrder(_orderArrived ? "done" : "timeout", true);
        }

        private void ExecuteOrder(float now, float dt)
        {
            if (!_orderActive)
            {
                _state = State.Wander;
                return;
            }

            var toPoint = Flat(_orderPoint - _character.transform.position);
            if (now < _reactUntil)
            {
                _navigator.Face(YawOf(toPoint), dt);
                return;
            }

            if (_orderArrived)
            {
                ExecuteOrderAtPoint(now, dt);
                return;
            }

            _navigator.SetDestination(_goal, toPoint.sqrMagnitude > OrderSprintDistance * OrderSprintDistance);
            var status = _navigator.Tick(now, dt);
            if (status == BotNavigator.Status.Arrived || (toPoint.sqrMagnitude <= _orderSettings.arriveRadius * _orderSettings.arriveRadius && status != BotNavigator.Status.Unreachable))
                OnOrderArrived(now);
            else if (status == BotNavigator.Status.Unreachable && _navigator.TryGetNeededLink(now, out _, out _))
                _navigator.ZeroIntent(); // The way needs a second gnome (B5.1): wait for the coordinator; the order timeout still applies.
            else if (status == BotNavigator.Status.Unreachable || status == BotNavigator.Status.GaveUp)
                EndOrder("unreachable", true);
        }

        private void OnOrderArrived(float now)
        {
            _orderArrived = true;
            _navigator.Stop();
            switch (_orderKind)
            {
                case BotOrderKind.Tower:
                    // Stand still as a base for a while; the human climbs with the usual click. A human on top keeps the bot still (HasHumanRider).
                    _orderUntil = now + _orderSettings.towerWaitSeconds;
                    _character.SetBotOffer(2);
                    break;
                case BotOrderKind.Distract:
                    _orderUntil = now + _orderSettings.distractSeconds;
                    _orderNextTaunt = now;
                    break;
                default:
                    EndOrder("done", true);
                    break;
            }
        }

        private void ExecuteOrderAtPoint(float now, float dt)
        {
            _intent.Crouch = false;
            if (_orderKind == BotOrderKind.Distract)
            {
                if (_team != null && _team.CamperKnown)
                    _navigator.Face(YawOf(Flat(_team.LastKnownPosition - _character.transform.position)), dt);
                else
                    _navigator.Face(_navigator.Yaw, dt);

                if (now >= _orderNextTaunt && Assist != null && Assist.TryTaunt())
                    _orderNextTaunt = now + _orderSettings.distractTauntInterval;
                else if (now >= _orderNextTaunt)
                    _orderNextTaunt = now + 0.5f;

                return;
            }

            _navigator.Face(_navigator.Yaw, dt);
        }

        // ---- Feedback: verb icon and the line of the throw countdown (every tick) ----

        private void TickFeedback()
        {
            var icon = ComputeJobIcon();
            if (icon != _shownIcon)
            {
                _shownIcon = icon;
                _character.SetBotJobIcon(icon);
            }

            var counting = _stack != null && _stack.ThrowCountdownRunning;
            if (counting && !_wasThrowCount)
                Say(BotBark.ALaDeTres);

            _wasThrowCount = counting;
        }

        // 0 nothing, 1 base, 2 bait, 3 rescue, 4 going (see PlayerCharacter.JobIcon).
        private byte ComputeJobIcon()
        {
            if ((_stone != null && _stone.IsStone) || (_capture != null && _capture.IsCaptured))
                return 0;

            switch (_state)
            {
                case State.Order:
                    return _orderKind == BotOrderKind.Tower ? (byte)1 : _orderKind == BotOrderKind.Distract ? (byte)2 : (byte)4;
                case State.Rescue:
                    return _rescue != RescueKind.None ? (byte)3 : (byte)0;
                case State.Job:
                    return _job != null && _job.Status == CoopJob.JobStatus.Running ? (_offering ? (byte)1 : (byte)4) : (byte)0;
                case State.Carry:
                    return _carry != null && _carry.Status == CarryJob.CarryStatus.Running ? (byte)4 : (byte)0;
                default:
                    return 0;
            }
        }

        private void ResetFeedback()
        {
            _shownIcon = 255;
            _wasThrowCount = false;
            if (_character != null)
                _character.SetBotJobIcon(0);
        }
    }
}
