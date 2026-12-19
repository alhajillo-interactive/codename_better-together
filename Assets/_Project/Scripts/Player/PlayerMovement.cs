using BetterTogether.Audio;
using BetterTogether.Combat;
using BetterTogether.Diagnostics;
using BetterTogether.Environment;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Match;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.Player
{
    /// <summary>
    /// First-person walk/sprint/jump on a CharacterController. Shared mode: only the state authority
    /// simulates; NetworkTransform replicates the result. All tuning lives on the prefab so it can be reused per role.
    /// Walking, sprinting and jumping are locked while <see cref="MatchManager.AllowsMovement"/> is false.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : NetworkBehaviour
    {
        [SerializeField] private float _walkSpeed = 2f;
        [SerializeField] private float _sprintSpeed = 3.5f;
        [SerializeField] private float _jumpHeight = 0.5f;
        [SerializeField] private float _gravity = -20f;
        [Header("Jump feel")]
        [Tooltip("Seconds after leaving the ground (without jumping) during which a jump is still allowed.")]
        [SerializeField, Min(0f)] private float _coyoteTime = 0.12f;
        [Tooltip("Seconds a jump press made in the air is remembered and executed on landing.")]
        [SerializeField, Min(0f)] private float _jumpBuffer = 0.12f;
        [Tooltip("Horizontal speed (m/s) at which a player standing on top of another player is pushed off.")]
        [SerializeField, Min(0f)] private float _slideOffSpeed = 2.5f;
        [Tooltip("Speed multiplier while this player and another gnome carry a heavy item together.")]
        [SerializeField, Range(0.1f, 1f)] private float _pairCarrySpeedMultiplier = 0.7f;
        [Tooltip("Speed multiplier while carrying any item (a stone, an apple...). Slower carries (in pairs, the heavy repair items) keep their own, slower speed.")]
        [SerializeField, Range(0.1f, 1f)] private float _carrySpeedMultiplier = 0.85f;
        [Tooltip("Share of the walking speed while aiming a throw (right button held): the player can still move, much slower, and " +
                 "cannot sprint. 0 = stands still while aiming.")]
        [SerializeField, Range(0f, 1f)] private float _aimMoveMultiplier = 0.3f;
        [Header("Kick")]
        [Tooltip("Speed multiplier during the camper's kick: 0 = he plants himself (wind-up and strike) instead of sliding on the planted foot.")]
        [SerializeField, Range(0f, 1f)] private float _kickSpeedMultiplier = 0f;
        [Tooltip("Seconds the kick keeps the camper planted: wind-up and strike of the kick clip (Campista_Patada: strike at 0.12 s, extreme pose held to ~0.45 s).")]
        [SerializeField, Min(0f)] private float _kickSlowTime = 0.7f;
        [Tooltip("Seconds to ease back to full speed after the planted part of the kick (the step back of the clip).")]
        [SerializeField, Min(0.01f)] private float _kickRecoverTime = 0.15f;
        [Header("Crouch")]
        [Tooltip("Camper: CharacterController height while crouched (m, world units).")]
        [SerializeField, Min(0.1f)] private float _camperCrouchHeight = 1f;
        [Tooltip("Gnome: CharacterController height while crouched (m, world units). Must fit under the 0.3 m gaps.")]
        [SerializeField, Min(0.1f)] private float _gnomeCrouchHeight = 0.22f;
        [Tooltip("Camper: walk speed multiplier while crouched.")]
        [SerializeField, Range(0.1f, 1f)] private float _camperCrouchSpeed = 0.5f;
        [Tooltip("Gnome: walk speed multiplier while crouched.")]
        [SerializeField, Range(0.1f, 1f)] private float _gnomeCrouchSpeed = 0.6f;
        [Tooltip("Camper: eye height above the feet while crouched (m, world units).")]
        [SerializeField, Min(0.05f)] private float _camperCrouchEyeHeight = 0.9f;
        [Tooltip("Gnome: eye height above the feet while crouched (m, world units).")]
        [SerializeField, Min(0.05f)] private float _gnomeCrouchEyeHeight = 0.18f;
        [Tooltip("Layers that block standing up. Camper: Environment + GnomeOnly. Gnome: Environment. Empty = chosen by role in Awake.")]
        [SerializeField] private LayerMask _standUpMask;
        [Header("Animation")]
        [Tooltip("Animator on the visual child (Mesh). Leave empty to find it automatically.")]
        [SerializeField] private Animator _animator;
        [Tooltip("Seconds the Movement parameter takes to follow a speed-up (smooths walk into run).")]
        [SerializeField, Min(0f)] private float _movementDampUp = 0.1f;
        [Tooltip("Seconds the Movement parameter takes to follow a slow-down. Short, so stopping reads at once.")]
        [SerializeField, Min(0f)] private float _movementDampDown = 0.04f;
        [Header("Landing")]
        [Tooltip("Local player only: fall speed (m/s) at touchdown above which the camera gets a landing bump.")]
        [SerializeField, Min(0f)] private float _landPunchMinSpeed = 5.5f;
        [Tooltip("Local player only: fall speed (m/s) at which the landing bump reaches its maximum.")]
        [SerializeField, Min(0.1f)] private float _landPunchMaxSpeed = 9f;
        [Tooltip("Seconds over which the presented vertical speed (Animator VerticalSpeed) is smoothed.")]
        [SerializeField, Min(0.001f)] private float _verticalSpeedSmoothing = 0.1f;
        [Tooltip("Heard by everyone at the feet on touchdown after a fall above the minimum punch speed. May be empty (silence).")]
        [SerializeField] private SoundCue _landSfx;
        [Header("Sound")]
        [Tooltip("Swing of the camper's kick, heard by everyone even when it misses.")]
        [SerializeField] private SoundCue _kickSwingSfx;
        [Tooltip("Gnome: its own jump, heard only by the player who jumps. May be empty.")]
        [SerializeField] private SoundCue _jumpSfx;
        [Tooltip("Gnome: a partner throws it from the tower (heard by everyone near). May be empty.")]
        [SerializeField] private SoundCue _thrownSfx;
        [Header("Heavy carry (items that need two gnomes)")]
        [Tooltip("Pair carry, gnome who turns: degrees per second the gnome orbits the leader while A/D is held.")]
        [SerializeField, Min(1f)] private float _pairTurnSpeed = 90f;
        [Tooltip("Pair carry, gnome who turns: fraction of the item's max gnome span kept as the orbit radius, so the pair stays clear of the drop distance.")]
        [SerializeField, Range(0.3f, 1f)] private float _pairSpanLimit = 0.9f;
        [Tooltip("Pair carry, gnome who turns: top speed (m/s) used to reach the orbit point.")]
        [SerializeField, Min(0.1f)] private float _pairTurnMaxSpeed = 3.5f;
        [Tooltip("Lone gnome holding a heavy item: metres the item's visual is tugged towards the pushed direction (local drawing only).")]
        [SerializeField, Min(0f)] private float _strainPull = 0.08f;
        [Tooltip("Lone gnome holding a heavy item: tremor amplitude in metres while straining.")]
        [SerializeField, Min(0f)] private float _strainShake = 0.015f;
        [Tooltip("Lone gnome holding a heavy item: tremor frequency in Hz.")]
        [SerializeField, Min(0.1f)] private float _strainShakeHz = 14f;
        [Tooltip("Heard by the straining gnome at the item. May be empty (silence).")]
        [SerializeField] private SoundCue _strainSfx;
        [Tooltip("Minimum seconds between two strain sounds.")]
        [SerializeField, Min(0.1f)] private float _strainSfxInterval = 0.7f;
        [Tooltip("Seconds the too-heavy hint stays on screen after the last push.")]
        [SerializeField, Min(0f)] private float _strainHintSeconds = 3f;
        [Header("Water")]
        [Tooltip("Camper: walk speed multiplier once the water is wading deep (interpolated from dry up to the wading depth).")]
        [SerializeField, Range(0.1f, 1f)] private float _wadeSpeedMultiplier = 0.6f;
        [Tooltip("Camper: depth under the feet (m) at which the full wading slowdown applies.")]
        [SerializeField, Min(0.01f)] private float _wadeDepth = 0.25f;
        [Tooltip("Gnome: depth under the feet (m) above which the gnome floats instead of walking on the bottom.")]
        [SerializeField, Min(0f)] private float _floatDepth = 0.3f;
        [Tooltip("Gnome: how far below the water surface (m) the feet float.")]
        [SerializeField, Min(0f)] private float _floatDraft = 0.18f;
        [Tooltip("Gnome: spring towards the floating height (1/s of height error to vertical speed).")]
        [SerializeField, Min(0.1f)] private float _floatSpring = 6f;
        [Tooltip("Gnome: top vertical speed (m/s) of the float spring.")]
        [SerializeField, Min(0.1f)] private float _floatMaxSpeed = 2f;
        [Tooltip("Gnome: how fast the vertical speed follows the spring (m/s per second); keeps the bobbing soft, with no steps.")]
        [SerializeField, Min(0.1f)] private float _floatAcceleration = 25f;
        [Tooltip("Gnome: walk speed multiplier while floating (no sprint).")]
        [SerializeField, Range(0.1f, 1f)] private float _swimSpeedMultiplier = 0.7f;
        [Tooltip("Gnome: jump height multiplier when jumping off the water.")]
        [SerializeField, Range(0.1f, 1f)] private float _swimJumpMultiplier = 0.6f;
        [Header("Knockback")]
        [Tooltip("How fast knockback slows down while airborne (m/s per second).")]
        [SerializeField] private float _knockbackAirDrag = 1.5f;
        [Tooltip("How fast knockback slows down once landed (m/s per second).")]
        [SerializeField] private float _knockbackGroundDrag = 12f;

        private CharacterController _controller;
        private NetworkTransform _networkTransform;
        private Vector3 _knockback;
        private float _stunTimer;
        private float _kickSlowTimer; // Owner only: counts down from _kickSlowTime + _kickRecoverTime when the camper kicks.
        private InputAction _jump;
        private Kickable _kickable;
        private Petrifiable _petrifiable;
        private float _verticalVelocity;
        // Owner only, local simulation state (never replicated): remaining seconds of the buffered press / coyote window.
        private float _jumpBufferTimer;
        private float _coyoteTimer;
        // Set from OnControllerColliderHit during Move: standing on another player's capsule instead of real ground.
        private bool _onPlayerThisMove;
        private bool _onPlayerLastMove;
        // Owner only, set during Move: the launch pad landed on this tick.
        private LaunchPad _landedPad;
        // Same, for real ground (anything but another player) under the feet: only slide when the other player is the sole support.
        private bool _groundThisMove;
        private bool _groundLastMove;
        private Vector3 _otherPlayerPosition;
        private bool _isRiding;
        private bool _isCaptured;
        private bool _isSpawned;
        // Owner only, local simulation state: floating gnome, and the jump that leaves the surface (gravity stays normal until it falls back).
        private bool _floating;
        private bool _swimJumped;
        private GnomeStack _stack;
        private float _standHeight;
        private float _standRadius;
        private Vector3 _standCenter;
        private bool _appliedCrouch;
        private bool _hasCrouchParameter;
        private bool _hasCadenceParameter;

        [Tooltip("Camper locomotion: legs play at the body's real speed so planted feet don't skate (needs PasoVelocidad).")]
        [SerializeField] private LocomotionCadence _cadence = LocomotionCadence.Default;
        private bool _hasLandingParameters;
        // Presentation only (every peer, never networked): vertical speed derived from the presented position.
        private bool _hasPresentedY;
        private float _presentedY;
        private float _presentedVerticalSpeed;
        private float _peakFallSpeed;
        private bool _wasAirborne;
        private const float MaxFrameYStep = 3f;
        private float _crouchStartTime;
        private readonly Collider[] _standUpHits = new Collider[8];
        private int _standUpPlayersMask;

        // Heavy carry, owner only. Never networked: the item pose is derived from the replicated positions of the carriers.
        private enum HeavyMode : byte { None, Anchored, Turn }
        private HeavyMode _heavyMode;
        private Vector3 _heavyVelocity;
        private bool _turnReady;
        private float _turnAngle;
        private float _turnSpan;
        private bool _leading;
        private bool _straining;
        private Vector3 _strainDirection;
        private float _strainSeconds;
        private float _lastStrainTime = -100f;
        private Carryable _strainItem;
        private float _strainBlend;
        private float _nextStrainSfx;
        private const float TurnResyncDistance = 0.25f;

        private static readonly int MovementParameter = Animator.StringToHash("Movement");
        private static readonly int JumpParameter = Animator.StringToHash("IsJump");
        private static readonly int StunParameter = Animator.StringToHash("IsStun");
        private static readonly int StatueParameter = Animator.StringToHash("IsStatue");
        private static readonly int DancingParameter = Animator.StringToHash("IsDancing");
        private static readonly int VerticalSpeedParameter = Animator.StringToHash("VerticalSpeed");
        private static readonly int KickParameter = Animator.StringToHash("Kick");
        private static readonly int CrouchParameter = Animator.StringToHash("Crouch");
        private static readonly int BoostParameter = Animator.StringToHash("Boost");
        private static readonly int ThrowParameter = Animator.StringToHash("Throw");
        private static readonly int ThrownParameter = Animator.StringToHash("Thrown");
        private static readonly int TowerBaseParameter = Animator.StringToHash("TowerBase");
        private static readonly int TowerTopParameter = Animator.StringToHash("TowerTop");
        private static readonly int TauntParameter = Animator.StringToHash("Taunt");
        private static readonly int TauntMirrorParameter = Animator.StringToHash("TauntMirror");
        private static readonly int TowerLoadParameter = Animator.StringToHash("TowerLoad");
        // Social gestures (B4.3), indexed by CoopGesture - FirstSocialGesture.
        private static readonly int[] SocialGestureParameters =
        {
            Animator.StringToHash("HighFive"), Animator.StringToHash("NodPoint"), Animator.StringToHash("CoverFace"),
            Animator.StringToHash("ShakeFist"), Animator.StringToHash("Stiff"), Animator.StringToHash("WagFinger"),
            Animator.StringToHash("Shrug"), Animator.StringToHash("Giddyup"), Animator.StringToHash("PullUp"),
            Animator.StringToHash("PulledUp"),
        };
        private const CoopGesture FirstSocialGesture = CoopGesture.HighFive;
        private uint _socialGestureMask; // bit i set when the animator has SocialGestureParameters[i]
        private bool _hasTauntMirrorParameter;
        private bool _hasTowerLoadParameter;
        private bool _hasCoopParameters;
        private bool _hasTauntParameter;
        private float _thrownPoseUntil;
        private const float ThrownPoseMinimum = 0.35f;

        /// <summary>Raised on every peer at the start of a cooperative gesture RPC (the master's bot intent reader listens). Presentation unaffected.</summary>
        public static event System.Action<PlayerMovement, CoopGesture> GestureSeen;

        /// <summary>
        /// One-shot gestures of the gnome (V2): played on every client, no state. Append only (the byte goes over the wire).
        /// Giddyup only plays while riding another gnome (GnomeStack.IsRiding). PullUp (the gnome on the ledge) and PulledUp (the
        /// one below) share their yank moment (GnomeAnimationTimings.PullUpYank) and are not cut short by moving.
        /// </summary>
        public enum CoopGesture : byte { Boost, Throw, Thrown, Taunt, HighFive, NodPoint, CoverFace, ShakeFist, Stiff, WagFinger, Shrug, Giddyup, PullUp, PulledUp, Laugh }

        /// <summary>
        /// Local owner only: the dance picked on the emote wheel stays on until the gnome moves (read by <see cref="HumanMoveIntent"/>). Not
        /// networked: the dance itself replicates through the animation state.
        /// </summary>
        public bool DanceLatched { get; set; }

        /// <summary>
        /// Local owner only: "Estatua" picked on the emote wheel keeps the gnome crouched (read by <see cref="HumanMoveIntent"/>) so
        /// <see cref="GardenDisguise"/> turns it into an ornament. Moving, jumping or the disguise ending clears it. Not networked: the crouch
        /// and the disguise replicate on their own.
        /// </summary>
        public bool StatueLatched { get; set; }

        [Networked] private float AnimationMovement { get; set; }
        [Networked] private NetworkBool AnimationJump { get; set; }
        [Networked] private NetworkBool AnimationDancing { get; set; }

        /// <summary>Replicated: this gnome is dancing (read-only, for the bots' intent reader).</summary>
        public bool IsDancing => _isSpawned && AnimationDancing;
        // Written only by the owner in FixedUpdateNetwork; everyone reads it through IsCrouching.
        [Networked] private NetworkBool Crouching { get; set; }

        private PlayerInteractor _interactor;
        private GnomeCartoonCues _cartoonCues;
        private CamperKick _camperKick;
        private CamperAnimationCues _animationCues;
        private GardenDisguise _disguise;
        private Carryable _heldItem;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _character = GetComponent<PlayerCharacter>();
            _networkTransform = GetComponent<NetworkTransform>();
            _kickable = GetComponent<Kickable>();
            _petrifiable = GetComponent<Petrifiable>();
            TryGetComponent(out _stack);
            TryGetComponent(out _interactor);
            TryGetComponent(out _camperKick);
            TryGetComponent(out _animationCues);
            TryGetComponent(out _disguise);
            _standHeight = _controller.height;
            _standRadius = _controller.radius;
            _standCenter = _controller.center;
            if (_standUpMask.value == 0)
                _standUpMask = _petrifiable != null
                    ? LayerMask.GetMask("Environment")
                    : LayerMask.GetMask("Environment", "GnomeOnly");
            _standUpPlayersMask = LayerMask.GetMask("Player", "Gnome");
            if (_animator == null)
                _animator = FindUsableAnimator();
        }

        public override void Spawned()
        {
            _isSpawned = true;
            _hasPresentedY = false;
            _presentedVerticalSpeed = 0f;
            _peakFallSpeed = 0f;
            _wasAirborne = false;
            _hasCrouchParameter = HasAnimatorParameter(CrouchParameter);
            _hasCadenceParameter = HasAnimatorParameter(LocomotionCadence.SpeedParameter, AnimatorControllerParameterType.Float);
            _hasLandingParameters = HasAnimatorParameter(VerticalSpeedParameter, AnimatorControllerParameterType.Float);
            _hasCoopParameters = HasAnimatorParameter(TowerBaseParameter) && HasAnimatorParameter(TowerTopParameter) &&
                HasAnimatorParameter(BoostParameter, AnimatorControllerParameterType.Trigger) &&
                HasAnimatorParameter(ThrowParameter, AnimatorControllerParameterType.Trigger) &&
                HasAnimatorParameter(ThrownParameter, AnimatorControllerParameterType.Trigger);
            _hasTauntParameter = HasAnimatorParameter(TauntParameter, AnimatorControllerParameterType.Trigger);
            _hasTauntMirrorParameter = HasAnimatorParameter(TauntMirrorParameter, AnimatorControllerParameterType.Trigger);
            _hasTowerLoadParameter = HasAnimatorParameter(TowerLoadParameter, AnimatorControllerParameterType.Float);
            _socialGestureMask = 0u;
            for (var i = 0; i < SocialGestureParameters.Length; i++)
            {
                if (HasAnimatorParameter(SocialGestureParameters[i], AnimatorControllerParameterType.Trigger))
                    _socialGestureMask |= 1u << i;
            }

            ApplyCrouchShape(Crouching);

            if (!HasStateAuthority)
                return;

            if (_character != null && _character.IsLocalHuman)
            {
                var actions = InputSystem.actions;
                _jump = actions.FindAction("Player/Jump");
                IntentSource = new HumanMoveIntent(this, actions.FindAction("Player/Move"), actions.FindAction("Player/Sprint"),
                    actions.FindAction("Player/Crouch"), actions.FindAction("Player/Dance"));
            }
            else
            {
                // A bot: no keyboard, no camera. Its spawner (or brain) may replace this empty source.
                IntentSource ??= new BetterTogether.Bot.BotMoveIntent();
            }
        }

        /// <summary>Owner only: where the movement intent comes from. A person's keyboard, or a bot's brain.</summary>
        public IMoveIntentSource IntentSource { get; set; }

        private PlayerCharacter _character;
        // Owner only, local: a jump happened this tick; Render plays its sound (presentation stays out of the simulation).
        private bool _jumpSoundPending;
        private bool IsLocalPlayer => _character != null && PlayerCharacter.Local == _character;

        // Owner only, once per tick: the continuous intent (pre-filled with the current yaw; the source overrides what it knows).
        private MoveIntent ReadIntent()
        {
            var intent = new MoveIntent { Yaw = transform.eulerAngles.y };
            IntentSource?.Read(ref intent);
            return intent;
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _isSpawned = false;
            IsSprinting = false;
        }

        /// <summary>True between Spawned and Despawned: networked state may be read (presentation scripts guard with it).</summary>
        public bool IsSpawned => _isSpawned;

        /// <summary>True while crouched (replicated, so remote players report it too). False when not spawned.</summary>
        public bool IsCrouching => _isSpawned && Crouching;

        /// <summary>
        /// How far the eye drops below its standing height while crouched, given the standing eye height above the feet.
        /// Both roles go to a serialized absolute eye height (world units).
        /// </summary>
        public float CrouchEyeDrop(float standingEyeHeight)
        {
            var crouchedEye = _petrifiable != null ? _gnomeCrouchEyeHeight : _camperCrouchEyeHeight;
            return Mathf.Max(0f, standingEyeHeight - crouchedEye);
        }

        private float CrouchHeight => _petrifiable != null ? _gnomeCrouchHeight : _camperCrouchHeight;

        private float CrouchSpeed => _petrifiable != null ? _gnomeCrouchSpeed : _camperCrouchSpeed;

        private bool HasAnimatorParameter(int hash, AnimatorControllerParameterType type = AnimatorControllerParameterType.Bool)
        {
            if (!CanAnimate)
                return false;

            foreach (var parameter in _animator.parameters)
            {
                if (parameter.nameHash == hash && parameter.type == type)
                    return true;
            }

            return false;
        }

        // Idempotent: resizes the controller from the replicated flag, keeping the feet where they are.
        private void ApplyCrouchShape(bool crouched)
        {
            if (crouched == _appliedCrouch && _isSpawned)
                return;

            _appliedCrouch = crouched;
            var scale = Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.y));
            var height = crouched ? Mathf.Min(_standHeight, CrouchHeight / scale) : _standHeight;
            _controller.height = height;
            _controller.radius = Mathf.Min(_standRadius, height * 0.5f);
            var center = _standCenter;
            center.y = _standCenter.y - (_standHeight - height) * 0.5f;
            _controller.center = center;
        }

        // Owner only: whether the standing capsule fits at the current spot (environment and other players).
        private bool CanStandUp()
        {
            var lossy = transform.lossyScale;
            var scaleY = Mathf.Max(0.01f, Mathf.Abs(lossy.y));
            var scaleXZ = Mathf.Max(0.01f, Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z)));
            var radius = Mathf.Max(0.01f, _standRadius * scaleXZ - 0.02f);
            var feet = transform.position + transform.rotation * Vector3.Scale(_standCenter, lossy) -
                Vector3.up * (_standHeight * 0.5f * scaleY);
            var bottom = feet + Vector3.up * (radius + _controller.skinWidth + 0.01f);
            var top = feet + Vector3.up * (_standHeight * scaleY - radius);
            if (top.y < bottom.y)
                top.y = bottom.y;

            var count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, _standUpHits, _standUpMask | _standUpPlayersMask,
                QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (_standUpHits[i] != _controller)
                    return false;
            }

            return true;
        }

        // Owner only, in FixedUpdateNetwork: hold Crouch to crouch; on release stand only if there is room.
        private void TickCrouch(bool blocked, bool wantsCrouch)
        {
            var crouching = Crouching;
            var hasRiders = _stack != null && _stack.RidersAbove > 0;
            // Blocked (stunned, frozen, match locked) keeps the current state, so a statue doesn't stand up by itself.
            bool wants = blocked ? (bool)crouching : wantsCrouch;
            if (hasRiders)
                wants = false;
            if (!crouching && wants && (_stack == null || !_stack.IsRiding))
            {
                Crouching = true;
                _crouchStartTime = Time.time;
                if (Telemetry.Enabled) Telemetry.Begin("crouch_start").Send();
            }
            else if (crouching && !wants && CanStandUp())
            {
                Crouching = false;
                if (Telemetry.Enabled) Telemetry.Begin("crouch_end").Float("duration", Time.time - _crouchStartTime).Send();
            }

            ApplyCrouchShape(Crouching);
        }

        /// <summary>True while the player can't control movement after being knocked back.</summary>
        public bool IsStunned => _stunTimer > 0f;

        /// <summary>
        /// Set by other systems (e.g. the camper's petrifying gaze) to hold the player still: no walking, jumping or
        /// turning the body. Gravity and knockback still apply. The camera can still look around.
        /// </summary>
        public bool IsFrozen { get; set; }

        /// <summary>
        /// Owner only, set by <see cref="BetterTogether.Interaction.PlayerInteractor"/> while the player aims a throw: it walks slowly
        /// (<c>_aimMoveMultiplier</c> of the walking speed, no sprint), turns with the view, and can still jump, which cancels the aim.
        /// </summary>
        public bool AimHold { get; set; }

        /// <summary>Multiplies walk and sprint speed, e.g. lowered while the camper focuses its gaze.</summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>True while the player is in the air (replicated, so remote players report it too). False when not spawned.</summary>
        public bool IsAirborne => Object != null && Object.IsValid && AnimationJump;

        /// <summary>Owner only: the last movement tick ran with sprint intent and nonzero movement input.</summary>
        public bool IsSprinting { get; private set; }

        /// <summary>Multiplies walk and sprint speed while carrying other gnomes on the head (see GnomeStack).</summary>
        public float LoadMultiplier { get; set; } = 1f;

        /// <summary>
        /// Set by <see cref="GnomeStack"/> on the owner while this gnome sits on another one: no walking, jumping or
        /// physics, only turning the body. Pending knockback is kept for when the gnome gets off.
        /// </summary>
        public bool IsRiding
        {
            get => _isRiding;
            set
            {
                if (value && !_isRiding)
                {
                    _knockback = Vector3.zero;
                    _verticalVelocity = 0f;
                    ClearJump();
                }

                _isRiding = value;
            }
        }

        /// <summary>
        /// Set by <see cref="GnomeCapture"/> on the owner while this gnome is carried by the camper or locked in the cage:
        /// the body is placed by that component, so there is no walking, jumping or physics at all.
        /// </summary>
        public bool IsCaptured
        {
            get => _isCaptured;
            set
            {
                if (value && !_isCaptured)
                {
                    _knockback = Vector3.zero;
                    _verticalVelocity = 0f;
                    ClearJump();
                    _stunTimer = 0f;
                }

                _isCaptured = value;
            }
        }

        /// <summary>
        /// Launches the player. Only has effect on the state authority, which is the one simulating movement.
        /// </summary>
        public void ApplyKnockback(Vector3 velocity, float stunDuration)
        {
            if (!HasStateAuthority)
                return;

            _knockback = new Vector3(velocity.x, 0f, velocity.z);
            _verticalVelocity = velocity.y;
            _stunTimer = Mathf.Max(_stunTimer, stunDuration);
            ClearJump();
            AnimationMovement = 0f;
            AnimationJump = false;
            AnimationDancing = false;
        }

        /// <summary>
        /// Replaces the horizontal part of the knockback and keeps the vertical speed (the second half of a pull-up: up first, then over
        /// the edge). State authority only.
        /// </summary>
        public void PushHorizontal(Vector3 velocity)
        {
            if (!HasStateAuthority)
                return;

            _knockback = new Vector3(velocity.x, 0f, velocity.z);
        }

        /// <summary>Raised on the owner at the end of <see cref="Teleport"/>, so systems tied to the old position (e.g. riding another gnome) can let go.</summary>
        public event System.Action Teleported;

        /// <summary>Moves the player instantly (e.g. back to its spawn point). State authority only.</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            if (!HasStateAuthority)
                return;

            _controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _controller.enabled = true;

            _knockback = Vector3.zero;
            _verticalVelocity = 0f;
            _stunTimer = 0f;
            ClearJump();
            AnimationMovement = 0f;
            AnimationJump = false;
            AnimationDancing = false;

            if (_networkTransform != null)
                _networkTransform.Teleport(position, rotation);

            if (FirstPersonCamera.Instance != null && _character != null && _character.IsLocalHuman)
                FirstPersonCamera.Instance.SetYaw(rotation.eulerAngles.y);

            Teleported?.Invoke();
        }

        private void Update()
        {
            if (IntentSource is HumanMoveIntent human)
                human.UpdateInput();
            // The south button confirms the wheel; it must not also leave a buffered jump behind.
            if (_jump != null && GnomePing.WheelBusy)
            {
                ClearJump();
                return;
            }
            // FixedUpdateNetwork may not run every rendered frame, so buffer the press.
            // _jump is only assigned on the state authority (see Spawned).
            if (_jump != null && _jump.WasPressedThisFrame() && !IsRiding && !IsCaptured)
            {
                _jumpBufferTimer = Mathf.Max(_jumpBuffer, 0.001f);
                // Jumping wakes a statue picked on the emote wheel.
                StatueLatched = false;
            }
        }

        // Owner only: remembers the capsule under the feet when it belongs to another player (Move calls this).
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y < 0.3f || hit.moveDirection.y > -0.01f || hit.controller != _controller)
                return;

            var other = hit.collider;
            if (!(other is CharacterController) || (_standUpPlayersMask & (1 << other.gameObject.layer)) == 0)
            {
                _groundThisMove = true;
                // Landing on a puffball, leaf see-saw or pitcher: launched after this Move (state authority only moves).
                if (hit.normal.y > 0.5f && _verticalVelocity <= 0f && other.TryGetComponent<LaunchPad>(out var pad))
                    _landedPad = pad;
                return;
            }

            _onPlayerThisMove = true;
            _otherPlayerPosition = other.transform.position;
        }

        private void ClearJump()
        {
            _jumpBufferTimer = 0f;
            _coyoteTimer = 0f;
            _onPlayerThisMove = _onPlayerLastMove = false;
            _groundThisMove = _groundLastMove = false;
        }

        /// <summary>
        /// Metres of water under the feet, 0 when dry. Derived from the replicated position and the scene's
        /// <see cref="WaterBody"/>, so every peer reads the same without any network state.
        /// </summary>
        public float WaterDepthUnderFeet
        {
            get
            {
                var feet = transform.position;
                return WaterBody.TryGetSurface(feet, out var topY) ? Mathf.Max(0f, topY - feet.y) : 0f;
            }
        }

        /// <summary>True while the feet are under the water surface (derived locally, safe at any time).</summary>
        public bool InWater => WaterDepthUnderFeet > 0.01f;

        /// <summary>Upward speed that reaches the given jump height with this player's gravity.</summary>
        public float JumpSpeedForHeight(float height) => Mathf.Sqrt(2f * Mathf.Max(0f, height) * -_gravity);

        /// <summary>Downward acceleration as a positive number (m/s²).</summary>
        public float Gravity => -_gravity;

        /// <summary>
        /// Upward speed whose apex, simulated tick by tick (gravity applied before each move), lands at <paramref name="height"/>:
        /// solves h = v²/2g − v·dt/2, so designed launch heights match what players actually reach.
        /// </summary>
        public float LaunchSpeedForApex(float height)
        {
            var g = -_gravity;
            var halfStep = g * (Runner != null ? Runner.DeltaTime : Time.fixedDeltaTime) * 0.5f;
            return halfStep + Mathf.Sqrt(halfStep * halfStep + 2f * g * Mathf.Max(0f, height));
        }

        /// <summary>
        /// Horizontal speed that covers <paramref name="distance"/> in <paramref name="flightTime"/> seconds despite the airborne
        /// knockback drag (it decays linearly: d = v·t − drag·t²/2).
        /// </summary>
        public float KnockbackSpeedForDistance(float distance, float flightTime) =>
            flightTime <= 0f ? 0f : (distance + 0.5f * _knockbackAirDrag * flightTime * flightTime) / flightTime;

        // Owner only: slowed during the kick, then eased back to full speed (1 at the end of the recovery).
        private float KickMultiplier =>
            _kickSlowTimer <= 0f ? 1f : Mathf.Lerp(_kickSpeedMultiplier, 1f, Mathf.SmoothStep(0f, 1f, 1f - Mathf.Min(_kickSlowTimer, _kickRecoverTime) / _kickRecoverTime));

        // Owner only: slowed while carrying an item, more with another gnome or a heavy one (item looked up once per tick in TickHeavyCarry).
        private float PairCarryMultiplier
        {
            get
            {
                if (_heldItem == null)
                    return 1f;

                var pair = _heldItem.IsPairCarry ? _pairCarrySpeedMultiplier : 1f;
                // A heavy repair item (the gnomes' giant pine cone) slows its carrier too.
                var heavy = _heldItem.TryGetComponent<BetterTogether.Repair.RepairItem>(out var repairItem) ? pair * repairItem.CarrySpeed : pair;
                // Any carried item slows a little; the slower carries above keep their own speed.
                return Mathf.Min(heavy, _carrySpeedMultiplier);
            }
        }

        // Owner only: a heavy repair item cannot be carried while jumping.
        private bool HeldBlocksJump => _heldItem != null && _heldItem.TryGetComponent<BetterTogether.Repair.RepairItem>(out var repairItem) && repairItem.BlocksJump;

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority)
                return;
            IsSprinting = false;

            // After a master migration the new master never runs Spawned for the bot it inherits: give it its intent source here (once).
            if (IntentSource == null && _character != null && _character.IsBot)
                IntentSource = new BetterTogether.Bot.BotMoveIntent();

            if (IsCaptured)
            {
                CapturedTick();
                return;
            }

            if (IsRiding)
            {
                RideTick();
                return;
            }

            // In Shared mode NetworkTransform interpolates the state authority in Render and restores the simulated Transform
            // before each tick, but with auto sync off PhysX keeps the interpolated pose once a physics step has synced it
            // (one tick behind). CharacterController.Move starts from the PhysX pose, so without this sync the first tick
            // after each such frame lost up to a tick of movement: frame-rate dependent jumps (boost apex 0.99 m instead of
            // 1.31 m) and slower walking. Only the owner's moving player calls it, once per tick; no allocation.
            Physics.SyncTransforms();

            var touching = _controller.isGrounded;
            // Resting on another player's head is not ground: no jump, no coyote time, and we slide off.
            var onPlayer = touching && _onPlayerLastMove && !_groundLastMove;
            var grounded = touching && !onPlayer;
            if (touching && _verticalVelocity < 0f)
                _verticalVelocity = -1f; // Small push keeps the controller stuck to the ground.

            var dt = Runner.DeltaTime;
            var stunned = IsStunned || IsFrozen;
            var intent = ReadIntent();
            // A person types in chat; a bot never does.
            var locked = !MatchManager.AllowsMovement || MatchManager.HoldsMovement(_character) || ((FirstPersonCamera.IsTyping || FirstPersonCamera.CinematicHolds > 0) && _character != null && _character.IsLocalHuman);
            _stunTimer = Mathf.Max(0f, _stunTimer - dt);

            // A bot's jump request starts the same buffer a person's key press does (the person's is buffered in Update).
            if (intent.Jump)
                _jumpBufferTimer = Mathf.Max(_jumpBuffer, 0.001f);

            var yaw = intent.Yaw;
            var move = stunned || locked || AimHold && _aimMoveMultiplier <= 0f ? Vector2.zero : intent.Move;
            var direction = Vector3.ClampMagnitude(Quaternion.Euler(0f, yaw, 0f) * new Vector3(move.x, 0f, move.y), 1f);
            TickCrouch(stunned || locked, intent.Crouch);
            TickHeavyCarry(move, yaw, stunned || locked, dt);
            var crouching = Crouching;
            var waterDepth = WaterDepthUnderFeet;
            var isGnome = _petrifiable != null;
            var surfaceHeight = transform.position.y + waterDepth;
            // Hysteresis: it starts floating past _floatDepth, but keeps floating while any water is under the feet and nothing
            // solid is (the spring lifts the feet to _floatDraft, which is shallower than _floatDepth).
            _floating = isGnome && !(_swimJumped && _verticalVelocity > 0f) &&
                (waterDepth > _floatDepth || (_floating && waterDepth > 0f && !touching));
            if (!_floating && (_verticalVelocity <= 0f || waterDepth <= 0f))
                _swimJumped = false;

            // A gnome carrying something walks: it cannot sprint with an item in its hands (Bryan, 2026-12-16).
            var sprinting = !locked && !AimHold && !crouching && !_floating && intent.Sprint && !(isGnome && _heldItem != null);
            IsSprinting = sprinting && !stunned && intent.Move.sqrMagnitude > 0.04f;
            var waterSpeed = 1f;
            if (_floating)
                waterSpeed = _swimSpeedMultiplier;
            else if (!isGnome && waterDepth > 0f)
                waterSpeed = Mathf.Lerp(1f, _wadeSpeedMultiplier, Mathf.Clamp01(waterDepth / _wadeDepth));

            // The camper without his trousers is slower (CarRepair, replicated by the master).
            var trapSpeed = BetterTogether.Repair.CarRepair.Current != null && _character != null
                ? BetterTogether.Repair.CarRepair.Current.SpeedFactorFor(_character.Role) : 1f;
            var speed = (sprinting ? _sprintSpeed : _walkSpeed) * SpeedMultiplier * trapSpeed * LoadMultiplier * PairCarryMultiplier * (crouching ? CrouchSpeed : 1f) * waterSpeed * KickMultiplier
                        * (AimHold ? _aimMoveMultiplier : 1f);
            _kickSlowTimer = Mathf.Max(0f, _kickSlowTimer - dt);

            var jumpBlocked = stunned || locked || crouching || HeldBlocksJump;
            if (grounded || _floating)
                _coyoteTimer = _coyoteTime;
            else if (onPlayer)
                _coyoteTimer = 0f;
            var viaCoyote = !grounded && _coyoteTimer > 0f;
            var jumped = _jumpBufferTimer > 0f && (grounded || viaCoyote) && !jumpBlocked;
            if (jumped)
            {
                _verticalVelocity = JumpSpeedForHeight(_floating ? _jumpHeight * _swimJumpMultiplier : _jumpHeight);
                if (_floating)
                    _swimJumped = true;
                // Heard in Render, and only by the player who jumps (a bot simulated here is an ally: silent).
                _jumpSoundPending = IsLocalPlayer;
                if (Telemetry.Enabled) Telemetry.Begin("jump").Int("coyote", viaCoyote ? 1 : 0).Send();
            }

            if (jumped || jumpBlocked)
                ClearJump();
            else
            {
                _jumpBufferTimer = Mathf.Max(0f, _jumpBufferTimer - dt);
                _coyoteTimer = Mathf.Max(0f, _coyoteTimer - dt);
            }

            var slide = Vector3.zero;
            if (onPlayer && !jumped)
            {
                var away = transform.position - _otherPlayerPosition;
                away.y = 0f;
                if (away.sqrMagnitude < 0.0004f)
                    away = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                slide = away.normalized * _slideOffSpeed;
            }

            _knockback = Vector3.MoveTowards(_knockback, Vector3.zero, (grounded ? _knockbackGroundDrag : _knockbackAirDrag) * dt);

            if (_floating && !jumped)
            {
                // Buoyant: no gravity; a soft spring takes the feet towards the floating height (never steps, never sinks).
                var error = surfaceHeight - _floatDraft - transform.position.y;
                var wanted = Mathf.Clamp(error * _floatSpring, -_floatMaxSpeed, _floatMaxSpeed);
                _verticalVelocity = Mathf.MoveTowards(_verticalVelocity, wanted, _floatAcceleration * dt);
            }
            else
            {
                _verticalVelocity += _gravity * dt;
            }

            _onPlayerThisMove = false;
            _groundThisMove = false;
            _controller.Move((PlanarVelocity(direction * speed) + _knockback + slide + Vector3.up * _verticalVelocity) * dt);
            _onPlayerLastMove = _onPlayerThisMove;
            _groundLastMove = _groundThisMove;
            if (_landedPad != null)
            {
                // Values live on the pad, so every peer launches the same; the squash is local to the owner for now.
                ApplyKnockback(_landedPad.Push + Vector3.up * LaunchSpeedForApex(_landedPad.Height), 0f);
                _landedPad.Pop(IsLocalPlayer);
                // A big launch (a geyser, the see-saw) also yells the jump in the air; the owner alone hears it, like a jump.
                if (_landedPad.Yell)
                    _jumpSoundPending = IsLocalPlayer;
                _landedPad = null;
            }

            // A garden ornament doesn't turn when its player looks around (the camera orbits in third person meanwhile).
            if (_disguise == null || !_disguise.IsDisguised)
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // The gnome tree ends at 0.5; the camper tree has walk at 0.5 and sprint at 1.
            var movementScale = _petrifiable != null ? (sprinting ? 0.5f : 0.25f) : (sprinting ? 1f : 0.5f);
            // Quantized to steps of 0.05: Fusion doesn't send a write that leaves the value unchanged, so the
            // quantization is what saves bandwidth (analogue noise no longer changes the value every tick).
            AnimationMovement = Mathf.Round(Mathf.Clamp01(move.magnitude) * movementScale * 20f) / 20f;
            AnimationJump = !stunned && (jumped || (!_controller.isGrounded && !_floating));
            AnimationDancing = _petrifiable != null && intent.Dance && !stunned && !locked &&
                _controller.isGrounded && move.sqrMagnitude < 0.01f && _knockback.sqrMagnitude < 0.01f;
        }

        /// <summary>Owner only: true for a few seconds after pushing against a heavy item held alone (drives the hint).</summary>
        public bool RecentlyStrained => Time.time - _lastStrainTime < _strainHintSeconds;

        // Owner only: horizontal velocity actually used. Anchored to a heavy item = none; the gnome who turns follows its orbit point.
        private Vector3 PlanarVelocity(Vector3 walking) => _heavyMode switch
        {
            HeavyMode.Anchored => Vector3.zero,
            HeavyMode.Turn => _heavyVelocity,
            _ => walking,
        };

        // Owner only, in FixedUpdateNetwork. Heavy items (two gnomes needed):
        // - alone: anchored, the input only strains (no displacement);
        // - pair: the first holder moves with WASD as usual; the second orbits the first with A/D at a fixed span, reading the
        //   leader's replicated position. Decisions use only replicated state of the other peer; nothing here is networked.
        private void TickHeavyCarry(Vector2 move, float yaw, bool blocked, float dt)
        {
            var previous = _heavyMode;
            _heavyMode = HeavyMode.None;
            _heavyVelocity = Vector3.zero;
            _straining = false;

            var item = _interactor != null ? Carryable.FindHeldBy(_interactor) : null;
            _heldItem = item;
            PlayerInteractor leader = null;
            if (item != null && item.IsAnchoringSolo(_interactor))
                _heavyMode = HeavyMode.Anchored;
            else if (item != null && item.TryGetPairLeaderFor(_interactor, out leader))
                _heavyMode = HeavyMode.Turn;

            var leading = item != null && item.IsPairLeader(_interactor);
            if (leading && !_leading && Telemetry.Enabled)
                Telemetry.Begin("pair_carry_start").Str("role", "lead").Str("object", item.DisplayName).Send();
            _leading = leading;

            if (previous != _heavyMode)
                OnHeavyModeChanged(previous, _heavyMode, item);

            if (_heavyMode == HeavyMode.Anchored)
            {
                _strainItem = item;
                if (!blocked && move.sqrMagnitude > 0.04f)
                {
                    _straining = true;
                    _strainDirection = Quaternion.Euler(0f, yaw, 0f) * new Vector3(move.x, 0f, move.y);
                    _strainSeconds += dt;
                    _lastStrainTime = Time.time;
                }
            }
            else if (_heavyMode == HeavyMode.Turn)
            {
                TickTurn(item, leader, move, blocked, dt);
            }
        }

        private void OnHeavyModeChanged(HeavyMode from, HeavyMode to, Carryable item)
        {
            _turnReady = false;
            if (from == HeavyMode.Anchored && _strainSeconds > 0f)
            {
                if (Telemetry.Enabled) Telemetry.Begin("carry_strain").Float("seconds", _strainSeconds).Send();
                _strainSeconds = 0f;
            }

            if (to == HeavyMode.Turn && Telemetry.Enabled)
                Telemetry.Begin("pair_carry_start").Str("role", "turn").Str("object", item.DisplayName).Send();
        }

        // The gnome who turns: A/D moves an angle around the leader; the body walks to that point (never teleports).
        private void TickTurn(Carryable item, PlayerInteractor leader, Vector2 move, bool blocked, float dt)
        {
            // Stunned, frozen or match-locked: stay put, and take the orbit again from where we stand when released.
            if (blocked)
            {
                _turnReady = false;
                return;
            }

            var leaderPosition = leader.transform.position;
            var offset = transform.position - leaderPosition;
            offset.y = 0f;
            var actualAngle = offset.sqrMagnitude > 1e-4f ? Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg : transform.eulerAngles.y;
            if (!_turnReady)
            {
                _turnReady = true;
                _turnSpan = Mathf.Min(offset.magnitude, item.MaxGnomeSpan * _pairSpanLimit);
                _turnAngle = actualAngle;
            }
            else if (Mathf.Abs(Mathf.DeltaAngle(_turnAngle, actualAngle)) * Mathf.Deg2Rad * _turnSpan > TurnResyncDistance)
            {
                // A wall (or the leader's pace) kept us from the orbit point: continue from where we really are.
                _turnAngle = actualAngle;
            }

            _turnAngle += move.x * _pairTurnSpeed * dt;
            var radians = _turnAngle * Mathf.Deg2Rad;
            var target = leaderPosition + new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians)) * _turnSpan;
            var toTarget = target - transform.position;
            toTarget.y = 0f;
            _heavyVelocity = dt > 0f ? Vector3.ClampMagnitude(toTarget / dt, _pairTurnMaxSpeed) : Vector3.zero;
        }

        // Render, owner only: the lone holder's item tugs towards the pushed direction with a tremor, and grunts now and then.
        private void PresentHeavyCarry()
        {
            if (!HasStateAuthority)
                return;

            var target = _heavyMode == HeavyMode.Anchored && _straining && !IsRiding && !IsCaptured ? 1f : 0f;
            _strainBlend = Mathf.MoveTowards(_strainBlend, target, Time.deltaTime * 6f);
            if (_strainItem == null)
                return;

            if (_strainBlend <= 0f)
            {
                _strainItem.SetStrainOffset(Vector3.zero);
                _strainItem = null;
                return;
            }

            var phase = Time.time * _strainShakeHz * 2f * Mathf.PI;
            var shake = new Vector3(Mathf.Sin(phase), Mathf.Sin(phase * 1.3f) * 0.5f, Mathf.Cos(phase * 0.9f)) * _strainShake;
            _strainItem.SetStrainOffset((_strainDirection * _strainPull + shake) * _strainBlend);

            if (target > 0f && Time.time >= _nextStrainSfx)
            {
                _nextStrainSfx = Time.time + _strainSfxInterval;
                _strainSfx.PlayAt(_strainItem.transform.position);
            }
        }

        // The body is placed by GnomeCapture; only the animation state is cleared.
        private void CapturedTick()
        {
            ClearJump();
            AnimationMovement = 0f;
            AnimationJump = false;
            AnimationDancing = false;
        }

        // The controller is disabled while riding and the mount carries the body; only the turning and the timers go on.
        private void RideTick()
        {
            _stunTimer = Mathf.Max(0f, _stunTimer - Runner.DeltaTime);
            ClearJump();

            transform.rotation = Quaternion.Euler(0f, ReadIntent().Yaw, 0f);

            AnimationMovement = 0f;
            AnimationJump = false;
            AnimationDancing = false;
        }

        // Models can carry an Animator without a controller (or an inactive alternative mesh); animate only a usable one.
        private Animator FindUsableAnimator()
        {
            foreach (var animator in GetComponentsInChildren<Animator>())
            {
                if (animator.runtimeAnimatorController != null)
                    return animator;
            }

            return null;
        }

        private bool CanAnimate => _animator != null && _animator.isActiveAndEnabled && _animator.runtimeAnimatorController != null;

        /// <summary>The Animator this player presents with (the active model's), for presentation-only helpers.</summary>
        public Animator VisualAnimator => _animator;

        /// <summary>
        /// Presentation: the Movement value the Animator is heading to (replicated, not damped), 0 while stunned, stone or
        /// dancing. Lets cues react the frame the player stops instead of waiting for the damped parameter. 0 before Spawned.
        /// </summary>
        public float MovementTarget { get; private set; }

        /// <summary>
        /// Presentation, every peer: the replicated locomotion says this player sprints (the gnome tree sprints at 0.5, the camper's
        /// at 1). Follows the sprint key itself, not the measured speed, so a walk is never heard as a run. False before Spawned.
        /// </summary>
        public bool PresentsSprint => MovementTarget > (_petrifiable != null ? 0.375f : 0.75f);

        public override void Render()
        {
            if (!_isSpawned)
                return;

            ApplyCrouchShape(Crouching);
            PresentHeavyCarry();
            if (_jumpSoundPending)
            {
                _jumpSoundPending = false;
                _jumpSfx.PlayAt(transform.position);
            }

            var isGnome = _petrifiable != null;
            var isStunned = isGnome && _kickable != null && _kickable.IsStunned;
            var isStatue = isGnome && !isStunned && _petrifiable.IsStone;
            // A thrown gnome's gesture RPC can arrive before its replicated airborne flag: hold the flight pose a moment.
            var airborne = (AnimationJump || Time.time < _thrownPoseUntil) && !isStunned && !isStatue;
            TrackVerticalMotion(airborne);

            if (!CanAnimate)
                return;

            var isDancing = isGnome && AnimationDancing && !isStunned && !isStatue;
            MovementTarget = isStunned || isStatue || isDancing ? 0f : AnimationMovement;
            var damp = MovementTarget < _animator.GetFloat(MovementParameter) ? _movementDampDown : _movementDampUp;
            _animator.SetFloat(MovementParameter, MovementTarget, damp, Time.deltaTime);
            _cadence.Present(_animator, _hasCadenceParameter, transform.position, _animator.GetFloat(MovementParameter), Time.deltaTime);
            _animator.SetBool(JumpParameter, airborne);
            if (_hasLandingParameters)
                _animator.SetFloat(VerticalSpeedParameter, _presentedVerticalSpeed);
            if (_hasCrouchParameter)
                _animator.SetBool(CrouchParameter, Crouching);
            if (isGnome)
            {
                _animator.SetBool(StunParameter, isStunned);
                _animator.SetBool(StatueParameter, isStatue);
                _animator.SetBool(DancingParameter, isDancing);
            }
        }

        // Render, every peer: derives the vertical speed from the presented position (no replication), and on the replicated
        // "airborne" flag (jump flag, not stunned or stone) going true -> false reports a touchdown. The local player also gets the camera bump; everyone hears the sound.
        // Late joiners and proxies run exactly the same code from replicated state.
        private void TrackVerticalMotion(bool airborne)
        {
            var y = transform.position.y;
            var dt = Time.deltaTime;
            if (!_hasPresentedY)
            {
                _hasPresentedY = true;
                _presentedY = y;
                _wasAirborne = airborne;
            }

            if (dt > 0f)
            {
                var delta = y - _presentedY;
                _presentedY = y;
                if (Mathf.Abs(delta) > MaxFrameYStep)
                {
                    // Teleport / respawn / mount jump: not a real fall; measure again from here.
                    _hasPresentedY = false;
                    _presentedVerticalSpeed = 0f;
                    _peakFallSpeed = 0f;
                    return;
                }

                var raw = delta / dt;
                var blend = 1f - Mathf.Exp(-dt / _verticalSpeedSmoothing);
                _presentedVerticalSpeed = Mathf.Lerp(_presentedVerticalSpeed, raw, blend);
            }

            if (!airborne)
                _peakFallSpeed = 0f;
            else if (-_presentedVerticalSpeed > _peakFallSpeed)
                _peakFallSpeed = -_presentedVerticalSpeed;

            var landed = _wasAirborne && !airborne;
            _wasAirborne = airborne;
            if (!landed)
                return;

            var fallSpeed = _peakFallSpeed;
            _peakFallSpeed = 0f;
            if (fallSpeed >= _landPunchMinSpeed)
            {
                if (!InWater)
                    _landSfx.PlayAt(transform.position);
                var feel = CameraFeel.Instance;
                var view = FirstPersonCamera.Instance;
                if (feel != null && view != null && view.TargetMovement == this)
                    feel.LandingBump(Mathf.InverseLerp(_landPunchMinSpeed, Mathf.Max(_landPunchMaxSpeed, _landPunchMinSpeed + 0.01f), fallSpeed));
            }
        }

        /// <summary>
        /// Presentation of the tower (V2): holds the pose of a gnome carrying someone on its head or standing on a partner.
        /// Every peer derives both flags from the replicated mounts, so late joiners see the tower posed too.
        /// </summary>
        public void PresentTower(bool carrying, bool onTop, int load)
        {
            if (!_hasCoopParameters || !CanAnimate)
                return;

            _animator.SetBool(TowerBaseParameter, carrying);
            _animator.SetBool(TowerTopParameter, onTop);
            if (_hasTowerLoadParameter)
                _animator.SetFloat(TowerLoadParameter, Mathf.Clamp(load, 1, 2));
        }

        /// <summary>Owner only: plays a cooperative gesture on every client (stateless presentation, like the kick).</summary>
        public void PlayCoopGesture(CoopGesture gesture)
        {
            if (HasStateAuthority)
                RPC_PlayCoopGesture(gesture);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlayCoopGesture(CoopGesture gesture)
        {
            GestureSeen?.Invoke(this, gesture);
            if (gesture == CoopGesture.Thrown)
                _thrownSfx.PlayAt(transform.position);
            // The laugh is the gnome's own "Carcajada" cue (it only plays standing still on the ground).
            if (gesture == CoopGesture.Laugh)
            {
                if (_cartoonCues == null)
                    _cartoonCues = GetComponentInChildren<GnomeCartoonCues>();
                if (_cartoonCues != null)
                    _cartoonCues.QueueLaugh(0f);
                return;
            }

            if (!CanAnimate || !HasGestureParameter(gesture))
                return;
            // The giddy-up belongs on top of a tower; a stale trigger would fire on the next climb.
            if (gesture == CoopGesture.Giddyup && (_stack == null || !_stack.IsRiding))
                return;

            if (gesture == CoopGesture.Thrown)
                _thrownPoseUntil = Time.time + ThrownPoseMinimum;
            var trigger = gesture switch
            {
                CoopGesture.Boost => BoostParameter,
                CoopGesture.Throw => ThrowParameter,
                CoopGesture.Thrown => ThrownParameter,
                CoopGesture.Taunt => TauntParameter,
                _ => SocialGestureParameters[gesture - FirstSocialGesture], // in range: HasGestureParameter checked it
            };
            if (trigger == 0)
                return;
            // A second taunt right next to another one answers it mirrored and a beat late.
            if (gesture == CoopGesture.Taunt && _hasTauntMirrorParameter && GnomeCartoonCues.TakeEchoTaunt(transform.position))
                trigger = TauntMirrorParameter;
            _animator.ResetTrigger(trigger);
            _animator.SetTrigger(trigger);
        }

        private bool HasGestureParameter(CoopGesture gesture)
        {
            if (gesture == CoopGesture.Taunt)
                return _hasTauntParameter;
            if (gesture < FirstSocialGesture)
                return _hasCoopParameters;
            var index = gesture - FirstSocialGesture;
            return index < SocialGestureParameters.Length && (_socialGestureMask & (1u << index)) != 0;
        }

        /// <summary>Plays the camper's attack on every client, including when the kick misses.</summary>
        public void PlayKickAnimation()
        {
            if (!HasStateAuthority)
                return;
            _kickSlowTimer = _kickSlowTime + _kickRecoverTime;
            RPC_PlayKickAnimation();
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlayKickAnimation()
        {
            _kickSwingSfx.PlayAt(transform.position);
            if (_camperKick != null)
                _camperKick.NotifyDecoys();
            // The camper's cues own the trigger's lifetime (a kick that can't start now is dropped, not queued).
            if (_animationCues != null && _animationCues.PlayKick())
                return;
            if (!CanAnimate)
                return;

            _animator.ResetTrigger(KickParameter);
            _animator.SetTrigger(KickParameter);
        }
    }
}
