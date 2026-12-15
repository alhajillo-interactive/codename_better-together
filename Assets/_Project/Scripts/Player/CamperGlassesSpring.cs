using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// Presentation only: the camper's huge glasses lag behind the head on a spring (like the gnome's hat), so they slide down
    /// the nose on a landing, bounce on every step and tilt when he brakes or turns.
    /// The glasses are their own skinned mesh weighted to the head; at start they are re-skinned to a new bone, child of the
    /// head at the centre of the lenses, which this component swings. One mesh copy per camper (42 vertices), made once.
    /// Not networked: every peer runs the spring from the motion it already presents.
    /// Needs Read/Write on the model import (CampistaFinal.fbx): it reads the glasses' vertices and weights.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CamperGlassesSpring : MonoBehaviour
    {
        [Tooltip("Skinned mesh of the glasses. Empty = the child SkinnedMeshRenderer named 'lentes'.")]
        [SerializeField] private SkinnedMeshRenderer _glasses;
        [Tooltip("Spring stiffness (higher = faster, smaller wobble).")]
        [SerializeField, Min(1f)] private float _stiffness = 180f;
        [Tooltip("Spring damping (lower = more bounces).")]
        [SerializeField, Min(0f)] private float _damping = 7f;
        [Tooltip("How much the head's acceleration pushes the glasses (degrees per m/s²).")]
        [SerializeField, Min(0f)] private float _tiltPerAcceleration = 1.1f;
        [Tooltip("How far the glasses slide down the nose per m/s² of vertical acceleration (m).")]
        [SerializeField, Min(0f)] private float _slidePerAcceleration = 0.0012f;
        [Tooltip("Largest tilt of the glasses (degrees).")]
        [SerializeField, Range(0f, 60f)] private float _maxTilt = 22f;
        [Tooltip("Largest slide along the nose (m).")]
        [SerializeField, Min(0f)] private float _maxSlide = 0.035f;
        [Tooltip("A head step bigger than this in one frame (m) is a teleport: the spring is reset.")]
        [SerializeField, Min(0.1f)] private float _teleportDistance = 1f;

        // Child of the head with the lenses' swirl (CampistaGlassesSwirl.ChildName).
        private const string SwirlName = "RemolinoGafas";

        private Transform _head, _bone;
        private Vector3 _restLocalPosition;
        private Mesh _mesh;
        private bool _ready;

        private Vector3 _lastPosition, _lastVelocity;
        private bool _hasLast;
        private Vector2 _tilt, _tiltVelocity; // x = pitch (nods forward), y = roll (tilts sideways), degrees
        private float _slide, _slideVelocity;

        private void Awake()
        {
            var animator = GetComponentInChildren<Animator>(true);
            if (_glasses == null)
            {
                foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.name == "lentes")
                        _glasses = skin;
                }
            }

            _head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (_glasses == null || _head == null || _glasses.sharedMesh == null)
                return;

            var bones = _glasses.bones;
            var headIndex = System.Array.IndexOf(bones, _head);
            if (headIndex < 0)
                return;

            var source = _glasses.sharedMesh;
            var bindposes = source.bindposes;
            var weights = source.boneWeights;
            var vertices = source.vertices;

            // Centre of the lenses, from the vertices weighted to the head (bind space → world, with the current head pose).
            var headFromBind = _head.localToWorldMatrix * bindposes[headIndex];
            var center = Vector3.zero;
            var count = 0;
            for (var i = 0; i < vertices.Length; i++)
            {
                if (weights[i].boneIndex0 != headIndex)
                    continue;
                center += headFromBind.MultiplyPoint3x4(vertices[i]);
                count++;
            }

            if (count == 0)
                return;
            center /= count;

            _bone = new GameObject("LentesMuelle").transform;
            _bone.SetParent(_head, false);
            _bone.position = center;
            _bone.localRotation = Quaternion.identity;
            _restLocalPosition = _bone.localPosition;
            // The bottle-bottom swirl on the lenses (CampistaGlassesSwirl, a child of the head) rides the spring with them.
            var swirl = _head.Find(SwirlName);
            if (swirl != null)
                swirl.SetParent(_bone, true);

            // Same bind for the new bone: at rest it sits where the head would put those vertices.
            var newIndex = bones.Length;
            System.Array.Resize(ref bones, newIndex + 1);
            bones[newIndex] = _bone;
            System.Array.Resize(ref bindposes, newIndex + 1);
            bindposes[newIndex] = _bone.worldToLocalMatrix * _head.localToWorldMatrix * bindposes[headIndex];
            for (var i = 0; i < weights.Length; i++)
            {
                var w = weights[i];
                if (w.boneIndex0 == headIndex) w.boneIndex0 = newIndex;
                if (w.boneIndex1 == headIndex) w.boneIndex1 = newIndex;
                if (w.boneIndex2 == headIndex) w.boneIndex2 = newIndex;
                if (w.boneIndex3 == headIndex) w.boneIndex3 = newIndex;
                weights[i] = w;
            }

            _mesh = Instantiate(source);
            _mesh.name = source.name + "_Muelle";
            _mesh.boneWeights = weights;
            _mesh.bindposes = bindposes;
            _glasses.bones = bones;
            _glasses.sharedMesh = _mesh;
            _ready = true;
        }

        private void OnDestroy()
        {
            if (_mesh != null)
                Destroy(_mesh);
        }

        private void OnEnable() => _hasLast = false;

        private void LateUpdate()
        {
            if (!_ready)
                return;

            var dt = Time.deltaTime;
            var position = _head.position;
            if (dt <= 0f)
                return;

            var velocity = (position - _lastPosition) / dt;
            if (!_hasLast || (position - _lastPosition).sqrMagnitude > _teleportDistance * _teleportDistance)
            {
                _hasLast = true;
                _lastPosition = position;
                _lastVelocity = Vector3.zero;
                _tilt = _tiltVelocity = Vector2.zero;
                _slide = _slideVelocity = 0f;
                return;
            }

            var acceleration = (velocity - _lastVelocity) / dt;
            _lastPosition = position;
            _lastVelocity = velocity;

            // In the character's frame: braking (forward deceleration) nods the glasses forward, sideways tilts them,
            // falling slides them up and landing slams them down the nose.
            var forward = transform.forward;
            var right = transform.right;
            var push = new Vector2(Vector3.Dot(acceleration, forward), -Vector3.Dot(acceleration, right)) * -_tiltPerAcceleration;
            var slidePush = Vector3.Dot(acceleration, Vector3.up) * -_slidePerAcceleration;

            var steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.01f), 1, 8);
            var h = dt / steps;
            for (var i = 0; i < steps; i++)
            {
                _tiltVelocity += ((push - _tilt) * _stiffness - _tiltVelocity * _damping) * h;
                _tilt += _tiltVelocity * h;
                _slideVelocity += ((slidePush - _slide) * _stiffness - _slideVelocity * _damping) * h;
                _slide += _slideVelocity * h;
            }

            _tilt = Vector2.ClampMagnitude(_tilt, _maxTilt);
            _slide = Mathf.Clamp(_slide, -_maxSlide, _maxSlide);

            var swing = Quaternion.AngleAxis(_tilt.x, right) * Quaternion.AngleAxis(_tilt.y, forward);
            _bone.rotation = swing * _head.rotation;
            _bone.localPosition = _restLocalPosition + _head.InverseTransformVector(Vector3.up * _slide);
        }
    }
}
