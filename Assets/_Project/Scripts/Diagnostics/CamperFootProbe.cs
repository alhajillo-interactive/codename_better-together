using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Diagnostics
{
    /// <summary>One foot in one frame, as the probe saw it after every LateUpdate (final pose).</summary>
    public struct FootSample
    {
        public Vector3 Ankle;            // foot bone position (world)
        public Vector3 Contact;          // lowest sole point (world)
        public int ContactPoint;         // index of the lowest sole point (CamperIK order)
        public float SoleHeight;         // lowest sole point above the ground right under it (m; negative = sunk)
        public float GroundY;            // ground height under the lowest sole point (NegativeInfinity = no ground)
        public Vector3 GroundNormal;
        public float ContactSpeed;       // horizontal speed of that same sole point since last frame (m/s)
        public float AnkleSpeed;         // horizontal speed of the ankle (m/s)
        public float AnkleStep;          // 3D displacement of the ankle since last frame (m)
        public float PreLateShift;       // how far CamperIK's LateUpdate (floor + pin) moved the ankle this frame (m)
        public float HipAngle;           // angle between the thigh and the hips' down axis (deg)
        public float KneeAngle;          // knee flexion: angle between thigh and shin (deg, 0 = straight)
        public float AnkleAngle;         // angle between the shin and the heel-to-toe line, minus 90 (deg)
        public float KneeForward;        // knee offset from the hip-ankle line along the hips' forward (m; negative = behind)
        public float Reach;              // hip-ankle distance / (thigh + shin) of this frame (1 = locked straight)
        public float WorldReach;         // hip-ankle distance / leg length at rest (squash and stretch included)
        public float FootNormalAngle;    // angle between the sole's up and the ground normal (deg)
        public float MaxJointStep;       // biggest frame-to-frame local rotation change of thigh, shin or foot (deg)
        public bool Pinned, Releasing;   // CamperIK pin state
        public float Clearance;          // CamperIK swing clearance (m)
    }

    /// <summary>The camper in one frame: both feet plus Animator state, parameters and IK weights.</summary>
    public struct ProbeFrame
    {
        public int Frame;
        public float Time;
        public float Dt;
        public Vector3 Root;
        public float RootSpeed;
        public int State0, Next0, State1, Next1;
        public bool InTransition0, InTransition1, AnyState0;
        public float StateTime0, TransitionTime0, StateTime1, TransitionTime1;
        public float Movement, StepSpeed, VerticalSpeed;
        public bool Jump;
        public float FeetWeight, HipsOffset, HandWeight, LookWeight;
        public float ScaleUp;            // model's local scale along up / rest (squash and stretch)
        public float HipsHeight;         // hips bone above the root (m; low = body on the floor)
        public float Facing;             // model yaw from the root (deg)
        public float ArmsLevel;          // largest |dot(upper arm, up)| of both arms (T-pose check: small = arms level)
        public float ArmsSideways;       // smallest |dot(upper arm, model right)| of both arms (T-pose check: ~1)
        public long IKTicks;             // Stopwatch ticks CamperIK spent this frame
        public int Marker;               // free tag set by the test driver (event id)
        public FootSample Left, Right;
    }

    /// <summary>
    /// Runtime probe of the camper's legs (player or bot, or a test rig). Runs after every LateUpdate (execution order
    /// 32000) so it sees the final pose: Animator, Mecanim IK and CamperIK's floor, pin and two-bone solve. Records one
    /// <see cref="ProbeFrame"/> per frame into a preallocated ring (no allocation per frame); <see cref="WriteCsv"/> dumps it.
    /// Optional on-screen panel (state, transition, weights) and debug rays (probe rays, contact points, ground normals).
    /// Presentation only: reads, never writes, so it is safe on any peer (nothing networked).
    /// </summary>
    [DefaultExecutionOrder(32000)]
    [DisallowMultipleComponent]
    public sealed class CamperFootProbe : MonoBehaviour
    {
        [Tooltip("Frames kept in memory (ring buffer). 7200 = 2 minutes at 60 fps.")]
        [SerializeField, Min(16)] private int _capacity = 7200;
        [Tooltip("Ground layers measured against. Empty = Environment.")]
        [SerializeField] private LayerMask _groundMask;
        [Tooltip("Height above each sole point the ground ray starts (m).")]
        [SerializeField, Min(0.05f)] private float _rayUp = 0.6f;
        [Tooltip("Length below each sole point the ground ray reaches (m).")]
        [SerializeField, Min(0.05f)] private float _rayDown = 1.5f;
        [Tooltip("Show the state / transition / weights panel.")]
        [SerializeField] private bool _showPanel;
        [Tooltip("Draw the ground rays, contact points and normals with Debug.DrawRay.")]
        [SerializeField] private bool _drawRays;
        [Tooltip("Record frames (off = panel and rays only).")]
        [SerializeField] private bool _record = true;

        private CamperIK _ik;
        private Animator _animator;
        private Transform _model;
        private Vector3 _restScale = Vector3.one;
        private Quaternion _restModelRotation = Quaternion.identity;
        private int _upAxis = 1;
        private Leg _left, _right;
        private Transform _hips, _spine, _leftArm, _rightArm, _leftElbow, _rightElbow;
        private ProbeFrame[] _frames;
        private int _head, _count;
        private long _lastTicks;
        private Vector3 _lastRoot;
        private bool _hasLast;
        private int _marker;
        private float _legLength;
        private readonly StringBuilder _panel = new StringBuilder(256);
        private string _panelText = string.Empty;
        private int _panelFrame;
        // Shoe skinning (chosen once at Bind): the bones that move shoe vertices with their bind poses, and per shoe vertex
        // its bind-space position and up to 4 (bone, weight) pairs. Skinned by hand each frame (linear blend skinning, the
        // same formula the GPU uses), so no BakeMesh scale convention can shift the sole.
        private Transform[] _shoeBones = System.Array.Empty<Transform>();
        private Matrix4x4[] _shoeBind = System.Array.Empty<Matrix4x4>(), _shoeSkin = System.Array.Empty<Matrix4x4>();
        private int _movementHash, _speedHash, _verticalHash, _jumpHash;
        private bool _hasMovement, _hasSpeed, _hasVertical, _hasJump;
        // Fixed sole points (bone units, CamperIK order) measured on the shoe mesh; when set they win over everything else,
        // so every test measures the sole with the same points whether CamperIK is present or not.
        private readonly Vector3[] _fixedLeft = new Vector3[7], _fixedRight = new Vector3[7];
        private bool _hasFixedSole;

        private sealed class Leg
        {
            public Transform Upper, Lower, Foot, Toes;
            public Vector3 RestUpLocal;                     // world up at rest, in the foot bone's frame
            public readonly Vector3[] Sole = new Vector3[7];   // bone frames (CamperIK order)
            public readonly Vector3[] Prev = new Vector3[7];   // last frame's sole points (world)
            public Quaternion PrevUpper, PrevLower, PrevFoot;
            public Vector3 PrevAnkle, PreLateAnkle;
            public bool HasPrev;
            public float RestLength;
            // The shoe: vertices of the skinned mesh whose main bone is this foot (or a bone under it), chosen once at Bind
            // and baked every frame (the visible sole, exactly what the clip builder grounds on). Not 7 sample points.
            public Vector3[] ShoeWorld, ShoePrev, ShoeBindPos;
            public int[] ShoeBoneIdx;      // 4 per vertex (index into _shoeBones)
            public float[] ShoeWeight;     // 4 per vertex
            public int ShoeCount;
        }

        /// <summary>Frames recorded (up to the capacity).</summary>
        public int Count => _count;
        /// <summary>Leg length hip to ankle at rest, average of both legs (m, world).</summary>
        public float LegLength => _legLength;
        /// <summary>Most recent frame (default before the first).</summary>
        public ProbeFrame Last => _count > 0 ? _frames[(_head - 1 + _frames.Length) % _frames.Length] : default;
        /// <summary>Free tag copied into every following frame (test drivers mark events with it).</summary>
        public int Marker { get => _marker; set => _marker = value; }
        public bool ShowPanel { get => _showPanel; set => _showPanel = value; }
        public bool DrawRays { get => _drawRays; set => _drawRays = value; }
        /// <summary>True when the sole is measured with fixed mesh points (SetSolePoints or CamperIK's), false when it is
        /// only the Animator's feetBottomHeight estimate under the ankle (unreliable: 1-26 cm above the shoe mesh).</summary>
        public bool MeshSole => _hasFixedSole || (_ik != null && _ik.LeftSolePoints != null);

        /// <summary>
        /// Measures the sole with these fixed points (7 per foot, bone units, CamperIK order: heel, inner heel edge, outer
        /// side in the foot bone's frame; ball, toe tip, toe cap, inner toe edge in the toes bone's frame), e.g. CamperIK's
        /// serialized _leftSole/_rightSole, measured on the CampistaFinal shoe mesh. Call once, before or after Bind.
        /// </summary>
        public void SetSolePoints(Vector3[] left, Vector3[] right)
        {
            if (left == null || right == null || left.Length != 7 || right.Length != 7)
                return;
            for (var i = 0; i < 7; i++)
            {
                _fixedLeft[i] = left[i];
                _fixedRight[i] = right[i];
                if (_left != null)
                {
                    _left.Sole[i] = left[i];
                    _right.Sole[i] = right[i];
                }
            }

            _hasFixedSole = true;
        }

        /// <summary>Frame i of the recorded window (0 = oldest).</summary>
        public ProbeFrame Get(int i) => _frames[(_head - _count + i + _frames.Length) % _frames.Length];

        public void Clear()
        {
            _count = 0;
            _head = 0;
            _hasLast = false;
            if (_left != null) _left.HasPrev = false;
            if (_right != null) _right.HasPrev = false;
        }

        private void Awake()
        {
            _frames = new ProbeFrame[_capacity];
            if (_groundMask.value == 0)
                _groundMask = LayerMask.GetMask("Environment");
        }

        /// <summary>Binds the probe (call once; also called lazily). Needs a humanoid Animator in the children.</summary>
        public bool Bind()
        {
            if (_animator != null)
                return true;
            _ik = GetComponent<CamperIK>();
            _animator = _ik != null && _ik.IKAnimator != null ? _ik.IKAnimator : null;
            if (_animator == null)
            {
                foreach (var candidate in GetComponentsInChildren<Animator>(true))
                {
                    if (candidate.isHuman)
                    {
                        _animator = candidate;
                        break;
                    }
                }
            }

            if (_animator == null || !_animator.isHuman)
                return false;
            _model = _animator.transform;
            _restScale = _model.localScale;
            _restModelRotation = _model.localRotation;
            var localUp = Quaternion.Inverse(_model.rotation) * Vector3.up;
            float ax = Mathf.Abs(localUp.x), ay = Mathf.Abs(localUp.y), az = Mathf.Abs(localUp.z);
            _upAxis = ax > ay ? (ax > az ? 0 : 2) : (ay > az ? 1 : 2);
            _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            _spine = _animator.GetBoneTransform(HumanBodyBones.Spine);
            _leftArm = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _rightArm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _leftElbow = _animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _rightElbow = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _left = MakeLeg(true);
            _right = MakeLeg(false);
            BuildShoes();
            _legLength = 0.5f * (_left.RestLength + _right.RestLength);
            foreach (var p in _animator.parameters)
            {
                if (p.name == "Movement") { _movementHash = p.nameHash; _hasMovement = true; }
                else if (p.name == "PasoVelocidad") { _speedHash = p.nameHash; _hasSpeed = true; }
                else if (p.name == "VerticalSpeed") { _verticalHash = p.nameHash; _hasVertical = true; }
                else if (p.name == "IsJump") { _jumpHash = p.nameHash; _hasJump = true; }
            }

            return true;
        }

        // Sole points: the fixed mesh points (SetSolePoints), else CamperIK's (when present and started), else an estimate
        // under the ankle, ball and toe tip from feetBottomHeight (last resort: it sits 1-26 cm above the shoe mesh).
        private Leg MakeLeg(bool left)
        {
            var leg = new Leg
            {
                Upper = _animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg),
                Lower = _animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg),
                Foot = _animator.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot),
                Toes = _animator.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes),
            };
            leg.RestLength = Vector3.Distance(leg.Upper.position, leg.Lower.position) + Vector3.Distance(leg.Lower.position, leg.Foot.position);
            leg.RestUpLocal = Quaternion.Inverse(RestRotation(leg.Foot)) * Vector3.up;
            var sole = _hasFixedSole ? (left ? _fixedLeft : _fixedRight) : _ik != null ? (left ? _ik.LeftSolePoints : _ik.RightSolePoints) : null;
            if (sole != null && sole.Count == 7)
            {
                for (var i = 0; i < 7; i++)
                    leg.Sole[i] = sole[i];
            }
            else
            {
                var bottom = left ? _animator.leftFeetBottomHeight : _animator.rightFeetBottomHeight;
                var down = leg.Foot.InverseTransformVector(Vector3.down * bottom * _animator.transform.lossyScale.y);
                leg.Sole[0] = leg.Sole[1] = leg.Sole[2] = down;
                var toesDown = leg.Toes.InverseTransformVector(Vector3.down * Mathf.Max(0f, leg.Toes.position.y - (leg.Foot.position.y - bottom)));
                for (var i = 3; i < 7; i++)
                    leg.Sole[i] = toesDown;
            }

            return leg;
        }

        // Once, at Bind: which skinned-mesh vertices are shoe (main bone = a foot or a bone under it), the same selection the
        // clip builder grounds on (CampistaFinalAnimationBuilder.Feet FootRig.FindShoes). Allocates here only.
        private void BuildShoes()
        {
            var bones = new List<Transform>();
            var binds = new List<Matrix4x4>();
            var pos = new[] { new List<Vector3>(), new List<Vector3>() };
            var idx = new[] { new List<int>(), new List<int>() };
            var wgt = new[] { new List<float>(), new List<float>() };
            var vertices = new List<Vector3>();
            foreach (var skin in _animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = skin.sharedMesh;
                if (mesh == null)
                    continue;
                var weights = mesh.boneWeights;
                var skinBones = skin.bones;
                var bindposes = mesh.bindposes;
                mesh.GetVertices(vertices);
                for (var v = 0; v < weights.Length; v++)
                {
                    var w = weights[v];
                    var bone = w.boneIndex0 < skinBones.Length ? skinBones[w.boneIndex0] : null;
                    if (bone == null)
                        continue;
                    var side = bone == _left.Foot || bone.IsChildOf(_left.Foot) ? 0 : bone == _right.Foot || bone.IsChildOf(_right.Foot) ? 1 : -1;
                    if (side < 0)
                        continue;
                    pos[side].Add(vertices[v]);
                    AddInfluence(w.boneIndex0, w.weight0);
                    AddInfluence(w.boneIndex1, w.weight1);
                    AddInfluence(w.boneIndex2, w.weight2);
                    AddInfluence(w.boneIndex3, w.weight3);

                    void AddInfluence(int boneIndex, float weight)
                    {
                        var at = 0;
                        if (weight > 0f && boneIndex < skinBones.Length && skinBones[boneIndex] != null)
                        {
                            // One entry per (bone, bind pose): the same bone in two meshes may have two bind poses.
                            at = -1;
                            for (var b = 0; b < bones.Count; b++)
                            {
                                if (bones[b] == skinBones[boneIndex] && binds[b] == bindposes[boneIndex])
                                {
                                    at = b;
                                    break;
                                }
                            }

                            if (at < 0)
                            {
                                at = bones.Count;
                                bones.Add(skinBones[boneIndex]);
                                binds.Add(bindposes[boneIndex]);
                            }
                        }
                        else
                        {
                            weight = 0f;
                        }

                        idx[side].Add(at);
                        wgt[side].Add(weight);
                    }
                }
            }

            _shoeBones = bones.ToArray();
            _shoeBind = binds.ToArray();
            _shoeSkin = new Matrix4x4[_shoeBones.Length];
            for (var side = 0; side < 2; side++)
            {
                var leg = side == 0 ? _left : _right;
                leg.ShoeCount = pos[side].Count;
                leg.ShoeBindPos = pos[side].ToArray();
                leg.ShoeBoneIdx = idx[side].ToArray();
                leg.ShoeWeight = wgt[side].ToArray();
                leg.ShoeWorld = new Vector3[leg.ShoeCount];
                leg.ShoePrev = new Vector3[leg.ShoeCount];
            }
        }

        // Every frame: skins both shoes to world space by hand. No allocation.
        private void SkinShoes()
        {
            for (var b = 0; b < _shoeBones.Length; b++)
                _shoeSkin[b] = _shoeBones[b].localToWorldMatrix * _shoeBind[b];
            SkinShoe(_left);
            SkinShoe(_right);
        }

        private void SkinShoe(Leg leg)
        {
            for (var i = 0; i < leg.ShoeCount; i++)
            {
                var v = leg.ShoeBindPos[i];
                var p = Vector3.zero;
                var total = 0f;
                for (var j = 0; j < 4; j++)
                {
                    var w = leg.ShoeWeight[4 * i + j];
                    if (w <= 0f)
                        continue;
                    p += w * _shoeSkin[leg.ShoeBoneIdx[4 * i + j]].MultiplyPoint3x4(v);
                    total += w;
                }

                leg.ShoeWorld[i] = total > 0f ? p / total : p;
            }
        }

        // Rest rotation of a bone in the Animator's space, from the avatar skeleton (feet flat on the ground at rest), so the
        // sole's up does not depend on the pose the probe happens to start in.
        private Quaternion RestRotation(Transform bone)
        {
            var skeleton = _animator.avatar != null ? _animator.avatar.humanDescription.skeleton : null;
            var rotation = Quaternion.identity;
            var root = _animator.transform;
            for (var t = bone; t != null && t != root; t = t.parent)
            {
                var local = t.localRotation;
                if (skeleton != null)
                {
                    for (var i = 0; i < skeleton.Length; i++)
                    {
                        if (skeleton[i].name == t.name)
                        {
                            local = skeleton[i].rotation;
                            break;
                        }
                    }
                }

                rotation = local * rotation;
            }

            return rotation;
        }

        /// <summary>Sets the ring size (call before the first frame; clears what was recorded).</summary>
        public void SetCapacity(int capacity)
        {
            _capacity = Mathf.Max(16, capacity);
            if (_frames != null && _frames.Length != _capacity)
            {
                _frames = new ProbeFrame[_capacity];
                Clear();
            }
        }

        // Runs first in LateUpdate (see CamperFootProbePre): the pose after the Animator and Mecanim IK, before CamperIK's floor.
        internal void CapturePreLate()
        {
            if (_left == null)
                return;
            _left.PreLateAnkle = _left.Foot.position;
            _right.PreLateAnkle = _right.Foot.position;
        }

        private void LateUpdate()
        {
            if (!Bind())
                return;
            // CamperIK resolves its sole points in Start; pick them up once they exist.
            if (!_hasFixedSole && _ik != null && _ik.LeftSolePoints != null && _left.Sole[0] != _ik.LeftSolePoints[0])
            {
                for (var i = 0; i < 7; i++)
                {
                    _left.Sole[i] = _ik.LeftSolePoints[i];
                    _right.Sole[i] = _ik.RightSolePoints[i];
                }
            }

            var dt = Time.deltaTime;
            var f = new ProbeFrame
            {
                Frame = Time.frameCount,
                Time = Time.time,
                Dt = dt,
                Root = transform.position,
                Marker = _marker,
            };
            f.RootSpeed = _hasLast && dt > 0f ? Horizontal(f.Root - _lastRoot) / dt : 0f;
            _lastRoot = f.Root;
            _hasLast = true;

            var s0 = _animator.GetCurrentAnimatorStateInfo(0);
            f.State0 = s0.shortNameHash;
            f.StateTime0 = s0.normalizedTime;
            f.InTransition0 = _animator.IsInTransition(0);
            if (f.InTransition0)
            {
                f.Next0 = _animator.GetNextAnimatorStateInfo(0).shortNameHash;
                var t0 = _animator.GetAnimatorTransitionInfo(0);
                f.TransitionTime0 = t0.normalizedTime;
                f.AnyState0 = t0.anyState;
            }

            if (_animator.layerCount > 1)
            {
                var s1 = _animator.GetCurrentAnimatorStateInfo(1);
                f.State1 = s1.shortNameHash;
                f.StateTime1 = s1.normalizedTime;
                f.InTransition1 = _animator.IsInTransition(1);
                if (f.InTransition1)
                {
                    f.Next1 = _animator.GetNextAnimatorStateInfo(1).shortNameHash;
                    f.TransitionTime1 = _animator.GetAnimatorTransitionInfo(1).normalizedTime;
                }
            }

            if (_hasMovement) f.Movement = _animator.GetFloat(_movementHash);
            if (_hasSpeed) f.StepSpeed = _animator.GetFloat(_speedHash);
            if (_hasVertical) f.VerticalSpeed = _animator.GetFloat(_verticalHash);
            if (_hasJump) f.Jump = _animator.GetBool(_jumpHash);
            if (_ik != null)
            {
                f.FeetWeight = _ik.FeetWeight;
                f.HipsOffset = _ik.HipsOffset;
                f.HandWeight = _ik.HandWeight;
                f.LookWeight = _ik.LookWeight;
                var ticks = _ik.IKTicks;
                f.IKTicks = ticks - _lastTicks;
                _lastTicks = ticks;
            }

            f.ScaleUp = _model.localScale[_upAxis] / Mathf.Max(1e-5f, _restScale[_upAxis]);
            f.HipsHeight = _hips != null ? _hips.position.y - f.Root.y : 0f;
            f.Facing = Mathf.DeltaAngle(0f, (_model.localRotation * Quaternion.Inverse(_restModelRotation)).eulerAngles.y);
            ArmsCheck(ref f);

            var physics = gameObject.scene.GetPhysicsScene();
            var forward = HipsForward();
            if (_shoeBones.Length > 0)
                SkinShoes();
            Sample(_left, physics, forward, dt, ref f.Left);
            Sample(_right, physics, forward, dt, ref f.Right);
            if (_ik != null)
            {
                f.Left.Pinned = _ik.LeftPinned;
                f.Right.Pinned = _ik.RightPinned;
                f.Left.Releasing = _ik.LeftReleasing;
                f.Right.Releasing = _ik.RightReleasing;
                f.Left.Clearance = _ik.LeftClearance;
                f.Right.Clearance = _ik.RightClearance;
            }

            if (_record)
            {
                _frames[_head] = f;
                _head = (_head + 1) % _frames.Length;
                _count = Mathf.Min(_count + 1, _frames.Length);
            }

            if (_showPanel && Time.frameCount - _panelFrame >= 10)
                BuildPanel(in f);
        }

        // The hips' forward: right (hip to hip) crossed with up (hips to spine), so it follows somersaults.
        private Vector3 HipsForward()
        {
            var right = _right.Upper.position - _left.Upper.position;
            var up = _spine != null && _hips != null ? _spine.position - _hips.position : _model.up;
            var forward = Vector3.Cross(right, up);
            return forward.sqrMagnitude > 1e-8f ? forward.normalized : _model.forward;
        }

        private void ArmsCheck(ref ProbeFrame f)
        {
            if (_leftArm == null || _rightArm == null || _leftElbow == null || _rightElbow == null)
                return;
            var l = (_leftElbow.position - _leftArm.position).normalized;
            var r = (_rightElbow.position - _rightArm.position).normalized;
            f.ArmsLevel = Mathf.Max(Mathf.Abs(Vector3.Dot(l, Vector3.up)), Mathf.Abs(Vector3.Dot(r, Vector3.up)));
            var side = _model.right;
            f.ArmsSideways = Mathf.Min(Mathf.Abs(Vector3.Dot(l, side)), Mathf.Abs(Vector3.Dot(r, side)));
        }

        private void Sample(Leg leg, PhysicsScene physics, Vector3 forward, float dt, ref FootSample s)
        {
            var hip = leg.Upper.position;
            var knee = leg.Lower.position;
            var ankle = leg.Foot.position;
            s.Ankle = ankle;
            s.GroundY = float.NegativeInfinity;
            s.GroundNormal = Vector3.up;
            s.SoleHeight = float.PositiveInfinity;
            if (leg.ShoeCount > 0)
                SampleShoe(leg, physics, dt, ref s);
            else
                SamplePoints(leg, physics, dt, ref s);

            s.AnkleSpeed = leg.HasPrev && dt > 0f ? Horizontal(ankle - leg.PrevAnkle) / dt : 0f;
            s.AnkleStep = leg.HasPrev ? Vector3.Distance(ankle, leg.PrevAnkle) : 0f;
            s.PreLateShift = Vector3.Distance(ankle, leg.PreLateAnkle);

            var thigh = knee - hip;
            var shin = ankle - knee;
            var hipsDown = _spine != null && _hips != null ? (_hips.position - _spine.position).normalized : -_model.up;
            s.HipAngle = Vector3.Angle(thigh, hipsDown);
            s.KneeAngle = Vector3.Angle(thigh, shin);
            var tip = leg.Toes.TransformPoint(leg.Sole[4]);
            var heel = leg.Foot.TransformPoint(leg.Sole[0]);
            s.AnkleAngle = Vector3.Angle(shin, tip - heel) - 90f;
            var line = ankle - hip;
            var offset = thigh - Vector3.Project(thigh, line);
            var front = Vector3.ProjectOnPlane(forward, line);
            s.KneeForward = front.sqrMagnitude > 1e-8f ? Vector3.Dot(offset, front.normalized) : 0f;
            s.Reach = line.magnitude / Mathf.Max(1e-5f, thigh.magnitude + shin.magnitude);
            s.WorldReach = line.magnitude / Mathf.Max(1e-5f, leg.RestLength);
            var footUp = leg.Foot.rotation * leg.RestUpLocal;
            s.FootNormalAngle = Vector3.Angle(footUp, s.GroundNormal);

            var upper = leg.Upper.localRotation;
            var lower = leg.Lower.localRotation;
            var foot = leg.Foot.localRotation;
            s.MaxJointStep = leg.HasPrev
                ? Mathf.Max(Quaternion.Angle(upper, leg.PrevUpper), Mathf.Max(Quaternion.Angle(lower, leg.PrevLower), Quaternion.Angle(foot, leg.PrevFoot)))
                : 0f;
            leg.PrevUpper = upper;
            leg.PrevLower = lower;
            leg.PrevFoot = foot;
            leg.PrevAnkle = ankle;
            leg.HasPrev = true;

            if (_drawRays)
            {
                Debug.DrawRay(s.Contact, s.GroundNormal * 0.15f, Color.cyan);
                Debug.DrawLine(hip, knee, s.KneeForward < 0f ? Color.red : Color.green);
                Debug.DrawLine(knee, ankle, s.KneeForward < 0f ? Color.red : Color.green);
            }
        }

        // The lowest shoe vertex above the ground under it: find the lowest vertex, take the ground plane there, pick the
        // vertex lowest above that plane and, if it is another one, measure it with its own ray. No allocation.
        private void SampleShoe(Leg leg, PhysicsScene physics, float dt, ref FootSample s)
        {
            var lowest = 0;
            for (var i = 1; i < leg.ShoeCount; i++)
            {
                if (leg.ShoeWorld[i].y < leg.ShoeWorld[lowest].y)
                    lowest = i;
            }

            var best = lowest;
            if (Ground(physics, leg.ShoeWorld[lowest], out var hit))
            {
                var ground = hit;
                var n = hit.normal;
                var bestHeight = float.PositiveInfinity;
                for (var i = 0; i < leg.ShoeCount; i++)
                {
                    var p = leg.ShoeWorld[i];
                    var planeY = hit.point.y - (n.x * (p.x - hit.point.x) + n.z * (p.z - hit.point.z)) / Mathf.Max(0.05f, n.y);
                    var h = p.y - planeY;
                    if (h < bestHeight)
                    {
                        bestHeight = h;
                        best = i;
                    }
                }

                if (best != lowest && Ground(physics, leg.ShoeWorld[best], out var own))
                    ground = own;
                else
                    best = lowest;
                s.SoleHeight = leg.ShoeWorld[best].y - ground.point.y;
                s.GroundY = ground.point.y;
                s.GroundNormal = ground.normal;
            }

            s.Contact = leg.ShoeWorld[best];
            s.ContactPoint = best;
            if (_drawRays)
                Debug.DrawRay(s.Contact + Vector3.up * _rayUp, Vector3.down * (_rayUp + Mathf.Max(0f, float.IsInfinity(s.SoleHeight) ? _rayDown : s.SoleHeight)), s.SoleHeight < 0f ? Color.red : Color.gray);
            // Speed of the contact point: the previous frame's position of the same shoe vertex.
            s.ContactSpeed = leg.HasPrev && dt > 0f ? Horizontal(s.Contact - leg.ShoePrev[best]) / dt : 0f;
            System.Array.Copy(leg.ShoeWorld, leg.ShoePrev, leg.ShoeCount);
        }

        private bool Ground(PhysicsScene physics, Vector3 p, out RaycastHit hit) =>
            physics.Raycast(p + Vector3.up * _rayUp, Vector3.down, out hit, _rayUp + _rayDown, _groundMask, QueryTriggerInteraction.Ignore);

        // Fallback without a skinned shoe: the 7 sole points (fixed mesh points or CamperIK's, else feetBottomHeight).
        private void SamplePoints(Leg leg, PhysicsScene physics, float dt, ref FootSample s)
        {
            var bestRank = float.PositiveInfinity;
            for (var i = 0; i < 7; i++)
            {
                var p = i < 3 ? leg.Foot.TransformPoint(leg.Sole[i]) : leg.Toes.TransformPoint(leg.Sole[i]);
                var origin = p + Vector3.up * _rayUp;
                var hasGround = physics.Raycast(origin, Vector3.down, out var hit, _rayUp + _rayDown, _groundMask, QueryTriggerInteraction.Ignore);
                var height = hasGround ? p.y - hit.point.y : float.PositiveInfinity;
                if (_drawRays)
                    Debug.DrawRay(origin, Vector3.down * (hasGround ? _rayUp + Mathf.Max(0f, height) : _rayUp + _rayDown), height < 0f ? Color.red : Color.gray);
                // Lowest by height above its own ground; off any ground, by world height.
                var rank = hasGround ? height : 1000f + p.y;
                if (rank < bestRank)
                {
                    bestRank = rank;
                    s.Contact = p;
                    s.ContactPoint = i;
                    s.SoleHeight = height;
                    s.GroundY = hasGround ? hit.point.y : float.NegativeInfinity;
                    s.GroundNormal = hasGround ? hit.normal : Vector3.up;
                }
            }

            // Speed of the contact point: the previous frame's position of the same sole point.
            s.ContactSpeed = leg.HasPrev && dt > 0f ? Horizontal(s.Contact - leg.Prev[s.ContactPoint]) / dt : 0f;
            for (var i = 0; i < 7; i++)
                leg.Prev[i] = i < 3 ? leg.Foot.TransformPoint(leg.Sole[i]) : leg.Toes.TransformPoint(leg.Sole[i]);
        }

        private static float Horizontal(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

        // ---------------------------------------------------------------- panel (debug only; rebuilt every 10 frames)

        private void BuildPanel(in ProbeFrame f)
        {
            _panelFrame = Time.frameCount;
            _panel.Clear();
            _panel.Append("Cuerpo: ").Append(AnimatorStateNames.Name(f.State0));
            if (f.InTransition0)
                _panel.Append(" -> ").Append(AnimatorStateNames.Name(f.Next0)).Append(' ').Append(f.TransitionTime0.ToString("0.00", CultureInfo.InvariantCulture));
            _panel.Append("\nBrazos: ").Append(AnimatorStateNames.Name(f.State1));
            if (f.InTransition1)
                _panel.Append(" -> ").Append(AnimatorStateNames.Name(f.Next1));
            _panel.Append("\nIK pies ").Append(f.FeetWeight.ToString("0.00", CultureInfo.InvariantCulture))
                .Append("  manos ").Append(f.HandWeight.ToString("0.00", CultureInfo.InvariantCulture))
                .Append("  mirada ").Append(f.LookWeight.ToString("0.00", CultureInfo.InvariantCulture))
                .Append("\nPie I h ").Append((f.Left.SoleHeight * 100f).ToString("0.0", CultureInfo.InvariantCulture)).Append(" cm  v ")
                .Append(f.Left.ContactSpeed.ToString("0.00", CultureInfo.InvariantCulture)).Append(f.Left.Pinned ? "  PIN" : string.Empty)
                .Append("\nPie D h ").Append((f.Right.SoleHeight * 100f).ToString("0.0", CultureInfo.InvariantCulture)).Append(" cm  v ")
                .Append(f.Right.ContactSpeed.ToString("0.00", CultureInfo.InvariantCulture)).Append(f.Right.Pinned ? "  PIN" : string.Empty);
            _panelText = _panel.ToString();
        }

        private void OnGUI()
        {
            if (_showPanel && _panelText.Length > 0)
                GUI.Label(new Rect(10, 10, 420, 120), _panelText);
        }

        // ---------------------------------------------------------------- CSV

        public static string CsvHeader()
        {
            var sb = new StringBuilder();
            sb.Append("run,frame,time,dt,marker,root_x,root_y,root_z,root_speed,state0,next0,trans0,any0,state_t0,trans_t0,state1,next1,trans1,state_t1,trans_t1,");
            sb.Append("movement,paso_velocidad,vertical_speed,is_jump,feet_w,hips_offset,hand_w,look_w,scale_up,facing,arms_level,arms_sideways,ik_ms");
            foreach (var side in new[] { "l", "r" })
            {
                sb.Append(',').Append(side).Append("_ankle_x,").Append(side).Append("_ankle_y,").Append(side).Append("_ankle_z,")
                    .Append(side).Append("_sole_h,").Append(side).Append("_contact_pt,").Append(side).Append("_contact_speed,")
                    .Append(side).Append("_ankle_speed,").Append(side).Append("_ankle_step,").Append(side).Append("_late_shift,")
                    .Append(side).Append("_hip_deg,").Append(side).Append("_knee_deg,").Append(side).Append("_ankle_deg,")
                    .Append(side).Append("_knee_fwd,").Append(side).Append("_reach,").Append(side).Append("_world_reach,")
                    .Append(side).Append("_foot_normal_deg,").Append(side).Append("_joint_step_deg,").Append(side).Append("_pinned,")
                    .Append(side).Append("_clearance");
            }

            return sb.ToString();
        }

        /// <summary>Appends the recorded frames to a CSV file (allocates: call outside gameplay frames).</summary>
        public void WriteCsv(TextWriter writer, string run, int maxFrames = int.MaxValue)
        {
            var c = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(1024);
            var tickMs = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            var count = Mathf.Min(_count, maxFrames);
            for (var i = 0; i < count; i++)
            {
                var f = Get(i);
                sb.Clear();
                sb.Append(run).Append(',').Append(f.Frame).Append(',').Append(f.Time.ToString("0.0000", c)).Append(',').Append(f.Dt.ToString("0.0000", c)).Append(',').Append(f.Marker)
                    .Append(',').Append(f.Root.x.ToString("0.0000", c)).Append(',').Append(f.Root.y.ToString("0.0000", c)).Append(',').Append(f.Root.z.ToString("0.0000", c))
                    .Append(',').Append(f.RootSpeed.ToString("0.000", c))
                    .Append(',').Append(AnimatorStateNames.Name(f.State0)).Append(',').Append(f.InTransition0 ? AnimatorStateNames.Name(f.Next0) : string.Empty)
                    .Append(',').Append(f.InTransition0 ? 1 : 0).Append(',').Append(f.AnyState0 ? 1 : 0)
                    .Append(',').Append(f.StateTime0.ToString("0.000", c)).Append(',').Append(f.TransitionTime0.ToString("0.000", c))
                    .Append(',').Append(AnimatorStateNames.Name(f.State1)).Append(',').Append(f.InTransition1 ? AnimatorStateNames.Name(f.Next1) : string.Empty)
                    .Append(',').Append(f.InTransition1 ? 1 : 0)
                    .Append(',').Append(f.StateTime1.ToString("0.000", c)).Append(',').Append(f.TransitionTime1.ToString("0.000", c))
                    .Append(',').Append(f.Movement.ToString("0.000", c)).Append(',').Append(f.StepSpeed.ToString("0.000", c)).Append(',').Append(f.VerticalSpeed.ToString("0.000", c))
                    .Append(',').Append(f.Jump ? 1 : 0).Append(',').Append(f.FeetWeight.ToString("0.000", c)).Append(',').Append(f.HipsOffset.ToString("0.0000", c))
                    .Append(',').Append(f.HandWeight.ToString("0.000", c)).Append(',').Append(f.LookWeight.ToString("0.000", c))
                    .Append(',').Append(f.ScaleUp.ToString("0.000", c)).Append(',').Append(f.Facing.ToString("0.0", c))
                    .Append(',').Append(f.ArmsLevel.ToString("0.000", c)).Append(',').Append(f.ArmsSideways.ToString("0.000", c))
                    .Append(',').Append((f.IKTicks * tickMs).ToString("0.0000", c));
                AppendFoot(sb, in f.Left, c);
                AppendFoot(sb, in f.Right, c);
                writer.WriteLine(sb.ToString());
            }
        }

        private static void AppendFoot(StringBuilder sb, in FootSample s, CultureInfo c)
        {
            sb.Append(',').Append(s.Ankle.x.ToString("0.0000", c)).Append(',').Append(s.Ankle.y.ToString("0.0000", c)).Append(',').Append(s.Ankle.z.ToString("0.0000", c))
                .Append(',').Append(float.IsInfinity(s.SoleHeight) ? "" : s.SoleHeight.ToString("0.0000", c)).Append(',').Append(s.ContactPoint)
                .Append(',').Append(s.ContactSpeed.ToString("0.000", c)).Append(',').Append(s.AnkleSpeed.ToString("0.000", c)).Append(',').Append(s.AnkleStep.ToString("0.0000", c))
                .Append(',').Append(s.PreLateShift.ToString("0.0000", c))
                .Append(',').Append(s.HipAngle.ToString("0.0", c)).Append(',').Append(s.KneeAngle.ToString("0.0", c)).Append(',').Append(s.AnkleAngle.ToString("0.0", c))
                .Append(',').Append(s.KneeForward.ToString("0.0000", c)).Append(',').Append(s.Reach.ToString("0.0000", c)).Append(',').Append(s.WorldReach.ToString("0.0000", c))
                .Append(',').Append(s.FootNormalAngle.ToString("0.0", c)).Append(',').Append(s.MaxJointStep.ToString("0.0", c))
                .Append(',').Append(s.Pinned ? 1 : 0).Append(',').Append(s.Clearance.ToString("0.0000", c));
        }
    }
}
