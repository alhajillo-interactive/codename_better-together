using BetterTogether.Audio;
using UnityEngine;

namespace BetterTogether.Repair
{
    /// <summary>
    /// What everyone sees of the repair, derived from <see cref="CarRepair"/>'s replicated state every frame (no RPCs, rule 6):
    /// the engine swinging from the car to the bench and back, flat tyres filling up, the black cloud when the car starts (the
    /// pollution gag), a bang when it stalls or a tyre pops, and the car driving away at the end. Late joiners snap to the state.
    /// </summary>
    public sealed class CarRepairView : MonoBehaviour
    {
        [Header("Engine")]
        [Tooltip("The engine block (visual only).")]
        [SerializeField] private Transform _engine;
        [Tooltip("Where the engine sits inside the car.")]
        [SerializeField] private Transform _engineInCar;
        [Tooltip("Where the engine sits on the bench.")]
        [SerializeField] private Transform _engineOnBench;
        [Tooltip("Seconds the winch takes to move the engine.")]
        [SerializeField, Min(0.1f)] private float _engineTravel = 2f;
        [Tooltip("Height of the winch arc (m).")]
        [SerializeField, Min(0f)] private float _engineArc = 2.2f;

        [Header("Car")]
        [Tooltip("The car root that drives away at the end.")]
        [SerializeField] private Transform _car;
        [Tooltip("Where the car is when the departure ends (its root position).")]
        [SerializeField] private Transform _departEnd;
        [Tooltip("The four tyre visuals, in tyre index order.")]
        [SerializeField] private Transform[] _tyres = new Transform[CarRepair.TyreCount];
        [Tooltip("Height of a flat tyre relative to a full one.")]
        [SerializeField, Range(0.5f, 1f)] private float _flatScale = 0.78f;

        [Header("Smoke")]
        [Tooltip("Exhaust smoke: a burst when the car starts and a trickle while it runs.")]
        [SerializeField] private ParticleSystem _exhaust;
        [Tooltip("Particles of the start burst (the black cloud).")]
        [SerializeField, Min(0)] private int _startBurst = 220;
        [Tooltip("Particles of a stall or a pop.")]
        [SerializeField, Min(0)] private int _bangBurst = 40;
        [Tooltip("Particles per second while the engine runs.")]
        [SerializeField, Min(0f)] private float _idleRate = 14f;

        [Header("Sounds")]
        [SerializeField, Tooltip("A step of the repair is done.")] private SoundCue _stepCue;
        [SerializeField, Tooltip("The car starts.")] private SoundCue _startCue;
        [SerializeField, Tooltip("A stall or a tyre pop.")] private SoundCue _bangCue;
        [SerializeField, Tooltip("The car drives away.")] private SoundCue _departCue;

        [Header("Traps (clues the camper can spot)")]
        [Tooltip("Honey dripping on the engine (child of the engine): on while the honey trap is armed.")]
        [SerializeField] private GameObject _honeyClue;
        [Tooltip("Pine cone sticking out of the exhaust: on while the cone trap is armed or the exhaust is clogged.")]
        [SerializeField] private GameObject _coneClue;
        [Tooltip("Thistle under a tyre: moved under the tyre it was planted on.")]
        [SerializeField] private GameObject _thistleClue;
        [Tooltip("Bees that chase the camper after the honey blows.")]
        [SerializeField] private ParticleSystem _swarm;
        [Tooltip("Honey splash when the honey trap blows.")]
        [SerializeField] private ParticleSystem _honeySplash;
        [Tooltip("Particles of the cone's backfire (soot from the exhaust).")]
        [SerializeField, Min(0)] private int _sootBurst = 320;
        [Tooltip("Seconds the car spins when a thistle bursts a tyre.")]
        [SerializeField, Min(0.1f)] private float _spinSeconds = 1.4f;
        [Tooltip("Degrees the car spins (it ends where it started: the swerve is visual).")]
        [SerializeField] private float _spinDegrees = 360f;
        [SerializeField, Tooltip("A trap blows: a Disaster.")] private SoundCue _disasterCue;
        [SerializeField, Tooltip("Buzz of the bees while they chase the camper.")] private SoundCue _buzzCue;
        [SerializeField, Tooltip("A gnome opens the valve of a tyre: loud hiss.")] private SoundCue _hissCue;
        [SerializeField, Tooltip("A gnome honks the horn (a false alarm).")] private SoundCue _hornCue;

