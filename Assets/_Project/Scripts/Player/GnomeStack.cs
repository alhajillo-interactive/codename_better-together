using BetterTogether.Localization;
using System.Collections.Generic;
using BetterTogether.Audio;
using BetterTogether.Combat;
using BetterTogether.Diagnostics;
using BetterTogether.Fireplace;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Match;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.Player
{
    /// <summary>
    /// Lets gnomes climb on top of each other to form a tower. Aim at a gnome and press Attack to climb on its tower,
    /// press Jump to hop off. The rider is carried by whoever is below it and the base walks slower for every gnome it
    /// carries. Kicking the base topples everyone above it.
    /// Shared mode: every gnome owns its networked <see cref="Mount"/> (the gnome right below it) and only writes that;
    /// every client then poses riders on their mounts in LateUpdate, before the camera follows them.
    /// </summary>
    [RequireComponent(typeof(PlayerMovement))]
    [DefaultExecutionOrder(-300)]
    public class GnomeStack : NetworkBehaviour
    {
        [Header("Tower")]
        [Tooltip("Most gnomes in a tower, counting the base.")]
        [SerializeField, Min(1)] private int _maxTowerHeight = 3;
        [Tooltip("Metres above a gnome's root where its rider's root sits.")]
        [SerializeField, Min(0f)] private float _seatHeight = 0.62f;
        [Tooltip("Metres above a gnome's root where its rider's model stands (top of the head, hat squashed). The rider's model is " +
                 "drawn lower by Seat Height minus this; its root, reach and collisions keep the seat.")]
        [SerializeField, Min(0f)] private float _visualSeatHeight = 0.33f;
        [Tooltip("Speed (m/s) at which a rider's model settles onto the head below, or springs back when it gets off.")]
        [SerializeField, Min(0.1f)] private float _visualSettleSpeed = 4f;
        [Tooltip("Extra room (m) needed above the bodies of a tower before a gnome may climb it (nothing solid there).")]
        [SerializeField, Min(0f)] private float _headroomMargin = 0.1f;
        [Tooltip("Walk and sprint speed multiplier of a gnome for every gnome it carries above it.")]
        [SerializeField, Range(0.1f, 1f)] private float _speedPerRider = 0.85f;

        [Header("Climbing")]
        [Tooltip("How far from this gnome's eyes (along the crosshair) a gnome can be to climb on it.")]
        [SerializeField, Min(0f)] private float _reach = 1.6f;
        [Tooltip("Metres behind the eyes (towards the camera) where the aim starts, so a gnome right beside you still counts.")]
        [SerializeField, Min(0f)] private float _aimBackTolerance = 0.35f;
        [Tooltip("Largest distance between the camera ray and a gnome's body for it to count as aimed.")]
        [SerializeField, Min(0f)] private float _aimRadius = 0.3f;
        [Tooltip("Margin round the crosshair dot (degrees): when no gnome is exactly under it, the one in reach closest to the dot within this angle counts.")]
        [SerializeField, Range(0f, 20f)] private float _marginAngle = 8f;
        [Tooltip("The same margin in metres from the crosshair line, for a gnome right beside you.")]
        [SerializeField, Min(0f)] private float _marginRadius = 0.2f;
        [Tooltip("Extra degrees the aimed gnome keeps before the aim jumps to another one (no flicker between two).")]
        [SerializeField, Min(0f)] private float _stickyDegrees = 3f;
        [Tooltip("Height of a gnome's body above its root; the aim checks the line from the root to this height.")]
        [SerializeField, Min(0f)] private float _bodyHeight = 0.6f;
        [Tooltip("Layers that can block the line of sight to the aimed gnome.")]
        [SerializeField] private LayerMask _aimMask = ~0;
        [Tooltip("Seconds after getting off (or being dropped) before the gnome can climb again.")]
        [SerializeField, Min(0f)] private float _remountCooldown = 0.4f;
        [Tooltip("Seconds the climb takes to ease from where the gnome stood up to the seat.")]
        [SerializeField, Min(0f)] private float _climbTime = 0.12f;

        [Header("Dismount")]
        [Tooltip("Forward speed of the hop when getting off.")]
        [SerializeField] private float _dismountForward = 1.5f;
        [Tooltip("Upward speed of the push when the tower topples.")]
        [SerializeField] private float _dismountUp = 3f;
        [Tooltip("Seconds without control after the hop.")]
        [SerializeField, Min(0f)] private float _dismountStun = 0.1f;
        [Tooltip("Jump height (m) when getting off voluntarily with the jump key; higher than a normal jump. Toppling keeps Dismount Up.")]
        [SerializeField, Min(0f)] private float _towerJumpHeight = 0.9f;

        [Header("Passing items")]
        [Tooltip("Seconds after passing an item before this gnome can pass another one.")]
        [SerializeField, Min(0f)] private float _handOffCooldown = 0.35f;

        [Header("Throw (V2)")]
        [Tooltip("Apex of a thrown rider above the seat it leaves (m).")]
        [SerializeField, Min(0f)] private float _throwHeight = 2.5f;
        [Tooltip("Horizontal distance a thrown rider covers before coming back to seat height (m).")]
        [SerializeField, Min(0f)] private float _throwDistance = 5f;

        [Tooltip("Speed (m/s) at which a thrown gnome that hits the camper bounces back off it.")]
        [SerializeField, Min(0f)] private float _bulletBounceBack = 2f;
        [Tooltip("Apex (m) of the little hop a thrown gnome makes when it bounces off the camper.")]
        [SerializeField, Min(0f)] private float _bulletBounceHeight = 0.8f;

        [Tooltip("Seconds a bot waits (A la de tres) between a human rider asking to be thrown and the throw (B2.3).")]
        [SerializeField, Min(0f)] private float _throwCountdownSeconds = 0.9f;

        [Header("Feedback")]
        [Tooltip("Field of view added for a moment on the local camera when climbing.")]
        [SerializeField] private float _mountFovPunch = 3f;
        [Tooltip("Seconds the field of view takes to ease back after climbing.")]
        [SerializeField] private float _mountFovPunchTime = 0.2f;
        [Tooltip("Heard by everyone, from where the gnome climbs.")]
        [SerializeField] private SoundCue _mountSfx;
        [Tooltip("Heard by everyone, from where the gnome gets off.")]
        [SerializeField] private SoundCue _dismountSfx;
        [Tooltip("Bot gnomes only (humans talk on the voice chat): its murmur when it climbs a tower. May be empty.")]
        [SerializeField] private SoundCue _botTowerSfx;
        [Tooltip("Bot gnomes only: its balancing mumbles now and then while it rides a tower. May be empty.")]
        [SerializeField] private SoundCue _botBalanceSfx;
        [Tooltip("Seconds between two balancing mumbles of a bot rider (random in this range).")]
        [SerializeField] private Vector2 _botBalanceInterval = new(4f, 8f);
        private float _nextBalance;
        private bool IsBotVoice => _character != null && _character.IsBot;

        private const float MinSightHeight = 0.15f;
        private const float SightMargin = 0.02f;

        private static readonly List<GnomeStack> _all = new();

        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private PlayerMovement _movement;
        private PlayerCharacter _character;
        private PlayerInteractor _interactor;
        private Kickable _kickable;
        private Petrifiable _petrifiable;
        private BalloonThrower _balloon;
        private CharacterController _controller;
        private InputAction _jump;
        private float _nextHandOffTime;
        private GnomeStack _aimed;
        private float _nextClimbTime;
        private bool _dismountRequested;
        private ChangeDetector _changes;
        private Vector3 _lastFreePosition;
        private Vector3 _climbFrom;
        private float _climbStartTime;
        private bool _climbing;
        private bool _mountHadMount;
        private Transform _model;
        private Vector3 _modelRest;
        private float _visualDrop;
        private bool _isSpawned;
        private bool _wasTowerFrozen;
        // Authority-local (never replicated): a human rider asked this bot mount to throw it; the throw happens when the timer ends.
        private TickTimer _throwTimer;
        private Vector3 _throwDirection;
        private GnomeStack _throwRider;
        // Authority-local (never replicated): while thrown, this gnome is a "bullet" that knocks the camper down on contact.
        private float _bulletUntil;
        private float _bulletSince;
        private Vector3 _bulletDirection;

        [Networked] private GnomeStack MountRef { get; set; }

        /// <summary>The local player's stack component, if it is a gnome.</summary>
        public static GnomeStack Local { get; private set; }

        /// <summary>The gnome this one is standing on, or null when on the ground. Safe to read at any time.</summary>
        public GnomeStack Mount
        {
            get
            {
                if (!_isSpawned)
                    return null;

                var mount = MountRef;
                return mount != null && mount != this && mount._isSpawned && mount.Object != null && mount.Object.IsValid ? mount : null;
            }
        }

        public bool IsRiding => Mount != null;

        /// <summary>
        /// True while any gnome below this one in the tower is stone. Derived on every peer from the mounts and the
        /// stone flag that each gnome's own authority replicates, so it needs no state or RPC of its own.
        /// </summary>
        public bool IsTowerFrozen
        {
            get
            {
                var current = Mount;
                for (var i = 0; i <= _maxTowerHeight && current != null; i++)
                {
                    if (current._petrifiable != null && current._petrifiable.IsStone)
                        return true;

                    current = current.Mount;
                }

                return false;
            }
        }

        /// <summary>The interactor that carries things for this gnome.</summary>
        public PlayerInteractor Interactor => _interactor;

        /// <summary>The gnome standing directly on this one; if several claim it, the one with the lowest player id.</summary>
        public GnomeStack Rider
        {
            get
            {
                GnomeStack best = null;
                foreach (var other in _all)
                {
                    if (other != this && other.Mount == this && (best == null || other.OwnerId < best.OwnerId))
                        best = other;
                }

                return best;
            }
        }

        /// <summary>The gnome at the bottom of this tower (this one when on the ground).</summary>
        public GnomeStack Base
        {
            get
            {
                var current = this;
                for (var i = 0; i <= _maxTowerHeight; i++)
                {
                    var mount = current.Mount;
                    if (mount == null)
                        break;

                    current = mount;
                }

                return current;
            }
        }

        /// <summary>The gnome at the top of this tower (this one when nobody is on it).</summary>
        public GnomeStack Top
        {
            get
            {
                var current = this;
                for (var i = 0; i <= _maxTowerHeight; i++)
                {
                    var rider = current.Rider;
                    if (rider == null)
                        break;

                    current = rider;
                }

                return current;
            }
        }

        /// <summary>Gnomes in this tower, from its base to its top.</summary>
        public int TowerHeight => Base.RidersAbove + 1;

        /// <summary>Gnomes on top of this one, up to the top of the tower.</summary>
        public int RidersAbove
        {
            get
            {
                var count = 0;
                var current = this;
                for (var i = 0; i <= _maxTowerHeight; i++)
                {
                    current = current.Rider;
                    if (current == null)
                        break;

                    count++;
                }

                return count;
            }
        }

        /// <summary>Where this gnome's root is posed: on its mount's seat when riding, otherwise where it really is.</summary>
        public Vector3 PosedPosition => Posed(0);

        /// <summary>Presentation: how far below its root this gnome's model is drawn right now (it rides on heads lower than the seat).</summary>
        public float ModelDrop => _visualDrop;

        /// <summary>Where this gnome's model stands: its posed root, lowered onto the heads below when it rides.</summary>
        public Vector3 VisualFeet => PosedPosition + Vector3.down * VisualDrop(0);

        /// <summary>Metres above this gnome's root where its rider's root sits.</summary>
        public float SeatHeight => _seatHeight;

        /// <summary>Where this gnome's rider sits.</summary>
        public Vector3 SeatPosition => PosedPosition + Vector3.up * _seatHeight;

        /// <summary>Owner only: the gnome under the crosshair within reach, or null.</summary>
        public GnomeStack Aimed => Local == this && _aimed != null && _aimed._isSpawned ? _aimed : null;

        /// <summary>Owner only: whether pressing Attack now would climb on <see cref="Aimed"/>.</summary>
        public bool CanClimbAimed => EvaluateClimb(Aimed, out _);

        /// <summary>Owner only: why <see cref="Aimed"/> can't be climbed right now, for the HUD; null when it can or nothing is aimed.</summary>
        public string ClimbBlockReason
        {
            get
            {
                EvaluateClimb(Aimed, out var reason);
                return reason;
            }
        }

        private int OwnerId => _isSpawned && Object != null && Object.IsValid ? Object.StateAuthority.PlayerId : int.MaxValue;

        private void Awake()
        {
            _movement = GetComponent<PlayerMovement>();
            _character = GetComponent<PlayerCharacter>();
            _interactor = GetComponent<PlayerInteractor>();
            _kickable = GetComponent<Kickable>();
            _petrifiable = GetComponent<Petrifiable>();
            _controller = GetComponent<CharacterController>();
            TryGetComponent(out _balloon);
            var animator = GetComponentInChildren<Animator>(true);
            _model = _petrifiable != null && _petrifiable.Visual != null ? _petrifiable.Visual : animator != null ? animator.transform : null;
            if (_model == transform)
                _model = null; // never move the root itself
            if (_model != null)
                _modelRest = _model.localPosition;
        }

        public override void Spawned()
        {
            _isSpawned = true;
            _all.Add(this);
            _changes = GetChangeDetector(ChangeDetector.Source.SimulationState);
            _lastFreePosition = transform.position;

            if (!HasStateAuthority)
                return;

            _movement.Teleported += HandleTeleported;
            if (!PlayerCharacter.IsLocalHumanObject(this))
                return;

            Local = this;
            _jump = InputSystem.actions.FindAction("Player/Jump");
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _isSpawned = false;
            _throwTimer = default;
            _throwRider = null;
            _all.Remove(this);
            _movement.Teleported -= HandleTeleported;
            if (Local == this)
                Local = null;
        }

        private void Update()
        {
            if (!_isSpawned || Local != this)
                return;

            UpdateAim();

            // The hop itself runs in LateUpdate, after PlayerMovement.Update has seen (and ignored) this same press.
            // Space, or the right click while riding (ClickIntent: Dismount), hops off.
            if (!GnomePing.WheelBusy && IsRiding && ((_jump != null && _jump.WasPressedThisFrame()) || ClickIntent.SecondaryPressed(ClickAction.Dismount))
                && !_movement.IsFrozen && !IsTowerFrozen)
                _dismountRequested = true;

            // Holding something in a tower: the right click passes it on (climbing needs empty hands).
            if (TryHandOff() || IsRiding)
                return;

            // With a water balloon in the hands the click throws it instead (BalloonThrower).
            if (_balloon != null && _balloon.HasBalloon)
                return;

            if (ClickIntent.PrimaryPressed(ClickAction.Climb))
                TryClimb();
        }

        // The right click (ClickIntent: PassCarried) passes the item to the rider above, or to the mount below when there is none.
        private bool TryHandOff()
        {
            if (_interactor == null || Time.time < _nextHandOffTime || IsTowerFrozen || !ClickIntent.SecondaryPressed(ClickAction.PassCarried))
                return false;

            var carried = _interactor.Carried;
            if (carried == null)
                return false;

            var target = Rider != null && Rider._interactor != null && carried.CanHandOff(_interactor, Rider._interactor, out _) ? Rider : Mount;
            if (target == null || target._interactor == null)
                return false;

            if (carried.CanHandOff(_interactor, target._interactor, out _))
            {
                carried.RequestHandOff(_interactor, target._interactor);
                _nextHandOffTime = Time.time + _handOffCooldown;
            }

            return true;
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority)
                return;

            _movement.LoadMultiplier = Mathf.Pow(_speedPerRider, RidersAbove);
            TickThrowRequest();
            TickBullet();

            var towerFrozen = IsTowerFrozen;
            if (towerFrozen && !_wasTowerFrozen && Telemetry.Enabled)
                Telemetry.Begin("tower_frozen").Int("height", TowerHeight).Send();
            _wasTowerFrozen = towerFrozen;

            if (_movement.IsRiding || MountRef != null)
                TickRiding();
        }

        // Owner only: ends the ride when something invalidates it, otherwise keeps the body on the seat.
        private void TickRiding()
        {
            var mount = Mount;
            if (mount == null || !MatchManager.AllowsInteraction || _movement.IsStunned)
            {
                // A stun here usually is a knockback already applied (e.g. Petrifiable's release hop), which flies the gnome off.
                if (mount != null && _movement.IsStunned)
                    DropCarried();
                ClearMount();
                return;
            }

            // The gnome below got off or fell, so the whole stack above it falls too.
            var mountRides = mount.Mount != null && !ChainContains(mount, this);
            var mountLeft = _mountHadMount && !mountRides;
            _mountHadMount = mountRides;
            if (mountLeft || TowerToppled(mount))
            {
                DropCarried();
                ClearMount();
                _movement.ApplyKnockback(TopplePushDirection(mount) * _dismountForward + Vector3.up * _dismountUp, _dismountStun);
                return;
            }

            // Someone below crouched (decided from the replicated flag, so no RPC): the rider steps off.
            if (ChainHasCrouching(mount))
            {
                DropCarried();
                ClearMount();
                return;
            }

            if (LosesRace(mount) || LosesCycle() || (Rider == null && TowerHeight > _maxTowerHeight))
            {
                ClearMount();
                return;
            }

            // Replicate roughly the right spot, so the camper's gaze and raycasts see the rider where it sits.
            transform.position = mount.SeatPosition;
        }

        // Falling off with something in the hands: it stays where the gnome was.
        private void DropCarried()
        {
            var carried = _interactor != null ? _interactor.Carried : null;
            if (carried != null)
                carried.RequestRelease(_interactor, transform.position, DropReason.Fall);
        }

        private void HandleTeleported()
        {
            // The teleport already moved the body and enabled the controller; just let go of the mount.
            if (_movement.IsRiding || MountRef != null)
                ClearMount();
        }

        private void LateUpdate()
        {
            // LateUpdate also runs before Spawned / after Despawned, when networked state can't be read.
            if (!_isSpawned)
                return;

            if (_dismountRequested)
            {
                _dismountRequested = false;
                if (Local == this && IsRiding && !IsTowerFrozen)
                    Dismount();
            }

            var mount = Mount;
            SetRidingBody(mount != null);
            if (mount == null)
            {
                _climbing = false;
                _lastFreePosition = transform.position;
            }
            else
            {
                transform.position = ClimbBlend(mount.SeatPosition);
            }

            SettleModel();
        }

        // Presentation only: the seat sits higher than a gnome's head (the reach heights of the levels depend on it), so a rider's
        // model is lowered onto the head below. Derived from the replicated mounts, so every peer (late joiners too) agrees.
        private void SettleModel()
        {
            if (_model == null)
                return;
            var target = VisualDrop(0);
            if (Mathf.Approximately(target, _visualDrop) && target == 0f)
                return; // at rest: leave the model alone (GnomeCapture moves it while the gnome is carried)
            _visualDrop = Mathf.MoveTowards(_visualDrop, target, _visualSettleSpeed * Time.deltaTime);
            _model.localPosition = _modelRest + Vector3.down * _visualDrop;
        }

        // How far below its root this gnome's model is drawn: one seat-to-head gap for every gnome under it.
        private float VisualDrop(int depth)
        {
            var mount = depth <= _maxTowerHeight ? Mount : null;
            return mount != null ? mount.VisualDrop(depth + 1) + Mathf.Max(0f, mount._seatHeight - mount._visualSeatHeight) : 0f;
        }

        public override void Render()
        {
            // Tower poses follow the replicated mounts on every peer (late joiners included); a gnome in the middle carries.
            var rider = Rider;
            _movement.PresentTower(rider != null, rider == null && IsRiding, rider != null ? RidersAbove : 0);

            // The mount is networked, so this runs on every client: everyone hears the climb and the hop.
            foreach (var change in _changes.DetectChanges(this))
            {
                if (change != nameof(MountRef))
                    continue;

                if (Mount == null)
                {
                    _dismountSfx.PlayAt(transform.position);
                    continue;
                }

                _mountSfx.PlayAt(transform.position);
                if (IsBotVoice)
                {
                    _botTowerSfx.PlayAt(transform.position + Vector3.up * 0.5f);
                    _nextBalance = Time.time + Random.Range(_botBalanceInterval.x, _botBalanceInterval.y);
                }

                if (!HasStateAuthority) // The owner starts its own blend when it climbs.
                    BeginClimbBlend(_lastFreePosition);
            }

            // A bot balancing on top of a tower mumbles now and then (from the replicated mount: every peer, late joiners too).
            if (_botBalanceSfx != null && IsRiding && IsBotVoice && Time.time >= _nextBalance)
            {
                _nextBalance = Time.time + Random.Range(_botBalanceInterval.x, _botBalanceInterval.y);
                _botBalanceSfx.PlayAt(transform.position + Vector3.up * 0.5f);
            }
        }

        private void BeginClimbBlend(Vector3 from)
        {
            _climbFrom = from;
            _climbStartTime = Time.time;
            _climbing = true;
        }

        // Eases from where the gnome stood up to the seat, then sticks exactly to the seat.
        private Vector3 ClimbBlend(Vector3 seat)
        {
            if (!_climbing)
                return seat;

            var t = _climbTime > 0f ? (Time.time - _climbStartTime) / _climbTime : 1f;
            if (t >= 1f)
            {
                _climbing = false;
                return seat;
            }

            return Vector3.Lerp(_climbFrom, seat, 1f - (1f - t) * (1f - t));
        }

        private Vector3 Posed(int depth)
        {
            var mount = depth <= _maxTowerHeight ? Mount : null;
            return mount != null ? mount.Posed(depth + 1) + Vector3.up * mount._seatHeight : transform.position;
        }

        // The rider has no collider of its own (it would push the mount and block raycasts) while it sits on the seat.
        private void SetRidingBody(bool riding)
        {
            if (_controller.enabled == riding)
                _controller.enabled = !riding;
        }

        // Riders have no collider and the base's is thin, so aim by distance from the camera ray to each gnome's body.
        private void UpdateAim()
        {
            var previous = _aimed;
            _aimed = null;
            var view = FirstPersonCamera.Instance;
            if (view == null || IsRiding || !MatchManager.AllowsInteraction || _character.Role != PlayerRole.Gnome)
                return;

            // The crosshair line, started level with this gnome's eyes: in third person the camera is metres behind, and the
            // reach along the ray must count from the gnome, not from the camera (it used to leave almost no reach at all).
            var eye = _interactor != null ? _interactor.EyePosition : transform.position + Vector3.up * _bodyHeight;
            var origin = view.AimStartNear(eye, _aimBackTolerance);
            var direction = view.transform.forward;
            var bestAlong = float.MaxValue;
            foreach (var other in _all)
            {
                if (other == this || other._character.Role != PlayerRole.Gnome)
                    continue;

                var feet = other.VisualFeet;
                var along = ClosestOnRay(origin, direction, feet, feet + Vector3.up * _bodyHeight, _reach + _aimBackTolerance, out var onBody);
                if (along >= bestAlong || (origin + direction * along - onBody).sqrMagnitude > _aimRadius * _aimRadius)
                    continue;

                // Aiming at the feet would test the ground; look at least a little above the root.
                onBody.y = Mathf.Max(onBody.y, feet.y + Mathf.Min(MinSightHeight, _bodyHeight));
                if (HasLineOfSight(origin, onBody, other))
                {
                    bestAlong = along;
                    _aimed = other;
                }
            }

            if (_aimed == null)
                AimInMargin(view.transform.position, origin, direction, eye, previous);
        }

        // Nothing exactly under the dot: the gnome in reach closest to the dot within the margin (AimMargin, the same rule as the
        // E interactions), measured from the camera so it matches the screen; the one aimed last frame keeps a few extra degrees.
        private void AimInMargin(Vector3 camera, Vector3 origin, Vector3 direction, Vector3 eye, GnomeStack previous)
        {
            var bestAngle = float.MaxValue;
            foreach (var other in _all)
            {
                if (other == this || other._character.Role != PlayerRole.Gnome)
                    continue;

                var feet = other.VisualFeet;
                var off = BetterTogether.Interaction.AimMargin.OffDot(camera, direction, feet, _bodyHeight, out var lateral, out var nearest);
                if (Vector3.Distance(eye, nearest) > _reach)
                    continue;

                var sticky = other == previous ? _stickyDegrees : 0f;
                if (!BetterTogether.Interaction.AimMargin.Within(off - sticky, lateral, _marginAngle, _marginRadius) || off - sticky >= bestAngle)
                    continue;

                nearest.y = Mathf.Max(nearest.y, feet.y + Mathf.Min(MinSightHeight, _bodyHeight));
                if (!HasLineOfSight(origin, nearest, other))
                    continue;

                bestAngle = off - sticky;
                _aimed = other;
            }
        }

        // Closest point of the segment a-b to the ray segment [origin, origin + direction * reach]; returns the distance along the ray.
        private static float ClosestOnRay(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, float reach, out Vector3 onSegment)
        {
            var segment = b - a;
            var offset = origin - a;
            var segmentSqr = segment.sqrMagnitude;
            var f = Vector3.Dot(segment, offset);
            var c = Vector3.Dot(direction, offset);
            var bDot = Vector3.Dot(direction, segment);
            var denominator = segmentSqr - bDot * bDot;

            // Closest points of two lines (the ray has unit length per unit of s), then clamped to both segments.
            var s = denominator > 1e-6f ? Mathf.Clamp((bDot * f - c * segmentSqr) / denominator, 0f, reach) : 0f;
            var t = segmentSqr > 1e-6f ? Mathf.Clamp01((bDot * s + f) / segmentSqr) : 0f;
            s = Mathf.Clamp(bDot * t - c, 0f, reach);

            onSegment = a + segment * t;
            return s;
        }

        // Nothing may stand between the camera and the gnome except its own tower and the local player.
        private bool HasLineOfSight(Vector3 origin, Vector3 target, GnomeStack other)
        {
            var toTarget = target - origin;
            var distance = toTarget.magnitude;
            if (distance < 0.001f)
                return true;

            var count = Physics.RaycastNonAlloc(origin, toTarget / distance, _hits, Mathf.Max(0f, distance - SightMargin), _aimMask, QueryTriggerInteraction.Ignore);
            var otherBase = other.Base;
            for (var i = 0; i < count; i++)
            {
                var hitTransform = _hits[i].transform;
                if (hitTransform.IsChildOf(transform))
                    continue;

                var stack = _hits[i].collider.GetComponentInParent<GnomeStack>();
                if (stack == null || stack.Base != otherBase)
                    return false;
            }

            return true;
        }

        // Shared by the HUD and the climb itself. The remount cooldown is not part of it: it would only flicker the prompt.
        private bool EvaluateClimb(GnomeStack aimed, out string reason)
        {
            reason = null;
            if (aimed == null || !_isSpawned)
                return false;

            if (TryGetComponent<GnomeCapture>(out var own) && own.IsCaptured)
                reason = Loc.T("torre.atrapado");
            else if (_movement.IsFrozen)
                reason = Loc.T("torre.petrificado");
            else if (TowerHasStone(aimed))
                reason = Loc.T("torre.torre_petrificada");
            else if (aimed.TryGetComponent<GnomeCapture>(out var capture) && capture.IsCaptured)
                reason = Loc.T("torre.otro_atrapado");
            else if (_movement.IsStunned)
                reason = Loc.T("torre.aturdido");
            else if (_movement.IsCrouching)
                reason = Loc.T("torre.agachado");
            else if (TowerHasCrouching(aimed))
                reason = Loc.T("torre.otro_agachado");
            else if (_interactor != null && _interactor.Carried != null)
                reason = Loc.T("torre.manos_ocupadas");
            else if (aimed.Base == this)
                reason = Loc.T("torre.propia");
            else if (TowerHasStunned(aimed))
                reason = Loc.T("torre.otro_aturdido");
            else
            {
                var height = aimed.TowerHeight;
                var total = height + 1 + RidersAbove;
                if (height >= _maxTowerHeight)
                    reason = Loc.T("torre.llena", height, _maxTowerHeight);
                else if (total > _maxTowerHeight)
                    reason = Loc.T("torre.no_caben", total, _maxTowerHeight);
                else if (!HasHeadroom(aimed))
                    reason = Loc.T("torre.sin_sitio");
            }

            return reason == null;
        }

        private static int _headroomMask;

        // Room above the top of the tower for this gnome and the ones riding it: nothing solid (a ledge, a cap, a beam) where their
        // bodies would be, so nobody climbs into a ceiling and gets stuck or bumped. A capsule as wide as the gnome, from the seat up.
        private bool HasHeadroom(GnomeStack aimed)
        {
            if (_controller == null)
                return true;

            if (_headroomMask == 0)
                _headroomMask = LayerMask.GetMask("Environment");

            var seat = aimed.Top.SeatPosition;
            var radius = _controller.radius * 0.9f;
            var height = _controller.height * (1 + RidersAbove) + _headroomMargin;
            var bottom = seat + Vector3.up * (radius + 0.05f);
            var top = seat + Vector3.up * Mathf.Max(radius + 0.05f, height - radius);
            return !Physics.CheckCapsule(bottom, top, radius, _headroomMask, QueryTriggerInteraction.Ignore);
        }

        private void TryClimb()
        {
            var aimed = Aimed;
            if (aimed == null || Time.time < _nextClimbTime || !MatchManager.AllowsInteraction || !EvaluateClimb(aimed, out _))
                return;

            BeginClimbBlend(transform.position);
            SetMount(aimed.Top);
            SetRidingBody(true);
            if (CameraPunch.Instance != null)
                CameraPunch.Instance.PunchFov(_mountFovPunch, _mountFovPunchTime);
        }

        // Getting off with a jump: clearing the mount first makes PlayerMovement simulate the hop on this tick.
        private void Dismount()
        {
            var view = FirstPersonCamera.Instance;
            DismountJump(view != null ? view.transform.forward : transform.forward);
        }

        // Shared by the human (camera forward) and the bot (RequestDismount): the same hop, same height, same stun.
        private void DismountJump(Vector3 direction)
        {
            var forward = Vector3.ProjectOnPlane(direction, Vector3.up);
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : transform.forward;

            ClearMount();
            _movement.ApplyKnockback(forward * _dismountForward + Vector3.up * _movement.JumpSpeedForHeight(_towerJumpHeight), _dismountStun);
        }

        // ---------------- Bot verbs (B2.1): same predicates as the human, no camera or keys ----------------

        /// <summary>
        /// Bot verb (owner of a bot only): climb onto <paramref name="target"/>'s tower. Same predicate as the prompt
        /// (<see cref="EvaluateClimb"/>, empty hands included) plus the human's reach: the target's body centre within
        /// <see cref="_reach"/> of this gnome's eyes with a clear line of sight (<see cref="_aimMask"/>).
        /// </summary>
        public bool TryClimbOnto(GnomeStack target)
        {
            var ok = TryClimbOntoInternal(target);
            if (Telemetry.Enabled)
                Telemetry.Begin("bot_verb", _character).Str("verb", "climb").Int("ok", ok ? 1 : 0).Send();
            return ok;
        }

        private bool TryClimbOntoInternal(GnomeStack target)
        {
            if (_character == null || !_character.IsBotSimulated)
                return false;

            return ClimbOntoCore(target, true);
        }

        // Shared by the bot verb and the test hook. A target that left is a Unity-null: refused.
        private bool ClimbOntoCore(GnomeStack target, bool requireReach)
        {
            if (target == null || !_isSpawned || !target._isSpawned || IsRiding)
                return false;

            if (!EvaluateClimb(target, out _))
                return false;

            // The human's own gates (cooldown, phase, roles, reach); the test hook keeps its old, laxer behaviour.
            if (requireReach)
            {
                if (Time.time < _nextClimbTime || !MatchManager.AllowsInteraction || _character.Role != PlayerRole.Gnome ||
                    target._character.Role != PlayerRole.Gnome || (_balloon != null && _balloon.HasBalloon))
                    return false;

                var eye = _interactor != null ? _interactor.EyePosition : transform.position + Vector3.up * _bodyHeight;
                var center = target.PosedPosition + Vector3.up * (_bodyHeight * 0.5f);
                if ((center - eye).sqrMagnitude > _reach * _reach || !HasLineOfSight(eye, center, target))
                    return false;
            }

            // The camera FOV punch of the human climb is local presentation of the human's own view: not for a bot.
            BeginClimbBlend(transform.position);
            SetMount(target.Top);
            SetRidingBody(true);
            return true;
        }

        /// <summary>
        /// Bot verb (owner of a bot only): pass the carried item to the rider above (<paramref name="up"/>) or the mount below, as the
        /// human's click / right click. Same mirror predicate (<see cref="Carryable.CanHandOff"/>), cooldown and RPC.
        /// </summary>
        public bool TryPassCarried(bool up)
        {
            var ok = false;
            if (_isSpawned && _character != null && _character.IsBotSimulated && _interactor != null && Time.time >= _nextHandOffTime && !IsTowerFrozen)
            {
                var carried = _interactor.Carried;
                var target = up ? Rider : Mount;
                if (carried != null && target != null && target._interactor != null && carried.CanHandOff(_interactor, target._interactor, out _))
                {
                    carried.RequestHandOff(_interactor, target._interactor);
                    _nextHandOffTime = Time.time + _handOffCooldown;
                    ok = true;
                }
            }

            if (Telemetry.Enabled)
                Telemetry.Begin("bot_verb", _character).Str("verb", "pass").Int("ok", ok ? 1 : 0).Send();
            return ok;
        }

        /// <summary>
        /// Bot verb (owner of a bot only): get off the tower. With <paramref name="jump"/> it is the human hop
        /// (<see cref="_towerJumpHeight"/>) towards <paramref name="direction"/>; without it, just step off.
        /// Refused when not riding, frozen or the tower is frozen.
        /// </summary>
        public bool RequestDismount(bool jump, Vector3 direction)
        {
            var ok = _isSpawned && _character != null && _character.IsBotSimulated && IsRiding && !_movement.IsFrozen && !IsTowerFrozen;
            if (ok)
            {
                if (jump)
                    DismountJump(direction);
                else
                    ClearMount();
            }

            if (Telemetry.Enabled)
                Telemetry.Begin("bot_verb", _character).Str("verb", "dismount").Int("ok", ok ? 1 : 0).Send();
            return ok;
        }

        // ---------------- Throw (V2): the gnome below launches its rider ----------------

        /// <summary>
        /// Mirror predicate of <see cref="RPC_Thrown"/>: this gnome (any level of a tower) has a rider and both can act.
        /// The thrower checks it to show the prompt; the rider's authority checks it again before flying.
        /// </summary>
        public bool CanThrowRider(out GnomeStack rider)
        {
            rider = _isSpawned ? Rider : null;
            return rider != null && rider._isSpawned && MatchManager.AllowsInteraction && !IsTowerFrozen && !_movement.IsStunned &&
                !_movement.IsFrozen && !rider._movement.IsStunned && !rider._movement.IsFrozen;
        }

        /// <summary>Owner of the thrower: asks the rider's authority to leave the seat flying along <paramref name="direction"/>.</summary>
        public bool ThrowRider(Vector3 direction)
        {
            if (!HasStateAuthority || !CanThrowRider(out var rider))
            {
                if (Telemetry.Enabled && _character != null && _character.IsBotSimulated)
                    Telemetry.Begin("bot_verb", _character).Str("verb", "throw").Int("ok", 0).Send();
                return false;
            }

            rider.RPC_Thrown(Id, direction);
            _movement.PlayCoopGesture(PlayerMovement.CoopGesture.Throw);
            if (Telemetry.Enabled && _character != null && _character.IsBotSimulated)
                Telemetry.Begin("bot_verb", _character).Str("verb", "throw").Int("ok", 1).Send();
            return true;
        }

        // ---- Contract with humans (B2.3): a human riding a bot asks for the throw; the bot never throws a human on its own ----

        /// <summary>True when the gnome below is a bot (a human rider may ask it to throw).</summary>
        private bool MountIsBot => Mount != null && Mount._character != null && Mount._character.IsBot;

        /// <summary>Local human: T would ask the bot below to throw this gnome (same predicate its authority checks).</summary>
        public bool CanRequestThrow
        {
            get
            {
                if (!_isSpawned || !MountIsBot)
                    return false;

                return Mount.CanThrowRider(out var rider) && rider == this;
            }
        }

        /// <summary>Local human, riding a bot: asks it to throw this gnome along <paramref name="direction"/> after its countdown.</summary>
        public bool RequestThrowFromMount(Vector3 direction)
        {
            if (!CanRequestThrow)
                return false;

            Mount.RPC_RequestThrow(direction);
            return true;
        }

        /// <summary>
        /// Runs on the bot mount's authority. Accepts only from the rider's own client, with the mirror predicate
        /// (<see cref="CanThrowRider"/>), then counts down and throws if it still holds.
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestThrow(Vector3 direction, RpcInfo info = default)
        {
            if (!_isSpawned || _character == null || !_character.IsBotSimulated || _throwTimer.IsRunning || !CanThrowRider(out var rider))
                return;
            // Only the rider's own client may ask in its name. A call made on this very peer carries no remote source.
            var owner = rider.Object.StateAuthority;
            if (rider.Mount != this || (info.Source != owner && !(info.Source == PlayerRef.None && Runner.LocalPlayer == owner)))
                return;

            _throwRider = rider;
            _throwDirection = direction;
            _throwTimer = TickTimer.CreateFromSeconds(Runner, _throwCountdownSeconds);
            if (Telemetry.Enabled)
                Telemetry.Begin("bot_verb", _character).Str("verb", "throw_request").Int("ok", 1).Send();
        }

        /// <summary>Bot mount, authority only: a request is waiting for its countdown (A la de tres). Not replicated.</summary>
        public bool ThrowCountdownRunning => _throwTimer.IsRunning;

        // Authority only, in FixedUpdateNetwork.
        private void TickThrowRequest()
        {
            if (!_throwTimer.IsRunning || !_throwTimer.Expired(Runner))
                return;

            _throwTimer = default;
            var rider = _throwRider;
            _throwRider = null;
            // Still valid: the same rider is on us and both can act. Otherwise the request just lapses.
            if (rider != null && _character != null && _character.IsBotSimulated && CanThrowRider(out var current) && current == rider)
                ThrowRider(_throwDirection);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_Thrown(NetworkBehaviourId throwerId, Vector3 direction, RpcInfo info = default)
        {
            // Same predicate as the thrower, evaluated on this rider's authority with its own up-to-date mount.
            if (!_isSpawned || !Runner.TryFindBehaviour(throwerId, out GnomeStack thrower) || Mount != thrower || !thrower.CanThrowRider(out var rider) || rider != this)
                return;
            // Only the gnome underneath may throw: a call made on this very peer carries no remote source.
            // Note: the thrower's stun timer is not replicated, so a stunned thrower is only stopped by its own client's check.
            if (info.Source != thrower.Object.StateAuthority && !(info.Source == PlayerRef.None && Runner.LocalPlayer == thrower.Object.StateAuthority))
                return;

            var flat = Vector3.ProjectOnPlane(direction, Vector3.up);
            flat = flat.sqrMagnitude > 0.0001f ? flat.normalized : thrower.transform.forward;
            var up = _movement.LaunchSpeedForApex(_throwHeight);
            var flight = 2f * up / Mathf.Max(_movement.Gravity, 0.01f);
            ClearMount();
            _movement.ApplyKnockback(flat * _movement.KnockbackSpeedForDistance(_throwDistance, flight) + Vector3.up * up, 0f);
            _movement.PlayCoopGesture(PlayerMovement.CoopGesture.Thrown);
            BecomeBullet(flat, flight);
            if (Telemetry.Enabled)
                Telemetry.Begin("gnome_thrown").Send();
        }

        // Authority only: for one flight this gnome knocks down the camper it touches.
        private void BecomeBullet(Vector3 flatDirection, float flight)
        {
            _bulletDirection = flatDirection;
            _bulletSince = Time.time;
            // Until it lands; the cap only covers a flight that never touches ground (e.g. stuck on a wall).
            _bulletUntil = Time.time + flight * 2f + 0.5f;
        }

        // Authority only, every tick of a flight: the first camper touched is knocked down (validated again by its authority)
        // and the bullet bounces back off it.
        private void TickBullet()
        {
            if (_bulletUntil <= 0f)
                return;
            // A bullet lasts until the gnome is back on the ground (the first ticks still touch the thrower's head).
            if (Time.time > _bulletUntil || (Time.time > _bulletSince + 0.2f && _controller != null && _controller.isGrounded))
            {
                _bulletUntil = 0f;
                return;
            }

            var campers = CamperKnockdown.All;
            for (var i = 0; i < campers.Count; i++)
            {
                var camper = campers[i];
                if (!camper.CanBeHitFrom(transform.position))
                    continue;

                camper.RPC_Hit(Id, _bulletDirection);
                _bulletUntil = 0f;
                _movement.ApplyKnockback(-_bulletDirection * _bulletBounceBack + Vector3.up * _movement.LaunchSpeedForApex(_bulletBounceHeight), 0.3f);
                if (Telemetry.Enabled)
                    Telemetry.Begin("bullet_gnome_hit").Send();
                return;
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Test hook: launch this gnome (authority) as if thrown, toward <paramref name="target"/>.</summary>
        public void TestThrowAt(Vector3 target)
        {
            if (!HasStateAuthority)
                return;

            var flat = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
            var distance = flat.magnitude;
            flat = distance > 0.01f ? flat / distance : transform.forward;
            var up = _movement.LaunchSpeedForApex(1.2f);
            var flight = 2f * up / Mathf.Max(_movement.Gravity, 0.01f);
            _movement.ApplyKnockback(flat * _movement.KnockbackSpeedForDistance(distance + 1f, flight) + Vector3.up * up, 0f);
            _movement.PlayCoopGesture(PlayerMovement.CoopGesture.Thrown);
            BecomeBullet(flat, flight);
        }

        /// <summary>Test hook (multi-peer smoke test): climb onto a gnome as if it were aimed and clicked.</summary>
        public bool TestClimbOnto(GnomeStack target)
        {
            return HasStateAuthority && ClimbOntoCore(target, false);
        }
#endif

        private void SetMount(GnomeStack mount)
        {
            MountRef = mount;
            _movement.IsRiding = mount != null;
            _mountHadMount = mount != null && mount.Mount != null && !ChainContains(mount, this);
        }

        // Owner only. The controller comes back right away so the hop that may follow can move the body.
        private void ClearMount()
        {
            SetMount(null);
            _climbing = false;
            _wasTowerFrozen = false;
            _nextClimbTime = Time.time + _remountCooldown;
            SetRidingBody(false);
        }

        // The base of the tower (the only one with a collider) was kicked: everyone above falls.
        private bool TowerToppled(GnomeStack mount)
        {
            var current = mount;
            for (var i = 0; i <= _maxTowerHeight && current != null; i++)
            {
                if (current._kickable != null && current._kickable.IsStunned)
                    return true;

                current = current.Mount;
            }

            return false;
        }

        // A rider can't stay on a gnome that crouches; every gnome of the chain from <paramref name="start"/> down is checked.
        private static bool ChainHasCrouching(GnomeStack start)
        {
            var current = start;
            for (var i = 0; i <= start._maxTowerHeight + 1 && current != null; i++)
            {
                if (current._movement.IsCrouching)
                    return true;

                current = current.Mount;
            }

            return false;
        }

        private static bool TowerHasCrouching(GnomeStack gnome)
        {
            var current = gnome.Top;
            for (var i = 0; i <= gnome._maxTowerHeight + 1 && current != null; i++)
            {
                if (current._movement.IsCrouching)
                    return true;

                current = current.Mount;
            }

            return false;
        }

        // A frozen tower can't take more riders: someone in it, from its top down, is stone.
        private static bool TowerHasStone(GnomeStack gnome)
        {
            var current = gnome.Top;
            for (var i = 0; i <= gnome._maxTowerHeight + 1 && current != null; i++)
            {
                if (current._petrifiable != null && current._petrifiable.IsStone)
                    return true;

                current = current.Mount;
            }

            return false;
        }

        private static bool TowerHasStunned(GnomeStack gnome)
        {
            // Everyone above a stunned gnome would be toppled the moment we climb, so look at the whole tower.
            var current = gnome.Top;
            for (var i = 0; i <= gnome._maxTowerHeight + 1 && current != null; i++)
            {
                if (current._kickable != null && current._kickable.IsStunned)
                    return true;

                current = current.Mount;
            }

            return false;
        }

        private Vector3 TopplePushDirection(GnomeStack mount)
        {
            // The camper kicked the tower, so everyone falls the way the kick pushes: from the nearest camper through the base.
            var basePosition = mount.Base.PosedPosition;
            Vector3? camper = null;
            var nearest = float.MaxValue;
            foreach (var character in PlayerCharacter.All)
            {
                var distance = (character.transform.position - basePosition).sqrMagnitude;
                if (character.Role == PlayerRole.Camper && distance < nearest)
                {
                    nearest = distance;
                    camper = character.transform.position;
                }
            }

            var away = camper.HasValue ? Vector3.ProjectOnPlane(basePosition - camper.Value, Vector3.up) : Vector3.zero;
            if (away.sqrMagnitude < 0.0001f)
            {
                var random = Random.insideUnitCircle.normalized;
                return new Vector3(random.x, 0f, random.y);
            }

            return Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * away.normalized;
        }

        // Two gnomes climbed on the same one in the same tick: the one with the lowest player id keeps the seat.
        private bool LosesRace(GnomeStack mount)
        {
            var id = OwnerId;
            foreach (var other in _all)
            {
                if (other != this && other.Mount == mount && other.OwnerId < id)
                    return true;
            }

            return false;
        }

        // Two gnomes climbed on each other in the same tick: the one with the highest player id gets off.
        // True if walking down from start, through the mounts, reaches target (a cycle partner is not a gnome that fell).
        private bool ChainContains(GnomeStack start, GnomeStack target)
        {
            var current = start;
            for (var i = 0; i <= _maxTowerHeight + 1 && current != null; i++)
            {
                if (current == target)
                    return true;

                current = current.Mount;
            }

            return false;
        }

        private bool LosesCycle()
        {
            var highest = OwnerId;
            var current = Mount;
            for (var i = 0; i <= _maxTowerHeight + 1 && current != null; i++)
            {
                if (current == this)
                    return OwnerId >= highest;

                highest = Mathf.Max(highest, current.OwnerId);
                current = current.Mount;
            }

            return false;
        }
    }
}
