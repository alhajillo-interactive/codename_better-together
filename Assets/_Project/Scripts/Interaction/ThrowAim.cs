using BetterTogether.Bot;
using BetterTogether.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace BetterTogether.Interaction
{
    /// <summary>
    /// Aim arc of a throw (Bryan, 2026-12-16: "un shader que nos permita ver a dónde irán los objetos que lance, como la curva").
    /// While the local gnome holds the right click with an item (PlayerInteractor's aim), this draws the path the item would
    /// fly: a dashed line (GnoMore/ThrowArc) that bends with gravity and the item's damping, and a ring (GnoMore/ThrowTarget)
    /// where it would land. Both turn to the hit colour when the arc ends on another gnome or on the camper.
    /// Presentation only, local, one per scene (ThrowablesBuilder puts it under "Lanzables"). The path uses the same launch as
    /// the real throw (Carryable.GetThrowLaunch); the real flight starts from the settled release pose and can bounce, so the arc
    /// is a close guide, not a promise. Built once in Awake; nothing allocates per frame.
    /// </summary>
    public class ThrowAim : MonoBehaviour
    {
        private const int MaxPoints = 96;
        private const int HitBufferSize = 8;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int LengthId = Shader.PropertyToID("_Length");

        [Header("Materials")]
        [Tooltip("Material with the GnoMore/ThrowArc shader: the dashed path.")]
        [SerializeField] private Material _arcMaterial;
        [Tooltip("Material with the GnoMore/ThrowTarget shader: the ring where the item lands.")]
        [SerializeField] private Material _targetMaterial;

        [Header("Look")]
        [Tooltip("Width (m) of the arc line.")]
        [SerializeField, Min(0.005f)] private float _arcWidth = 0.05f;
        [Tooltip("Colour of the arc and the ring when it lands on the ground.")]
        [SerializeField] private Color _color = new Color(1f, 0.95f, 0.75f, 0.85f);
        [Tooltip("Colour of the arc and the ring when it ends on another gnome or on the camper.")]
        [SerializeField] private Color _hitColor = new Color(1f, 0.4f, 0.25f, 0.95f);
        [Tooltip("Diameter (m) of the landing ring, before the item's size is added.")]
        [SerializeField, Min(0.05f)] private float _targetSize = 0.5f;
        [Tooltip("Height (m) of the landing ring above the surface it lies on.")]
        [SerializeField, Min(0f)] private float _targetLift = 0.02f;

        [Header("Path")]
        [Tooltip("Longest flight (s) the arc follows before it stops (no ring then).")]
        [SerializeField, Min(0.1f)] private float _maxSeconds = 2.5f;
        [Tooltip("Time step (s) of the path. Smaller is smoother and costs more raycasts.")]
        [SerializeField, Range(0.01f, 0.1f)] private float _step = 1f / 30f;
        [Tooltip("What the arc stops on. Triggers are ignored.")]
        [SerializeField] private LayerMask _mask = ~0;

        public static ThrowAim Instance { get; private set; }

        private static readonly RaycastHit[] Hits = new RaycastHit[HitBufferSize];

        private readonly Vector3[] _points = new Vector3[MaxPoints];
        private LineRenderer _line;
        private Transform _target;
        private Renderer _targetRenderer;
        private MaterialPropertyBlock _block;
        private PlayerInteractor _who;
        private Carryable _item;

        /// <summary>Starts drawing the arc of <paramref name="item"/> thrown by the local <paramref name="who"/>.</summary>
        public void Begin(PlayerInteractor who, Carryable item)
        {
            _who = who;
            _item = item;
        }

        /// <summary>Stops drawing (thrown, cancelled or the item is gone).</summary>
        public void End()
        {
            _who = null;
            _item = null;
            Hide();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
                Debug.LogWarning($"{name}: another ThrowAim ({Instance.name}) is already active; this one replaces it.", this);
            Instance = this;
            _block = new MaterialPropertyBlock();

            var lineObject = new GameObject("ArcoLanzamiento");
            lineObject.transform.SetParent(transform, false);
            _line = lineObject.AddComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _line.alignment = LineAlignment.View;
            _line.textureMode = LineTextureMode.Stretch;
            _line.numCapVertices = 2;
            _line.widthMultiplier = _arcWidth;
            _line.shadowCastingMode = ShadowCastingMode.Off;
            _line.receiveShadows = false;
            _line.lightProbeUsage = LightProbeUsage.Off;
            _line.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _line.sharedMaterial = _arcMaterial;
            _line.positionCount = 0;
            _line.enabled = false;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "DianaLanzamiento";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            _target = quad.transform;
            _targetRenderer = quad.GetComponent<Renderer>();
            _targetRenderer.sharedMaterial = _targetMaterial;
            _targetRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _targetRenderer.receiveShadows = false;
            _targetRenderer.enabled = false;

            if (_arcMaterial == null || _targetMaterial == null)
                Debug.LogWarning($"{name}: ThrowAim is missing a material; rerun GnoMore > V2 > Lanzables to assign them.", this);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void LateUpdate()
        {
            var view = FirstPersonCamera.Instance;
            if (_who == null || _item == null || view == null || _arcMaterial == null)
            {
                Hide();
                return;
            }

            _item.GetThrowLaunch(_who, view.transform.forward, out var position, out var velocity);
            var gravity = Physics.gravity;
            var damping = 1f / (1f + _item.ThrowDamping * _step);
            var steps = Mathf.Min(MaxPoints - 1, Mathf.CeilToInt(_maxSeconds / _step));

            var count = 0;
            var length = 0f;
            var landed = false;
            var onTarget = false;
            var normal = Vector3.up;
            _points[count++] = position;

            for (var i = 0; i < steps; i++)
            {
                // Same order as the physics step: gravity, then damping, then the move.
                velocity = (velocity + gravity * _step) * damping;
                var next = position + velocity * _step;
                if (Cast(position, next, out var hit))
                {
                    length += hit.distance;
                    _points[count++] = hit.point;
                    landed = true;
                    normal = hit.normal;
                    onTarget = IsTarget(hit.collider);
                    break;
                }

                length += Vector3.Distance(position, next);
                _points[count++] = next;
                position = next;
            }

            var color = onTarget ? _hitColor : _color;
            _line.positionCount = count;
            for (var i = 0; i < count; i++)
                _line.SetPosition(i, _points[i]);
            _line.widthMultiplier = _arcWidth;
            _block.Clear();
            _block.SetColor(ColorId, color);
            _block.SetFloat(LengthId, Mathf.Max(0.01f, length));
            _line.SetPropertyBlock(_block);
            _line.enabled = count > 1;

            _targetRenderer.enabled = landed && _targetMaterial != null;
            if (!landed)
                return;

            var size = _targetSize + _item.HoldHalfExtents.magnitude;
            var up = Mathf.Abs(normal.y) > 0.99f ? Vector3.forward : Vector3.up;
            _target.SetPositionAndRotation(_points[count - 1] + normal * _targetLift, Quaternion.LookRotation(normal, up));
            _target.localScale = new Vector3(size, size, size);
            _block.Clear();
            _block.SetColor(ColorId, color);
            _targetRenderer.SetPropertyBlock(_block);
        }

        // Nearest hit on the segment that is neither the thrower nor the item itself. Other players count: they are targets.
        private bool Cast(Vector3 from, Vector3 to, out RaycastHit nearest)
        {
            nearest = default;
            var delta = to - from;
            var distance = delta.magnitude;
            if (distance < 1e-5f)
                return false;

            var count = Physics.RaycastNonAlloc(from, delta / distance, Hits, distance, _mask, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (hit.distance >= best || hit.distance <= 0f)
                    continue;
                var other = hit.collider.transform;
                if (other.IsChildOf(_item.transform) || other.IsChildOf(_who.transform))
                    continue;
                best = hit.distance;
                nearest = hit;
            }

            return best < float.MaxValue;
        }

        // Another gnome or the camper (human or bot) at the end of the arc.
        private bool IsTarget(Collider collider)
        {
            if (collider.GetComponentInParent<CampistaBot>() != null)
                return true;
            var player = collider.GetComponentInParent<PlayerCharacter>();
            return player != null && !player.transform.IsChildOf(_who.transform);
        }

        private void Hide()
        {
            if (_line != null && _line.enabled)
            {
                _line.enabled = false;
                _line.positionCount = 0;
            }

            if (_targetRenderer != null)
                _targetRenderer.enabled = false;
        }
    }
}
