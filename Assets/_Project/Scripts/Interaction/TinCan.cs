using BetterTogether.Audio;
using BetterTogether.Bot;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Interaction
{
    /// <summary>
    /// A test tin can (Bryan: "las latas por ahora con modelos simples de prueba"): a small <see cref="Carryable"/> a gnome throws at the
    /// camper with the right click. A hit on the camper bot adds <see cref="BetterTogether.Bot.Logic.CamperAnnoyances.CanRage"/> (+2) every
    /// time and makes him look where it came from. There is no physics flight: the master checks the throw (holder, camper in range), drops
    /// the can at the camper's feet and tells the bot; every peer draws a short arc of the can's visual so the throw reads. Shared mode:
    /// the can is master-owned like every item, the thrower asks with an RPC and the master mirrors <see cref="CanThrowAt"/>.
    /// The prefab is made by the menu "GnoMore/Pruebas/Crear lata de prueba".
    /// </summary>
    [RequireComponent(typeof(Carryable))]
    public sealed class TinCan : NetworkBehaviour
    {
        [Tooltip("Metres at which a gnome can hit the camper with the can.")]
        [SerializeField, Min(1f)] private float _range = 9f;
        [Tooltip("How close to the crosshair the camper must be (cosine of the angle: 0.85 is about 30 degrees).")]
        [SerializeField, Range(0f, 1f)] private float _aimCone = 0.85f;
        [Tooltip("Seconds of the drawn flight.")]
        [SerializeField, Min(0.05f)] private float _flightSeconds = 0.35f;
        [Tooltip("Height (m) of the drawn arc.")]
        [SerializeField, Min(0f)] private float _arcHeight = 1.2f;
        [Tooltip("Played where the can hits. May stay empty.")]
        [SerializeField] private SoundCue _hitSfx;

        // The master accepts a slightly longer throw than the thrower saw (latency, the camper walking away).
        private const float AuthorityRangeSlack = 1.25f;

        private Carryable _carryable;
        private Transform _visual;
        private Vector3 _visualLocalPosition;
        private Quaternion _visualLocalRotation;
        private bool _isSpawned;
        private float _flightStart = -1f;
        private Vector3 _from;
        private Vector3 _to;

        public override void Spawned()
        {
            _isSpawned = true;
            TryGetComponent(out _carryable);
            var renderer = GetComponentInChildren<MeshRenderer>();
            _visual = renderer != null && renderer.transform != transform ? renderer.transform : null;
            if (_visual != null)
            {
                _visualLocalPosition = _visual.localPosition;
                _visualLocalRotation = _visual.localRotation;
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            EndFlight();
            _isSpawned = false;
        }

        /// <summary>
        /// Local holder: the camper this can would hit from <paramref name="eye"/> looking along <paramref name="forward"/>, or null. Read every
        /// frame by <see cref="ClickIntent"/> for the right click and its prompt.
        /// </summary>
        public PlayerCharacter TargetFor(PlayerInteractor holder, Vector3 eye, Vector3 forward)
        {
            if (!_isSpawned || holder == null || _carryable == null || !_carryable.IsHeldBy(holder) || _carryable.HolderCount != 1)
                return null;

            PlayerCharacter best = null;
            var bestDot = _aimCone;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character == null || character.Role != PlayerRole.Camper)
                    continue;

                var to = character.transform.position + Vector3.up - eye;
                var distance = to.magnitude;
                if (distance > _range || distance < 0.01f)
                    continue;

                var dot = Vector3.Dot(to / distance, forward);
                if (dot >= bestDot)
                {
                    bestDot = dot;
                    best = character;
                }
            }

            return best;
        }

        /// <summary>Local holder: throws the can at <paramref name="target"/> (the master checks it again).</summary>
        public void Throw(PlayerInteractor holder, PlayerCharacter target)
        {
            if (holder != null && target != null && _isSpawned)
                RPC_Throw(holder.Id, target.Id);
        }

        // Master: the same rule as TargetFor without the aim (the thrower's view is not known here).
        private bool CanThrowAt(PlayerInteractor holder, PlayerCharacter target)
        {
            if (!_isSpawned || holder == null || target == null || target.Role != PlayerRole.Camper || _carryable == null)
                return false;

            var range = _range * AuthorityRangeSlack;
            return _carryable.IsHeldBy(holder) && _carryable.HolderCount == 1
                   && (target.transform.position - holder.transform.position).sqrMagnitude <= range * range;
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_Throw(NetworkBehaviourId holderId, NetworkBehaviourId targetId)
        {
            if (!Runner.TryFindBehaviour(holderId, out PlayerInteractor holder) || !Runner.TryFindBehaviour(targetId, out PlayerCharacter target)
                || !CanThrowAt(holder, target))
                return;

            var from = transform.position;
            var away = holder.transform.position - target.transform.position;
            away.y = 0f;
            var drop = target.transform.position + (away.sqrMagnitude > 0.01f ? away.normalized * 0.5f : Vector3.zero) + Vector3.up * 0.1f;
            _carryable.PlaceAt(drop, transform.rotation);
            if (target.TryGetComponent<CampistaBot>(out var bot))
                bot.HitByCan(holder.transform.position);

            RPC_Thrown(from, target.transform.position + Vector3.up * 1.2f);
        }

        // Presentation on every peer: the visual flies to the camper's head and the networked can is already at his feet.
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_Thrown(Vector3 from, Vector3 to)
        {
            _from = from;
            _to = to;
            _flightStart = Time.time;
        }

        // Local holder: the right click throws the can at the camper in the crosshair (ClickIntent decided it is the can's press).
        private void Update()
        {
            if (!_isSpawned || !ClickIntent.SecondaryPressed(ClickAction.ThrowCan))
                return;

            var holder = PlayerInteractor.Local;
            var camera = FirstPersonCamera.Instance;
            if (holder == null || camera == null || !_carryable.IsHeldBy(holder))
                return;

            var eye = camera.transform;
            Throw(holder, TargetFor(holder, eye.position, eye.forward));
        }

        private void LateUpdate()
        {
            if (_flightStart < 0f || _visual == null)
                return;

            var t = (Time.time - _flightStart) / _flightSeconds;
            if (t >= 1f)
            {
                if (_hitSfx != null)
                    _hitSfx.PlayAt(_to);
                EndFlight();
                return;
            }

            var position = Vector3.Lerp(_from, _to, t) + Vector3.up * (4f * _arcHeight * t * (1f - t));
            _visual.SetPositionAndRotation(position, Quaternion.Euler(t * 720f, 0f, t * 360f));
        }

        private void EndFlight()
        {
            _flightStart = -1f;
            if (_visual != null)
                _visual.SetLocalPositionAndRotation(_visualLocalPosition, _visualLocalRotation);
        }
    }
}
