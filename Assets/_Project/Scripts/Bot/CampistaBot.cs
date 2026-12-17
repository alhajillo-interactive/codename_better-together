using BetterTogether.Localization;
using System.Collections.Generic;
using BetterTogether.Audio;
using BetterTogether.Bot.Logic;
using BetterTogether.Combat;
using BetterTogether.Environment;
using BetterTogether.Fireplace;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.Player;
using BetterTogether.Repair;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

namespace BetterTogether.Bot
{
    /// <summary>
    /// The camper played by the game. Master-client object: <see cref="BotPerception"/> senses, <see cref="BotBrain"/> picks a goal and
    /// this class carries it out in FixedUpdateNetwork, then replicates only goal, suspicion and a few events for presentation.
    /// Master change: the new master rebuilds its senses from nothing and takes the goal again; held items are released by themselves.
    /// Late joiner: sees the replicated pose, goal and icon. A player who leaves is just a forgotten contact.
    /// </summary>
    public partial class CampistaBot : NetworkBehaviour, IMatchResettable, IStateAuthorityChanged
    {
        private const float DecideSeconds = 0.2f;
        private const float RepathSeconds = 0.4f;
        private const float Gravity = -20f;

        public static CampistaBot Instance { get; private set; }

        [Header("Parts")]
        [SerializeField] private CharacterController _controller;
        [Tooltip("Where the bot looks from.")]
        [SerializeField] private Transform _eye;
        [Tooltip("Where a held item rides.")]
        [SerializeField] private Transform _hand;
        [SerializeField] private GnomeCarrier _carrier;
        [SerializeField] private Animator _animator;
        [Tooltip("Legs play at the body's real speed so planted feet don't skate (needs the PasoVelocidad parameter).")]
        [SerializeField] private LocomotionCadence _cadence = LocomotionCadence.Default;
        private bool _hasCadenceParameter;
        [Tooltip("Falling speed (m/s, positive) that decides whether walking off the ground counts as a fall (fall and landing animations). Only starts the airborne flag: once on, it stays until the bot lands. Starting from the ground push (-1 m/s) with gravity 20 m/s², 4 m/s is about half a metre of drop: steps and slopes stay in locomotion.")]
        [SerializeField, Min(1f)] private float _fallAirborneSpeed = 4f;
        [Tooltip("Smoothing time (s) of the vertical speed the Animator gets (presentation only, measured from the shown position).")]
        [SerializeField, Min(0.001f)] private float _verticalSpeedSmoothing = 0.1f;
        private bool _hasVerticalSpeedParameter;
        private bool _hasPresentedY;
        private float _presentedY, _presentedVerticalSpeed;
        [Tooltip("Text floating over the head: ?, ! and short comments.")]
        [SerializeField] private TMP_Text _bark;
        [Tooltip("Flash of the camera.")]
        [SerializeField] private Light _flash;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float _walkSpeed = 3f;
        [SerializeField, Min(0f)] private float _runSpeed = 4.5f;
        [SerializeField, Min(0f)] private float _carrySpeed = 2.8f;
        [Tooltip("Speed while carrying a stone gnome to the cage. Apart from the heavy engine pace: the gnome breaks out in a few seconds, so a slow walk never reaches the cage.")]
        [SerializeField, Min(0f)] private float _gnomeCarrySpeed = 2.8f;
        [SerializeField, Min(0f)] private float _turnSpeed = 420f;
        [Tooltip("Metres at which the bot can use what it walks to.")]
        [SerializeField, Min(0.1f)] private float _reach = 1.6f;
        [Tooltip("Seconds a step of a goal may take before the bot gives up on it.")]
        [SerializeField, Min(1f)] private float _stepTimeout = 12f;

        [Tooltip("Seconds it takes to pick up or use something.")]
        [SerializeField, Min(0f)] private float _useSeconds = 1.5f;

        [Header("Camera")]
        [Tooltip("Metres of the bot's camera.")]
        [SerializeField, Min(0f)] private float _flashRange = 5.5f;
        [Tooltip("Seconds the camera is raised before the flash: the warning for the gnomes.")]
        [SerializeField, Min(0f)] private float _flashWindup = 0.8f;
        [Tooltip("Seconds before the camera can be raised again after a shot. There is only one photo per match (CampistaBot.Rage), so this only spaces a raise that was cut short.")]
        [SerializeField, Min(0f)] private float _flashCooldown = 10f;

        [Tooltip("Metres to look for walkable ground around the bot and its destination.")]
        [SerializeField, Min(0.1f)] private float _meshSearchRadius = 3f;
        [Tooltip("Metres above the walkable ground at which he counts as standing on a prop (a mushroom, a rock) and routes from the ground below.")]
        [SerializeField, Min(0.05f)] private float _propStep = 0.35f;

        [Header("Pacing")]
        [Tooltip("Seconds a single chase can last before the bot gives up.")]
        [SerializeField, Min(1f)] private float _chaseGiveUpSeconds = 18f;
        [Tooltip("Seconds of calm after caging a gnome, when it prefers to cook.")]
        [SerializeField, Min(0f)] private float _recoverySeconds = 8f;
        [Tooltip("Seconds it will not chase after losing someone.")]
        [SerializeField, Min(0f)] private float _chaseCooldown = 4f;
        [Tooltip("Seconds a noise stays interesting.")]
        [SerializeField, Min(0f)] private float _noiseMemory = 6f;

        [Tooltip("Extra distance over the reach at which the bot can still pick an item up (m).")]
        [SerializeField, Min(0f)] private float _takeSlack = 0.6f;

        [Header("Unstick")]
        [Tooltip("Seconds walking without moving before the bot steps aside and tries the route again (stuck by the oil, on a prop).")]
        [SerializeField, Min(0.5f)] private float _stuckSeconds = 2.5f;
        [Tooltip("Seconds of the side step when it is stuck.")]
        [SerializeField, Min(0.2f)] private float _detourSeconds = 1.5f;
        [Tooltip("Metres to the free spot it steps to when it is stuck.")]
        [SerializeField, Min(0.5f)] private float _detourRadius = 2f;
        [Tooltip("Extra reach (m) to pick an item up after getting stuck twice on the way to it (the item sits behind furniture).")]
        [SerializeField, Min(0f)] private float _stuckReachBonus = 1.4f;

        [Header("Grab")]
        [Tooltip("Metres at which the bot grabs a gnome it is chasing to take it to the cage (Bryan: if he sees you, he tries to cage you).")]
        [SerializeField, Min(0f)] private float _grabRange = 1.5f;
        [Tooltip("Seconds between two grab attempts (the gnome's owner decides; a refused grab is tried again after this).")]
        [SerializeField, Min(0.1f)] private float _grabCooldown = 0.75f;

        [Header("Kick")]
        [Tooltip("Metres at which the bot stops to kick a gnome it is chasing (before photographing it).")]
        [SerializeField, Min(0f)] private float _kickRange = 1.4f;
        [Tooltip("Seconds from the start of the kick to the impact (matches the Patada animation's contact).")]
        [SerializeField, Min(0f)] private float _kickWindup = 0.35f;
        [Tooltip("Seconds before the bot can kick again.")]
        [SerializeField, Min(0f)] private float _kickCooldown = 3f;
        [Tooltip("Horizontal speed given to a kicked gnome (m/s).")]
        [SerializeField, Min(0f)] private float _kickSpeed = 9f;
        [Tooltip("Upward speed given to a kicked gnome (m/s).")]
        [SerializeField, Min(0f)] private float _kickLift = 5f;

