using BetterTogether.Audio;
using UnityEngine;

namespace BetterTogether.Repair
{
    /// <summary>
    /// What everyone sees of the repair, derived from <see cref="CarRepair"/>'s replicated state every frame (no RPCs, rule 6):
    /// a chime on each finished step, the trap clues, the oil splash and the exploding exhaust, the black cloud when the car starts
    /// (the pollution gag) and the car driving away at the end. The engine, the oil and the tools are Carryables: they show
    /// themselves. Late joiners take the current state without replaying anything.
    /// </summary>
    public sealed class CarRepairView : MonoBehaviour
    {
        [Header("Car")]
        [Tooltip("The car root that drives away at the end.")]
        [SerializeField] private Transform _car;
        [Tooltip("Where the car is when the departure ends (its root position).")]
        [SerializeField] private Transform _departEnd;

        [Header("Smoke")]
        [Tooltip("Exhaust smoke: a burst when the car starts and a trickle while it runs.")]
        [SerializeField] private ParticleSystem _exhaust;
        [Tooltip("Particles of the start burst (the black cloud).")]
        [SerializeField, Min(0)] private int _startBurst = 220;
        [Tooltip("Idle smoke while the engine runs (particles per second).")]
        [SerializeField, Min(0f)] private float _idleRate = 14f;

        [Header("Sounds")]
        [SerializeField, Tooltip("A step of the repair is done.")] private SoundCue _stepCue;
        [SerializeField, Tooltip("The car starts.")] private SoundCue _startCue;
        [SerializeField, Tooltip("The exhaust explodes.")] private SoundCue _bangCue;
        [SerializeField, Tooltip("The car drives away.")] private SoundCue _departCue;

        [Header("Traps (clues the camper can spot)")]
        [Tooltip("Honey dripping on the engine (child of the engine): on while the honey trap is armed.")]
        [SerializeField] private GameObject _honeyClue;
        [Tooltip("Pine cone sticking out of the exhaust: on while the cone trap is armed or the exhaust is clogged.")]
        [SerializeField] private GameObject _coneClue;
        [Tooltip("Oil splash when the honey trap blows on the bench (towards the camper's face).")]
        [SerializeField] private ParticleSystem _oilSplash;
        [Tooltip("Particles of the exhaust's explosion (soot).")]
        [SerializeField, Min(0)] private int _sootBurst = 320;
        [Tooltip("Seconds the car jumps and shakes when the exhaust explodes.")]
        [SerializeField, Min(0.1f)] private float _blastSeconds = 0.9f;
        [Tooltip("Height of the car's jump when the exhaust explodes (m).")]
        [SerializeField, Min(0f)] private float _blastHop = 0.6f;
        [SerializeField, Tooltip("A trap blows: a Disaster.")] private SoundCue _disasterCue;
        [SerializeField, Tooltip("A gnome honks the horn (a false alarm).")] private SoundCue _hornCue;

        private CarRepair _repair;
        private bool _known;
        private byte _lastBursts;
        private byte _lastSteps;
        private byte _lastHonks;
        private Renderer[] _pantsRenderers;
        private bool _pantsShown = true;
        private float _blastStart = -1f;
        private Vector3 _carStart;
        private Quaternion _carStartRotation;
        private bool _departing;

        /// <summary>Editor builder hook.</summary>
        public void Configure(Transform car, Transform departEnd, ParticleSystem exhaust)
        {
            _car = car;
            _departEnd = departEnd;
            _exhaust = exhaust;
        }

        /// <summary>Editor builder hook.</summary>
        public void ConfigureTraps(GameObject honeyClue, GameObject coneClue, ParticleSystem oilSplash, SoundCue disaster, SoundCue horn)
        {
            _honeyClue = honeyClue;
            _coneClue = coneClue;
            _oilSplash = oilSplash;
            _disasterCue = disaster;
            _hornCue = horn;
        }

        /// <summary>Editor builder hook.</summary>
        public void ConfigureSounds(SoundCue step, SoundCue start, SoundCue bang, SoundCue depart)
        {
            _stepCue = step;
            _startCue = start;
            _bangCue = bang;
            _departCue = depart;
        }

        private void Awake()
        {
            _repair = GetComponent<CarRepair>();
            if (_car != null)
            {
                _carStart = _car.position;
                _carStartRotation = _car.rotation;
            }
        }