        private CarRepair _repair;
        private bool _known;
        private byte _lastBursts;
        private byte _lastHisses;
        private byte _lastHonks;
        private Renderer[] _pantsRenderers;
        private bool _pantsShown = true;
        private float _spinStart = -1f;
        private Transform _swarmTarget;
        private float _nextBuzz;
        private RepairStep _lastStep;
        private byte _lastTyres;
        private byte _lastPops;
        private float _engineT;
        private bool _engineOnBenchTarget;
        private Vector3 _engineFrom;
        private Quaternion _engineFromRotation;
        private Vector3 _carStart;
        private Quaternion _carStartRotation;
        private bool _departing;
        private Vector3[] _tyreScale;
        private Vector3[] _tyrePosition;
        private float[] _tyreFill;

        /// <summary>Editor builder hook.</summary>
        public void Configure(Transform engine, Transform inCar, Transform onBench, Transform car, Transform departEnd, Transform[] tyres, ParticleSystem exhaust)
        {
            _engine = engine;
            _engineInCar = inCar;
            _engineOnBench = onBench;
            _car = car;
            _departEnd = departEnd;
            _tyres = tyres;
            _exhaust = exhaust;
        }

        /// <summary>Editor builder hook.</summary>
        public void ConfigureMolestias(SoundCue hiss, SoundCue horn)
        {
            _hissCue = hiss;
            _hornCue = horn;
        }

        /// <summary>Editor builder hook.</summary>
        public void ConfigureTraps(GameObject honeyClue, GameObject coneClue, GameObject thistleClue, ParticleSystem swarm, ParticleSystem honeySplash, SoundCue disaster, SoundCue buzz)
        {
            _honeyClue = honeyClue;
            _coneClue = coneClue;
            _thistleClue = thistleClue;
            _swarm = swarm;
            _honeySplash = honeySplash;
            _disasterCue = disaster;
            _buzzCue = buzz;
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

            _tyreScale = new Vector3[_tyres.Length];
            _tyrePosition = new Vector3[_tyres.Length];
            _tyreFill = new float[_tyres.Length];
            for (var i = 0; i < _tyres.Length; i++)
            {
                if (_tyres[i] == null)
                    continue;
                _tyreScale[i] = _tyres[i].localScale;
                _tyrePosition[i] = _tyres[i].localPosition;
            }
        }

        private void LateUpdate()
        {
            // Rule 2: the replicated state is only read after Spawned.
            if (_repair == null || !_repair.IsReady)
                return;

            var step = _repair.Step;
            var tyres = _repair.Tyres;
            var pops = _repair.Pops;
            if (!_known)
            {
                _known = true;
                _lastStep = step;
                _lastTyres = tyres;
                _lastPops = pops;
                _lastBursts = _repair.Bursts;
                _lastHisses = _repair.Hisses;
                _lastHonks = _repair.Honks;
                SnapEngine(step);
                for (var i = 0; i < _tyreFill.Length; i++)
                    _tyreFill[i] = (tyres & (1 << i)) != 0 ? 1f : 0f;
            }

            if (step != _lastStep)
                OnStepChanged(_lastStep, step);
            if (pops > _lastPops)
                Bang();
            if (tyres != _lastTyres && CountBits(tyres) > CountBits(_lastTyres))
                _stepCue.PlayAt(_car != null ? _car.position : transform.position);

            var hisses = _repair.Hisses;
            if (hisses != _lastHisses)
            {
                _lastHisses = hisses;
                var tyre = _repair.InflatingTyre;
                _hissCue.PlayAt(tyre >= 0 && tyre < _tyres.Length && _tyres[tyre] != null ? _tyres[tyre].position : transform.position);
            }

            var honks = _repair.Honks;
            if (honks != _lastHonks)
            {
                _lastHonks = honks;
                _hornCue.PlayAt(_car != null ? _car.position : transform.position);
            }

            UpdatePants();
            var bursts = _repair.Bursts;
            if (bursts != _lastBursts)
                OnBurst(_repair.LastBurstKind);

            _lastStep = step;
            _lastTyres = tyres;
            _lastPops = pops;
            _lastBursts = bursts;

            UpdateEngine(step);
            UpdateClues();
            UpdateSwarm();
            UpdateTyres(tyres);
            UpdateExhaust(step);
            UpdateCar(step);
        }

