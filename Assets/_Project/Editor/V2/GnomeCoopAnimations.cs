using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// Builds every gnome animation from key poses and wires the whole GnomeController graph. Poses are written in
    /// character space (directions for arms and legs, lean angles, hip drop as a fraction of the height) and solved on a
    /// temporary copy of the model, with two-bone IK keeping planted feet where the idle puts them. Only the mixamo deform
    /// bones are keyed. Keys can hold (freeze the pose) and snap (arrive in a straight line) or step (jump to the pose), so
    /// the timing has the contrast that makes a cartoon gag land. Idempotent: run it again after changing a pose.
    /// Repertoire and controller graph: GnomeCoopAnimations.Cartoon.cs.
    /// </summary>
    public static partial class GnomeCoopAnimations
    {
        private const string ModelPath = "Assets/_Project/Models/gnomo1.fbx";
        private const string IdlePath = "Assets/_Project/Models/GnomoAnimation/gnomo1_idle.fbx";
        private const string ControllerPath = "Assets/_Project/Models/GnomoAnimation/GnomeController.controller";
        private const string OutputFolder = "Assets/_Project/Models/GnomoAnimation/V2";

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
            public float HeadGrow;      // head scale above normal (0.35 = 1.35x): the classic take
            public float ArmStretch;    // arms longer than normal (0.5 = 1.5x), rubber hose
            public float LegStretch;    // legs longer than normal
            public float KneeOut;       // planted knees bend outward (positive) or inward (negative), mirrored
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

            /// <summary>The same pose seen in a mirror: sides swapped, sideways values negated.</summary>
            public Pose Mirrored()
            {
                var m = this;
                m.Roll = -Roll;
                m.Yaw = -Yaw;
                m.Shift = -Shift;
                m.HeadRoll = -HeadRoll;
                m.HeadYaw = -HeadYaw;
                m.LeftArm = RightArm;
                m.RightArm = LeftArm;
                m.LeftFore = RightFore;
                m.RightFore = LeftFore;
                m.LeftThigh = RightThigh;
                m.RightThigh = LeftThigh;
                m.LeftShin = RightShin;
                m.RightShin = LeftShin;
                m.LeftFoot = RightFoot;
                m.RightFoot = LeftFoot;
                m.LeftToe = RightToe;
                m.RightToe = LeftToe;
                return m;
            }
        }

        /// <summary>
        /// How the curve arrives at a key: eased, in a straight line (a snap), jumping to it (a cut), or a hit: arrives in a
        /// straight line past the pose (15 % overshoot) and settles on it with a cut 0.033 s later.
        /// </summary>
        private enum Ease { Smooth, Snap, Step, Hit }

        private const float HitOvershoot = 0.15f;
        private const float HitSettle = 1f / 30f;

        private struct Key
        {
            public float Time;
            public Pose Pose;
            public float Hold;  // seconds the pose stays frozen after the key
            public Ease Ease;

            public Key(float time, Pose pose, float hold = 0f, Ease ease = Ease.Smooth)
            {
                Time = time;
                Pose = pose;
                Hold = hold;
                Ease = ease;
            }
        }

        private sealed class Rig
        {
            public Transform Root, Hips, Spine, Spine1, Spine2, Neck, Head;
            public Transform LeftArm, LeftFore, LeftHand, RightArm, RightFore, RightHand;
            public Transform LeftUp, LeftLeg, LeftFoot, LeftToe, RightUp, RightLeg, RightFoot, RightToe;
            public readonly List<Transform> Bones = new();
            public readonly List<(Vector3 position, Quaternion rotation)> Rest = new();
            public readonly Dictionary<Transform, int> Index = new();
            public Vector3 Forward, Right, Up = Vector3.up;
            public float Height;
            public float LegLength;
            public int HipsUpAxis;
            public Vector3 HipsScale, HeadScale;
            public Vector3 LeftFootRest, RightFootRest;
            public Quaternion LeftFootRotation, RightFootRotation;

            public Vector3 RestPosition(Transform bone) => Rest[Index[bone]].position;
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
                var clips = BuildRepertoire(rig);
                WireGraph(clips);
                EnsureCuesOnPrefab();
                AssetDatabase.SaveAssets();
                Debug.Log($"[GnomeCoopAnimations] {clips.Count} clips, height {rig.Height:0.000} m, legs {rig.LegLength / rig.Height:0.00} of the height.");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private const string GnomePrefabPath = "Assets/_Project/Prefabs/Gnome.prefab";
        // The network gnome gets the cartoon reactions (presentation only; Kickable already shows the dizzy stars).
        private static void EnsureCuesOnPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(GnomePrefabPath);
            try
            {
                if (root.TryGetComponent<BetterTogether.Player.GnomeCartoonCues>(out _))
                    return;
                root.AddComponent<BetterTogether.Player.GnomeCartoonCues>();
                PrefabUtility.SaveAsPrefabAsset(root, GnomePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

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
                rig.Index[t] = rig.Bones.Count;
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
            rig.HeadScale = rig.Head.localScale;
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
            rig.Head.localScale = rig.HeadScale;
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

        // Rubber hose: the child joints slide away along the bone, so the skin between them stretches without shearing.
        private static void Stretch(Rig rig, Transform child, float amount)
        {
            if (Mathf.Abs(amount) > 0.001f)
                child.localPosition = rig.RestPosition(child) * (1f + amount);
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
            rig.Head.localScale = rig.HeadScale * (1f + pose.HeadGrow);

            Stretch(rig, rig.LeftFore, pose.ArmStretch);
            Stretch(rig, rig.LeftHand, pose.ArmStretch);
            Stretch(rig, rig.RightFore, pose.ArmStretch);
            Stretch(rig, rig.RightHand, pose.ArmStretch);
            Stretch(rig, rig.LeftLeg, pose.LegStretch);
            Stretch(rig, rig.LeftFoot, pose.LegStretch);
            Stretch(rig, rig.RightLeg, pose.LegStretch);
            Stretch(rig, rig.RightFoot, pose.LegStretch);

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
                Quaternion.AngleAxis(pose.LeftToe, rig.Right) * rig.LeftFootRotation, rig.Forward - rig.Right * pose.KneeOut, true);
            ApplyLeg(rig, rig.RightUp, rig.RightLeg, rig.RightFoot, pose.RightThigh, pose.RightShin, rig.RightFootRest + Offset(rig, pose.RightFoot, false),
                Quaternion.AngleAxis(pose.RightToe, rig.Right) * rig.RightFootRotation, rig.Forward + rig.Right * pose.KneeOut, false);
            KeepHeadRigid(rig, pose.HeadGrow);
        }

        // The hips squash is not uniform; inherited through a turned head it would shear the hat. Undo it along the
        // head's own axes so the hat stays a rigid cone and the squash is taken by the body and the beard.
        private static void KeepHeadRigid(Rig rig, float grow)
        {
            var squash = new Vector3(rig.Hips.localScale.x / rig.HipsScale.x, rig.Hips.localScale.y / rig.HipsScale.y, rig.Hips.localScale.z / rig.HipsScale.z);
            var toHips = Quaternion.Inverse(rig.Hips.rotation) * rig.Head.rotation;
            var scale = rig.HeadScale * (1f + grow);
            for (var axis = 0; axis < 3; axis++)
            {
                var direction = Vector3.zero;
                direction[axis] = 1f;
                var stretched = Vector3.Scale(toHips * direction, squash).magnitude;
                scale[axis] /= Mathf.Max(stretched, 0.01f);
            }

            rig.Head.localScale = scale;
        }

        private static void ApplyArm(Rig rig, Transform arm, Transform fore, Transform hand, Vector3 armDirection, Vector3 foreDirection, bool left)
        {
            if (armDirection != Vector3.zero)
                Aim(arm, fore, World(rig, armDirection, left));
            if (foreDirection != Vector3.zero)
                Aim(fore, hand, World(rig, foreDirection, left));
        }

        private static void ApplyLeg(Rig rig, Transform up, Transform leg, Transform foot, Vector3 thigh, Vector3 shin, Vector3 footRest,
            Quaternion footRotation, Vector3 pole, bool left)
        {
            if (thigh == Vector3.zero)
            {
                SolveLeg(up, leg, foot, footRest, pole);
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

        private struct Sample
        {
            public float Time;
            public Pose Pose;
            public Ease Ease;
            public bool HoldEnd;
        }

        // Keys with a hold become two samples (start and end of the freeze); the segment between them is flat. A hit becomes
        // an overshoot sample reached in a straight line, then the pose itself one cut later.
        private static List<Sample> Expand(Key[] keys)
        {
            var samples = new List<Sample>();
            var previous = keys.Length > 0 ? keys[0].Pose : default;
            foreach (var key in keys)
            {
                if (key.Ease == Ease.Hit)
                {
                    samples.Add(new Sample { Time = key.Time, Pose = Blend(previous, key.Pose, 1f + HitOvershoot), Ease = Ease.Snap });
                    samples.Add(new Sample { Time = key.Time + HitSettle, Pose = key.Pose, Ease = Ease.Step });
                    if (key.Hold > 0.001f)
                        samples.Add(new Sample { Time = key.Time + HitSettle + key.Hold, Pose = key.Pose, HoldEnd = true });
                }
                else
                {
                    samples.Add(new Sample { Time = key.Time, Pose = key.Pose, Ease = key.Ease });
                    if (key.Hold > 0.001f)
                        samples.Add(new Sample { Time = key.Time + key.Hold, Pose = key.Pose, HoldEnd = true });
                }

                previous = key.Pose;
            }

            return samples;
        }

        /// <summary>Unclamped blend of two poses (t above 1 overshoots past <paramref name="b"/>).</summary>
        private static Pose Blend(Pose a, Pose b, float t)
        {
            float F(float x, float y) => Mathf.LerpUnclamped(x, y, t);
            Vector3 V(Vector3 x, Vector3 y) => x == Vector3.zero || y == Vector3.zero ? y : Vector3.LerpUnclamped(x, y, t);
            return new Pose
            {
                Drop = F(a.Drop, b.Drop), Pitch = F(a.Pitch, b.Pitch), Roll = F(a.Roll, b.Roll), Yaw = F(a.Yaw, b.Yaw), Head = F(a.Head, b.Head),
                Squash = F(a.Squash, b.Squash), Body = F(a.Body, b.Body), Shift = F(a.Shift, b.Shift), HeadRoll = F(a.HeadRoll, b.HeadRoll),
                HeadYaw = F(a.HeadYaw, b.HeadYaw), HandFlap = F(a.HandFlap, b.HandFlap), HeadGrow = F(a.HeadGrow, b.HeadGrow),
                ArmStretch = F(a.ArmStretch, b.ArmStretch), LegStretch = F(a.LegStretch, b.LegStretch), KneeOut = F(a.KneeOut, b.KneeOut),
                LeftFoot = Vector3.LerpUnclamped(a.LeftFoot, b.LeftFoot, t), RightFoot = Vector3.LerpUnclamped(a.RightFoot, b.RightFoot, t),
                LeftToe = F(a.LeftToe, b.LeftToe), RightToe = F(a.RightToe, b.RightToe),
                LeftArm = V(a.LeftArm, b.LeftArm), LeftFore = V(a.LeftFore, b.LeftFore), RightArm = V(a.RightArm, b.RightArm),
                RightFore = V(a.RightFore, b.RightFore), LeftThigh = V(a.LeftThigh, b.LeftThigh), LeftShin = V(a.LeftShin, b.LeftShin),
                RightThigh = V(a.RightThigh, b.RightThigh), RightShin = V(a.RightShin, b.RightShin),
            };
        }

        private static AnimationClip Save(Rig rig, string name, Key[] keys, bool loop)
        {
            var samples = Expand(keys);
            var count = samples.Count;
            var bones = rig.Bones.Count;
            var rotations = new Quaternion[count, bones];
            var positions = new Vector3[count, bones];
            var hipsScale = new Vector3[count];
            var headScale = new Vector3[count];
            for (var k = 0; k < count; k++)
            {
                Apply(rig, samples[k].Pose);
                hipsScale[k] = rig.Hips.localScale;
                headScale[k] = rig.Head.localScale;
                for (var b = 0; b < bones; b++)
                {
                    var q = rig.Bones[b].localRotation;
                    // Keep consecutive keys on the same hemisphere so the curves interpolate the short way.
                    if (k > 0 && Quaternion.Dot(q, rotations[k - 1, b]) < 0f)
                        q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    rotations[k, b] = q;
                    positions[k, b] = rig.Bones[b].localPosition;
                }
            }

            Reset(rig);
            var clip = new AnimationClip { name = name, frameRate = 30f };
            for (var b = 0; b < bones; b++)
            {
                var path = AnimationUtility.CalculateTransformPath(rig.Bones[b], rig.Root);
                for (var c = 0; c < 4; c++)
                {
                    var b1 = b;
                    var c1 = c;
                    clip.SetCurve(path, typeof(Transform), "localRotation." + "xyzw"[c], Curve(samples, k => rotations[k, b1][c1]));
                }

                for (var c = 0; c < 3; c++)
                {
                    var b1 = b;
                    var c1 = c;
                    clip.SetCurve(path, typeof(Transform), "localPosition." + "xyz"[c], Curve(samples, k => positions[k, b1][c1]));
                }
            }

            var hipsPath = AnimationUtility.CalculateTransformPath(rig.Hips, rig.Root);
            var headPath = AnimationUtility.CalculateTransformPath(rig.Head, rig.Root);
            for (var c = 0; c < 3; c++)
            {
                var c1 = c;
                clip.SetCurve(hipsPath, typeof(Transform), "localScale." + "xyz"[c], Curve(samples, k => hipsScale[k][c1]));
                clip.SetCurve(headPath, typeof(Transform), "localScale." + "xyz"[c], Curve(samples, k => headScale[k][c1]));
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

        // Smooth by default; snaps arrive in a straight line, steps cut to the pose, holds stay flat.
        private static AnimationCurve Curve(List<Sample> samples, System.Func<int, float> value)
        {
            var curve = new AnimationCurve();
            for (var k = 0; k < samples.Count; k++)
                curve.AddKey(new Keyframe(samples[k].Time, value(k)));
            for (var k = 0; k < curve.length; k++)
                curve.SmoothTangents(k, 0f);
            for (var k = 1; k < samples.Count; k++)
            {
                if (samples[k].HoldEnd || samples[k].Ease == Ease.Step)
                {
                    AnimationUtility.SetKeyRightTangentMode(curve, k - 1, AnimationUtility.TangentMode.Constant);
                }
                else if (samples[k].Ease == Ease.Snap)
                {
                    AnimationUtility.SetKeyRightTangentMode(curve, k - 1, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyLeftTangentMode(curve, k, AnimationUtility.TangentMode.Linear);
                }
            }

            return curve;
        }

        // ---------------- Controller helpers ----------------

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

        private static AnimatorStateTransition Exit(AnimatorState from, AnimatorState to, float exitTime, float duration = 0.12f)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = true;
            transition.exitTime = exitTime;
            transition.duration = duration;
            return transition;
        }

        private static AnimatorStateTransition To(AnimatorState from, AnimatorState to, string parameter, bool value, float duration)
        {
            var transition = from.AddTransition(to);
            transition.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, parameter);
            transition.hasExitTime = false;
            transition.duration = duration;
            return transition;
        }

        private static AnimatorStateTransition When(AnimatorState from, AnimatorState to, string parameter, AnimatorConditionMode mode, float threshold, float duration)
        {
            var transition = from.AddTransition(to);
            transition.AddCondition(mode, threshold, parameter);
            transition.hasExitTime = false;
            transition.duration = duration;
            return transition;
        }
    }
}