        private void LateUpdate()
        {
            // Rule 2: the replicated state is only read after Spawned.
            if (_repair == null || !_repair.IsReady)
                return;

            var step = _repair.Step;
            if (!_known)
            {
                _known = true;
                _lastSteps = _repair.Steps;
                _lastBursts = _repair.Bursts;
                _lastHonks = _repair.Honks;
            }

            var steps = _repair.Steps;
            if (steps != _lastSteps)
            {
                _lastSteps = steps;
                OnStepDone(step);
            }

            var honks = _repair.Honks;
            if (honks != _lastHonks)
            {
                _lastHonks = honks;
                _hornCue.PlayAt(CarPosition);
            }

            var bursts = _repair.Bursts;
            if (bursts != _lastBursts)
            {
                _lastBursts = bursts;
                OnBurst(_repair.LastBurstKind);
            }

            UpdatePants();
            UpdateClues();
            UpdateExhaust(step);
            UpdateCar(step);
        }

        private Vector3 CarPosition => _car != null ? _car.position : transform.position;

        private void OnStepDone(RepairStep now)
        {
            switch (now)
            {
                case RepairStep.Gone:
                    // The pollution gag: the camper's car wakes up in a huge black cloud and drives off.
                    if (_exhaust != null)
                        _exhaust.Emit(_startBurst);
                    _startCue.PlayAt(CarPosition);
                    _departCue.PlayAt(CarPosition);
                    break;
                default:
                    var engine = _repair.EngineItem;
                    _stepCue.PlayAt(engine != null ? engine.transform.position : CarPosition);
                    break;
            }
        }

        // A Disaster: each trap blows its own way. The state change that goes with it (oil lost, clogged exhaust) is already in the
        // replicated state; this is only the show.
        private void OnBurst(TrapKind trap)
        {
            _disasterCue.PlayAt(CarPosition);
            // The prank's mini cinematic (camera on his face, honey and bees for the honey): local, started here on every peer.
            var engineItem = _repair.EngineItem;
            BetterTogether.Cinematics.PrankCinematic.OnPrankBurst(trap, engineItem != null ? engineItem.transform.position : CarPosition);
            switch (trap)
            {
                case TrapKind.Honey:
                    if (_oilSplash != null)
                    {
                        var engine = _repair.EngineItem;
                        if (engine != null)
                            _oilSplash.transform.position = engine.transform.position + Vector3.up * 0.5f;
                        _oilSplash.Emit(120);
                    }

                    break;
                case TrapKind.Cone:
                    // The plugged exhaust explodes: soot everywhere and the car jumps.
                    if (_exhaust != null)
                        _exhaust.Emit(_sootBurst);
                    _bangCue.PlayAt(CarPosition);
                    _blastStart = Time.time;
                    break;
            }
        }

        private void UpdateClues()
        {
            SetActive(_honeyClue, _repair.IsArmed(TrapKind.Honey));
            SetActive(_coneClue, _repair.IsArmed(TrapKind.Cone) || _repair.IsClogged);
        }

        // The trousers exist in the world only while the camper is without them; elsewhere they are hidden and can't be grabbed.
        // Inert is local (not networked), so every peer derives it from the replicated flag.
        private void UpdatePants()
        {
            var pants = _repair.PantsItem;
            if (pants == null)
                return;

            _pantsRenderers ??= pants.GetComponentsInChildren<Renderer>(true);
            var show = _repair.NoPants;
            if (show == _pantsShown)
                return;

            _pantsShown = show;
            pants.Inert = !show;
            for (var i = 0; i < _pantsRenderers.Length; i++)
                _pantsRenderers[i].enabled = show;
        }

        private static void SetActive(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on)
                go.SetActive(on);
        }

        private void UpdateExhaust(RepairStep step)
        {
            if (_exhaust == null)
                return;

            var emission = _exhaust.emission;
            emission.rateOverTime = step == RepairStep.Gone ? _idleRate : 0f;
        }

        private void UpdateCar(RepairStep step)
        {
            if (_car == null)
                return;

            if (step != RepairStep.Gone)
            {
                if (_departing)
                {
                    _departing = false;
                    _car.SetPositionAndRotation(_carStart, _carStartRotation);
                }

                // The exhaust's explosion: a hop with a shake, back where it started.
                if (_blastStart >= 0f)
                {
                    var t = (Time.time - _blastStart) / _blastSeconds;
                    if (t >= 1f)
                    {
                        _blastStart = -1f;
                        _car.SetPositionAndRotation(_carStart, _carStartRotation);
                    }
                    else
                    {
                        var shake = Mathf.Sin(t * 40f) * (1f - t) * 4f;
                        _car.SetPositionAndRotation(_carStart + Vector3.up * (Mathf.Sin(t * Mathf.PI) * _blastHop),
                            _carStartRotation * Quaternion.Euler(shake, 0f, shake * 0.6f));
                    }
                }

                return;
            }

            _departing = true;
            if (_departEnd == null)
                return;

            // From the replicated timer: a late joiner sees the car where everybody else does. Ease in: it sputters off, then speeds away.
            var progress = _repair.DepartProgress01;
            _car.position = Vector3.LerpUnclamped(_carStart, _departEnd.position, progress * progress);
        }
    }
}
