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
        [Tooltip("Seconds between two taunts (B) of this gnome; about the length of the taunt animation.")]
        [SerializeField, Min(0f)] private float _emoteCooldown = 2f;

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
        // Authority-local only (never replicated): last time this gnome was launched by a boost.
        private float _lastBoostedTime = -100f;

        /// <summary>This client's gnome, if it plays one.</summary>
        public static GnomeAssist Local { get; private set; }

        /// <summary>Owner only: the gnome a boost would launch right now, or null.</summary>
        public GnomeAssist BoostTarget { get; private set; }

        /// <summary>Owner only: a bot nearby that offers its hands (BotOffer 1) and would boost this gnome when R is pressed, or null.</summary>
        public GnomeAssist HandsOfferTarget => BoostTarget != null && BoostTarget.OffersHands ? BoostTarget : null;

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
            if (Local == this)
                Local = null;
        }

        private void Update()
        {
            if (!_isSpawned || Local != this)
                return;

            BoostTarget = FindBoostTarget();
            if (Cursor.lockState != CursorLockMode.Locked || FirstPersonCamera.IsTyping)
                return;

            // The target's authority ignores boosts inside its cooldown; the helper waits the same time so it neither spams
            // the RPC nor plays a gesture that launches nobody.
            if (_boost != null && _boost.WasPressedThisFrame() && BoostTarget != null && BoostTarget.OffersHands && Time.time >= _nextBoostTime)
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
                IsFree() && target.IsFree() && FlatDistance(target) <= _boostReach + tolerance;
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
