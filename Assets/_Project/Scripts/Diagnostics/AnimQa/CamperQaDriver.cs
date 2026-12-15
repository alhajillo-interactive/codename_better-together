#if UNITY_EDITOR
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Diagnostics.AnimQa
{
    /// <summary>
    /// Test-only stand-in for the camper's networked scripts, so the real model, controller and CamperIK can run without
    /// Fusion. Every frame (Update, before the Animator, like Fusion's simulation + Render) it:
    /// 1. Simulates the owner's movement as PlayerMovement.FixedUpdateNetwork does (one tick per frame, fixed dt): ground
    ///    push (-1 m/s), jump buffer, coyote time, jump speed sqrt(2·h·g), gravity, kick slow-down, CharacterController.Move,
    ///    AnimationMovement quantized to 0.05 (walk 0.5, sprint 1) and AnimationJump = jumped || !isGrounded.
    /// 2. Presents it as PlayerMovement.Render does: Movement damped (up / down damp times), LocomotionCadence (PasoVelocidad,
    ///    the real struct with the prefab's values), IsJump, VerticalSpeed smoothed from the presented Y.
    /// 3. Runs the camper cues as CamperAnimationCues.Render does: Carry / Aim bools, Lift / Photo / Interact triggers with the
    ///    same lifetimes and expiry, dash / skid / fidget / trip from Movement, the arms layer yield, the squash spring on the
    ///    model's scale (non-uniform: up axis 1 - s, others 1 + s/2) and the facing turn at the prefab's turn speed.
    /// The formulas are copied from those scripts (December 2026, branch claude/campista-ik-calidad); the values are read
    /// from the Camper prefab's own components by <see cref="CamperQaRig"/>. Differences: no network interpolation (the
    /// root is the simulated pose), the trip roll uses a fixed seed instead of the NetworkObject id, the fidget delay uses a
    /// per-rig System.Random, carrying slows nothing (LoadMultiplier 1) and the hands get no load to hold (no Carryable).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class CamperQaDriver : MonoBehaviour
    {
        public struct MovementSettings
        {
            public float WalkSpeed, SprintSpeed, JumpHeight, Gravity, CoyoteTime, JumpBuffer;
            public float KickSpeedMultiplier, KickSlowTime, KickRecoverTime;
            public float MovementDampUp, MovementDampDown, VerticalSpeedSmoothing;
            public LocomotionCadence Cadence;
        }

        public struct CueSettings
        {
            public float RunMovement, StopMovement, SkidWindow, DashRest, DashWindow, FidgetDelay, TripChance, ArmsYieldTime;
            public float FidgetQuietTime, KickTriggerLifetime;
            public Vector2 FidgetRepeat, LandSquash;
            public float SquashStiffness, SquashDamping, TakeoffStretch, LandSquashPerMeter, LiftSquash, SkidSquash, DashStretch, PhotoSquash;
            public bool FaceMovement;
            public float FaceMinSpeed, FaceTurnSpeed, FaceVelocitySmoothing;
        }

        private static readonly int MovementParameter = Animator.StringToHash("Movement");
        private static readonly int JumpParameter = Animator.StringToHash("IsJump");
        private static readonly int VerticalSpeedParameter = Animator.StringToHash("VerticalSpeed");
        private static readonly int KickParameter = Animator.StringToHash("Kick");
        private static readonly int LiftParameter = Animator.StringToHash("Lift");
        private static readonly int CarryParameter = Animator.StringToHash("Carry");
        private static readonly int AimParameter = Animator.StringToHash("Aim");
        private static readonly int PhotoParameter = Animator.StringToHash("Photo");
        private static readonly int InteractParameter = Animator.StringToHash("Interact");
        private static readonly int DashParameter = Animator.StringToHash("Dash");
        private static readonly int SkidParameter = Animator.StringToHash("Skid");
        private static readonly int FidgetParameter = Animator.StringToHash("Fidget");
        private static readonly int TripParameter = Animator.StringToHash("Trip");
        private static readonly int TripState = Animator.StringToHash("Tropezon");
        private static readonly int GetUpBackState = Animator.StringToHash("LevantarseEspalda");
        private static readonly int GetUpFrontState = Animator.StringToHash("LevantarseBarriga");
        private static readonly int LocomotionState = Animator.StringToHash("Locomocion");
        private static readonly int ArmsRestState = Animator.StringToHash("Libre");
        private const float MaxFrameYStep = 1.5f;

        // ---- inputs (the test scenario writes these)
        /// <summary>Stick, in the root's yaw frame (x right, y forward), magnitude up to 1.</summary>
        public Vector2 Move;
        public bool Sprint;
        /// <summary>Root yaw (the camera's heading in the game), degrees.</summary>
        public float Yaw;
        public bool Carrying;
        public bool Aiming;
        /// <summary>Extra speed factor (1 = normal).</summary>
        public float SpeedMultiplier = 1f;

        private MovementSettings _m;
        private CueSettings _c;
        private CharacterController _controller;
        private Animator _animator;
        private Transform _model;
        private Vector3 _restScale;
        private Quaternion _restRotation;
        private int _upAxis = 1;
        private int _armsLayer = -1;
        private bool _hasCadence;
        private System.Random _random;
        private uint _tripSeed;

        // simulation (PlayerMovement, owner)
        private float _verticalVelocity, _jumpBufferTimer, _coyoteTimer, _kickSlowTimer;
        private bool _jumpPressed;
        private float _animationMovement;
        private bool _animationJump;
        // presentation (PlayerMovement.Render)
        private float _presentedY, _presentedVerticalSpeed;
        private bool _hasPresentedY;
        // cues (CamperAnimationCues.Render)
        private bool _primed, _wasCarrying, _wasAirborne;
        private byte _shot, _lastShot;
        private bool _interactPressed, _kickPressed;
        private float _lastMovement, _sinceRunning = 100f, _restTime, _idleTime, _nextFidget, _leftRestAt = -1f, _settledTime;
        private bool _skidArmed;
        private uint _skids;
        private float _peakY, _lastY;
        private float _armsWeight = 1f;
        private float _facing;
        private Vector3 _lastPosition, _planarVelocity;
        private bool _hasLastPosition;
        private float _squash, _squashVelocity;
        // Like CamperAnimationCues: room for every trigger of the controller (8) with headroom.
        private readonly int[] _pendingTrigger = new int[16];
        private readonly float[] _pendingUntil = new float[16];

        public Animator Animator => _animator;
        public bool Grounded => _controller != null && _controller.isGrounded;
        public float MovementTarget => _animationMovement;
        public bool AnimationJump => _animationJump;
        public float Squash => _squash;
        public float Facing => _facing;

        public void Configure(MovementSettings movement, CueSettings cues, Animator animator, int seed)
        {
            _m = movement;
            _c = cues;
            _animator = animator;
            _controller = GetComponent<CharacterController>();
            _random = new System.Random(seed);
            _tripSeed = (uint)seed * 2654435761u + 1u;
            _model = animator.transform;
            _restScale = _model.localScale;
            _restRotation = _model.localRotation;
            var localUp = Quaternion.Inverse(_model.rotation) * Vector3.up;
            float ax = Mathf.Abs(localUp.x), ay = Mathf.Abs(localUp.y), az = Mathf.Abs(localUp.z);
            _upAxis = ax > ay ? (ax > az ? 0 : 2) : (ay > az ? 1 : 2);
            _armsLayer = animator.GetLayerIndex("Brazos");
            foreach (var p in animator.parameters)
            {
                if (p.nameHash == LocomotionCadence.SpeedParameter)
                    _hasCadence = true;
            }

            _nextFidget = _c.FidgetDelay;
        }

        public void PressJump() => _jumpPressed = true;
        public void PressInteract() => _interactPressed = true;
        public void PressKick() => _kickPressed = true;
        public void TakePhoto() => _shot++;
        /// <summary>Forces the stumble the skid rolls for (CamperAnimationCues fires Trip on a skid with _tripChance).</summary>
        public void ForceTrip() => Fire(TripParameter, 0.3f);

        /// <summary>
        /// CamperRagdoll puts the body back on its feet with Animator.Play of a get-up state, after clearing the triggers,
        /// IsJump and the arms layer (CamperRagdoll.ResetAnimatorParameters).
        /// </summary>
        public void PlayGetUp(bool onBack)
        {
            foreach (var p in _animator.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Trigger)
                    _animator.ResetTrigger(p.nameHash);
            }

            _animator.SetBool(JumpParameter, false);
            if (_armsLayer >= 0 && _animator.HasState(_armsLayer, ArmsRestState))
                _animator.Play(ArmsRestState, _armsLayer, 0f);
            _animator.Play(onBack ? GetUpBackState : GetUpFrontState, 0, 0f);
        }

        /// <summary>Like CamperAnimationCues.OnDisable: the model's scale and turn go back to rest.</summary>
        private void OnDisable()
        {
            _squash = _squashVelocity = 0f;
            _facing = 0f;
            if (_model != null)
            {
                _model.localScale = _restScale;
                _model.localRotation = _restRotation;
            }
        }

        private void Update()
        {
            if (_animator == null || !_animator.isActiveAndEnabled)
                return;
            var dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            Simulate(dt);
            PresentMovement(dt);
            PresentCues(dt);
        }

        // ---------------------------------------------------------------- PlayerMovement.FixedUpdateNetwork (owner)

        private void Simulate(float dt)
        {
            Physics.SyncTransforms();
            var touching = _controller.isGrounded;
            var grounded = touching;
            if (touching && _verticalVelocity < 0f)
                _verticalVelocity = -1f;
            if (_jumpPressed)
                _jumpBufferTimer = Mathf.Max(_m.JumpBuffer, 0.001f);
            _jumpPressed = false;

            var direction = Vector3.ClampMagnitude(Quaternion.Euler(0f, Yaw, 0f) * new Vector3(Move.x, 0f, Move.y), 1f);
            var sprinting = Sprint;
            var kick = _kickSlowTimer <= 0f ? 1f
                : Mathf.Lerp(_m.KickSpeedMultiplier, 1f, Mathf.SmoothStep(0f, 1f, 1f - Mathf.Min(_kickSlowTimer, _m.KickRecoverTime) / _m.KickRecoverTime));
            var speed = (sprinting ? _m.SprintSpeed : _m.WalkSpeed) * SpeedMultiplier * kick;
            _kickSlowTimer = Mathf.Max(0f, _kickSlowTimer - dt);

            if (grounded)
                _coyoteTimer = _m.CoyoteTime;
            var viaCoyote = !grounded && _coyoteTimer > 0f;
            var jumped = _jumpBufferTimer > 0f && (grounded || viaCoyote);
            if (jumped)
                _verticalVelocity = Mathf.Sqrt(2f * Mathf.Max(0f, _m.JumpHeight) * _m.Gravity);
            if (jumped)
            {
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
            }
            else
            {
                _jumpBufferTimer = Mathf.Max(0f, _jumpBufferTimer - dt);
                _coyoteTimer = Mathf.Max(0f, _coyoteTimer - dt);
            }

            _verticalVelocity -= _m.Gravity * dt;
            _controller.Move((direction * speed + Vector3.up * _verticalVelocity) * dt);
            transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
            var movementScale = sprinting ? 1f : 0.5f;
            _animationMovement = Mathf.Round(Mathf.Clamp01(Move.magnitude) * movementScale * 20f) / 20f;
            _animationJump = jumped || !_controller.isGrounded;

            if (_kickPressed)
            {
                // PlayerMovement.PlayKickAnimation: slow-down timer, then the Kick trigger on every client, with the
                // lifetime of CamperAnimationCues.PlayKick.
                _kickSlowTimer = _m.KickSlowTime + _m.KickRecoverTime;
                Fire(KickParameter, _c.KickTriggerLifetime);
                _kickPressed = false;
            }
        }

        // ---------------------------------------------------------------- PlayerMovement.Render

        private void PresentMovement(float dt)
        {
            var airborne = _animationJump;
            TrackVerticalMotion(airborne, dt);
            var target = _animationMovement;
            var damp = target < _animator.GetFloat(MovementParameter) ? _m.MovementDampDown : _m.MovementDampUp;
            _animator.SetFloat(MovementParameter, target, damp, dt);
            _m.Cadence.Present(_animator, _hasCadence, transform.position, _animator.GetFloat(MovementParameter), dt);
            _animator.SetBool(JumpParameter, airborne);
            _animator.SetFloat(VerticalSpeedParameter, _presentedVerticalSpeed);
        }

        private void TrackVerticalMotion(bool airborne, float dt)
        {
            var y = transform.position.y;
            if (!_hasPresentedY)
            {
                _hasPresentedY = true;
                _presentedY = y;
            }

            var delta = y - _presentedY;
            _presentedY = y;
            if (Mathf.Abs(delta) > MaxFrameYStep)
            {
                _hasPresentedY = false;
                _presentedVerticalSpeed = 0f;
                return;
            }

            _presentedVerticalSpeed = Mathf.Lerp(_presentedVerticalSpeed, delta / dt, 1f - Mathf.Exp(-dt / _m.VerticalSpeedSmoothing));
        }

        // ---------------------------------------------------------------- CamperAnimationCues.Render

        private void PresentCues(float dt)
        {
            var animator = _animator;
            var carrying = Carrying;
            var aiming = Aiming;
            var airborne = animator.GetBool(JumpParameter);
            var y = transform.position.y;
            if (!_primed || Mathf.Abs(y - _lastY) > MaxFrameYStep)
                _peakY = y;

            if (_primed)
            {
                if (carrying && !_wasCarrying)
                {
                    Fire(LiftParameter, 0.25f);
                    Kick(_c.LiftSquash);
                }

                if (_shot != _lastShot)
                {
                    Fire(PhotoParameter, 0.25f);
                    Kick(_c.PhotoSquash);
                }

                if (airborne && !_wasAirborne)
                {
                    _peakY = y;
                    Kick(-_c.TakeoffStretch);
                }
                else if (!airborne && _wasAirborne)
                {
                    var fallen = Mathf.Max(0f, _peakY - y);
                    Kick(Mathf.Clamp(fallen * _c.LandSquashPerMeter, _c.LandSquash.x, _c.LandSquash.y));
                }
            }

            if (airborne)
                _peakY = Mathf.Max(_peakY, y);

            animator.SetBool(CarryParameter, carrying);
            animator.SetBool(AimParameter, aiming);
            if (_interactPressed)
            {
                // CamperAnimationCues.RPC_PlayInteract.
                Fire(InteractParameter, 0.3f);
                _interactPressed = false;
            }

            ExpireTriggers();
            UpdateReactions(dt, airborne, carrying || aiming);
            // Carrying stands for a gnome held overhead (the lift scenario), which keeps the body facing the view.
            UpdateFacing(dt, aiming || carrying);
            UpdateArmsLayer(dt);
            UpdateSquash(dt);

            _primed = true;
            _wasCarrying = carrying;
            _wasAirborne = airborne;
            _lastShot = _shot;
            _lastY = y;
        }

        private void UpdateReactions(float dt, bool airborne, bool busyArms)
        {
            var movement = _animator.GetFloat(MovementParameter);
            var stopMovement = Mathf.Min(movement, _animationMovement);
            var grounded = !airborne;

            _sinceRunning = movement > _c.RunMovement ? 0f : _sinceRunning + dt;
            if (movement > _c.RunMovement)
                _skidArmed = true;
            if (_skidArmed && grounded && stopMovement < _c.StopMovement && _sinceRunning < _c.SkidWindow)
            {
                _skidArmed = false;
                Fire(SkidParameter, 0.2f);
                Kick(_c.SkidSquash);
                _skids++;
                if (!busyArms && Roll(_tripSeed, _skids) < _c.TripChance)
                    Fire(TripParameter, 0.3f);
            }
            else if (_sinceRunning >= _c.SkidWindow)
            {
                _skidArmed = false;
            }

            var startMovement = Mathf.Max(movement, _animationMovement);
            if (_lastMovement < 0.03f && startMovement >= 0.03f)
                _leftRestAt = _restTime > _c.DashRest ? Time.time : -1f;
            if (_leftRestAt >= 0f && startMovement > _c.RunMovement)
            {
                if (Time.time - _leftRestAt <= _c.DashWindow && grounded)
                {
                    Fire(DashParameter, 0.2f);
                    Kick(-_c.DashStretch);
                }

                _leftRestAt = -1f;
            }

            _restTime = startMovement < 0.03f ? _restTime + dt : 0f;
            var settled = !_animator.IsInTransition(0) && _animator.GetCurrentAnimatorStateInfo(0).shortNameHash == LocomotionState;
            _settledTime = settled ? _settledTime + dt : 0f;
            var idle = grounded && !busyArms && movement < 0.02f;
            _idleTime = idle ? _idleTime + dt : 0f;
            if (_idleTime > _nextFidget && _settledTime >= _c.FidgetQuietTime)
            {
                _idleTime = 0f;
                _nextFidget = Mathf.Lerp(_c.FidgetRepeat.x, _c.FidgetRepeat.y, (float)_random.NextDouble());
                Fire(FidgetParameter, 0.3f);
            }

            _lastMovement = startMovement;
        }

        private void UpdateArmsLayer(float dt)
        {
            if (_armsLayer < 0)
                return;
            var current = _animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            var next = _animator.IsInTransition(0) ? _animator.GetNextAnimatorStateInfo(0).shortNameHash : 0;
            var yieldArms = IsFullBody(current) || IsFullBody(next);
            _armsWeight = Mathf.MoveTowards(_armsWeight, yieldArms ? 0f : 1f, dt / _c.ArmsYieldTime);
            _animator.SetLayerWeight(_armsLayer, _armsWeight);
        }

        private static bool IsFullBody(int state) => state == TripState || state == GetUpBackState || state == GetUpFrontState;

        private static float Roll(uint seed, uint n)
        {
            var h = seed * 0x9E3779B1u ^ n * 0x85EBCA77u;
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            return (h & 0xFFFFFF) / 16777216f;
        }

        private void Kick(float amount)
        {
            _squash = Mathf.Abs(amount) > Mathf.Abs(_squash) ? amount : _squash + amount * 0.5f;
            _squashVelocity = 0f;
        }

        private void UpdateSquash(float dt)
        {
            var steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.01f), 1, 8);
            var h = dt / steps;
            for (var i = 0; i < steps; i++)
            {
                _squashVelocity += (-_c.SquashStiffness * _squash - _c.SquashDamping * _squashVelocity) * h;
                _squash += _squashVelocity * h;
            }

            if (Mathf.Abs(_squash) < 0.0005f && Mathf.Abs(_squashVelocity) < 0.005f)
                _squash = _squashVelocity = 0f;
            var scale = Vector3.one * (1f + _squash * 0.5f);
            scale[_upAxis] = 1f - _squash;
            _model.localScale = Vector3.Scale(_restScale, scale);
        }

        private void UpdateFacing(float dt, bool keepForward)
        {
            var position = transform.position;
            if (_hasLastPosition)
            {
                var step = position - _lastPosition;
                step.y = 0f;
                var velocity = step.sqrMagnitude < MaxFrameYStep * MaxFrameYStep ? step / dt : Vector3.zero;
                _planarVelocity = Vector3.Lerp(_planarVelocity, velocity, 1f - Mathf.Exp(-dt / _c.FaceVelocitySmoothing));
            }

            _lastPosition = position;
            _hasLastPosition = true;
            var target = 0f;
            if (_c.FaceMovement && !keepForward && _planarVelocity.sqrMagnitude > _c.FaceMinSpeed * _c.FaceMinSpeed)
            {
                var forward = transform.forward;
                forward.y = 0f;
                target = Vector3.SignedAngle(forward, _planarVelocity, Vector3.up);
            }

            _facing = Mathf.MoveTowardsAngle(_facing, target, _c.FaceTurnSpeed * dt);
            _facing = Mathf.DeltaAngle(0f, _facing);
            _model.localRotation = Quaternion.AngleAxis(_facing, Vector3.up) * _restRotation;
        }

        private void Fire(int trigger, float lifetime)
        {
            _animator.ResetTrigger(trigger);
            _animator.SetTrigger(trigger);
            for (var i = 0; i < _pendingTrigger.Length; i++)
            {
                if (_pendingTrigger[i] == 0 || _pendingTrigger[i] == trigger)
                {
                    _pendingTrigger[i] = trigger;
                    _pendingUntil[i] = Time.time + lifetime;
                    return;
                }
            }
        }

        private void ExpireTriggers()
        {
            for (var i = 0; i < _pendingTrigger.Length; i++)
            {
                if (_pendingTrigger[i] != 0 && Time.time >= _pendingUntil[i])
                {
                    _animator.ResetTrigger(_pendingTrigger[i]);
                    _pendingTrigger[i] = 0;
                }
            }
        }
    }
}
#endif
