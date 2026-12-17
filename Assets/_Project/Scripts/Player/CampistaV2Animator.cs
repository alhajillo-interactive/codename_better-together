using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>One-shot (and looping) actions of the V2 camper. The Animator state of each has the same name.</summary>
    public enum CampistaAccion : byte
    {
        Ninguna,
        Frenar,
        Patada,
        Agarrar,
        AgarrarPesado,
        Dejar,
        DejarPesado,
        Foto,
        EcharAceite,
        Reparar,
        ChorroEnCara,
        Berrinche1,
        Berrinche2,
        Arrancar,
        Explosion,
        BerrincheFinal,
        BerrincheSuelo,
    }

    /// <summary>What the camper has in his hands: nothing, something heavy in both arms (engine, gnome) or something light in one hand.</summary>
    public enum CampistaCarga : byte
    {
        Nada,
        Pesada,
        Ligera,
    }

    /// <summary>
    /// Presentation driver of the V2 camper animations (CampistaV2AnimationBuilder): locomotion from the body's real ground speed
    /// (legs play at the speed that keeps the planted foot still), anger level (0 zany, 1 angry, 2 furious) that swaps the walk
    /// and idle and adds an erratic wobble, what he carries, and one-shot actions played by name with an optional follow-up
    /// (a reaction, then its tantrum). Squash and stretch comes from the clips themselves (the Squash curve) and is applied to the
    /// model's scale, feet as the pivot.
    /// Presentation only: whoever calls it decides from replicated state (see CampistaBotAnimationV2) or from an offline demo, so
    /// nothing here is networked and every peer computes the same thing. Late joiners get the current loop state from the caller.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-10)] // After CampistaBotAnimationV2 (-20, sit or stand), before CampistaRageView (0, follows his bones).
    public sealed class CampistaV2Animator : MonoBehaviour
    {
        [Tooltip("Humanoid Animator of the model, with the CampistaV2 controller. Empty = the first Animator in the children.")]
        [SerializeField] private Animator _animator;
        [Tooltip("Transform whose position is measured for the ground speed. Empty = this transform.")]
        [SerializeField] private Transform _body;

        [Header("Feet on the ground")]
        [Tooltip("Lower the model so the lowest foot touches the ground (never raises it). The CharacterController's skin and the clips' bounce left him walking a few centimetres above the floor.")]
        [SerializeField] private bool _sinkToGround = true;
        [Tooltip("Most the model may be lowered (m).")]
        [SerializeField, Min(0f)] private float _maxSink = 0.07f;
        [Tooltip("Speed (1/s) at which the sink follows the feet; high enough to keep each planted step on the floor.")]
        [SerializeField, Min(0.1f)] private float _sinkSpeed = 18f;

        [Header("Cadence (written by the builder, measured on the clips)")]
        [Tooltip("Ground speed (m/s) at which the zany, angry and furious walks keep their planted foot still at speed 1.")]
        [SerializeField] private Vector3 _walkStrideSpeeds = new(1.6f, 1.9f, 2.2f);
        [Tooltip("Ground speed (m/s) of the run clip at speed 1.")]
        [SerializeField, Min(0.1f)] private float _runStrideSpeed = 3.5f;
        [Tooltip("Ground speed (m/s) of the heavy carry waddle at speed 1.")]
        [SerializeField, Min(0.1f)] private float _carryStrideSpeed = 1.1f;
        [Tooltip("Slowest and fastest the legs may play (x natural speed).")]
        [SerializeField] private Vector2 _cadenceRange = new(0.6f, 2.6f);
        [Tooltip("Hard cap on how fast the legs play (x natural speed), on top of the range above. Above it the feet glide a little "
            + "instead of the legs turning into a blur.")]
        [SerializeField, Min(0.5f)] private float _maxCadence = 1.4f;
        [Tooltip("Scale of the model when the builder measured the stride speeds (its rig instance is unscaled). The real model's "
            + "scale converts them to world metres.")]
        [SerializeField, Min(0.01f)] private float _measuredAtScale = 1f;

        [Header("Feel")]
        [Tooltip("Crossfade (s) into a one-shot action: short, cartoon actions pop into their first pose.")]
        [SerializeField, Min(0f)] private float _actionBlend = 0.06f;
        [Tooltip("Crossfade (s) out of a loop (repair, tantrum on the floor) when Stop is called.")]
        [SerializeField, Min(0f)] private float _loopExitBlend = 0.15f;
        [Tooltip("Erratic yaw wobble of the model (degrees) at anger 0, 1 and 2: the crazy, then crazier, walk.")]
        [SerializeField] private Vector3 _wobbleDegrees = new(4f, 7f, 13f);
        [Tooltip("How fast the wobble changes (Perlin frequency, 1/s) at anger 0, 1 and 2.")]
        [SerializeField] private Vector3 _wobbleFrequency = new(0.9f, 1.6f, 2.6f);
        [Tooltip("Seconds the anger level takes to blend to a new value (the walk changes mood, it does not pop).")]
        [SerializeField, Min(0.01f)] private float _angerBlend = 0.6f;
        [Tooltip("Smoothing (s) of the measured ground speed.")]
        [SerializeField, Min(0.01f)] private float _speedSmoothing = 0.08f;
        [Tooltip("Seconds the light-item arm pose takes to come in or go out.")]
        [SerializeField, Min(0.01f)] private float _armBlend = 0.12f;

        private static readonly int SpeedParameter = Animator.StringToHash("Velocidad");
        private static readonly int CadenceParameter = Animator.StringToHash("Cadencia");
        private static readonly int AngerParameter = Animator.StringToHash("Enojo");
        private static readonly int CarryParameter = Animator.StringToHash("Carga");
        private static readonly int SquashParameter = Animator.StringToHash("Squash");
        private static readonly int ActionTag = Animator.StringToHash("Accion");
        private static readonly int LoopTag = Animator.StringToHash("Bucle");
        private static readonly int[] StateHashes = BuildStateHashes();
        private const int ArmsLayer = 1;

        private Transform _model;
        private Vector3 _modelScale;
        private float _worldScale = 1f;
        private float _gaitWalk;
        private float _gaitRun;
        private float _gaitCarry;
        private Quaternion _modelRotation;
        private Vector3 _lastPosition;
        private bool _hasLast;
        private float _speed;
        private float _anger;
        private int _angerTarget;
        private CampistaCarga _carry;
        private float _armWeight;
        private CampistaAccion _current;
        private CampistaAccion _next;
        private bool _started;
        private float _seed;

        public Animator Animator => _animator;
        public CampistaAccion Current => _current;
        public int Anger => _angerTarget;
        public CampistaCarga Carry => _carry;

        /// <summary>True while a one-shot action (not a loop) plays or is being blended into.</summary>
        public bool IsBusy
        {
            get
            {
                if (_animator == null || _current == CampistaAccion.Ninguna)
                    return false;
                if (_animator.IsInTransition(0))
                    return _animator.GetNextAnimatorStateInfo(0).tagHash == ActionTag || _animator.GetCurrentAnimatorStateInfo(0).tagHash == ActionTag;
                return _animator.GetCurrentAnimatorStateInfo(0).tagHash == ActionTag;
            }
        }

        /// <summary>True while a looping action (repair, tantrum on the floor) plays.</summary>
        public bool InLoop => _animator != null && !_animator.IsInTransition(0) && _animator.GetCurrentAnimatorStateInfo(0).tagHash == LoopTag;

        private void Awake()
        {
            if (_animator == null)
                _animator = GetComponentInChildren<Animator>();
            if (_body == null)
                _body = transform;
            if (_animator != null)
            {
                _model = _animator.transform;
                _modelScale = _model.localScale;
                _modelRotation = _model.localRotation;
                _modelY = _model.localPosition.y;
                _modelLocal = _model.localPosition;
                CacheFeet();
                // Read once: the squash changes the model's scale every frame.
                var parentScale = _model.parent != null ? Mathf.Abs(_model.parent.lossyScale.y) : 1f;
                _worldScale = Mathf.Max(0.01f, parentScale * Mathf.Abs(_modelScale.y) / _measuredAtScale);
            }

            _seed = Random.Range(0f, 100f);
        }

        private void OnEnable() => _hasLast = false;

        private void OnDisable()
        {
            var wasSeated = _seatShown || _seatSlide != Vector3.zero;
            _seatSlide = Vector3.zero;
            _seated = false;
            _seatShown = false;
            if (_model == null)
                return;
            _model.localScale = _modelScale;
            _model.localRotation = _modelRotation;
            var local = _model.localPosition;
            local.y = _modelY;
            if (wasSeated)
            {
                local.x = _modelLocal.x;
                local.z = _modelLocal.z;
            }
            _model.localPosition = local;
            _sink = 0f;
        }

        /// <summary>
        /// The ground speeds (m/s) at which whoever moves him walks, runs and carries. With them the legs show the walk while he
        /// walks and the run only while he runs, whatever the model's size; without them (0) the clips' own speeds decide.
        /// </summary>
        public void SetGait(float walk, float run, float carry)
        {
            _gaitWalk = walk;
            _gaitRun = run;
            _gaitCarry = carry;
        }

        /// <summary>Anger level: 0 zany, 1 angry (stomping), 2 furious. Blends over a fraction of a second.</summary>
        public void SetAnger(int level) => _angerTarget = Mathf.Clamp(level, 0, 2);

        /// <summary>What he holds; heavy switches the legs to the waddle, light raises one arm with the item.</summary>
        public void SetCarry(CampistaCarga carry)
        {
            _carry = carry;
            if (_animator != null)
                _animator.SetInteger(CarryParameter, (int)carry);
        }

        /// <summary>Plays an action from its first pose; <paramref name="then"/> plays right after it ends (a take, then its tantrum).</summary>
        public void Play(CampistaAccion action, CampistaAccion then = CampistaAccion.Ninguna)
        {
            if (_animator == null || action == CampistaAccion.Ninguna)
                return;
            _current = action;
            _next = then;
            _started = false;
            _animator.CrossFadeInFixedTime(StateHashes[(int)action], _actionBlend, 0, 0f);
        }

        /// <summary>Jumps straight into an action's state with no blend (a late joiner who finds him already on the floor).</summary>
        public void Snap(CampistaAccion action)
        {
            if (_animator == null || action == CampistaAccion.Ninguna)
                return;
            _current = action;
            _next = CampistaAccion.Ninguna;
            _started = true;
            _animator.Play(StateHashes[(int)action], 0, 0f);
        }

        /// <summary>Ends a loop (or cuts an action) back to locomotion.</summary>
        public void Stop()
        {
            if (_animator == null)
                return;
            _current = CampistaAccion.Ninguna;
            _next = CampistaAccion.Ninguna;
            _animator.CrossFadeInFixedTime(_carry == CampistaCarga.Pesada ? CarryStateHash : LocomotionStateHash, _loopExitBlend, 0);
        }

        /// <summary>Where a held item rides: between both hands for heavy loads, the right hand for light ones.</summary>
        public Vector3 HoldPoint(CampistaCarga carry)
        {
            if (_animator == null)
                return transform.position;
            var right = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (carry != CampistaCarga.Pesada)
                return right != null ? right.position : transform.position;
            var left = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
            return left != null && right != null ? (left.position + right.position) * 0.5f : transform.position;
        }

        private void LateUpdate()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null)
                return;
            var dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            // Ground speed measured from the body: the same on every peer, whatever moves it.
            var position = _body.position;
            var delta = position - _lastPosition;
            delta.y = 0f;
            var measured = _hasLast ? Mathf.Min(delta.magnitude / dt, 12f) : 0f;
            _lastPosition = position;
            _hasLast = true;
            _speed = Mathf.Lerp(_speed, measured, 1f - Mathf.Exp(-dt / _speedSmoothing));

            _anger = Mathf.MoveTowards(_anger, _angerTarget, dt / _angerBlend);
            var blend = BlendSpeed(out var natural);
            _animator.SetFloat(SpeedParameter, blend);
            _animator.SetFloat(AngerParameter, _anger);
            _animator.SetFloat(CadenceParameter, Cadence(natural));

            // Light item: the arm layer holds it up while walking; actions take the arm back.
            var armTarget = _carry == CampistaCarga.Ligera && !IsBusy ? 1f : 0f;
            _armWeight = Mathf.MoveTowards(_armWeight, armTarget, dt / _armBlend);
            if (_animator.layerCount > ArmsLayer)
                _animator.SetLayerWeight(ArmsLayer, _armWeight);

            TrackAction();
            Present(dt);
            PresentSeat(dt);
        }

        // ---------------------------------------------------------------- seated (the honey break)

        private AnimationClip _seatClip;
        private Vector3 _seatHips;
        private bool _seated;
        private bool _seatShown;
        private float _seatTime;
        private Vector3 _modelLocal;
        private Transform _hips;

        /// <summary>
        /// Presentation: sit him down with his hips at <paramref name="hips"/> in the looping <paramref name="clip"/> (sampled over the
        /// Animator's pose every frame: the controller has no seated state). His body (the caller's root) stays where it stands and
        /// decides where he looks; only the model moves onto the seat. Call every frame while he sits.
        /// </summary>
        public void Sit(AnimationClip clip, Vector3 hips, Quaternion facing)
        {
            _seatClip = clip;
            _seatHips = hips;
            _seatFacing = facing;
            _seated = clip != null;
        }

        /// <summary>Presentation: he stands up (the model goes back under his body). Harmless when he is not seated.</summary>
        public void StandUp() => _seated = false;

        /// <summary>
        /// Presentation: how far the model has gone onto the chair, 0 (under his body) to 1 (seated), easing both ways over the slide.
        /// The bubble and the rage bar follow it, so they move with the body instead of jumping.
        /// </summary>
        public float SeatBlend => _seatShown ? Mathf.Clamp01(_seatTime / SeatSlideSeconds)
            : _seatSlide != Vector3.zero ? 1f - Mathf.Clamp01(_standTime / SeatSlideSeconds) : 0f;

        private void PresentSeat(float dt)
        {
            if (_model == null)
                return;

            if (!_seated || _seatClip == null || !_animator.isHuman)
            {
                _seatShown = false;
                if (_seatSlide == Vector3.zero)
                    return;

                // Back under his body over a moment (Present only writes the height): the gnomes see him get up and step off.
                _standTime += dt;
                var w = 1f - Mathf.Clamp01(_standTime / SeatSlideSeconds);
                var local = _model.localPosition;
                local.x = _modelLocal.x;
                local.z = _modelLocal.z;
                _model.localPosition = local;
                _model.position += _seatSlide * w;
                // And turns back from the chair's facing to where his body looks over the same moment (Present just wrote that).
                _model.rotation = Quaternion.Slerp(_model.rotation, _seatShownRotation, w);
                if (w <= 0f)
                    _seatSlide = Vector3.zero;
                return;
            }

            if (!_seatShown)
            {
                _seatShown = true;
                // Sitting again halfway through standing up: carry on from where the model is, not from his body (no pop).
                _seatTime = _seatSlide != Vector3.zero ? SeatSlideSeconds * Mathf.Clamp01(1f - _standTime / SeatSlideSeconds) : 0f;
                if (_hips == null)
                    _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            }

            // The pose of the clip (sampling a humanoid also places the model's root: it goes back first), no squash or wobble, facing
            // where the chair looks (his body may still be turning towards it).
            _seatTime += dt;
            _standTime = 0f;
            var time = Mathf.Repeat(_seatTime, Mathf.Max(0.01f, _seatClip.length));
            _seatClip.SampleAnimation(_model.gameObject, time);
            _model.localScale = _modelScale;
            _model.localPosition = new Vector3(_modelLocal.x, _modelY, _modelLocal.z);
            // Turns to the chair's facing over the same moment as the slide (other screens get the flag with his body still turned).
            var blend = Mathf.Clamp01(_seatTime / SeatSlideSeconds);
            var standing = _model.parent != null ? _model.parent.rotation * _modelRotation : _modelRotation;
            _model.rotation = Quaternion.Slerp(standing, _seatFacing * _modelRotation, blend);

            // Then the whole model slides so his hips land on the seat (over a moment, as he sits down; his body may still be a step away
            // on other screens when the seated flag arrives).
            if (_hips != null)
            {
                var offset = (_seatHips - _hips.position) * blend;
                _model.position += offset;
                _seatSlide = new Vector3(offset.x, 0f, offset.z);
            }

            _seatShownRotation = _model.rotation;
        }

        private Quaternion _seatFacing = Quaternion.identity;
        private Quaternion _seatShownRotation = Quaternion.identity; // The model's facing last shown seated (eased back on standing up).
        private Vector3 _seatSlide;   // The horizontal slide onto the chair last applied (eased back on standing up).
        private float _standTime;
        private const float SeatSlideSeconds = 0.25f;

        // The blend trees' thresholds are the clips' own ground speeds at the scale they were measured (see the builder):
        // idle at 0, walk at 0.75 x the zany walk, run at the run's speed; the waddle at 0.6 x its speed.
        private float WalkStride => _anger <= 1f
            ? Mathf.Lerp(_walkStrideSpeeds.x, _walkStrideSpeeds.y, _anger)
            : Mathf.Lerp(_walkStrideSpeeds.y, _walkStrideSpeeds.z, _anger - 1f);

        /// <summary>
        /// The value for the speed trees (clip space) and the world speed at which the shown gait keeps its feet still.
        /// The body's world speed is taken back to the clips' scale; with a gait set, the walk fills the speeds up to his walking
        /// speed and the run only appears between his walking and running speeds.
        /// </summary>
        private float BlendSpeed(out float natural)
        {
            var clipSpeed = _speed / _worldScale;
            if (_carry == CampistaCarga.Pesada)
            {
                natural = _carryStrideSpeed * _worldScale;
                var full = _carryStrideSpeed * 0.6f;
                return _gaitCarry > 0.1f ? full * Mathf.Clamp01(_speed / (_gaitCarry * 0.5f)) : clipSpeed;
            }

            var walkThreshold = _walkStrideSpeeds.x * 0.75f;
            var runThreshold = Mathf.Max(walkThreshold + 0.01f, _runStrideSpeed);
            var walkNatural = WalkStride * _worldScale;
            var runNatural = _runStrideSpeed * _worldScale;
            float value;
            if (_gaitWalk > 0.1f && _gaitRun > _gaitWalk)
            {
                // Walk up to a little over his walking speed, then the run takes over by his running speed.
                var walkTop = _gaitWalk * 1.1f;
                value = _speed <= walkTop
                    ? walkThreshold * Mathf.Clamp01(_speed / (_gaitWalk * 0.5f))
                    : Mathf.Lerp(walkThreshold, runThreshold, Mathf.InverseLerp(walkTop, _gaitRun, _speed));
            }
            else
                value = clipSpeed;

            natural = value <= walkThreshold ? walkNatural : Mathf.Lerp(walkNatural, runNatural, Mathf.InverseLerp(walkThreshold, runThreshold, value));
            return value;
        }

        private float Cadence(float natural)
        {
            if (_speed < 0.2f)
                return 1f;
            var top = Mathf.Min(_cadenceRange.y, _maxCadence);
            return Mathf.Clamp(_speed / Mathf.Max(0.1f, natural), Mathf.Min(_cadenceRange.x, top), top);
        }

        // Follow-ups: once the action's own state has started and then left, the queued one plays.
        private void TrackAction()
        {
            if (_current == CampistaAccion.Ninguna)
                return;
            var hash = StateHashes[(int)_current];
            var info = _animator.GetCurrentAnimatorStateInfo(0);
            var inState = info.shortNameHash == hash || (_animator.IsInTransition(0) && _animator.GetNextAnimatorStateInfo(0).shortNameHash == hash);
            if (inState)
            {
                _started = true;
                // BerrincheFinal hands over to the floor loop by itself (controller transition).
                return;
            }

            if (!_started)
                return;
            if (info.shortNameHash == StateHashes[(int)CampistaAccion.BerrincheSuelo])
            {
                _current = CampistaAccion.BerrincheSuelo;
                return;
            }

            var next = _next;
            _current = CampistaAccion.Ninguna;
            _next = CampistaAccion.Ninguna;
            if (next != CampistaAccion.Ninguna)
                Play(next);
        }

        private void Present(float dt)
        {
            if (_model == null)
                return;
            // Squash & stretch keyed in the clips: volume kept, feet as the pivot (the model's origin).
            var squash = Mathf.Clamp(_animator.GetFloat(SquashParameter), -0.45f, 0.6f);
            var side = 1f / Mathf.Sqrt(1f + squash);
            _model.localScale = Vector3.Scale(_modelScale, new Vector3(side, 1f + squash, side));

            // Erratic heading: a slow Perlin wobble that grows with the anger. Off in actions so their poses read clean.
            var level = Mathf.Clamp(_anger, 0f, 2f);
            var amplitude = level <= 1f ? Mathf.Lerp(_wobbleDegrees.x, _wobbleDegrees.y, level) : Mathf.Lerp(_wobbleDegrees.y, _wobbleDegrees.z, level - 1f);
            var frequency = level <= 1f ? Mathf.Lerp(_wobbleFrequency.x, _wobbleFrequency.y, level) : Mathf.Lerp(_wobbleFrequency.y, _wobbleFrequency.z, level - 1f);
            var moving = Mathf.Clamp01(_speed / 0.8f) * (_current == CampistaAccion.Ninguna ? 1f : 0f);
            var yaw = (Mathf.PerlinNoise(_seed, Time.time * frequency) * 2f - 1f) * amplitude * moving;
            _model.localRotation = _modelRotation * Quaternion.Euler(0f, yaw, 0f);
            SinkToGround(dt);
        }

        private static readonly HumanBodyBones[] FootBones =
            { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes };

        private readonly Transform[] _feet = new Transform[4];
        private readonly float[] _feetRest = new float[4];
        private float _modelY;
        private float _sink;
        private int _groundMask;

        // The prefab's saved pose stands on the model's origin: each foot bone's height above it is that bone's height over its sole.
        private void CacheFeet()
        {
            _groundMask = LayerMask.GetMask("Environment");
            for (var i = 0; i < FootBones.Length; i++)
            {
                _feet[i] = _animator.isHuman ? _animator.GetBoneTransform(FootBones[i]) : null;
                _feetRest[i] = _feet[i] != null ? _feet[i].position.y - _model.position.y : 0f;
            }
        }

        // Presentation only: the model goes down by the gap between its lowest sole and the ground. The bones already carry last
        // frame's sink, so it is added back to measure the clip as authored.
        private void SinkToGround(float dt)
        {
            if (!_sinkToGround || _feet[0] == null || _feet[1] == null)
                return;

            var lowest = float.MaxValue;
            for (var i = 0; i < _feet.Length; i++)
            {
                if (_feet[i] != null)
                    lowest = Mathf.Min(lowest, _feet[i].position.y - _feetRest[i]);
            }

            var target = 0f;
            var origin = _body.position + Vector3.up * 0.45f;
            if (Physics.Raycast(origin, Vector3.down, out var hit, 1f, _groundMask, QueryTriggerInteraction.Ignore))
                target = Mathf.Clamp(lowest + _sink - hit.point.y, 0f, _maxSink);

            _sink = Mathf.Lerp(_sink, target, 1f - Mathf.Exp(-_sinkSpeed * dt));
            var local = _model.localPosition;
            local.y = _modelY - _sink;
            _model.localPosition = local;
        }

        // ---------------------------------------------------------------- state names (shared with the builder)

        public const string LocomotionState = "Locomocion";
        public const string CarryState = "Cargando";
        private static readonly int LocomotionStateHash = Animator.StringToHash(LocomotionState);
        private static readonly int CarryStateHash = Animator.StringToHash(CarryState);

        private static int[] BuildStateHashes()
        {
            var names = System.Enum.GetNames(typeof(CampistaAccion));
            var hashes = new int[names.Length];
            for (var i = 0; i < names.Length; i++)
                hashes[i] = Animator.StringToHash(names[i]);
            return hashes;
        }
    }
}