        [Header("Animation (V2)")]
        [Tooltip("The V2 animation driver: a held item rides between its hands (both for the engine, the right one otherwise).")]
        [SerializeField] private CampistaV2Animator _v2;

        [Header("Traps (suspicion per site)")]
        [Tooltip("Chance that the bot spots an armed trap the first time it comes near its site.")]
        [SerializeField, Range(0f, 1f)] private float _spotChance = 0.5f;
        [Tooltip("How near a trap's site the bot has to come to get its one look at it (m).")]
        [SerializeField, Min(0.5f)] private float _suspectRadius = 4f;
        [Tooltip("He can spot the honey poured on the engine and wipe it off (the jar then goes back to his side table). Off (Bryan, " +
                 "2026-12-17): the honey on the engine always blows when he comes back to repair it; the cone keeps its spot chance.")]
        [SerializeField] private bool _spotsHoneyOnEngine;

        [Header("Brain")]
        [SerializeField] private BotPerception.Settings _perception = new();
        [SerializeField] private BotBrain.Settings _brainSettings = new();
        [Tooltip("What blocks the bot's sight.")]
        [SerializeField] private LayerMask _sightMask;

        [Header("Sounds")]
        [SerializeField] private SoundCue _shutterSfx;
        [SerializeField] private SoundCue _noticeSfx;

        [Networked] private BotGoal NetGoal { get; set; }
        [Networked] private SuspicionLevel NetSuspicion { get; set; }
        [Networked] private byte NetFlashSeq { get; set; }
        [Networked] private float NetMovement { get; set; }
        [Networked] private NetworkBool NetAirborne { get; set; }
        // Presentation of the bot's actions (grab, put down, repair, start, kick, brake): the action and a sequence that changes on
        // each one, so every peer plays it once (rule 6). Ninguna with a new sequence ends a looping action.
        [Networked] private CampistaAccion NetAction { get; set; }
        [Networked] private byte NetActionSeq { get; set; }
        [Networked] private CampistaCarga NetCarry { get; set; }

        /// <summary>Presentation: shutter sequence (changes on every flash), for the photo animation. 0 before Spawned.</summary>
        public byte FlashSeq => _isSpawned ? NetFlashSeq : (byte)0;

        /// <summary>Presentation: the replicated goal (Carry = a gnome in his arms on the way to the cage). Cook before Spawned.</summary>
        public BotGoal Goal => _isSpawned ? NetGoal : BotGoal.Cook;

        /// <summary>Presentation: true before Spawned and after Despawned, so readers can tell the replicated values are not there yet.</summary>
        public bool IsPresentable => _isSpawned;

        /// <summary>Presentation: the last action and its sequence (changes on every action). Ninguna/0 before Spawned.</summary>
        public CampistaAccion Action => _isSpawned ? NetAction : CampistaAccion.Ninguna;
        public byte ActionSeq => _isSpawned ? NetActionSeq : (byte)0;

        /// <summary>Presentation: what the bot carries (the engine or a gnome is heavy). Nada before Spawned.</summary>
        public CampistaCarga Carry => _isSpawned ? NetCarry : CampistaCarga.Nada;

        private readonly List<Vector3> _ornaments = new(64);
        private readonly List<Carryable> _wood = new(8);
        private readonly Vector3[] _corners = new Vector3[32];

        private NavMeshPath _path;
        private NetworkTransform _network;
        private BotPerception _senses;
        private BotBrain _brain;
        private FireplaceManager _fire;
        private FireplaceGrill _grill;
        private GnomeCage _cage;
        private CarRepair _repair;
        private Carryable _held;
        private GnomeCapture _ignoredGnome;
        private BotPerception.Contact _target;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private Vector3 _destination;
        // The current route ends short of the destination (partial, or none at all): past its end he walks straight on.
        private bool _routePartial;
        private Vector3 _investigatePoint;
        private Vector3 _knockback;
        private bool _hasInvestigatePoint;
        private bool _isSpawned;
        private bool _movingNow;
        private int _cornerCount;
        private int _cornerIndex;
        private float _verticalSpeed;
        // Authority only: airborne since leaving the ground (going up, or a fall past _fallAirborneSpeed) until landing.
        private bool _airborneLatch;
        private float _nextDecide;
        private float _nextPath;
        private float _stepStarted;
        private float _flashReady;
        private float _raiseStarted = -1f;
        private float _stunUntil;
        private float _recoveryUntil;
        private float _chaseBlockedUntil;
        private float _kickReady;
        private float _grabReady;
        private float _kickAt = -1f;
        private Kickable _kickTarget;
        private BotGoal _lastGoal;
        private byte _shownFlash;
        private BotGoal _shownGoal;
        private SuspicionLevel _shownSuspicion;
        private float _flashFade;
        private bool _feedbackReady;

        /// <summary>Master only: set by bombs, so the bot's stumble stays with its owner.</summary>
        public bool IsMaster => _isSpawned && HasStateAuthority;

        public override void Spawned()
        {
            _isSpawned = true;
            Instance = this;
            _hasCadenceParameter = false;
            _hasVerticalSpeedParameter = false;
            _hasPresentedY = false;
            _presentedVerticalSpeed = 0f;
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                foreach (var parameter in _animator.parameters)
                {
                    _hasCadenceParameter |= parameter.nameHash == LocomotionCadence.SpeedParameter;
                    _hasVerticalSpeedParameter |= parameter.nameHash == VerticalSpeedParameter;
                }
            }
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            _path = new NavMeshPath();
            _network = GetComponent<NetworkTransform>();
            _placeWood = TryPlaceWood;
            _light = TryLight;
            _grillSausage = TryGrill;
            _fire = FindAnyObjectByType<FireplaceManager>();
            _grill = _fire != null ? _fire.GetComponentInChildren<FireplaceGrill>() : null;
            _cage = FindAnyObjectByType<GnomeCage>();
            _repair = FindAnyObjectByType<CarRepair>();
            foreach (var wood in FindObjectsByType<FireplaceWood>(FindObjectsSortMode.None))
                _wood.Add(wood.GetComponent<Carryable>());

            SpawnedRage();
            RebuildBrain();
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _isSpawned = false;
            if (Instance == this)
                Instance = null;
        }

        public void StateAuthorityChanged()
        {
            if (!HasStateAuthority)
                return;
            RebuildBrain();
            AdoptHoneyState();
            AdoptEngineWork();
        }

        private void RebuildBrain()
        {
            _senses = new BotPerception(_perception, transform, _eye, _sightMask);
            _brain = new BotBrain(_brainSettings);
            _ornaments.Clear();
            foreach (var decoy in FindObjectsByType<GardenGnomeDecoy>(FindObjectsSortMode.None))
                _ornaments.Add(decoy.transform.position);

            _senses.Remember(_ornaments);
            _held = null;
            _target = null;
            if (HasStateAuthority)
                RestoreRage();
        }

        /// <summary>Authority only: back to the start with empty hands.</summary>
        public void ResetForMatch()
        {
            _held = null;
            _brain.Reset();
            _senses.Remember(_ornaments);
            _target = null;
            _hasInvestigatePoint = false;
            _alertUntil = 0f;
            CancelThrowPatrol();
            ResetEscapeWindow();
            _honeyRushing = false;
            ResetHoneyReclaim();
            _stunUntil = 0f;
            _recoveryUntil = 0f;
            _chaseBlockedUntil = 0f;
            _kickAt = -1f;
            _kickTarget = null;
            _knockback = Vector3.zero;
            ResetRage();
            ResetRoutine();
            _controller.enabled = false;
            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            if (_network != null)
                _network.Teleport(_spawnPosition, _spawnRotation);
            _controller.enabled = true;
        }

