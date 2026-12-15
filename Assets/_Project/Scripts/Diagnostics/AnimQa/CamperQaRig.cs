#if UNITY_EDITOR
using System.Reflection;
using BetterTogether.Player;
using UnityEditor;
using UnityEngine;

namespace BetterTogether.Diagnostics.AnimQa
{
    /// <summary>
    /// A camper for the animation tests, as close to the game's as possible without Fusion: an instance of
    /// Prefabs/Camper.prefab (same model, scale, controller, avatar, Animator settings, CharacterController and CamperIK with
    /// its serialized values), with every networked or gameplay script removed before it wakes up, plus
    /// <see cref="CamperQaDriver"/> (movement and cues emulation, values read from the prefab's PlayerMovement and
    /// CamperAnimationCues) and <see cref="CamperFootProbe"/>. One deliberate change: the Animator's culling mode is
    /// forced to AlwaysAnimate, because nothing renders it in batchmode (the game's camera sees the camper).
    /// </summary>
    public sealed class CamperQaRig
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/Camper.prefab";
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        public string Name;
        public GameObject Root;
        public Animator Animator;
        public CamperIK IK;
        public CamperFootProbe Probe;
        public CamperQaDriver Driver;
        public AnimatorCullingMode OriginalCulling;

        private static GameObject _prefab;
        private static CamperQaDriver.MovementSettings? _movement;
        private static CamperQaDriver.CueSettings? _cues;

        public static GameObject Prefab => _prefab != null ? _prefab : _prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

        public static CamperQaDriver.MovementSettings Movement
        {
            get
            {
                if (_movement.HasValue)
                    return _movement.Value;
                var pm = Prefab.GetComponent<PlayerMovement>();
                _movement = new CamperQaDriver.MovementSettings
                {
                    WalkSpeed = Get<float>(pm, "_walkSpeed"),
                    SprintSpeed = Get<float>(pm, "_sprintSpeed"),
                    JumpHeight = Get<float>(pm, "_jumpHeight"),
                    Gravity = -Get<float>(pm, "_gravity"),
                    CoyoteTime = Get<float>(pm, "_coyoteTime"),
                    JumpBuffer = Get<float>(pm, "_jumpBuffer"),
                    KickSpeedMultiplier = Get<float>(pm, "_kickSpeedMultiplier"),
                    KickSlowTime = Get<float>(pm, "_kickSlowTime"),
                    KickRecoverTime = Get<float>(pm, "_kickRecoverTime"),
                    MovementDampUp = Get<float>(pm, "_movementDampUp"),
                    MovementDampDown = Get<float>(pm, "_movementDampDown"),
                    VerticalSpeedSmoothing = Get<float>(pm, "_verticalSpeedSmoothing"),
                    Cadence = Get<LocomotionCadence>(pm, "_cadence"),
                };
                return _movement.Value;
            }
        }

        public static CamperQaDriver.CueSettings Cues
        {
            get
            {
                if (_cues.HasValue)
                    return _cues.Value;
                var c = Prefab.GetComponent<CamperAnimationCues>();
                _cues = new CamperQaDriver.CueSettings
                {
                    RunMovement = Get<float>(c, "_runMovement"),
                    StopMovement = Get<float>(c, "_stopMovement"),
                    SkidWindow = Get<float>(c, "_skidWindow"),
                    DashRest = Get<float>(c, "_dashRest"),
                    DashWindow = Get<float>(c, "_dashWindow"),
                    FidgetDelay = Get<float>(c, "_fidgetDelay"),
                    FidgetRepeat = Get<Vector2>(c, "_fidgetRepeat"),
                    FidgetQuietTime = Get<float>(c, "_fidgetQuietTime"),
                    KickTriggerLifetime = Get<float>(c, "_kickTriggerLifetime"),
                    TripChance = Get<float>(c, "_tripChance"),
                    ArmsYieldTime = Get<float>(c, "_armsYieldTime"),
                    SquashStiffness = Get<float>(c, "_squashStiffness"),
                    SquashDamping = Get<float>(c, "_squashDamping"),
                    TakeoffStretch = Get<float>(c, "_takeoffStretch"),
                    LandSquashPerMeter = Get<float>(c, "_landSquashPerMeter"),
                    LandSquash = Get<Vector2>(c, "_landSquash"),
                    LiftSquash = Get<float>(c, "_liftSquash"),
                    SkidSquash = Get<float>(c, "_skidSquash"),
                    DashStretch = Get<float>(c, "_dashStretch"),
                    PhotoSquash = Get<float>(c, "_photoSquash"),
                    FaceMovement = Get<bool>(c, "_faceMovement"),
                    FaceMinSpeed = Get<float>(c, "_faceMinSpeed"),
                    FaceTurnSpeed = Get<float>(c, "_faceTurnSpeed"),
                    FaceVelocitySmoothing = Get<float>(c, "_faceVelocitySmoothing"),
                };
                return _cues.Value;
            }
        }

