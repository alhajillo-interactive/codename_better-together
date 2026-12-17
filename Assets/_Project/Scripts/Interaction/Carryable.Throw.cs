using BetterTogether.Audio;
using BetterTogether.Bot;
using BetterTogether.Combat;
using BetterTogether.Diagnostics;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Interaction
{
    // Hits of a thrown item (Bryan, 2026-12-16): only gnomes throw (Carryable.CanThrow). While the item flies, the state authority
    // (master) checks it against every player each tick. Another gnome hit by it is knocked down exactly like the camper's kick
    // (Kickable.Kick: stun, drops what it carries, frees it from stone, knockback). The camper bot hit by it gets a little angrier and
    // walks to where it was thrown from, looks around and goes back to work if he finds nobody (CampistaBot.HitByCan, as the tin can).
    // A human camper only stops the item. The flight ends at the first hit, at the first bump into anything else, when the item slows
    // down, when somebody grabs or pins it, or after a short window.
    public partial class Carryable
    {
        [Header("Thrown hits")]
        [Tooltip("Seconds a thrown item can still hit a player after it leaves the hands. It also stops at its first bump into the world.")]
        [SerializeField, Min(0f)] private float _flightHitWindow = 2f;
        [Tooltip("Extra reach (m) added to the item's size and the player's capsule when checking a thrown hit.")]
        [SerializeField, Min(0f)] private float _flightHitMargin = 0.08f;
        [Tooltip("Slowest speed (m/s) at which a thrown item still hits; below it the flight ends.")]
        [SerializeField, Min(0f)] private float _flightHitMinSpeed = 2.5f;
        [Tooltip("Horizontal push (m/s) on a gnome hit by a thrown item. The camper's kick uses 5.")]
        [SerializeField, Min(0f)] private float _hitKnockSpeed = 5f;
        [Tooltip("Upward push (m/s) on a gnome hit by a thrown item. The camper's kick uses 3.5.")]
        [SerializeField, Min(0f)] private float _hitKnockLift = 3.5f;
        [Tooltip("Share of its speed the item keeps when it bounces off the player it hit.")]
        [SerializeField, Range(0f, 1f)] private float _hitBounce = 0.3f;

        // Authority only: the throw in flight. Not networked: a new master drops it (StateAuthorityChanged ends it).
        private bool _inFlight;
        private PlayerInteractor _flightThrower;
        private Vector3 _flightFrom;
        private float _flightUntil;
        private Vector3 _flightVelocity;

        // Authority, from RPC_RequestThrow: the item starts flying on the next tick (ApplyPendingThrow gives it its speed).
        private void BeginFlight(PlayerInteractor thrower)
        {
            _inFlight = true;
            _flightThrower = thrower;
            _flightFrom = thrower.transform.position;
            _flightUntil = Time.time + _flightHitWindow;
            _flightVelocity = _pendingThrowVelocity;
            StartAreaFlight();
        }

        private void EndFlight()
        {
            _inFlight = false;
            _flightThrower = null;
        }

        /// <summary>
        /// Local preview of a throw (the aim arc): where the item would leave the hands and with what velocity, the same formula
        /// RPC_RequestThrow uses. The real start is the settled release pose, a few centimetres from the hold pose used here.
        /// </summary>
        public void GetThrowLaunch(PlayerInteractor who, Vector3 direction, out Vector3 start, out Vector3 velocity)
        {
            var aim = direction.sqrMagnitude > 1e-4f ? direction.normalized : who.transform.forward;
            velocity = ThrowVelocity(aim);
            if (!who.TryGetHoldPose(this, true, out start, out _))
                start = transform.position;
        }

        /// <summary>Linear damping of the item's body, so the aim arc slows down like the real flight.</summary>
        public float ThrowDamping => _body != null ? _body.linearDamping : 0f;

        private Vector3 ThrowVelocity(Vector3 aim) => aim * _throwSpeed + Vector3.up * _throwLift;

        // Authority, every tick right after ApplyPendingThrow. No allocation: PlayerCharacter.All is a list kept by the players.
        private void TickFlight()
        {
            if (!_inFlight || _hasPendingThrow)
                return;

            if (HolderCount > 0 || IsPinned || Inert || _body.isKinematic || Time.time > _flightUntil)
            {
                EndFlight();
                return;
            }

            var velocity = _body.linearVelocity;
            if (velocity.sqrMagnitude < _flightHitMinSpeed * _flightHitMinSpeed)
            {
                EndFlight();
                return;
            }

            _flightVelocity = velocity;
            var centre = _body.worldCenterOfMass;
            var reach = HoldRadius + _flightHitMargin;
            // The camper bot is not a PlayerCharacter (CampistaBot prefab): it is checked on its own.
            var bot = CampistaBot.Instance;
            // Seated, his capsule stands beside the chair while the body is on it: only the seated body counts then.
            // (With no chair in the scene he stands guard by the table: his capsule is his body then.)
            if (bot != null && (bot.SitsOnChair ? bot.SeatedBodyTouches(centre, reach) : Touches(bot.transform, centre, reach)))
            {
                HitCamperBot(bot, true);
                return;
            }

            var players = PlayerCharacter.All;
            for (var i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (IsThrower(player) || !Touches(player.transform, centre, reach))
                    continue;

                HitPlayer(player, true);
                return;
            }
        }

        // Authority, from OnCollisionEnter: a player's capsule is a hit, anything else ends the flight.
        private void FlightCollision(Collision collision)
        {
            if (!_inFlight || _hasPendingThrow)
                return;

            var other = collision.collider;
            var bot = other != null ? other.GetComponentInParent<CampistaBot>() : null;
            if (bot != null)
            {
                HitCamperBot(bot, false); // OnCollisionEnter plays the impact sound itself.
                return;
            }

            var player = other != null ? other.GetComponentInParent<PlayerCharacter>() : null;
            if (player == null)
            {
                EndFlight();
                return;
            }

            // OnCollisionEnter plays the impact sound itself.
            if (!IsThrower(player))
                HitPlayer(player, false);
        }

        private bool IsThrower(PlayerCharacter player) =>
            player == null || (_flightThrower != null && player.gameObject == _flightThrower.gameObject);

        // Whether the item's centre is within reach of the CharacterController capsule on that body.
        private static bool Touches(Transform t, Vector3 centre, float reach)
        {
            if (!t.TryGetComponent<CharacterController>(out var capsule))
                return false;

            var half = Mathf.Max(0f, capsule.height * 0.5f - capsule.radius);
            var middle = t.TransformPoint(capsule.center);
            var bottom = middle - t.up * half;
            var top = middle + t.up * half;
            var segment = top - bottom;
            var along = segment.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(centre - bottom, segment) / segment.sqrMagnitude) : 0f;
            var closest = bottom + segment * along;
            var limit = capsule.radius + reach;
            return (centre - closest).sqrMagnitude <= limit * limit;
        }

        private void HitPlayer(PlayerCharacter player, bool playImpact)
        {
            var velocity = _flightVelocity;
            var flat = Vector3.ProjectOnPlane(velocity, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f)
                flat = Vector3.ProjectOnPlane(player.transform.position - _flightFrom, Vector3.up);
            var direction = flat.sqrMagnitude > 1e-4f ? flat.normalized : player.transform.forward;

            // A human camper only stops the item.
            if (player.Role == PlayerRole.Gnome)
            {
                // The same knockdown as the camper's kick; a gnome still protected after a recent kick just stops the item.
                // A gnome held by the camper is skipped, as by the kick.
                if (player.TryGetComponent<Kickable>(out var kickable) && kickable.CanBeKicked
                    && !(player.TryGetComponent<GnomeCapture>(out var captured) && captured.IsCaptured))
                    kickable.Kick(direction * _hitKnockSpeed + Vector3.up * _hitKnockLift, transform.position);
            }
            else if (BetterTogether.Repair.CarRepair.Current != null)
            {
                // A human camper hit: the gnomes' first mission is done all the same.
                BetterTogether.Repair.CarRepair.Current.ScoreCamperHit();
            }

            EndHit(player, player.Role == PlayerRole.Gnome, playImpact, player.Role == PlayerRole.Gnome ? "gnome" : "camper");
        }

        private void HitCamperBot(CampistaBot bot, bool playImpact)
        {
            // A little more rage, and he goes to look where it was thrown from (then back to work if nobody is there). The bot's
            // authority is the master, like this item's; HitByCan ignores the call on any other peer.
            bot.HitByThrow(_flightFrom);
            EndHit(bot, false, playImpact, "camper_bot");
        }

        // It bounces back off whoever it hit instead of flying through, the flight ends and every peer plays the hit's feel.
        private void EndHit(NetworkBehaviour victim, bool gnomeVictim, bool playImpact, string target)
        {
            if (Telemetry.Enabled && _flightThrower != null)
                Telemetry.Begin("throw_hit", _flightThrower).Str("object", _displayName).Str("target", target).Send();

            var velocity = _flightVelocity;
            _body.linearVelocity = new Vector3(-velocity.x * _hitBounce, Mathf.Max(0f, velocity.y) * _hitBounce + 0.5f, -velocity.z * _hitBounce);
            var flat = Vector3.ProjectOnPlane(velocity, Vector3.up);
            RPC_PlayThrowHit(transform.position, flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.zero,
                _flightThrower != null ? _flightThrower.Id : default, victim != null ? victim.Id : default, gnomeVictim, playImpact);
            EndFlight();
        }

        /// <summary>
        /// Every peer, when a thrown item hits a player or the camper bot: who threw it (null if unknown) and whether a gnome was hit.
        /// The gnomes' mission feed (MissionFeedHUD) names who hit the camper from it.
        /// </summary>
        public static event System.Action<PlayerInteractor, bool> ThrowHitSeen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetThrowHitSeen() => ThrowHitSeen = null;

        // Presentation of a hit on every peer (ThrowJuice). Without juice in the scene, the plain impact sound plays instead.
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlayThrowHit(Vector3 position, Vector3 direction, NetworkBehaviourId throwerId, NetworkBehaviourId victimId,
            NetworkBool gnomeVictim, NetworkBool playImpact)
        {
            if (ThrowHitSeen != null && victimId.IsValid)
            {
                PlayerInteractor hitter = null;
                if (throwerId.IsValid)
                    Runner.TryFindBehaviour(throwerId, out hitter);
                ThrowHitSeen(hitter, gnomeVictim);
            }

            var juice = ThrowJuice.Instance;
            if (juice == null)
            {
                if (playImpact && _impactSfx != null)
                    _impactSfx.PlayAt(position);
                return;
            }

            NetworkBehaviour victim = null;
            if (victimId.IsValid)
                Runner.TryFindBehaviour(victimId, out victim);
            var localThrower = throwerId.IsValid && Runner.TryFindBehaviour(throwerId, out PlayerInteractor thrower)
                && PlayerCharacter.IsLocalHumanObject(thrower);
            var localVictim = victim != null && PlayerCharacter.IsLocalHumanObject(victim);
            juice.Hit(this, position, direction, victim, gnomeVictim, localThrower, localVictim);
        }
    }
}
