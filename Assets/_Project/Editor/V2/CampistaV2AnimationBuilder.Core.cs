using System;
using System.Collections.Generic;
using BetterTogether.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// Machinery of the V2 camper animations: a pose description (humanoid muscles + body height, tilt and squash), cartoon
    /// interpolation between key poses (snaps, holds, overshoots, slow-ins), cycles written as functions of the phase, and a
    /// finishing pass on the real model that puts the lowest point of the mesh on the ground every frame and keeps the planted
    /// feet still. The clip tables live in CampistaV2AnimationBuilder.cs.
    /// </summary>
    public static partial class CampistaV2AnimationBuilder
    {
        private const string ModelPath = "Assets/_Project/Models/V2/CampistaFinal/CampistaFinal.fbx";
        public const string OutputFolder = "Assets/_Project/Models/V2/CampistaFinal/AnimacionesV2/";
        public const string ControllerPath = OutputFolder + "CampistaV2.controller";
        private const string MaskPath = OutputFolder + "CampistaV2_Brazos.mask";
        private const float Fps = 24f;        // timing grid of the keys (frames at 24, as in the shorts)
        private const float SampleRate = 30f; // frames written to the clips
        private const int Left = 0, Right = 1;

        // Rest pose of the camper (hunched old man, measured on the model). Every muscle a pose leaves alone stays here.
        private static readonly Dictionary<string, float> Rest = new()
        {
            ["Spine Front-Back"] = 0f, ["Spine Left-Right"] = 0f, ["Spine Twist Left-Right"] = 0f,
            ["Chest Front-Back"] = 0f, ["Chest Left-Right"] = 0f, ["Chest Twist Left-Right"] = 0f,
            ["UpperChest Front-Back"] = -0.49f, ["UpperChest Left-Right"] = 0f, ["UpperChest Twist Left-Right"] = 0f,
            ["Neck Nod Down-Up"] = -0.38f, ["Neck Tilt Left-Right"] = 0f, ["Neck Turn Left-Right"] = 0f,
            ["Head Nod Down-Up"] = 0f, ["Head Tilt Left-Right"] = 0f, ["Head Turn Left-Right"] = 0f,
            ["Jaw Close"] = 0f,
            ["Left Upper Leg Front-Back"] = 0.34f, ["Left Upper Leg In-Out"] = 0.05f, ["Left Upper Leg Twist In-Out"] = -0.05f,
            ["Left Lower Leg Stretch"] = 1f, ["Left Lower Leg Twist In-Out"] = 0.09f, ["Left Foot Up-Down"] = 0.26f,
            ["Left Foot Twist In-Out"] = -0.15f, ["Left Toes Up-Down"] = 0f,
            ["Right Upper Leg Front-Back"] = 0.34f, ["Right Upper Leg In-Out"] = 0.05f, ["Right Upper Leg Twist In-Out"] = -0.05f,
            ["Right Lower Leg Stretch"] = 1f, ["Right Lower Leg Twist In-Out"] = 0.09f, ["Right Foot Up-Down"] = 0.26f,
            ["Right Foot Twist In-Out"] = -0.15f, ["Right Toes Up-Down"] = 0f,
            ["Left Shoulder Down-Up"] = 0f, ["Left Shoulder Front-Back"] = 0f,
            ["Left Arm Down-Up"] = -0.55f, ["Left Arm Front-Back"] = 0.2f, ["Left Arm Twist In-Out"] = -0.1f,
            ["Left Forearm Stretch"] = -0.35f, ["Left Forearm Twist In-Out"] = 0.3f, ["Left Hand Down-Up"] = 0.1f, ["Left Hand In-Out"] = 0.04f,
            ["Right Shoulder Down-Up"] = 0f, ["Right Shoulder Front-Back"] = 0f,
            ["Right Arm Down-Up"] = -0.55f, ["Right Arm Front-Back"] = 0.2f, ["Right Arm Twist In-Out"] = -0.1f,
            ["Right Forearm Stretch"] = -0.35f, ["Right Forearm Twist In-Out"] = 0.3f, ["Right Hand Down-Up"] = 0.1f, ["Right Hand In-Out"] = 0.04f,
        };

        private static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };
        private const float RestRootY = 0.95f, RestRootZ = 0.02f;
        private static readonly Quaternion RestRootQ = new Quaternion(0.02f, 0f, 0f, 1f).normalized;

        // ---------------------------------------------------------------- pose

        /// <summary>
        /// One pose: humanoid muscles (Unity muscle space, -1..1) plus what the finishing pass adds on top of the grounded body:
        /// Lift (metres in the air), Squash (+ stretch, - squash, applied by CampistaV2Animator), body Pitch/Roll/Yaw (degrees;
        /// pitch -90 = lying on the back), Fwd (metres the body drifts forward) and Free (1 = the feet are not kept planted).
        /// Methods change the pose and return it, so poses read as one line.
        /// </summary>
        private sealed class P
        {
            public readonly Dictionary<string, float> M;
            public float Lift, Squash, Pitch, Roll, Yaw, Fwd, Free;

            public P() => M = new Dictionary<string, float>(Rest);

            private P(P o)
            {
                M = new Dictionary<string, float>(o.M);
                Lift = o.Lift; Squash = o.Squash; Pitch = o.Pitch; Roll = o.Roll; Yaw = o.Yaw; Fwd = o.Fwd; Free = o.Free;
            }

            public P C() => new(this);

            public float this[string muscle]
            {
                get => M.TryGetValue(muscle, out var v) ? v : 0f;
                set => M[muscle] = value;
            }

            public static P Lerp(P a, P b, float w)
            {
                var r = a.C();
                foreach (var kv in b.M)
                    r.M[kv.Key] = Mathf.LerpUnclamped(a[kv.Key], kv.Value, w);
                foreach (var kv in a.M)
                {
                    if (!b.M.ContainsKey(kv.Key))
                        r.M[kv.Key] = Mathf.LerpUnclamped(kv.Value, 0f, w);
                }

                r.Lift = Mathf.LerpUnclamped(a.Lift, b.Lift, w);
                r.Squash = Mathf.LerpUnclamped(a.Squash, b.Squash, w);
                r.Pitch = Mathf.LerpUnclamped(a.Pitch, b.Pitch, w);
                r.Roll = Mathf.LerpUnclamped(a.Roll, b.Roll, w);
                r.Yaw = Mathf.LerpUnclamped(a.Yaw, b.Yaw, w);
                r.Fwd = Mathf.LerpUnclamped(a.Fwd, b.Fwd, w);
                r.Free = Mathf.Lerp(a.Free, b.Free, w);
                return r;
            }

            private static string S(int side) => side == Left ? "Left" : "Right";

            /// <summary>Bend of the whole back (+ forward), spread over spine, chest and upper chest; side lean and twist the same way.</summary>
            public P Lean(float forward, float side = 0f, float twist = 0f)
            {
                this["Spine Front-Back"] += forward; this["Chest Front-Back"] += forward; this["UpperChest Front-Back"] += forward * 0.5f;
                this["Spine Left-Right"] += side; this["Chest Left-Right"] += side; this["UpperChest Left-Right"] += side * 0.5f;
                this["Spine Twist Left-Right"] += twist; this["Chest Twist Left-Right"] += twist; this["UpperChest Twist Left-Right"] += twist * 0.5f;
                return this;
            }

            /// <summary>Head on top of the neck (+ nod = chin up), tilt and turn.</summary>
            public P Head(float nod, float tilt = 0f, float turn = 0f)
            {
                this["Neck Nod Down-Up"] += nod * 0.5f; this["Head Nod Down-Up"] += nod;
                this["Neck Tilt Left-Right"] += tilt * 0.5f; this["Head Tilt Left-Right"] += tilt;
                this["Neck Turn Left-Right"] += turn * 0.5f; this["Head Turn Left-Right"] += turn;
                return this;
            }

            public P Jaw(float open) { this["Jaw Close"] = -open; return this; }

            /// <summary>Arm: up (-0.55 hanging, 0 forward-down, 1 over the head), fwd (+ in front, 0.2 hanging, - behind), elbow (1 straight, -1 folded).</summary>
            public P Arm(int side, float up, float fwd, float elbow, float twist = float.NaN)
            {
                // Measured on this avatar: Front-Back + swings the arm back, and Down-Up 0 already points the arm forward-down,
                // so "in front" maps to a little Front-Back toward the chest (rest 0.2 = hanging).
                this[S(side) + " Arm Down-Up"] = up; this[S(side) + " Arm Front-Back"] = 0.2f - (fwd - 0.2f) * 0.75f; this[S(side) + " Forearm Stretch"] = elbow;
                if (!float.IsNaN(twist))
                    this[S(side) + " Arm Twist In-Out"] = twist;
                return this;
            }

            public P Arms(float up, float fwd, float elbow) => Arm(Left, up, fwd, elbow).Arm(Right, up, fwd, elbow);

            public P Shoulders(float up, float fwd = 0f)
            {
                this["Left Shoulder Down-Up"] = up; this["Right Shoulder Down-Up"] = up;
                this["Left Shoulder Front-Back"] = fwd; this["Right Shoulder Front-Back"] = fwd;
                return this;
            }

            public P Shoulder(int side, float up, float fwd = 0f)
            {
                this[S(side) + " Shoulder Down-Up"] = up; this[S(side) + " Shoulder Front-Back"] = fwd;
                return this;
            }

            /// <summary>Wrist: + bends the hand up (back of the hand), - down; inOut turns it sideways.</summary>
            public P Hand(int side, float down, float inOut = 0.04f, float forearmTwist = float.NaN)
            {
                this[S(side) + " Hand Down-Up"] = down; this[S(side) + " Hand In-Out"] = inOut;
                if (!float.IsNaN(forearmTwist))
                    this[S(side) + " Forearm Twist In-Out"] = forearmTwist;
                return this;
            }

            /// <summary>Leg, absolute: thigh (+ forward, rest 0.34), knee (1 straight, -1 folded), foot (+ toes up, rest 0.26), spread (+ out).</summary>
            public P Leg(int side, float thigh, float knee, float foot, float spread = float.NaN)
            {
                // Measured on this avatar: Upper Leg Front-Back + swings the leg back and Foot Up-Down + points the toes down, so
                // both are mirrored around their rest values (0.34 and 0.26) to read "+ forward" and "+ toes up".
                this[S(side) + " Upper Leg Front-Back"] = 0.68f - thigh; this[S(side) + " Lower Leg Stretch"] = knee; this[S(side) + " Foot Up-Down"] = 0.52f - foot;
                if (!float.IsNaN(spread))
                    this[S(side) + " Upper Leg In-Out"] = spread;
                return this;
            }

            /// <summary>Both knees bent by c (0 standing, 1 deep squat), thighs and ankles following so the feet stay flat.</summary>
            public P Crouch(float c)
            {
                foreach (var s in new[] { Left, Right })
                {
                    this[S(s) + " Upper Leg Front-Back"] -= c * 0.75f;
                    this[S(s) + " Lower Leg Stretch"] -= c * 1.5f;
                    this[S(s) + " Foot Up-Down"] -= c * 0.45f;
                }

                return this;
            }

            /// <summary>Feet apart (+) or together (-).</summary>
            public P Wide(float w)
            {
                this["Left Upper Leg In-Out"] += w; this["Right Upper Leg In-Out"] += w;
                return this;
            }

            /// <summary>Fingers curled into a fist (1) or relaxed (0).</summary>
            public P Fist(int side, float closed)
            {
                foreach (var f in Fingers)
                {
                    var curl = f == "Thumb" ? Mathf.Lerp(0.2f, -0.5f, closed) : Mathf.Lerp(0.2f, -1f, closed);
                    for (var j = 1; j <= 3; j++)
                        this[$"{S(side)}Hand.{f}.{j} Stretched"] = curl;
                    this[$"{S(side)}Hand.{f}.Spread"] = Mathf.Lerp(0f, -0.4f, closed);
                }

                return this;
            }

            /// <summary>Fingers stretched and spread wide (1): cartoon "jazz hands" of panic and surprise.</summary>
            public P Splay(int side, float open)
            {
                foreach (var f in Fingers)
                {
                    for (var j = 1; j <= 3; j++)
                        this[$"{S(side)}Hand.{f}.{j} Stretched"] = Mathf.Lerp(0.2f, 1f, open);
                    this[$"{S(side)}Hand.{f}.Spread"] = Mathf.Lerp(0f, 1f, open);
                }

                return this;
            }

            public P Fists(float c) => Fist(Left, c).Fist(Right, c);
            public P Splays(float o) => Splay(Left, o).Splay(Right, o);

            public P Up(float metres) { Lift = metres; return this; }
            public P Sq(float squash) { Squash = squash; return this; }
            public P Tilt(float pitch, float roll = 0f, float yaw = 0f) { Pitch = pitch; Roll = roll; Yaw = yaw; return this; }
            public P Ahead(float metres) { Fwd = metres; return this; }
            public P Loose() { Free = 1f; return this; }
        }

        // ---------------------------------------------------------------- timing

        /// <summary>How a key is reached: Smooth (in-out), Snap (fast out, cartoon accent), Slow (accelerates into it), Over (overshoots and settles), Hold (pops on the key), Linear.</summary>
        private enum E { Smooth, Snap, Slow, Over, Hold, Linear }

        private readonly struct Key
        {
            public readonly float Time;
            public readonly P Pose;
            public readonly E Ease;

            public Key(float frame, P pose, E ease)
            {
                Time = frame / Fps;
                Pose = pose;
                Ease = ease;
            }
        }

        private static Key K(float frame, P pose, E ease = E.Smooth) => new(frame, pose, ease);

        private static float Ease(E e, float t)
        {
            switch (e)
            {
                case E.Smooth: return t * t * (3f - 2f * t);
                case E.Snap: return 1f - (1f - t) * (1f - t) * (1f - t);
                case E.Slow: return t * t * t;
                case E.Over:
                    const float c1 = 2.2f, c3 = c1 + 1f;
                    return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
                case E.Hold: return t < 1f ? 0f : 1f;
                default: return t;
            }
        }

        /// <summary>Pose at <paramref name="time"/> seconds from a list of keys (frames at 24 fps, in order).</summary>
        private static P Keyed(Key[] keys, float time)
        {
            if (time <= keys[0].Time)
                return keys[0].Pose.C();
            for (var i = 1; i < keys.Length; i++)
            {
                if (time > keys[i].Time)
                    continue;
                var a = keys[i - 1];
                var b = keys[i];
                var span = Mathf.Max(1e-4f, b.Time - a.Time);
                return P.Lerp(a.Pose, b.Pose, Ease(b.Ease, (time - a.Time) / span));
            }

            return keys[^1].Pose.C();
        }

        // ---------------------------------------------------------------- clip specs

        private sealed class Spec
        {
            public string Name;
            public float Length;
            public bool Loop;
            public Func<float, P> At;          // seconds → pose
            public bool Plant = true;          // keep the feet still (actions); off for in-place locomotion
            public bool Locomotion;            // measure the ground speed of the planted foot
            public float Push = DefaultPush;   // how far every pose is pushed away from the rest pose (cartoon exaggeration)
            public readonly List<Action<float, P>> Mods = new();
        }

        private static Spec Keys(string name, bool loop, params Key[] keys) => new()
        {
            Name = name, Loop = loop, Length = keys[^1].Time, At = t => Keyed(keys, t),
        };

        private static Spec Cycle(string name, float length, Func<float, P> atPhase, bool plant = false, bool locomotion = false) => new()
        {
            Name = name, Loop = true, Length = length, At = t => atPhase(t / length), Plant = plant, Locomotion = locomotion,
        };

        /// <summary>Adds a shake to some muscles between two frames (24 fps): strain, fury, a dazed head.</summary>
        private static Spec Shake(this Spec spec, float fromFrame, float toFrame, float amplitude, float hz, params string[] muscles)
        {
            var from = fromFrame / Fps;
            var to = toFrame / Fps;
            spec.Mods.Add((t, p) =>
            {
                if (t < from || t > to)
                    return;
                var fade = Mathf.Clamp01(Mathf.Min(t - from, to - t) / 0.06f);
                for (var i = 0; i < muscles.Length; i++)
                {
                    var phase = t * hz * Mathf.PI * 2f + i * 1.7f;
                    p[muscles[i]] += (Mathf.Sin(phase) + 0.5f * Mathf.Sin(phase * 2.3f + 0.4f)) / 1.5f * amplitude * fade;
                }
            });
            return spec;
        }

        private static float Wave(float phase, float offset = 0f) => Mathf.Sin((phase + offset) * Mathf.PI * 2f);

        // ---------------------------------------------------------------- writing

        private sealed class Rig : IDisposable
        {
            public GameObject Instance;
            public Animator Animator;
            public Transform[] Feet;
            public SkinnedMeshRenderer[] Skins;
            public readonly Mesh Baked = new();
            public readonly List<Vector3> Vertices = new();
            public float GroundRef, PerY;
            public Vector3 PerX, PerZ;
            public Vector3[] RestFeet;
            public float RestFootY;

            public void Dispose()
            {
                Object.DestroyImmediate(Baked);
                Object.DestroyImmediate(Instance);
            }

            public float Lowest()
            {
                var y = float.MaxValue;
                foreach (var skin in Skins)
                {
                    if (!skin.gameObject.activeInHierarchy)
                        continue;
                    skin.BakeMesh(Baked, true);
                    Baked.GetVertices(Vertices);
                    var m = skin.transform.localToWorldMatrix;
                    foreach (var v in Vertices)
                        y = Mathf.Min(y, m.MultiplyPoint3x4(v).y);
                }

                return y;
            }
        }

        private static Rig OpenRig()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var instance = Object.Instantiate(prefab);
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var animator = instance.GetComponent<Animator>();
            var rig = new Rig
            {
                Instance = instance,
                Animator = animator,
                Feet = new[] { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) },
                Skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>(),
            };

            // Calibration on the rest pose: where the ground is, and how far a unit of RootT moves the body.
            var probe = new Spec { Name = "probe", Length = 1f, At = _ => new P() };
            var clip = Raw(probe, out _, out _, out _);
            clip.SampleAnimation(instance, 0f);
            rig.GroundRef = rig.Lowest();
            rig.RestFeet = new[] { rig.Feet[0].position, rig.Feet[1].position };
            rig.RestFootY = Mathf.Min(rig.RestFeet[0].y, rig.RestFeet[1].y);
            Vector3 Moved(string property)
            {
                var binding = Bind(property);
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                var shifted = new AnimationCurve();
                foreach (var key in curve.keys)
                    shifted.AddKey(new Keyframe(key.time, key.value + 0.1f));
                AnimationUtility.SetEditorCurve(clip, binding, shifted);
                clip.SampleAnimation(instance, 0f);
                var moved = (rig.Feet[0].position - rig.RestFeet[0]) / 0.1f;
                AnimationUtility.SetEditorCurve(clip, binding, curve);
                return moved;
            }

            rig.PerY = Moved("RootT.y").y;
            rig.PerX = Moved("RootT.x");
            rig.PerZ = Moved("RootT.z");
            Object.DestroyImmediate(clip);
            return rig;
        }

        private static EditorCurveBinding Bind(string property) => EditorCurveBinding.FloatCurve("", typeof(Animator), property);

        private static AnimationCurve Linear(float[] values)
        {
            var keys = new Keyframe[values.Length];
            for (var i = 0; i < values.Length; i++)
                keys[i] = new Keyframe(i / SampleRate, values[i]);
            var curve = new AnimationCurve(keys);
            for (var i = 0; i < keys.Length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }

            return curve;
        }

        // Exaggeration of the whole set: muscles pushed away from rest, squash and air grown. One knob for "more cartoon".
        private const float DefaultPush = 1.3f;
        private const float SquashGain = 1.8f;
        private const float LiftGain = 1.45f;

        private static void Exaggerate(P p, float push)
        {
            if (push != 1f)
            {
                var keys = new List<string>(p.M.Keys);
                foreach (var key in keys)
                {
                    var rest = Rest.TryGetValue(key, out var r) ? r : 0f;
                    // Fingers stay as keyed: pushed, a relaxed hand reads as a claw.
                    if (key.Contains("Hand."))
                        continue;
                    p.M[key] = rest + (p.M[key] - rest) * push;
                }
            }

            p.Squash *= SquashGain;
            p.Lift *= LiftGain;
        }

        /// <summary>Samples the spec into a clip with the body at its rest height; the finishing pass fixes the root afterwards.</summary>
        private static AnimationClip Raw(Spec spec, out P[] poses, out float[] rootY, out int frames)
        {
            frames = Mathf.Max(1, Mathf.RoundToInt(spec.Length * SampleRate));
            poses = new P[frames + 1];
            for (var i = 0; i <= frames; i++)
            {
                var t = spec.Loop && i == frames ? 0f : i / SampleRate;
                var p = spec.At(Mathf.Min(t, spec.Length));
                foreach (var mod in spec.Mods)
                    mod(t, p);
                Exaggerate(p, spec.Push);
                poses[i] = p;
            }

            var clip = new AnimationClip { frameRate = SampleRate };
            var values = new float[frames + 1];
            var names = new HashSet<string>();
            foreach (var p in poses)
                names.UnionWith(p.M.Keys);
            foreach (var name in names)
            {
                for (var i = 0; i <= frames; i++)
                    values[i] = Mathf.Clamp(poses[i][name], -1f, 1f);
                AnimationUtility.SetEditorCurve(clip, Bind(name), Linear(values));
            }

            for (var i = 0; i <= frames; i++)
                values[i] = poses[i].Squash;
            AnimationUtility.SetEditorCurve(clip, Bind("Squash"), Linear(values));

            var qx = new float[frames + 1];
            var qy = new float[frames + 1];
            var qz = new float[frames + 1];
            var qw = new float[frames + 1];
            var last = RestRootQ;
            for (var i = 0; i <= frames; i++)
            {
                var q = RestRootQ * Quaternion.Euler(poses[i].Pitch, poses[i].Yaw, poses[i].Roll);
                if (Quaternion.Dot(q, last) < 0f)
                    q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                last = q;
                qx[i] = q.x; qy[i] = q.y; qz[i] = q.z; qw[i] = q.w;
            }

            AnimationUtility.SetEditorCurve(clip, Bind("RootQ.x"), Linear(qx));
            AnimationUtility.SetEditorCurve(clip, Bind("RootQ.y"), Linear(qy));
            AnimationUtility.SetEditorCurve(clip, Bind("RootQ.z"), Linear(qz));
            AnimationUtility.SetEditorCurve(clip, Bind("RootQ.w"), Linear(qw));

            rootY = new float[frames + 1];
            var rootX = new float[frames + 1];
            var rootZ = new float[frames + 1];
            for (var i = 0; i <= frames; i++)
            {
                rootY[i] = RestRootY;
                rootZ[i] = RestRootZ;
            }

            AnimationUtility.SetEditorCurve(clip, Bind("RootT.x"), Linear(rootX));
            AnimationUtility.SetEditorCurve(clip, Bind("RootT.y"), Linear(rootY));
            AnimationUtility.SetEditorCurve(clip, Bind("RootT.z"), Linear(rootZ));

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = spec.Loop;
            settings.stopTime = frames / SampleRate;
            // Everything is pose: the camper's root never moves from a clip (the code moves him).
            settings.loopBlendOrientation = true;
            settings.loopBlendPositionY = true;
            settings.loopBlendPositionXZ = true;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionY = true;
            settings.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        /// <summary>
        /// Builds a clip and finishes it on the model: the lowest point of the mesh on the ground every frame (then Lift on top),
        /// and in actions the feet kept where they stand (weighted by how close each is to the ground), so leans, kicks and
        /// stomps do not skate. Returns the ground speed of the planted foot for locomotion (m/s at speed 1), else 0.
        /// </summary>
        private static AnimationClip Build(Rig rig, Spec spec, out float groundSpeed)
        {
            var clip = Raw(spec, out var poses, out var rootY, out var frames);
            var rootX = new float[frames + 1];
            var rootZ = new float[frames + 1];
            for (var i = 0; i <= frames; i++)
                rootZ[i] = RestRootZ;

            for (var pass = 0; pass < 3; pass++)
            {
                var lastOffset = Vector3.zero;
                for (var i = 0; i <= frames; i++)
                {
                    clip.SampleAnimation(rig.Instance, i / SampleRate);
                    rootY[i] += (rig.GroundRef - rig.Lowest()) / rig.PerY;
                    if (!spec.Plant)
                        continue;

                    // Planted feet: weight 1 on the ground, 0 from 5 cm up. The body slides so the weighted feet sit at rest.
                    var offset = Vector3.zero;
                    var weight = 0f;
                    for (var f = 0; f < 2; f++)
                    {
                        var foot = rig.Feet[f].position;
                        var w = Mathf.Clamp01(1f - (foot.y - rig.RestFootY) / 0.05f);
                        offset += (foot - rig.RestFeet[f]) * w;
                        weight += w;
                    }

                    if (poses[i].Free > 0.5f || weight < 0.15f)
                        offset = lastOffset;
                    else
                        offset /= weight;
                    lastOffset = offset;
                    rootX[i] -= offset.x / rig.PerX.x;
                    rootZ[i] -= offset.z / rig.PerZ.z;
                }

                AnimationUtility.SetEditorCurve(clip, Bind("RootT.y"), Linear(rootY));
                AnimationUtility.SetEditorCurve(clip, Bind("RootT.x"), Linear(rootX));
                AnimationUtility.SetEditorCurve(clip, Bind("RootT.z"), Linear(rootZ));
            }

            // Air and drift on top of the grounded body.
            var finalY = (float[])rootY.Clone();
            var finalZ = (float[])rootZ.Clone();
            for (var i = 0; i <= frames; i++)
            {
                finalY[i] += poses[i].Lift / rig.PerY;
                finalZ[i] += poses[i].Fwd / rig.PerZ.z;
            }

            if (spec.Loop)
            {
                finalY[frames] = finalY[0];
                finalZ[frames] = finalZ[0];
                rootX[frames] = rootX[0];
            }

            AnimationUtility.SetEditorCurve(clip, Bind("RootT.y"), Linear(finalY));
            AnimationUtility.SetEditorCurve(clip, Bind("RootT.z"), Linear(finalZ));
            AnimationUtility.SetEditorCurve(clip, Bind("RootT.x"), Linear(rootX));

            groundSpeed = spec.Locomotion ? MeasureGroundSpeed(rig, clip, frames) : 0f;
            return clip;
        }

        /// <summary>Average backward speed of whichever foot is on the ground (in-place cycle): the body speed at which it stays still.</summary>
        private static float MeasureGroundSpeed(Rig rig, AnimationClip clip, int frames)
        {
            var sum = 0f;
            var count = 0;
            var previous = new Vector3[2];
            for (var i = 0; i <= frames; i++)
            {
                clip.SampleAnimation(rig.Instance, i / SampleRate);
                var l = rig.Feet[0].position;
                var r = rig.Feet[1].position;
                if (i > 0)
                {
                    var stance = l.y < r.y ? 0 : 1;
                    var now = stance == 0 ? l : r;
                    if (now.y - rig.RestFootY < 0.09f)
                    {
                        sum += (previous[stance].z - now.z) * SampleRate;
                        count++;
                    }
                }

                previous[0] = l;
                previous[1] = r;
            }

            return count > 0 ? Mathf.Max(0.1f, sum / count) : 1f;
        }

        private static AnimationClip Save(AnimationClip clip, string name)
        {
            var path = OutputFolder + name + ".anim";
            clip.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(clip, path);
                return clip;
            }

            EditorUtility.CopySerialized(clip, existing);
            existing.name = name;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(clip);
            return existing;
        }

        // ---------------------------------------------------------------- controller

        private static AvatarMask ArmsMask()
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, MaskPath);
            }

            for (var i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                mask.SetHumanoidBodyPartActive(part, part is AvatarMaskBodyPart.RightArm or AvatarMaskBodyPart.RightFingers);
            }

            EditorUtility.SetDirty(mask);
            return mask;
        }

        private static void BuildController(Dictionary<string, AnimationClip> c, Speeds speeds)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            while (controller.layers.Length > 0)
                controller.RemoveLayer(0);
            foreach (var p in controller.parameters)
                controller.RemoveParameter(p);
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
            {
                if (sub != null && !(sub is AnimatorController))
                    Object.DestroyImmediate(sub, true);
            }

            controller.AddParameter("Velocidad", AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter { name = "Cadencia", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter("Enojo", AnimatorControllerParameterType.Float);
            controller.AddParameter("Carga", AnimatorControllerParameterType.Int);
            controller.AddParameter("Squash", AnimatorControllerParameterType.Float);
            // Written by CampistaBot for the V1 controller; kept so it can keep writing them without warnings.
            controller.AddParameter("Movement", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsJump", AnimatorControllerParameterType.Bool);

            controller.AddLayer("Cuerpo");
            var sm = controller.layers[0].stateMachine;

            BlendTree Tree(string name, string parameter)
            {
                var tree = new BlendTree { name = name, blendParameter = parameter, blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(tree, controller);
                return tree;
            }

            // Mood trees: zany (0), angry (1), furious (2). Thresholds of the speed trees are the clips' own ground speeds.
            var idles = Tree("Reposo", "Enojo");
            idles.AddChild(c["Idle"], 0f);
            idles.AddChild(c["IdleEnojado"], 1f);
            idles.AddChild(c["IdleFurioso"], 2f);
            var walks = Tree("Andar", "Enojo");
            walks.AddChild(c["Caminar"], 0f);
            walks.AddChild(c["CaminarEnojado"], 1f);
            walks.AddChild(c["CaminarFurioso"], 2f);
            var locomotionTree = Tree(CampistaV2Animator.LocomotionState, "Velocidad");
            locomotionTree.AddChild(idles, 0f);
            locomotionTree.AddChild(walks, speeds.Walk * 0.75f);
            locomotionTree.AddChild(c["Correr"], speeds.Run);
            var carryTree = Tree(CampistaV2Animator.CarryState, "Velocidad");
            carryTree.AddChild(c["CargandoQuieto"], 0f);
            carryTree.AddChild(c["CaminarCargando"], speeds.Carry * 0.6f);

            var locomotion = State(sm, CampistaV2Animator.LocomotionState, locomotionTree, 300, 0, null);
            locomotion.speedParameter = "Cadencia";
            locomotion.speedParameterActive = true;
            sm.defaultState = locomotion;
            var carry = State(sm, CampistaV2Animator.CarryState, carryTree, 300, 120, null);
            carry.speedParameter = "Cadencia";
            carry.speedParameterActive = true;
            Go(locomotion, carry, 0.15f).AddCondition(AnimatorConditionMode.Equals, (int)CampistaCarga.Pesada, "Carga");
            Go(carry, locomotion, 0.15f).AddCondition(AnimatorConditionMode.NotEqual, (int)CampistaCarga.Pesada, "Carga");

            // Actions are played by name (CampistaV2Animator.Play); one-shots hand back on their own at the end.
            var y = -200f;
            foreach (CampistaAccion action in Enum.GetValues(typeof(CampistaAccion)))
            {
                if (action == CampistaAccion.Ninguna)
                    continue;
                var clip = c[action.ToString()];
                var loop = action is CampistaAccion.Reparar or CampistaAccion.BerrincheSuelo;
                var state = State(sm, action.ToString(), clip, 700, y += 60f, loop ? "Bucle" : "Accion");
                if (loop || action == CampistaAccion.BerrincheFinal)
                    continue;
                ExitAtEnd(state, carry, 0.1f).AddCondition(AnimatorConditionMode.Equals, (int)CampistaCarga.Pesada, "Carga");
                ExitAtEnd(state, locomotion, 0.1f).AddCondition(AnimatorConditionMode.NotEqual, (int)CampistaCarga.Pesada, "Carga");
            }

            // The final tantrum ends on the floor and stays there (end of the match).
            var final = FindState(sm, nameof(CampistaAccion.BerrincheFinal));
            ExitAtEnd(final, FindState(sm, nameof(CampistaAccion.BerrincheSuelo)), 0.1f);

            // Right arm layer: the light item held up while walking (weight set by CampistaV2Animator).
            controller.AddLayer("Brazo");
            var layers = controller.layers;
            layers[1].avatarMask = ArmsMask();
            layers[1].defaultWeight = 0f;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            controller.layers = layers;
            var armSm = controller.layers[1].stateMachine;
            armSm.defaultState = State(armSm, "SostenerLigero", c["SostenerLigero"], 300, 0, null);
            EditorUtility.SetDirty(controller);
        }

        private struct Speeds
        {
            public float Walk, Angry, Furious, Run, Carry;
        }

        private static AnimatorState State(AnimatorStateMachine sm, string name, Motion motion, float x, float y, string tag)
        {
            var state = sm.AddState(name, new Vector3(x, y));
            state.motion = motion;
            state.writeDefaultValues = false;
            if (tag != null)
                state.tag = tag;
            return state;
        }

        private static AnimatorState FindState(AnimatorStateMachine sm, string name)
        {
            foreach (var child in sm.states)
            {
                if (child.state.name == name)
                    return child.state;
            }

            return null;
        }

        private static AnimatorStateTransition Go(AnimatorState from, AnimatorState to, float duration)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            return t;
        }

        private static AnimatorStateTransition ExitAtEnd(AnimatorState from, AnimatorState to, float duration)
        {
            var length = from.motion is AnimationClip clip ? clip.length : 1f;
            var t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = Mathf.Clamp01(1f - duration / length);
            t.duration = duration;
            t.hasFixedDuration = true;
            return t;
        }
    }
}
