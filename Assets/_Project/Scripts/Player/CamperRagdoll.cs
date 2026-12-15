using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// Presentation-only ragdoll for the camper. Built once at runtime from the humanoid bones (no prefab bones to keep in sync).
    /// The character itself (CharacterController + NetworkTransform) keeps flying where the network says; the ragdoll is a puppet
    /// leashed to it: the torso is pulled toward the character while the limbs flop freely, so every peer sees the same trajectory
    /// even though each simulates its own ragdoll. After the down time the camper gets up with a real get-up clip: on its back
    /// or on its belly depending on how the body lies, with the model turned to match the body and straightened while it rises.
    /// Not networked: whoever decides the knockdown must replicate it (event + tick) and call <see cref="Knockdown"/> on every peer.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CamperRagdoll : MonoBehaviour
    {
        [Header("Body")]
        [SerializeField, Tooltip("Animator of the visual model. Empty = first Animator in the children.")]
        private Animator _animator;
        [SerializeField, Tooltip("Total mass of the ragdoll (kg), split between the bones.")]
        private float _mass = 45f;
        [SerializeField, Tooltip("Scales every collider radius: >1 fattens the ragdoll, <1 slims it.")]
        private float _thickness = 1f;
        [SerializeField, Tooltip("Angular damping of the bones: low = floppy rag, high = stiff mannequin.")]
        private float _angularDamping = 0.5f;

        [Header("Knockdown")]
        [SerializeField, Tooltip("Seconds from the hit until the camper starts to get up.")]
        private float _downTime = 1.6f;
        [SerializeField, Tooltip("Seconds the blend takes from the ragdoll pose into the get-up clip (eased in and out: it leaves the resting rag without a jolt). Keep it inside the clips' lying wobble (about 0.4 s).")]
        private float _getUpTime = 0.25f;
        [SerializeField, Tooltip("Length (s) of the get-up clips (Campista_Levantarse*): the camper stays down until it ends.")]
        private float _getUpClipTime = 1.4f;
        [SerializeField, Tooltip("Animator state played when the body lies on its back.")]
        private string _getUpBackState = "LevantarseEspalda";
        [SerializeField, Tooltip("Animator state played when the body lies face down.")]
        private string _getUpFrontState = "LevantarseBarriga";
        [SerializeField, Tooltip("Upper-body layer put back in its rest state when the Animator comes back after the ragdoll (empty = none).")]
        private string _armsLayer = "Brazos";
        [SerializeField, Tooltip("Rest state of that layer (no motion: the body layer shows through).")]
        private string _armsRestState = "Libre";
        [SerializeField, Tooltip("Spin (rad/s) given to the torso by a hit, for a cartoon tumble.")]
        private float _tumble = 8f;
        [SerializeField, Tooltip("Random extra speed (m/s) thrown into each limb by a hit, so arms and legs flail.")]
        private float _limbFlail = 5f;

        [Header("Leash to the character")]
        [SerializeField, Tooltip("Pull (1/s²) of the torso toward the character while it flies.")]
        private float _flyStiffness = 90f;
        [SerializeField, Tooltip("Pull (1/s²) once the character is on the ground: keeps the body lying where the character is.")]
        private float _groundStiffness = 14f;
        [SerializeField, Tooltip("Damping ratio of the leash (1 = no overshoot).")]
        private float _leashDamping = 0.6f;
        [SerializeField, Tooltip("Height of the hips above the character's feet while lying.")]
        private float _lyingHeight = 0.18f;
        [SerializeField, Tooltip("Cap on the leash acceleration (m/s²), so a teleport doesn't launch the body.")]
        private float _maxLeashAcceleration = 80f;

        private enum Phase { Off, Down, GettingUp }

        // Bone order: hips, spine, head, then mirrored limbs. Parents always come before their children.
        private static readonly HumanBodyBones[] Bones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
        };
        private static readonly int[] ParentIndex = { -1, 0, 1, 1, 3, 1, 5, 0, 7, 0, 9 };
        private static readonly float[] MassShare = { 0.2f, 0.2f, 0.1f, 0.05f, 0.04f, 0.05f, 0.04f, 0.1f, 0.06f, 0.1f, 0.06f };

        private Transform[] _bones;
        private Rigidbody[] _bodies;
        private Collider[] _colliders;
        private Collider[] _ownColliders;
        private Quaternion[] _snapshot;
        private bool _built;

        private Transform _hipsParent;
        private Vector3 _hipsLocalPosition, _hipsLocalScale;
        private Quaternion _hipsLocalRotation;
        private Vector3 _hipsRestInRoot;
        private Vector3 _snapshotHipsPosition;
        private Quaternion _snapshotHipsRotation;

        private Transform _model;
        private Quaternion _modelRestInRoot;
        private float _modelYaw;
        private bool _hasGetUpClip;
        // Animator parameters cleared when it is switched back on (see ResetAnimatorParameters).
        private int[] _triggers = System.Array.Empty<int>();
        private bool _hasJumpParameter;
        private int _armsLayerIndex = -1;
        private int _armsRestHash;
        private static readonly int JumpParameter = Animator.StringToHash("IsJump");

        private Phase _phase;
        private float _phaseStart;
        private bool _grounded;
        private Vector3 _lastRootPosition, _rootVelocity;

        /// <summary>True while the ragdoll drives the bones (down or blending back). Squash and other bone effects must stay off.</summary>
        public bool IsActive => _phase != Phase.Off;

        /// <summary>True while lying or flying, before the get-up blend starts.</summary>
        public bool IsDown => _phase == Phase.Down;

        /// <summary>Seconds a full knockdown takes, get-up included (what the character should stay stunned).</summary>
        public float Duration => _downTime + Mathf.Max(_getUpTime, _getUpClipTime);

        private void Awake()
        {
            if (_animator == null)
                _animator = GetComponentInChildren<Animator>();
            Build();
        }

        private void Build()
        {
            if (_animator == null || !_animator.isHuman)
                return;

            var count = Bones.Length;
            _bones = new Transform[count];
            for (var i = 0; i < count; i++)
            {
                _bones[i] = _animator.GetBoneTransform(Bones[i]);
                if (_bones[i] == null)
                    return;
            }

            // Colliders the camper already has (CharacterController, triggers): the ragdoll must ignore them.
            _ownColliders = GetComponentsInChildren<Collider>(true);

            _bodies = new Rigidbody[count];
            _colliders = new Collider[count];
            _snapshot = new Quaternion[count];

            var up = transform.up;
            var right = transform.right;
            var forward = transform.forward;
            var hips = _bones[0];
            var leftThigh = _bones[7].position;
            var rightThigh = _bones[9].position;
            var shoulders = Vector3.Distance(_bones[3].position, _bones[5].position);
            var hand = Bone(HumanBodyBones.LeftHand, _bones[4]).position;
            var rightHand = Bone(HumanBodyBones.RightHand, _bones[6]).position;
            var leftFoot = Bone(HumanBodyBones.LeftFoot, _bones[8]).position;
            var rightFoot = Bone(HumanBodyBones.RightFoot, _bones[10]).position;
            var neck = Bone(HumanBodyBones.Neck, _bones[2]).position;

            // Hips: a sideways capsule across both thighs.
            var hipsRadius = Vector3.Distance(leftThigh, rightThigh) * 0.55f;
            _colliders[0] = Capsule(hips, leftThigh, rightThigh, hipsRadius);
            // Spine: from the spine bone to the neck, as wide as the shoulders.
            _colliders[1] = Capsule(_bones[1], _bones[1].position, neck, shoulders * 0.32f);
            // Head: a sphere around the (big, cartoon) head, sized from the top of the mesh.
            _colliders[2] = HeadSphere(_bones[2], up);
            _colliders[3] = Limb(3, _bones[4].position, 0.2f);
            _colliders[4] = Limb(4, Extend(_bones[4].position, hand, 1.2f), 0.16f);
            _colliders[5] = Limb(5, _bones[6].position, 0.2f);
            _colliders[6] = Limb(6, Extend(_bones[6].position, rightHand, 1.2f), 0.16f);
            _colliders[7] = Limb(7, _bones[8].position, 0.22f);
            _colliders[8] = Limb(8, Extend(_bones[8].position, leftFoot, 1.08f), 0.17f);
            _colliders[9] = Limb(9, _bones[10].position, 0.22f);
            _colliders[10] = Limb(10, Extend(_bones[10].position, rightFoot, 1.08f), 0.17f);

            for (var i = 0; i < count; i++)
            {
                var body = _bones[i].gameObject.AddComponent<Rigidbody>();
                body.mass = _mass * MassShare[i];
                body.angularDamping = _angularDamping;
                body.linearDamping = 0.05f;
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.maxDepenetrationVelocity = 4f;
                body.solverIterations = 12;
                _bodies[i] = body;
                _colliders[i].enabled = false;
            }

            // Joint axes and limits follow Unity's ragdoll wizard; the right side is mirrored so both elbows/shoulders bend inward.
            Joint(1, right, forward, -20f, 20f, 10f);
            Joint(2, right, forward, -40f, 25f, 25f);
            Joint(3, up, forward, -70f, 10f, 50f);
            Joint(4, forward, up, -90f, 0f, 0f);
            Joint(5, -up, forward, -70f, 10f, 50f);
            Joint(6, -forward, up, -90f, 0f, 0f);
            Joint(7, right, forward, -20f, 70f, 30f);
            Joint(8, right, forward, -80f, 0f, 0f);
            Joint(9, right, forward, -20f, 70f, 30f);
            Joint(10, right, forward, -80f, 0f, 0f);

            _hipsParent = hips.parent;
            _hipsLocalPosition = hips.localPosition;
            _hipsLocalRotation = hips.localRotation;
            _hipsLocalScale = hips.localScale;
            _model = _animator.transform;
            _modelRestInRoot = Quaternion.Inverse(transform.rotation) * _model.rotation;
            _hasGetUpClip = _animator.runtimeAnimatorController != null
                && _animator.HasState(0, Animator.StringToHash(_getUpBackState)) && _animator.HasState(0, Animator.StringToHash(_getUpFrontState));
            CacheAnimatorParameters();
            _built = true;
        }

        private Transform Bone(HumanBodyBones bone, Transform fallback)
        {
            var t = _animator.GetBoneTransform(bone);
            return t != null ? t : fallback;
        }

        // A limb capsule from its bone to the given end, as thick as a fraction of its length.
        private CapsuleCollider Limb(int index, Vector3 end, float thicknessOfLength)
        {
            var start = _bones[index].position;
            return Capsule(_bones[index], start, end, Vector3.Distance(start, end) * thicknessOfLength);
        }

        private static Vector3 Extend(Vector3 from, Vector3 to, float factor) => from + (to - from) * factor;

        private CapsuleCollider Capsule(Transform bone, Vector3 a, Vector3 b, float radius)
        {
            radius *= _thickness;
            var scale = Mathf.Max(1e-4f, bone.lossyScale.x);
            var la = bone.InverseTransformPoint(a);
            var lb = bone.InverseTransformPoint(b);
            var d = lb - la;
            var axis = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? (Mathf.Abs(d.x) > Mathf.Abs(d.z) ? 0 : 2) : (Mathf.Abs(d.y) > Mathf.Abs(d.z) ? 1 : 2);

            var capsule = bone.gameObject.AddComponent<CapsuleCollider>();
            capsule.direction = axis;
            capsule.center = (la + lb) * 0.5f;
            capsule.radius = radius / scale;
            capsule.height = Mathf.Abs(d[axis]) + capsule.radius * 2f;
            return capsule;
        }

        private SphereCollider HeadSphere(Transform head, Vector3 up)
        {
            var top = head.position.y + 0.25f;
            foreach (var mesh in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                top = Mathf.Max(top, mesh.bounds.max.y);
            var height = Mathf.Max(0.1f, top - head.position.y);

            var sphere = head.gameObject.AddComponent<SphereCollider>();
            var scale = Mathf.Max(1e-4f, head.lossyScale.x);
            sphere.center = head.InverseTransformPoint(head.position + up * height * 0.45f);
            sphere.radius = height * 0.5f * _thickness / scale;
            return sphere;
        }

        private void Joint(int index, Vector3 twistAxis, Vector3 swingAxis, float low, float high, float swing)
        {
            var bone = _bones[index];
            var joint = bone.gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody = _bodies[ParentIndex[index]];
            joint.axis = bone.InverseTransformDirection(twistAxis).normalized;
            joint.swingAxis = bone.InverseTransformDirection(swingAxis).normalized;
            joint.lowTwistLimit = new SoftJointLimit { limit = low };
            joint.highTwistLimit = new SoftJointLimit { limit = high };
            joint.swing1Limit = new SoftJointLimit { limit = swing };
            joint.swing2Limit = new SoftJointLimit { limit = swing };
            joint.enableProjection = true;
            joint.projectionDistance = 0.05f;
            joint.enablePreprocessing = false;
        }

        /// <summary>
        /// Throws the camper's body as a ragdoll with the character's launch velocity. Call it on every peer when the knockdown
        /// starts (the character itself should be launched with the same velocity by its owner). A second hit while down re-throws.
        /// </summary>
        public void Knockdown(Vector3 velocity)
        {
            if (!_built || !isActiveAndEnabled)
                return;

            if (_phase != Phase.Down)
            {
                // Rest offset of the hips in the character's space, taken from the current animated pose.
                _hipsRestInRoot = transform.InverseTransformPoint(_bones[0].position);

                _animator.enabled = false;
                // Detach the skeleton so the character moving (network interpolation) doesn't drag the dynamic bones along.
                _bones[0].SetParent(null, true);

                for (var i = 0; i < _bodies.Length; i++)
                {
                    _colliders[i].enabled = true;
                    _bodies[i].isKinematic = false;
                }

                IgnoreOwnColliders();
            }

            var flat = Vector3.ProjectOnPlane(velocity, Vector3.up);
            var spinAxis = flat.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, flat.normalized) : transform.right;
            for (var i = 0; i < _bodies.Length; i++)
            {
                var flail = i >= 3 ? Random.insideUnitSphere * _limbFlail : Vector3.zero;
                _bodies[i].linearVelocity = velocity + flail;
                _bodies[i].angularVelocity = i < 2 ? spinAxis * _tumble : Vector3.zero;
            }

            _lastRootPosition = transform.position;
            _rootVelocity = velocity;
            _grounded = false;
            _phase = Phase.Down;
            _phaseStart = Time.time;
        }

        private void IgnoreOwnColliders()
        {
            for (var i = 0; i < _colliders.Length; i++)
            {
                for (var j = 0; j < _ownColliders.Length; j++)
                {
                    if (_ownColliders[j] != null && !_ownColliders[j].isTrigger)
                        Physics.IgnoreCollision(_colliders[i], _ownColliders[j], true);
                }
            }
        }

        private void Update()
        {
            if (_phase != Phase.Down)
                return;

            var dt = Time.deltaTime;
            if (dt > 0f)
            {
                var velocity = (transform.position - _lastRootPosition) / dt;
                _rootVelocity = Vector3.Lerp(_rootVelocity, velocity, 1f - Mathf.Exp(-12f * dt));
                _lastRootPosition = transform.position;
            }

            var elapsed = Time.time - _phaseStart;
            if (!_grounded && elapsed > 0.2f && Mathf.Abs(_rootVelocity.y) < 0.6f)
                _grounded = true;

            if (elapsed >= _downTime)
                BeginGetUp();
        }

        private void FixedUpdate()
        {
            if (_phase != Phase.Down)
                return;

            if (_grounded)
            {
                Leash(_bodies[0], transform.position + Vector3.up * _lyingHeight, _groundStiffness);
            }
            else
            {
                // Only the hips follow the character: the torso is free to tumble around them.
                Leash(_bodies[0], transform.TransformPoint(_hipsRestInRoot), _flyStiffness);
            }
        }

        private void Leash(Rigidbody body, Vector3 target, float stiffness)
        {
            var damping = 2f * Mathf.Sqrt(stiffness) * _leashDamping;
            var acceleration = (target - body.position) * stiffness + (_rootVelocity - body.linearVelocity) * damping;
            body.AddForce(Vector3.ClampMagnitude(acceleration, _maxLeashAcceleration), ForceMode.Acceleration);
        }

        private void BeginGetUp()
        {
            // Which way the body lies: the chest's normal (hips' left-to-right × hips-to-spine) up = on its back.
            var across = _bones[9].position - _bones[7].position;
            var along = _bones[1].position - _bones[0].position;
            var chest = Vector3.Cross(across, along);
            var onBack = chest.y > 0f;
            // The get-up clips lie along the model's forward axis: head behind on the back, ahead on the belly.
            var headward = Vector3.ProjectOnPlane(along, Vector3.up);
            _modelYaw = 0f;
            // Only a child model can be turned: the character's own rotation belongs to the network.
            if (_hasGetUpClip && _model != transform && headward.sqrMagnitude > 1e-4f)
            {
                var modelForward = onBack ? -headward : headward;
                _modelYaw = Vector3.SignedAngle(transform.forward, modelForward, Vector3.up);
            }

            for (var i = 0; i < _bodies.Length; i++)
            {
                _snapshot[i] = _bones[i].localRotation;
                _bodies[i].isKinematic = true;
                _colliders[i].enabled = false;
            }

            _snapshotHipsPosition = _bones[0].position;
            _snapshotHipsRotation = _bones[0].rotation;
            Reattach();

            _animator.enabled = true;
            ResetAnimatorParameters();
            if (_hasGetUpClip)
                _animator.Play(onBack ? _getUpBackState : _getUpFrontState, 0, 0f);
            _phase = Phase.GettingUp;
            _phaseStart = Time.time;
        }

        // Once, on Build (the parameter list allocates).
        private void CacheAnimatorParameters()
        {
            if (_animator.runtimeAnimatorController == null)
                return;

            var parameters = _animator.parameters;
            var count = 0;
            foreach (var parameter in parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Trigger)
                    count++;
                _hasJumpParameter |= parameter.nameHash == JumpParameter;
            }

            _triggers = new int[count];
            count = 0;
            foreach (var parameter in parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Trigger)
                    _triggers[count++] = parameter.nameHash;
            }

            _armsLayerIndex = string.IsNullOrEmpty(_armsLayer) ? -1 : _animator.GetLayerIndex(_armsLayer);
            _armsRestHash = Animator.StringToHash(_armsRestState);
            if (_armsLayerIndex >= 0 && !_animator.HasState(_armsLayerIndex, _armsRestHash))
                _armsLayerIndex = -1;
        }

        // The Animator comes back from the ragdoll with whatever was set before the hit or while it was off: a kick, lift or
        // reaction trigger would cut the get-up, and an IsJump left on would send it to the jump in 1-2 frames. Triggers are
        // cleared, IsJump starts false (the movement writes the real value on its next Render: the camper is stunned and not
        // jumping while getting up) and the arms layer starts from its rest state, so nothing it held before the hit plays.
        private void ResetAnimatorParameters()
        {
            if (!_animator.isActiveAndEnabled || _animator.runtimeAnimatorController == null)
                return;

            for (var i = 0; i < _triggers.Length; i++)
                _animator.ResetTrigger(_triggers[i]);
            if (_hasJumpParameter)
                _animator.SetBool(JumpParameter, false);
            if (_armsLayerIndex >= 0)
                _animator.Play(_armsRestHash, _armsLayerIndex, 0f);
        }

        private void Reattach()
        {
            var hips = _bones[0];
            hips.SetParent(_hipsParent, false);
            hips.localPosition = _hipsLocalPosition;
            hips.localRotation = _hipsLocalRotation;
            hips.localScale = _hipsLocalScale;
        }

        private void LateUpdate()
        {
            if (_phase != Phase.GettingUp)
                return;

            var elapsed = Time.time - _phaseStart;

            // The model starts turned to lie where the body lies and comes back to the character's facing as it stands up.
            var total = _hasGetUpClip ? Mathf.Max(_getUpTime, _getUpClipTime) : _getUpTime;
            var straighten = total > 0f ? Mathf.Clamp01(elapsed / total) : 1f;
            straighten = straighten * straighten * (3f - 2f * straighten);
            if (_model != transform)
                _model.rotation = Quaternion.AngleAxis(_modelYaw * (1f - straighten), Vector3.up) * transform.rotation * _modelRestInRoot;

            if (elapsed >= total)
            {
                _phase = Phase.Off;
                return;
            }

            // The Animator has just posed the bones; pull them from the ragdoll pose toward it. Eased in and out: the rag was at
            // rest, so the blend starts at rest too (an ease-out would jolt every limb on its first frame), and it settles into
            // the clip's lying wobble, which carries the motion on.
            var t = _getUpTime > 0f ? Mathf.Clamp01(elapsed / _getUpTime) : 1f;
            if (t >= 1f)
                return;
            var w = t * t * (3f - 2f * t);
            for (var i = 1; i < _bones.Length; i++)
                _bones[i].localRotation = Quaternion.SlerpUnclamped(_snapshot[i], _bones[i].localRotation, w);

            var hips = _bones[0];
            hips.SetPositionAndRotation(
                Vector3.LerpUnclamped(_snapshotHipsPosition, hips.position, w),
                Quaternion.SlerpUnclamped(_snapshotHipsRotation, hips.rotation, w));
        }

        private void OnDisable()
        {
            // Despawned or disabled mid-knockdown: put the skeleton back so nothing is left orphaned in the scene.
            if (_phase == Phase.Off || !_built)
                return;

            for (var i = 0; i < _bodies.Length; i++)
            {
                _bodies[i].isKinematic = true;
                _colliders[i].enabled = false;
            }

            if (_bones[0].parent != _hipsParent)
                Reattach();
            if (_model != null && _model != transform)
                _model.rotation = transform.rotation * _modelRestInRoot;
            if (_animator != null)
            {
                _animator.enabled = true;
                ResetAnimatorParameters();
            }
            _phase = Phase.Off;
        }
    }
}
