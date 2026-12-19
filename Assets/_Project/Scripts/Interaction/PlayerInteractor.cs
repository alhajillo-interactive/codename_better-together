using BetterTogether.Diagnostics;
using BetterTogether.Fireplace;
using BetterTogether.Match;
using BetterTogether.Networking;
using BetterTogether.Player;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.Interaction
{
    /// <summary>
    /// Lets the local player focus an <see cref="IInteractable"/> by looking at it and use it with the interact key.
    /// What the player is holding is derived from the <see cref="Carryable"/>s themselves.
    /// </summary>
    public class PlayerInteractor : NetworkBehaviour
    {
        [Tooltip("Where carried objects are held, as a direct child of the player root.")]
        [SerializeField] private Transform _carryAnchor;
        [Tooltip("How far (m) from the player's body (feet to eyes) something can be used.")]
        [SerializeField] private float _reach = 2f;
        [Tooltip("Radius (m) of the crosshair ray.")]
        [SerializeField] private float _aimRadius = 0.1f;
        [SerializeField] private LayerMask _interactionMask = ~0;
        [Tooltip("Margin round the crosshair dot (degrees): when nothing usable is exactly under the dot, the usable thing in reach " +
                 "closest to it within this angle is focused. 0 = only what is under the dot.")]
        [SerializeField, Range(0f, 20f)] private float _marginAngle = 8f;
        [Tooltip("The same margin in metres from the crosshair line, for things close by (a few centimetres off the dot are many degrees).")]
        [SerializeField, Min(0f)] private float _marginRadius = 0.2f;
        [Tooltip("Extra degrees the focused thing keeps before the focus jumps to another one, so the prompt does not flicker between two.")]
        [SerializeField, Min(0f)] private float _stickyDegrees = 3f;
        [Tooltip("Metres behind the player's eyes (towards the camera) that still count, so an item at the feet is not lost when looking down.")]
        [SerializeField, Min(0f)] private float _behindTolerance = 0.35f;

        [Header("Camper aim (camera far behind the shoulder)")]
        [Tooltip("Camper only: margin round the crosshair dot (degrees), wider than the gnome's because the camera is metres behind.")]
        [SerializeField, Range(0f, 30f)] private float _camperMarginAngle = 14f;
        [Tooltip("Camper only: the same margin in metres from the crosshair line.")]
        [SerializeField, Min(0f)] private float _camperMarginRadius = 0.45f;
        [Tooltip("Camper only: when nothing is near the crosshair, the usable thing in reach closest to straight ahead of the body, " +
                 "within this angle (degrees, each side), is focused. Walking up to something is enough. 0 = off.")]
        [SerializeField, Range(0f, 90f)] private float _camperBodyConeAngle = 50f;
        [Tooltip("Camper only: degrees of body-cone angle one metre of distance is worth, so the nearer of two things ahead wins.")]
        [SerializeField, Min(0f)] private float _camperBodyConeDistanceWeight = 15f;

        [Header("Interface sounds (only this player hears them, 2D)")]
        [Tooltip("Grabbing any item; replaces the item's own pickup sound. May be empty.")]
        [SerializeField] private Audio.SoundCue _grabSfx;
        [Tooltip("Putting an item down by choice. May be empty.")]
        [SerializeField] private Audio.SoundCue _dropSfx;
        [Tooltip("Looping 2D source that plays while a hold-to-interact bar fills (the charging bar). May be empty.")]
        [SerializeField] private AudioSource _chargeLoop;

        public Audio.SoundCue GrabSfx => _grabSfx;
        public Audio.SoundCue DropSfx => _dropSfx;

        [Header("Holding")]
        [Tooltip("Camera anchor; held items are posed in front of it. If empty, a child named CameraAnchor is used, otherwise the player root.")]
        [SerializeField] private Transform _eye;
        [Tooltip("Distance of a held item in front of the eye, as a fraction of the eye height (the item radius is added).")]
        [SerializeField, Min(0f)] private float _holdDistanceFactor = 0.45f;
        [Tooltip("How far below the eye a held item sits, as a fraction of the eye height, so it does not cover the aim.")]
        [SerializeField, Min(0f)] private float _holdDropFactor = 0.18f;
        [Tooltip("A held item is never pulled closer to the eye than this (metres) when something is in the way.")]
        [SerializeField, Min(0f)] private float _minHoldDistance = 0.12f;
        [Tooltip("Lowest view pitch (degrees, negative = up) the held item follows.")]
        [SerializeField] private float _minHoldPitch = -45f;
        [Tooltip("Highest view pitch (degrees, positive = down) the held item follows.")]
        [SerializeField] private float _maxHoldPitch = 55f;
        [Tooltip("Camper only, drawing only: a held item is drawn against his chest, between his hands (CamperIK puts the palms on its sides), instead of in front of the eye. Release and placement still use the eye pose.")]
        [SerializeField] private bool _camperBodyCarry = true;
        [Tooltip("Camper body carry: height of the item's centre, as a fraction of the eye height above the feet.")]
        [SerializeField, Range(0.2f, 1f)] private float _bodyCarryHeight = 0.78f;
        [Tooltip("Camper body carry: the item's top never goes above this fraction of the eye height (about his chin), so a big one is held lower and never hides his face.")]
        [SerializeField, Range(0.5f, 1.2f)] private float _bodyCarryTop = 0.86f;
        [Tooltip("Camper body carry: distance from the body's centre line to the near face of the item (m): clears the belly.")]
        [SerializeField, Min(0f)] private float _bodyCarryGap = 0.2f;
        [Tooltip("Camper body carry: how much the item follows his shoulders' bob (1 = it sags and heaves with the body, as a weight in his arms).")]
        [SerializeField, Range(0f, 1.5f)] private float _bodyCarryFollow = 1f;
        [Tooltip("Gnome only: a held item is hugged against its belly, between its hands (GnomeHoldIK puts them on it), instead of in front of the eye. Unlike the camper's, this pose is also used for the release and the throw's start, so the item leaves from where it is drawn. In the gnome's own first-person view it stays in front of the eye.")]
        [SerializeField] private bool _gnomeBodyCarry = true;
        [Tooltip("Layers a held item retracts from. The own player, the own item and other players are always ignored.")]
        [SerializeField] private LayerMask _holdObstacleMask = ~0;
        [Tooltip("Local presentation only: how fast the held item catches up with the view (higher = stiffer).")]
        [SerializeField, Min(0f)] private float _holdSharpness = 18f;
        [Tooltip("Local presentation only: metres the held item bobs while walking.")]
        [SerializeField, Min(0f)] private float _swayAmplitude = 0.015f;

        private static readonly RaycastHit[] FocusHits = new RaycastHit[16];
        private static readonly RaycastHit[] HoldHits = new RaycastHit[16];
        private static readonly Collider[] AssistHits = new Collider[32];
        private static readonly System.Collections.Generic.List<IInteractable> CandidateBuffer = new(4);

        // The replicated view pitch is only rewritten when it differs by at least this many degrees.
        private const int AimPitchStep = 2;
        private const float MaxAimPitch = 85f;

        // Held-item sweep: skin added to the cast so the pose never jumps, box shrink so flush contact does not count as a hit,
        // clearance kept between the item's underside and the floor, and how long the pitch keeps being published after a grab request.
        private const float HoldSkin = 0.04f;
        private const float HoldBoxScale = 0.9f;
        private const float GroundClearance = 0.03f;
        private const float GrabPublishSeconds = 0.5f;

        private PlayerMovement _movement;
        private PlayerCharacter _character;
        private CamperAnimationCues _animationCues;
        private CharacterController _controller;
        private GnomeStack _stack;
        private CamperAnimationCues _cues;
        private CamperIK _ik;
        private GnomeHoldIK _gnomeHold;
        private BalloonThrower _balloon;
        private bool _isSpawned;
        private float _lastCameraPitch;
        private float _publishPitchUntil;

        /// <summary>
        /// View pitch in whole degrees, written by the owner only while it holds something (nobody else needs it otherwise).
        /// Proxies use it to pose the held item in front of the holder's view.
        /// </summary>
        [Networked] private sbyte AimPitch { get; set; }

        public static PlayerInteractor Local { get; private set; }

        public Transform CarryAnchor => _carryAnchor;

        /// <summary>The movement component; only assigned on the owner (null on proxies).</summary>
        public PlayerMovement Movement => _movement;

        /// <summary>World position of the holder's eyes (the camera anchor).</summary>
        public Vector3 EyePosition
        {
            get
            {
                if (_eye != null)
                    return _eye.position;
                // Fallbacks without a camera anchor: the top of the character capsule, else the carry anchor, else the root.
                if (_controller != null)
                    return transform.TransformPoint(_controller.center + Vector3.up * (_controller.height * 0.5f));
                return _carryAnchor != null ? _carryAnchor.position : transform.position;
            }
        }

        /// <summary>Layers a held item retracts from.</summary>
        public LayerMask HoldObstacleMask => _holdObstacleMask;

        /// <summary>Local presentation: how fast the held item catches up with the view.</summary>
        public float HoldSharpness => _holdSharpness;

        /// <summary>Local presentation: metres the held item bobs while walking.</summary>
        public float SwayAmplitude => _swayAmplitude;
        public float Reach => _reach;
        public PlayerRole Role => _character.Role;

        /// <summary>What the replicated state says this player holds. Game logic reads this one; it never includes a prediction.</summary>
        public Carryable Carried => Carryable.FindHeldBy(this);

        /// <summary>Local player only: holding the right click to throw what the hands carry (standing still, arc shown).</summary>
        public bool IsAimingThrow => _aimItem != null;

        // Local player only: the item being aimed (Bryan, 2026-12-16: "el momento que empiezo a lanzar no me puedo mover hasta lanzar
        // o hasta que cancele la acción con algo como un salto"). Pressing the right click starts the aim, releasing it throws, a jump
        // cancels it. A quick click still throws at once (released on the next frame).
        private Carryable _aimItem;
        private InputAction _aimJump;

        /// <summary>
        /// HUD only: what the local presentation shows in the hands, counting a grab that is predicted but not confirmed yet
        /// and ignoring an item that was just released or placed. Never use it for game rules.
        /// </summary>
        public Carryable CarriedOrPredicted => Carryable.FindHeldOrPredictedBy(this);
        public IInteractable Focused { get; private set; }

        /// <summary>The cooked sausage this player is holding and can eat, if any.</summary>
        public Sausage EdibleCarried
        {
            get
            {
                var carried = Carried;
                return carried != null && carried.TryGetComponent<Sausage>(out var sausage) && sausage.CanBeEatenBy(this)
                    ? sausage
                    : null;
            }
        }

        private void Awake()
        {
            _character = GetComponent<PlayerCharacter>();
            // Volumes that only catch the crosshair (the car's repair spots) live on NoCollision so nobody bumps into them; both
            // roles must see them, whatever the prefab's mask says.
            var crosshairOnly = LayerMask.NameToLayer("NoCollision");
            if (crosshairOnly >= 0)
                _interactionMask |= 1 << crosshairOnly;
            TryGetComponent(out _stack); // Only gnomes can stack.
            TryGetComponent(out _cues); // Only the camper turns his body towards where he walks.
            TryGetComponent(out _ik);
            // Gnomes (the only ones that stack) hold items in their hands; the prefab needs no edit.
            if (_stack != null && !TryGetComponent(out _gnomeHold))
                _gnomeHold = gameObject.AddComponent<GnomeHoldIK>();
            TryGetComponent(out _balloon); // Only gnomes throw water balloons.
            TryGetComponent(out _controller);
            if (_eye == null)
                _eye = FindByName(transform, "CameraAnchor");
            if (_eye == null)
                Debug.LogWarning($"{name}: no CameraAnchor found; held items are posed from the player root.", this);
        }

        // Runs once in Awake; prefabs are not edited, so the anchor is found by name.
        private static Transform FindByName(Transform root, string childName)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == childName)
                    return child;
            }

            return null;
        }

        public override void Spawned()
        {
            _isSpawned = true;
            if (!HasStateAuthority)
                return;

            _movement = GetComponent<PlayerMovement>();
            TryGetComponent(out _animationCues);
            if (!PlayerCharacter.IsLocalHumanObject(this))
                return;

            Local = this;
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _isSpawned = false;
            if (_aimItem != null)
                EndAim();
            if (Local == this)
                Local = null;
        }

        /// <summary>Local player only: asked to take an item, so the view pitch is published right away for its holder pose.</summary>
        public void NoteGrabRequest() => _publishPitchUntil = Time.time + GrabPublishSeconds;

        public override void FixedUpdateNetwork()
        {
            // Local is only assigned to the local human, so a bot never reads the camera (its pitch stays 0 for now).
            if (!HasStateAuthority || Local != this || FirstPersonCamera.Instance == null)
                return;

            // Nobody needs the pitch unless an item is held, about to be (looking at one) or just requested.
            if (Carried == null && Focused is not Carryable && Time.time >= _publishPitchUntil)
                return;

            // Yaw already travels with the NetworkTransform; the pitch only lives on the camera, so publish it, but only
            // on a real change and once more when the view stops (so proxies converge).
            var pitch = Mathf.Clamp(Mathf.Round(FirstPersonCamera.Instance.Pitch), -MaxAimPitch, MaxAimPitch);
            var delta = Mathf.Abs(pitch - AimPitch);
            if (delta >= AimPitchStep || (delta > 0f && Mathf.Approximately(pitch, _lastCameraPitch)))
                AimPitch = (sbyte)pitch;

            _lastCameraPitch = pitch;
        }

        /// <summary>
        /// Where a single holder keeps <paramref name="item"/>: in front of the eyes, following yaw and (clamped) pitch.
        /// <paramref name="presentation"/> also lifts the pose off the floor and retracts it from geometry in the way,
        /// so the item never crosses a wall; without it the pose is the raw hold pose. No smoothing either way (that is
        /// local drawing only). The owner uses the exact camera angles, proxies the replicated pitch.
        /// </summary>
        public bool TryGetHoldPose(Carryable item, bool presentation, out Vector3 position, out Quaternion rotation, bool modelDrop = false)
        {
            position = default;
            rotation = default;
            if (!_isSpawned || item == null)
                return false;

            float pitch, yaw;
            var view = Local == this ? FirstPersonCamera.Instance : null;
            if (view != null)
            {
                pitch = view.Pitch;
                yaw = _movement != null && _movement.IsFrozen ? transform.eulerAngles.y : view.Yaw;
            }
            else
            {
                pitch = AimPitch;
                yaw = transform.eulerAngles.y;
            }

            var eye = EyePosition;
            var eyeHeight = Mathf.Max(0.1f, eye.y - transform.position.y);
            var half = item.HoldHalfExtents;
            // Drawing only: the camper's body turns towards where he walks (CamperAnimationCues), and the item goes with his hands.
            if (presentation && modelDrop && _cues != null)
                yaw += _cues.FacingOffset;
            var aim = Quaternion.Euler(Mathf.Clamp(pitch, _minHoldPitch, _maxHoldPitch), yaw, 0f);

            // Lower by half the item's height so its top edge does not cover the aim.
            var drop = eyeHeight * _holdDropFactor + half.y;
            position = eye + aim * new Vector3(0f, -drop, eyeHeight * _holdDistanceFactor + item.HoldRadius);
            rotation = aim * Quaternion.Euler(item.HoldEuler);

            // Gnome: against its belly, in its hands, for drawing, release and the throw's start alike (the pose depends only on
            // the replicated root, so the authority computes the same one). Only the holder's own first-person view keeps the
            // item in front of the eye, where the player sees it; it blends with the third-person camera.
            if (presentation && _gnomeBodyCarry && _gnomeHold != null && _gnomeHold.TryGetBodyHold(item, out var gnomePosition, out var gnomeRotation))
            {
                var bodyWeight = modelDrop && view != null ? view.ThirdPersonBlend : 1f;
                position = Vector3.Lerp(position, gnomePosition, bodyWeight);
                rotation = Quaternion.Slerp(rotation, gnomeRotation, bodyWeight);
            }

            // Drawing only: the camper holds it against his chest, level with his body, so his arms can really reach its sides.
            if (presentation && modelDrop && _cues != null && _camperBodyCarry)
            {
                var body = Quaternion.Euler(0f, yaw, 0f);
                rotation = body * Quaternion.Euler(item.HoldEuler);
                var forward = body * Vector3.forward;
                var depth = Mathf.Abs(Vector3.Dot(rotation * Vector3.right, forward)) * half.x
                    + Mathf.Abs(Vector3.Dot(rotation * Vector3.up, forward)) * half.y
                    + Mathf.Abs(Vector3.Dot(rotation * Vector3.forward, forward)) * half.z;
                var top = Mathf.Abs(Vector3.Dot(rotation * Vector3.right, Vector3.up)) * half.x
                    + Mathf.Abs(Vector3.Dot(rotation * Vector3.up, Vector3.up)) * half.y
                    + Mathf.Abs(Vector3.Dot(rotation * Vector3.forward, Vector3.up)) * half.z;
                var height = Mathf.Min(eyeHeight * _bodyCarryHeight, eyeHeight * _bodyCarryTop - top);
                var center = transform.position + Vector3.up * height + forward * (_bodyCarryGap + depth);
                if (_ik != null)
                    center += _ik.CarryBob * _bodyCarryFollow;
                position = center - rotation * item.HoldCenter;
            }

            if (presentation)
            {
                // Drawing only (never release placement): a rider's model is drawn lower than its root (GnomeStack.ModelDrop),
                // so its hands go with it. The holder's own view drops it only as far as its third-person camera shows the body.
                if (modelDrop && _stack != null)
                {
                    var shown = view == null ? 1f : view.ThirdPersonBlend;
                    var lower = Vector3.down * (_stack.ModelDrop * shown);
                    position += lower;
                    eye += lower;
                }

                position = LiftAboveGround(eye, position, rotation, item);
                position = RetractFromObstacles(eye, position, rotation, item);
            }

            return true;
        }

        // Raises the pose so the item's underside stays above the floor below it, instead of retracting against the floor.
        private Vector3 LiftAboveGround(Vector3 eye, Vector3 pose, Quaternion rotation, Carryable item)
        {
            var centerOffset = rotation * item.HoldCenter;
            var origin = new Vector3(pose.x, Mathf.Max(eye.y, pose.y), pose.z);
            var count = Physics.RaycastNonAlloc(origin, Vector3.down, HoldHits, 4f, _holdObstacleMask, QueryTriggerInteraction.Ignore);
            var nearest = float.MaxValue;
            var groundY = 0f;
            for (var i = 0; i < count; i++)
            {
                if (HoldHits[i].distance > 0f && HoldHits[i].distance < nearest && !IgnoresForHold(HoldHits[i].collider, item))
                {
                    nearest = HoldHits[i].distance;
                    groundY = HoldHits[i].point.y;
                }
            }

            if (nearest == float.MaxValue)
                return pose;

            var bottom = pose.y + centerOffset.y - item.HoldHalfExtents.y;
            var missing = groundY + GroundClearance - bottom;
            if (missing > 0f)
                pose.y += missing;
            return pose;
        }

        // Sweeps the item's oriented box (a little smaller) from the eye to the pose and stops in front of the first
        // obstacle. The cast reaches HoldSkin past the pose, so an obstacle entering at the edge moves the pose smoothly.
        private Vector3 RetractFromObstacles(Vector3 eye, Vector3 pose, Quaternion rotation, Carryable item)
        {
            var toPose = pose - eye;
            var distance = toPose.magnitude;
            if (distance < 1e-4f)
                return pose;

            var direction = toPose / distance;
            var center = eye + rotation * item.HoldCenter;
            var count = Physics.BoxCastNonAlloc(center, item.HoldHalfExtents * HoldBoxScale, direction, HoldHits, rotation,
                distance + HoldSkin, _holdObstacleMask, QueryTriggerInteraction.Ignore);
            var nearest = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                // A distance of 0 means the box was born overlapping that collider: no usable contact point.
                if (HoldHits[i].distance > 0f && HoldHits[i].distance < nearest && !IgnoresForHold(HoldHits[i].collider, item))
                    nearest = HoldHits[i].distance;
            }

            if (nearest - HoldSkin >= distance)
                return pose;

            var minDistance = Mathf.Max(_minHoldDistance, item.HoldHalfExtents.z + 0.05f);
            return eye + direction * Mathf.Min(distance, Mathf.Max(minDistance, nearest - HoldSkin));
        }

        /// <summary>Whether a collider is not geometry for a held item: this player, other players and the item itself.</summary>
        public bool IgnoresForHold(Collider collider, Carryable item) =>
            collider.transform.IsChildOf(item.transform) || collider.GetComponentInParent<PlayerInteractor>() != null;

        // Local player, 2D: the charging bar sounds while a hold-to-interact fills, rising in pitch; it stops on release or completion.
        private void LateUpdate()
        {
            if (_chargeLoop == null)
                return;

            var filling = Local == this && HoldProgress > 0f && HoldProgress < 1f;
            if (filling)
            {
                if (!_chargeLoop.isPlaying)
                    _chargeLoop.Play();
                _chargeLoop.pitch = Mathf.Lerp(0.95f, 1.2f, HoldProgress);
            }
            else if (_chargeLoop.isPlaying)
            {
                _chargeLoop.Stop();
            }
        }

        private void Update()
        {
            if (Local != this)
                return;

            // Before every early return below, so an aim never outlives the state that allowed it.
            TickAim();

            // Every early return below clears Focused, which also cancels a hold in progress (a kick stuns, so it restarts it).
            if (Focused == null && _holdTarget != null)
                ResetHold();

            // Typing in a text field: gameplay keys are ignored (like GnomePing).
            if (FirstPersonCamera.IsTyping)
            {
                Focused = null;
                return;
            }

            // Stunned or frozen (watched by the camper) players can't pick anything up or drop it, and the camper uses nothing
            // until the gnomes open the burrow's door.
            if ((_movement != null && (_movement.IsStunned || _movement.IsFrozen)) || MatchManager.HoldsMovement(_character))
            {
                Focused = null;
                return;
            }

            // A grab the authority has not confirmed yet: the item is already drawn in the hands, so the interact key does
            // nothing until then (and the item behind it must not be focused, or a double press would take two).
            if (Carried == null && CarriedOrPredicted != null)
            {
                Focused = null;
                return;
            }

            // Right click with an item in the hands (ClickIntent gave the press to the throw): aim while it is held (TickAim throws
            // on release). While aiming nothing else is used.
            var held = Carried;
            if (held != null && _aimItem == null && ClickIntent.SecondaryPressed(ClickAction.ThrowCarried))
                BeginAim(held);

            if (_aimItem != null)
            {
                Focused = null;
                return;
            }

            // Riding on another gnome's head: what is already in the hands can still be used; with empty hands only items can be
            // taken (raised loot is reached from a tower), nothing else is used from up there.
            var riding = _stack != null && _stack.IsRiding;
            if (riding && Carried != null)
            {
                Focused = null;
                if (ClickIntent.PrimaryPressed(ClickAction.UseCarried))
                    UseCarried(Carried);
                return;
            }

            UpdateFocus();
            if (riding)
            {
                // Only taking an item alone (not a second hold on a two-gnome load, no balloons, no hold-E targets).
                if (Focused is not Carryable focusedItem || focusedItem.HolderCount > 0)
                    Focused = null;
                if (Focused != null && ClickIntent.PrimaryPressed(ClickAction.Interact) && Focused.CanInteract(this))
                {
                    NoteInteraction();
                    Focused.Interact(this);
                }

                return;
            }

            // A balloon in the hands: no taking objects (the click throws it instead).
            if (_balloon != null && _balloon.HasBalloon && Focused is Carryable)
                Focused = null;

            // "Hold E" targets are measured here; a tap on them does nothing (the progress just starts).
            if (TickHold())
                return;

            // ClickIntent decided whose click this is (a kick, the camera, a climb...): only its own two actions reach here.
            if (!ClickIntent.PrimaryPressed(ClickAction.Interact) && !ClickIntent.PrimaryPressed(ClickAction.UseCarried))
                return;

            // Eating the cooked sausage wins over whatever is in focus: it is the camper's goal and the prompt promises it.
            var edible = EdibleCarried;
            if (edible != null)
            {
                NoteInteraction();
                edible.RequestEat(this);
            }
            else if (Focused != null && Focused.CanInteract(this))
            {
                NoteInteraction();
                Focused.Interact(this);
            }
            else if (_balloon != null && _balloon.TryFill())
            {
                // Empty hands at the water, nothing focused that accepts E: fill a balloon (below taking a focused object).
                NoteInteraction();
            }
            else
                UseCarried(Carried);
        }

        // Usability telemetry: seconds from the match start to this player's first interaction (once per match file).
        // Also plays the camper's interact jab on every client (owner/bot authority only, stateless presentation).
        private void NoteInteraction()
        {
            if (_animationCues != null)
                _animationCues.PlayInteract();
            if (Telemetry.Enabled && MatchManager.Instance != null && MatchManager.Instance.Phase == MatchPhase.Playing && Telemetry.FirstThisMatch("first_interaction"))
                Telemetry.Begin("first_interaction").Float("seconds", Telemetry.T).Send();
        }

        /// <summary>Local player: how far the current "hold E" is, 0 to 1 (0 when nothing is being held).</summary>
        public float HoldProgress { get; private set; }

        /// <summary>True after a hold interaction starts, including its first frame at zero progress.</summary>
        public bool IsHoldingInteraction => _holdTarget != null;

        /// <summary>Local player: <see cref="HoldProgress"/> in steps of 10 % (0 to 100), so the HUD only rewrites text on a step.</summary>
        public int HoldPercentStep => (int)(HoldProgress * 10f) * 10;

        private IHoldInteractable _holdTarget;
        private float _holdStart;

        private void ResetHold()
        {
            _holdTarget = null;
            HoldProgress = 0f;
        }

        // ---- Bot hold (B1.2): the same "hold E" a human does, driven in FixedUpdateNetwork by the bot's brain. ----

        private IHoldInteractable _botHoldTarget;
        private IInteractable _botHoldInteractable;
        private Component _botHoldComponent;
        private Collider[] _botHoldColliders; // Found once when the hold starts (a hold starts a few times per match, never per tick).
        private Component _botHoldCacheOwner;
        private Collider[] _botHoldCache;
        private float _botHoldElapsed;

        // A bot may stand a bit further than the focus reach, as the authority accepts (see GnomeCage max distance).
        private const float BotHoldReachSlack = 0.75f;

        /// <summary>Bot: how far the current hold is, 0 to 1 (0 when nothing is being held).</summary>
        public float BotHoldProgress { get; private set; }

        /// <summary>Bot: true after the last <see cref="BotHoldTick"/> completed the hold (the action was sent), false after a start or a cancel.</summary>
        public bool BotHoldJustCompleted { get; private set; }

        /// <summary>Bot: whether a hold is in progress.</summary>
        public bool IsBotHolding => _botHoldTarget != null;

        /// <summary>
        /// Bot verb (owner of a bot only): starts holding the interact key on <paramref name="target"/>. Refused when this is not a
        /// bot owned here, the target does not accept it or it is out of reach. The progress is driven by <see cref="BotHoldTick"/>.
        /// </summary>
        public bool BotHold(IHoldInteractable target, IInteractable asInteractable)
        {
            if (target == null || asInteractable == null || _character == null || !_character.IsBotSimulated || !_isSpawned)
                return false;

            if (!asInteractable.CanInteract(this) || target.GetHoldTime(this) <= 0f)
                return false;

            _botHoldComponent = asInteractable as Component;
            if (_botHoldComponent == null)
                return false;

            // The whole networked object (a stone rescue sits on the gnome's child, the cage on its own root).
            // Cached per target: a refused start (out of reach) may be retried every tick and must not allocate each time.
            if (_botHoldCacheOwner != _botHoldComponent || _botHoldCache == null)
            {
                var root = _botHoldComponent.GetComponentInParent<NetworkObject>();
                _botHoldCache = (root != null ? root.transform : _botHoldComponent.transform).GetComponentsInChildren<Collider>(false);
                _botHoldCacheOwner = _botHoldComponent;
            }

            _botHoldColliders = _botHoldCache;
            if (!BotHoldInReach())
            {
                CancelBotHold();
                return false;
            }

            _botHoldTarget = target;
            _botHoldInteractable = asInteractable;
            _botHoldElapsed = 0f;
            BotHoldProgress = 0f;
            BotHoldJustCompleted = false;
            return true;
        }

        /// <summary>
        /// Bot: once per tick (<paramref name="dt"/> is the runner's delta time). Cancels the hold when the target stops accepting
        /// this bot or it is out of reach; at 100 % it completes the action, which sends the RPC the authority validates.
        /// Returns true while the hold goes on, false when it finished or was cancelled.
        /// </summary>
        public bool BotHoldTick(float dt)
        {
            if (_botHoldTarget == null)
                return false;

            if (_character == null || !_character.IsBotSimulated || !_botHoldInteractable.CanInteract(this) || !BotHoldInReach()
                || (_movement != null && (_movement.IsStunned || _movement.IsFrozen)))
            {
                CancelBotHold();
                return false;
            }

            var time = _botHoldTarget.GetHoldTime(this);
            _botHoldElapsed += dt;
            BotHoldProgress = time > 0f ? Mathf.Clamp01(_botHoldElapsed / time) : 1f;
            if (BotHoldProgress < 1f)
                return true;

            var target = _botHoldTarget;
            CancelBotHold();
            BotHoldJustCompleted = true;
            target.OnHoldComplete(this);
            return false;
        }

        /// <summary>Bot: drops the hold in progress (if any).</summary>
        public void CancelBotHold()
        {
            BotHoldJustCompleted = false;
            _botHoldTarget = null;
            _botHoldInteractable = null;
            _botHoldComponent = null;
            _botHoldColliders = null;
            _botHoldElapsed = 0f;
            BotHoldProgress = 0f;
        }

        // ---- Bot tap verbs (B2.1): the same Interact / release a human triggers with E, without camera or keys. ----

        private Component _botTapOwner;
        private Collider[] _botTapCache;

        /// <summary>
        /// Bot verb (owner of a bot only): the tap "E" on <paramref name="target"/> (take, put down, grab the other end of a
        /// <see cref="Carryable"/>). Same mirror predicate (<c>CanInteract</c>) and the same RPC path as the human; refused when this
        /// is not a bot owned here, the player is stunned or frozen, the target is gone or out of reach (focus reach plus latency slack).
        /// </summary>
        public bool TryInteract(IInteractable target)
        {
            var ok = TryInteractInternal(target);
            if (Telemetry.Enabled)
                Telemetry.Begin("bot_verb", _character).Str("verb", "interact").Int("ok", ok ? 1 : 0).Send();
            return ok;
        }

        private bool TryInteractInternal(IInteractable target)
        {
            if (target == null || _character == null || !_character.IsBotSimulated || !_isSpawned)
                return false;

            if (_movement != null && (_movement.IsStunned || _movement.IsFrozen))
                return false;

            // The human's Update gates that no authority checks again: riding (only UseCarried, or taking a loose item alone), a grab still pending, and a
            // water balloon in the hands (no Carryable can be taken).
            if ((_stack != null && _stack.IsRiding && (Carried != null || target is not Carryable riddenItem || riddenItem.HolderCount > 0)) || (Carried == null && CarriedOrPredicted != null) ||
                (_balloon != null && _balloon.HasBalloon && target is Carryable))
                return false;

            // A hold target does nothing on a tap for a human either: holds go through BotHold.
            if (target is IHoldInteractable hold && hold.GetHoldTime(this) > 0f)
                return false;

            // A Unity-destroyed target compares equal to null through the Component overload.
            var component = target as Component;
            if (component == null || !target.CanInteract(this))
                return false;

            if (_botTapOwner != component || _botTapCache == null)
            {
                var root = component.GetComponentInParent<NetworkObject>();
                _botTapCache = (root != null ? root.transform : component.transform).GetComponentsInChildren<Collider>(false);
                _botTapOwner = component;
            }

            var eye = EyePosition;
            var limit = _reach + BotHoldReachSlack;
            var inReach = false;
            for (var i = 0; i < _botTapCache.Length && !inReach; i++)
            {
                var col = _botTapCache[i];
                inReach = col != null && col.enabled && (col.bounds.ClosestPoint(eye) - eye).sqrMagnitude <= limit * limit;
            }

            if (!inReach)
                return false;

            NoteInteraction();
            target.Interact(this);
            return true;
        }

        /// <summary>
        /// Bot verb (owner of a bot only): the item's own use (<see cref="ICarriedUse"/>, e.g. the burrow key at the top of a tower), as
        /// the human's E while riding. Unlike the human's E it never falls back to letting go: false when the item has no use right now.
        /// </summary>
        public bool TryUseCarriedItem()
        {
            var ok = false;
            if (_character != null && _character.IsBotSimulated && _isSpawned && (_movement == null || (!_movement.IsStunned && !_movement.IsFrozen)))
            {
                var carried = Carried;
                if (carried != null && carried.TryGetComponent<ICarriedUse>(out var use))
                {
                    NoteInteraction();
                    ok = use.TryUse(this);
                }
            }

            if (Telemetry.Enabled)
                Telemetry.Begin("bot_verb", _character).Str("verb", "use").Int("ok", ok ? 1 : 0).Send();
            return ok;
        }

        /// <summary>
        /// Bot verb (owner of a bot only): lets go of what it carries, as E does with empty focus. Refused when it carries nothing.
        /// </summary>
        public bool TryRelease()
        {
            var ok = false;
            if (_character != null && _character.IsBotSimulated && _isSpawned)
            {
                var carried = Carried;
                if (carried != null)
                {
                    NoteInteraction();
                    carried.RequestRelease(this);
                    ok = true;
                }
            }

            if (Telemetry.Enabled)
                Telemetry.Begin("bot_verb", _character).Str("verb", "release").Int("ok", ok ? 1 : 0).Send();
            return ok;
        }

        // The target's bounds must be within the reach (plus the slack for latency) of the bot's eyes. A destroyed target counts as out of reach.
        private bool BotHoldInReach()
        {
            if (_botHoldComponent == null || _botHoldColliders == null)
                return false;

            var eye = EyePosition;
            var limit = _reach + BotHoldReachSlack;
            for (var i = 0; i < _botHoldColliders.Length; i++)
            {
                var col = _botHoldColliders[i];
                if (col != null && col.enabled && (col.bounds.ClosestPoint(eye) - eye).sqrMagnitude <= limit * limit)
                    return true;
            }

            return false;
        }

        // Returns true while the focused interactable is a hold target for this player (the tap path must not run).
        // The hold starts only on a fresh press while looking at the target, and restarts if the focus changes, the key is
        // released or the target stops accepting this player.
        private bool TickHold()
        {
            if (Focused is not IHoldInteractable hold || hold.GetHoldTime(this) <= 0f)
            {
                ResetHold();
                return false;
            }

            if (!Focused.CanInteract(this))
            {
                ResetHold();
                return false;
            }

            if (_holdTarget != hold)
            {
                ResetHold();
                if (ClickIntent.PrimaryPressed(ClickAction.Interact))
                {
                    _holdTarget = hold;
                    _holdStart = Time.time;
                }

                return true;
            }

            if (!ClickIntent.PrimaryHeld(ClickAction.Interact))
            {
                ResetHold();
                return true;
            }

            var time = hold.GetHoldTime(this);
            HoldProgress = Mathf.Clamp01((Time.time - _holdStart) / time);
            if (HoldProgress >= 1f)
            {
                ResetHold();
                NoteInteraction();
                hold.OnHoldComplete(this);
            }

            return true;
        }

        // Local owner, every frame while aiming: cancel when the throw is no longer possible or on a jump (the jump itself goes on in
        // PlayerMovement, which never stopped reading it), throw when the right click is released.
        private void TickAim()
        {
            if (_aimItem == null)
                return;

            var item = _aimItem;
            var blocked = Carried != item || !item.CanThrow(this) || GnomePing.WheelBusy || FirstPersonCamera.IsTyping || Cursor.lockState != CursorLockMode.Locked
                          || (_movement != null && (_movement.IsStunned || _movement.IsFrozen)) || MatchManager.HoldsMovement(_character);
            if (blocked || JumpPressed())
            {
                EndAim();
                return;
            }

            if (ClickIntent.SecondaryHeld(ClickAction.ThrowCarried))
                return;

            EndAim();
            ThrowCarried(item);
        }

        private void BeginAim(Carryable item)
        {
            _aimItem = item;
            if (_movement != null)
                _movement.AimHold = true;
            if (ThrowAim.Instance != null)
                ThrowAim.Instance.Begin(this, item);
        }

        private void EndAim()
        {
            _aimItem = null;
            if (_movement != null)
                _movement.AimHold = false;
            if (ThrowAim.Instance != null)
                ThrowAim.Instance.End();
        }

        private bool JumpPressed()
        {
            if (_aimJump == null && InputSystem.actions != null)
                _aimJump = InputSystem.actions.FindAction("Player/Jump");
            return _aimJump != null && _aimJump.WasPressedThisFrame();
        }

        // Local owner: the camper's interact jab or the gnome's throw gesture (both stateless RPCs of presentation), then the
        // authority throws the item along the camera's forward, which is where the crosshair points.
        private void ThrowCarried(Carryable carried)
        {
            NoteInteraction();
            if (Role == PlayerRole.Gnome && _movement != null)
                _movement.PlayCoopGesture(PlayerMovement.CoopGesture.Throw);

            var view = FirstPersonCamera.Instance;
            carried.RequestThrow(this, view != null ? view.transform.forward : transform.forward);
        }

        // The item's own use first (e.g. fill the bucket), then put the log on the campfire or pour the bucket on it
        // if it is in reach, otherwise eat it (sausage) or let it go.
        private void UseCarried(Carryable carried)
        {
            if (carried == null)
                return;

            NoteInteraction();
            if (carried.TryGetComponent<ICarriedUse>(out var use) && use.TryUse(this))
                return;

            var fire = FireplaceManager.Instance;
            if (fire != null && fire.CanPlace(this))
            {
                fire.RequestPlace(this);
                return;
            }

            if (fire != null && fire.CanPour(this))
            {
                fire.RequestPour(this);
                return;
            }

            // A full bucket in reach of the fire but blocked (grace, a pour in progress) is kept: E must not drop it.
            if (fire != null && fire.PourBlockedMessage(this) != null)
                return;

            var edible = EdibleCarried;
            if (edible != null)
                edible.RequestEat(this);
            else
                carried.RequestRelease(this);
        }

        // What the crosshair dot means (AimMargin): first what is exactly under it (a thin cast along the crosshair line, from the
        // camera, which in third person is metres behind; reach counts from the player's body, feet to eyes, so things on the floor
        // in front of the feet count too). Props with an interactable that refuses this player are looked past; anything else
        // under the dot (a wall, the ground) ends the exact pass. If nothing usable was under it, the usable thing in reach closest
        // to the dot within the margin, visible from the camera. Only if none, the unusable one under the dot (its prompt says why).
        private void UpdateFocus()
        {
            var previous = Focused;
            Focused = null;
            // The gathering zone offers the door throughout its area, independently of aim and pickup reach.
            var lobbyDoor = LobbyFlow.Instance != null ? LobbyFlow.Instance.DoorInteraction(this) : null;
            if (lobbyDoor != null)
            {
                Focused = lobbyDoor;
                return;
            }
            var view = FirstPersonCamera.Instance;
            if (view == null)
                return;

            var cameraPosition = view.transform.position;
            var forward = view.transform.forward;
            var eye = EyePosition;
            var feet = transform.position;

            // Hits nearer than the player along the crosshair (between camera and body) are behind the player: never focus them.
            var behind = Mathf.Max(0f, Vector3.Dot(eye - cameraPosition, forward) - _behindTolerance);
            var length = behind + _behindTolerance + _reach + (eye - feet).magnitude;
            var count = Physics.SphereCastNonAlloc(cameraPosition, _aimRadius, forward, FocusHits, length, _interactionMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(FocusHits, 0, count, HitDistanceComparer.Instance);

            IInteractable underDot = null;
            for (var i = 0; i < count; i++)
            {
                var hit = FocusHits[i];
                if (hit.distance < behind || hit.transform.IsChildOf(transform))
                    continue;

                var candidate = PickInteractable(hit.collider);
                if (candidate == null)
                    break; // Something solid under the dot: what is behind it is hidden.

                // A cast born overlapping reports a zero point: use the collider's centre then.
                var point = hit.distance > 0f ? hit.point : hit.collider.bounds.center;
                if (DistanceToBody(point, feet, eye) > _reach)
                    continue;

                if (candidate.CanInteract(this))
                {
                    Focused = candidate;
                    return;
                }

                underDot ??= candidate;
            }

            Focused = PickInMargin(cameraPosition, forward, feet, eye, behind, previous) ?? underDot;
        }

        // The usable interactable in reach of the body closest to the dot, inside the margin (the one focused last frame gets a few
        // extra degrees), and seen from the camera. The camper, whose camera sits metres behind, gets a wider margin and, when
        // nothing is near the dot, the usable thing in reach most straight ahead of its body (seen from its eyes). Null when none.
        private IInteractable PickInMargin(Vector3 cameraPosition, Vector3 forward, Vector3 feet, Vector3 eye, float behind, IInteractable previous)
        {
            var camper = _character != null && _character.Role == PlayerRole.Camper;
            var marginAngle = camper ? _camperMarginAngle : _marginAngle;
            var marginRadius = camper ? _camperMarginRadius : _marginRadius;
            var coneAngle = camper ? _camperBodyConeAngle : 0f;
            if (marginAngle <= 0f && marginRadius <= 0f && coneAngle <= 0f)
                return null;

            var count = Physics.OverlapCapsuleNonAlloc(feet, eye, _reach, AssistHits, _interactionMask, QueryTriggerInteraction.Ignore);
            var bestAngle = float.MaxValue;
            IInteractable best = null;
            var bodyForward = transform.forward;
            bodyForward.y = 0f;
            bodyForward.Normalize();
            var bestCone = float.MaxValue;
            IInteractable bestAhead = null;
            for (var i = 0; i < count; i++)
            {
                var collider = AssistHits[i];
                if (collider.transform.IsChildOf(transform) || DistanceToBody(collider.ClosestPointOnBounds(eye), feet, eye) > _reach)
                    continue;

                var candidate = PickInteractable(collider);
                if (candidate == null || !candidate.CanInteract(this))
                    continue;

                var sticky = ReferenceEquals(candidate, previous) ? _stickyDegrees : 0f;
                var off = AimMargin.OffDot(cameraPosition, forward, collider, out var lateral, out var nearest);
                if (Vector3.Dot(nearest - cameraPosition, forward) >= behind &&
                    AimMargin.Within(off - sticky, lateral, marginAngle, marginRadius) && off - sticky < bestAngle &&
                    Visible(cameraPosition, nearest, candidate, behind))
                {
                    bestAngle = off - sticky;
                    best = candidate;
                }

                if (coneAngle <= 0f || best != null)
                    continue;

                // Body cone (camper): flat angle between the body's facing and the thing, plus a little for distance.
                var bodyPoint = collider.ClosestPointOnBounds(eye);
                var flat = bodyPoint - feet;
                flat.y = 0f;
                var flatDistance = flat.magnitude;
                var coneOff = flatDistance > 0.05f ? Vector3.Angle(bodyForward, flat / flatDistance) : 0f;
                var score = coneOff + _camperBodyConeDistanceWeight * flatDistance - sticky;
                if (coneOff - sticky > coneAngle || score >= bestCone || !Visible(eye, bodyPoint, candidate, 0f))
                    continue;

                bestCone = score;
                bestAhead = candidate;
            }

            return best ?? bestAhead;
        }

        // Nothing solid between the camera and the point but the player and the target itself (what lies between the camera and the
        // player, nearer than <behind>, does not count: the exact pass ignores it too).
        private bool Visible(Vector3 cameraPosition, Vector3 point, IInteractable target, float behind)
        {
            var to = point - cameraPosition;
            var distance = to.magnitude;
            if (distance < 0.05f)
                return true;

            var count = Physics.RaycastNonAlloc(cameraPosition, to / distance, FocusHits, distance - 0.05f, _interactionMask, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var hit = FocusHits[i].collider;
                if (FocusHits[i].distance < behind || hit.transform.IsChildOf(transform))
                    continue;
                hit.GetComponentsInParent(false, CandidateBuffer);
                var own = false;
                for (var k = 0; k < CandidateBuffer.Count; k++)
                    own |= ReferenceEquals(CandidateBuffer[k], target);
                if (!own)
                    return false;
            }

            return true;
        }

        // Distance from a point to the player's body, seen as the segment from the feet to the eyes.
        private static float DistanceToBody(Vector3 point, Vector3 feet, Vector3 eye)
        {
            var segment = eye - feet;
            var lengthSqr = segment.sqrMagnitude;
            var t = lengthSqr > 1e-6f ? Mathf.Clamp01(Vector3.Dot(point - feet, segment) / lengthSqr) : 0f;
            return Vector3.Distance(point, feet + segment * t);
        }

        private sealed class HitDistanceComparer : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly HitDistanceComparer Instance = new();

            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }

        // Nested interactables (e.g. the grill inside the campfire): prefer the first one that accepts this player right now.
        private IInteractable PickInteractable(Collider collider)
        {
            collider.GetComponentsInParent(false, CandidateBuffer);
            for (var i = 0; i < CandidateBuffer.Count; i++)
            {
                if (CandidateBuffer[i].CanInteract(this))
                    return CandidateBuffer[i];
            }

            return CandidateBuffer.Count > 0 ? CandidateBuffer[0] : null;
        }
    }
}
