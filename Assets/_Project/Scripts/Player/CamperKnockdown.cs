using System.Collections.Generic;
using BetterTogether.Bot;
using BetterTogether.Diagnostics;
using BetterTogether.Interaction;
using Fusion;
using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// The camper (human or bot) can be knocked down: a "bullet gnome" (a rider thrown by another gnome, see
    /// <see cref="GnomeStack"/>) that flies into it launches it and drops what it carries; every peer plays the ragdoll.
    /// Shared mode: the thrown gnome's authority detects the hit and sends <see cref="RPC_Hit"/> to the camper's state authority,
    /// which validates it with the same <see cref="CanBeHitFrom"/> predicate (plus latency tolerance), launches its own movement
    /// and bumps a replicated sequence. Presentation reads the sequence in Render.
    /// Late joiner: primes the sequence in Spawned, so an old knockdown is not replayed. Master migration: the human camper is
    /// its own authority; the bot camper's state moves with the master and the timer is replicated. A player leaving mid-knockdown:
    /// the ragdoll restores the skeleton on disable.
    /// </summary>
    public sealed class CamperKnockdown : NetworkBehaviour
    {
        [Header("Launch")]
        [Tooltip("Horizontal speed (m/s) a hit gives the camper, along the bullet's flight.")]
        [SerializeField, Min(0f)] private float _launchForward = 5f;
        [Tooltip("Apex (m) of the camper's flight after a hit.")]
        [SerializeField, Min(0f)] private float _launchHeight = 1.4f;
        [Tooltip("Seconds the camper stays without control when the ragdoll is missing (the ragdoll's own duration wins).")]
        [SerializeField, Min(0f)] private float _fallbackDownTime = 2f;
        [Tooltip("Seconds after getting up during which the camper can't be knocked down again.")]
        [SerializeField, Min(0f)] private float _immunity = 2f;

        [Header("Hit")]
        [Tooltip("Horizontal distance (m) between the bullet gnome and the camper that counts as a hit.")]
        [SerializeField, Min(0.1f)] private float _hitRadius = 0.85f;
        [Tooltip("Height range (m) above the camper's feet where a bullet hits (x = lowest, y = highest).")]
        [SerializeField] private Vector2 _hitHeight = new(-0.4f, 2f);
        [Tooltip("Extra distance (m) the camper's authority accepts, because it sees the gnome slightly in the past.")]
        [SerializeField, Min(0f)] private float _latencyTolerance = 0.8f;

        private static readonly List<CamperKnockdown> _all = new();

        /// <summary>Every spawned camper that can be knocked down.</summary>
        public static IReadOnlyList<CamperKnockdown> All => _all;

        [Networked] private byte KnockSeq { get; set; }
        [Networked] private Vector3 KnockVelocity { get; set; }
        // Down time plus immunity: replicated so the thrower's peer evaluates the same predicate as the camper's authority.
        [Networked] private TickTimer Protected { get; set; }

        private PlayerMovement _movement;
        private CampistaBot _bot;
        private GnomeCarrier _carrier;
        private CamperRagdoll _ragdoll;
        private bool _isSpawned;
        private byte _seenSeq;

        /// <summary>True while down or in the immunity after getting up. False when not spawned.</summary>
        public bool IsProtected => _isSpawned && Protected.IsRunning && !Protected.Expired(Runner);

        private void Awake()
        {
            _movement = GetComponent<PlayerMovement>();
            _bot = GetComponent<CampistaBot>();
            _carrier = GetComponent<GnomeCarrier>();
            _ragdoll = GetComponent<CamperRagdoll>();
        }

        public override void Spawned()
        {
            _isSpawned = true;
            _seenSeq = KnockSeq;
            _all.Add(this);
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _isSpawned = false;
            _all.Remove(this);
        }

        /// <summary>
        /// Mirror predicate of <see cref="RPC_Hit"/>: a bullet gnome at <paramref name="point"/> hits this camper.
        /// The thrower's authority calls it with no tolerance; the camper's authority adds <see cref="_latencyTolerance"/>.
        /// </summary>
        public bool CanBeHitFrom(Vector3 point, float tolerance = 0f)
        {
            if (!_isSpawned || IsProtected)
                return false;

            var offset = point - transform.position;
            if (offset.y < _hitHeight.x - tolerance || offset.y > _hitHeight.y + tolerance)
                return false;

            var reach = _hitRadius + tolerance;
            offset.y = 0f;
            return offset.sqrMagnitude <= reach * reach;
        }

        /// <summary>Sent by the bullet gnome's authority. <paramref name="direction"/> = the bullet's flat flight direction.</summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_Hit(NetworkBehaviourId bulletId, Vector3 direction)
        {
            if (!_isSpawned || !Runner.TryFindBehaviour(bulletId, out GnomeStack bullet) || !CanBeHitFrom(bullet.transform.position, _latencyTolerance))
                return;

            var flat = Vector3.ProjectOnPlane(direction, Vector3.up);
            flat = flat.sqrMagnitude > 0.0001f ? flat.normalized : -transform.forward;
            var up = _movement != null ? _movement.LaunchSpeedForApex(_launchHeight) : Mathf.Sqrt(2f * 9.81f * _launchHeight);
            var velocity = flat * _launchForward + Vector3.up * up;
            var downTime = _ragdoll != null ? _ragdoll.Duration : _fallbackDownTime;

            if (_movement != null)
            {
                _movement.ApplyKnockback(velocity, downTime);
                if (_carrier != null)
                    _carrier.DropNow();
            }

            if (_bot != null)
                _bot.Blast(velocity, downTime);

            KnockVelocity = velocity;
            KnockSeq++;

            // His trousers fly off (Docs/diseno-partida.md §6, molestia): the repair's master places them where he fell.
            var repair = BetterTogether.Repair.CarRepair.Current;
            if (repair != null && repair.IsReady)
                repair.RPC_StealPants(transform.position);
            Protected = TickTimer.CreateFromSeconds(Runner, downTime + _immunity);

            if (Telemetry.Enabled)
                Telemetry.Begin("camper_knocked").Str("by", "bullet_gnome").Send();
        }

        public override void Render()
        {
            if (!_isSpawned || KnockSeq == _seenSeq)
                return;

            _seenSeq = KnockSeq;
            if (_ragdoll != null)
                _ragdoll.Knockdown(KnockVelocity);
        }
    }
}
