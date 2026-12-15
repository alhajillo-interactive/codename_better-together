using BetterTogether.Audio;
using BetterTogether.Cinematics;
using BetterTogether.Interaction;
using BetterTogether.Networking;
using PrimeTween;
using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// The burrow's big round door (presentation only). It never decides anything: <see cref="BurrowKeySlot"/> owns the replicated
    /// "open" state and calls <see cref="Open"/> from Render (or from its look-dev fallback), so every peer swings the same door
    /// and hears it locally.
    /// A late joiner gets <c>Open(animate: false)</c>: the door is already open and the cinematic is skipped.
    /// </summary>
    public sealed class BurrowDoor : MonoBehaviour, IInteractable
    {
        [Tooltip("Hinge of the door leaf (child pivot on the hinge side); it swings around its local Y.")]
        [SerializeField] private Transform _hinge;
        [Tooltip("Gathering trigger belonging to the door prefab. Used by the playable lobby.")]
        [SerializeField] private SphereCollider _lobbyStartArea;
        public SphereCollider StartArea => _lobbyStartArea;
        [Tooltip("Swing of the open door around the hinge, in degrees (sign = direction, outward).")]
        [SerializeField] private float _openAngle = -100f;
        [Tooltip("Seconds the door takes to swing open.")]
        [SerializeField] private float _openSeconds = 1.1f;
        [Tooltip("Seconds between the key going in and the door starting to swing.")]
        [SerializeField] private float _openDelay = 0.45f;
        [Tooltip("Play the door cinematic (BurrowDoorCinematic, added at runtime if missing) when the door opens live.")]
        [SerializeField] private bool _playCinematic = true;
        [Tooltip("Played at the door when it starts to swing open (not on a late joiner's snap). May stay empty.")]
        [SerializeField] private SoundCue _openSfx;

        private BurrowDoorCinematic _cinematic;
        private Quaternion _closed;
        private bool _closedCaptured;
        private Vector3 _centre;
        private Vector3 _outward;

        private void CaptureClosed()
        {
            if (_closedCaptured || _hinge == null)
                return;
            _closed = _hinge.localRotation;
            // The hinge's +Z points out of the burrow; the leaf ("Hoja") sits at the door's centre while closed.
            var leaf = _hinge.Find("Hoja");
            _centre = leaf != null ? leaf.position : _hinge.position;
            _outward = _hinge.forward;
            _closedCaptured = true;
        }

        /// <summary>Centre of the closed door leaf (world), used for "near the door" checks.</summary>
        public Vector3 Centre
        {
            get
            {
                CaptureClosed();
                return _closedCaptured ? _centre : transform.position;
            }
        }

        /// <summary>True once the door has been told to open (it stays open).</summary>
        public bool IsOpen { get; private set; }
        public float OpenDuration => Mathf.Max(0.01f, _openDelay + _openSeconds);

        public string GetPrompt(PlayerInteractor interactor) => LobbyFlow.Instance != null ? LobbyFlow.Instance.DoorPrompt : string.Empty;
        public bool CanInteract(PlayerInteractor interactor) => LobbyFlow.Instance != null && LobbyFlow.Instance.CanUseDoor(this, interactor);
        public void Interact(PlayerInteractor interactor) => LobbyFlow.Instance?.UseDoor(this, interactor);

        /// <summary>Editor builder hook.</summary>
        public void Configure(Transform hinge, float openAngle, SoundCue openSfx)
        {
            _hinge = hinge;
            _openAngle = openAngle;
            _openSfx = openSfx;
        }

        private void Awake()
        {
            CaptureClosed();
            if (_playCinematic && !TryGetComponent(out _cinematic))
                _cinematic = gameObject.AddComponent<BurrowDoorCinematic>();
        }

        /// <summary>Opens the door (latched). <paramref name="animate"/> false snaps it open with no cinematic (late joiner).</summary>
        public void Open(bool animate)
        {
            if (IsOpen)
                return;
            IsOpen = true;
            if (_hinge == null)
                return;

            CaptureClosed();   // Open can come before Awake (the slot's Spawned on a late joiner)
            var open = _closed * Quaternion.Euler(0f, _openAngle, 0f);
            if (!animate)
            {
                _hinge.localRotation = open;
                return;
            }

            Tween.LocalRotation(_hinge, open, _openSeconds, Ease.OutBack, startDelay: _openDelay);
            if (_openSfx != null)
                Tween.Delay(this, _openDelay, static door => door._openSfx.PlayAt(door._centre));
            if (_cinematic != null)
                _cinematic.Play(_centre, _outward, _openDelay, _openSeconds);
        }
    }
}