        /// <summary>Reads a private serialized field (the test reads the prefab's real values).</summary>
        public static T Get<T>(object target, string field)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var info = type.GetField(field, Fields);
                if (info != null)
                    return (T)info.GetValue(target);
            }

            throw new MissingFieldException(target.GetType().Name + "." + field);
        }

        private sealed class MissingFieldException : System.Exception
        {
            public MissingFieldException(string message) : base(message) { }
        }

        /// <summary>
        /// Builds a rig at <paramref name="position"/> facing <paramref name="yaw"/>. <paramref name="withIK"/> false removes
        /// CamperIK (pure-clip test); <paramref name="withDriver"/> false leaves the Animator to the caller.
        /// </summary>
        public static CamperQaRig Create(string name, Vector3 position, float yaw, bool withIK, bool withDriver, int seed, int probeCapacity)
        {
            var holder = new GameObject("QA_Holder_" + name);
            holder.SetActive(false);
            var root = Object.Instantiate(Prefab, position, Quaternion.Euler(0f, yaw, 0f), holder.transform);
            root.name = name;

            // The sole points measured on the shoe mesh (CamperIK's serialized ones): every test, with or without CamperIK,
            // measures the sole with them (feetBottomHeight under the ankle sits 1-26 cm above the shoe).
            var prefabIK = root.GetComponent<CamperIK>();
            var leftSole = prefabIK != null ? Get<Vector3[]>(prefabIK, "_leftSole") : null;
            var rightSole = prefabIK != null ? Get<Vector3[]>(prefabIK, "_rightSole") : null;
            leftSole = leftSole != null ? (Vector3[])leftSole.Clone() : null;
            rightSole = rightSole != null ? (Vector3[])rightSole.Clone() : null;

            // Remove the networked / gameplay scripts while nothing is awake (reverse order: dependents first).
            for (var pass = 0; pass < 3; pass++)
            {
                var behaviours = root.GetComponentsInChildren<MonoBehaviour>(true);
                for (var i = behaviours.Length - 1; i >= 0; i--)
                {
                    var b = behaviours[i];
                    if (b == null || (withIK && b is CamperIK))
                        continue;
                    if (!CanRemove(b))
                        continue;
                    Object.DestroyImmediate(b);
                }
            }

            var rig = new CamperQaRig { Name = name, Root = root };
            foreach (var animator in root.GetComponentsInChildren<Animator>(true))
            {
                if (animator.avatar != null && animator.avatar.isHuman)
                {
                    rig.Animator = animator;
                    break;
                }
            }

            rig.OriginalCulling = rig.Animator.cullingMode;
            rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            rig.IK = withIK ? root.GetComponent<CamperIK>() : null;
            // Tools/anim-qa.ps1 -NoIK: keep CamperIK on the rig but disabled, to tell Animator blend pops from IK pops.
            if (rig.IK != null && System.Environment.GetEnvironmentVariable("ANIM_QA_NOIK") == "1")
                rig.IK.enabled = false;
            rig.Probe = root.AddComponent<CamperFootProbe>();
            rig.Probe.SetCapacity(probeCapacity);
            rig.Probe.SetSolePoints(leftSole, rightSole);
            root.AddComponent<CamperFootProbePre>();
            if (withDriver)
            {
                rig.Driver = root.AddComponent<CamperQaDriver>();
                rig.Driver.Configure(Movement, Cues, rig.Animator, seed);
                rig.Driver.Yaw = yaw;
            }

            root.transform.SetParent(null, true);
            Object.Destroy(holder);
            return rig;
        }

        // A component another one requires (RequireComponent) goes after its dependents: try it on a later pass.
        private static bool CanRemove(MonoBehaviour b)
        {
            foreach (var other in b.GetComponents<MonoBehaviour>())
            {
                if (other == null || other == b)
                    continue;
                foreach (RequireComponent require in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                {
                    if (Requires(require.m_Type0, b) || Requires(require.m_Type1, b) || Requires(require.m_Type2, b))
                        return false;
                }
            }

            return true;
        }

        private static bool Requires(System.Type type, Component c) => type != null && type.IsInstanceOfType(c);

        public void Destroy()
        {
            if (Root != null)
                Object.Destroy(Root);
        }
    }
}
#endif