        private void OnStepChanged(RepairStep from, RepairStep to)
        {
            var at = _car != null ? _car.position : transform.position;
            if (from == RepairStep.Start && to == RepairStep.Leave)
            {
                // The pollution gag: the camper's car wakes up in a huge black cloud.
                if (_exhaust != null)
                    _exhaust.Emit(_startBurst);
                _startCue.PlayAt(at);
            }
            else if (from == RepairStep.Leave && to == RepairStep.Start)
                Bang();
            else if (to == RepairStep.Gone)
                _departCue.PlayAt(at);
            else if (to > from)
                _stepCue.PlayAt(_engine != null ? _engine.position : at);
        }

        // A Disaster: each trap blows its own way. The state change that goes with it (step back, clogged exhaust, flat tyre) is
        // already in the replicated state; this is only the show.
        private void OnBurst(TrapKind trap)
        {
            var at = _car != null ? _car.position : transform.position;
            _disasterCue.PlayAt(at);
            switch (trap)
            {
                case TrapKind.Honey:
                    if (_honeySplash != null)
                    {
                        if (_engine != null)
                            _honeySplash.transform.position = _engine.position + Vector3.up * 0.5f;
                        _honeySplash.Emit(120);
                    }

                    break;
                case TrapKind.Cone:
                    // The backfire: the plugged exhaust blows soot all over the camper.
                    if (_exhaust != null)
                        _exhaust.Emit(_sootBurst);
                    break;
                case TrapKind.Thistle:
                    Bang();
                    _spinStart = Time.time;
                    break;
            }
        }

        private void UpdateClues()
        {
            SetActive(_honeyClue, _repair.IsArmed(TrapKind.Honey));
            SetActive(_coneClue, _repair.IsArmed(TrapKind.Cone) || _repair.IsClogged);
            var thistle = _repair.ThistleTyreIndex;
            var on = thistle >= 0 && thistle < _tyres.Length && _tyres[thistle] != null;
            SetActive(_thistleClue, on);
            if (on)
            {
                var tyre = _tyres[thistle].position;
                _thistleClue.transform.position = new Vector3(tyre.x, _thistleClue.transform.position.y, tyre.z);
            }
        }

        // The bees follow the camper (every client finds the same camper: the role is replicated).
        private void UpdateSwarm()
        {
            if (_swarm == null)
                return;

            var active = _repair.SwarmActive;
            if (active && (_swarmTarget == null || !_swarmTarget.gameObject.activeInHierarchy))
                _swarmTarget = FindCamper();

            var emission = _swarm.emission;
            emission.enabled = active && _swarmTarget != null;
            if (!emission.enabled)
                return;

            _swarm.transform.position = _swarmTarget.position + Vector3.up * 1.4f;
            if (Time.time >= _nextBuzz)
            {
                _nextBuzz = Time.time + 1.2f;
                _buzzCue.PlayAt(_swarm.transform.position);
            }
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

        private static Transform FindCamper()
        {
            var all = BetterTogether.Player.PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].Role == BetterTogether.Player.PlayerRole.Camper)
                    return all[i].transform;
            }

