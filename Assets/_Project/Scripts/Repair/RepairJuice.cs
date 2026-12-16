using BetterTogether.Audio;
using BetterTogether.Bot;
using BetterTogether.Interaction;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Repair
{
    /// <summary>
    /// The feel of the camper's work on the car, for everyone and derived only from replicated state (rule 6, no RPCs): the engine
    /// lands on the bench or in the car with a thud, dust, sparks and a camera knock for whoever is close; it raises dust at every
    /// heavy step while carried; the repair throws sparks in a rhythm (three knocks and a pause) and ends with a flash; the car
    /// coughs twice before it starts. The repair loop and the cough come from the bot camper's replicated action (a human camper's
    /// hold is local: he gets the landing, the steps and the flash). Late joiner: the first frame only records the state, nothing
    /// replays. New master or a player leaving: nothing is owned here.
    /// </summary>
    [RequireComponent(typeof(CarRepair))]
    public sealed class RepairJuice : MonoBehaviour
    {
        [Header("Particles (world space, emitted on demand)")]
        [Tooltip("Dust: the engine's landing and the heavy steps.")]
        [SerializeField] private ParticleSystem _dust;
        [Tooltip("Sparks: the landing, the repair knocks and its final flash.")]
        [SerializeField] private ParticleSystem _sparks;
        [Tooltip("Smoke puffs of the engine's cough, from the exhaust.")]
        [SerializeField] private ParticleSystem _cough;

        [Header("Sounds")]
        [SerializeField, Tooltip("The engine lands on the bench or in the car.")] private SoundCue _landCue;
        [SerializeField, Tooltip("A knock of the wrench during the repair.")] private SoundCue _knockCue;
        [SerializeField, Tooltip("A heavy step with the engine in the arms.")] private SoundCue _heavyStepCue;
        [SerializeField, Tooltip("The engine coughs before it starts.")] private SoundCue _coughCue;

        [Header("Landing")]
        [Tooltip("Dust particles of a landing.")]
        [SerializeField, Min(0)] private int _landDust = 60;
        [Tooltip("Sparks of a landing.")]
        [SerializeField, Min(0)] private int _landSparks = 40;
        [Tooltip("The local camera knocks if it is closer than this to the landing (m); less the farther it is.")]
        [SerializeField, Min(0f)] private float _knockRadius = 12f;
        [Tooltip("Roll of the camera knock at zero distance (degrees).")]
        [SerializeField, Min(0f)] private float _knockRoll = 3f;
        [Tooltip("FOV kick of the camera knock at zero distance (degrees, negative = zoom in).")]
        [SerializeField] private float _knockFov = -3f;

        [Header("Heavy steps")]
        [Tooltip("Metres between two dusty steps while the engine is carried.")]
        [SerializeField, Min(0.2f)] private float _heavyStepLength = 0.8f;
        [Tooltip("Dust particles per heavy step.")]
        [SerializeField, Min(0)] private int _heavyStepDust = 10;

        [Header("Repair rhythm")]
        [Tooltip("Seconds between two knocks.")]
        [SerializeField, Min(0.05f)] private float _knockInterval = 0.32f;
        [Tooltip("Knocks in a row before a pause.")]
        [SerializeField, Min(1)] private int _knocksPerBar = 3;
        [Tooltip("Pause after a bar of knocks (s).")]
        [SerializeField, Min(0f)] private float _barPause = 0.7f;
        [Tooltip("Sparks per knock.")]
        [SerializeField, Min(0)] private int _knockSparks = 22;
        [Tooltip("Sparks of the flash when the repair is done.")]
        [SerializeField, Min(0)] private int _doneSparks = 120;
        [Tooltip("The bot counts as repairing only this close to the bench (m).")]
        [SerializeField, Min(0.5f)] private float _benchRadius = 4f;

        [Header("Cough before the start")]
        [Tooltip("Seconds into the start hold of each cough.")]
        [SerializeField] private float[] _coughAt = { 0.9f, 2.1f };
        [Tooltip("Smoke particles per cough.")]
        [SerializeField, Min(0)] private int _coughPuff = 45;

        private CarRepair _repair;
        private bool _known;
        private bool _wasOnBench;
        private bool _wasInCar;
        private byte _lastSteps;
        private Vector3 _lastCarried;
        private bool _carrying;
        private float _walked;
        private float _knockClock;
        private int _knockInBar;
        private bool _repairing;
        private bool _starting;
        private float _startSince;
        private int _coughsDone;
        private Camera _camera;
        private CameraPunch _punch;
        private int _groundMask;

        /// <summary>Editor builder hook.</summary>
        public void Configure(ParticleSystem dust, ParticleSystem sparks, ParticleSystem cough, SoundCue land, SoundCue knock, SoundCue heavyStep,
            SoundCue coughCue)
        {
            _dust = dust;
            _sparks = sparks;
            _cough = cough;
            _landCue = land;
            _knockCue = knock;
            _heavyStepCue = heavyStep;
            _coughCue = coughCue;
        }

        private void Awake()
        {
            _repair = GetComponent<CarRepair>();
            _groundMask = LayerMask.GetMask("Environment");
        }

        private void LateUpdate()
        {
            // Rule 2: replicated state only after Spawned.
            if (_repair == null || !_repair.IsReady)
            {
                _known = false;
                return;
            }

            var onBench = _repair.EngineOnBench;
            var inCar = _repair.EngineInCar;
            var steps = _repair.Steps;
            if (!_known)
            {
                _known = true;
                _wasOnBench = onBench;
                _wasInCar = inCar;
                _lastSteps = steps;
                _carrying = false;
                return;
            }

            var engine = _repair.EngineItem;
            if (engine != null && ((onBench && !_wasOnBench) || (inCar && !_wasInCar && _repair.Step != RepairStep.TakeEngine)))
                Land(engine.transform.position);
            _wasOnBench = onBench;
            _wasInCar = inCar;

            if (steps != _lastSteps)
            {
                _lastSteps = steps;
                // The repair is done: a flash of sparks over the engine (the chime is CarRepairView's).
                if (_repair.Step == RepairStep.MountEngine && engine != null)
                    Emit(_sparks, engine.transform.position + Vector3.up * 0.6f, _doneSparks);
            }

            UpdateHeavySteps(engine);
            UpdateBot(engine);
        }

        private void Land(Vector3 at)
        {
            Emit(_dust, at, _landDust);
            Emit(_sparks, at + Vector3.up * 0.3f, _landSparks);
            _landCue.PlayAt(at);
            Knock(at);
        }

        // The local camera knocks, less with the distance (presentation only).
        private void Knock(Vector3 at)
        {
            var camera = Camera.main;
            if (camera == null)
                return;

            if (camera != _camera)
            {
                _camera = camera;
                _punch = camera.GetComponent<CameraPunch>();
            }

            if (_punch == null)
                return;

            var distance = Vector3.Distance(camera.transform.position, at);
            if (distance >= _knockRadius)
                return;

            var strength = 1f - distance / _knockRadius;
            _punch.PunchRoll(_knockRoll * strength, 0.25f);
            _punch.PunchFov(_knockFov * strength, 0.2f);
        }

        // Dust at the carrier's feet every few steps while the engine is carried by anyone.
        private void UpdateHeavySteps(Carryable engine)
        {
            if (engine == null || !engine.IsHeld)
            {
                _carrying = false;
                return;
            }

            var position = engine.transform.position;
            if (!_carrying)
            {
                _carrying = true;
                _lastCarried = position;
                _walked = 0f;
                return;
            }

            var moved = position - _lastCarried;
            moved.y = 0f;
            _lastCarried = position;
            _walked += moved.magnitude;
            if (_walked < _heavyStepLength)
                return;

            _walked = 0f;
            var feet = Physics.Raycast(position, Vector3.down, out var hit, 3f, _groundMask, QueryTriggerInteraction.Ignore) ? hit.point : position;
            Emit(_dust, feet, _heavyStepDust);
            _heavyStepCue.PlayAt(feet);
        }

        // The bot camper's replicated action: the repair's knocks and the cough before the start.
        private void UpdateBot(Carryable engine)
        {
            var bot = CampistaBot.Instance;
            var action = bot != null ? bot.Action : CampistaAccion.Ninguna;
            var step = _repair.Step;

            var repairing = step == RepairStep.Repair && action is CampistaAccion.EcharAceite or CampistaAccion.Reparar && engine != null
                            && _repair.Bench != null && Vector3.Distance(bot.transform.position, _repair.Bench.Position) < _benchRadius;
            if (repairing && !_repairing)
            {
                _knockClock = 0f;
                _knockInBar = 0;
            }

            _repairing = repairing;
            if (repairing)
            {
                _knockClock -= Time.deltaTime;
                if (_knockClock <= 0f)
                {
                    var at = engine.transform.position + Vector3.up * 0.55f;
                    Emit(_sparks, at, _knockSparks);
                    _knockCue.PlayAt(at);
                    _knockInBar++;
                    _knockClock = _knockInterval;
                    if (_knockInBar >= _knocksPerBar)
                    {
                        _knockInBar = 0;
                        _knockClock += _barPause;
                    }
                }
            }

            var starting = step == RepairStep.Start && action == CampistaAccion.Arrancar;
            if (starting && !_starting)
            {
                _startSince = Time.time;
                _coughsDone = 0;
            }

            _starting = starting;
            if (!starting || _coughAt == null || _coughsDone >= _coughAt.Length || Time.time - _startSince < _coughAt[_coughsDone])
                return;

            _coughsDone++;
            var exhaust = _repair.Exhaust != null ? _repair.Exhaust.Position : transform.position;
            Emit(_cough, exhaust, _coughPuff);
            _coughCue.PlayAt(exhaust);
        }

        private static void Emit(ParticleSystem system, Vector3 at, int count)
        {
            if (system == null || count <= 0)
                return;

            var parameters = new ParticleSystem.EmitParams { position = at, applyShapeToPosition = true };
            system.Emit(parameters, count);
        }
    }
}
