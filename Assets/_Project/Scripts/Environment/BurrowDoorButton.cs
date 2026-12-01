using BetterTogether.Cinematics;
using PrimeTween;
using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// The burrow's big round door and the mushroom button high on the wall that opens it (Alturas look-dev, no network yet):
    /// any character standing on the button's shelf squashes the cap, and the door swings out and stays open (latched).
    /// <para>
    /// Network plan (not built, Docs/v2/escenario/CONTEXTO.md §6): a NetworkBehaviour owned by the master client with one
    /// replicated <c>[Networked, OnChangedRender] NetworkBool IsOpen</c>. The gnome that lands on the shelf sends
    /// <c>RpcPress(NetworkBehaviourId presser)</c> to the StateAuthority, which validates it with the same <see cref="CanPress"/>
    /// predicate (presser inside the zone) before setting IsOpen. The swing and the squash play from OnChangedRender, so a late
    /// joiner simply spawns with the door open, a master migration keeps IsOpen (replicated state), and a player leaving changes
    /// nothing (the door is latched, nobody has to keep standing on the button). The intro is local presentation played from
    /// OnChangedRender when IsOpen flips while the client watches; a late joiner who spawns with the door already open skips it.
    /// </para>
    /// </summary>
    public sealed class BurrowDoorButton : MonoBehaviour
    {
        [Tooltip("Hinge of the door leaf (child pivot on the hinge side); it swings around its local Y.")]
        [SerializeField] private Transform _hinge;
        [Tooltip("Swing of the open door around the hinge, in degrees (sign = direction, outward).")]
        [SerializeField] private float _openAngle = -100f;
        [Tooltip("Seconds the door takes to swing open.")]
        [SerializeField] private float _openSeconds = 1.1f;
        [Tooltip("The mushroom cap that gets squashed.")]
        [SerializeField] private Transform _cap;
        [Tooltip("How far the cap sinks when squashed (metres, local Y).")]
        [SerializeField] private float _capSink = 0.06f;
        [Tooltip("Centre of the press zone over the button shelf, in this object's local space.")]
        [SerializeField] private Vector3 _zoneCentre;
        [Tooltip("Half size of the press zone (local space).")]
        [SerializeField] private Vector3 _zoneHalfSize = new(0.3f, 0.2f, 0.3f);
        [Tooltip("Layers whose character controllers can press the button.")]
        [SerializeField] private LayerMask _pressers = ~0;
        [Tooltip("Glow renderer on the cap that dims once pressed (optional).")]
        [SerializeField] private Renderer _glow;
        [Tooltip("Play the Alturas intro (CamperIntro) when the door opens: the gnomes start inside and come out after it.")]
        [SerializeField] private bool _playIntro = true;
        [Tooltip("Seconds between the squash and the intro, so the door is seen swinging open first.")]
        [SerializeField] private float _introDelay = 1.6f;

        private CamperIntro _intro;

        private readonly Collider[] _hits = new Collider[8];
        private Quaternion _closed;
        private Vector3 _capRest;

        /// <summary>True once the button has been squashed (the door stays open).</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Editor builder hook.</summary>
        public void Configure(Transform hinge, float openAngle, Transform cap, Vector3 zoneCentre, Vector3 zoneHalfSize, Renderer glow)
        {
            _hinge = hinge;
            _openAngle = openAngle;
            _cap = cap;
            _zoneCentre = zoneCentre;
            _zoneHalfSize = zoneHalfSize;
            _glow = glow;
        }

        private void Awake()
        {
            if (_hinge != null)
                _closed = _hinge.localRotation;
            if (_cap != null)
                _capRest = _cap.localPosition;
            if (_playIntro)
                _intro = FindFirstObjectByType<CamperIntro>();
        }

        private void FixedUpdate()
        {
            if (IsOpen)
                return;
            var count = Physics.OverlapBoxNonAlloc(transform.TransformPoint(_zoneCentre), _zoneHalfSize, _hits, transform.rotation, _pressers,
                QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (CanPress(_hits[i]))
                {
                    Open();
                    return;
                }
        }

        /// <summary>Who can squash the button: any character (gnome or camper) whose controller is inside the zone.</summary>
        public bool CanPress(Collider presser) => !IsOpen && presser is CharacterController;

        /// <summary>Squashes the cap and swings the door open (latched).</summary>
        public void Open()
        {
            if (IsOpen)
                return;
            IsOpen = true;
            if (_cap != null)
            {
                Tween.LocalPositionY(_cap, _capRest.y - _capSink, 0.12f, Ease.OutQuad);
                Tween.Scale(_cap, new Vector3(1.25f, 0.6f, 1.25f), 0.12f, Ease.OutQuad).Chain(Tween.Scale(_cap, new Vector3(1.1f, 0.8f, 1.1f), 0.25f, Ease.OutBack));
            }

            if (_glow != null)
                _glow.enabled = false;
            if (_hinge != null)
                Tween.LocalRotation(_hinge, _closed * Quaternion.Euler(0f, _openAngle, 0f), _openSeconds, Ease.OutBack, startDelay: 0.25f);
            if (_intro != null)
                Tween.Delay(_introDelay, _intro.Play);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.5f);
            Gizmos.DrawWireCube(_zoneCentre, _zoneHalfSize * 2f);
        }
    }
}