        /// <summary>Master only: an explosive statue throws the bot in the air, and everything it held goes flying.</summary>
        public void Blast(Vector3 velocity, float stunSeconds)
        {
            if (!IsMaster)
                return;

            DropHeld();
            _knockback = new Vector3(velocity.x, 0f, velocity.z);
            _verticalSpeed = velocity.y;
            _stunUntil = Time.time + stunSeconds;
            _raiseStarted = -1f;
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority)
                return;

            var match = MatchManager.Instance;
            _seatedNow = false;
            _workingNow = false;
            UpdateCarriedCollision();
            // The tutorial of the mushroom house holds the camper until the gnomes are out (MatchManager.Tutorial), and his routine
            // starts only when the gnomes open the burrow's door (P opens it in a development build).
            if (match == null || !CanWork(match))
            {
                if (match != null)
                    KeepFireLit(match);
                Stop();
                Move(Runner.DeltaTime);
                NetSuspicion = SuspicionLevel.Unaware;
                NetSeated = false;
                StopHoneyWatchClock();
                PublishEngineWork();
                return;
            }

            var statues = GnomeStatues.All;
            for (var i = 0; i < statues.Count; i++)
                statues[i].CheckBot(this);

            var dt = Runner.DeltaTime;
            WatchHoneyStage();
            // A tantrum (a stage edge of the rage) or a disaster's reaction: he stands there, then goes on. Not on his way to the
            // honeyed engine (CampistaBot.HoneyRush): the rage still counts, but nothing holds him back.
            if (TickRage(dt) && !RushIgnoresStops)
            {
                // After the honey in his face he runs from the bees (CampistaBot.BeeFlee); otherwise he stands there.
                var fleeing = TickBeeFlee();
                if (!fleeing)
                    Stop();
                // Startled by a thrown item: he turns to where it came from before going there.
                if (Alerted && !fleeing)
                    Face(_investigatePoint);
                UpdateKick();
                Move(dt);
                Publish();
                return;
            }

            // The honey on the engine: he drops everything and goes straight to repair it, so it blows (CampistaBot.HoneyRush).
            if (TickHoneyRush())
            {
                UpdateKick();
                Move(dt);
                Publish();
                return;
            }

            if (Time.time >= _nextDecide)
            {
                _nextDecide = Time.time + DecideSeconds;
                _senses.Tick(DecideSeconds);
                _brain.Decide(Situation(match), Time.time, DecideSeconds);
                if (_brain.Goal != _lastGoal)
                {
                    // A gnome in sight: he slams the brakes before running after it.
                    if (_brain.Goal == BotGoal.Chase)
                        Animate(CampistaAccion.Frenar);
                    _lastGoal = _brain.Goal;
                    _stepStarted = Time.time;
                    _raiseStarted = -1f;
                    CancelPerform();
                }
            }

