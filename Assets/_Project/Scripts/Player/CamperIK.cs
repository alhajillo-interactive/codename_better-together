using BetterTogether.Gaze;
using BetterTogether.Interaction;
using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// Presentation-only IK for the camper's humanoid (player and bot), on top of the cartoon clips:
    /// - Feet (base layer): each foot is raised or lowered onto the ground under it (Environment layer) and tilted to its
    ///   slope; the hips drop to let the lower foot reach. Off while airborne.
    /// - Ground floor (after the Animator, in LateUpdate): neither the heel nor the ball nor the toe tip of a foot may end
    ///   below the ground under it. The toes ride up slopes by tilting the foot about the heel, then the whole foot is lifted
    ///   if still needed (two-bone leg IK). Lift only: feet are never pushed down. Also catches the dip of crossfades
    ///   (Mecanim slerps the legs while it lerps the body, so a leg is briefly shorter mid-blend).
    /// - Foot pinning: during a base-layer crossfade on the ground, a foot whose sole is on the ground keeps its contact point
    ///   still in the world and lets go within a tenth of a second when it lifts or the blend ends, so blends at run speed do
    ///   not skate. Off while airborne, ragdolled and during the stumble and get-up flips.
    /// - Hands (upper-body layer, then LateUpdate): on the sides of what is really carried. An item is gripped on the faces of
    ///   its own hold box (Carryable.HoldCenter / HoldHalfExtents, turned with the item), a gnome around its waist; the wrists are
    ///   placed so the palms lie on those faces, and after the Animator the hands are turned palm-in with the fingers along the
    ///   load (the clips curl the fingers). The hands follow the item every frame, so they grab it from the first frame it moves.
    /// - Look (upper-body layer): head and chest turn toward where the camera points while aiming (CamperGaze).
    /// Reads only replicated state through the components that own it, so every peer computes the same thing; nothing is
    /// networked here. Late joiners, master changes and players leaving need nothing: it all follows the current state.
    /// Needs the IK pass on the Animator layers (CampistaFinalAnimationBuilder sets it).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CamperIK : MonoBehaviour
    {
        [Tooltip("Humanoid Animator of the visual model. Empty = the first humanoid Animator in the children.")]
        [SerializeField] private Animator _animator;

        [Header("Feet")]
        [Tooltip("Layers the feet stand on. Empty = Environment.")]
        [SerializeField] private LayerMask _groundMask;

        [Tooltip("Foot IK and the after-Animator ground floor / pinning. Off: the legs play the clips as authored (their feet are already grounded); arms and look IK keep working.")]
        [SerializeField] private bool _legIK;
        [Tooltip("How far above the character's base the ground probe starts (m): the highest step a foot is raised onto.")]
        [SerializeField, Min(0f)] private float _probeUp = 0.45f;
        [Tooltip("How far below the character's base a foot can reach (m).")]
        [SerializeField, Min(0f)] private float _probeDown = 0.5f;
        [Tooltip("Most the hips may drop to let the lower foot reach the ground (m).")]
        [SerializeField, Min(0f)] private float _maxHipsDrop = 0.35f;
        [Tooltip("Speed (1/s) at which foot and hip offsets follow the ground.")]
        [SerializeField, Min(0.1f)] private float _followSpeed = 14f;
        [Tooltip("Speed (1/s) at which the foot IK fades in on landing and out on take-off.")]
        [SerializeField, Min(0.1f)] private float _feetFadeSpeed = 8f;
        [Tooltip("How much the feet tilt to the slope (0 = flat, 1 = fully aligned).")]
        [SerializeField, Range(0f, 1f)] private float _slopeTilt = 0.7f;

        [Header("Sink to the ground (leg IK off)")]
        [Tooltip("With the leg IK off, lower the whole model so its lowest sole point touches the ground (never raises it). The CharacterController's skin and the clips' bounce left him walking a few centimetres above the floor.")]
        [SerializeField] private bool _sinkToGround = true;
        [Tooltip("Most the model may be lowered (m).")]
        [SerializeField, Min(0f)] private float _maxSink = 0.07f;
        [Tooltip("Speed (1/s) at which the sink follows the feet; high enough to keep each planted step on the floor.")]
        [SerializeField, Min(0.1f)] private float _sinkSpeed = 18f;

        [Header("Ground floor and pinning")]
        [Tooltip("Keep every sole point of each foot (heel, heel edges, ball, toe tip, toe cap, inner toe) from ending below the ground (lift only).")]
        [SerializeField] private bool _groundFloor = true;
        [Tooltip("Most the toes may tilt up about the heel to ride a slope (degrees); the rest is a lift of the whole foot.")]
        [SerializeField, Range(0f, 80f)] private float _maxToeTilt = 50f;
        [Tooltip("Left foot's sole points, measured on the CampistaFinal mesh (bone units): heel, inner heel edge and outer side in the foot bone's frame, then ball, toe tip, toe cap and the inner edge of the toes in the toes bone's frame. Empty = estimate them from the avatar's rest pose.")]
        [SerializeField] private Vector3[] _leftSole =
        {
            new Vector3(-0.0009f, -0.0109f, -0.0753f), new Vector3(0.0247f, -0.0063f, -0.0636f), new Vector3(0.0969f, 0.0393f, -0.0701f),
            new Vector3(-0.0337f, -0.0476f, -0.0023f), new Vector3(-0.01f, 0.0592f, 0.0026f), new Vector3(-0.0081f, 0.0672f, 0.0263f),
            new Vector3(0.0139f, 0.0488f, -0.01f),
        };
        [Tooltip("Right foot's sole points (see the left foot).")]
        [SerializeField] private Vector3[] _rightSole =
        {
            new Vector3(-0.0004f, -0.0116f, -0.0758f), new Vector3(-0.0244f, -0.0066f, -0.0636f), new Vector3(-0.0969f, 0.0393f, -0.0701f),
            new Vector3(0.0349f, -0.0465f, -0.0008f), new Vector3(0.0098f, 0.0601f, 0.003f), new Vector3(0.0109f, 0.0635f, 0.0147f),
            new Vector3(-0.0139f, 0.0488f, -0.01f),
        };
        [Tooltip("Pin a planted foot in place during base-layer crossfades (stops skating in blends at speed).")]
        [SerializeField] private bool _pinDuringBlends = true;
        [Tooltip("A foot counts as planted while its lowest sole point is at most this high above the ground (m).")]
        [SerializeField, Min(0f)] private float _pinHeight = 0.03f;
        [Tooltip("Fastest a pinned foot may slide along the ground while it stays planted (m/s): it follows an animation that drags it at most this fast. 0.6 = 1 cm per frame at 60 fps.")]
        [SerializeField, Min(0f)] private float _pinSlideSpeed = 0.6f;
        [Tooltip("Fastest a pinned foot may turn its heading while it stays planted (degrees/s): the toes do not sweep around a planted heel.")]
        [SerializeField, Min(0f)] private float _pinTurnSpeed = 120f;
        [Tooltip("Seconds a pinned foot takes to rejoin its animated place once it lifts.")]
        [SerializeField, Min(0.01f)] private float _pinRelease = 0.1f;
        [Tooltip("A pin lets go when the animated foot has drifted this far from it (m): the body has moved on (it still slides at most the planted speed until the foot lifts).")]
        [SerializeField, Min(0.01f)] private float _pinMaxSlip = 0.3f;
        [Tooltip("A pinned foot keeps holding the same sole point until it is this much higher (m) above the ground than the lowest one, then the hold rolls over to that one.")]
        [SerializeField, Min(0f)] private float _pinRoll = 0.01f;
        [Tooltip("A held foot farther from the hip than this fraction of the leg's length rolls up about its held point (heel or toe off) to stay within reach.")]
        [SerializeField, Range(0.8f, 1f)] private float _toeOffReach = 0.97f;
        [Tooltip("Most a held foot rolls up to stay within reach (degrees).")]
        [SerializeField, Range(0f, 90f)] private float _maxToeOff = 60f;
        [Tooltip("A swinging foot (animated clear of the character's ground, moving faster than _swingSpeed) that the floor would scrape along a slope is kept this far above it (m).")]
        [SerializeField, Min(0f)] private float _swingClearance = 0.025f;
        [Tooltip("Horizontal speed (m/s) above which an unpinned foot counts as swinging.")]
        [SerializeField, Min(0.01f)] private float _swingSpeed = 1f;
        [Tooltip("Seconds for the swing clearance to come in or go away.")]
        [SerializeField, Min(0.01f)] private float _swingBlend = 0.08f;

        [Header("Hands on the load")]
        [Tooltip("Gnome carried: height of the grip (its waist) above the carry anchor (m).")]
        [SerializeField] private float _gripHeight = 0.12f;
        [Tooltip("Gnome carried: half the distance between the two hands around its waist (m).")]
        [SerializeField, Min(0f)] private float _gripHalfWidth = 0.17f;
        [Tooltip("Item carried: the hands hold its side faces this far below the middle of its height (fraction of its half height).")]
        [SerializeField, Range(0f, 1f)] private float _gripLow = 0.25f;
        [Tooltip("Most the hands may open around a wide item (m, half the span): a wider one is held at this span, in its faces.")]
        [SerializeField, Min(0.05f)] private float _maxGripHalfWidth = 0.42f;
        [Tooltip("Thickness of the palm (m): the wrist stays this far out of the face it holds.")]
        [SerializeField, Min(0f)] private float _palmThickness = 0.025f;
        [Tooltip("Degrees the fingers point down from the camper's forward while holding (0 = straight ahead along the load).")]
        [SerializeField, Range(-60f, 80f)] private float _fingerPitch = 25f;
        [Tooltip("Fingertips stay this far (m) out of the face they hold (their own thickness).")]
        [SerializeField, Min(0f)] private float _fingerSkin = 0.008f;
        [Tooltip("Most a finger closes onto the face it holds, and how far it wraps round the load's edge (degrees at the knuckle).")]
        [SerializeField, Range(0f, 90f)] private float _fingerClose = 45f;
        [Tooltip("Gnome carried: a fingertip further ahead than this (m, along the fingers, from the contact) is past his waist and may wrap round it. An item uses its own depth.")]
        [SerializeField, Min(0f)] private float _fingerWrap = 0.09f;
        [Tooltip("Seconds after the pick-up before the hands go to the load (0 = they grab it from the first frame).")]
        [SerializeField, Min(0f)] private float _gripDelay = 0.05f;
        [Tooltip("Seconds the hands take to reach the load or let go.")]
        [SerializeField, Min(0.01f)] private float _gripBlend = 0.12f;
        [Tooltip("Item carried: the hands hold its sides this far behind the middle of its depth (fraction of its half depth), nearer the body, so short arms stay bent.")]
        [SerializeField, Range(0f, 0.9f)] private float _gripBack = 0.4f;
        [Tooltip("Item carried: the grip is never lower than this far below the shoulders (m), so the arms stay bent; the palms then go higher on the item's real side.")]
        [SerializeField, Min(0.05f)] private float _maxShoulderDrop = 0.27f;
        [Tooltip("Elbow hint: how far out to the side (m) and down (m) of the shoulder-wrist middle the elbows bend.")]
        [SerializeField] private Vector2 _elbowOut = new Vector2(0.22f, 0.12f);
        [Tooltip("Seconds over which the shoulders' rest position is averaged: CarryBob is their offset from that rest (the carry's sag and heave).")]
        [SerializeField, Min(0.05f)] private float _shoulderRestTime = 1.5f;
        [Tooltip("Strength of the hand IK while gripping (1 = exactly on the load).")]
        [SerializeField, Range(0f, 1f)] private float _gripWeight = 1f;

        [Header("Look at the aim")]
        [Tooltip("Overall look weight while aiming the camera.")]
        [SerializeField, Range(0f, 1f)] private float _lookWeight = 0.9f;
        [Tooltip("How much of the turn the chest takes (the arms holding the camera follow it).")]
        [SerializeField, Range(0f, 1f)] private float _lookBody = 0.45f;
        [Tooltip("How much of the turn the head takes.")]
        [SerializeField, Range(0f, 1f)] private float _lookHead = 0.9f;
        [Tooltip("Seconds the look takes to blend in or out.")]
        [SerializeField, Min(0.01f)] private float _lookBlend = 0.2f;

        private static readonly int JumpParameter = Animator.StringToHash("IsJump");
        private static readonly int TripState = Animator.StringToHash("Tropezon");
        private static readonly int GetUpBackState = Animator.StringToHash("LevantarseEspalda");
        private static readonly int GetUpFrontState = Animator.StringToHash("LevantarseBarriga");

        // Sole points: heel, inner heel edge and outer side ride the foot bone; ball, toe tip, toe cap and inner toe edge the toes bone.
        private const int SolePoints = 7, FootFramePoints = 3, HeelPoint = 0, TipPoint = 4;

        // One leg: bones, its sole points and the pin.
        private sealed class Leg
        {
            public Transform Upper, Lower, Foot, Toes;
            public float Length;                                  // hip to ankle, fully stretched (m, world)
            public readonly Vector3[] Sole = new Vector3[SolePoints];   // in the bones' frames
            public readonly Vector3[] Points = new Vector3[SolePoints]; // this frame: offsets from the ankle (world)
            public readonly Vector3[] Prev = new Vector3[SolePoints];   // last frame's shown points (world)
            public bool Pinned;                                   // the shown contact point is held (it may lag the animated one)
            public bool Releasing;                                // lifted or slipped: rejoining the animated foot
            public int PinPoint;
            public Vector3 Pin;                                   // world position (XZ) of the shown contact point
            public float ReleaseSpeed, ReleaseTurn;
            public float PinYaw, PrevYaw;                         // heading of the shown foot (degrees about the vertical)
            public bool WasPlanted;
            public float Clearance;
        }

        private PlayerMovement _movement;
        private GnomeCarrier _carrier;
        private PlayerInteractor _interactor;
        private CamperGaze _gaze;
        private CamperRagdoll _ragdoll;
        private AnimatorIKRelay _relay;
        private bool _hasJump;

        private float _feetWeight, _leftOffset, _rightOffset, _hipsOffset;
        private Vector3 _leftNormal = Vector3.up, _rightNormal = Vector3.up;
        private float _gripTime, _handWeight, _look;
        // Hands: bones and, in the hand bone's own frame, the finger direction and the palm's normal (pose independent).
        private Transform _leftHand, _rightHand;
        private Vector3 _leftFinger, _leftPalm, _rightFinger, _rightPalm;
        // This frame's grip (set in the IK pass, applied to the hand bones after the Animator): direction from the left hand
        // into the load (the right hand's is its opposite) and the fingers' direction.
        private bool _gripping;
        private Vector3 _gripAcross, _gripFingers;
        private Transform _leftShoulder, _rightShoulder, _leftElbow, _rightElbow;
        // Per hand, the four fingers' root bones and tips (the thumb rides on top and is left as animated).
        private Transform[] _leftFingers, _rightFingers, _leftTips, _rightTips;
        private Vector3 _shoulderRest;
        private bool _hasShoulderRest;

        /// <summary>The shoulders' offset (world) from where they rest on average: the carried load follows it, so it sags and heaves with the arms.</summary>
        public Vector3 CarryBob { get; private set; }
        // The carried item's outline seen from the front (convex hull of its mesh vertices in the (right, up) plane of its hold
        // pose, item-local and relative to its hold centre), so the palms go on its real sides (a tyre's rim, not its box).
        private Carryable _profileItem;
        private Vector2[] _profile = new Vector2[0];
        private int _profileCount;
        private readonly List<Vector3> _vertexBuffer = new List<Vector3>(256);
        private readonly List<Vector2> _pointBuffer = new List<Vector2>(512);
        private float _frameDelta;
        private Leg _left, _right;

        // Editor tools that drive the Animator by hand (the transition probe) set this by reflection; < 0 = Time.deltaTime.
        private float _debugDeltaTime = -1f;

        private float DeltaTime => _debugDeltaTime >= 0f ? _debugDeltaTime : Time.deltaTime;

        // ---------------------------------------------------------------- diagnostics (read only; see Diagnostics/CamperFootProbe)
        // Cumulative CPU time of this component's own IK code (OnAnimatorIK passes + LateUpdate); Unity's internal IK solve is not included.
        private long _ikTicks;

        /// <summary>Diagnostics: Animator the IK drives (null until Start finds it).</summary>
        public Animator IKAnimator => _animator;
        /// <summary>Diagnostics: master weight of the Mecanim foot IK this frame (both feet share it).</summary>
        public float FeetWeight => _feetWeight;
        /// <summary>Diagnostics: smoothed hip drop applied through bodyPosition (m, before the feet weight).</summary>
        public float HipsOffset => _hipsOffset;
        /// <summary>Diagnostics: smoothed ground offset under the left / right animated foot (m, relative to the root).</summary>
        public float LeftGroundOffset => _leftOffset;
        public float RightGroundOffset => _rightOffset;
        /// <summary>Diagnostics: weight of the hand IK (grip) and of the look-at.</summary>
        public float HandWeight => _handWeight;
        public float LookWeight => _look;
        /// <summary>Diagnostics: leg length hip to ankle (m, world, measured at Start), 0 before Start.</summary>
        public float LeftLegLength => _left != null ? _left.Length : 0f;
        public float RightLegLength => _right != null ? _right.Length : 0f;
        /// <summary>Diagnostics: pin state of each foot after the last LateUpdate.</summary>
        public bool LeftPinned => _left != null && _left.Pinned;
        public bool RightPinned => _right != null && _right.Pinned;
        public bool LeftReleasing => _left != null && _left.Releasing;
        public bool RightReleasing => _right != null && _right.Releasing;
        /// <summary>Diagnostics: swing clearance currently added under each foot (m).</summary>
        public float LeftClearance => _left != null ? _left.Clearance : 0f;
        public float RightClearance => _right != null ? _right.Clearance : 0f;
        /// <summary>Diagnostics: sole points in use (the first <see cref="SoleFootFramePoints"/> in the foot bone's frame, the rest in the toes bone's frame). Null before Start.</summary>
        public IReadOnlyList<Vector3> LeftSolePoints => _left != null ? _left.Sole : null;
        public IReadOnlyList<Vector3> RightSolePoints => _right != null ? _right.Sole : null;
        public static int SoleFootFramePoints => FootFramePoints;
        /// <summary>Diagnostics: cumulative Stopwatch ticks spent in this component's IK code since it started.</summary>
        public long IKTicks => _ikTicks;

        private void Awake()
        {
            _movement = GetComponent<PlayerMovement>();
            _carrier = GetComponent<GnomeCarrier>();
            _interactor = GetComponent<PlayerInteractor>();
            _gaze = GetComponent<CamperGaze>();
            _ragdoll = GetComponent<CamperRagdoll>();
            if (_groundMask.value == 0)
                _groundMask = LayerMask.GetMask("Environment");
        }

        private void Start()
        {
            if (_animator == null && _movement != null)
                _animator = _movement.VisualAnimator;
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
                return;

            _relay = _animator.GetComponent<AnimatorIKRelay>();
            if (_relay == null)
                _relay = _animator.gameObject.AddComponent<AnimatorIKRelay>();
            _relay.OnIK = OnIK;
            foreach (var parameter in _animator.parameters)
            {
                if (parameter.nameHash == JumpParameter)
                    _hasJump = true;
            }

            _left = MakeLeg(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, _animator.leftFeetBottomHeight);
            _right = MakeLeg(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes, _animator.rightFeetBottomHeight);
            SetSole(_left, _leftSole);
            SetSole(_right, _rightSole);
            _leftHand = HandFrame(true, out _leftFinger, out _leftPalm);
            _rightHand = HandFrame(false, out _rightFinger, out _rightPalm);
            _leftShoulder = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _rightShoulder = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _leftElbow = _animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _rightElbow = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Fingers(true, out _leftFingers, out _leftTips);
            Fingers(false, out _rightFingers, out _rightTips);
        }

        private void Fingers(bool left, out Transform[] roots, out Transform[] tips)
        {
            var first = left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal;
            roots = new Transform[4];
            tips = new Transform[4];
            for (var i = 0; i < 4; i++)
            {
                roots[i] = _animator.GetBoneTransform(first + 3 * i);
                var distal = _animator.GetBoneTransform(first + 3 * i + 2);
                tips[i] = distal != null && distal.childCount > 0 ? distal.GetChild(0) : distal;
            }
        }

        // The hand's finger direction (wrist to the middle finger) and palm normal (from the index-to-little span), in the hand
        // bone's frame. Both come from the finger roots, which never move against the hand, so any pose gives the same frame.
        private Transform HandFrame(bool left, out Vector3 finger, out Vector3 palm)
        {
            finger = palm = Vector3.zero;
            var hand = _animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var middle = _animator.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            var index = _animator.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            var little = _animator.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
            if (hand == null || middle == null || index == null || little == null)
                return null;
            var along = hand.InverseTransformDirection(middle.position - hand.position).normalized;
            var span = hand.InverseTransformDirection(index.position - little.position);
            // T-pose check: left fingers along -X with the index ahead (+Z) give cross = up, and the palm faces down.
            var normal = Vector3.Cross(along, span).normalized * (left ? -1f : 1f);
            if (along.sqrMagnitude < 0.5f || normal.sqrMagnitude < 0.5f)
                return null;
            finger = along;
            palm = normal;
            return hand;
        }

        // Fallback sole points (used when the serialized ones are zero), from the avatar's rest pose (feet flat): under the
        // ankle, under the ball and under the toe tip, all on the sole plane (the ankle's height above the sole is the avatar's
        // feet bottom height). Stored in the bones' own frames so they follow every animated pose. Runs once.
        private Leg MakeLeg(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones foot, HumanBodyBones toes, float bottom)
        {
            var leg = new Leg
            {
                Upper = _animator.GetBoneTransform(upper),
                Lower = _animator.GetBoneTransform(lower),
                Foot = _animator.GetBoneTransform(foot),
                Toes = _animator.GetBoneTransform(toes),
            };
            if (leg.Upper == null || leg.Lower == null || leg.Foot == null || leg.Toes == null)
                return null;
            leg.Length = Vector3.Distance(leg.Upper.position, leg.Lower.position) + Vector3.Distance(leg.Lower.position, leg.Foot.position);

            var tip = leg.Toes.childCount > 0 ? leg.Toes.GetChild(0) : null;
            var skeleton = _animator.avatar != null ? _animator.avatar.humanDescription.skeleton : null;
            RestPose(skeleton, leg.Foot, out var footPos, out var footRot);
            RestPose(skeleton, leg.Toes, out var toesPos, out var toesRot);
            var tipPos = toesPos;
            if (tip != null)
                RestPose(skeleton, tip, out tipPos, out _);
            else
                tipPos = toesPos + (toesPos - footPos) * 0.35f;

            var soleY = footPos.y - bottom;
            leg.Sole[0] = leg.Sole[1] = leg.Sole[2] = Quaternion.Inverse(footRot) * (new Vector3(footPos.x, soleY, footPos.z) - footPos);
            leg.Sole[3] = Quaternion.Inverse(toesRot) * (new Vector3(toesPos.x, soleY, toesPos.z) - toesPos);
            leg.Sole[4] = leg.Sole[5] = leg.Sole[6] = Quaternion.Inverse(toesRot) * (new Vector3(tipPos.x, soleY, tipPos.z) - toesPos);
            return leg;
        }

        private static void SetSole(Leg leg, Vector3[] sole)
        {
            if (leg == null || sole == null || sole.Length != SolePoints)
                return;
            for (var i = 0; i < SolePoints; i++)
                leg.Sole[i] = sole[i];
        }

        // Rest position and rotation of a bone in the Animator's (unscaled) space, from the avatar skeleton; bones the skeleton
        // does not list keep their current local transform.
        private void RestPose(SkeletonBone[] skeleton, Transform bone, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            var root = _animator.transform;
            for (var t = bone; t != null && t != root; t = t.parent)
            {
                var localPosition = t.localPosition;
                var localRotation = t.localRotation;
                if (skeleton != null)
                {
                    for (var i = 0; i < skeleton.Length; i++)
                    {
                        if (skeleton[i].name == t.name)
                        {
                            localPosition = skeleton[i].position;
                            localRotation = skeleton[i].rotation;
                            break;
                        }
                    }
                }

                position = localPosition + localRotation * position;
                rotation = localRotation * rotation;
            }
        }

        private void OnDestroy()
        {
            if (_relay != null)
                _relay.OnIK = null;
        }

        private void OnIK(int layer)
        {
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                OnIKTimed(layer);
            }
            finally
            {
                _ikTicks += System.Diagnostics.Stopwatch.GetTimestamp() - started;
            }
        }

        private void OnIKTimed(int layer)
        {
            if (!isActiveAndEnabled || (_ragdoll != null && _ragdoll.IsDown))
                return;

            // The base layer's pass comes first each frame; the upper-body pass reuses its step so blends advance once.
            if (layer == 0)
            {
                _frameDelta = DeltaTime;
                if (_legIK)
                    Feet(_frameDelta);
            }
            else
            {
                UpperBody(_frameDelta);
            }
        }

        // ---------------------------------------------------------------- feet

        private void Feet(float dt)
        {
            var airborne = _hasJump && _animator.GetBool(JumpParameter);
            // Off in the air and in the stumble / get-up flips: a goal on a straight, upturned leg lets the solver flip the knee.
            var flipping = IsFlip(_animator.GetCurrentAnimatorStateInfo(0).shortNameHash) || IsFlip(_animator.GetNextAnimatorStateInfo(0).shortNameHash);
            _feetWeight = Mathf.MoveTowards(_feetWeight, airborne || flipping ? 0f : 1f, _feetFadeSpeed * dt);
            var follow = 1f - Mathf.Exp(-_followSpeed * dt);
            var baseY = transform.position.y;

            Probe(AvatarIKGoal.LeftFoot, baseY, ref _leftOffset, ref _leftNormal, follow);
            Probe(AvatarIKGoal.RightFoot, baseY, ref _rightOffset, ref _rightNormal, follow);

            // The hips go down as far as the lower foot needs (never up: the clip's own height is the standing height).
            var drop = Mathf.Clamp(Mathf.Min(_leftOffset, _rightOffset, 0f), -_maxHipsDrop, 0f);
            _hipsOffset = Mathf.Lerp(_hipsOffset, drop, follow);
            if (_feetWeight <= 0.001f)
                return;

            _animator.bodyPosition += Vector3.up * (_hipsOffset * _feetWeight);
            Place(AvatarIKGoal.LeftFoot, _leftOffset, _leftNormal);
            Place(AvatarIKGoal.RightFoot, _rightOffset, _rightNormal);
        }

        // Ground height under the animated foot, relative to the character's base (the ground under its center).
        private void Probe(AvatarIKGoal goal, float baseY, ref float offset, ref Vector3 normal, float follow)
        {
            var foot = _animator.GetIKPosition(goal);
            var origin = new Vector3(foot.x, baseY + _probeUp, foot.z);
            var target = 0f;
            var targetNormal = Vector3.up;
            if (gameObject.scene.GetPhysicsScene().Raycast(origin, Vector3.down, out var hit, _probeUp + _probeDown, _groundMask, QueryTriggerInteraction.Ignore))
            {
                target = hit.point.y - baseY;
                targetNormal = hit.normal;
            }

            offset = Mathf.Lerp(offset, target, follow);
            normal = Vector3.Slerp(normal, targetNormal, follow);
        }

        private void Place(AvatarIKGoal goal, float offset, Vector3 normal)
        {
            // The animated foot keeps its own lift (steps, kicks); only the ground under it moves.
            var position = _animator.GetIKPosition(goal) + Vector3.up * offset;
            var tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), _slopeTilt);
            _animator.SetIKPosition(goal, position);
            _animator.SetIKRotation(goal, tilt * _animator.GetIKRotation(goal));
            _animator.SetIKPositionWeight(goal, _feetWeight);
            _animator.SetIKRotationWeight(goal, _feetWeight);
        }

        // ---------------------------------------------------------------- ground floor and pinning (after the Animator)

        private void LateUpdate()
        {
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                LateUpdateTimed();
            }
            finally
            {
                _ikTicks += System.Diagnostics.Stopwatch.GetTimestamp() - started;
            }
        }

        private void LateUpdateTimed()
        {
            if (_animator == null || !_animator.isActiveAndEnabled)
                return;
            if (_ragdoll == null || !_ragdoll.IsActive)
            {
                TrackShoulders(DeltaTime);
                GripHands();
            }
            if (!_legIK)
                SinkToGround(DeltaTime);
            if (!_legIK || _left == null || _right == null)
                return;
            if (_ragdoll != null && _ragdoll.IsActive)
            {
                _left.Pinned = _right.Pinned = _left.WasPlanted = _right.WasPlanted = false;
                _left.Clearance = _right.Clearance = 0f;
                return;
            }

            var dt = DeltaTime;
            var physics = gameObject.scene.GetPhysicsScene();
            var airborne = _hasJump && _animator.GetBool(JumpParameter);
            var pinning = _pinDuringBlends && !airborne && _animator.IsInTransition(0);
            Ground(_left, physics, pinning, dt);
            Ground(_right, physics, pinning, dt);
        }

        // Presentation only, after the Animator: the model (the Animator's own transform, a child of the body) goes down by the gap
        // between its lowest sole point and the ground. The bones already carry last frame's sink, so it is added back to measure
        // the clip as authored. In the air or ragdolled it eases back to the clip's height.
        private void SinkToGround(float dt)
        {
            var model = _animator.transform;
            if (!_sinkToGround || _left == null || _right == null || model == transform)
                return;

            if (float.IsNaN(_modelBaseY))
                _modelBaseY = model.localPosition.y;

            var target = 0f;
            var airborne = _hasJump && _animator.GetBool(JumpParameter);
            if (!airborne && (_ragdoll == null || !_ragdoll.IsActive))
            {
                var lowest = Mathf.Min(LowestSole(_left), LowestSole(_right)) + _sink;
                var position = transform.position;
                var origin = new Vector3(position.x, position.y + _probeUp, position.z);
                if (gameObject.scene.GetPhysicsScene().Raycast(origin, Vector3.down, out var hit, _probeUp + _probeDown, _groundMask, QueryTriggerInteraction.Ignore))
                    target = Mathf.Clamp(lowest - hit.point.y, 0f, _maxSink);
            }

            _sink = Mathf.Lerp(_sink, target, 1f - Mathf.Exp(-_sinkSpeed * dt));
            var local = model.localPosition;
            local.y = _modelBaseY - _sink;
            model.localPosition = local;
        }

        private static float LowestSole(Leg leg)
        {
            var lowest = float.MaxValue;
            for (var i = 0; i < SolePoints; i++)
            {
                var bone = i < FootFramePoints ? leg.Foot : leg.Toes;
                lowest = Mathf.Min(lowest, bone.TransformPoint(leg.Sole[i]).y);
            }

            return lowest;
        }

        private float _sink;
        private float _modelBaseY = float.NaN;

        private static bool IsFlip(int state) => state == TripState || state == GetUpBackState || state == GetUpFrontState;

        private void Ground(Leg leg, PhysicsScene physics, bool pinning, float dt)
        {
            var ankle = leg.Foot.position;
            var footRotation = leg.Foot.rotation;
            // Sole points as offsets from the ankle; the toes keep their animated bend.
            var p = leg.Points;
            var toes = leg.Toes.position - ankle;
            for (var i = 0; i < SolePoints; i++)
                p[i] = i < FootFramePoints ? leg.Foot.TransformVector(leg.Sole[i]) : toes + leg.Toes.TransformVector(leg.Sole[i]);
            var target = ankle;

            // A pinned foot keeps its heading as well (turned about the ankle; the pin below puts the contact point back). Only
            // the heading: pitch and roll stay animated, so the sole meets the ground as the clip meant.
            var animatedYaw = Yaw(p);
            if (leg.Pinned)
            {
                // Like the slide below: while still on the ground it turns no faster than a planted foot.
                var turn = (leg.Releasing && !leg.WasPlanted ? leg.ReleaseTurn : _pinTurnSpeed) * dt;
                leg.PinYaw = Mathf.MoveTowardsAngle(leg.PinYaw, animatedYaw, turn);
                Turn(Mathf.DeltaAngle(animatedYaw, leg.PinYaw), ref footRotation, p);
            }

            // Toes up the slope: with the heel on the ground, tilt the foot about it until every front point is on the ground
            // too (a foot up on its toes is only lifted, below).
            if (_groundFloor && GroundBelow(physics, target + p[HeelPoint], out var heelGround) && target.y + p[HeelPoint].y - heelGround <= _pinHeight)
            {
                var angle = 0f;
                var axis = Vector3.zero;
                for (var i = FootFramePoints; i < SolePoints; i++)
                {
                    if (!GroundBelow(physics, target + p[i], out var ground) || target.y + p[i].y >= ground)
                        continue;
                    var arm = p[i] - p[HeelPoint];
                    var length = arm.magnitude;
                    var across = Vector3.Cross(arm, Vector3.up);
                    if (length < 0.001f || across.sqrMagnitude < 1e-8f)
                        continue;
                    var need = (Mathf.Asin(Mathf.Clamp((ground - target.y - p[HeelPoint].y) / length, -1f, 1f))
                        - Mathf.Asin(Mathf.Clamp(arm.y / length, -1f, 1f))) * Mathf.Rad2Deg;
                    if (need > angle)
                    {
                        angle = need;
                        axis = across.normalized;
                    }
                }

                angle = Mathf.Min(angle, _maxToeTilt);
                if (angle > 0f)
                {
                    var tilt = Quaternion.AngleAxis(angle, axis);
                    var pivot = target + p[HeelPoint];
                    target = pivot + tilt * (target - pivot);
                    footRotation = tilt * footRotation;
                    for (var i = 0; i < SolePoints; i++)
                        p[i] = tilt * p[i];
                }
            }

            // Pin: the lowest sole point stays where it was shown last frame while the foot is planted during a crossfade (that
            // also absorbs the crossfade's first frame), slides after the animation at most _pinSlideSpeed while still planted,
            // and rejoins it within _pinRelease once it lifts.
            var lowest = 0;
            for (var i = 1; i < SolePoints; i++)
            {
                if (p[i].y < p[lowest].y)
                    lowest = i;
            }

            var contact = target + p[lowest];
            var planted = GroundBelow(physics, contact, out var contactGround)
                && contact.y - contactGround <= (leg.Pinned ? _pinHeight * 1.5f : _pinHeight);
            // The flips of the stumble and the get-ups (body down at the feet, legs over the head) are never pinned: a foot
            // only holds while the hip is at least half a leg above it.
            var standing = leg.Upper.position.y - ankle.y >= 0.5f * leg.Length;
            if (pinning && planted && standing && !leg.Pinned)
            {
                leg.Pinned = true;
                leg.Releasing = false;
                leg.PinPoint = lowest;
                leg.Pin = leg.WasPlanted ? leg.Prev[lowest] : contact;
                leg.PinYaw = leg.WasPlanted ? leg.PrevYaw : animatedYaw;
                Turn(Mathf.DeltaAngle(Yaw(p), leg.PinYaw), ref footRotation, p);
            }
            else if (leg.Pinned && leg.PinPoint != lowest && (!GroundBelow(physics, target + p[leg.PinPoint], out var heldGround)
                         || target.y + p[leg.PinPoint].y - heldGround - (contact.y - contactGround) > _pinRoll))
            {
                // Rolling onto another point of the sole once the held one is clearly above it: carry the hold over to it.
                leg.Pin += p[lowest] - p[leg.PinPoint];
                leg.PinPoint = lowest;
            }

            if (leg.Pinned)
            {
                var animated = target + p[leg.PinPoint];
                var gap = animated - leg.Pin;
                gap.y = 0f;
                var letGo = !planted || !standing || gap.sqrMagnitude > _pinMaxSlip * _pinMaxSlip;
                if (letGo && !leg.Releasing)
                {
                    leg.Releasing = true;
                    leg.ReleaseSpeed = Mathf.Max(gap.magnitude / _pinRelease, _pinSlideSpeed);
                    leg.ReleaseTurn = Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(leg.PinYaw, animatedYaw)) / _pinRelease, _pinTurnSpeed);
                }

                // On the ground (even slipped) it slides no faster than a planted foot; in the air it rejoins within _pinRelease.
                var step = (planted ? _pinSlideSpeed : leg.ReleaseSpeed) * dt;
                var pin = Vector3.MoveTowards(new Vector3(leg.Pin.x, 0f, leg.Pin.z), new Vector3(animated.x, 0f, animated.z), step);
                leg.Pin = new Vector3(pin.x, animated.y, pin.z);
                target.x += pin.x - animated.x;
                target.z += pin.z - animated.z;
                ToeOff(leg, ref target, ref footRotation, p);
                if (Mathf.Abs(pin.x - animated.x) + Mathf.Abs(pin.z - animated.z) < 0.0005f && (!pinning || leg.Releasing))
                    leg.Pinned = false;
            }

            // A swinging foot (animated clear of the character's own ground, moving fast) never scrapes a slope: it keeps a
            // little clearance instead of being dragged along the ground by the floor below.
            var shown = target + p[lowest];
            var speed = new Vector2(shown.x - leg.Prev[lowest].x, shown.z - leg.Prev[lowest].z).magnitude / Mathf.Max(dt, 1e-4f);
            var swinging = (!leg.Pinned || leg.Releasing) && speed > _swingSpeed && shown.y - _animator.transform.position.y > 0.01f;
            leg.Clearance = Mathf.MoveTowards(leg.Clearance, swinging ? _swingClearance : 0f, _swingClearance / _swingBlend * dt);
            leg.WasPlanted = planted;

            // Then lift the whole foot as much as its lowest point under the ground (plus any swing clearance) needs.
            if (_groundFloor)
            {
                var lift = 0f;
                for (var i = 0; i < SolePoints; i++)
                {
                    if (GroundBelow(physics, target + p[i], out var ground))
                        lift = Mathf.Max(lift, ground + leg.Clearance - (target.y + p[i].y));
                }

                target.y += lift;
            }

            leg.PrevYaw = Yaw(p);
            for (var i = 0; i < SolePoints; i++)
                leg.Prev[i] = target + p[i];
            if ((target - ankle).sqrMagnitude < 1e-8f && Quaternion.Angle(footRotation, leg.Foot.rotation) < 0.01f)
                return;

            SolveLeg(leg, target);
            leg.Foot.rotation = footRotation;
        }

        // A held foot the hip has moved too far from rolls up about its held point (heel or toe off the ground) until the
        // ankle is back within reach, instead of the leg dragging it.
        private void ToeOff(Leg leg, ref Vector3 target, ref Quaternion footRotation, Vector3[] p)
        {
            var hip = leg.Upper.position;
            var reach = _toeOffReach * leg.Length;
            if ((target - hip).sqrMagnitude <= reach * reach)
                return;

            var pivot = target + p[leg.PinPoint];
            var toHip = hip - pivot;
            toHip.y = 0f;
            if (toHip.sqrMagnitude < 1e-6f)
                return;
            var arm = target - pivot;
            // Only a roll onto the front of the foot (towards the hip) lifts the rest of the sole; the other way would dig it in.
            if (Vector3.Dot(arm, toHip) > 0f)
                return;
            var axis = Vector3.Cross(Vector3.up, toHip.normalized);
            // Bisection on the roll angle: the ankle swings towards the hip as the foot rolls.
            float low = 0f, high = _maxToeOff;
            for (var i = 0; i < 10; i++)
            {
                var mid = 0.5f * (low + high);
                if ((pivot + Quaternion.AngleAxis(mid, axis) * arm - hip).sqrMagnitude > reach * reach)
                    low = mid;
                else
                    high = mid;
            }

            var roll = Quaternion.AngleAxis(high, axis);
            target = pivot + roll * arm;
            footRotation = roll * footRotation;
            for (var i = 0; i < SolePoints; i++)
                p[i] = roll * p[i];
        }

        // Heading of the foot: heel to toe tip, about the vertical (degrees).
        private static float Yaw(Vector3[] p) => Mathf.Atan2(p[TipPoint].x - p[HeelPoint].x, p[TipPoint].z - p[HeelPoint].z) * Mathf.Rad2Deg;

        // Turns the foot about the vertical through its ankle, carrying the sole points along.
        private static void Turn(float degrees, ref Quaternion footRotation, Vector3[] p)
        {
            if (Mathf.Abs(degrees) < 0.001f)
                return;
            var delta = Quaternion.AngleAxis(degrees, Vector3.up);
            footRotation = delta * footRotation;
            for (var i = 0; i < SolePoints; i++)
                p[i] = delta * p[i];
        }

        // Ground height right under a point: probed from a step above it down to a little under it.
        private bool GroundBelow(PhysicsScene physics, Vector3 point, out float height)
        {
            var reach = _pinHeight + 0.05f;
            if (physics.Raycast(point + Vector3.up * _probeUp, Vector3.down, out var hit, _probeUp + reach, _groundMask, QueryTriggerInteraction.Ignore))
            {
                height = hit.point.y;
                return true;
            }

            height = float.NegativeInfinity;
            return false;
        }

        // Two-bone IK: bend the knee so hip-to-ankle has the target's length, then swing the thigh onto the target. The knee
        // stays in the leg's own plane (bent forward if the leg is straight).
        private void SolveLeg(Leg leg, Vector3 target)
        {
            var hip = leg.Upper.position;
            var knee = leg.Lower.position;
            var ankle = leg.Foot.position;
            var thigh = knee - hip;
            var shin = ankle - knee;
            var upperLength = thigh.magnitude;
            var lowerLength = shin.magnitude;
            var reach = Mathf.Clamp((target - hip).magnitude, Mathf.Abs(upperLength - lowerLength) + 0.001f, upperLength + lowerLength - 0.001f);

            var bend = Vector3.Cross(thigh, shin);
            var axis = bend.sqrMagnitude > 1e-8f ? bend.normalized : transform.right;
            var kneeNow = Vector3.Angle(-thigh, shin);
            var cos = (upperLength * upperLength + lowerLength * lowerLength - reach * reach) / (2f * upperLength * lowerLength);
            var kneeWanted = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
            // Turning the shin about the bend axis by +a closes the knee by a.
            leg.Lower.rotation = Quaternion.AngleAxis(kneeNow - kneeWanted, axis) * leg.Lower.rotation;

            leg.Upper.rotation = Quaternion.FromToRotation(leg.Foot.position - hip, target - hip) * leg.Upper.rotation;
        }

        // ---------------------------------------------------------------- hands and look

        private void UpperBody(float dt)
        {
            var holding = TryGetGrip(out _, out _, out _);
            _gripTime = holding ? _gripTime + dt : 0f;
            var wantGrip = holding && _gripTime >= _gripDelay;
            _handWeight = Mathf.MoveTowards(_handWeight, wantGrip ? _gripWeight : 0f, dt / _gripBlend);
            _gripping = _handWeight > 0.001f && holding;
            // The arms themselves are solved after the Animator (GripHands): Unity's hand IK keeps this avatar's elbows straight.
            _animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);

            var aiming = _gaze != null && _gaze.Focusing && !holding;
            _look = Mathf.MoveTowards(_look, aiming ? 1f : 0f, dt / _lookBlend);
            if (_look > 0.001f && _gaze != null)
            {
                _animator.SetLookAtPosition(_gaze.EyePosition + _gaze.LookDirection * 6f);
                _animator.SetLookAtWeight(_look * _lookWeight, _lookBody, _lookHead, 0f, 0.6f);
            }
            else
            {
                _animator.SetLookAtWeight(0f);
            }
        }

        // After the Animator, with the load's pose of this same frame: each arm reaches its contact (two-bone IK, the elbow
        // bent out to the side and down, as when hugging something heavy), then the hand turns palm-in.
        private void GripHands()
        {
            if (!_gripping || _handWeight <= 0.001f || !TryGetGrip(out var leftContact, out var rightContact, out var across))
                return;
            // Fingers ahead along the load, tipped down; the palm's middle sits on the contact point, so the wrist is half a
            // palm back along the fingers and a palm's thickness out of the face.
            var forward = Vector3.ProjectOnPlane(_animator.transform.forward, across).normalized;
            _gripAcross = across;
            _gripFingers = Quaternion.AngleAxis(_fingerPitch, across) * forward;
            Arm(_leftShoulder, _leftElbow, _leftHand, Wrist(_leftHand, leftContact, across), -across);
            Arm(_rightShoulder, _rightElbow, _rightHand, Wrist(_rightHand, rightContact, -across), across);
            TurnHand(_leftHand, _leftFinger, _leftPalm, _gripAcross);
            TurnHand(_rightHand, _rightFinger, _rightPalm, -_gripAcross);
            // An item's face ends at its front and back; a gnome's waist is narrower.
            var item = _carrier != null && _carrier.IsCarrying ? null : _interactor != null ? _interactor.Carried : null;
            var wrap = item != null ? Support(item.transform.rotation, item.HoldHalfExtents, _gripFingers) : _fingerWrap;
            LayFingers(_leftFingers, _leftTips, leftContact, across, wrap);
            LayFingers(_rightFingers, _rightTips, rightContact, -across, wrap);
        }

        // The shoulders' offset from their running average, in the model's frame, so turning does not read as a bob.
        private void TrackShoulders(float dt)
        {
            if (_leftShoulder == null || _rightShoulder == null)
                return;
            var local = _animator.transform.InverseTransformPoint(0.5f * (_leftShoulder.position + _rightShoulder.position));
            if (!_hasShoulderRest)
            {
                _shoulderRest = local;
                _hasShoulderRest = true;
            }

            _shoulderRest = Vector3.Lerp(_shoulderRest, local, 1f - Mathf.Exp(-dt / _shoulderRestTime));
            CarryBob = _animator.transform.TransformVector(local - _shoulderRest);
        }

        // Each finger turns at the knuckle until its tip rests on the face it holds: lifted if it sinks in, closed onto it if
        // it floats (at most _fingerClose degrees). A finger past the load's front or back edge wraps round it instead.
        private void LayFingers(Transform[] roots, Transform[] tips, Vector3 contact, Vector3 into, float wrap)
        {
            for (var i = 0; i < roots.Length; i++)
            {
                var root = roots[i];
                var tip = tips[i];
                if (root == null || tip == null)
                    continue;
                var depth = Vector3.Dot(tip.position - contact, _gripFingers);
                var inside = Vector3.Dot(tip.position - contact, into) + _fingerSkin;
                var toTip = tip.position - root.position;
                var length = toTip.magnitude;
                if (length < 1e-4f)
                    continue;
                var axis = Vector3.Cross(toTip, into);
                if (axis.sqrMagnitude < 1e-8f)
                    continue;
                var angle = depth > wrap
                    ? -_fingerClose
                    : Mathf.Max(Mathf.Asin(Mathf.Clamp(inside / length, -1f, 1f)) * Mathf.Rad2Deg, -_fingerClose);
                root.rotation = Quaternion.AngleAxis(-angle * _handWeight, axis.normalized) * root.rotation;
            }
        }

        // Two-bone IK: bends the elbow to the reach the wrist needs, aims the upper arm at the target, then rolls the arm about
        // that line so the elbow points towards its pole. Blended by the grip weight.
        private void Arm(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 outward)
        {
            if (upper == null || lower == null || hand == null)
                return;
            var a = upper.position;
            target = Vector3.Lerp(hand.position, target, _handWeight);
            var upperLength = Vector3.Distance(a, lower.position);
            var lowerLength = Vector3.Distance(lower.position, hand.position);
            var reach = Mathf.Clamp(Vector3.Distance(a, target), 0.05f, (upperLength + lowerLength) * 0.999f);

            var toShoulder = a - lower.position;
            var toHand = hand.position - lower.position;
            var axis = Vector3.Cross(toShoulder, toHand);
            if (axis.sqrMagnitude < 1e-8f)
                axis = Vector3.Cross(toShoulder, Vector3.up);
            var cos = (upperLength * upperLength + lowerLength * lowerLength - reach * reach) / (2f * upperLength * lowerLength);
            var want = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
            lower.rotation = Quaternion.AngleAxis(want - Vector3.Angle(toShoulder, toHand), axis.normalized) * lower.rotation;

            upper.rotation = Quaternion.FromToRotation(hand.position - a, target - a) * upper.rotation;

            var line = target - a;
            var pole = 0.5f * (a + target) + outward * _elbowOut.x - Vector3.up * _elbowOut.y;
            var elbow = Vector3.ProjectOnPlane(lower.position - a, line);
            var wanted = Vector3.ProjectOnPlane(pole - a, line);
            if (elbow.sqrMagnitude > 1e-8f && wanted.sqrMagnitude > 1e-8f)
                upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbow, wanted, line), line) * upper.rotation;
        }

        // Wrist position for a palm lying on a contact point of the load (into = from the hand into the load).
        private Vector3 Wrist(Transform hand, Vector3 contact, Vector3 into)
        {
            var palm = hand != null ? 0.5f * HandLength(hand) : 0.04f;
            return contact - into * _palmThickness - _gripFingers * palm;
        }

        private float HandLength(Transform hand)
        {
            var middle = _animator.GetBoneTransform(hand == _leftHand ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            return middle != null ? Vector3.Distance(hand.position, middle.position) : 0.08f;
        }

        // Where the two palms go on what is carried: an item's side faces (its hold box, turned with it, across the camper's
        // body), or a gnome's waist. across = the camper model's right, flattened.
        private bool TryGetGrip(out Vector3 left, out Vector3 right, out Vector3 across)
        {
            across = Vector3.ProjectOnPlane(_animator.transform.right, Vector3.up).normalized;
            if (_carrier != null && _carrier.IsCarrying)
            {
                var waist = _carrier.AnchorPosition + Vector3.up * _gripHeight;
                left = waist - across * _gripHalfWidth;
                right = waist + across * _gripHalfWidth;
                return true;
            }

            var item = _interactor != null ? _interactor.Carried : null;
            if (item != null)
            {
                var t = item.transform;
                var rotation = t.rotation;
                var half = item.HoldHalfExtents;
                var center = t.position + rotation * item.HoldCenter;
                var height = Support(rotation, half, Vector3.up);
                // Below the middle, but never so low the arms must stretch: then higher up its sides.
                var y = -height * _gripLow;
                if (_leftShoulder != null && _rightShoulder != null)
                {
                    var shoulders = 0.5f * (_leftShoulder.position.y + _rightShoulder.position.y);
                    y = Mathf.Max(y, shoulders - _maxShoulderDrop - center.y);
                }

                y = Mathf.Clamp(y, -0.85f * height, 0.85f * height);
                var width = Support(rotation, half, across);
                float min = -width, max = width;
                if (ProfileFor(item))
                    ProfileAt(Vector3.Dot(Quaternion.Inverse(rotation) * Vector3.up, ItemUp(item)) >= 0f ? y : -y, ref min, ref max);
                min = Mathf.Max(min, -_maxGripHalfWidth);
                max = Mathf.Min(max, _maxGripHalfWidth);
                center += Vector3.up * y;
                var forward = Vector3.Cross(across, Vector3.up);
                center -= forward * (Support(rotation, half, forward) * _gripBack);
                left = center + across * min;
                right = center + across * max;
                return true;
            }

            left = right = default;
            return false;
        }

        // The item's up and right in its own frame for its hold pose (the camper holds it turned by HoldEuler, level).
        private static Vector3 ItemUp(Carryable item) => Quaternion.Inverse(Quaternion.Euler(item.HoldEuler)) * Vector3.up;
        private static Vector3 ItemRight(Carryable item) => Quaternion.Inverse(Quaternion.Euler(item.HoldEuler)) * Vector3.right;

        // Builds the item's front outline once per pick-up (allocation-free after the first items).
        private bool ProfileFor(Carryable item)
        {
            if (item == _profileItem)
                return _profileCount >= 3;
            _profileItem = item;
            _profileCount = 0;
            _pointBuffer.Clear();
            var t = item.transform;
            var inverse = Quaternion.Inverse(t.rotation);
            var up = ItemUp(item);
            var right = ItemRight(item);
            foreach (var filter in item.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || !mesh.isReadable)
                    continue;
                mesh.GetVertices(_vertexBuffer);
                var m = filter.transform;
                foreach (var v in _vertexBuffer)
                {
                    var local = inverse * (m.TransformPoint(v) - t.position) - item.HoldCenter;
                    _pointBuffer.Add(new Vector2(Vector3.Dot(local, right), Vector3.Dot(local, up)));
                }
            }

            if (_pointBuffer.Count < 3)
                return false;
            // Monotone chain convex hull.
            _pointBuffer.Sort(ByX);
            if (_profile.Length < 2 * _pointBuffer.Count)
                _profile = new Vector2[2 * _pointBuffer.Count];
            var k = 0;
            for (var i = 0; i < _pointBuffer.Count; i++)
            {
                while (k >= 2 && Cross(_profile[k - 2], _profile[k - 1], _pointBuffer[i]) <= 0f)
                    k--;
                _profile[k++] = _pointBuffer[i];
            }

            for (int i = _pointBuffer.Count - 2, lower = k + 1; i >= 0; i--)
            {
                while (k >= lower && Cross(_profile[k - 2], _profile[k - 1], _pointBuffer[i]) <= 0f)
                    k--;
                _profile[k++] = _pointBuffer[i];
            }

            _profileCount = k - 1;
            return _profileCount >= 3;
        }

        private static readonly System.Comparison<Vector2> ByX = (a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y);

        private static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        // The outline's left and right edges at a height (item-local, from its hold centre); unchanged if the line misses it.
        private void ProfileAt(float y, ref float min, ref float max)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            for (var i = 0; i < _profileCount; i++)
            {
                var a = _profile[i];
                var b = _profile[(i + 1) % _profileCount];
                if ((a.y - y) * (b.y - y) > 0f || Mathf.Approximately(a.y, b.y) && !Mathf.Approximately(a.y, y))
                    continue;
                var x = Mathf.Approximately(a.y, b.y) ? Mathf.Min(a.x, b.x) : Mathf.Lerp(a.x, b.x, (y - a.y) / (b.y - a.y));
                var x2 = Mathf.Approximately(a.y, b.y) ? Mathf.Max(a.x, b.x) : x;
                lo = Mathf.Min(lo, x);
                hi = Mathf.Max(hi, x2);
            }

            if (lo <= hi)
            {
                min = lo;
                max = hi;
            }
        }

        // Half the extent of a turned box along a direction.
        private static float Support(Quaternion rotation, Vector3 half, Vector3 direction) =>
            Mathf.Abs(Vector3.Dot(rotation * Vector3.right, direction)) * half.x
            + Mathf.Abs(Vector3.Dot(rotation * Vector3.up, direction)) * half.y
            + Mathf.Abs(Vector3.Dot(rotation * Vector3.forward, direction)) * half.z;

        private void TurnHand(Transform hand, Vector3 finger, Vector3 palm, Vector3 into)
        {
            if (hand == null)
                return;
            var wanted = Quaternion.LookRotation(_gripFingers, into) * Quaternion.Inverse(Quaternion.LookRotation(finger, palm));
            hand.rotation = Quaternion.Slerp(hand.rotation, wanted, _handWeight);
        }
    }
}
