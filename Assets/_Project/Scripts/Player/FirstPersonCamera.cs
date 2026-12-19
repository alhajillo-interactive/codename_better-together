using BetterTogether.Environment;
using BetterTogether.Match;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.Player
{
    /// <summary>
    /// Drives the scene's Cinemachine camera: mounts on the local player's camera anchor and handles mouse look.
    /// The Unity Camera renders through the CinemachineBrain, which adds effects such as impulse shake on top.
    /// Third person over the shoulder by default (V switches to first person and back, saved per player).
    /// Exposes <see cref="Yaw"/> so movement can walk relative to where the player is looking;
    /// gameplay raycasts start at <see cref="AimOrigin"/> along this transform's forward, so shake never affects them.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class FirstPersonCamera : MonoBehaviour
    {
        public static FirstPersonCamera Instance { get; private set; }

        [Tooltip("Degrees per pixel of mouse delta.")]
        [SerializeField] private float _mouseSensitivity = 0.1f;
        [Tooltip("Degrees the camera turns when a finger drags across the full screen height (touch controls), before the player's sensitivity setting.")]
        [SerializeField, Min(0f)] private float _touchLookDegrees = 200f;
        [Tooltip("Degrees per second at full stick tilt, before the player's sensitivity setting.")]
        [SerializeField, Min(0f)] private float _gamepadLookSpeed = 180f;
        [SerializeField] private float _maxPitch = 85f;
        [Tooltip("Seconds the eye takes to move between standing and crouched height.")]
        [SerializeField, Min(0.01f)] private float _crouchEyeSmoothTime = 0.15f;

        [Header("Third person")]
        [Tooltip("Play in third person by default (the player can switch with V; the choice is saved in PlayerPrefs «gm_cam3p»).")]
        [SerializeField] private bool _thirdPersonByDefault = true;
        [Tooltip("Camper: distance (m) of the camera behind the aim pivot.")]
        [SerializeField, Min(0f)] private float _camperDistance = 3f;
        [Tooltip("Camper: height (m) of the aim pivot above the eye.")]
        [SerializeField] private float _camperHeight = 0.35f;
        [Tooltip("Camper: sideways offset (m) of the aim pivot, to the right, so the body does not cover the crosshair.")]
        [SerializeField] private float _camperShoulder = 0.55f;
        [Tooltip("Camper: camera distance multiplier when looking fully down, so the ground in front of the feet (items, gnomes) is close and easy to aim at.")]
        [SerializeField, Range(0.3f, 1f)] private float _camperLookDownDistanceScale = 0.7f;
        [Tooltip("Camper: shoulder offset multiplier when looking fully down, so the crosshair falls in front of the body instead of beside it.")]
        [SerializeField, Range(0f, 1f)] private float _camperLookDownShoulderScale = 0.35f;
        [Tooltip("Gnome: distance (m) of the camera behind the aim pivot.")]
        [SerializeField, Min(0f)] private float _gnomeDistance = 1.8f;
        [Tooltip("Gnome: height (m) of the aim pivot above the eye.")]
        [SerializeField] private float _gnomeHeight = 0.3f;
        [Tooltip("Gnome: sideways offset (m) of the aim pivot, to the right.")]
        [SerializeField] private float _gnomeShoulder = 0.3f;
        [Tooltip("Below this camera-to-pivot distance (m) the own body is hidden again, so a wall behind never fills the screen with it.")]
        [SerializeField, Min(0f)] private float _hideBodyBelow = 0.45f;

        [Header("Third person (garden-gnome disguise, when first person is chosen)")]
        [Tooltip("Distance (m) behind the eye while the local gnome is disguised as an ornament, so it sees itself and around.")]
        [SerializeField, Min(0f)] private float _thirdPersonDistance = 1.1f;
        [Tooltip("Height (m) added above the eye in third person.")]
        [SerializeField] private float _thirdPersonHeight = 0.25f;
        [Tooltip("Seconds to move between first and third person.")]
        [SerializeField, Min(0.01f)] private float _thirdPersonBlendTime = 0.25f;
        [Tooltip("Radius (m) of the camera's collision probe, so it never ends inside walls or scenery.")]
        [SerializeField, Min(0.01f)] private float _thirdPersonProbeRadius = 0.08f;
        [Tooltip("What the third-person camera collides with.")]
        [SerializeField] private LayerMask _thirdPersonBlockers;
        [Tooltip("Metres per second the third-person camera moves back out after an obstacle stops pushing it in (it moves in at once).")]
        [SerializeField, Min(0.1f)] private float _boomRecoverSpeed = 4f;

        [Tooltip("Third person: seconds the camera height lags behind the player (steps, small hops), so it does not jitter. 0 = rigid.")]
        [SerializeField, Min(0f)] private float _heightLagTime = 0.08f;
        [Tooltip("Third person: a height jump (m) above this is followed at once (teleport, respawn).")]
        [SerializeField, Min(0.1f)] private float _heightSnap = 1.5f;
        [Tooltip("Third person: camera distance multiplier when looking fully up, so it does not dig into the ground behind.")]
        [SerializeField, Range(0.3f, 1f)] private float _lookUpDistanceScale = 0.6f;

        private readonly RaycastHit[] _probeHits = new RaycastHit[16];
        private float _boomDistance;
        private float _laggedEyeY;
        private float _laggedEyeVelocity;

        private Transform _target;
        private InputAction _look;
        // Touch drag of this frame in screen pixels (TouchLookArea), consumed by ApplyLook and cleared every LateUpdate.
        private static Vector2 _touchLook;
        private float _pitch;
        private bool _wasCursorFree;
        private PlayerMovement _targetMovement;
        private float _standingEyeHeight;
        private float _eyeDrop;
        private float _eyeDropVelocity;
        private GardenDisguise _targetDisguise;
        private BetterTogether.Gaze.CamperGaze _targetGaze;
        private LocalPlayerView _targetView;
        private float _thirdPerson;
        private PlayerCharacter _targetCharacter;

        public float Yaw { get; private set; }
        public float Pitch => _pitch;

        /// <summary>
        /// Where gameplay aiming starts (interaction focus, throws): a point on the camera's forward line at the player's
        /// head, so the screen centre and the aim agree in first and third person and reach is measured from the player.
        /// </summary>
        public Vector3 AimOrigin { get; private set; }

        /// <summary>
        /// Where a reach-limited aim along the crosshair should start: the point of the crosshair line level with
        /// <paramref name="body"/> (e.g. the player's eyes), moved <paramref name="tolerance"/> metres back towards the camera.
        /// In first person this is the camera itself; in third person it skips the metres between the camera and the player,
        /// so a reach measured along the ray is a reach from the player, not from the camera.
        /// </summary>
        public Vector3 AimStartNear(Vector3 body, float tolerance)
        {
            var origin = transform.position;
            var forward = transform.forward;
            return origin + forward * Mathf.Max(0f, Vector3.Dot(body - origin, forward) - tolerance);
        }

        /// <summary>0 in first person, 1 in third person (blends while switching).</summary>
        public float ThirdPersonBlend => _thirdPerson;

        public const string ThirdPersonPrefsKey = "gm_cam3p";

        /// <summary>Player choice between third (true) and first person, saved in PlayerPrefs «gm_cam3p».</summary>
        public bool ThirdPersonChosen
        {
            get => PlayerPrefs.GetInt(ThirdPersonPrefsKey, _thirdPersonByDefault ? 1 : 0) == 1;
            set => PlayerPrefs.SetInt(ThirdPersonPrefsKey, value ? 1 : 0);
        }

        private bool _thirdPersonChosen;

        /// <summary>Movement of the local player this camera is mounted on, or null while it follows nobody.</summary>
        public PlayerMovement TargetMovement => _targetMovement;

        /// <summary>Multiplies look sensitivity, e.g. lowered while the camper focuses.</summary>
        public float SensitivityScale { get; set; } = 1f;

        /// <summary>While above 0 mouse look is held still. A counter (each lock must be released once), separate from <see cref="SensitivityScale"/>, which other scripts rewrite every frame.</summary>
        public int LookLocks { get; private set; }

        /// <summary>Holds the camera still until a matching <see cref="UnlockLook"/>.</summary>
        public void LockLook() => LookLocks++;

        /// <summary>Releases one <see cref="LockLook"/>.</summary>
        public void UnlockLook() => LookLocks = Mathf.Max(0, LookLocks - 1);

        public const string SensitivityPrefsKey = "gm_sens";

        // -1 = not read yet. Player setting from the settings panel, multiplies the sensitivity above; 1 = unchanged.
        private static float _sensitivityMultiplier = -1f;

        /// <summary>Player look sensitivity multiplier (saved in PlayerPrefs «gm_sens»), 1 by default.</summary>
        public static float SensitivityMultiplier
        {
            get
            {
                if (_sensitivityMultiplier < 0f)
                    _sensitivityMultiplier = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityPrefsKey, 1f), 0.1f, 5f);
                return _sensitivityMultiplier;
            }
            set
            {
                _sensitivityMultiplier = Mathf.Clamp(value, 0.1f, 5f);
                PlayerPrefs.SetFloat(SensitivityPrefsKey, _sensitivityMultiplier);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _sensitivityMultiplier = -1f;
            CinematicHolds = 0;
        }

        /// <summary>While above 0 a local cinematic owns the view: the local person's movement is held (like typing). A counter.</summary>
        public static int CinematicHolds { get; set; }

        /// <summary>While true the cursor stays unlocked and mouse look is paused, e.g. while a debug panel is open.</summary>
        public static bool CursorFree { get; set; }

        /// <summary>
        /// Touch screen play (Android, or the editor with touch simulated): there is no cursor to lock, so gameplay input is captured
        /// whenever no menu frees it. Set once at start by <c>TouchControls</c>.
        /// </summary>
        public static bool TouchMode { get; set; }

        /// <summary>
        /// True while gameplay reads input: the cursor is locked on desktop; with <see cref="TouchMode"/>, while no menu or lobby frees it.
        /// Every gameplay input check asks this instead of <see cref="Cursor.lockState"/>, which mobile platforms ignore.
        /// </summary>
        public static bool InputCaptured => TouchMode
            ? !CursorFree && !MatchManager.LobbyFreesCursor
            : Cursor.lockState == CursorLockMode.Locked;

        /// <summary>The camera follows a local player (it is in a lobby or a match, not a menu).</summary>
        public bool HasTarget => _target != null;

        /// <summary>True while an IMGUI text field has keyboard focus, so hotkeys must be ignored.</summary>
        public static bool IsTyping => GUIUtility.keyboardControl != 0 || UiTyping;

        /// <summary>Set by uGUI text fields (survey, settings) while they have focus, so gameplay keys are ignored.</summary>
        public static bool UiTyping { get; set; }

        private void Awake()
        {
            Instance = this;
        }

        public void MakeActive() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void Follow(Transform anchor)
        {
            _target = anchor;
            _targetMovement = anchor.GetComponentInParent<PlayerMovement>();
            _standingEyeHeight = _targetMovement != null ? anchor.position.y - _targetMovement.transform.position.y : 0f;
            _eyeDrop = 0f;
            _eyeDropVelocity = 0f;
            _targetDisguise = anchor.GetComponentInParent<GardenDisguise>();
            _targetGaze = anchor.GetComponentInParent<BetterTogether.Gaze.CamperGaze>();
            _targetView = anchor.GetComponentInParent<LocalPlayerView>();
            _targetCharacter = anchor.GetComponentInParent<PlayerCharacter>();
            _thirdPersonChosen = ThirdPersonChosen;
            _thirdPerson = 0f;
            _boomDistance = 0f;
            if (_thirdPersonBlockers.value == 0)
                _thirdPersonBlockers = LayerMask.GetMask("Environment", "Occluder");
            Yaw = anchor.eulerAngles.y;
            _pitch = 0f;
            SetCursorLocked(true);
        }

        /// <summary>Turns the view to face <paramref name="yaw"/> degrees (e.g. after a teleport).</summary>
        public void SetYaw(float yaw)
        {
            Yaw = yaw;
        }

        public void Release(Transform anchor)
        {
            if (_target != anchor)
                return;

            _target = null;
            _targetMovement = null;
            _targetDisguise = null;
            _targetGaze = null;
            _targetView = null;
            _targetCharacter = null;
            _thirdPerson = 0f;
            SetCursorLocked(false);
        }

        private void LateUpdate()
        {
            if (_target == null)
                return;

            var cursorLocked = InputCaptured;

            var cursorFree = CursorFree || MatchManager.LobbyFreesCursor;
            var menuClosed = _wasCursorFree && !cursorFree;
            _wasCursorFree = cursorFree;

            if (cursorFree)
            {
                if (cursorLocked)
                    SetCursorLocked(false);
            }
            else if (menuClosed)
                SetCursorLocked(true);
            else if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                SetCursorLocked(false);
            else if (!cursorLocked && Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame)
                SetCursorLocked(true);
            else if (cursorLocked)
                ApplyLook();

            // A drag the look did not use (menu open, wheel, locks) never carries over to a later frame.
            _touchLook = Vector2.zero;

            if (!cursorFree && !IsTyping && Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame)
            {
                _thirdPersonChosen = !_thirdPersonChosen;
                ThirdPersonChosen = _thirdPersonChosen;
            }

            var targetDrop = _targetMovement != null && _targetMovement.IsCrouching
                ? _targetMovement.CrouchEyeDrop(_standingEyeHeight)
                : 0f;
            _eyeDrop = Mathf.SmoothDamp(_eyeDrop, targetDrop, ref _eyeDropVelocity, _crouchEyeSmoothTime);

            var eye = _target.position - Vector3.up * _eyeDrop;
            var rotation = Quaternion.Euler(_pitch, Yaw, 0f);
            transform.SetPositionAndRotation(ThirdPersonOffset(eye, rotation), rotation);
        }

        // Third person (the player's choice, or while the local gnome is a garden ornament): the camera sits behind an aim
        // pivot over the right shoulder, blending in and out. First person otherwise. Sets AimOrigin to the pivot.
        private Vector3 ThirdPersonOffset(Vector3 eye, Quaternion rotation)
        {
            var disguised = _targetDisguise != null && _targetDisguise.IsDisguised;
            // Taking a photo is always through the camper's own eyes (first person), whatever view the player chose.
            var aimingCamera = _targetGaze != null && _targetGaze.Focusing;
            var wanted = (_thirdPersonChosen || disguised) && !aimingCamera ? 1f : 0f;
            _thirdPerson = Mathf.MoveTowards(_thirdPerson, wanted, Time.deltaTime / _thirdPersonBlendTime);
            if (_thirdPerson <= 0f)
            {
                if (_targetView != null)
                    _targetView.SetBodyVisible(false);
                _boomDistance = 0f;
                _laggedEyeY = eye.y;
                _laggedEyeVelocity = 0f;
                AimOrigin = eye;
                return eye;
            }

            float height, shoulder, maxDistance;
            if (!_thirdPersonChosen)
            {
                height = _thirdPersonHeight;
                shoulder = 0f;
                maxDistance = _thirdPersonDistance;
            }
            else if (_targetCharacter != null && _targetCharacter.Role == PlayerRole.Camper)
            {
                height = _camperHeight;
                // Looking down the camper is reaching for something at its feet: closer and nearer the body's centre line.
                var lookDown = Mathf.Clamp01(_pitch / Mathf.Max(1f, _maxPitch));
                shoulder = _camperShoulder * Mathf.Lerp(1f, _camperLookDownShoulderScale, lookDown);
                maxDistance = _camperDistance * Mathf.Lerp(1f, _camperLookDownDistanceScale, lookDown);
            }
            else
            {
                height = _gnomeHeight;
                shoulder = _gnomeShoulder;
                maxDistance = _gnomeDistance;
            }

            var t = _thirdPerson * _thirdPerson * (3f - 2f * _thirdPerson);

            // Steps and small hops: the camera height trails a moment behind, so the view does not jitter with the capsule.
            if (Mathf.Abs(eye.y - _laggedEyeY) > _heightSnap || _heightLagTime <= 0f)
            {
                _laggedEyeY = eye.y;
                _laggedEyeVelocity = 0f;
            }
            else
                _laggedEyeY = Mathf.SmoothDamp(_laggedEyeY, eye.y, ref _laggedEyeVelocity, _heightLagTime);
            eye.y = Mathf.Lerp(eye.y, _laggedEyeY, t);

            // Looking up the camera swings low behind the player: bring it closer instead of into the ground.
            var lookUp = Mathf.Clamp01(-_pitch / Mathf.Max(1f, _maxPitch));
            maxDistance *= Mathf.Lerp(1f, _lookUpDistanceScale, lookUp);

            // The pivot itself never goes through a wall beside or above the head.
            var toPivot = Vector3.up * (height * t) + Quaternion.Euler(0f, Yaw, 0f) * Vector3.right * (shoulder * t);
            var pivotDistance = toPivot.magnitude;
            var pivot = eye;
            if (pivotDistance > 0.001f)
            {
                var pivotDirection = toPivot / pivotDistance;
                pivot = eye + pivotDirection * ProbeDistance(eye, pivotDirection, pivotDistance);
            }

            var back = rotation * Vector3.back;
            // Pulled in at once when something gets in the way, eased back out afterwards, so passing a post or a tree
            // does not make the camera pop back and forth.
            var probed = ProbeDistance(pivot, back, maxDistance * t);
            _boomDistance = probed < _boomDistance
                ? probed
                : Mathf.MoveTowards(_boomDistance, probed, _boomRecoverSpeed * Time.deltaTime);
            var distance = _boomDistance;
            if (_targetView != null)
                _targetView.SetBodyVisible(_thirdPerson > 0.3f && distance > _hideBodyBelow * t);
            AimOrigin = pivot;
            return pivot + back * distance;
        }

        // How far the camera can go from origin along direction before solid scenery. Vegetation (anything with
        // LivingPlant) is looked through, not dodged.
        private float ProbeDistance(Vector3 origin, Vector3 direction, float distance)
        {
            var count = Physics.SphereCastNonAlloc(origin, _thirdPersonProbeRadius, direction, _probeHits, distance, _thirdPersonBlockers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (_probeHits[i].collider.GetComponentInParent<LivingPlant>() != null)
                    continue;
                distance = Mathf.Min(distance, Mathf.Max(0f, _probeHits[i].distance - 0.02f));
            }
            return distance;
        }

        private void ApplyLook()
        {
            _look ??= InputSystem.actions.FindAction("Player/Look");
            if (LookLocks > 0 || GnomePing.WheelBusy || _look == null)
                return;

            var delta = _look.ReadValue<Vector2>();

            // Pointer input is a per-frame distance; a stick is a direction held over time.
            var device = _look.activeControl?.device;
            var sensitivity = (device is Gamepad or Joystick ? _gamepadLookSpeed * Time.unscaledDeltaTime : _mouseSensitivity)
                              * SensitivityScale * SensitivityMultiplier;
            // Touch drag: degrees per screen height, so the feel is the same on every resolution.
            if (_touchLook != Vector2.zero && Screen.height > 0)
            {
                var touchSensitivity = _touchLookDegrees / Screen.height * SensitivityScale * SensitivityMultiplier;
                delta = delta * sensitivity + _touchLook * touchSensitivity;
                sensitivity = 1f;
            }

            Yaw += delta.x * sensitivity;
            _pitch = Mathf.Clamp(_pitch - delta.y * sensitivity, -_maxPitch, _maxPitch);
        }

        /// <summary>Adds a touch drag, in screen pixels, to this frame's look (touch controls only).</summary>
        public static void AddTouchLook(Vector2 pixels) => _touchLook += pixels;

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