            // His stolen honey, only if he walks right by it and sees it (CampistaBot.HoneySpot).
            if (!Unstick() && !TickHoneyReclaim())
                Act();
            UpdateKick();
            Move(dt);
            Publish();
        }

        private BotSituation Situation(MatchManager match)
        {
            var sausage = Sausage.All.Count > 0 ? Sausage.All[0] : null;
            var cooked = sausage != null && sausage.State == Sausage.CookState.Cooked && !sausage.Eaten;
            var confirmed = _senses.Best(SuspicionLevel.Confirmed);
            var chased = confirmed ?? _target;
            var needed = TravesuraLayout.Current != null ? TravesuraLayout.Current.Needed : 1;
            return new BotSituation
            {
                SausageReady = cooked,
                CarryingGnome = _carrier.IsCarrying,
                Stunned = Time.time < _stunUntil,
                ChaseCertainty = confirmed != null ? 1f : _target != null && _target.Level == SuspicionLevel.Searching ? 0.4f : 0f,
                CageFree = _cage != null && _cage.Occupant == null,
                InvestigateInterest = InvestigateInterest(),
                ListProgress = _repair != null ? _repair.Progress01 : (float)match.TravesurasDone / needed,
                CookProgress = _repair != null ? _repair.Progress01 : CookProgress(sausage),
                InRecovery = Time.time < _recoveryUntil,
                ChaseOnCooldown = Time.time < _chaseBlockedUntil,
                ChaseDistance = chased != null ? Vector3.Distance(chased.LastSeen, transform.position) : float.MaxValue,
                GnomeAtWork = chased != null && NearWork(chased.LastSeen),
                HoldingHeavy = _held != null && _repair != null && _held == _repair.EngineItem,
                Alerted = Alerted,
            };
        }

        // A gnome right by the engine or the exhaust is probably setting a trap; one by his honey during its act (on his table, or
        // in a gnome's hands) is stealing it.
        private bool NearWork(Vector3 point)
        {
            if (_repair == null || !_repair.IsReady)
                return false;

            var radius = _suspectRadius;
            var engine = _repair.EngineItem;
            if (engine != null && (engine.transform.position - point).sqrMagnitude <= radius * radius
                || _repair.Exhaust != null && (_repair.Exhaust.Position - point).sqrMagnitude <= radius * radius)
                return true;

            return NearHoney(point);
        }

        private float CookProgress(Sausage sausage)
        {
            if (_fire == null)
                return 0f;

            var wood = _fire.RequiredWood > 0 ? (float)_fire.WoodCount / _fire.RequiredWood : 1f;
            var progress = wood * 0.5f + (_fire.IsLit ? 0.2f : 0f);
            return sausage != null && sausage.Carryable.IsPinned ? progress + 0.3f : progress;
        }

        // Curiosity: a gnome half seen, a loud noise nearby or an ornament that was not there this morning.
        private float InvestigateInterest()
        {
            // Hit by something thrown: he keeps going to where it came from (even while he still stands, startled).
            if (Alerted)
                return 1f;

            var suspect = _senses.Best(SuspicionLevel.Curious);
            if (suspect != null)
            {
                SetInvestigatePoint(suspect.LastSeen);
                return suspect.Level == SuspicionLevel.Suspicious ? 0.9f : 0.75f;
            }

            if (_senses.TryFindNewStatue(out var statue))
            {
                SetInvestigatePoint(statue);
                return 0.7f;
            }

            var heard = Time.time - BotEars.Time < _noiseMemory
                        && (BotEars.Position - transform.position).sqrMagnitude <= BotEars.Radius * BotEars.Radius;
            if (heard)
            {
                SetInvestigatePoint(BotEars.Position);
                return 0.8f;
            }

            if (_hasInvestigatePoint && !_movingNow)
                _hasInvestigatePoint = false;

            return _hasInvestigatePoint ? 0.5f : 0f;
        }

        private void SetInvestigatePoint(Vector3 point)
        {
            if (!_hasInvestigatePoint || (point - _investigatePoint).sqrMagnitude > 4f)
                _stepStarted = Time.time;

            _investigatePoint = point;
            _hasInvestigatePoint = true;
        }

        private void Act()
        {
            switch (_brain.Goal)
            {
                case BotGoal.Cook:
                    if (_repair == null)
                        DoCook();
                    else if (!DoFireErrand())
                        DoRepair();
                    break;
                case BotGoal.Eat: DoEat(); break;
                case BotGoal.Investigate: DoInvestigate(); break;
                case BotGoal.Chase: DoChase(); break;
                case BotGoal.Carry: DoCarry(); break;
                default: Stop(); break;
            }
        }

        // ---- Cooking: an ordered recipe, looked up fresh so a prank just sends the bot back a step ----

        private void DoCook()
        {
            if (_fire == null)
                return;

            if (ClearBurntSausage())
                return;

            // A prank can change the step while something is in hand: what does not fit is put down.
            if (!_fire.HasEnoughWood)
            {
                KeepOnly<FireplaceWood>();
                Fetch(NearestWood(), _placeWood);
            }
            else if (!_fire.IsLit)
            {
                KeepOnly<Matches>();
                Fetch(FindMatches(), _light);
            }
            else
            {
                KeepOnly<Sausage>();
                Fetch(NextSausage(), _grillSausage);
            }
        }

        private void KeepOnly<T>()
        {
            if (_held != null && !_held.TryGetComponent<T>(out _))
                DropHeld();
        }

        // A burnt sausage is useless: the bot throws it off the grill and the game gives a new one.
        private bool ClearBurntSausage()
        {
            if (Sausage.All.Count == 0 || _grill == null)
                return false;

            var sausage = Sausage.All[0];
            if (sausage.State != Sausage.CookState.Burnt || !sausage.Carryable.IsPinnedTo(_grill))
                return false;

            DropHeld();
            GoTo(sausage.transform.position, _walkSpeed);
            if (Near(sausage.transform.position, _reach) && Perform())
                sausage.Carryable.BotRelease(transform.position + transform.forward * 0.8f, Quaternion.identity);

            return true;
        }

        private delegate bool UseHeld(Carryable item);

        private UseHeld _placeWood;
        private UseHeld _light;
        private UseHeld _grillSausage;
        private Carryable _fetchTarget;
        private Carryable _skipped;
        private float _fetchSince;
        private float _skipUntil;

        // Every use takes a moment, standing still: the time the gnomes have to act.
        private bool Perform() => Perform(_useSeconds);

        private bool Perform(float seconds, CampistaAccion action = CampistaAccion.Ninguna)
        {
            Stop();
            if (_performUntil < 0f)
            {
                _performUntil = Time.time + seconds;
                Animate(action);
            }

            if (Time.time < _performUntil)
                return false;

            _performUntil = -1f;
            return true;
        }

        private void Fetch(Carryable wanted, UseHeld use)
        {
            if (_held != null)
            {
                GoTo(_fire.transform.position, _walkSpeed);
                if (Near(_fire.transform.position, _reach * 1.6f) && Perform() && use(_held))
                    ReleaseHeld();

                return;
            }

            if (wanted == null)
            {
                Stop();
                return;
            }

            if (wanted != _fetchTarget)
            {
                _fetchTarget = wanted;
                _fetchSince = Time.time;
            }

            // Out of reach, perhaps on a roof: it tries something else for a while.
            if (Time.time - _fetchSince > _stepTimeout)
            {
                _skipped = wanted;
                _skipUntil = Time.time + _stepTimeout;
                _fetchTarget = null;
                Stop();
                return;
            }

            GoTo(wanted.transform.position, _walkSpeed);
            if (Near(wanted.transform.position, _reach) && Perform())
            {
                wanted.BotHold(_hand);
                _held = wanted;
            }
        }

        private bool TryPlaceWood(Carryable item) => _fire.BotPlaceLog(item);

        private bool TryLight(Carryable item)
        {
            _fire.BotLight();
            item.BotRelease(transform.position + transform.forward * 0.6f, Quaternion.identity);
            _held = null;
            return false;
        }

        private bool TryGrill(Carryable item) => _grill != null && _grill.BotPlace(item);

        private void ReleaseHeld() => _held = null;

        private void DropHeld()
        {
            if (_held != null)
                _held.BotRelease(transform.position + transform.forward * 0.5f, Quaternion.identity);

            _held = null;
        }

        private Carryable NearestWood()
        {
            Carryable best = null;
            var bestDistance = float.MaxValue;
            foreach (var item in _wood)
            {
                if (item == null || item.IsPinned || item.IsHeld || item.Inert || (item == _skipped && Time.time < _skipUntil))
                    continue;

                var distance = (item.transform.position - transform.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = item;
                }
            }

            return best;
        }

        private static Carryable FindMatches() => Matches.All.Count > 0 ? Matches.All[0].GetComponent<Carryable>() : null;

        private static Carryable NextSausage()
        {
            if (Sausage.All.Count == 0)
                return null;

            var sausage = Sausage.All[0];
            return sausage.Eaten || sausage.State != Sausage.CookState.Raw || sausage.Carryable.IsPinned ? null : sausage.Carryable;
        }

        // ---- Repairing the car (Docs/campista-bot-secuencia.md): the same rules and holds as a player, read fresh every decision ----

        private void DoRepair()
        {
            var step = _repair.Step;
            if (step == RepairStep.Gone)
            {
                Stop();
                return;
            }

            // Without trousers he is slower: he gets them back first, unless a gnome runs off with them.
            var pants = _repair.PantsItem;
            if (_repair.NoPants && pants != null && (_held == pants || !pants.IsHeld))
            {
                SetWorkBranch(WorkPants);
                if (_held == pants)
                {
                    _repair.BotRecoverPants(pants);
                    _held = null;
                }
                else
                {
                    KeepOnly(pants);
                    Take(pants);
                }

                return;
            }

            // What a trap broke comes first: the car cannot start with it.
            if (_repair.IsClogged)
            {
                SetWorkBranch(WorkClog);
                UseSpotEmptyHanded(_repair.Exhaust);
                return;
            }

            // A trap it noticed (one look per trap, see SuspectedTrapSpot) is removed before it blows.
            var suspect = SuspectedTrapSpot();
            if (suspect != null)
            {
                SetWorkBranch(WorkSuspect);
                UseSpot(suspect);
                return;
            }

            // Every step starts with a short stop where he faces what he goes for and says it (CampistaBot.Routine).
            // The honey break first, from the start of the act (Bryan, 2026-12-17: the honey before the engine; it sets its own piece
            // of work), then the step itself.
            if (step > RepairStep.Repair)
                StopGuardingHoney();
            if (step <= RepairStep.Repair && HoneyBreak())
                return;
            SetWorkBranch(WorkStep + (int)step);
            var engine = _repair.EngineItem;
            switch (step)
            {
                case RepairStep.TakeEngine:
                    // The engine out of the car, to the bench.
                    if (engine != null && !Anticipate(CampistaLinea.Motor, engine.transform.position))
                        Deliver(engine, _repair.Bench);
                    return;

                case RepairStep.Repair:
                    // His honey break first (out of the caravan, onto his side table, and he sits by it until the gnomes lure him away
                    // and steal it, or he eats it); then the oil (far away) and the tools (somewhere he has to search), to the bench;
                    // then the repair, empty-handed.
                    if (!_repair.OilOnBench)
                    {
                        var oil = _repair.OilItem;
                        if (oil != null && !Anticipate(CampistaLinea.Aceite, oil.transform.position))
                            Deliver(oil, _repair.Bench);
                    }
                    else if (!_repair.ToolsOnBench)
                    {
                        var tools = _repair.ToolsItem;
                        if (tools != null && (_held == tools || FindTools()))
                            Deliver(tools, _repair.Bench);
                    }
                    else if (!Anticipate(CampistaLinea.Reparar, _repair.Bench.Position))
                        UseSpotEmptyHanded(_repair.Bench);
                    return;

                case RepairStep.MountEngine:
                    // The repaired engine back to the car.
                    if (engine != null && !Anticipate(CampistaLinea.AlCarro, _repair.Hood.Position))
                        Deliver(engine, _repair.Hood);
                    return;

                default: // Start
                    if (!Anticipate(CampistaLinea.Arrancar, _repair.Door.Position))
                        UseSpotEmptyHanded(_repair.Door);
                    return;
            }
        }

        // ---- Unstick ----

        private readonly StuckWatch _stuck = new();
        private float _detourUntil;
        private Vector3 _detourPoint;
        private Vector3 _stuckDestination;
        private Carryable _stuckHeld;

        // Any goal: true while he steps aside after walking without moving (furniture, an item in the way, the edge of a prop). The goal
        // waits; then the route is asked for again from the new spot. Stuck twice on the way to an item, Take reaches further.
        private bool Unstick()
        {
            if (_detourUntil > 0f)
            {
                if (Time.time < _detourUntil && !Near(_detourPoint, 0.4f))
                {
                    GoTo(_detourPoint, WorkSpeed);
                    return true;
                }

                _detourUntil = 0f;
                _nextPath = 0f;
            }

            // Somewhere else to go, or something else in hand, is a new attempt.
            if ((_destination - _stuckDestination).sqrMagnitude > 2.25f || _held != _stuckHeld)
            {
                _stuckDestination = _destination;
                _stuckHeld = _held;
                _stuck.Reset();
            }

            var position = transform.position;
            var walking = _movingNow && _performUntil < 0f && Time.time >= _stunUntil && !_airborneLatch && !Resting;
            // Sliding along a bench or a car is not progress: he must cover a share of what his speed would carry him.
            var minMove = Mathf.Max(0.15f, _stuckProgress * _currentSpeed * 0.5f);
            if (!_stuck.Sample(Time.time, position.x, position.z, walking, 0.5f, minMove, _stuckSeconds))
                return false;

            // Stuck: a short walk to a free point beside him, on the ground rather than on top of a prop.
            var side = Random.insideUnitCircle.normalized * _detourRadius;
            var probe = position + new Vector3(side.x, -0.5f, side.y);
            if (!NavMesh.SamplePosition(probe, out var hit, _detourRadius, NavMesh.AllAreas))
                return false;

            var keep = _destination;
            _detourPoint = hit.position;
            _detourUntil = Time.time + _detourSeconds;
            _nextPath = 0f;
            GoTo(_detourPoint, WorkSpeed);
            // The goal's destination stays the one to compare with once the detour ends.
            _stuckDestination = keep;
            return true;
        }

        // Fetches the item (putting down anything else) and leaves it on the spot.
        private void Deliver(Carryable item, RepairSpot spot)
        {
            if (item == null)
            {
                Stop();
                return;
            }

            if (_held == item)
                UseSpot(spot);
            else
            {
                KeepOnly(item);
                Take(item);
            }
        }

        // Suspicion per site (Docs/diseno-partida.md §12): when the bot comes near a site with an armed trap it gets one look at it,
        // and spots it with this chance. A trap it missed stays missed until it is planted again (it blows or is re-armed).
        private byte _lookedAt;
        private byte _spotted;

        private RepairSpot SuspectedTrapSpot()
        {
            for (var i = 0; i < 2; i++)
            {
                var trap = (TrapKind)i;
                var bit = (byte)(1 << i);
                if (!_repair.IsArmed(trap) || trap == TrapKind.Honey && !_spotsHoneyOnEngine)
                {
                    _lookedAt = (byte)(_lookedAt & ~bit);
                    _spotted = (byte)(_spotted & ~bit);
                    continue;
                }

                var spot = trap == TrapKind.Honey ? _repair.EngineSpot : _repair.Exhaust;
                if (spot == null)
                    continue;

                if ((_lookedAt & bit) == 0 && Near(spot.Position, _suspectRadius))
                {
                    _lookedAt |= bit;
                    if (Random.value < _spotChance)
                        _spotted |= bit;
                }

                if ((_spotted & bit) != 0)
                    return spot;
            }

            return null;
        }

        // Whether it noticed the armed trap on this spot (SuspectedTrapSpot): the honey on the engine, the cone in the exhaust.
        private bool SpottedTrapOn(RepairSpot spot)
        {
            if (spot == null)
                return false;
            if ((_spotted & 1) != 0 && _repair.IsArmed(TrapKind.Honey) && spot == _repair.EngineSpot)
                return true;
            return (_spotted & 2) != 0 && _repair.IsArmed(TrapKind.Cone) && spot == _repair.Exhaust;
        }

        // Puts down anything that is not the wanted item.
        private void KeepOnly(Carryable wanted)
        {
            if (_held != null && _held != wanted)
                DropHeld();
        }

        private bool IsHeavy(Carryable item) => item != null && _repair != null && item == _repair.EngineItem;

        // An item of the repair (engine, oil, tools, trousers, his own honey): nothing else makes him put it down on the way.
        private bool IsRepairItem(Carryable item) =>
            item != null && _repair != null
                         && (item == _repair.EngineItem || item == _repair.OilItem || item == _repair.ToolsItem || item == _repair.PantsItem
                             || item == _repair.GetIngredient(TrapKind.Honey));

        // Walking speed with what it carries: the engine slows it down.
        private float WorkSpeed => IsHeavy(_held) ? _carrySpeed : _walkSpeed;

        private void Take(Carryable item)
        {
            if (item == null)
            {
                Stop();
                return;
            }

            // A gnome runs off with it: after the thief (seeing it turns this into a chase).
            if (item.IsHeld)
            {
                if (item.IsHeldByGnomes)
                    GoTo(item.transform.position, _runSpeed);
                else
                    Stop();
                return;
            }

            // A little slack over the hand's reach: the route may stop short behind another item (the oil next to the tools). Stuck twice on
            // the way, it reaches further rather than walk into the furniture forever.
            GoTo(item.transform.position, _walkSpeed);
            var reach = _reach + _takeSlack + (_stuck.Strikes >= 2 ? _stuckReachBonus : 0f);
            if (Near(item.transform.position, reach)
                && Perform(_useSeconds, IsHeavy(item) ? CampistaAccion.AgarrarPesado : CampistaAccion.Agarrar))
            {
                item.BotHold(_hand);
                _held = item;
            }
        }

        private void UseSpotEmptyHanded(RepairSpot spot)
        {
            if (_held != null)
            {
                DropHeld();
                return;
            }

            UseSpot(spot);
        }

        // Walks to the spot and holds "E" as long as a player would, then asks the car (the same rule as a player).
        private void UseSpot(RepairSpot spot)
        {
            if (spot == null)
                return;

            // He walks to the spot's ground point (the spot may be up on the car). While he holds, he stands still: walking on
            // would move him in and out of reach and restart the hold forever.
            var position = spot.Position;
            var stand = spot.StandPosition;
            var holding = _performUntil >= 0f || NetEngineWork;
            if (!holding)
            {
                GoTo(stand, WorkSpeed);
                // He starts once he stands there, or once he stops getting closer (the car's body is wider than its hole in the
                // NavMesh), not at the first edge of the reach.
                if (_movingNow && !Near(stand, _standArrive) && Approaching(stand))
                    return;
            }

            // A trap it did not notice stays: it does the step anyway and the trap can blow.
            var sees = SpottedTrapOn(spot);
            if (!_repair.BotCanAct(transform.position, _held, spot, sees))
            {
                CancelPerform();
                if (holding)
                    GoTo(stand, WorkSpeed);
                return;
            }

            Stop();
            Face(position);
            // Act 1 after the honey break: up to five minutes of work at the engine (CampistaBot.EngineWork), not a short hold.
            if (LongEngineWork(spot, sees))
            {
                WorkOnEngine(spot, sees);
                return;
            }
            if (!Perform(_repair.BotHoldTime(spot, _held, sees), ActionAt(spot)))
                return;

            // A looping action (the repair, cleaning a trap) ends with the hold.
            if (NetAction is CampistaAccion.EcharAceite or CampistaAccion.Reparar)
                Animate(CampistaAccion.Ninguna);

            // Whatever it carried now rests on the bench or in the car; removing a trap keeps it in hand.
            if (_repair.BotAct(transform.position, _held, spot, sees) && _held != null && !_held.Inert)
                _held = null;
        }

        // The animation of what the bot does on a spot: put an item down, repair (oil, then the tools), start the car.
        private CampistaAccion ActionAt(RepairSpot spot)
        {
            // The honeyed engine (CampistaBot.HoneyRush): he grabs it and it blows in his face.
            if (_honeyRushing && spot == _repair.Bench && _held == null)
                return CampistaAccion.AgarrarPesado;
            if (spot.Kind == RepairSpotKind.Door && _held == null && !_repair.IsClogged)
                return CampistaAccion.Arrancar;
            if (_held != null)
                return IsHeavy(_held) ? CampistaAccion.DejarPesado : CampistaAccion.Dejar;
            return spot.Kind == RepairSpotKind.Exhaust ? CampistaAccion.Reparar : CampistaAccion.EcharAceite;
        }

        private void Face(Vector3 point)
        {
            var to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), _turnSpeed * Runner.DeltaTime);
        }

        // Authority: replicates an action for the animation (rule 6: every peer plays it from the sequence).
        private void Animate(CampistaAccion action)
        {
            if (action == CampistaAccion.Ninguna && NetAction == CampistaAccion.Ninguna)
                return;

            NetAction = action;
            NetActionSeq = (byte)(NetActionSeq + 1);
        }

        // Which piece of work he is on (the fire errand, the trousers, the honey break by stage, a step...): a hold started by one never
        // finishes for another (the fire would light the instant he got there with the eat's timer, or the eat end at once).
        // WorkHoney + stage takes 10..19: HoneyStage must stay under 10 values.
        private const int WorkFire = 1, WorkPants = 2, WorkClog = 3, WorkSuspect = 4, WorkHoney = 10, WorkStep = 20;
        private int _workBranch;

        private void SetWorkBranch(int branch)
        {
            if (branch == _workBranch)
                return;
            _workBranch = branch;
            CancelPerform();
        }

        // A hold interrupted (the goal changed, the spot is no longer usable): the timer restarts and a looping action stops.
        private void CancelPerform()
        {
            _performUntil = -1f;
            if (NetAction is CampistaAccion.EcharAceite or CampistaAccion.Reparar)
                Animate(CampistaAccion.Ninguna);
        }

        private void DoEat()
        {
            if (Sausage.All.Count == 0)
                return;

            var sausage = Sausage.All[0];
            GoTo(sausage.transform.position, _runSpeed);
            if (Near(sausage.transform.position, _reach))
                sausage.BotEat();
        }

        // ---- Curiosity ----

        private void DoInvestigate()
        {
            if (!_hasInvestigatePoint)
            {
                Stop();
                return;
            }

            GoTo(_investigatePoint, _walkSpeed);
            if (Near(_investigatePoint, _reach * 1.3f) || Time.time - _stepStarted > _stepTimeout)
            {
                _senses.MarkChecked(_investigatePoint);
                // Hit by a thrown fruit: he patrols around where it came from before going back (CampistaBot.Patrol).
                if (Alerted && NextPatrolStop())
                    return;

                CancelThrowPatrol();
                _hasInvestigatePoint = false;
                _alertUntil = 0f;
                GardenGnomeDecoy.NotifyKick(transform.position, transform.forward, _reach * 1.5f, 60f);
            }
        }

        // ---- Hunting ----

        private void DoChase()
        {
            var seen = _senses.Best(SuspicionLevel.Confirmed);
            if (seen != null)
                _target = seen;

            if (_target == null || _target.Gnome == null || !_target.Gnome.IsAvailable || _target.Gnome.IsLockedInCage)
            {
                LoseTarget();
                return;
            }

            // It just slipped out of his hands: its escape window, no kick, grab or photo on it (CampistaBot.Escape).
            if (InEscapeWindow(_target.Gnome))
            {
                _target = null;
                _raiseStarted = -1f;
                return;
            }

            DropHeld();
            var gnome = _target.Gnome;
            var position = _target.Visible ? gnome.transform.position : _target.LastSeen;
            GoTo(position, _runSpeed);

            // A chase that goes nowhere ends: the dinner matters more.
            if (Time.time - _stepStarted > _chaseGiveUpSeconds * RagePersistence)
            {
                LoseTarget();
                return;
            }

            if (gnome.IsStone)
            {
                _raiseStarted = -1f;
                if (Near(gnome.transform.position, _reach) && gnome.TryGetComponent<GnomeCapture>(out var capture))
                    _carrier.BotPickUp(capture);

                return;
            }

            if (!_target.Visible)
            {
                _raiseStarted = -1f;
                if (Near(_target.LastSeen, _reach) || Time.time - _stepStarted > _stepTimeout)
                    LoseTarget();

                return;
            }

            // In reach: the grab, to the cage. Further: the photo (only one per match), then the kick (see CamperStrike).
            if (_kickAt >= 0f)
            {
                TryKick(gnome);
                return;
            }

            var distance = FlatDistance(gnome.transform.position);
            var grabAllowed = Time.time >= _grabReady && gnome.CanBeGrabbed && _cage != null && _cage.Occupant == null
                              && gnome.TryGetComponent<GnomeCapture>(out _);
            var choice = CamperStrike.Choose(PhotoLeft, !gnome.IsGazeImmune, distance, _flashRange, grabAllowed, _grabRange,
                Time.time >= _kickReady, _kickRange);
            if (choice == StrikeChoice.Grab)
            {
                Grab(gnome);
                return;
            }

            if (choice == StrikeChoice.Photo || _raiseStarted >= 0f)
            {
                AimCamera(gnome);
                return;
            }

            if (choice == StrikeChoice.Kick)
                TryKick(gnome);
        }

        // The grab: he stops, reaches out and asks the gnome's owner (RPC_BotGrab). Once it is held still (stone), the chase picks
        // it up the next tick and the carry takes it to the cage; the gnome mashes Space to break free.
        private void Grab(Petrifiable gnome)
        {
            Stop();
            Face(gnome.transform.position);
            _raiseStarted = -1f;
            _grabReady = Time.time + _grabCooldown;
            Animate(CampistaAccion.Agarrar);
            gnome.RPC_BotGrab();
        }

        private float FlatDistance(Vector3 point)
        {
            var offset = point - transform.position;
            offset.y = 0f;
            return offset.magnitude;
        }

        // The kick: stop, wind up (the Patada animation), and the impact a moment later (UpdateKick). True while it kicks.
        private bool TryKick(Petrifiable gnome)
        {
            if (_kickAt >= 0f)
            {
                Stop();
                Face(gnome.transform.position);
                return true;
            }

            if (Time.time < _kickReady || !Near(gnome.transform.position, _kickRange)
                || !gnome.TryGetComponent<Kickable>(out var kickable) || !kickable.CanBeKicked)
                return false;

            Stop();
            Face(gnome.transform.position);
            Animate(CampistaAccion.Patada);
            _kickTarget = kickable;
            _kickAt = Time.time + _kickWindup;
            _kickReady = Time.time + _kickCooldown;
            _raiseStarted = -1f;
            return true;
        }

        // Authority: the kick lands if the gnome is still in reach (it may have jumped away during the wind-up).
        private void UpdateKick()
        {
            if (_kickAt < 0f || Time.time < _kickAt)
                return;

            _kickAt = -1f;
            var target = _kickTarget;
            _kickTarget = null;
            if (target == null || !Near(target.transform.position, _kickRange * 1.5f))
                return;

            var toTarget = target.transform.position - transform.position;
            toTarget.y = 0f;
            var forward = transform.forward;
            forward.y = 0f;
            var direction = (forward.normalized + toTarget.normalized).normalized;
            var strength = RageKick;
            target.Kick(direction * (_kickSpeed * strength) + Vector3.up * _kickLift, transform.position);
        }

        private void LoseTarget()
        {
            _target = null;
            _raiseStarted = -1f;
            _chaseBlockedUntil = Time.time + _chaseCooldown;
        }

        // The camera is raised first: the gnome hears and sees it coming and can break the line of sight.
        private void AimCamera(Petrifiable gnome)
        {
            var inRange = PhotoLeft && Near(gnome.transform.position, _flashRange) && Time.time >= _flashReady && !gnome.IsGazeImmune;
            if (!inRange)
            {
                _raiseStarted = -1f;
                return;
            }

            if (_raiseStarted < 0f)
                _raiseStarted = Time.time;

            if (Time.time - _raiseStarted < _flashWindup)
                return;

            _raiseStarted = -1f;
            _flashReady = Time.time + _flashCooldown;
            SpendPhoto();

            // Decided at the shot, not at the aim: stepping behind cover in time saves the gnome, and the plate is spent all the same.
            if (!_senses.CanSee(gnome.transform.position + Vector3.up * 0.3f))
            {
                NetFlashSeq = (byte)(NetFlashSeq + 1);
                return;
            }

            NetFlashSeq = (byte)(NetFlashSeq + 1);
            gnome.RPC_BotFreeze();
        }

        private void DoCarry()
        {
            if (_cage == null)
                return;

            GoTo(_cage.transform.position, _gnomeCarrySpeed);
            if (Near(_cage.transform.position, _reach * 2f) && _cage.BotCage(_carrier))
            {
                _recoveryUntil = Time.time + _recoverySeconds;
                _target = null;
            }
        }

        // The gnome rides in front of the bot: its body must not push the bot back.
        private void UpdateCarriedCollision()
        {
            var carried = _carrier.Carried;
            if (carried == _ignoredGnome)
                return;

            // Out of his hands: loose (not in the cage), it gets a moment to run (CampistaBot.Escape).
            if (_ignoredGnome != null && carried == null)
                OnCarryEnded(_ignoredGnome);

            SetIgnored(_ignoredGnome, false);
            SetIgnored(carried, true);
            _ignoredGnome = carried;
        }

        private void SetIgnored(GnomeCapture gnome, bool ignore)
        {
            if (gnome != null && gnome.TryGetComponent<CharacterController>(out var body))
                Physics.IgnoreCollision(_controller, body, ignore);
        }

        // ---- Movement: NavMesh only gives the route; the body walks like any player ----

        private void GoTo(Vector3 destination, float speed)
        {
            _destination = destination;
            _movingNow = !Near(destination, 0.5f);
            _currentSpeed = speed;
            // With no route (after a stop) a new one is asked for at once, except during a hold, which stops him every tick.
            if (Time.time < _nextPath && (_cornerCount > 0 || _performUntil >= 0f))
                return;

            _nextPath = Time.time + RepathSeconds;
            if (TryRoute(transform.position, destination))
                return;

            // No route at all: it walks straight at the target rather than freeze.
            _corners[0] = destination;
            _cornerCount = 1;
            _cornerIndex = 0;
            _routePartial = true;
        }

        // The route is on the gnome's NavMesh (the scene's only one), which keeps the top of every prop he can step onto as an island of
        // its own. From such a top a route is partial; then the route starts from the ground below and around him instead, and he walks
        // off the prop to its first corner. A partial route is still used when nothing better exists: he walks on past its end (Move).
        private bool TryRoute(Vector3 from, Vector3 to)
        {
            if (!NavMesh.SamplePosition(to, out var end, _meshSearchRadius, NavMesh.AllAreas))
                return false;

            // Next to furniture the body stands outside the walkable mesh: the route starts at the nearest walkable point.
            var found = NavMesh.SamplePosition(from, out var start, _meshSearchRadius, NavMesh.AllAreas)
                        && NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, _path)
                        && _path.status != NavMeshPathStatus.PathInvalid;
            if (found && _path.status == NavMeshPathStatus.PathComplete)
                return UsePath(false);

            for (var drop = 1f; drop <= 3f; drop += 1f)
            {
                if (!NavMesh.SamplePosition(from + Vector3.down * drop, out var ground, _meshSearchRadius, NavMesh.AllAreas)
                    || !RouteSteer.AboveGround(from.y, ground.position.y, _propStep))
                    continue;

                if (NavMesh.CalculatePath(ground.position, end.position, NavMesh.AllAreas, _path) && _path.status == NavMeshPathStatus.PathComplete)
                    return UsePath(false);
            }

            // Nothing complete: the partial route found from where he stands (recomputed, the loop above may have replaced it).
            return found && NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, _path) && UsePath(true);
        }

        private bool UsePath(bool partial)
        {
            _cornerCount = _path.GetCornersNonAlloc(_corners);
            _cornerIndex = 0;
            _routePartial = partial;
            return _cornerCount > 0;
        }

        private float _currentSpeed;
        private float _performUntil = -1f;

        private void Stop()
        {
            _movingNow = false;
            _cornerCount = 0;
        }

        private bool Near(Vector3 point, float distance)
        {
            var offset = point - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= distance * distance;
        }

        private void Move(float dt)
        {
            var velocity = Vector3.zero;
            // With the engine in his arms he stops every few metres to catch his breath (CampistaBot.Routine).
            if (Time.time >= _stunUntil && _movingNow && !TickRest(_currentSpeed * RageSpeed * dt))
            {
                while (_cornerIndex < _cornerCount - 1 && Near(_corners[_cornerIndex], 0.3f))
                    _cornerIndex++;

                var atCorner = _cornerCount > 0 && Near(_corners[_cornerIndex], 0.3f);
                var steer = RouteSteer.Choose(_cornerCount, _cornerIndex, atCorner, _routePartial, false);
                var toCorner = steer == SteerTarget.Destination ? _destination - transform.position
                    : steer == SteerTarget.Corner ? _corners[_cornerIndex] - transform.position
                    : Vector3.zero;
                toCorner.y = 0f;
                if (toCorner.sqrMagnitude > 0.01f)
                {
                    var direction = toCorner.normalized;
                    velocity = direction * (_currentSpeed * RageSpeed);
                    var look = Quaternion.LookRotation(direction);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, look, _turnSpeed * dt);
                }
            }

            _verticalSpeed = _controller.isGrounded && _verticalSpeed < 0f ? -1f : _verticalSpeed + Gravity * dt;
            _knockback = Vector3.MoveTowards(_knockback, Vector3.zero, 6f * dt);
            _controller.Move((velocity + _knockback + Vector3.up * _verticalSpeed) * dt);
            // The camper's tree has walk at 0.5 and sprint at 1. Quantized, so a constant speed sends nothing.
            var speed = velocity.magnitude;
            var movement = speed <= _walkSpeed ? 0.5f * speed / _walkSpeed : Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(_walkSpeed, _runSpeed, speed));
            NetMovement = Mathf.Round(movement * 20f) / 20f;
            // Airborne from leaving the ground until landing: thrown up (knockback), or walked off a ledge, once the fall is
            // faster than a step's or a slope's (the threshold only decides whether it starts; it never ends mid-air).
            if (_controller.isGrounded)
            {
                // Landed (off a prop, after a kick): the old route started up there, so a new one is asked for at once.
                if (_airborneLatch)
                    _nextPath = 0f;
                _airborneLatch = false;
            }
            else if (_verticalSpeed > 0f || _verticalSpeed < -_fallAirborneSpeed)
                _airborneLatch = true;
            NetAirborne = _airborneLatch || Time.time < _stunUntil;
        }

        // ---- Presentation: replicated state, shown by everyone ----

        private void Publish()
        {
            NetGoal = _honeyRushing ? BotGoal.Cook : _brain.Goal;
            // He sits only on a tick the honey break sat him down: anything else (a chase, a startle, the rage) stands him up.
            NetSeated = _seatedNow;
            if (!_seatedNow)
                StopHoneyWatchClock();
            PublishEngineWork();
            NetCarry = _carrier.IsCarrying || IsHeavy(_held) ? CampistaCarga.Pesada : _held != null ? CampistaCarga.Ligera : CampistaCarga.Nada;
            var strongest = _senses.Best(SuspicionLevel.Curious);
            NetSuspicion = strongest != null ? strongest.Level : SuspicionLevel.Unaware;
        }

        public override void Render()
        {
            if (!_isSpawned)
                return;

            // Master: a held item rides between the animated hands (the item follows _hand in its own tick; others see its transform).
            if (HasStateAuthority && _v2 != null && _hand != null && NetCarry != CampistaCarga.Nada)
                _hand.position = _v2.HoldPoint(NetCarry);

            if (_animator != null)
            {
                _animator.SetFloat(MovementParameter, NetMovement, 0.1f, Time.deltaTime);
                _cadence.Present(_animator, _hasCadenceParameter, transform.position, _animator.GetFloat(MovementParameter), Time.deltaTime);
                _animator.SetBool(JumpParameter, NetAirborne);
                if (_hasVerticalSpeedParameter)
                    _animator.SetFloat(VerticalSpeedParameter, PresentVerticalSpeed());
            }

            if (_feedbackReady)
            {
                if (NetFlashSeq != _shownFlash)
                {
                    _shutterSfx.PlayAt(transform.position);
                    _flashFade = 1f;
                }

                if (NetSuspicion != _shownSuspicion && NetSuspicion >= SuspicionLevel.Suspicious)
                    _noticeSfx.PlayAt(transform.position);

                var held = LineHeld;
                if (LineChanged() | NetSuspicion != _shownSuspicion || NetGoal != _shownGoal || held != _lineWasHeld)
                    ShowBark();
                _lineWasHeld = held;
            }

            // A late joiner (or the first frame) starts from the line already said: an old bark is not shown again.
            if (!_feedbackReady)
                _shownLineSeq = NetLineSeq;
            _feedbackReady = true;
            _shownFlash = NetFlashSeq;
            _shownGoal = NetGoal;
            _shownSuspicion = NetSuspicion;
            if (_flash != null)
            {
                _flashFade = Mathf.MoveTowards(_flashFade, 0f, Time.deltaTime * 6f);
                _flash.intensity = _flashFade * 8f;
            }

            if (_bark != null)
            {
                var camera = Camera.main;
                if (camera != null)
                    _bark.transform.rotation = camera.transform.rotation;
                // Over his head where he is seen: on the chair while he sits, else where the prefab put it.
                var t = _bark.transform;
                if (_barkLocal == null)
                    _barkLocal = t.localPosition;
                t.localPosition = _barkLocal.Value;
                t.position += PresentedOffset;
            }
        }

        private bool _lineWasHeld;
        private Vector3? _barkLocal;
        private const float SeatedBarkDrop = 0.5f; // Seated, his head is about this much lower.

        /// <summary>
        /// Presentation: how far what floats over his head (the speech bubble, the rage bar) moves from his body: onto the chair and
        /// lower while he sits, nothing otherwise.
        /// </summary>
        public Vector3 PresentedOffset
        {
            get
            {
                // With the V2 model: as far as the model has slid onto the chair (no pop while it slides either way; no sit clip, no
                // slide). Without it: seated or not.
                var blend = _v2 != null ? _v2.SeatBlend : SitsOnChair ? 1f : 0f;
                if (blend <= 0f)
                    return Vector3.zero;
                var seat = _repair != null ? _repair.Seat : null;
                var toSeat = seat != null
                    ? new Vector3(seat.position.x - transform.position.x, 0f, seat.position.z - transform.position.z)
                    : Vector3.zero;
                return (toSeat + Vector3.down * SeatedBarkDrop) * blend;
            }
        }

        private void ShowBark()
        {
            if (_bark == null)
                return;

            _bark.text = LineHeld ? LineText(NetLine) : NetSuspicion switch
            {
                SuspicionLevel.Curious => "?",
                SuspicionLevel.Suspicious => Loc.T("campistabot.quien"),
                SuspicionLevel.Confirmed => Loc.T("campistabot.te_vi"),
                SuspicionLevel.Searching => Loc.T("campistabot.donde"),
                _ => NetGoal switch
                {
                    BotGoal.Carry => Loc.T("campistabot.jaula"),
                    BotGoal.Eat => Loc.T("campistabot.cena"),
                    BotGoal.Recover => Loc.T("campistabot.ay"),
                    BotGoal.Cook => LineText(NetLine),
                    _ => "",
                },
            };
        }

        private static readonly int MovementParameter = Animator.StringToHash("Movement");
        private static readonly int JumpParameter = Animator.StringToHash("IsJump");
        private static readonly int VerticalSpeedParameter = Animator.StringToHash("VerticalSpeed");
        // A presented Y step bigger than this in one frame is a teleport (respawn), not a fall.
        private const float MaxFrameYStep = 1.5f;

        // Render, every peer: the vertical speed from the presented position, smoothed like the player camper's
        // (PlayerMovement). Nothing replicated: proxies and late joiners measure it from the NetworkTransform they show.
        private float PresentVerticalSpeed()
        {
            var y = transform.position.y;
            var dt = Time.deltaTime;
            if (!_hasPresentedY)
            {
                _hasPresentedY = true;
                _presentedY = y;
                return _presentedVerticalSpeed = 0f;
            }

            if (dt <= 0f)
                return _presentedVerticalSpeed;
            var delta = y - _presentedY;
            _presentedY = y;
            if (Mathf.Abs(delta) > MaxFrameYStep)
                return _presentedVerticalSpeed = 0f;
            _presentedVerticalSpeed = Mathf.Lerp(_presentedVerticalSpeed, delta / dt, 1f - Mathf.Exp(-dt / _verticalSpeedSmoothing));
            return _presentedVerticalSpeed;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private bool _showDebug;

        private void Update()
        {
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f6Key.wasPressedThisFrame)
                _showDebug = !_showDebug;
        }

        private void OnGUI()
        {
            if (!_showDebug || !_isSpawned || !HasStateAuthority || _brain == null)
                return;

            var text = $"Bot: {_brain.Goal}  presión {_brain.Pressure:0.00}\n";
            foreach (BotGoal goal in System.Enum.GetValues(typeof(BotGoal)))
                text += $"{goal}: {_brain.ScoreOf(goal):0.00}\n";
            foreach (var contact in _senses.Contacts)
                text += $"{contact.Gnome.name}: {contact.Level} {contact.Suspicion:0.00}\n";

            GUI.Label(new Rect(10f, 200f, 320f, 260f), text);
        }
#endif
    }
}
