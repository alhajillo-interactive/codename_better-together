using BetterTogether.Diagnostics;
using BetterTogether.Environment;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Player;
using Fusion;
using UnityEngine;
using UnityEngine.AI;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Brain of one gnome bot (B1.1): decides where to go and lets <see cref="BotNavigator"/> walk there through PlayerMovement.
    /// States: escort the nearest free human gnome, or wander when there is none; on top of them (B1.2) three interruptions in fixed
    /// priority: stone (mash the interact key), the camper is a threat (crouch still or flee), and a teammate in trouble far from the
    /// camper (free it from the cage or break its stone). Plain C# object owned by the master's
    /// MatchManager (never networked, rebuilt by whoever is master, so a migration just creates it again).
    /// Decides at 5 Hz, executes every tick, and measures time with the runner's simulation time only.
    /// </summary>
    public sealed partial class GnomeBotBrain
    {
        private enum State : byte { Escort, Wander, Flee, HideStill, Rescue, Job, Carry, Order }

        private enum RescueKind : byte { None, Cage, Stone }

        // Balance values.
        private const float DecisionInterval = 0.2f;
        private static float EscortRepickDistance => BotBalance.Current.escortRepickDistance;
        private static float RunSpeedOn => BotBalance.Current.runSpeedOn;
        private static float RunSpeedOff => BotBalance.Current.runSpeedOff;
        private static float CatchUpDistance => BotBalance.Current.catchUpDistance;
        private static float WanderMin => BotBalance.Current.wanderMin;
        private static float WanderMax => BotBalance.Current.wanderMax;
        private static float CamperAvoid => BotBalance.Current.camperAvoid;
        private static float PauseMin => BotBalance.Current.pauseMin;
        private static float PauseMax => BotBalance.Current.pauseMax;
        private static float HesitateChance => BotBalance.Current.hesitateChance; // per decision (0.2 s)
        private static float HesitateSeconds => BotBalance.Current.hesitateSeconds;
        private const float ReactionFloor = 0.35f;     // Persona reaction ranges are clamped to 0.35-0.8 s.
        private const float ReactionCeiling = 0.8f;
        private const int AnchorTries = 4;
        private const int WanderTries = 6;

        // Interruptions (B1.2).
        private static float PressDelayMin => BotBalance.Current.pressDelayMin; // Seconds after turning to stone before the first press.
        private static float PressDelayRandom => BotBalance.Current.pressDelayRandom;
        private static float PressHzMin => BotBalance.Current.pressHzMin;
        private static float PressHzRandom => BotBalance.Current.pressHzRandom; // 5-8 presses per second.
        private const float HideReactBase = 0.35f;     // Never react faster than this.
        private static float HideReactRandom => BotBalance.Current.hideReactRandom;
        private static float HideReactPerSeat => BotBalance.Current.hideReactPerSeat;
        private static float HideReactMax => BotBalance.Current.hideReactMax;
        private static float HideMinStay => BotBalance.Current.hideMinStay; // An interruption is never left sooner than this.
        private static float HideExitThreat => BotBalance.Current.hideExitThreat;
        private static float HideExitSeconds => BotBalance.Current.hideExitSeconds;
        private const int FleeTries = 8;
        private static float FleeMinDistance => BotBalance.Current.fleeMinDistance;
        private static float FleeMaxDistance => BotBalance.Current.fleeMaxDistance;
        private static float FleeSafeDistance => BotBalance.Current.fleeSafeDistance; // The refuge is at least this far from the camper.
        private static float FleeKeepOut => BotBalance.Current.fleeKeepOut; // The way there never passes closer than this to the camper.
        private static float FleeFrontAngle => BotBalance.Current.fleeFrontAngle; // Nor does the refuge sit inside this cone in front of him.
        private static float RescueCamperDistance => BotBalance.Current.rescueCamperDistance;
        private static float RescueUnknownSeconds => BotBalance.Current.rescueUnknownSeconds;
        private static float RescueHumanBlock => BotBalance.Current.rescueHumanBlock; // A free human this close to the site counts as the one going.
        private static float RescueTimeout => BotBalance.Current.rescueTimeout;
        private static float RescueCooldown => BotBalance.Current.rescueCooldown;
        private static float RescueStartDistance => BotBalance.Current.rescueStartDistance;
        private static float RescueConfirmSeconds => BotBalance.Current.rescueConfirmSeconds;

        private readonly PlayerCharacter _character;
        private readonly PlayerMovement _movement;
        private readonly Petrifiable _stone;
        private readonly GnomeCapture _capture;
        private readonly GnomeStack _stack;
        private readonly PlayerInteractor _interactor;
        private readonly BotMoveIntent _intent;
        private readonly BotNavigator _navigator;
        private System.Random _rng;
        private readonly int _seat;

        private State _state = State.Wander;
        private float _nextDecision;
        private float _reactUntil;
        private float _pauseUntil;
        private float _lookAt;
        private float _lookYaw;
        private bool _hasGoal;
        private Vector3 _goal;
        private bool _arrivedPause;
        private BotTeamSense _team;
        private float _lastThreat; // Last threat computed by Decide (read by the debug overlay).

        // Stone interruption.
        private bool _wasStone;
        private bool _pressedThisFreeze;
        private float _nextPress;

        // Threat interruption.
        private bool _hiding;
        private float _threatSince = -1f;
        private float _hideReact;
        private float _hideStayUntil;
        private float _calmSince = -1f;

        // Rescue interruption.
        private RescueKind _rescue;
        private GnomeCage _rescueCage;
        private Petrifiable _rescueStone;
        private StoneRescue _rescueAction;
        private Vector3 _rescueSite;
        private float _rescueDeadline;
        private float _rescueCooldownUntil;
        private float _rescueDoneAt = -1f;

        // Escort bookkeeping.
        private PlayerCharacter _escorted;
        private float _escortAngle;
        private float _escortDistance;
        private Vector3 _escortAnchor;
        private bool _escortAnchorSet; // False until the first goal of this escort: every bot walks in once, then only 'approachOnOwn' ones chase a still human.
        private Vector3 _lastEscortedPosition;
        private float _lastEscortedTime;
        private bool _escortedRunning;

        public GnomeBotBrain(PlayerCharacter character, int matchSeed)
        {
            _character = character;
            _seat = Mathf.Max(1, (int)character.BotSeat);
            _movement = character.GetComponent<PlayerMovement>();
            _stone = character.GetComponent<Petrifiable>();
            _capture = character.GetComponent<GnomeCapture>();
            _stack = character.GetComponent<GnomeStack>();
            _interactor = character.GetComponent<PlayerInteractor>();
            _persona = BotPersona.ForSeat(_seat);
            _rng = new System.Random(unchecked(matchSeed * 31 + _seat));

            // The movement may have created an empty source on its own; a foreign one is replaced by ours.
            _intent = _movement != null ? _movement.IntentSource as BotMoveIntent : null;
            if (_intent == null)
            {
                _intent = new BotMoveIntent();
                if (_movement != null)
                    _movement.IntentSource = _intent;
            }

            _navigator = new BotNavigator(character, _movement, _intent, _rng);
        }

        /// <summary>New match: fresh random source (also given to the navigator).</summary>
        public void Reseed(int matchSeed)
        {
            _rng = new System.Random(unchecked(matchSeed * 31 + _seat));
            _navigator.SetRng(_rng);
            _navigator.ResetStats();
            ResetCpuStats();
        }

        /// <summary>The character this brain drives.</summary>
        public PlayerCharacter Character => _character;

        /// <summary>Stands the bot still (other phases, or the brain being released).</summary>
        public void Release()
        {
            FlushCpuTelemetry();
            LeaveJob();
            LeaveCarry();
            ResetPrank();
            CancelInterrupts();
            if (IsHoneyLurer || _lureItem != null)
                EndLure(0f, 0f);
            ResetFeedback();
            _wasStone = false;
            _pressedThisFreeze = false;
            ResetSocial();
            _intent.Crouch = false;
            _navigator.Stop();
            _hasGoal = false;
        }

        /// <summary>Master only, once per tick while the match is in the Playing phase.</summary>
        public void Tick(NetworkRunner runner, float dt, BotTeamSense team)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            TickCore(runner, dt, team);
            RecordCpu(System.Diagnostics.Stopwatch.GetTimestamp() - started);
#else
            TickCore(runner, dt, team);
#endif
        }

        private void TickCore(NetworkRunner runner, float dt, BotTeamSense team)
        {
            if (_character == null || _character.Object == null || !_character.Object.IsValid || _movement == null)
                return;

            var now = runner.SimulationTime;
            _nowSeen = now;
            _team = team;
            TickFeedback();
            // A job that already ended lets go of the bot even if it is stone or caged (no waiting for the coordinator grace).
            if (_job != null && _job.Status != CoopJob.JobStatus.Running && ((_stone != null && _stone.IsStone) || (_capture != null && _capture.IsCaptured)))
                LeaveJob();

            // Same for a finished carry job (B2.4): a stone or caged bot lets go of the item at once.
            if (_carry != null && _carry.Status != CarryJob.CarryStatus.Running && ((_stone != null && _stone.IsStone) || (_capture != null && _capture.IsCaptured)))
                LeaveCarry();

            // Social reactions end the moment anything with priority takes the bot.
            if (_socialPhase != SocialPhase.None && (_job != null || _carry != null || (_stone != null && _stone.IsStone) || (_capture != null && _capture.IsCaptured)))
                CancelSocial();

            PrankPreTick();
            if (TickStone(now))
                return;

            // A two-gnome carry (B2.4) sits next to the cooperative job: below the stone interruption, above everything else.
            if (_carry != null)
            {
                if (_capture != null && _capture.IsCaptured)
                    _navigator.ZeroIntent();
                else
                    TickCarry(now, dt);

                return;
            }

            // A cooperative job (B2.2) is below the stone interruption and above everything else; the coordinator cancels it on a threat.
            if (_job != null)
            {
                if (_capture != null && _capture.IsCaptured)
                    _navigator.ZeroIntent();
                else
                    TickJob(now, dt);

                return;
            }

            // A gag between bots (B3.3) is below jobs and above the base behaviour; BotMischief ends it on any interruption.
            if (_miMode != MischiefMode.None)
            {
                TickMischief(now, dt);
                return;
            }

            // The joker (B3.2): bait and carousel on a human; the only thing allowed to move a bot with a human on top.
            if (TickPrank(now, dt))
                return;

            // Standing still for a one-shot gesture (a rejected offer's shrug): moving would cut the clip.
            // A threat, an order or a teammate in trouble always cut the pause (the shrug may be lost: that is fine).
            if (now < _prStillUntil && (_orderActive || _lastThreat > 0f || !NoMateInTrouble()))
                _prStillUntil = 0f;

            if (now < _prStillUntil)
            {
                _intent.Crouch = false;
                _navigator.ZeroIntent();
                _navigator.Face(_navigator.Yaw, dt);
                _hasGoal = false;
                return;
            }

            // A human standing on this bot (any state, also after a job ended or was cancelled): stay put, only turn.
            if (HasHumanRider())
            {
                _intent.Crouch = false;
                _navigator.ZeroIntent();
                _navigator.Face(_navigator.Yaw, dt);
                _hasGoal = false;
                return;
            }

            if (!CanAct())
            {
                // Riding with no job (it ended or was cancelled): step off, or the base below stays pinned.
                if (_stack != null && _stack.IsRiding && now >= _nextTry)
                {
                    _nextTry = now + 0.3f;
                    _stack.RequestDismount(false, Vector3.zero);
                }

                CancelInterrupts();
                _intent.Crouch = false;
                _navigator.ZeroIntent();
                _hasGoal = false;
                return;
            }

            if (now >= _nextDecision)
            {
                _nextDecision = now + DecisionInterval;
                Decide(now);
            }

            // The car's traps (phase 5) come from the base behaviour only: a threat, a rescue or an order already changed the state.
            if ((_state == State.Wander || _state == State.Escort) && (TickHorn(now, dt) || TickHoneyLure(now, dt) || TickTrap(now, dt)))
                return;

            Execute(now, dt);
        }

        // A captured, riding or carrying-a-tower bot cannot walk (a stone one is handled by TickStone before this).
        private bool CanAct()
        {
            if (_stone != null && _stone.IsStone)
                return false;

            if (_capture != null && _capture.IsCaptured)
                return false;

            return _stack == null || (!_stack.IsRiding && _stack.RidersAbove == 0);
        }

        // ---- Decision (5 Hz) ----

        private void Decide(float now)
        {
            // Interruptions in fixed priority (stone was handled before): threat, then rescue, then the base behaviour.
            var threat = _team != null ? _team.ThreatFor(_character, _stone) : 0f;
            _lastThreat = threat;
            // An order of the wheel comes first (the human decided, Docs/plan-bots-ia.md): only a high threat cuts it.
            if (_orderActive && threat < _orderSettings.keepOrderBelowThreat)
            {
                DecideOrder(now);
                return;
            }

            if (UpdateHide(now, threat))
            {
                CancelSocial();
                ClearOrder(); // A threat ends an order of the wheel silently, like anything else (EnterHide already set the state).
                return;
            }

            // An order of the wheel (B2.5) is above the bot's own rescues: the human decided.
            if (_orderActive)
            {
                DecideOrder(now);
                return;
            }

            if (UpdateRescue(now, threat))
                return;

            var human = FindEscorted();
            if (human != _escorted)
            {
                _escorted = human;
                _arrivedPause = false;
                ResetSocial();
                if (human != null)
                    BeginEscort(human, now);
                else
                    _hasGoal = false;
            }

            if (human != null)
            {
                _state = State.Escort;
                DecideEscort(human, now);
            }
            else
            {
                if (_state != State.Wander)
                    _hasGoal = false;

                _state = State.Wander;
                DecideWander(now);
            }

            // An occasional doubt: stop 0.3 s and look aside.
            if (now >= _pauseUntil && _rng.NextDouble() < HesitateChance)
            {
                _pauseUntil = now + HesitateSeconds;
                _lookYaw = _navigator.Yaw + (_rng.Next(2) == 0 ? 60f : -60f);
            }
        }

        // Nearest human gnome that is not stone or caged; null when there is none (or the one we followed left).
        private PlayerCharacter FindEscorted()
        {
            PlayerCharacter best = null;
            var bestSqr = float.MaxValue;
            var all = PlayerCharacter.All;
            var origin = _character.transform.position;
            for (var i = 0; i < all.Count; i++)
            {
                var other = all[i];
                if (other == null || other == _character || other.IsBot || other.Role != PlayerRole.Gnome || other.Runner != _character.Runner)
                    continue;

                if (other.Object == null || !other.Object.IsValid)
                    continue;

                if (other.TryGetComponent<Petrifiable>(out var stone) && stone.IsStone)
                    continue;

                if (other.TryGetComponent<GnomeCapture>(out var capture) && capture.IsCaptured)
                    continue;

                var sqr = (other.transform.position - origin).sqrMagnitude;
                // A little loyalty to the current target, so two humans at similar distances do not make it dither.
                if (other == _escorted)
                    sqr *= 0.64f;

                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = other;
                }
            }

            return best;
        }

        // Behind and to one side of the human (never in front, so it does not block the view), at a distance inside the persona's band.
        private void RollEscortSpot()
        {
            var side = (_seat & 1) == 0 ? 1f : -1f;
            var range = _persona.escortSideRange;
            _escortAngle = 180f + side * Mathf.Lerp(range.x, range.y, (float)_rng.NextDouble());
            // Bots that come by themselves aim for the near half of the band, the others for the middle and far part.
            var t0 = _persona.approachOnOwn ? 0.1f : 0.3f;
            var t1 = _persona.approachOnOwn ? 0.5f : 0.8f;
            var t = Mathf.Lerp(t0, t1, (float)_rng.NextDouble());
            _escortDistance = Mathf.Lerp(_persona.minDistance, _persona.maxDistance, t);
        }

        private void BeginEscort(PlayerCharacter human, float now)
        {
            RollEscortSpot();
            _escortAnchor = human.transform.position;
            _escortAnchorSet = false;
            _lastEscortedPosition = human.transform.position;
            _lastEscortedTime = now;
            _escortedRunning = false;
            _hasGoal = false;
            React(now);
        }

        private void DecideEscort(PlayerCharacter human, float now)
        {
            var position = human.transform.position;
            // Speed of the human from its replicated position (every peer sees the same transform).
            var elapsed = now - _lastEscortedTime;
            if (elapsed > 0.01f)
            {
                var speed = Flat(position - _lastEscortedPosition).magnitude / elapsed;
                if (speed > RunSpeedOn)
                    _escortedRunning = true;
                else if (speed < RunSpeedOff)
                    _escortedRunning = false;

                _lastEscortedPosition = position;
                _lastEscortedTime = now;
            }

            var distance = Flat(position - _character.transform.position).magnitude;
            UpdateSocial(human, distance, now);
            if (_socialPhase != SocialPhase.None)
                return; // The greeting reaction has the bot for a moment; the escort resumes afterwards.

            // Two thresholds (min, max) and a hold time: the bot only walks when it has been beyond max for holdSeconds. Inside the band it
            // stands and looks at the human; closer than min it never walks away (only Shy steps back, in the greeting).
            if (distance > _persona.maxDistance)
            {
                if (_farSince < 0f)
                    _farSince = now;
            }
            else
            {
                _farSince = -1f;
                // Walking to a goal and already inside the band at the distance it rolled: stop there.
                if (_hasGoal && distance <= _escortDistance)
                {
                    _hasGoal = false;
                    _arrivedPause = false;
                    _navigator.Stop();
                }
            }

            var far = _farSince >= 0f && now - _farSince >= _persona.holdSeconds;
            if (!far)
                return;

            // Bots that approach on their own come in whenever they are beyond max; the others wait until the human has moved on.
            var humanMoved = Flat(position - _escortAnchor).sqrMagnitude > EscortRepickDistance * EscortRepickDistance;
            if (_hasGoal && !humanMoved)
                return;

            if (!_persona.approachOnOwn && !_hasGoal && !humanMoved && _escortAnchorSet)
                return;

            // The goal is sampled on the Gnomo NavMesh; if that fails, other angles are tried, and the old goal is kept as a last resort.
            for (var attempt = 0; attempt < 4; attempt++)
            {
                var yaw = human.transform.eulerAngles.y + _escortAngle + attempt * 35f * (attempt % 2 == 0 ? 1f : -1f);
                var goal = position + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * _escortDistance;
                if (!_navigator.TrySample(goal, 2.5f, out var sampled))
                    continue;

                // Slight reaction delay when the goal first appears; later nudges while the human walks have none.
                if (!_hasGoal)
                    React(now);

                _escortAnchor = position;
                _escortAnchorSet = true;
                _goal = sampled;
                _hasGoal = true;
                return;
            }

            // Nothing found: keep the previous goal (if any) and look again at the next decision.
        }

        private void DecideWander(float now)
        {
            if (_hasGoal && !_arrivedPause)
                return;

            if (_arrivedPause)
            {
                if (now < _pauseUntil)
                    return;

                _arrivedPause = false;
                _hasGoal = false;
            }

            if (_hasGoal)
                return;

            if (TryPickWanderPoint(out var point))
            {
                _goal = point;
                _hasGoal = true;
                React(now);
            }
            else
            {
                // Nothing reachable found: stand and look around a little, try again soon.
                _pauseUntil = now + 0.5f;
                _arrivedPause = true;
            }
        }

        private bool TryPickWanderPoint(out Vector3 point)
        {
            point = default;
            var origin = _character.transform.position;
            var camper = FindCamper();
            // A persona that clings to another bot (Pipo to Tina) first looks for a spot around that bot.
            var anchor = _persona.wanderAnchorSeat > 0 ? FindBotBySeat(_persona.wanderAnchorSeat) : null;
            if (anchor != null)
            {
                var range = _persona.wanderAnchorRange;
                var center = anchor.transform.position;
                for (var i = 0; i < AnchorTries; i++)
                {
                    var angle = (float)(_rng.NextDouble() * Mathf.PI * 2.0);
                    var radius = Mathf.Lerp(range.x, range.y, (float)_rng.NextDouble());
                    var candidate = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
                    if (!_navigator.TrySample(candidate, 1.5f, out var sampled))
                        continue;

                    if (camper != null && Flat(sampled - camper.transform.position).sqrMagnitude < CamperAvoid * CamperAvoid)
                        continue;

                    point = sampled;
                    return true;
                }
            }

            for (var i = 0; i < WanderTries; i++)
            {
                var angle = (float)(_rng.NextDouble() * Mathf.PI * 2.0);
                var radius = Mathf.Lerp(WanderMin, WanderMax, (float)_rng.NextDouble());
                var candidate = origin + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
                if (!_navigator.TrySample(candidate, 2f, out var sampled))
                    continue;

                if (camper != null && Flat(sampled - camper.transform.position).sqrMagnitude < CamperAvoid * CamperAvoid)
                    continue;

                point = sampled;
                return true;
            }

            return false;
        }

        // Another free gnome bot of this match by seat; null when it is not there (then the bot wanders alone).
        private PlayerCharacter FindBotBySeat(int seat)
        {
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var other = all[i];
                if (other == null || other == _character || !other.IsBot || other.BotSeat != seat || other.Role != PlayerRole.Gnome || other.Runner != _character.Runner)
                    continue;

                if ((other.TryGetComponent<Petrifiable>(out var stone) && stone.IsStone) || (other.TryGetComponent<GnomeCapture>(out var cage) && cage.IsCaptured))
                    continue;

                return other;
            }

            return null;
        }

        private PlayerCharacter FindCamper()
        {
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var other = all[i];
                if (other != null && other.Role == PlayerRole.Camper && other.Runner == _character.Runner)
                    return other;
            }

            return null;
        }

        // Reaction delay when the goal changes: the persona's range, clamped to 0.35-0.8 s.
        private void React(float now)
        {
            var range = _persona.reactionRange;
            var delay = Mathf.Lerp(range.x, range.y, (float)_rng.NextDouble());
            var scale = BotDifficulty.Current.reactionMultiplier;
            _reactUntil = Mathf.Max(_reactUntil, now + Mathf.Clamp(delay * scale, ReactionFloor, ReactionCeiling * Mathf.Max(1f, scale)));
        }

        // ---- Execution (every tick) ----

        private void Execute(float now, float dt)
        {
            // Crouch only while hiding still (a crouched, still gnome turns into the garden ornament by itself).
            if (_state != State.Escort)
                CancelSocial();

            _intent.Crouch = _state == State.HideStill;
            if (_state == State.Escort && TickSocial(now, dt))
                return;

            switch (_state)
            {
                case State.HideStill:
                    _navigator.Face(_navigator.Yaw, dt);
                    return;
                case State.Flee:
                    ExecuteFlee(now, dt);
                    return;
                case State.Rescue:
                    ExecuteRescue(now, dt);
                    return;
                case State.Order:
                    ExecuteOrder(now, dt);
                    return;
            }

            if (!_hasGoal || now < _reactUntil)
            {
                _navigator.Face(LookYaw(now), dt);
                return;
            }

            if (_arrivedPause || now < _pauseUntil)
            {
                _navigator.Face(_arrivedPause ? LookYaw(now) : _lookYaw, dt);
                return;
            }

            var sprint = false;
            if (_state == State.Escort && _escorted != null)
            {
                var distance = Flat(_escorted.transform.position - _character.transform.position).magnitude;
                // Sprint only to catch up (the bot is beyond its far threshold): never while moving away from the human.
                sprint = distance > _persona.maxDistance && (_escortedRunning || distance > CatchUpDistance);
            }

            _navigator.SetDestination(_goal, sprint);
            var status = _navigator.Tick(now, dt);
            switch (status)
            {
                case BotNavigator.Status.Arrived:
                    if (_state == State.Escort)
                        _navigator.Face(LookYaw(now), dt);
                    else
                        OnArrived(now);
                    break;
                case BotNavigator.Status.Unreachable:
                case BotNavigator.Status.GaveUp:
                    // Abandon the goal; the next decision picks another one.
                    _hasGoal = false;
                    _arrivedPause = false;
                    if (_state == State.Escort)
                        RollEscortSpot();

                    _navigator.Stop();
                    break;
            }
        }

        private void OnArrived(float now)
        {
            if (_state == State.Wander)
            {
                _arrivedPause = true;
                _pauseUntil = now + Mathf.Lerp(PauseMin, PauseMax, (float)_rng.NextDouble());
                _lookAt = now;
                _lookYaw = _navigator.Yaw;
            }
        }

        // While waiting (reacting, pausing at a wander point, standing next to the escorted human) the bot looks around or at the human.
        private float LookYaw(float now)
        {
            if (_state == State.Escort && _escorted != null)
            {
                var toHuman = Flat(_escorted.transform.position - _character.transform.position);
                if (toHuman.sqrMagnitude > 0.25f)
                    return Mathf.Atan2(toHuman.x, toHuman.z) * Mathf.Rad2Deg;
            }

            if (now >= _lookAt)
            {
                _lookAt = now + 0.8f + (float)_rng.NextDouble();
                _lookYaw = _navigator.Yaw + Mathf.Lerp(-90f, 90f, (float)_rng.NextDouble());
            }

            return _lookYaw;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
