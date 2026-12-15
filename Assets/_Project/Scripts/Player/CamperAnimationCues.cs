using BetterTogether.Bot;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using Fusion;
using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// Presentation only: drives the camper's cartoon cues from replicated state (no networked state of its own).
    /// - Carry = the camper holds a gnome (GnomeCarrier) or an item (Carryable); its rising edge plays the lift.
    /// - Aim = the gaze is focusing; a new shutter sequence plays the photo. Interact is a stateless event sent by the owner.
    /// - Dash, skid and fidget are read from the Animator parameters the movement already drives (Movement, IsJump), like the
    ///   gnome's GnomeCartoonCues, so the player and the bot camper get them on every peer.
    /// - Squash and stretch: a spring on the model's scale, kicked by take-off, landing (by the height fallen), lift and photo.
    /// - The arms layer (carry, camera, interact) fades out while the whole body tumbles (trip, get-ups, ragdoll), so held
    ///   arms never fight a somersault, and fades back in after.
    /// Late joiners: the first Render primes the edges, so nobody replays a lift or photo that happened before they arrived.
    /// Master change and players leaving do not matter: everything is read from the camper's own replicated state.
    /// </summary>
    public class CamperAnimationCues : NetworkBehaviour
    {
        [Tooltip("Movement component whose visual Animator is driven. Leave empty to use the one on this object.")]
        [SerializeField] private PlayerMovement _movement;

        [Tooltip("Animator to drive when there is no PlayerMovement (the bot camper). Ignored when PlayerMovement is found.")]
        [SerializeField] private Animator _animator;

        [Tooltip("Gnome carrying state. Leave empty to use the one on this object.")]
        [SerializeField] private GnomeCarrier _carrier;

        [Tooltip("Item holding state. Leave empty to use the one on this object.")]
        [SerializeField] private PlayerInteractor _interactor;

        [Tooltip("Camera (gaze) state for the aim and photo poses. Leave empty to use the one on this object.")]
        [SerializeField] private CamperGaze _gaze;

        [Tooltip("Bot camper whose camera flashes play the photo (no gaze on the bot). Leave empty to use the one on this object.")]
        [SerializeField] private CampistaBot _bot;

        [Header("Ground reactions")]
        [Tooltip("Movement value that counts as running (camper tree: walk 0.5, run 1).")]
        [SerializeField, Range(0f, 1f)] private float _runMovement = 0.75f;
        [Tooltip("A run that drops below this Movement within the skid window skids.")]
        [SerializeField, Range(0f, 1f)] private float _stopMovement = 0.1f;
        [Tooltip("Seconds from running to stopped that still count as a sudden stop.")]
        [SerializeField, Min(0.05f)] private float _skidWindow = 0.3f;
        [Tooltip("Seconds at rest before a start counts as a dash.")]
        [SerializeField, Min(0f)] private float _dashRest = 0.6f;
        [Tooltip("A dash must reach running Movement this soon (s) after leaving rest; walking off never dashes.")]
        [SerializeField, Min(0.05f)] private float _dashWindow = 0.2f;
        [Tooltip("Seconds standing still before the camper gets impatient (first time).")]
        [SerializeField, Min(0.5f)] private float _fidgetDelay = 5f;
        [Tooltip("Random wait (s) between later fidgets while still standing.")]
        [SerializeField] private Vector2 _fidgetRepeat = new(7f, 11f);
        [Tooltip("Seconds the body must have been settled in locomotion (no kick, landing, dash, skid, stumble, lift or get-up) before a fidget may play: no impatience right after an action.")]
        [SerializeField, Min(0f)] private float _fidgetQuietTime = 2f;
        [Tooltip("Chance (0-1) that a skid ends in the stumble-and-somersault gag (Tropezon). Presentation only: rolled from the object id and the skid count, so peers that saw the same skids agree.")]
        [SerializeField, Range(0f, 1f)] private float _tripChance = 0.15f;

        [Header("Kick")]
        [Tooltip("Seconds a kick request waits for a state the kick can start from (not in the air, landing, stumbling or getting up). Past it the request is dropped, never queued: a kick asked for mid-landing does not pop out when the landing ends.")]
        [SerializeField, Min(0.02f)] private float _kickTriggerLifetime = 0.1f;

        [Header("Arms layer")]
        [Tooltip("Seconds the arms layer takes to fade out for a full-body gag (trip, get-up) and back in after it.")]
        [SerializeField, Min(0.01f)] private float _armsYieldTime = 0.08f;

        [Header("Squash and stretch")]
        [Tooltip("Spring stiffness of the squash (higher = faster wobble).")]
        [SerializeField, Min(1f)] private float _squashStiffness = 260f;
        [Tooltip("Spring damping of the squash (lower = more jiggle).")]
        [SerializeField, Min(0f)] private float _squashDamping = 10f;
        [Tooltip("Stretch on take-off (negative squash).")]
        [SerializeField, Range(0f, 0.4f)] private float _takeoffStretch = 0.22f;
        [Tooltip("Landing squash per metre fallen from the top of the jump.")]
        [SerializeField, Min(0f)] private float _landSquashPerMeter = 0.22f;
        [Tooltip("Landing squash range (min for a hop, max for a big fall).")]
        [SerializeField] private Vector2 _landSquash = new(0.15f, 0.38f);
        [Tooltip("Squash when lifting a load (the effort).")]
        [SerializeField, Range(0f, 0.4f)] private float _liftSquash = 0.18f;
        [Tooltip("Squash when the heels dig in on a skid.")]
        [SerializeField, Range(0f, 0.4f)] private float _skidSquash = 0.15f;
        [Tooltip("Stretch when bolting off on a dash.")]
        [SerializeField, Range(0f, 0.4f)] private float _dashStretch = 0.15f;
        [Tooltip("Squash of the camera's recoil on a photo.")]
        [SerializeField, Range(0f, 0.4f)] private float _photoSquash = 0.07f;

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
        private static readonly int MovementParameter = Animator.StringToHash("Movement");
        private static readonly int JumpParameter = Animator.StringToHash("IsJump");
        // The hub every reaction hands back to.
        private static readonly int LocomotionState = Animator.StringToHash("Locomocion");
        // Full-body states the arms layer yields to.
        private static readonly int TripState = Animator.StringToHash("Tropezon");
        private static readonly int GetUpBackState = Animator.StringToHash("LevantarseEspalda");
        private static readonly int GetUpFrontState = Animator.StringToHash("LevantarseBarriga");

        [Header("Facing the way he walks")]
        [Tooltip("Turn the model towards where the camper walks (strafing and walking back), instead of sliding sideways facing the camera.")]
        [SerializeField] private bool _faceMovement = true;
        [Tooltip("Ground speed (m/s) above which the model turns towards the walking direction; below it, it turns back to the view.")]
        [SerializeField, Min(0f)] private float _faceMinSpeed = 0.6f;
        [Tooltip("How fast the model turns (degrees per second).")]
        [SerializeField, Min(1f)] private float _faceTurnSpeed = 720f;
        [Tooltip("Smoothing time (s) of the measured walking velocity, so network corrections do not twitch the body.")]
        [SerializeField, Min(0.01f)] private float _faceVelocitySmoothing = 0.08f;

        // A presented Y step bigger than this in one frame is a teleport or a correction, not a fall.
        private const float MaxFrameYStep = 1.5f;

        private bool _isSpawned;
        private bool _primed;
        private bool _wasCarrying;
        private bool _wasAirborne;
        private byte _lastShot;
        private Animator _checkedAnimator;
        private bool _hasParameters;
        private bool _hasReactions;
        private bool _hasTrip;
        private uint _skids;

        private float _lastMovement, _sinceRunning = 100f, _restTime, _idleTime, _nextFidget, _leftRestAt = -1f, _settledTime;
        private bool _skidArmed;
        private float _peakY, _lastY;

        private CamperRagdoll _ragdoll;
        private bool _wasRagdolled;
        private int _armsLayer = -1;
        private float _armsWeight = 1f;

        private Transform _model;
        private Vector3 _restScale;
        private Quaternion _restRotation = Quaternion.identity;
        private float _facing;
        private Vector3 _lastPosition;
        private Vector3 _planarVelocity;
        private bool _hasLastPosition;
        private int _upAxis = 1;
        private float _squash, _squashVelocity;

        // One slot per trigger of the controller (sized in UsableAnimator; 16 until then, the controller has 8).
        private int[] _pendingTrigger = new int[16];
        private float[] _pendingUntil = new float[16];
        private bool _warnedPendingFull;

        private void Awake()
        {
            if (_movement == null)
                _movement = GetComponent<PlayerMovement>();
            if (_carrier == null)
                _carrier = GetComponent<GnomeCarrier>();
            if (_interactor == null)
                _interactor = GetComponent<PlayerInteractor>();
            if (_gaze == null)
                _gaze = GetComponent<CamperGaze>();
            if (_bot == null)
                _bot = GetComponent<CampistaBot>();
            _ragdoll = GetComponent<CamperRagdoll>();
        }

        /// <summary>
        /// Presentation: degrees the model is turned from the root's yaw towards where the camper walks. Held items are drawn
        /// turned by the same angle so they stay in the hands. 0 before Spawned.
        /// </summary>
        public float FacingOffset => _isSpawned ? _facing : 0f;

        public override void Spawned()
        {
            _isSpawned = true;
            _hasLastPosition = false;
            _primed = false;
            _nextFidget = _fidgetDelay;
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _isSpawned = false;
            ResetScale();
        }

        private void OnDisable() => ResetScale();

        public override void Render()
        {
            if (!_isSpawned)
                return;

            var animator = UsableAnimator();
            if (animator == null)
                return;

            var dt = Time.deltaTime;
            var carrying = (_carrier != null && _carrier.IsCarrying) || (_interactor != null && _interactor.Carried != null);
            var aiming = _gaze != null && _gaze.Focusing;
            var shot = _gaze != null ? _gaze.ShotSeq : _bot != null ? _bot.FlashSeq : (byte)0;
            var airborne = animator.GetBool(JumpParameter);
            var y = transform.position.y;
            if (!_primed || Mathf.Abs(y - _lastY) > MaxFrameYStep)
                _peakY = y;

            if (_primed)
            {
                if (carrying && !_wasCarrying)
                {
                    Fire(animator, LiftParameter, 0.25f);
                    Kick(_liftSquash);
                }

                if (shot != _lastShot)
                {
                    Fire(animator, PhotoParameter, 0.25f);
                    Kick(_photoSquash);
                }

                if (airborne && !_wasAirborne)
                {
                    _peakY = y;
                    Kick(-_takeoffStretch);
                }
                else if (!airborne && _wasAirborne)
                {
                    var fallen = Mathf.Max(0f, _peakY - y);
                    Kick(Mathf.Clamp(fallen * _landSquashPerMeter, _landSquash.x, _landSquash.y));
                }
            }

            if (airborne)
                _peakY = Mathf.Max(_peakY, y);

            animator.SetBool(CarryParameter, carrying);
            animator.SetBool(AimParameter, aiming);
            ExpireTriggers(animator);
            if (_hasReactions)
                UpdateReactions(animator, dt, airborne, carrying || aiming);

            // The ragdoll owns the skeleton while active; when it lets go, pop up with a stretch.
            var ragdolled = _ragdoll != null && _ragdoll.IsActive;
            UpdateFacing(dt, aiming || (_carrier != null && _carrier.IsCarrying), ragdolled);
            UpdateArmsLayer(animator, dt, ragdolled);
            if (ragdolled)
                _squash = _squashVelocity = 0f;
            else
            {
                if (_wasRagdolled)
                    Kick(-_takeoffStretch);
                UpdateSquash(dt);
            }

            _wasRagdolled = ragdolled;
            _primed = true;
            _wasCarrying = carrying;
            _wasAirborne = airborne;
            _lastShot = shot;
            _lastY = y;
        }

        /// <summary>
        /// Every peer (from PlayerMovement's kick RPC): asks the body layer for the kick. Expires like the other triggers, so
        /// a kick asked for where it can't start (air, landing, stumble, get-up) is lost instead of playing late.
        /// Returns false when this camper's Animator can't take it (no camper controller, or disabled by the ragdoll).
        /// </summary>
        public bool PlayKick()
        {
            if (!_isSpawned)
                return false;
            var animator = UsableAnimator();
            if (animator == null)
                return false;
            Fire(animator, KickParameter, _kickTriggerLifetime);
            return true;
        }

        /// <summary>Owner only: plays the interact jab on every client (stateless presentation, like the kick).</summary>
        public void PlayInteract()
        {
            if (_isSpawned && HasStateAuthority)
                RPC_PlayInteract();
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlayInteract()
        {
            // Expires like the others: a jab that can't play now (carrying, mid-photo) must not pop up seconds later.
            var animator = UsableAnimator();
            if (animator != null)
                Fire(animator, InteractParameter, 0.3f);
        }

        // Dash from a real rest, skid when a run stops dead, fidget after standing around: all from Movement / IsJump.
        private void UpdateReactions(Animator animator, float dt, bool airborne, bool busyArms)
        {
            var movement = animator.GetFloat(MovementParameter);
            // The undamped target (player camper) lets the skid start the frame the stick is released.
            var stopMovement = _movement != null ? Mathf.Min(movement, _movement.MovementTarget) : movement;
            var grounded = !airborne;

            _sinceRunning = movement > _runMovement ? 0f : _sinceRunning + dt;
            if (movement > _runMovement)
                _skidArmed = true;
            if (_skidArmed && grounded && stopMovement < _stopMovement && _sinceRunning < _skidWindow)
            {
                _skidArmed = false;
                Fire(animator, SkidParameter, 0.2f);
                Kick(_skidSquash);
                // Not while carrying or aiming: the gag needs both arms.
                _skids++;
                if (_hasTrip && !busyArms && Roll(Object.Id.Raw, _skids) < _tripChance)
                    Fire(animator, TripParameter, 0.3f);
            }
            else if (_sinceRunning >= _skidWindow)
            {
                _skidArmed = false;
            }

            // Dash from the undamped target too: the damped value takes a while to reach running speed.
            var startMovement = _movement != null ? Mathf.Max(movement, _movement.MovementTarget) : movement;
            if (_lastMovement < 0.03f && startMovement >= 0.03f)
                _leftRestAt = _restTime > _dashRest ? Time.time : -1f;
            if (_leftRestAt >= 0f && startMovement > _runMovement)
            {
                if (Time.time - _leftRestAt <= _dashWindow && grounded)
                {
                    Fire(animator, DashParameter, 0.2f);
                    Kick(-_dashStretch);
                }
                _leftRestAt = -1f;
            }

            _restTime = startMovement < 0.03f ? _restTime + dt : 0f;

            // Time settled in locomotion: any kick, landing, reaction, lift or get-up (or a blend into one) restarts it.
            var settled = !animator.IsInTransition(0) && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == LocomotionState;
            _settledTime = settled ? _settledTime + dt : 0f;

            var idle = grounded && !busyArms && movement < 0.02f;
            _idleTime = idle ? _idleTime + dt : 0f;
            if (_idleTime > _nextFidget && _settledTime >= _fidgetQuietTime)
            {
                _idleTime = 0f;
                _nextFidget = Random.Range(_fidgetRepeat.x, _fidgetRepeat.y);
                Fire(animator, FidgetParameter, 0.3f);
            }

            _lastMovement = startMovement;
        }

        // The arms layer overrides arms, spine and head: it steps aside while the body layer tumbles. Instantly under the
        // ragdoll (the get-up blend starts from the rag's own arms), eased otherwise.
        private void UpdateArmsLayer(Animator animator, float dt, bool ragdolled)
        {
            if (_armsLayer < 0)
                return;
            var current = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            var next = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0).shortNameHash : 0;
            var yieldArms = ragdolled || IsFullBody(current) || IsFullBody(next);
            _armsWeight = ragdolled ? 0f : Mathf.MoveTowards(_armsWeight, yieldArms ? 0f : 1f, dt / _armsYieldTime);
            animator.SetLayerWeight(_armsLayer, _armsWeight);
        }

        private static bool IsFullBody(int state) => state == TripState || state == GetUpBackState || state == GetUpFrontState;

        // Deterministic 0-1 value per (object, n): the same on every peer, unlike Random.
        private static float Roll(uint seed, uint n)
        {
            var h = seed * 0x9E3779B1u ^ n * 0x85EBCA77u;
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            return (h & 0xFFFFFF) / 16777216f;
        }

        // ---- Squash and stretch (positive = squashed, negative = stretched; volume roughly kept)

        private void Kick(float amount)
        {
            // Snap to the extreme, then let the spring wobble back: reads as a hit, not as an ease.
            _squash = Mathf.Abs(amount) > Mathf.Abs(_squash) ? amount : _squash + amount * 0.5f;
            _squashVelocity = 0f;
        }

        private void UpdateSquash(float dt)
        {
            if (_model == null)
                return;

            if (dt > 0f)
            {
                // Semi-implicit Euler, sub-stepped so low frame rates don't explode the spring.
                var steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.01f), 1, 8);
                var h = dt / steps;
                for (var i = 0; i < steps; i++)
                {
                    _squashVelocity += (-_squashStiffness * _squash - _squashDamping * _squashVelocity) * h;
                    _squash += _squashVelocity * h;
                }
            }

            if (Mathf.Abs(_squash) < 0.0005f && Mathf.Abs(_squashVelocity) < 0.005f)
                _squash = _squashVelocity = 0f;

            var scale = Vector3.one * (1f + _squash * 0.5f);
            scale[_upAxis] = 1f - _squash;
            _model.localScale = Vector3.Scale(_restScale, scale);
        }

        private void ResetScale()
        {
            _squash = _squashVelocity = 0f;
            _facing = 0f;
            if (_model != null)
            {
                _model.localScale = _restScale;
                _model.localRotation = _restRotation;
            }
        }

        // Turns the model towards the measured ground velocity (every peer, from the presented position: no network state).
        // Aiming the camera and holding a gnome overhead keep the body facing the view.
        private void UpdateFacing(float dt, bool keepForward, bool frozen)
        {
            if (_model == null || dt <= 0f)
                return;

            var position = transform.position;
            if (_hasLastPosition)
            {
                var step = position - _lastPosition;
                step.y = 0f;
                // A teleport or a big correction is not walking.
                var velocity = step.sqrMagnitude < MaxFrameYStep * MaxFrameYStep ? step / dt : Vector3.zero;
                _planarVelocity = Vector3.Lerp(_planarVelocity, velocity, 1f - Mathf.Exp(-dt / _faceVelocitySmoothing));
            }

            _lastPosition = position;
            _hasLastPosition = true;
            if (frozen)
                return;

            var target = 0f;
            if (_faceMovement && !keepForward && _planarVelocity.sqrMagnitude > _faceMinSpeed * _faceMinSpeed)
            {
                var forward = transform.forward;
                forward.y = 0f;
                target = Vector3.SignedAngle(forward, _planarVelocity, Vector3.up);
            }

            _facing = Mathf.MoveTowardsAngle(_facing, target, _faceTurnSpeed * dt);
            _facing = Mathf.DeltaAngle(0f, _facing);
            _model.localRotation = Quaternion.AngleAxis(_facing, Vector3.up) * _restRotation;
        }

        // ---- Triggers that only fire from locomotion are cleared shortly after, so a stale one never plays later.

        private void Fire(Animator animator, int trigger, float lifetime)
        {
            animator.ResetTrigger(trigger);
            animator.SetTrigger(trigger);
            for (var i = 0; i < _pendingTrigger.Length; i++)
            {
                if (_pendingTrigger[i] == 0 || _pendingTrigger[i] == trigger)
                {
                    _pendingTrigger[i] = trigger;
                    _pendingUntil[i] = Time.time + lifetime;
                    return;
                }
            }

            // No slot: this trigger would never expire. Can't happen while the slots match the controller's triggers.
            if (!_warnedPendingFull)
            {
                _warnedPendingFull = true;
                Debug.LogWarning($"[CamperAnimationCues] {name}: no free slot to expire trigger {trigger}; it will stay set until consumed.", this);
            }
        }

        private void ExpireTriggers(Animator animator)
        {
            for (var i = 0; i < _pendingTrigger.Length; i++)
            {
                if (_pendingTrigger[i] != 0 && Time.time >= _pendingUntil[i])
                {
                    animator.ResetTrigger(_pendingTrigger[i]);
                    _pendingTrigger[i] = 0;
                }
            }
        }

        // The controller is checked once per Animator (the parameter list allocates), so older controllers are left alone.
        private Animator UsableAnimator()
        {
            var animator = _movement != null ? _movement.VisualAnimator : _animator;
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
                return null;

            if (animator != _checkedAnimator)
            {
                ResetScale();
                _checkedAnimator = animator;
                _hasParameters = false;
                _hasReactions = false;
                _hasTrip = false;
                var triggers = 0;
                foreach (var parameter in animator.parameters)
                {
                    if (parameter.type == AnimatorControllerParameterType.Trigger)
                        triggers++;
                    if (parameter.nameHash == CarryParameter)
                        _hasParameters = true;
                    if (parameter.nameHash == SkidParameter)
                        _hasReactions = true;
                    if (parameter.nameHash == TripParameter)
                        _hasTrip = true;
                }

                // Once per Animator, never per frame: room for every trigger, plus headroom.
                if (_pendingTrigger.Length < triggers)
                {
                    _pendingTrigger = new int[triggers + 4];
                    _pendingUntil = new float[triggers + 4];
                }

                for (var i = 0; i < _pendingTrigger.Length; i++)
                    _pendingTrigger[i] = 0;
                _armsLayer = animator.GetLayerIndex("Brazos");
                _armsWeight = 1f;
                _model = animator.transform;
                _restScale = _model.localScale;
                _restRotation = _model.localRotation;
                _facing = 0f;
                var localUp = Quaternion.Inverse(_model.rotation) * Vector3.up;
                var ax = Mathf.Abs(localUp.x);
                var ay = Mathf.Abs(localUp.y);
                var az = Mathf.Abs(localUp.z);
                _upAxis = ax > ay ? (ax > az ? 0 : 2) : (ay > az ? 1 : 2);
            }

            return _hasParameters ? animator : null;
        }
    }
}
