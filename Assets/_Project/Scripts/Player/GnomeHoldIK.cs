using BetterTogether.Interaction;
using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// Presentation-only arms for a gnome holding something: the item is hugged against its belly and both hands rest on it.
    /// - Pose: <see cref="TryGetBodyHold"/> gives the held pose in front of the body, at the height and distance the gnome's own
    ///   arms reach (measured from its bones at Start). <see cref="PlayerInteractor.TryGetHoldPose"/> uses it for drawing, for the
    ///   release pose and for the throw's start, so the item leaves from where it is drawn.
    /// - Arms (after the Animator, in LateUpdate, after <see cref="Carryable"/> has drawn the item this frame): each arm reaches
    ///   the point of the item's hold box nearest to where that hand would rest (two-bone IK, elbows out and down), and the
    ///   mitten hand turns so its tip lies on that point. The gnome rig is generic (no humanoid IK, no fingers), so the arm
    ///   bones are found by name.
    /// Reads only what the held item and the gnome already replicate, so every peer draws the same thing; nothing is networked
    /// here. Late joiners, master changes and players leaving need nothing: it follows the current holder each frame.
    /// Added at runtime by <see cref="PlayerInteractor"/> on gnomes when the prefab has none, so the prefab needs no edit.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)] // After Carryable's LateUpdate has posed the item this frame.
    public sealed class GnomeHoldIK : MonoBehaviour
    {
        [Tooltip("Animator of the visual model. Empty = PlayerMovement's visual Animator, else the first Animator with a controller in the children.")]
        [SerializeField] private Animator _animator;

        [Header("Held pose (in front of the belly)")]
        [Tooltip("How far forward the hands reach to the item's near face, as a fraction of the arm's length (from the shoulders).")]
        [SerializeField, Range(0f, 1f)] private float _reachUse = 0.8f;
        [Tooltip("How far below the shoulders the hands hold the item, as a fraction of the arm's length (elbows bent).")]
        [SerializeField, Range(0f, 1f)] private float _gripDrop = 0.35f;
        [Tooltip("Extra distance (m) between the body and the item's near face; negative presses the item into the belly.")]
        [SerializeField] private float _extraFront;
        [Tooltip("The item's underside stays at least this high above the gnome's feet (m), so a big one is not dragged on the ground.")]
        [SerializeField, Min(0f)] private float _groundClearance = 0.02f;

        [Header("Arms on the item")]
        [Tooltip("Seconds the hands take to reach the item or let go.")]
        [SerializeField, Min(0.01f)] private float _gripBlend = 0.1f;
        [Tooltip("Strength of the arm IK while holding (1 = exactly on the item).")]
        [SerializeField, Range(0f, 1f)] private float _gripWeight = 1f;
        [Tooltip("A hand whose contact is farther than this from its shoulder (multiple of the arm's length) stays as animated (e.g. a far end of a two-gnome load).")]
        [SerializeField, Min(1f)] private float _maxStretch = 1.6f;
        [Tooltip("Elbow hint: how far out to the side and down of the shoulder-hand middle the elbows bend, as a fraction of the arm's length.")]
        [SerializeField] private Vector2 _elbowOut = new Vector2(0.6f, 0.4f);
        [Tooltip("How far the mitten's tip goes into the item's surface (fraction of the hand's length): a little, so it reads as pressing.")]
        [SerializeField, Range(0f, 0.5f)] private float _press = 0.1f;

        private PlayerInteractor _interactor;
        private PlayerMovement _movement;
        private Transform _leftUpper, _leftLower, _leftHand, _leftTip;
        private Transform _rightUpper, _rightLower, _rightHand, _rightTip;
        private float _weight;
        private bool _ready;

        // Measured once at Start, in the prefab's own pose (the same on every peer): the shoulders' middle above and ahead of the
        // root, and one arm's length (shoulder to wrist), in metres.
        private float _shoulderHeight;
        private float _shoulderForward;
        private float _armLength;

        /// <summary>True once the arm bones were found and measured.</summary>
        public bool Ready => _ready;

        /// <summary>Diagnostics: current weight of the arm IK.</summary>
        public float Weight => _weight;

        private void Awake()
        {
            _interactor = GetComponent<PlayerInteractor>();
            _movement = GetComponent<PlayerMovement>();
        }

        private void Start()
        {
            if (_animator == null && _movement != null)
                _animator = _movement.VisualAnimator;
            if (_animator == null)
            {
                foreach (var candidate in GetComponentsInChildren<Animator>())
                {
                    if (candidate.runtimeAnimatorController != null)
                    {
                        _animator = candidate;
                        break;
                    }
                }
            }

            if (_animator == null)
                return;

            var root = _animator.transform;
            _leftUpper = FindBone(root, "LeftArm");
            _leftLower = FindBone(root, "LeftForeArm");
            _leftHand = FindBone(root, "LeftHand");
            _leftTip = FindBone(root, "LeftHand_end");
            _rightUpper = FindBone(root, "RightArm");
            _rightLower = FindBone(root, "RightForeArm");
            _rightHand = FindBone(root, "RightHand");
            _rightTip = FindBone(root, "RightHand_end");
            if (_leftUpper == null || _leftLower == null || _leftHand == null
                || _rightUpper == null || _rightLower == null || _rightHand == null)
            {
                Debug.LogWarning($"{name}: GnomeHoldIK found no arm bones (LeftArm, LeftForeArm, LeftHand...); held items stay in front of the view.", this);
                return;
            }

            var shoulders = 0.5f * (_leftUpper.position + _rightUpper.position) - transform.position;
            _shoulderHeight = Vector3.Dot(shoulders, transform.up);
            _shoulderForward = Vector3.Dot(shoulders, transform.forward);
            _armLength = 0.5f * (Vector3.Distance(_leftUpper.position, _leftLower.position) + Vector3.Distance(_leftLower.position, _leftHand.position)
                + Vector3.Distance(_rightUpper.position, _rightLower.position) + Vector3.Distance(_rightLower.position, _rightHand.position));
            _ready = _armLength > 1e-4f;
        }

        // Runs once in Start. Bone names come from Mixamo ("mixamorig:LeftArm"); a prefix of any kind is accepted.
        private static Transform FindBone(Transform root, string bone)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                var n = child.name;
                if (n == bone || n.EndsWith(":" + bone))
                    return child;
            }

            return null;
        }

        /// <summary>
        /// Where a held item sits when this gnome holds it alone: level with its body, its near face where the hands reach and
        /// its middle at their height. Depends only on the gnome's root pose and the item, so every peer gets the same pose.
        /// </summary>
        public bool TryGetBodyHold(Carryable item, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = default;
            if (!_ready || item == null)
                return false;

            var body = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            rotation = body * Quaternion.Euler(item.HoldEuler);
            var forward = body * Vector3.forward;
            var half = item.HoldHalfExtents;
            var depth = Support(rotation, half, forward);
            var height = Support(rotation, half, Vector3.up);
            var centerHeight = Mathf.Max(_shoulderHeight - _armLength * _gripDrop, height + _groundClearance);
            var front = Mathf.Max(0f, _shoulderForward + _armLength * _reachUse + _extraFront);
            var center = transform.position + Vector3.up * centerHeight + forward * (front + depth);
            position = center - rotation * item.HoldCenter;
            return true;
        }

        private void LateUpdate()
        {
            if (!_ready || _animator == null || !_animator.isActiveAndEnabled || _interactor == null)
                return;

            var item = _interactor.CarriedOrPredicted;
            var dt = Time.deltaTime;
            _weight = Mathf.MoveTowards(_weight, item != null ? _gripWeight : 0f, dt / _gripBlend);
            if (item == null || _weight <= 0.001f)
                return;

            var right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            Reach(item, _leftUpper, _leftLower, _leftHand, _leftTip, -right);
            Reach(item, _rightUpper, _rightLower, _rightHand, _rightTip, right);
        }

        // One arm: the hand rests a bit ahead of and below its shoulder; its contact is the nearest point of the item's hold box
        // to that rest point. The wrist goes a hand's length back from the contact, so the mitten's tip lies on the item.
        private void Reach(Carryable item, Transform upper, Transform lower, Transform hand, Transform tip, Vector3 outward)
        {
            var shoulder = upper.position;
            var forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            var rest = shoulder + forward * (_armLength * _reachUse) - Vector3.up * (_armLength * _gripDrop);
            var t = item.transform;
            var contact = ClosestOnBox(t.position + t.rotation * item.HoldCenter, t.rotation, item.HoldHalfExtents, rest);
            if (Vector3.Distance(shoulder, contact) > _armLength * _maxStretch)
                return;

            var handLength = tip != null ? Vector3.Distance(hand.position, tip.position) : 0.3f * _armLength;
            var into = contact - shoulder;
            into = into.sqrMagnitude > 1e-8f ? into.normalized : forward;
            var wrist = contact - into * (handLength * (1f - _press));
            Arm(upper, lower, hand, wrist, outward);

            if (tip == null)
                return;
            var along = tip.position - hand.position;
            if (along.sqrMagnitude < 1e-10f)
                return;
            var aimed = Quaternion.FromToRotation(along, contact - hand.position) * hand.rotation;
            hand.rotation = Quaternion.Slerp(hand.rotation, aimed, _weight);
        }

        // Two-bone IK (as in CamperIK): bends the elbow to the reach the wrist needs, aims the upper arm at the target, then
        // rolls the arm about that line so the elbow points out and down. Blended by the grip weight.
        private void Arm(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 outward)
        {
            var a = upper.position;
            target = Vector3.Lerp(hand.position, target, _weight);
            var upperLength = Vector3.Distance(a, lower.position);
            var lowerLength = Vector3.Distance(lower.position, hand.position);
            if (upperLength < 1e-5f || lowerLength < 1e-5f)
                return;
            var reach = Mathf.Clamp(Vector3.Distance(a, target), 0.05f * (upperLength + lowerLength), (upperLength + lowerLength) * 0.999f);

            var toShoulder = a - lower.position;
            var toHand = hand.position - lower.position;
            var axis = Vector3.Cross(toShoulder, toHand);
            if (axis.sqrMagnitude < 1e-12f)
                axis = Vector3.Cross(toShoulder, Vector3.up);
            if (axis.sqrMagnitude < 1e-12f)
                axis = Vector3.Cross(toShoulder, outward);
            var cos = (upperLength * upperLength + lowerLength * lowerLength - reach * reach) / (2f * upperLength * lowerLength);
            var want = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
            lower.rotation = Quaternion.AngleAxis(want - Vector3.Angle(toShoulder, toHand), axis.normalized) * lower.rotation;

            upper.rotation = Quaternion.FromToRotation(hand.position - a, target - a) * upper.rotation;

            var line = target - a;
            var pole = 0.5f * (a + target) + (outward * _elbowOut.x - Vector3.up * _elbowOut.y) * _armLength;
            var elbow = Vector3.ProjectOnPlane(lower.position - a, line);
            var wanted = Vector3.ProjectOnPlane(pole - a, line);
            if (elbow.sqrMagnitude > 1e-10f && wanted.sqrMagnitude > 1e-10f)
                upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbow, wanted, line), line) * upper.rotation;
        }

        // Nearest point of a turned box to a point; a point inside goes out to the nearest face, so it is always on the surface.
        private static Vector3 ClosestOnBox(Vector3 center, Quaternion rotation, Vector3 half, Vector3 point)
        {
            var local = Quaternion.Inverse(rotation) * (point - center);
            var clamped = new Vector3(Mathf.Clamp(local.x, -half.x, half.x), Mathf.Clamp(local.y, -half.y, half.y), Mathf.Clamp(local.z, -half.z, half.z));
            if (clamped == local)
            {
                var dx = half.x - Mathf.Abs(local.x);
                var dy = half.y - Mathf.Abs(local.y);
                var dz = half.z - Mathf.Abs(local.z);
                if (dx <= dy && dx <= dz)
                    clamped.x = local.x >= 0f ? half.x : -half.x;
                else if (dy <= dz)
                    clamped.y = local.y >= 0f ? half.y : -half.y;
                else
                    clamped.z = local.z >= 0f ? half.z : -half.z;
            }

            return center + rotation * clamped;
        }

        // Half the extent of a turned box along a direction.
        private static float Support(Quaternion rotation, Vector3 half, Vector3 direction) =>
            Mathf.Abs(Vector3.Dot(rotation * Vector3.right, direction)) * half.x
            + Mathf.Abs(Vector3.Dot(rotation * Vector3.up, direction)) * half.y
            + Mathf.Abs(Vector3.Dot(rotation * Vector3.forward, direction)) * half.z;
    }
}
