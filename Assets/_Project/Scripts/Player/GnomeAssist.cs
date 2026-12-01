using System.Collections.Generic;
using BetterTogether.Diagnostics;
using BetterTogether.Interaction;
using BetterTogether.Match;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.Player
{
    /// <summary>
    /// V2 cooperative moves between gnomes (Docs/v2/nivel-D-alturas.md):
    /// <list type="bullet">
    /// <item><b>Boost</b> (R): push the gnome next to you up to a 1.2 m ledge.</item>
    /// <item><b>Throw</b> (T): launch the gnome riding on your head (see <see cref="GnomeStack.ThrowRider"/>).</item>
    /// </list>
    /// Shared mode: the helper never owns the other gnome, so the boost travels as an RPC to the target's state authority,
    /// which validates it with the same <see cref="CanBoost"/> predicate the helper used and launches its own movement.
    /// No networked state: the launch itself is the replicated movement. Late joiners need nothing; if the master or either
    /// player leaves, an RPC in flight is simply dropped (the target authority finds no helper and ignores it).
    /// </summary>
    [RequireComponent(typeof(GnomeStack), typeof(PlayerMovement))]
    public class GnomeAssist : NetworkBehaviour
    {
        [Header("Boost")]
        [Tooltip("Horizontal distance (m) between the two gnomes for a boost.")]
        [SerializeField, Min(0.1f)] private float _boostReach = 1.1f;
        [Tooltip("Extra distance (m) the target's authority accepts, because it sees the helper slightly in the past.")]
        [SerializeField, Min(0f)] private float _latencyTolerance = 0.6f;
        [Tooltip("Apex of the boost above the feet (m). Design: reaches a 1.2 m ledge.")]
        [SerializeField, Min(0f)] private float _boostHeight = 1.3f;
        [Tooltip("Horizontal speed (m/s) along the helper's view, so the boosted gnome lands on the ledge in front.")]
        [SerializeField, Min(0f)] private float _boostForward = 1.2f;
        [Tooltip("Seconds before the same gnome can be boosted again (checked by its authority).")]
        [SerializeField, Min(0f)] private float _boostCooldown = 0.8f;
        [Header("Pull up")]
        [Tooltip("Horizontal distance (m) between the gnome on the ledge and the one below for a pull-up.")]
        [SerializeField, Min(0.1f)] private float _pullReach = 1f;
        [Tooltip("Smallest drop (m) between the two gnomes for a pull-up (lower than this a jump does it).")]
        [SerializeField, Min(0f)] private float _pullMinHeight = 0.4f;
        [Tooltip("Largest drop (m) between the two gnomes for a pull-up. Design: 0.85 m.")]
        [SerializeField, Min(0f)] private float _pullMaxHeight = 0.85f;
        [Tooltip("How far (m) above the ledge the pulled gnome flies, so it clears the one pulling.")]
        [SerializeField, Min(0f)] private float _pullClearance = 0.55f;
        [Tooltip("How far (m) past the puller the pulled gnome lands, on the ledge.")]
        [SerializeField, Min(0.3f)] private float _pullInset = 0.5f;
        [Tooltip("Seconds before the same gnome can pull up again (about the length of the PullUp gesture).")]
        [SerializeField, Min(0f)] private float _pullCooldown = 1.2f;
        [Tooltip("Seconds between two taunts (B) of this gnome; about the length of the taunt animation.")]
        [SerializeField, Min(0f)] private float _emoteCooldown = 2f;

        private const float HeadHeight = 0.4f;
        private static int _environmentMask;
        private static int EnvironmentMask => _environmentMask != 0 ? _environmentMask : (_environmentMask = LayerMask.GetMask("Environment"));

        private static readonly List<GnomeAssist> _all = new();

        private GnomeStack _stack;
        private PlayerMovement _movement;
        private GnomeCapture _capture;
        private PlayerCharacter _character;
        private InputAction _boost;
        private InputAction _throw;
        private InputAction _emote;
        private bool _isSpawned;
        private float _nextBoostTime;
        private float _nextEmoteTime;
        private float _nextPullTime;
        // Authority-local only (never replicated): the pull this gnome is waiting to be launched by, and when its yank happens.
        private GnomeAssist _pullHelper;
        // Authority-local only: a pull goes straight up first; once the feet clear the ledge it moves over the edge towards this point.
        private bool _pullOver;
        private bool _pullBrake;
        private Vector3 _pullLanding;
        private Vector3 _pullStart;
        private float _pullLedgeY;
        private float _pullOverUntil;
        private float _pullAt;
        private float _lastPulledTime = -100f;
        // Authority-local only (never replicated): last time this gnome was launched by a boost.
        private float _lastBoostedTime = -100f;

        /// <summary>This client's gnome, if it plays one.</summary>
        public static GnomeAssist Local { get; private set; }

        /// <summary>Owner only: the gnome a boost would launch right now, or null.</summary>
        public GnomeAssist BoostTarget { get; private set; }

        /// <summary>Owner only: a bot nearby that offers its hands (BotOffer 1) and would boost this gnome when R is pressed, or null.</summary>
        public GnomeAssist HandsOfferTarget => BoostTarget != null && BoostTarget.OffersHands ? BoostTarget : null;

        /// <summary>Owner only: the gnome below that R would pull up onto this ledge right now, or null.</summary>
        public GnomeAssist PullTarget { get; private set; }

        /// <summary>Owner only: a bot above that offers its hands (BotOffer 1) and would pull this gnome up when R is pressed, or null.</summary>
        public GnomeAssist PullRequestTarget { get; private set; }

        /// <summary>Bot authority: how many pulls it sent because a human asked (the brain watches it to know a request was served).</summary>
        public int RequestedPullsServed { get; private set; }

        /// <summary>This gnome is a bot offering hands to boost a human (replicated BotOffer 1).</summary>
        public bool OffersHands => _isSpawned && _character != null && _character.BotOffer == 1;

        /// <summary>
        /// Bot authority only: lets the brain choose the flat direction of a boost a human asked for with R (B3.2 bait and switch). It is
        /// called after the request was validated, so the launch is always one the human asked for; null keeps the human's own direction.
        /// </summary>
        public System.Func<GnomeAssist, Vector3, Vector3> BoostRequestDirection { get; set; }

        /// <summary>Horizontal distance (m) a boost carries the target: its forward speed times the airtime of the boost apex.</summary>
        public float BoostHorizontalReach => _boostForward * 2f * Mathf.Sqrt(2f * _boostHeight / 9.81f);

        /// <summary>Bot authority: how many boosts it sent because a human asked (the brain watches it to know a request was served).</summary>
        public int RequestedBoostsServed { get; private set; }

        /// <summary>Bot authority: the human whose request was served last (the brain only counts the human of its job).</summary>
        public GnomeAssist LastServedRequester { get; private set; }

        /// <summary>Owner only: true when T would throw the rider.</summary>
        public bool CanThrow => _isSpawned && _stack.CanThrowRider(out _);

        private void Awake()
        {
            _stack = GetComponent<GnomeStack>();
            _movement = GetComponent<PlayerMovement>();
            _capture = GetComponent<GnomeCapture>();
            _character = GetComponent<PlayerCharacter>();
        }

        public override void Spawned()
        {
            _isSpawned = true;
            _all.Add(this);
            if (PlayerCharacter.IsLocalHumanObject(this))
            {
                Local = this;
                _boost = InputSystem.actions.FindAction("Player/Boost");
                _throw = InputSystem.actions.FindAction("Player/Throw");
                _emote = InputSystem.actions.FindAction("Player/Emote");
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _isSpawned = false;
            _all.Remove(this);
            BoostTarget = null;
            PullTarget = null;
            PullRequestTarget = null;
            _pullHelper = null;
            if (Local == this)
                Local = null;
        }

        private void Update()
        {
            if (!_isSpawned || Local != this)
                return;

            BoostTarget = FindBoostTarget();
            FindPullTargets();
            if (Cursor.lockState != CursorLockMode.Locked || FirstPersonCamera.IsTyping)
                return;

            // The target's authority ignores boosts inside its cooldown; the helper waits the same time so it neither spams
            // the RPC nor plays a gesture that launches nobody.
            if (_boost != null && _boost.WasPressedThisFrame() && PullTarget != null)
            {
                // Looking down from a ledge at a gnome below: R pulls it up (it wins over a boost); inside the cooldown it does nothing.
                if (Time.time >= _nextPullTime)
                    SendPullUp(PullTarget, 0f);
            }
            else if (_boost != null && _boost.WasPressedThisFrame() && PullRequestTarget != null && Time.time >= _nextBoostTime)
            {
                // A bot on the ledge offers its hands: R asks it to pull us up (the human always presses the key).
                _nextBoostTime = Time.time + _boostCooldown;
                PullRequestTarget.RPC_RequestPullUp(Id);
            }
            else if (_boost != null && _boost.WasPressedThisFrame() && BoostTarget != null && BoostTarget.OffersHands && Time.time >= _nextBoostTime)
            {
                // A bot offering its hands: R asks it; the human is the one launched, so the bot does the boost (RPC_RequestBoost).
                _nextBoostTime = Time.time + _boostCooldown;
                BoostTarget.RPC_RequestBoost(Id, ViewForward());
            }
            else if (_boost != null && _boost.WasPressedThisFrame() && BoostTarget != null && Time.time >= _nextBoostTime)
            {
                _nextBoostTime = Time.time + _boostCooldown;
                BoostTarget.RPC_Boost(Id, ViewForward());
                _movement.PlayCoopGesture(PlayerMovement.CoopGesture.Boost);
            }
            else if (_throw != null && _throw.WasPressedThisFrame())
            {
                // No rider to throw: when riding a bot, T asks it for the throw.
                if (!_stack.ThrowRider(ViewForward()))
                    _stack.RequestThrowFromMount(ViewForward());
            }
            else if (_emote != null && _emote.WasPressedThisFrame() && Time.time >= _nextEmoteTime && IsFree())
            {
                // Taunt the camper: one-shot presentation, the clip lasts about as long as the cooldown.
                _nextEmoteTime = Time.time + _emoteCooldown;
                _movement.PlayCoopGesture(PlayerMovement.CoopGesture.Taunt);
            }
        }

        private GnomeAssist FindBoostTarget()
        {
            GnomeAssist best = null;
            var bestDistance = float.MaxValue;
            foreach (var other in _all)
            {
                // Same runner only: in a multi-peer test every peer's gnomes share this static list.
                if (other.Runner != Runner || !CanBoost(other, 0f))
                    continue;

                var distance = FlatDistance(other);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = other;
                }
            }

            return best;
        }

        /// <summary>
        /// Mirror predicate: can this gnome boost <paramref name="target"/>? Both must stand on their own feet, free and close.
        /// The helper calls it with no tolerance to show the prompt; the target's authority adds <see cref="_latencyTolerance"/>.
        /// </summary>
        public bool CanBoost(GnomeAssist target, float tolerance)
        {
            return target != null && target != this && _isSpawned && target._isSpawned && MatchManager.AllowsInteraction &&
                IsFree() && target.IsFree() && FlatDistance(target) <= _boostReach + tolerance
                && Mathf.Abs(transform.position.y - target.transform.position.y) < _pullMinHeight; // A gnome on a ledge pulls instead.
        }

        // Owner only: the gnome below that looks reachable from this ledge (in front of the view), and the bot above that would pull us.
        private void FindPullTargets()
        {
            PullTarget = null;
            PullRequestTarget = null;
            if (!IsFree())
                return;

            var forward = ViewForward();
            var bestDistance = float.MaxValue;
            foreach (var other in _all)
            {
                if (other.Runner != Runner || other == this)
                    continue;

                if (CanPullUp(other, 0f))
                {
                    var offset = other.transform.position - transform.position;
                    offset.y = 0f;
                    var distance = offset.magnitude;
                    if (distance < bestDistance && (distance < 0.2f || Vector3.Dot(offset / distance, forward) >= 0.3f))
                    {
                        bestDistance = distance;
                        PullTarget = other;
                    }
                }
                else if (other.OffersHands && other.CanPullUp(this, 0f))
                {
                    PullRequestTarget = other;
                }
            }
        }

        /// <summary>
        /// Mirror predicate: can this gnome, standing on a ledge, pull <paramref name="target"/> up? The target must be below by
        /// <see cref="_pullMinHeight"/> to <see cref="_pullMaxHeight"/> and within <see cref="_pullReach"/> horizontally; both stand free.
        /// The helper calls it with no tolerance to show the prompt; the target's authority adds latency tolerance.
        /// </summary>
        public bool CanPullUp(GnomeAssist target, float tolerance)
        {
            if (target == null || target == this || !_isSpawned || !target._isSpawned || !MatchManager.AllowsInteraction
                || !IsFree() || !target.IsFree() || FlatDistance(target) > _pullReach + tolerance)
                return false;

            var drop = transform.position.y - target.transform.position.y;
            // A small margin on the prompt too: a gnome on a 0.85 m ledge stands 0.8500x above one on the floor.
            var slack = tolerance > 0f ? 0.1f : 0.02f;
            // At the hatch of the mushroom house (PullReachZone) the gnomes outside reach further down, through a known clear hole.
            var maxDrop = PullReachZone.MaxHeightAt(transform.position, _pullMaxHeight, out var inZone);
            if (drop < _pullMinHeight - slack || drop > maxDrop + slack)
                return false;

            if (inZone)
                return true;

            // Nothing solid along the arm: out over the edge at head height, then down to the other head (a wall or a corner would make
            // the pull go through it). A straight line between the heads cut the ledge itself when the puller stood back from its edge.
            var head = Vector3.up * HeadHeight;
            var from = transform.position + head;
            var to = target.transform.position + head;
            var over = new Vector3(to.x, from.y, to.z);
            return !Physics.Linecast(from, over, EnvironmentMask, QueryTriggerInteraction.Ignore)
                && !Physics.Linecast(over, to, EnvironmentMask, QueryTriggerInteraction.Ignore);
        }

        private bool IsFree() =>
            !_stack.IsRiding && _stack.Rider == null && !_movement.IsAirborne && !_movement.IsStunned && !_movement.IsFrozen &&
            !_movement.IsCaptured && (_capture == null || !_capture.IsCaptured);

        private float FlatDistance(GnomeAssist other)
        {
            var offset = other.transform.position - transform.position;
            offset.y = 0f;
            return offset.magnitude;
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_Boost(NetworkBehaviourId helperId, Vector3 forward, RpcInfo info = default)
        {
            if (!_isSpawned || !Runner.TryFindBehaviour(helperId, out GnomeAssist helper) || !helper.CanBoost(this, _latencyTolerance))
                return;
            // Only the helper's own client may boost in its name. A call made on this very peer carries no remote source.
            if (info.Source != helper.Object.StateAuthority && !(info.Source == PlayerRef.None && Runner.LocalPlayer == helper.Object.StateAuthority))
                return;
            if (Time.time - _lastBoostedTime < _boostCooldown)
                return;

            _lastBoostedTime = Time.time;
            var flat = Vector3.ProjectOnPlane(forward, Vector3.up);
            flat = flat.sqrMagnitude > 0.0001f ? flat.normalized : helper.transform.forward;
            _movement.ApplyKnockback(flat * _boostForward + Vector3.up * _movement.LaunchSpeedForApex(_boostHeight), 0f);
            if (Telemetry.Enabled)
                Telemetry.Begin("gnome_boosted").Send();
        }

        /// <summary>
        /// Runs on the bot's authority: a human asks this bot (offering hands) to boost it. Accepts only from the requester's own
        /// client, for a bot with BotOffer 1, with the mirror predicate (<see cref="CanBoost"/> plus latency tolerance).
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestBoost(NetworkBehaviourId requesterId, Vector3 direction, RpcInfo info = default)
        {
            if (!IsBotHere || _character.BotOffer != 1 || !Runner.TryFindBehaviour(requesterId, out GnomeAssist requester))
                return;
            var owner = requester.Object.StateAuthority;
            if (info.Source != owner && !(info.Source == PlayerRef.None && Runner.LocalPlayer == owner))
                return;
            if (requester._character == null || requester._character.IsBot || !CanBoost(requester, _latencyTolerance))
                return;

            if (BoostRequestDirection != null)
                direction = BoostRequestDirection(requester, direction);

            if (TryBoost(requester, direction, _latencyTolerance))
            {
                LastServedRequester = requester;
                RequestedBoostsServed++;
            }
        }

        // Helper side: asks the target's authority to pull it up and plays the effort gesture in the same tick as the target's one.
        private bool SendPullUp(GnomeAssist target, float tolerance)
        {
            if (!CanPullUp(target, tolerance) || Time.time < _nextPullTime)
                return false;

            _nextPullTime = Time.time + _pullCooldown;
            target.RPC_PullUp(Id);
            _movement.PlayCoopGesture(PlayerMovement.CoopGesture.PullUp);
            return true;
        }

        /// <summary>
        /// Runs on the target's authority: the helper above pulls this gnome up. Validated with the helper's own predicate plus latency
        /// tolerance, only from the helper's client. The launch comes at the yank of the gesture (<see cref="GnomeAnimationTimings.PullUpYank"/>).
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_PullUp(NetworkBehaviourId helperId, RpcInfo info = default)
        {
            if (!_isSpawned || !Runner.TryFindBehaviour(helperId, out GnomeAssist helper) || !helper.CanPullUp(this, _latencyTolerance))
                return;
            if (info.Source != helper.Object.StateAuthority && !(info.Source == PlayerRef.None && Runner.LocalPlayer == helper.Object.StateAuthority))
                return;
            if (Time.time - _lastPulledTime < _pullCooldown || _pullHelper != null)
                return;

            _pullHelper = helper;
            _pullAt = Time.time + GnomeAnimationTimings.PullUpYank;
            _movement.PlayCoopGesture(PlayerMovement.CoopGesture.PulledUp);
        }

        /// <summary>
        /// Runs on the bot's authority: a human below asks this bot (offering hands) to pull it up. Same checks as <see cref="RPC_RequestBoost"/>,
        /// with the mirror predicate <see cref="CanPullUp"/>.
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestPullUp(NetworkBehaviourId requesterId, RpcInfo info = default)
        {
            if (!IsBotHere || _character.BotOffer != 1 || !Runner.TryFindBehaviour(requesterId, out GnomeAssist requester))
                return;
            var owner = requester.Object.StateAuthority;
            if (info.Source != owner && !(info.Source == PlayerRef.None && Runner.LocalPlayer == owner))
                return;
            if (requester._character == null || requester._character.IsBot)
                return;

            if (SendPullUp(requester, _latencyTolerance))
            {
                LastServedRequester = requester;
                RequestedPullsServed++;
            }
        }

        // Authority of the pulled gnome: at the yank, fly onto the ledge over the helper (short arc, no teleport). The launch is aimed
        // from the helper's current place, so a target that moved meanwhile still lands on the ledge; if the predicate no longer holds
        // (someone jumped, rode or was knocked away) the pull is dropped. Late joiner / migration: nothing is replicated, nothing to restore.
        public override void FixedUpdateNetwork()
        {
            if (_pullOver && HasStateAuthority)
                UpdatePullOver();
            else if (_pullBrake && HasStateAuthority)
                UpdatePullBrake();

            if (_pullHelper == null || !HasStateAuthority || Time.time < _pullAt)
                return;

            var helper = _pullHelper;
            _pullHelper = null;
            if (helper == null || !helper._isSpawned || !helper.CanPullUp(this, _latencyTolerance))
                return;

            var toHelper = helper.transform.position - transform.position;
            toHelper.y = 0f;
            var distance = toHelper.magnitude;
            toHelper = distance > 0.01f ? toHelper / distance : helper.transform.forward;
            var drop = Mathf.Max(0f, helper.transform.position.y - transform.position.y);
            var vertical = _movement.LaunchSpeedForApex(drop + _pullClearance);
            var gravity = Mathf.Max(0.01f, _movement.Gravity);
            var flight = (vertical + Mathf.Sqrt(Mathf.Max(0f, vertical * vertical - 2f * gravity * drop))) / gravity;
            // The landing must have ground at the helper height; otherwise land on the helper spot, or drop the pull.
            // The landing needs ledge all around it (a spot on the lip lets the gnome slide off): past the helper, a bit closer, or
            // beside the helper on either side; otherwise the helper's own spot.
            var ledgeY = helper.transform.position.y;
            var side = Vector3.Cross(Vector3.up, toHelper);
            var landing = helper.transform.position;
            if (SolidLanding(helper.transform.position + toHelper * _pullInset, ledgeY))
                landing = helper.transform.position + toHelper * _pullInset;
            else if (SolidLanding(helper.transform.position + toHelper * (_pullInset * 0.5f), ledgeY))
                landing = helper.transform.position + toHelper * (_pullInset * 0.5f);
            else if (SolidLanding(helper.transform.position + side * _pullInset, ledgeY))
                landing = helper.transform.position + side * _pullInset;
            else if (SolidLanding(helper.transform.position - side * _pullInset, ledgeY))
                landing = helper.transform.position - side * _pullInset;
            else if (!HasLedgeAt(helper.transform.position, ledgeY))
                return;

            _lastPulledTime = Time.time;
            // Straight up first, like being hauled by the arms: a diagonal arc hit the lip of a ledge (or the overhang above it) on
            // the way up. The move over the edge comes when the feet clear the ledge (UpdatePullOver).
            _movement.ApplyKnockback(Vector3.up * vertical, 0f);
            _pullOver = true;
            _pullLanding = landing;
            _pullLedgeY = helper.transform.position.y;
            _pullOverUntil = Time.time + flight + 0.5f;
            if (Telemetry.Enabled)
                Telemetry.Begin("gnome_pulled").Send();
        }

        // Authority, every tick of a pull: once the feet are above the ledge, the push over the edge, sized to land on the ledge spot
        // in the time left before the gnome falls back to the ledge height.
        private void UpdatePullOver()
        {
            if (Time.time > _pullOverUntil)
            {
                _pullOver = false;
                return;
            }

            if (transform.position.y < _pullLedgeY + 0.05f)
                return;

            _pullOver = false;
            _pullBrake = true;
            _pullStart = transform.position;
            _pullStart.y = _pullLanding.y;
            var toLanding = _pullLanding - transform.position;
            toLanding.y = 0f;
            var gravity = Mathf.Max(0.01f, _movement.Gravity);
            var rise = Mathf.Max(0f, _pullClearance - (transform.position.y - _pullLedgeY));
            var timeLeft = 2f * Mathf.Sqrt(2f * Mathf.Max(rise, 0.05f) / gravity);
            var distance = toLanding.magnitude;
            if (distance > 0.01f)
                _movement.PushHorizontal(toLanding / distance * _movement.KnockbackSpeedForDistance(distance, timeLeft));
        }

        // Authority: the pulled gnome stops where it lands on the ledge instead of sliding on with the push.
        private void UpdatePullBrake()
        {
            if (Time.time > _pullOverUntil)
            {
                _pullBrake = false;
                return;
            }

            // Over the landing spot (or past it) the push stops, in the air too, so the gnome drops onto the spot instead of flying on.
            var toLanding = _pullLanding - transform.position;
            toLanding.y = 0f;
            var over = toLanding.sqrMagnitude < 0.15f * 0.15f || Vector3.Dot(toLanding, _pullLanding - _pullStart) < 0f;
            if (!over && (_movement.IsAirborne || transform.position.y > _pullLedgeY + 0.1f))
                return;

            _pullBrake = false;
            _movement.PushHorizontal(Vector3.zero);
        }

        // Ledge under the point and under four points around it (about a gnome's width).
        private static bool SolidLanding(Vector3 point, float ledgeY)
        {
            const float r = 0.2f;
            return HasLedgeAt(point, ledgeY) && HasLedgeAt(point + new Vector3(r, 0f, 0f), ledgeY) && HasLedgeAt(point - new Vector3(r, 0f, 0f), ledgeY)
                && HasLedgeAt(point + new Vector3(0f, 0f, r), ledgeY) && HasLedgeAt(point - new Vector3(0f, 0f, r), ledgeY);
        }

        private static bool HasLedgeAt(Vector3 point, float ledgeY) =>
            Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out var hit, 0.7f, EnvironmentMask, QueryTriggerInteraction.Ignore)
            && Mathf.Abs(hit.point.y - ledgeY) <= 0.1f;

        private Vector3 ViewForward()
        {
            var view = Local == this ? FirstPersonCamera.Instance : null;
            var forward = Vector3.ProjectOnPlane(view != null ? view.transform.forward : transform.forward, Vector3.up);
            return forward.sqrMagnitude > 0.0001f ? forward.normalized : transform.forward;
        }

        // ---- Bot verbs (B2.1): the same predicate, RPC and gesture as the human, without keys or camera. ----

        /// <summary>
        /// Bot verb (owner of a bot only): boost <paramref name="target"/> along <paramref name="direction"/>. Same mirror predicate
        /// (<see cref="CanBoost"/>), same cooldown, same <see cref="RPC_Boost"/> and gesture as the human's R.
        /// </summary>
        public bool TryBoost(GnomeAssist target, Vector3 direction, float tolerance = 0f)
        {
            var ok = IsBotHere && target != null && Time.time >= _nextBoostTime && SendBoost(target, direction, tolerance);
            if (ok)
                _nextBoostTime = Time.time + _boostCooldown;
            if (Telemetry.Enabled && IsBotHere)
                Telemetry.Begin("bot_verb", _character).Str("verb", "boost").Int("ok", ok ? 1 : 0).Send();
            return ok;
        }

        /// <summary>
        /// Bot verb (owner of a bot only): pull <paramref name="target"/>, standing below this ledge, up onto it. Same mirror predicate
        /// (<see cref="CanPullUp"/>), cooldown, RPC and gesture as the human's R.
        /// </summary>
        public bool TryPullUp(GnomeAssist target, float tolerance = 0f)
        {
            var ok = IsBotHere && target != null && SendPullUp(target, tolerance);
            if (Telemetry.Enabled && IsBotHere)
                Telemetry.Begin("bot_verb", _character).Str("verb", "pullup").Int("ok", ok ? 1 : 0).Send();
            return ok;
        }

        /// <summary>Bot verb (owner of a bot only): the taunt gesture, with the human's free-feet predicate and cooldown.</summary>
        public bool TryTaunt()
        {
            var ok = IsBotHere && Time.time >= _nextEmoteTime && IsFree();
            if (ok)
            {
                _nextEmoteTime = Time.time + _emoteCooldown;
                _movement.PlayCoopGesture(PlayerMovement.CoopGesture.Taunt);
            }

            if (Telemetry.Enabled && IsBotHere)
                Telemetry.Begin("bot_verb", _character).Str("verb", "taunt").Int("ok", ok ? 1 : 0).Send();
            return ok;
        }

        // A bot owned by this peer: false after a master migration took the authority away (the verb is then refused).
        private bool IsBotHere => _isSpawned && _character != null && _character.IsBotSimulated;

        private bool SendBoost(GnomeAssist target, Vector3 direction, float tolerance = 0f)
        {
            if (!CanBoost(target, tolerance))
                return false;
            var flat = Vector3.ProjectOnPlane(direction, Vector3.up);
            flat = flat.sqrMagnitude > 0.0001f ? flat.normalized : transform.forward;
            target.RPC_Boost(Id, flat);
            _movement.PlayCoopGesture(PlayerMovement.CoopGesture.Boost);
            return true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Test hook (multi-peer smoke test): boost a specific gnome as if R had been pressed (any player, not only bots).</summary>
        public bool TestBoost(GnomeAssist target) => SendBoost(target, transform.forward);
#endif
    }
}