            return null;
        }

        private static void SetActive(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on)
                go.SetActive(on);
        }

        private void Bang()
        {
            if (_exhaust != null)
                _exhaust.Emit(_bangBurst);
            _bangCue.PlayAt(_car != null ? _car.position : transform.position);
        }

        private static bool EngineOnBench(RepairStep step) => step == RepairStep.Oil || step == RepairStep.MountEngine;

        private void SnapEngine(RepairStep step)
        {
            _engineOnBenchTarget = EngineOnBench(step);
            _engineT = 1f;
            var target = _engineOnBenchTarget ? _engineOnBench : _engineInCar;
            if (_engine != null && target != null)
                _engine.SetPositionAndRotation(target.position, target.rotation);
        }

        private void UpdateEngine(RepairStep step)
        {
            if (_engine == null || _engineInCar == null || _engineOnBench == null)
                return;

            var onBench = EngineOnBench(step);
            if (onBench != _engineOnBenchTarget)
            {
                _engineOnBenchTarget = onBench;
                _engineT = 0f;
                _engineFrom = _engine.position;
                _engineFromRotation = _engine.rotation;
            }

            var target = onBench ? _engineOnBench : _engineInCar;
            if (_engineT >= 1f)
            {
                _engine.SetPositionAndRotation(target.position, target.rotation);
                return;
            }

            _engineT = Mathf.Min(1f, _engineT + Time.deltaTime / _engineTravel);
            var t = Mathf.SmoothStep(0f, 1f, _engineT);
            var position = Vector3.Lerp(_engineFrom, target.position, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * _engineArc);
            _engine.SetPositionAndRotation(position, Quaternion.Slerp(_engineFromRotation, target.rotation, t));
        }

        private void UpdateTyres(byte tyres)
        {
            var inflating = _repair.InflatingTyre;
            for (var i = 0; i < _tyres.Length; i++)
            {
                var tyre = _tyres[i];
                if (tyre == null)
                    continue;

                float target;
                if ((tyres & (1 << i)) != 0)
                    target = 1f;
                else if (i == inflating)
                    target = 1f - Mathf.Clamp01(_repair.InflateRemaining / _repair.InflateSeconds);
                else
                    target = 0f;

                // A pop empties at once; filling follows the pump.
                _tyreFill[i] = target < _tyreFill[i] ? target : Mathf.MoveTowards(_tyreFill[i], target, Time.deltaTime * 2f);
                var height = Mathf.Lerp(_flatScale, 1f, _tyreFill[i]);
                var scale = _tyreScale[i];
                tyre.localScale = new Vector3(scale.x * (2f - height), scale.y * height, scale.z);
                // The flat tyre keeps its bottom on the ground: lower its centre by the height it lost.
                var lost = (1f - height) * 0.5f * scale.y;
                tyre.localPosition = _tyrePosition[i] - tyre.parent.InverseTransformVector(Vector3.up * lost * 0.55f);
            }
        }

        private void UpdateExhaust(RepairStep step)
        {
            if (_exhaust == null)
                return;

            var emission = _exhaust.emission;
            emission.rateOverTime = step == RepairStep.Leave || step == RepairStep.Gone ? _idleRate : 0f;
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

                // The thistle's swerve: a full spin in place with a hop, back where it started.
                if (_spinStart >= 0f)
                {
                    var spin = (Time.time - _spinStart) / _spinSeconds;
                    if (spin >= 1f)
                    {
                        _spinStart = -1f;
                        _car.SetPositionAndRotation(_carStart, _carStartRotation);
                    }
                    else
                    {
                        var eased = 1f - (1f - spin) * (1f - spin);
                        _car.SetPositionAndRotation(_carStart + Vector3.up * (Mathf.Sin(spin * Mathf.PI) * 0.35f),
                            Quaternion.AngleAxis(eased * _spinDegrees, Vector3.up) * _carStartRotation);
                    }
                }

                return;
            }

            _departing = true;
            if (_departEnd == null)
                return;

            // From the replicated timer: a late joiner sees the car where everybody else does. Ease in: it sputters off, then speeds away.
            var t = _repair.DepartProgress01;
            _car.position = Vector3.LerpUnclamped(_carStart, _departEnd.position, t * t);
        }

        private static int CountBits(byte value)
        {
            var count = 0;
            while (value != 0)
            {
                count += value & 1;
                value >>= 1;
            }

            return count;
        }
    }
}
