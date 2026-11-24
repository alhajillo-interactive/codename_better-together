using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// Builds the gnome's cooperative animations (boost, throw, tower base, tower top, thrown) from key poses and wires them
    /// into GnomeController. Poses are written in character space (directions for arms and legs, lean angles, hip drop as a
    /// fraction of the height) and solved on a temporary copy of the model, with two-bone IK keeping planted feet where the
    /// idle puts them. Only the mixamo deform bones are keyed. Idempotent: run it again after changing a pose.
    /// </summary>
    public static partial class GnomeCoopAnimations
    {
        private const string ModelPath = "Assets/_Project/Models/gnomo1.fbx";
        private const string IdlePath = "Assets/_Project/Models/GnomoAnimation/gnomo1_idle.fbx";
        private const string ControllerPath = "Assets/_Project/Models/GnomoAnimation/GnomeController.controller";
        private const string OutputFolder = "Assets/_Project/Models/GnomoAnimation/V2";

        private const string BoostState = "Aupar";
        private const string ThrowState = "Lanzar";
        private const string TowerBaseState = "TorreBase";
        private const string TowerTopState = "TorreArriba";
        private const string ThrownState = "Lanzado";

        /// <summary>Character-space key pose. Arm and leg directions use x = outward (mirrored per side), y = up, z = forward.</summary>
        private struct Pose
        {
            public float Drop;          // hips down, fraction of the height (negative rises onto the toes)
            public float Pitch;         // spine lean forward (deg)
            public float Roll;          // spine lean to the character's left (deg)
            public float Yaw;           // spine twist to the left (deg)
            public float Head;          // head nod forward (deg; negative looks up)
            public float Squash;        // cartoon squash of the whole body (positive) or stretch (negative), around the hips
            public float Body;          // whole body pitched forward around the hips (deg), for poses in the air
            public float Shift;         // hips slid to the character's right, fraction of the height
            public float HeadRoll;      // head tilted to the character's left (deg)
            public float HeadYaw;       // head turned to the character's left (deg)
            public float HandFlap;      // hands rotated about the forward axis (deg, mirrored): waggling fingers
            public Vector3 LeftFoot, RightFoot; // planted foot target offset (fraction of the height; x outward)
            public float LeftToe, RightToe;     // foot pitch (deg; positive points the toes down)
            public Vector3 LeftArm, LeftFore, RightArm, RightFore;
            public Vector3 LeftThigh, LeftShin, RightThigh, RightShin; // zero = feet planted (IK)

            public Pose Arms(Vector3 arm, Vector3 fore)
            {
                LeftArm = RightArm = arm;
                LeftFore = RightFore = fore;
                return this;
            }

            public Pose Legs(Vector3 thigh, Vector3 shin)
            {
                LeftThigh = RightThigh = thigh;
                LeftShin = RightShin = shin;
                return this;
            }
        }

        private struct Key
        {
            public float Time;
            public Pose Pose;
            public Key(float time, Pose pose) { Time = time; Pose = pose; }
        }

        private sealed class Rig
        {
            public Transform Root, Hips, Spine, Spine1, Spine2, Neck, Head;
            public Transform LeftArm, LeftFore, LeftHand, RightArm, RightFore, RightHand;
            public Transform LeftUp, LeftLeg, LeftFoot, LeftToe, RightUp, RightLeg, RightFoot, RightToe;
            public readonly List<Transform> Bones = new();
            public readonly List<(Vector3 position, Quaternion rotation)> Rest = new();
            public Vector3 Forward, Right, Up = Vector3.up;
            public float Height;
            public float LegLength;
            public int HipsUpAxis;
            public Vector3 HipsScale;
            public Vector3 LeftFootRest, RightFootRest;
            public Quaternion LeftFootRotation, RightFootRotation;
        }

        [MenuItem("GnoMore/V2/Animaciones del gnomo")]
        public static void Build()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var idle = LoadClip(IdlePath);
            if (model == null || idle == null)
            {
                Debug.LogError("[GnomeCoopAnimations] Missing gnome model or idle clip.");
                return;
            }

            if (!AssetDatabase.IsValidFolder(OutputFolder))
                AssetDatabase.CreateFolder("Assets/_Project/Models/GnomoAnimation", "V2");

            var instance = Object.Instantiate(model);
            instance.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                idle.SampleAnimation(instance, 0f);
                var rig = BuildRig(instance.transform);
                var clips = new Dictionary<string, AnimationClip>
                {
                    [BoostState] = Save(rig, "Gnomo_Aupar", BoostKeys(), false),
                    [ThrowState] = Save(rig, "Gnomo_Lanzar", ThrowKeys(), false),
                    [TowerBaseState] = Save(rig, "Gnomo_TorreBase", TowerBaseKeys(), true),
                    [TowerTopState] = Save(rig, "Gnomo_TorreArriba", TowerTopKeys(), true),
                    [ThrownState] = Save(rig, "Gnomo_Lanzado", ThrownKeys(), true),
                };
                WireController(clips);
                BuildCartoon(rig);
                AssetDatabase.SaveAssets();
                Debug.Log($"[GnomeCoopAnimations] {clips.Count} clips, height {rig.Height:0.000} m, forward {rig.Forward}.");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        // ---------------- Poses ----------------

        // R: crouch with cupped hands low in front, then drive up onto the toes with the arms over the head.
        private static Key[] BoostKeys()
        {
            var cup = new Pose { Drop = 0.16f, Pitch = 40f, Head = -22f, Squash = 0.14f }.Arms(new Vector3(0.12f, -0.55f, 0.85f), new Vector3(-0.15f, -0.05f, 1f));
            var lift = new Pose { Drop = -0.05f, Pitch = -14f, Head = -25f, Squash = -0.12f }.Arms(new Vector3(0.12f, 1f, 0.25f), new Vector3(0.02f, 1f, 0.05f));
            var hold = lift;
            hold.Drop = 0f;
            hold.Pitch = -6f;
            hold.Squash = -0.03f;
            return new[] { new Key(0f, default), new Key(0.28f, cup), new Key(0.46f, lift), new Key(0.66f, hold), new Key(1f, default) };
        }

        // T (gnome below): wind back with the arms up, then shove forward and follow through.
        private static Key[] ThrowKeys()
        {
            var tower = TowerBasePose(0f);
            var wind = new Pose { Drop = 0.12f, Pitch = -22f, Head = -20f, Yaw = 10f, Squash = 0.1f }.Arms(new Vector3(0.25f, 0.9f, -0.35f), new Vector3(0.05f, 1f, -0.25f));
            var shove = new Pose { Drop = -0.03f, Pitch = 38f, Head = 5f, Yaw = -8f, Squash = -0.1f }.Arms(new Vector3(0.12f, 0.55f, 1f), new Vector3(0.02f, 0.25f, 1f));
            var follow = new Pose { Drop = 0.04f, Pitch = 22f }.Arms(new Vector3(0.15f, 0.1f, 1f), new Vector3(0.05f, -0.2f, 1f));
            return new[] { new Key(0f, tower), new Key(0.22f, wind), new Key(0.38f, shove), new Key(0.55f, follow), new Key(0.9f, default) };
        }

        // Someone stands on this gnome's head: knees a bit bent, hands up steadying the feet above.
        private static Pose TowerBasePose(float strain) =>
            new Pose { Drop = 0.08f + strain * 0.04f, Pitch = -3f + strain * 6f, Head = -8f, Roll = strain * 3f, Squash = 0.06f + strain * 0.06f }
                .Arms(new Vector3(0.5f, 0.85f, 0.08f), new Vector3(-0.55f, 0.8f, 0.05f));

        private static Key[] TowerBaseKeys() =>
            new[] { new Key(0f, TowerBasePose(0f)), new Key(0.8f, TowerBasePose(1f)), new Key(1.6f, TowerBasePose(0f)) };

        // Standing on a partner: arms out like a tightrope walker, swaying side to side.
        private static Pose Balance(float side)
        {
            var pose = new Pose { Drop = 0.05f, Roll = 9f * side, Pitch = 4f, Head = -6f, Squash = 0.03f };
            pose.LeftArm = new Vector3(1f, 0.15f + 0.25f * side, 0.05f);
            pose.RightArm = new Vector3(1f, 0.15f - 0.25f * side, 0.05f);
            pose.LeftFore = pose.LeftArm + new Vector3(0f, 0.15f, 0.1f);
            pose.RightFore = pose.RightArm + new Vector3(0f, 0.15f, 0.1f);
            return pose;
        }

        private static Key[] TowerTopKeys() =>
            new[] { new Key(0f, Balance(1f)), new Key(0.7f, Balance(-1f)), new Key(1.4f, Balance(1f)) };

        // Thrown: superhero dive with flailing arms and kicking legs.
        private static Pose Flying(float phase)
        {
            var pose = new Pose { Pitch = 12f, Head = -30f, Body = 55f, Squash = -0.08f };
            pose.LeftArm = new Vector3(0.35f, 0.55f + 0.35f * phase, 1f);
            pose.RightArm = new Vector3(0.35f, 0.55f - 0.35f * phase, 1f);
            pose.LeftFore = pose.LeftArm + new Vector3(0f, 0.2f, 0.3f);
            pose.RightFore = pose.RightArm + new Vector3(0f, 0.2f, 0.3f);
            pose.LeftThigh = new Vector3(0.12f, -0.75f, -0.45f + 0.35f * phase);
            pose.RightThigh = new Vector3(0.12f, -0.75f, -0.45f - 0.35f * phase);
            pose.LeftShin = new Vector3(0.05f, -0.45f, -1f);
            pose.RightShin = new Vector3(0.05f, -0.45f, -1f);
            return pose;
        }

        private static Key[] ThrownKeys() =>
            new[] { new Key(0f, Flying(1f)), new Key(0.25f, Flying(-1f)), new Key(0.5f, Flying(1f)) };

        // ---------------- Solver ----------------

        private static Rig BuildRig(Transform root)
        {
            var rig = new Rig { Root = root };
            rig.Hips = Find(root, "mixamorig:Hips");
            rig.Spine = Find(root, "mixamorig:Spine");
            rig.Spine1 = Find(root, "mixamorig:Spine1");
            rig.Spine2 = Find(root, "mixamorig:Spine2");
            rig.Neck = Find(root, "mixamorig:Neck");
            rig.Head = Find(root, "mixamorig:Head");
            rig.LeftArm = Find(root, "mixamorig:LeftArm");
            rig.LeftFore = Find(root, "mixamorig:LeftForeArm");
            rig.LeftHand = Find(root, "mixamorig:LeftHand");
            rig.RightArm = Find(root, "mixamorig:RightArm");
            rig.RightFore = Find(root, "mixamorig:RightForeArm");
            rig.RightHand = Find(root, "mixamorig:RightHand");
            rig.LeftUp = Find(root, "mixamorig:LeftUpLeg");
            rig.LeftLeg = Find(root, "mixamorig:LeftLeg");
            rig.LeftFoot = Find(root, "mixamorig:LeftFoot");
            rig.LeftToe = Find(root, "mixamorig:LeftToeBase");
            rig.RightUp = Find(root, "mixamorig:RightUpLeg");
            rig.RightLeg = Find(root, "mixamorig:RightLeg");
            rig.RightFoot = Find(root, "mixamorig:RightFoot");
            rig.RightToe = Find(root, "mixamorig:RightToeBase");

            foreach (var t in rig.Hips.GetComponentsInChildren<Transform>(true))
            {
                rig.Bones.Add(t);
                rig.Rest.Add((t.localPosition, t.localRotation));
            }

            var toes = (rig.LeftToe.position - rig.LeftFoot.position) + (rig.RightToe.position - rig.RightFoot.position);
            toes.y = 0f;
            rig.Forward = toes.sqrMagnitude > 1e-8f ? toes.normalized : Vector3.forward;
            rig.Right = Vector3.Cross(Vector3.up, rig.Forward).normalized;
            var top = Find(root, "mixamorig:HeadTop_End");
            var floor = Mathf.Min(rig.LeftToe.position.y, rig.RightToe.position.y, rig.LeftFoot.position.y, rig.RightFoot.position.y);
            rig.Height = Mathf.Max((top != null ? top.position.y : rig.Head.position.y) - floor, 0.01f);
            var localUp = Quaternion.Inverse(rig.Hips.rotation) * Vector3.up;
            rig.HipsUpAxis = Mathf.Abs(localUp.x) > Mathf.Abs(localUp.y) ? (Mathf.Abs(localUp.x) > Mathf.Abs(localUp.z) ? 0 : 2) : (Mathf.Abs(localUp.y) > Mathf.Abs(localUp.z) ? 1 : 2);
            rig.HipsScale = rig.Hips.localScale;
            rig.LegLength = (rig.LeftUp.position - rig.LeftLeg.position).magnitude + (rig.LeftLeg.position - rig.LeftFoot.position).magnitude;
            rig.LeftFootRest = rig.LeftFoot.position;
            rig.RightFootRest = rig.RightFoot.position;
            rig.LeftFootRotation = rig.LeftFoot.rotation;
            rig.RightFootRotation = rig.RightFoot.rotation;
            return rig;
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    return t;
            }

            throw new System.InvalidOperationException($"Bone {name} not found in the gnome model.");
        }

        private static void Reset(Rig rig)
        {
            for (var i = 0; i < rig.Bones.Count; i++)
                rig.Bones[i].SetLocalPositionAndRotation(rig.Rest[i].position, rig.Rest[i].rotation);
            rig.Hips.localScale = rig.HipsScale;
        }

        private static Vector3 World(Rig rig, Vector3 local, bool left) =>
            ((left ? -local.x : local.x) * rig.Right + local.y * rig.Up + local.z * rig.Forward).normalized;

        private static Vector3 Offset(Rig rig, Vector3 local, bool left) =>
            ((left ? -local.x : local.x) * rig.Right + local.y * rig.Up + local.z * rig.Forward) * rig.Height;

        private static void Turn(Transform bone, Vector3 axis, float degrees)
        {
            if (Mathf.Abs(degrees) > 0.001f)
                bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }

        // Points the bone (the segment towards its child) along a world direction.
        private static void Aim(Transform bone, Transform child, Vector3 direction)
        {
            var current = child.position - bone.position;
            if (current.sqrMagnitude > 1e-10f && direction.sqrMagnitude > 1e-10f)
                bone.rotation = Quaternion.FromToRotation(current, direction) * bone.rotation;
        }

        // Analytic two-bone IK: bends the knee towards the pole and puts the foot on the target.
        private static void SolveLeg(Transform up, Transform mid, Transform end, Vector3 target, Vector3 pole)
        {
            var a = (mid.position - up.position).magnitude;
            var b = (end.position - mid.position).magnitude;
            var toTarget = target - up.position;
            var d = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(a - b) + 1e-4f, a + b - 1e-4f);
            var direction = toTarget.normalized;
            var along = (a * a - b * b + d * d) / (2f * d);
            var height = Mathf.Sqrt(Mathf.Max(a * a - along * along, 0f));
            var bend = Vector3.ProjectOnPlane(pole, direction).normalized;
            var knee = up.position + direction * along + bend * height;
            Aim(up, mid, knee - up.position);
            Aim(mid, end, up.position + direction * d - mid.position);
        }

        private static void Apply(Rig rig, Pose pose)
        {
            Reset(rig);
            rig.Hips.position += Vector3.down * (pose.Drop * rig.Height) + rig.Right * (pose.Shift * rig.Height);
            Turn(rig.Hips, rig.Right, pose.Body);
            // Squash: shorter and wider along the hips' vertical axis (children inherit it, so the whole gnome deforms).
            var scale = Vector3.one * (1f + pose.Squash * 0.5f);
            scale[rig.HipsUpAxis] = 1f - pose.Squash;
            rig.Hips.localScale = Vector3.Scale(rig.HipsScale, scale);

            // Lean spread over the three spine bones, then the head; roll and twist the same way.
            foreach (var bone in new[] { rig.Spine, rig.Spine1, rig.Spine2 })
            {
                Turn(bone, rig.Right, pose.Pitch / 3f);
                Turn(bone, rig.Forward, pose.Roll / 3f);
                Turn(bone, rig.Up, pose.Yaw / 3f);
            }

            Turn(rig.Neck, rig.Right, pose.Head * 0.4f);
            Turn(rig.Head, rig.Right, pose.Head * 0.6f);
            Turn(rig.Head, rig.Forward, pose.HeadRoll);
            Turn(rig.Head, rig.Up, pose.HeadYaw);

            ApplyArm(rig, rig.LeftArm, rig.LeftFore, rig.LeftHand, pose.LeftArm, pose.LeftFore, true);
            ApplyArm(rig, rig.RightArm, rig.RightFore, rig.RightHand, pose.RightArm, pose.RightFore, false);
            Turn(rig.LeftHand, rig.Forward, pose.HandFlap);
            Turn(rig.RightHand, rig.Forward, -pose.HandFlap);
            ApplyLeg(rig, rig.LeftUp, rig.LeftLeg, rig.LeftFoot, pose.LeftThigh, pose.LeftShin, rig.LeftFootRest + Offset(rig, pose.LeftFoot, true),
                Quaternion.AngleAxis(pose.LeftToe, rig.Right) * rig.LeftFootRotation, true);
            ApplyLeg(rig, rig.RightUp, rig.RightLeg, rig.RightFoot, pose.RightThigh, pose.RightShin, rig.RightFootRest + Offset(rig, pose.RightFoot, false),
                Quaternion.AngleAxis(pose.RightToe, rig.Right) * rig.RightFootRotation, false);
        }

        private static void ApplyArm(Rig rig, Transform arm, Transform fore, Transform hand, Vector3 armDirection, Vector3 foreDirection, bool left)
        {
            if (armDirection != Vector3.zero)
                Aim(arm, fore, World(rig, armDirection, left));
            if (foreDirection != Vector3.zero)
                Aim(fore, hand, World(rig, foreDirection, left));
        }

        private static void ApplyLeg(Rig rig, Transform up, Transform leg, Transform foot, Vector3 thigh, Vector3 shin, Vector3 footRest,
            Quaternion footRotation, bool left)
        {
            if (thigh == Vector3.zero)
            {
                SolveLeg(up, leg, foot, footRest, rig.Forward);
                foot.rotation = footRotation;
                return;
            }

            Aim(up, leg, World(rig, thigh, left));
            Aim(leg, foot, World(rig, shin, left));
        }

        // ---------------- Clips ----------------

        private static AnimationClip LoadClip(string path)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__"))
                    return clip;
            }

            return null;
        }

        private static AnimationClip Save(Rig rig, string name, Key[] keys, bool loop)
        {
            var bones = rig.Bones.Count;
            var rotations = new Quaternion[keys.Length, bones];
            var hips = new Vector3[keys.Length];
            var hipsScale = new Vector3[keys.Length];
            for (var k = 0; k < keys.Length; k++)
            {
                Apply(rig, keys[k].Pose);
                hips[k] = rig.Hips.localPosition;
                hipsScale[k] = rig.Hips.localScale;
                for (var b = 0; b < bones; b++)
                {
                    var q = rig.Bones[b].localRotation;
                    // Keep consecutive keys on the same hemisphere so the curves interpolate the short way.
                    if (k > 0 && Quaternion.Dot(q, rotations[k - 1, b]) < 0f)
                        q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    rotations[k, b] = q;
                }
            }

            Reset(rig);
            var clip = new AnimationClip { name = name, frameRate = 30f };
            for (var b = 0; b < bones; b++)
            {
                var path = AnimationUtility.CalculateTransformPath(rig.Bones[b], rig.Root);
                for (var c = 0; c < 4; c++)
                {
                    var curve = new AnimationCurve();
                    for (var k = 0; k < keys.Length; k++)
                        curve.AddKey(keys[k].Time, rotations[k, b][c]);
                    Smooth(curve);
                    clip.SetCurve(path, typeof(Transform), "localRotation." + "xyzw"[c], curve);
                }
            }

            var hipsPath = AnimationUtility.CalculateTransformPath(rig.Hips, rig.Root);
            for (var c = 0; c < 3; c++)
            {
                var curve = new AnimationCurve();
                for (var k = 0; k < keys.Length; k++)
                    curve.AddKey(keys[k].Time, hips[k][c]);
                Smooth(curve);
                clip.SetCurve(hipsPath, typeof(Transform), "localPosition." + "xyz"[c], curve);
                var scaleCurve = new AnimationCurve();
                for (var k = 0; k < keys.Length; k++)
                    scaleCurve.AddKey(keys[k].Time, hipsScale[k][c]);
                Smooth(scaleCurve);
                clip.SetCurve(hipsPath, typeof(Transform), "localScale." + "xyz"[c], scaleCurve);
            }

            clip.EnsureQuaternionContinuity();
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            var assetPath = $"{OutputFolder}/{name}.anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(clip, assetPath);
                return clip;
            }

            EditorUtility.CopySerialized(clip, existing);
            existing.name = name;
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static void Smooth(AnimationCurve curve)
        {
            for (var i = 0; i < curve.length; i++)
                curve.SmoothTangents(i, 0f);
        }

        // ---------------- Controller ----------------

        private static void WireController(Dictionary<string, AnimationClip> clips)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            EnsureParameter(controller, "Boost", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "Throw", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "Thrown", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "TowerBase", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "TowerTop", AnimatorControllerParameterType.Bool);

            var machine = controller.layers[0].stateMachine;
            var names = new HashSet<string>(clips.Keys);
            foreach (var any in machine.anyStateTransitions)
            {
                if (any.destinationState != null && names.Contains(any.destinationState.name))
                    machine.RemoveAnyStateTransition(any);
            }

            foreach (var child in machine.states)
            {
                if (names.Contains(child.state.name))
                    machine.RemoveState(child.state);
            }

            AnimatorState locomotion = null, land = null;
            foreach (var child in machine.states)
            {
                foreach (var transition in child.state.transitions)
                {
                    if (transition.destinationState != null && names.Contains(transition.destinationState.name))
                        child.state.RemoveTransition(transition);
                }

                if (child.state.name == "Locomotion")
                    locomotion = child.state;
                else if (child.state.name == "Land")
                    land = child.state;
            }

            var boost = AddState(machine, BoostState, clips[BoostState], new Vector3(560f, -60f));
            var throwing = AddState(machine, ThrowState, clips[ThrowState], new Vector3(560f, 0f));
            var towerBase = AddState(machine, TowerBaseState, clips[TowerBaseState], new Vector3(560f, 60f));
            var towerTop = AddState(machine, TowerTopState, clips[TowerTopState], new Vector3(560f, 120f));
            var thrown = AddState(machine, ThrownState, clips[ThrownState], new Vector3(560f, 180f));

            // One-shot gestures come from any state (triggers are consumed) and return to locomotion.
            AnyTo(machine, boost, "Boost", 0.08f);
            AnyTo(machine, throwing, "Throw", 0.06f);
            AnyTo(machine, thrown, "Thrown", 0.12f);
            Exit(boost, locomotion, 0.92f);
            Exit(throwing, locomotion, 0.92f);

            // Tower poses are held while the replicated stack says so. Not from Any State: a held bool would cut the throw short.
            To(locomotion, towerBase, "TowerBase", true, 0.2f);
            To(locomotion, towerTop, "TowerTop", true, 0.2f);
            To(towerBase, locomotion, "TowerBase", false, 0.2f);
            To(towerBase, towerTop, "TowerTop", true, 0.2f);
            To(towerTop, locomotion, "TowerTop", false, 0.2f);
            To(towerTop, towerBase, "TowerBase", true, 0.2f);

            // Thrown flies until the feet are back on something.
            To(thrown, land != null ? land : locomotion, "IsJump", false, 0.1f);
            EditorUtility.SetDirty(controller);
        }

        private static void EnsureParameter(AnimatorController controller, string name, AnimatorControllerParameterType type)
        {
            foreach (var parameter in controller.parameters)
            {
                if (parameter.name == name)
                    return;
            }

            controller.AddParameter(name, type);
        }

        private static AnimatorState AddState(AnimatorStateMachine machine, string name, Motion motion, Vector3 position)
        {
            var state = machine.AddState(name, position);
            state.motion = motion;
            state.writeDefaultValues = true;
            return state;
        }

        private static void AnyTo(AnimatorStateMachine machine, AnimatorState state, string trigger, float duration)
        {
            var transition = machine.AddAnyStateTransition(state);
            transition.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            transition.hasExitTime = false;
            transition.duration = duration;
            transition.canTransitionToSelf = false;
        }

        private static void Exit(AnimatorState from, AnimatorState to, float exitTime)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = true;
            transition.exitTime = exitTime;
            transition.duration = 0.12f;
        }

        private static void To(AnimatorState from, AnimatorState to, string parameter, bool value, float duration)
        {
            var transition = from.AddTransition(to);
            transition.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, parameter);
            transition.hasExitTime = false;
            transition.duration = duration;
        }
    }
}
