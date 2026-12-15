using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// Machinery of <see cref="CampistaFinalAnimationBuilder"/>: cartoon keys, resampling a Mixamo base with its pose layers,
    /// grounding, the upper-body mask, the Animator Controller and the runtime components the clips rely on.
    /// </summary>
    public static partial class CampistaFinalAnimationBuilder
    {
        private const string SourceFolder = "Assets/_Project/Models/CampistaAnimations/";
        private const string MixamoFolder = SourceFolder + "Mixamo/";
        private const string ModelPath = "Assets/_Project/Models/V2/CampistaFinal/CampistaFinal.fbx";
        public const string OutputFolder = "Assets/_Project/Models/V2/CampistaFinal/Animaciones/";
        public const string ControllerPath = OutputFolder + "CampistaFinal.controller";
        private const float SampleRate = 30f;

        // ---------------------------------------------------------------- transition tempo
        // One duration scale for every transition of the camper (seconds, fixed duration). The quality manual asks for
        // 0.1-0.25 s blends:
        // - Snap (0.05): the only blends under 0.1 s, two documented exceptions bound to approved clip timing: the kick's
        //   strike (8 % of its clip) and the photo's recoil step (55 ms). A 0.1 s blend would swallow both.
        // - Reaction (0.1): landing, take-off, re-jump, interact, and every hand-off between two poses that already match
        //   (a clip ending on the next one's first pose). The jump's arm snap (90 ms) still reads at 90 % weight.
        // - Brace (0.15): into a pose far from the run or the idle that must still read early: the dash's coil, the skid's
        //   brake, the lift's squat (0.05-0.08 s blends popped the feet 27-40 cm, QA 2026-12-15_0952).
        // - Recovery (0.15-0.25): back to a hub from a pose that does not match it (moving again mid-reaction, the kick's
        //   last stance, lowering the camera, dropping the load), and the slow drifts: apex, stumble, idle flourish,
        //   raising the camera.
        // Exceptions carry a one-line reason where they are used.
        private const float Snap = 0.05f;
        private const float Reaction = 0.1f;
        private const float Brace = 0.15f;
        private const float Recovery = 0.2f;

        // Landing on the move: normalized time when the impact (snap into the squat) has read and the legs may run again.
        private const float LandImpactEnd = 0.25f;
        // Normalized time of the stumble from which moving again may cut it: he is already pushing himself up.
        private const float TripUpFrom = 0.75f;

        // ---------------------------------------------------------------- cartoon keys

        // How a key is reached from the previous one, as in the gnome's builder: Smooth eases in and out, Snap arrives in a
        // straight line (a hit), Step holds the previous value and cuts on the key (one-frame pop). Two equal keys = a hold.
        private enum Ease : byte { Smooth, Snap, Step }

        private readonly struct K
        {
            public readonly float T, V;
            public readonly Ease E;
            public K(float t, float v, Ease e = Ease.Smooth) { T = t; V = v; E = e; }
        }

        private static K k(float t, float v) => new K(t, v);
        private static K snap(float t, float v) => new K(t, v, Ease.Snap);
        private static K step(float t, float v) => new K(t, v, Ease.Step);

        private static float Eval(K[] keys, float t)
        {
            if (t <= keys[0].T)
                return keys[0].V;
            for (var i = 1; i < keys.Length; i++)
            {
                if (t > keys[i].T)
                    continue;
                var a = keys[i - 1];
                var b = keys[i];
                var x = (t - a.T) / Mathf.Max(0.0001f, b.T - a.T);
                switch (b.E)
                {
                    case Ease.Snap:
                        return Mathf.Lerp(a.V, b.V, x);
                    case Ease.Step:
                        return x >= 1f ? b.V : a.V;
                    default:
                        return Mathf.Lerp(a.V, b.V, x * x * (3f - 2f * x));
                }
            }

            return keys[keys.Length - 1].V;
        }

        // The pose tables are written with "positive = forward" for arms, thighs, spine and chest (a forward bend). On this rig
        // Unity's "Front-Back" muscles move all of them backwards for positive values (measured: Spine +0.8 arches the back),
        // so they are mirrored here. "Head Nod Down-Up" keeps Unity's sense: positive looks up.
        private static float Sign(string property) =>
            property.EndsWith("Arm Front-Back") || property.EndsWith("Upper Leg Front-Back") || property == "Spine Front-Back"
            || property == "Chest Front-Back" || property == "UpperChest Front-Back" ? -1f : 1f;

        // ---------------------------------------------------------------- bases

        /// <summary>A source clip and how the new clip's normalized time maps to its seconds (cuts, holds, reversals).</summary>
        private struct Base
        {
            public AnimationClip Clip;
            public K[] Time;
            public float Amplify;
            // Amplify of the legs and feet when it differs (0 = same as Amplify): an amplified weight shift moves planted feet.
            public float LegAmplify;
        }

        /// <summary>A straight cut of a Mixamo clip, from <paramref name="from"/> to <paramref name="to"/> seconds.</summary>
        private static Base Span(string mixamo, float from, float to, float amplify = 1f) =>
            new Base { Clip = Mixamo(mixamo), Time = new[] { k(0, from), snap(1, to) }, Amplify = amplify };

        /// <summary>A Mixamo clip re-timed with cartoon keys (normalized time → source seconds).</summary>
        private static Base Warp(string mixamo, float amplify, params K[] time) =>
            new Base { Clip = Mixamo(mixamo), Time = time, Amplify = amplify };

        private static AnimationClip Mixamo(string name) => Source("Mixamo/mx_" + name + ".fbx");

        private static AnimationClip Source(string file)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(SourceFolder + file))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    return clip;
            }

            throw new System.Exception("No clip in " + SourceFolder + file);
        }

        private static bool IsMuscle(string property) =>
            !property.StartsWith("Root") && !property.StartsWith("blendShape") && !property.Contains("T.") && !property.Contains("Q.")
            && !property.Contains("Stretched") && !property.Contains("Spread");

        // ---------------------------------------------------------------- resampling

        /// <summary>
        /// Builds a clip of <paramref name="duration"/> seconds from <paramref name="b"/>: its muscles amplified around their
        /// average (twists excepted: they saturate), then <paramref name="pose"/> blended in by <paramref name="poseWeight"/>
        /// (full when null), then a blend toward <paramref name="toward"/> (a clip, optionally only the properties
        /// <paramref name="towardFilter"/> accepts) by <paramref name="towardWeight"/>, then the <paramref name="add"/> offsets.
        /// Loops get their seam blended so the last frame meets the first.
        /// </summary>
        private static AnimationClip Resample(Base b, float duration, bool loop, Dictionary<string, K[]> add = null,
            Dictionary<string, K[]> pose = null, K[] poseWeight = null, Base? toward = null, K[] towardWeight = null,
            System.Func<string, bool> towardFilter = null)
        {
            var clip = new AnimationClip { frameRate = SampleRate };
            var frames = Mathf.Max(2, Mathf.RoundToInt(duration * SampleRate));
            var times = new float[frames + 1];
            var towardTimes = new float[frames + 1];
            for (var i = 0; i <= frames; i++)
            {
                var u = i / (float)frames;
                times[i] = Mathf.Clamp(Eval(b.Time, u), 0f, b.Clip.length);
                if (toward.HasValue)
                    towardTimes[i] = Mathf.Clamp(Eval(toward.Value.Time, u), 0f, toward.Value.Clip.length);
            }

            var done = new HashSet<string>();
            var values = new float[frames + 1];
            foreach (var binding in AnimationUtility.GetCurveBindings(b.Clip))
            {
                var property = binding.propertyName;
                if (property.StartsWith("blendShape"))
                    continue;

                var source = AnimationUtility.GetEditorCurve(b.Clip, binding);
                var muscle = IsMuscle(property);
                var amplify = b.LegAmplify > 0f && (property.Contains("Leg") || property.Contains("Foot") || property.Contains("Toes")) ? b.LegAmplify : b.Amplify;
                var amplified = muscle && !Mathf.Approximately(amplify, 1f) && !property.Contains("Twist");
                var mean = 0f;
                if (amplified)
                {
                    for (var i = 0; i <= frames; i++)
                        mean += source.Evaluate(times[i]);
                    mean /= frames + 1;
                }

                K[] poseKeys = null;
                pose?.TryGetValue(property, out poseKeys);
                K[] addKeys = null;
                add?.TryGetValue(property, out addKeys);
                AnimationCurve target = null;
                if (toward.HasValue && (towardFilter == null || towardFilter(property)))
                    target = AnimationUtility.GetEditorCurve(toward.Value.Clip, binding);

                for (var i = 0; i <= frames; i++)
                {
                    var u = i / (float)frames;
                    var v = source.Evaluate(times[i]);
                    if (amplified)
                        v = mean + (v - mean) * amplify;
                    if (poseKeys != null)
                        v = Mathf.Lerp(v, Eval(poseKeys, u) * Sign(property), poseWeight != null ? Eval(poseWeight, u) : 1f);
                    if (target != null)
                        v = Mathf.Lerp(v, target.Evaluate(towardTimes[i]), Eval(towardWeight, u));
                    if (addKeys != null)
                        v += Eval(addKeys, u) * Sign(property);
                    if (muscle)
                        v = Mathf.Clamp(v, -1f, 1f);
                    values[i] = v;
                }

                if (loop && property != "RootT.x" && property != "RootT.z")
                    CloseSeam(values);
                AnimationUtility.SetEditorCurve(clip, binding, ToCurve(values, duration));
                done.Add(property);
            }

            // Muscles the source never animates but a layer needs.
            AddMissing(clip, pose, done, frames, duration, poseWeight);
            AddMissing(clip, add, done, frames, duration, null);

            var settings = AnimationUtility.GetAnimationClipSettings(b.Clip);
            settings.loopTime = loop;
            settings.startTime = 0f;
            settings.stopTime = duration;
            settings.cycleOffset = 0f;
            // Height and orientation are part of the pose (as imported); XZ stays root motion, which the camper discards.
            settings.loopBlendPositionY = true;
            settings.loopBlendOrientation = true;
            settings.loopBlendPositionXZ = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        /// <summary>
        /// Two looping clips mixed at the same normalized time, in muscle space (what a blend tree does), into one loop of
        /// the in-between length.
        /// </summary>
        private static AnimationClip Mix(AnimationClip a, AnimationClip b, float weight)
        {
            var duration = Mathf.Lerp(a.length, b.length, weight);
            var clip = new AnimationClip { frameRate = SampleRate };
            var frames = Mathf.Max(2, Mathf.RoundToInt(duration * SampleRate));
            var values = new float[frames + 1];
            foreach (var binding in AnimationUtility.GetCurveBindings(a))
            {
                var ca = AnimationUtility.GetEditorCurve(a, binding);
                var cb = AnimationUtility.GetEditorCurve(b, binding);
                for (var i = 0; i <= frames; i++)
                {
                    var u = i / (float)frames;
                    var va = ca.Evaluate(u * a.length);
                    values[i] = cb != null ? Mathf.Lerp(va, cb.Evaluate(u * b.length), weight) : va;
                }

                AnimationUtility.SetEditorCurve(clip, binding, ToCurve(values, duration));
            }

            var settings = AnimationUtility.GetAnimationClipSettings(a);
            settings.stopTime = duration;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        private static void AddMissing(AnimationClip clip, Dictionary<string, K[]> layer, HashSet<string> done, int frames, float duration, K[] weight)
        {
            if (layer == null)
                return;
            var values = new float[frames + 1];
            foreach (var pair in layer)
            {
                if (!done.Add(pair.Key))
                    continue;
                for (var i = 0; i <= frames; i++)
                {
                    var u = i / (float)frames;
                    values[i] = Eval(pair.Value, u) * Sign(pair.Key) * (weight != null ? Eval(weight, u) : 1f);
                }

                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), pair.Key), ToCurve(values, duration));
            }
        }

        // Spreads the loop's end-to-start mismatch over its last quarter, so the cycle has no pop.
        private static void CloseSeam(float[] values)
        {
            var n = values.Length - 1;
            var delta = values[0] - values[n];
            var from = Mathf.FloorToInt(n * 0.75f);
            for (var i = from; i <= n; i++)
            {
                var x = (i - from) / (float)(n - from);
                values[i] += delta * x * x * (3f - 2f * x);
            }
        }

        private static AnimationCurve ToCurve(float[] values, float duration)
        {
            var n = values.Length - 1;
            var curve = new AnimationCurve();
            for (var i = 0; i <= n; i++)
                curve.AddKey(new Keyframe(i / (float)n * duration, values[i]));
            Smooth(curve);
            return curve;
        }

        private static void Smooth(AnimationCurve curve)
        {
            for (var i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            }
        }

        // ---------------------------------------------------------------- grounding

        // Idle the grounded clips are measured against (set by Build before any grounding call).
        private static AnimationClip _groundIdle;

        private enum GroundMode { Exact, LiftOnly }

        /// <summary>
        /// Moves the body center (RootT.y) frame by frame so the lowest shoe stays on the floor: bending the legs then
        /// crouches instead of lifting the feet off the ground or pushing them into it.
        /// <paramref name="allowLift"/>: only pull up what sinks (a run's flight phases keep their height).
        /// </summary>
        /// Measured on the game's floor with the shoes' mesh (see the Feet part), not against the idle: the idle itself has
        /// to stand on the floor.
        private static AnimationClip GroundFeet(AnimationClip clip, bool allowLift = false) =>
            GroundSoles(clip, allowLift ? GroundMode.LiftOnly : GroundMode.Exact);

        /// <summary>
        /// Airborne clips: the body center is held at the idle's standing height (the CharacterController does the jump), so
        /// tucked legs rise off the ground instead of crouching the body down to it.
        /// </summary>
        private static AnimationClip FlatRoot(AnimationClip clip)
        {
            EditorCurveBinding? rootBinding = null;
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.propertyName == "RootT.y")
                    rootBinding = binding;
            }

            if (_groundIdle == null || rootBinding == null)
                return clip;
            var idleRoot = AnimationUtility.GetEditorCurve(_groundIdle, rootBinding.Value);
            var height = idleRoot != null ? idleRoot.Evaluate(0f) : 0f;
            // One key per sample frame (flat): a later GroundMesh can then lift single frames.
            var frames = Mathf.Max(2, Mathf.RoundToInt(clip.length * SampleRate));
            var flat = new AnimationCurve();
            for (var i = 0; i <= frames; i++)
                flat.AddKey(new Keyframe(clip.length * i / frames, height));
            AnimationUtility.SetEditorCurve(clip, rootBinding.Value, flat);
            return clip;
        }

        /// <summary>
        /// Like <see cref="GroundFeet"/> (lift only) but measured on the skinned mesh: lying and rolling poses rest on the belly,
        /// back or head, which the Mixamo dummy (thinner than the camper) pushes into the floor.
        /// </summary>
        /// Then the shoes are checked on the game's floor too (the mesh pass measures against the idle's lowest vertex, sampled
        /// without the prefab's model offset).
        private static AnimationClip GroundMesh(AnimationClip clip) => GroundSoles(Ground(clip, GroundMode.LiftOnly, true), GroundMode.LiftOnly);

        // Evaluated with AnimationClip.SampleAnimation on the final camper, the same humanoid evaluation the Animator does, and
        // refined over a few passes (the body center is the centre of mass, so a pose change also moves it).
        private static AnimationClip Ground(AnimationClip clip, GroundMode mode, bool mesh)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            EditorCurveBinding? rootBinding = null;
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.propertyName == "RootT.y")
                    rootBinding = binding;
            }

            if (prefab == null || _groundIdle == null || rootBinding == null)
                return clip;

            var instance = Object.Instantiate(prefab);
            instance.hideFlags = HideFlags.HideAndDontSave;
            var baked = new Mesh();
            var vertices = new List<Vector3>();
            try
            {
                var animator = instance.GetComponent<Animator>();
                var feet = new[]
                {
                    animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot),
                    animator.GetBoneTransform(HumanBodyBones.LeftToes), animator.GetBoneTransform(HumanBodyBones.RightToes),
                    // Tips of the shoes (not humanoid bones, but in the Mixamo skeleton): the toes bone alone lets the tips sink.
                    FindDeep(instance.transform, "mixamorig:LeftToe_End"), FindDeep(instance.transform, "mixamorig:RightToe_End"),
                };
                var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>();

                float Lowest(AnimationClip c, float time)
                {
                    c.SampleAnimation(instance, time);
                    var root = instance.transform.position.y;
                    var y = float.MaxValue;
                    if (mesh)
                    {
                        foreach (var skin in skins)
                        {
                            skin.BakeMesh(baked, true);
                            baked.GetVertices(vertices);
                            var t = skin.transform;
                            foreach (var v in vertices)
                                y = Mathf.Min(y, t.position.y + (t.rotation * v).y - root);
                        }

                        return y;
                    }

                    foreach (var foot in feet)
                    {
                        if (foot != null)
                            y = Mathf.Min(y, foot.position.y - root);
                    }

                    return y;
                }

                var reference = Lowest(_groundIdle, 0f);
                var curve = AnimationUtility.GetEditorCurve(clip, rootBinding.Value);

                // Lowest point per unit of RootT.y (RootT is in the avatar's normalized scale).
                var before = Lowest(clip, 0f);
                AnimationUtility.SetEditorCurve(clip, rootBinding.Value, Shifted(curve, 0.1f));
                var perUnit = (Lowest(clip, 0f) - before) / 0.1f;
                AnimationUtility.SetEditorCurve(clip, rootBinding.Value, curve);
                if (Mathf.Abs(perUnit) < 1e-4f)
                    return clip;

                for (var pass = 0; pass < 4; pass++)
                {
                    var values = new float[curve.length];
                    for (var i = 0; i < curve.length; i++)
                    {
                        var error = reference - Lowest(clip, curve[i].time);
                        values[i] = curve[i].value + (mode == GroundMode.LiftOnly ? Mathf.Max(0f, error) : error) / perUnit;
                    }

                    var grounded = new AnimationCurve();
                    for (var i = 0; i < curve.length; i++)
                        grounded.AddKey(new Keyframe(curve[i].time, values[i]));
                    Smooth(grounded);
                    curve = grounded;
                    AnimationUtility.SetEditorCurve(clip, rootBinding.Value, curve);
                }
            }
            finally
            {
                Object.DestroyImmediate(baked);
                Object.DestroyImmediate(instance);
            }

            return clip;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
                return root;
            foreach (Transform child in root)
            {
                var found = FindDeep(child, name);
                if (found != null)
                    return found;
            }

            return null;
        }

        private static AnimationCurve Shifted(AnimationCurve curve, float amount)
        {
            var shifted = new AnimationCurve(curve.keys);
            for (var i = 0; i < shifted.length; i++)
            {
                var key = shifted[i];
                key.value += amount;
                shifted.MoveKey(i, key);
            }

            return shifted;
        }

        /// <summary>Lowest point of the skinned camper over a clip, relative to the idle's (review: negative = sinks).</summary>
        public static string MeasureGround(AnimationClip clip, int samples = 24)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(OutputFolder + "Campista_Idle.anim");
            if (prefab == null || idle == null || clip == null)
                return "?";
            var instance = Object.Instantiate(prefab);
            instance.hideFlags = HideFlags.HideAndDontSave;
            var baked = new Mesh();
            var vertices = new List<Vector3>();
            try
            {
                var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>();

                float Lowest(AnimationClip c, float time)
                {
                    c.SampleAnimation(instance, time);
                    var y = float.MaxValue;
                    foreach (var skin in skins)
                    {
                        skin.BakeMesh(baked, true);
                        baked.GetVertices(vertices);
                        foreach (var v in vertices)
                            y = Mathf.Min(y, skin.transform.position.y + (skin.transform.rotation * v).y - instance.transform.position.y);
                    }

                    return y;
                }

                var reference = Lowest(idle, 0f);
                var min = float.MaxValue;
                var max = float.MinValue;
                for (var i = 0; i <= samples; i++)
                {
                    var d = Lowest(clip, clip.length * i / samples) - reference;
                    min = Mathf.Min(min, d);
                    max = Mathf.Max(max, d);
                }

                // In the model's own units and as a fraction of the head height, which is what reads on screen.
                var head = instance.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
                idle.SampleAnimation(instance, 0f);
                var height = head.position.y - instance.transform.position.y;
                return $"{clip.name}: min {min:0.000} ({min / height:P1}) max {max:0.000} ({max / height:P1})";
            }
            finally
            {
                Object.DestroyImmediate(baked);
                Object.DestroyImmediate(instance);
            }
        }

        // ---------------------------------------------------------------- assets

        private static AnimationClip Write(string name, AnimationClip clip, bool endOnIdleFeet = false, int startOnIdleFoot = -2)
        {
            var path = OutputFolder + name + ".anim";
            clip.name = name;
            // Feet planted while down and lifted clear while up (the Legs part), except in the air.
            if (LegSolved.Contains(name))
            {
                var locomotion = name is "Campista_Caminar" or "Campista_Trote" or "Campista_Correr";
                PlantFeet(clip, locomotion && GroundSpeeds.TryGetValue(name, out var speed) ? speed : 0f, locomotion);
            }

            // Clips handed back to the idle: their last frame's feet where the idle's first frame has them; or, for a clip
            // entered from the idle, its first frame's support foot (startOnIdleFoot: 0 left, 1 right) (Feet part).
            if (endOnIdleFeet)
                AlignFeet(clip, _groundIdle, true, -1);
            else if (startOnIdleFoot >= 0)
                AlignFeet(clip, _groundIdle, false, startOnIdleFoot);

            // Per-foot IK weight from the finished clip's own footing (the Feet part).
            WriteFootCurves(clip, name);
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(clip, path);
                return clip;
            }

            EditorUtility.CopySerialized(clip, existing);
            existing.name = name;
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static AvatarMask UpperBodyMask()
        {
            var path = OutputFolder + "Campista_TrenSuperior.mask";
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, path);
            }

            for (var i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                var upper = part is AvatarMaskBodyPart.Body or AvatarMaskBodyPart.Head or AvatarMaskBodyPart.LeftArm
                    or AvatarMaskBodyPart.RightArm or AvatarMaskBodyPart.LeftFingers or AvatarMaskBodyPart.RightFingers
                    or AvatarMaskBodyPart.LeftHandIK or AvatarMaskBodyPart.RightHandIK;
                mask.SetHumanoidBodyPartActive(part, upper);
            }

            EditorUtility.SetDirty(mask);
            return mask;
        }

        // The runtime presentation the clips are made for: feet, hands and look IK, and the glasses' spring.
        private static readonly string[] CamperPrefabs = { "Assets/_Project/Prefabs/Camper.prefab", "Assets/_Project/Prefabs/CampistaBot.prefab" };

        private static void EnsureRuntimeComponents()
        {
            foreach (var path in CamperPrefabs)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                    continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var changed = false;
                    if (!root.TryGetComponent<BetterTogether.Player.CamperIK>(out _))
                    {
                        root.AddComponent<BetterTogether.Player.CamperIK>();
                        changed = true;
                    }

                    if (!root.TryGetComponent<BetterTogether.Player.CamperGlassesSpring>(out _))
                    {
                        root.AddComponent<BetterTogether.Player.CamperGlassesSpring>();
                        changed = true;
                    }

                    if (changed)
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        // ---------------------------------------------------------------- controller

        private struct Clips
        {
            public AnimationClip Idle, Walk, Jog, Run, Jump, Fall, Land, Kick, Lift, Carry, Interact, Aim, Photo, Dash, Skid, Fidget,
                Trip, GetUpBack, GetUpFront;
        }

        private static void BuildController(Clips c, AvatarMask mask)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            // Start clean every run: layers, parameters and sub-assets (states, trees, transitions).
            while (controller.layers.Length > 0)
                controller.RemoveLayer(0);
            foreach (var p in controller.parameters)
                controller.RemoveParameter(p);
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
            {
                if (sub != null && !(sub is AnimatorController))
                    Object.DestroyImmediate(sub, true);
            }

            // Parameters PlayerMovement / CampistaBot already drive, plus the camper cues (CamperAnimationCues).
            controller.AddParameter("Movement", AnimatorControllerParameterType.Float);
            // Locomocion's speed multiplier: the body's real speed / the blend's natural ground speed (LocomotionCadence).
            controller.AddParameter(new AnimatorControllerParameter { name = "PasoVelocidad", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter("IsJump", AnimatorControllerParameterType.Bool);
            controller.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Kick", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Lift", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Carry", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Aim", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Photo", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Interact", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dash", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Skid", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Fidget", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Trip", AnimatorControllerParameterType.Trigger);
            // Per-foot IK weight driven by the clips' curves of the same name (1 = planted, 0 = lifted; see the Feet part).
            // CamperIK reads them in phase 6.
            controller.AddParameter(new AnimatorControllerParameter { name = LeftFootCurve, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter(new AnimatorControllerParameter { name = RightFootCurve, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

            // ----- Base layer: full body. IK pass: CamperIK plants the feet on the terrain.
            controller.AddLayer("Cuerpo");
            var layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
            var baseSm = controller.layers[0].stateMachine;
            var tree = new BlendTree { name = "Locomocion", blendParameter = "Movement", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, controller);
            tree.AddChild(c.Idle, 0f);
            // The camper is short: the walk's tiny steps only match a slow amble, so walking speed (Movement 0.5) shows the jog
            // and the walk is kept for a gentle push of the stick. LocomotionCadence's tooltips mirror these thresholds.
            tree.AddChild(c.Walk, 0.2f);
            tree.AddChild(c.Jog, 0.5f);
            tree.AddChild(c.Run, 1f);
            var locomotion = baseSm.AddState("Locomocion", new Vector3(300, 0));
            locomotion.motion = tree;
            locomotion.speedParameter = "PasoVelocidad";
            locomotion.speedParameterActive = true;
            locomotion.writeDefaultValues = false;
            baseSm.defaultState = locomotion;

            var jumpUp = State(baseSm, "Salto", c.Jump, 560, -160);
            var fall = State(baseSm, "Caida", c.Fall, 800, -80);
            var land = State(baseSm, "Aterrizaje", c.Land, 800, 60);
            var dash = State(baseSm, "Arranque", c.Dash, 40, -120);
            var skid = State(baseSm, "Derrape", c.Skid, 40, 0);
            var fidget = State(baseSm, "Impaciencia", c.Fidget, 40, 120);
            var trip = State(baseSm, "Tropezon", c.Trip, 40, 240);
            var kickState = State(baseSm, "Patada", c.Kick, 300, 220);
            var liftState = State(baseSm, "AlzarGnomo", c.Lift, 560, 220);
            // Played directly by CamperRagdoll (Animator.Play) when the body is put back on its feet.
            var upBack = State(baseSm, "LevantarseEspalda", c.GetUpBack, 300, 360);
            var upFront = State(baseSm, "LevantarseBarriga", c.GetUpFront, 560, 360);

            // Airborne. Walking off a ledge (already falling) skips the take-off; the bot sends no VerticalSpeed and
            // stays in the tuck until it lands. Order matters: the ledge goes before the jump (both need IsJump).
            // Exception: 0.3 s. The fall pose (arms up, legs pedalling) is far from any ground pose and the fall clip is slow;
            // a recovery-length blend pops against it. Nothing waits on it: it's already airborne and the landing can cut in.
            var offLedge = Cut(Go(locomotion, fall, 0.3f));
            offLedge.AddCondition(AnimatorConditionMode.If, 0, "IsJump");
            offLedge.AddCondition(AnimatorConditionMode.Less, -1f, "VerticalSpeed");
            // Take-off: the body is launched on the press, so the blend is the push-off (the clip's first snap comes after it).
            Cut(Go(locomotion, jumpUp, Reaction)).AddCondition(AnimatorConditionMode.If, 0, "IsJump");
            // The kick is the player's input: after the jump, ahead of the ground reactions.
            KickFrom(locomotion, kickState);
            // The apex: a slow drift into the flail (the landing can cut it).
            Cut(Go(jumpUp, fall, Recovery)).AddCondition(AnimatorConditionMode.Less, -0.5f, "VerticalSpeed");
            Go(jumpUp, land, Reaction).AddCondition(AnimatorConditionMode.IfNot, 0, "IsJump");
            Go(fall, land, Reaction).AddCondition(AnimatorConditionMode.IfNot, 0, "IsJump");
            // Re-jump from the landing crouch: the crouch is the anticipation.
            Go(land, jumpUp, Reaction).AddCondition(AnimatorConditionMode.If, 0, "IsJump");
            // Landing on the move: once the impact has read, the legs go back to the run (they would skate in the squat).
            CancelFrom(land, locomotion, LandImpactEnd, Recovery, "Movement", 0.3f);
            // The landing ends on the idle pose: a hand-off timed to finish with the clip.
            // Brace, not Reaction: the landing's last squat and the idle are 7.5 cm apart at the feet (3.2x pop at 0.1 s, QA no-IK).
            KeepFromKick(ExitAtEnd(land, locomotion, Brace));

            // Ground reactions: only from locomotion. The trip goes before the skid: when both fire together the gag plays
            // straight away instead of flashing a frame of skid. A stumble is a loss of balance: it eases in over a recovery
            // (its first snap, the fall, comes 0.7 s later), which also keeps the running feet from jumping into its stance.
            // All of them can be cut by the destination's own transitions (Cut): a real jump during the blend takes off at once
            // (Tropezon / Arranque / Derrape -> Salto) instead of waiting for the blend to finish.
            Cut(Go(locomotion, trip, Recovery)).AddCondition(AnimatorConditionMode.If, 0, "Trip");
            Cut(Go(locomotion, dash, Brace)).AddCondition(AnimatorConditionMode.If, 0, "Dash");
            Cut(Go(locomotion, skid, Brace)).AddCondition(AnimatorConditionMode.If, 0, "Skid");
            Cut(Go(locomotion, fidget, Recovery)).AddCondition(AnimatorConditionMode.If, 0, "Fidget");
            // Jumping cuts any reaction short (listed first: it wins over the kick and the exits below).
            foreach (var reaction in new[] { dash, skid, fidget, trip, kickState, liftState, upBack, upFront })
                Go(reaction, jumpUp, Reaction).AddCondition(AnimatorConditionMode.If, 0, "IsJump");
            // The kick cuts the standing reactions (dash, skid, fidget, lift), never the landing, the stumble or a get-up:
            // there the body is not on its feet and a kick would snap it out of the gag. Listed explicitly instead of from
            // Any State, so those states simply have no way in (the trigger expires unused, see CamperAnimationCues).
            foreach (var standing in new[] { dash, skid, fidget, liftState })
                KickFrom(standing, kickState);
            // The skid's stumble after the jump and the kick: a real input wins over the gag's roll.
            Cut(Go(skid, trip, Recovery)).AddCondition(AnimatorConditionMode.If, 0, "Trip");
            // Clips that end on the idle / run pose hand over as they end; moving again cancels the slower ones.
            Cut(ExitAtEnd(dash, locomotion, Reaction));
            Cut(ExitAtEnd(skid, locomotion, Reaction));
            Cut(Go(skid, locomotion, Recovery)).AddCondition(AnimatorConditionMode.Greater, 0.6f, "Movement");
            Cut(ExitAtEnd(fidget, locomotion, Reaction));
            Cut(Go(fidget, locomotion, Recovery)).AddCondition(AnimatorConditionMode.Greater, 0.05f, "Movement");
            KeepFromKick(ExitAtEnd(trip, locomotion, Reaction));
            // The gag plays out: moving again only cuts it once he is getting up (a 0.2 s blend from lying flat to the run
            // would drag the body through the ground).
            CancelFrom(trip, locomotion, TripUpFrom, Recovery, "Movement", 0.4f);
            KeepFromKick(ExitAtEnd(upBack, locomotion, Reaction));
            KeepFromKick(ExitAtEnd(upFront, locomotion, Reaction));

            // The kick steps back to the stance inside the clip: a hand-off timed to finish with it. Brace: the kicking leg
            // lands a little off the idle's stance (4-10x pops at 0.1 s, QA no-IK).
            Cut(ExitAtEnd(kickState, locomotion, Brace));
            // The full-body lift only from a standstill: on the move the legs keep walking and only the arms lift.
            var toLift = Any(baseSm, liftState, Brace);
            toLift.AddCondition(AnimatorConditionMode.If, 0, "Lift");
            toLift.AddCondition(AnimatorConditionMode.Less, 0.2f, "Movement");
            toLift.AddCondition(AnimatorConditionMode.IfNot, 0, "IsJump");
            // Brace: what is left of the stance difference after the feet alignment (3.7x at 0.1 s, QA no-IK).
            Cut(ExitAtEnd(liftState, locomotion, Brace));
            Cut(Go(liftState, locomotion, Recovery)).AddCondition(AnimatorConditionMode.Greater, 0.3f, "Movement");

            // ----- Upper-body layer: carry, camera, interact. "Libre" (no motion) = the base layer shows through.
            // IK pass: CamperIK puts the hands on the load and turns head and chest toward the camera's aim.
            // CamperAnimationCues fades this layer out while the whole body tumbles (trip, get-ups, ragdoll).
            var layerSm = new AnimatorStateMachine { name = "Brazos", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(layerSm, controller);
            controller.AddLayer(new AnimatorControllerLayer
            {
                name = "Brazos",
                defaultWeight = 1f,
                avatarMask = mask,
                blendingMode = AnimatorLayerBlendingMode.Override,
                stateMachine = layerSm,
                iKPass = true,
            });
            var sm = controller.layers[1].stateMachine;
            var empty = sm.AddState("Libre", new Vector3(300, 0));
            empty.writeDefaultValues = false;
            sm.defaultState = empty;
            var liftArms = State(sm, "AlzarBrazos", c.Lift, 560, -120);
            var carrying = State(sm, "Cargando", c.Carry, 800, -120);
            var aiming = State(sm, "Apuntando", c.Aim, 560, 80);
            var shot = State(sm, "Foto", c.Photo, 800, 80);
            var poke = State(sm, "Interactuar", c.Interact, 300, 200);

            // The arms' lift starts with the body's (same clip, same blend), so both halves stay in step.
            Go(empty, liftArms, Brace).AddCondition(AnimatorConditionMode.If, 0, "Carry");
            // The lift ends in the carry's arms.
            Cut(ExitAtEnd(liftArms, carrying, Reaction));
            Cut(Go(liftArms, empty, Recovery)).AddCondition(AnimatorConditionMode.IfNot, 0, "Carry");
            Cut(Go(carrying, empty, Recovery)).AddCondition(AnimatorConditionMode.IfNot, 0, "Carry");
            var toAim = Cut(Go(empty, aiming, Recovery));
            toAim.AddCondition(AnimatorConditionMode.If, 0, "Aim");
            toAim.AddCondition(AnimatorConditionMode.IfNot, 0, "Carry");
            Cut(Go(aiming, empty, Recovery)).AddCondition(AnimatorConditionMode.IfNot, 0, "Aim");
            // Picking something up while aiming: the carry wins (the camera lowers into the lift).
            Go(aiming, liftArms, Brace).AddCondition(AnimatorConditionMode.If, 0, "Carry");
            // The shutter: the photo starts on the aim pose and jolts on its first step, which the blend must not reach.
            Go(aiming, shot, Snap).AddCondition(AnimatorConditionMode.If, 0, "Photo");
            var quickShot = Go(empty, shot, Snap);
            quickShot.AddCondition(AnimatorConditionMode.If, 0, "Photo");
            quickShot.AddCondition(AnimatorConditionMode.IfNot, 0, "Carry");
            Go(shot, liftArms, Brace).AddCondition(AnimatorConditionMode.If, 0, "Carry");
            // The photo ends on the aim pose: back to aiming as it ends, or lowered like any release of the aim.
            Cut(ExitAtEnd(shot, aiming, Reaction)).AddCondition(AnimatorConditionMode.If, 0, "Aim");
            Cut(Exit(shot, empty, 1f, Recovery)).AddCondition(AnimatorConditionMode.IfNot, 0, "Aim");
            Go(empty, poke, Reaction).AddCondition(AnimatorConditionMode.If, 0, "Interact");
            Go(aiming, poke, Reaction).AddCondition(AnimatorConditionMode.If, 0, "Interact");
            // Interacting picked something up: go straight to the carry instead of finishing the jab.
            Go(poke, liftArms, Brace).AddCondition(AnimatorConditionMode.If, 0, "Carry");
            Cut(ExitAtEnd(poke, empty, Reaction));

            EditorUtility.SetDirty(controller);
        }

        private static AnimatorState State(AnimatorStateMachine sm, string name, Motion motion, float x, float y)
        {
            var state = sm.AddState(name, new Vector3(x, y));
            state.motion = motion;
            state.writeDefaultValues = false;
            return state;
        }

        private static AnimatorStateTransition Go(AnimatorState from, AnimatorState to, float duration)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            return t;
        }

        private static AnimatorStateTransition Exit(AnimatorState from, AnimatorState to, float exitTime, float duration)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = exitTime;
            t.duration = duration;
            return t;
        }

        /// <summary>
        /// Exit timed so the blend ends exactly when the clip does (exit + blend = clip length): the clip plays whole, the
        /// character is back in control when it shows, and the blend starts from the clip's closing pose.
        /// </summary>
        /// <summary>
        /// "From this normalized time on, as soon as the parameter is over the threshold." Mecanim only checks an exit-time
        /// transition on the frame the state crosses its exit time, so this is a ladder of them, one every Reaction seconds
        /// (the response stays within a reaction), up to where the clip's own hand-off (ExitAtEnd with Reaction) takes over.
        /// </summary>
        private static void CancelFrom(AnimatorState from, AnimatorState to, float start, float duration, string parameter, float threshold)
        {
            // Hand-backs from a landing, a stumble or a get-up: only the source can cut them (a jump), not Locomocion's kick.
            var length = from.motion is AnimationClip clip ? clip.length : 1f;
            var end = Mathf.Clamp01(1f - Reaction / length);
            var step = Mathf.Max(Reaction / length, 0.01f);
            for (var exit = start; exit < end - 1e-4f; exit += step)
                KeepFromKick(Exit(from, to, exit, duration)).AddCondition(AnimatorConditionMode.Greater, threshold, parameter);
        }

        private static AnimatorStateTransition ExitAtEnd(AnimatorState from, AnimatorState to, float duration)
        {
            var length = from.motion is AnimationClip clip ? clip.length : 1f;
            return Exit(from, to, Mathf.Clamp01(1f - duration / length), duration);
        }

        /// <summary>
        /// Lets the destination's transitions cut in during the blend (a jump while landing, a photo while raising the
        /// camera...). Used on every blend longer than a reaction and on every hand-back to a hub (Locomocion, Libre);
        /// snaps and reactions are short enough to stay atomic.
        /// </summary>
        private static AnimatorStateTransition Cut(AnimatorStateTransition t)
        {
            t.interruptionSource = TransitionInterruptionSource.Destination;
            t.orderedInterruption = true;
            return t;
        }

        /// <summary>
        /// A hand-back to Locomocion from a landing, a stumble or a get-up. A Cut would let Locomocion's transitions (the
        /// kick) start during the blend, a back door into the kick from those states. Here only the source's own earlier
        /// transitions (ordered: the jump, listed first) can cut it.
        /// </summary>
        private static AnimatorStateTransition KeepFromKick(AnimatorStateTransition t)
        {
            t.interruptionSource = TransitionInterruptionSource.Source;
            t.orderedInterruption = true;
            return t;
        }

        /// <summary>
        /// The kick from one grounded state: the Kick trigger with IsJump false (a kick asked for in the air, or on the tick
        /// the jump starts, has no way in and expires). Reaction (0.1 s), not Snap: at 0.05 s the support foot hopped on entry;
        /// the strike (0.08 s into the clip) still reads at ~80 % weight.
        /// </summary>
        private static void KickFrom(AnimatorState from, AnimatorState kick)
        {
            var t = Go(from, kick, Reaction);
            t.AddCondition(AnimatorConditionMode.If, 0, "Kick");
            t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsJump");
        }

        private static AnimatorStateTransition Any(AnimatorStateMachine sm, AnimatorState to, float duration)
        {
            var t = sm.AddAnyStateTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            t.canTransitionToSelf = false;
            return t;
        }
    }
}
