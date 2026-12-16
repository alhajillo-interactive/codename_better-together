using BetterTogether.Localization;
using BetterTogether.Combat;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// The socket on top of the burrow's central trunk. The trunk is a tower of three tall, so the key mushroom (a
    /// <see cref="Carryable"/> with <see cref="BurrowKey"/>) only gets up there by forming the tower and passing it hand to hand
    /// (<see cref="Carryable.CanHandOff"/>); the top gnome then places it here and the <see cref="BurrowDoor"/> opens, latched.
    /// <para>
    /// Master client object. The top gnome's peer sends <c>RPC_RequestPlace</c> to the StateAuthority, which validates with the same
    /// <see cref="CanPlace"/> the client used for the prompt, pins the key and sets the one replicated bool. Every peer opens the door
    /// from Render when it sees the bool flip. Late joiner: spawns with the bool set, snaps the door open (no intro) and finds the key
    /// pinned through the Carryable's own replicated pin. Master migration: the bool and the pin are replicated, the new master has
    /// nothing local to rebuild. A player leaving: if it held the key, Carryable drops it where it was and anyone can pick it up again;
    /// once the door is open nothing depends on anybody staying. Not reset between matches: the door is the burrow's one-time exit,
    /// so if a match reset sends the key home the door simply stays open. When the key goes into a network scene it must be a scene
    /// Carryable whose NetworkObject is a master client object too (like this slot), so the same authority can Pin it.
    /// </para>
    /// Look-dev (Scenes/V2/Alturas, no runner): <see cref="OpenLocal"/> opens it from the look-dev helper instead.
    /// </summary>
    public sealed class BurrowKeySlot : NetworkBehaviour, IInteractable, IPinSpot
    {
        [Tooltip("Where the key mushroom rests once placed (on top of the trunk).")]
        [SerializeField] private Transform _pinPoint;
        [Tooltip("The door this slot opens.")]
        [SerializeField] private BurrowDoor _door;
        [SerializeField] private bool _requireKey = true;
        [Tooltip("Gnomes in the tower whose top gnome can place the key. The trunk is built exactly this tall.")]
        [SerializeField, Min(1)] private int _towerHeight = 3;
        [Tooltip("Horizontal reach from the top gnome to the socket, in metres.")]
        [SerializeField] private float _reach = 0.95f;
        [Tooltip("Extra reach the authority allows, in metres: it sees a remote gnome's interpolated position, slightly behind.")]
        [SerializeField] private float _authorityReachSlack = 0.25f;
        [Tooltip("Shown while the socket is empty (cyan glow that calls for the key); hidden once it is in. Optional.")]
        [SerializeField] private GameObject _emptyGlow;
        [Tooltip("Shown once the key is in (warm glow). Optional.")]
        [SerializeField] private GameObject _fullGlow;
        [Tooltip("Where the base of the tower stands, on the floor beside the trunk (used by the bots). Optional: the trunk's own side otherwise.")]
        [SerializeField] private Transform _towerFoot;
        [Tooltip("A point on the ground outside the open door (used by the bots to leave the burrow). Optional.")]
        [SerializeField] private Transform _exitPoint;

        [Networked] private NetworkBool Placed { get; set; }

        private bool _isSpawned;
        private bool _shown;
        private bool _localOpen;

        /// <summary>The spawned slot of the match, or null (one burrow per scene; look-dev has none).</summary>
        public static BurrowKeySlot Current { get; private set; }

        /// <summary>Where the base of the key tower stands (bots).</summary>
        public Vector3 TowerFoot => _towerFoot != null ? _towerFoot.position : transform.position;

        /// <summary>A point outside the open door (bots), or the tower foot when none was set.</summary>
        public Vector3 ExitPoint => _exitPoint != null ? _exitPoint.position : TowerFoot;

        /// <summary>True once the key is in the socket (replicated in a match, local in look-dev).</summary>
        public bool IsOpen => _isSpawned ? Placed : _localOpen;

        /// <summary>Where the key mushroom rests once placed.</summary>
        public Transform PinPoint => _pinPoint;

        /// <summary>Gnomes needed in the tower.</summary>
        public int TowerHeight => _towerHeight;

        /// <summary>Editor builder hook.</summary>
        public void Configure(Transform pinPoint, BurrowDoor door, GameObject emptyGlow, GameObject fullGlow, Transform towerFoot, Transform exitPoint)
        {
            _pinPoint = pinPoint;
            _door = door;
            _emptyGlow = emptyGlow;
            _fullGlow = fullGlow;
            _towerFoot = towerFoot;
            _exitPoint = exitPoint;
        }

        public Transform GetPinPoint(int slot) => _pinPoint;

        /// <summary>The key stays in: nobody can take it back out.</summary>
        public bool AllowsTakeFromPin => false;

        private void Awake() => ShowGlow(false);

        public override void Spawned()
        {
            _isSpawned = true;
            Current = this;
            // Late joiner (or a respawned scene object): show the replicated state as it is, without the swing or the intro.
            _shown = Placed;
            ShowGlow(_shown);
            if (_shown && _door != null)
                _door.Open(false);
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _isSpawned = false;
            if (Current == this)
                Current = null;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Development shortcut in a match: P opens the burrow's door (the master validates it), so the camper's routine can be
        // tested without the key tower. The look-dev scene keeps its own P (BurrowKeyLookDev, no runner).
        private void Update()
        {
            if (!_isSpawned || Placed || !MatchManager.AllowsInteraction)
                return;

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.pKey.wasPressedThisFrame)
                RPC_DevOpen();
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_DevOpen()
        {
            if (!Placed && MatchManager.AllowsInteraction)
                Placed = true;
        }
#endif

        public override void Render()
        {
            if (!_isSpawned || _shown == Placed)
                return;
            _shown = Placed;
            ShowGlow(_shown);
            if (_shown && _door != null)
                _door.Open(true);
        }

        /// <summary>Look-dev only (no runner): the key went in, open the door locally.</summary>
        public void OpenLocal()
        {
            if (_isSpawned || _localOpen)
                return;
            _localOpen = true;
            ShowGlow(true);
            if (_door != null)
                _door.Open(true);
        }

        private void ShowGlow(bool placed)
        {
            if (_emptyGlow != null)
                _emptyGlow.SetActive(_requireKey && !placed);
            if (_fullGlow != null)
                _fullGlow.SetActive(_requireKey && placed);
        }

        public string GetPrompt(PlayerInteractor interactor) => Loc.T("obj.poner_champinon");

        public bool CanInteract(PlayerInteractor interactor) => CanPlace(interactor);

        /// <summary>
        /// Who can put the key in: a gnome holding the key mushroom at the top of a tower of <see cref="TowerHeight"/> (nobody riding
        /// it), within reach of the socket. Mirrors the authority's rules using the replicated state (Carryable holders, GnomeStack mounts).
        /// </summary>
        public bool CanPlace(PlayerInteractor interactor) => CanPlace(interactor, 0f);

        // The authority reads a remote gnome's interpolated proxy position, a little behind: it allows some slack on the reach.
        private bool CanPlace(PlayerInteractor interactor, float slack)
        {
            if (!_requireKey || !_isSpawned || Placed || _pinPoint == null || !MatchManager.AllowsInteraction || interactor == null || interactor.Role != PlayerRole.Gnome)
                return false;

            var carried = interactor.Carried;
            if (carried == null || !carried.TryGetComponent<BurrowKey>(out _))
                return false;

            if (!interactor.TryGetComponent<GnomeStack>(out var stack) || stack.Rider != null || stack.TowerHeight < _towerHeight || stack.IsTowerFrozen)
                return false;

            // Petrified or kick-stunned gnomes can't place it (the same rule as passing it, Carryable.CanHandOff).
            if ((interactor.TryGetComponent<Petrifiable>(out var petrifiable) && petrifiable.IsStone)
                || (interactor.TryGetComponent<Kickable>(out var kickable) && kickable.IsStunned))
                return false;

            var offset = interactor.transform.position - _pinPoint.position;
            offset.y = 0f;
            var reach = _reach + slack;
            return offset.sqrMagnitude <= reach * reach;
        }

        /// <summary>
        /// Puts the carried key in (the top gnome's E while riding goes through <see cref="BurrowKey"/>'s carried use, as the interactor
        /// focuses nothing while riding). Call only after <see cref="CanPlace(PlayerInteractor)"/>.
        /// </summary>
        public void Interact(PlayerInteractor interactor)
        {
            var carried = interactor.Carried;
            if (carried != null && carried.HasPrediction)
                return;

            RPC_RequestPlace(interactor.Id);

            // The key starts flying to the socket right away; the authority still decides.
            if (carried != null && !HasStateAuthority)
                carried.PredictPin(this);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestPlace(NetworkBehaviourId interactorId, RpcInfo info = default)
        {
            if (!Runner.TryFindBehaviour(interactorId, out PlayerInteractor who) || !CanPlace(who, _authorityReachSlack))
                return;

            // Only the top gnome's own peer may place its key. A call made on this very peer carries no remote source.
            var owner = who.Object.StateAuthority;
            if (info.Source != owner && !(info.Source == PlayerRef.None && Runner.LocalPlayer == owner))
                return;

            var key = who.Carried;
            key.ForceReleaseAll();
            key.Pin(this);
            Placed = true;
        }
    }
}
