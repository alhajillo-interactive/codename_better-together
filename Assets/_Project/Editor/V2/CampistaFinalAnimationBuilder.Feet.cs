using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// Footing of the generated clips, measured the way the game sees them: the final camper played through a PlayableGraph
    /// (humanoid evaluation, Foot IK off, root motion discarded, as the Animator does), at the Camper prefab's scale and model
    /// offset, the shoes measured on the skinned mesh (the visible sole). From that the builder grounds the clips on the real
    /// floor, keeps the planted feet in place, lifts dragging
    /// swing feet, measures each locomotion clip's natural ground speed and writes the per-foot IK weight curves.
    /// </summary>
    public static partial class CampistaFinalAnimationBuilder
    {

        // ---------------------------------------------------------------- foot IK curves
        // LeftFootIK / RightFootIK (clip curves and Animator float parameters of the same name): how much CamperIK may plant
        // each foot on the terrain at this moment of the clip. 1 = the foot rests on the ground in the clip (stance), 0 = it is
        // lifted, kicking, tumbling or in the air. Each clip writes them from its own footing (MeasureFootCurves): a foot is
        // "planted" while its lowest shoe vertex is within PlantHeight of the floor and moves slower than PlantSpeed over the
        // ground (locomotion: at the clip's natural ground speed). The weight drops ahead of each lift-off over WeightDrop and
        // comes back after each touch-down over WeightRise (manual 1.2: down in 2-3 frames, up in 3-6 frames at 24 fps).
        // Airborne clips are 0 on both feet. Phase 6 (CamperIK) multiplies its foot weight by them; nothing reads them yet.
        public const string LeftFootCurve = "LeftFootIK";
        public const string RightFootCurve = "RightFootIK";

        private const float PlantHeight = 0.02f;   // m above the floor
        private const float PlantSpeed = 0.127f;   // m/s: the QA slide speed (0.2 m/s x k, k = 0.635)
        private const float WeightDrop = 0.1f;     // s: 2.4 frames at 24 fps
        private const float WeightRise = 0.2f;     // s: 4.8 frames at 24 fps
        // A swing foot must clear the QA contact height (3.2 cm) with margin, or it reads as a foot dragged along the ground.
        private const float SwingClearance = 0.045f;

        private enum FootPolicy { Contact, Air, HeightOnly }

        // Which rule writes each clip's curves. Contact: from the measured footing. Air: 0 on both feet (jump, fall).
        // HeightOnly: planted by height alone, the speed is ignored (the skid slides on its heels on purpose).
        private static readonly Dictionary<string, FootPolicy> FootPolicies = new Dictionary<string, FootPolicy>
        {
            ["Campista_Idle"] = FootPolicy.Contact, ["Campista_Caminar"] = FootPolicy.Contact, ["Campista_Trote"] = FootPolicy.Contact,
            ["Campista_Correr"] = FootPolicy.Contact, ["Campista_Salto"] = FootPolicy.Air, ["Campista_Caida"] = FootPolicy.Air,
            ["Campista_Aterrizaje"] = FootPolicy.Contact, ["Campista_Arranque"] = FootPolicy.Contact,
            ["Campista_Derrape"] = FootPolicy.HeightOnly, ["Campista_Impaciencia"] = FootPolicy.Contact,
            ["Campista_Tropezon"] = FootPolicy.Contact, ["Campista_Patada"] = FootPolicy.Contact,
            ["Campista_AlzarGnomo"] = FootPolicy.Contact, ["Campista_Cargar"] = FootPolicy.Contact,
            ["Campista_Interactuar"] = FootPolicy.Contact, ["Campista_ApuntarCamara"] = FootPolicy.Contact,
            ["Campista_SacarFoto"] = FootPolicy.Contact, ["Campista_LevantarseEspalda"] = FootPolicy.Contact,
            ["Campista_LevantarseBarriga"] = FootPolicy.Contact,
        };

        // Natural ground speed (m/s) of each locomotion clip, measured when it is written (LocomotionCadence must match).
        private static readonly Dictionary<string, float> GroundSpeeds = new Dictionary<string, float>();

        // ---------------------------------------------------------------- the measuring rig

        /// <summary>The camper model driven by a PlayableGraph; heights in metres above the game's floor.</summary>
        private sealed class FootRig : System.IDisposable
        {
            private readonly GameObject _instance;
            private readonly Animator _animator;
            private PlayableGraph _graph;
            private AnimationPlayableOutput _output;
            private AnimationClipPlayable _playable;
            private readonly Transform[] _foot = new Transform[2], _toes = new Transform[2], _upper = new Transform[2], _lower = new Transform[2];
            private readonly Vector3[][] _sole = new Vector3[2][];
            private readonly float _scale, _floor;
            // The shoes: vertices of the skinned mesh driven mostly by each foot's bones (foot, toes and below).
            private readonly List<SkinnedMeshRenderer> _skins = new List<SkinnedMeshRenderer>();
            private readonly List<int[]>[] _shoeVertices = { new List<int[]>(), new List<int[]>() };
            private readonly Vector3[][] _shoe = new Vector3[2][];
            private readonly Mesh _baked = new Mesh();
            private readonly List<Vector3> _vertices = new List<Vector3>();

            public FootRig()
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                _instance = Object.Instantiate(prefab);
                _instance.hideFlags = HideFlags.HideAndDontSave;
                _instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                _instance.transform.localScale = Vector3.one;
                _animator = _instance.GetComponent<Animator>();
                _animator.applyRootMotion = false;
                _animator.runtimeAnimatorController = null;
                // Nothing renders it (batch mode): a culling Animator would never write the bones.
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                _foot[0] = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                _foot[1] = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
                _toes[0] = _animator.GetBoneTransform(HumanBodyBones.LeftToes);
                _toes[1] = _animator.GetBoneTransform(HumanBodyBones.RightToes);
                _upper[0] = _animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                _upper[1] = _animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                _lower[0] = _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                _lower[1] = _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);

                // Scale, model offset and sole points of the game's camper.
                _scale = 1f;
                _floor = 0f;
                var camper = AssetDatabase.LoadAssetAtPath<GameObject>(CamperPrefabPath);
                if (camper != null)
                {
                    var model = camper.GetComponentInChildren<Animator>(true);
                    if (model != null)
                    {
                        _scale = model.transform.lossyScale.y;
                        // The floor is the prefab root; the model sits this far above it (model units).
                        _floor = (camper.transform.position.y - model.transform.position.y) / _scale;
                    }

                    var ik = camper.GetComponent<BetterTogether.Player.CamperIK>();
                    if (ik != null)
                    {
                        var so = new SerializedObject(ik);
                        _sole[0] = ReadPoints(so.FindProperty("_leftSole"));
                        _sole[1] = ReadPoints(so.FindProperty("_rightSole"));
                    }
                }

                for (var s = 0; s < 2; s++)
                {
                    if (_sole[s] == null || _sole[s].Length == 0)
                        _sole[s] = new[] { Vector3.zero };
                }

                FindShoes();

                _graph = PlayableGraph.Create("CampistaFeet");
                _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                _output = AnimationPlayableOutput.Create(_graph, "Feet", _animator);
                _animator.Rebind();
                _graph.Play();
            }

            private void FindShoes()
            {
                foreach (var skin in _instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var mesh = skin.sharedMesh;
                    if (mesh == null)
                        continue;
                    var weights = mesh.boneWeights;
                    var bones = skin.bones;
                    var sides = new[] { new List<int>(), new List<int>() };
                    for (var v = 0; v < weights.Length; v++)
                    {
                        var bone = weights[v].boneIndex0 < bones.Length ? bones[weights[v].boneIndex0] : null;
                        for (var s = 0; s < 2; s++)
                        {
                            if (bone != null && (bone == _foot[s] || bone.IsChildOf(_foot[s])))
                                sides[s].Add(v);
                        }
                    }

                    if (sides[0].Count == 0 && sides[1].Count == 0)
                        continue;
                    _skins.Add(skin);
                    _shoeVertices[0].Add(sides[0].ToArray());
                    _shoeVertices[1].Add(sides[1].ToArray());
                }

                for (var s = 0; s < 2; s++)
                {
                    var count = 0;
                    foreach (var list in _shoeVertices[s])
                        count += list.Length;
                    _shoe[s] = new Vector3[count];
                }
            }

            private void BakeShoes()
            {
                var at = new int[2];
                for (var k = 0; k < _skins.Count; k++)
                {
                    var skin = _skins[k];
                    skin.BakeMesh(_baked, true);
                    _baked.GetVertices(_vertices);
                    var t = skin.transform;
                    for (var s = 0; s < 2; s++)
                    {
                        foreach (var v in _shoeVertices[s][k])
                            _shoe[s][at[s]++] = t.position + t.rotation * _vertices[v];
                    }
                }
            }

            /// <summary>This frame's shoe vertices of a foot (model units).</summary>
            public Vector3[] Shoe(int side) => _shoe[side];

            private static Vector3[] ReadPoints(SerializedProperty array)
            {
                if (array == null || !array.isArray)
                    return null;
                var points = new Vector3[array.arraySize];
                for (var i = 0; i < points.Length; i++)
                    points[i] = array.GetArrayElementAtIndex(i).vector3Value;
                return points;
            }

            /// <summary>Game metres per model unit.</summary>
            public float Scale => _scale;

            /// <summary>The floor's height in model units (the model is offset in the prefab).</summary>
            public float Floor => _floor;

            public void Use(AnimationClip clip)
            {
                if (_playable.IsValid())
                    _playable.Destroy();
                _playable = AnimationClipPlayable.Create(_graph, clip);
                _playable.SetApplyFootIK(false);
                _output.SetSourcePlayable(_playable);
            }

            public void Sample(float time)
            {
                _playable.SetTime(time);
                _playable.SetTime(time);
                _graph.Evaluate(0f);
                BakeShoes();
            }

            /// <summary>Lowest sole point of a foot (0 left, 1 right): height in model units above the model root, and where.</summary>
            public float Lowest(int side, out Vector3 point) => Lowest(side, out point, out _);

            /// <summary>Every sole point of a foot, in game metres (model space).</summary>
            public Vector3[] All(int side)
            {
                var points = new Vector3[_sole[side].Length];
                for (var i = 0; i < points.Length; i++)
                    points[i] = (i < 3 || _toes[side] == null ? _foot[side] : _toes[side]).TransformPoint(_sole[side][i]) * _scale;
                return points;
            }

            /// <summary>Lowest shoe vertex of a foot (model units): its height above the model root, where, and which.</summary>
            public float Lowest(int side, out Vector3 point, out int index)
            {
                var best = float.MaxValue;
                point = Vector3.zero;
                index = 0;
                var shoe = _shoe[side];
                for (var i = 0; i < shoe.Length; i++)
                {
                    if (shoe[i].y < best)
                    {
                        best = shoe[i].y;
                        point = shoe[i];
                        index = i;
                    }
                }

                return best;
            }

            /// <summary>How far (m) the knee sits in front of the hip-ankle line (negative = bent backwards), and the bend (deg).</summary>
            public float KneeForward(int side, out float bend)
            {
                var hip = _upper[side].position;
                var knee = _lower[side].position;
                var ankle = _foot[side].position;
                var thigh = knee - hip;
                bend = Vector3.Angle(thigh, ankle - knee);
                var line = ankle - hip;
                var offset = thigh - Vector3.Project(thigh, line);
                var front = Vector3.ProjectOnPlane(Vector3.forward, line);
                return front.sqrMagnitude > 1e-8f ? Vector3.Dot(offset, front.normalized) * _scale : 0f;
            }

            public void Dispose()
            {
                if (_graph.IsValid())
                    _graph.Destroy();
                Object.DestroyImmediate(_baked);
                Object.DestroyImmediate(_instance);
            }
        }

        /// <summary>Per-frame footing of a clip at SampleRate: height above the floor (m) and position (m, root space) per foot.</summary>
        private sealed class Footing
        {
            public int Frames;
            public float Dt;
            public float[][] Height = new float[2][];
            public int[][] Index = new int[2][];
            public Vector3[][][] Points = new Vector3[2][][];   // CamperIK's sole points (rigid with the foot): anchors
            public Vector3[][][] Shoe = new Vector3[2][][];     // shoe vertices: contact speed of the lowest one
            public Vector3[][] Point = new Vector3[2][];
            public float[][] Knee = new float[2][];
            public float[][] Bend = new float[2][];
        }

        private static Footing Measure(FootRig rig, AnimationClip clip, float sampleRate = SampleRate)
        {
            var f = new Footing { Frames = Mathf.Max(2, Mathf.RoundToInt(clip.length * sampleRate)) };
            f.Dt = clip.length / f.Frames;
            for (var s = 0; s < 2; s++)
            {
                f.Height[s] = new float[f.Frames + 1];
                f.Point[s] = new Vector3[f.Frames + 1];
                f.Index[s] = new int[f.Frames + 1];
                f.Points[s] = new Vector3[f.Frames + 1][];
                f.Shoe[s] = new Vector3[f.Frames + 1][];
                f.Knee[s] = new float[f.Frames + 1];
                f.Bend[s] = new float[f.Frames + 1];
            }

            rig.Use(clip);
            for (var i = 0; i <= f.Frames; i++)
            {
                rig.Sample(Mathf.Min(i * f.Dt, clip.length - 1e-4f));
                for (var s = 0; s < 2; s++)
                {
                    f.Height[s][i] = (rig.Lowest(s, out var p, out var index) - rig.Floor) * rig.Scale;
                    f.Point[s][i] = p * rig.Scale;
                    f.Index[s][i] = index;
                    f.Points[s][i] = rig.All(s);
                    var shoe = rig.Shoe(s);
                    var copy = new Vector3[shoe.Length];
                    for (var v = 0; v < shoe.Length; v++)
                        copy[v] = shoe[v] * rig.Scale;
                    f.Shoe[s][i] = copy;
                    f.Knee[s][i] = rig.KneeForward(s, out var bend);
                    f.Bend[s][i] = bend;
                }
            }

            return f;
        }

        /// <summary>Horizontal speed (m/s) of a foot over the ground between frame i-1 and i, the root moving forward at <paramref name="groundSpeed"/>.</summary>
        private static float GroundVelocity(Footing f, int side, int i, float groundSpeed)
        {
            if (i <= 0)
                return 0f;
            // The lowest shoe vertex against its own previous position (as the QA probe does with its sole points).
            var index = f.Index[side][i];
            var d = f.Shoe[side][i][index] - f.Shoe[side][i - 1][index];
            d.y = 0f;
            d.z += groundSpeed * f.Dt;
            return d.magnitude / f.Dt;
        }

        /// <summary>
        /// Natural ground speed of a locomotion clip: the median speed at which the supporting foot (the lower one, on the
        /// floor) travels backwards in root space. LocomotionCadence must use this value or the planted foot skates.
        /// </summary>
        private static float MeasureGroundSpeed(Footing f)
        {
            var speeds = new List<float>();
            for (var i = 1; i <= f.Frames; i++)
            {
                for (var s = 0; s < 2; s++)
                {
                    var other = 1 - s;
                    if (f.Height[s][i] > PlantHeight || f.Height[s][i] > f.Height[other][i])
                        continue;
                    var index = f.Index[s][i];
                    speeds.Add(-(f.Shoe[s][i][index].z - f.Shoe[s][i - 1][index].z) / f.Dt);
                }
            }

            if (speeds.Count == 0)
                return 0f;
            speeds.Sort();
            return speeds[speeds.Count / 2];
        }

        // ---------------------------------------------------------------- grounding on the real floor

        /// <summary>
        /// Moves RootT.y so the lowest shoe vertex of either foot sits on the game's floor (Exact) or no shoe sinks below it
        /// (LiftOnly), frame by frame. Floor and scale come from the Camper prefab (the model is offset 2.3 cm down in it).
        /// Not CamperIK's sole points: measured here, some of them reach up to 3 cm below the shoe's mesh.
        /// </summary>
        private static AnimationClip GroundSoles(AnimationClip clip, GroundMode mode)
        {
            var rootBinding = RootY(clip);
            if (rootBinding == null)
                return clip;
            using var rig = new FootRig();
            var curve = AnimationUtility.GetEditorCurve(clip, rootBinding.Value);

            float Lowest(float time)
            {
                rig.Sample(Mathf.Min(time, clip.length - 1e-4f));
                return Mathf.Min(rig.Lowest(0, out _), rig.Lowest(1, out _)) - rig.Floor;
            }

            // Sole height per unit of RootT.y (RootT is in the avatar's normalized scale).
            rig.Use(clip);
            var before = Lowest(0f);
            AnimationUtility.SetEditorCurve(clip, rootBinding.Value, Shifted(curve, 0.1f));
            rig.Use(clip);
            var perUnit = (Lowest(0f) - before) / 0.1f;
            AnimationUtility.SetEditorCurve(clip, rootBinding.Value, curve);
            if (Mathf.Abs(perUnit) < 1e-4f)
                return clip;

            // Keyed at twice the sample rate: between 30 Hz keys a fast pose change (a snap) let the soles dip into the floor.
            var keys = Mathf.Max(2, Mathf.RoundToInt(clip.length * SampleRate * 2f));
            for (var pass = 0; pass < 4; pass++)
            {
                rig.Use(clip);
                var grounded = new AnimationCurve();
                for (var i = 0; i <= keys; i++)
                {
                    var time = clip.length * i / keys;
                    var error = -Lowest(time);
                    var shift = mode == GroundMode.LiftOnly ? Mathf.Max(0f, error) : error;
                    grounded.AddKey(new Keyframe(time, curve.Evaluate(time) + shift / perUnit));
                }

                Smooth(grounded);
                curve = grounded;
                AnimationUtility.SetEditorCurve(clip, rootBinding.Value, curve);
            }

            return clip;
        }

        private static EditorCurveBinding? RootY(AnimationClip clip)
        {
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.propertyName == "RootT.y")
                    return binding;
            }

            return null;
        }

        /// <summary>
        /// Standing clips keep the body's sway in the pose (Root Transform Position XZ baked): the camper discards root motion,
        /// so a sway left as root motion slides both planted feet by the same amount.
        /// </summary>
        private static AnimationClip InPlace(AnimationClip clip)
        {
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopBlendPositionXZ = true;
            // Based on the original body position: RootT.x/z place the body (PlantXZ re-centres frame 0 over the root).
            settings.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        /// <summary>
        /// Keeps the planted feet where they landed by moving the body centre (RootT.x/z, baked into the pose by InPlace)
        /// frame by frame. The humanoid body position is the centre of mass: a pose layer that throws the chest back or the
        /// arms forward moves the centre of mass, so the hips (and the feet with them) slid up to 40 cm under the same RootT.
        /// Standing clips (<paramref name="locomotion"/> false): a foot is planted while it is within PlantHeight of the lower
        /// one, and its anchor stays where it touched down. Locomotion: a foot is planted while it is on the floor, and its
        /// anchor travels backwards at the clip's ground speed, solved so the cycle closes (total backward travel of the
        /// planted feet / time planted); the stance foot then moves at exactly that speed and LocomotionCadence matches it.
        /// With no foot planted the last correction is held. Returns the ground speed (0 for standing clips).
        /// </summary>
        private static float PlantXZ(AnimationClip clip, bool locomotion)
        {
            EditorCurveBinding? bx = null, bz = null;
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.propertyName == "RootT.x")
                    bx = binding;
                else if (binding.propertyName == "RootT.z")
                    bz = binding;
            }

            if (bx == null || bz == null)
                return 0f;
            using var rig = new FootRig();
            var cx = AnimationUtility.GetEditorCurve(clip, bx.Value);
            var cz = AnimationUtility.GetEditorCurve(clip, bz.Value);
            var loop = AnimationUtility.GetAnimationClipSettings(clip).loopTime;

            // Foot travel per unit of RootT.x (both axes share the avatar's scale).
            var before = Measure(rig, clip);
            AnimationUtility.SetEditorCurve(clip, bx.Value, Shifted(cx, 0.1f));
            var shifted = Measure(rig, clip);
            AnimationUtility.SetEditorCurve(clip, bx.Value, cx);
            var perUnit = (shifted.Points[0][0][0].x - before.Points[0][0][0].x) / 0.1f;
            if (Mathf.Abs(perUnit) < 1e-4f)
            {
                Debug.LogWarning($"[CampistaFinal] {clip.name}: RootT.x does not move the feet; PlantXZ skipped");
                return 0f;
            }

            // Locomotion: the ground speed is the median backward speed of the supporting foot.
            var speed = locomotion ? MeasureGroundSpeed(before) : 0f;

            // Root-space step of a foot's contact point (the lowest shoe vertex, against its own previous position).
            Vector3 Step(Footing f, int s, int i)
            {
                var index = f.Index[s][i];
                return f.Shoe[s][i][index] - f.Shoe[s][i - 1][index];
            }

            // Locomotion: a foot on the floor that is not going forward (a foot dragged forward along the floor at lift-off
            // is left to the IK curve).
            bool OnFloor(Footing f, int s, int i) =>
                f.Height[s][i] < PlantHeight && f.Height[s][i - 1] < PlantHeight && Step(f, s, i).z < 0.25f * f.Dt;

            // Standing: the lower foot and any foot level with it, held at the heel where it touched down.
            bool Level(Footing f, int s, int i) => f.Height[s][i] - Mathf.Min(f.Height[0][i], f.Height[1][i]) < PlantHeight;

            for (var pass = 0; pass < 4; pass++)
            {
                // At 60 Hz (the game's rate): at 30 Hz the in-between frames of a fast stride kept their slip.
                var f = Measure(rig, clip, locomotion ? 60f : SampleRate);
                var offset = new Vector3[f.Frames + 1];
                if (!locomotion)
                {
                    var anchor = new Vector3[2];
                    var wasPlanted = new bool[2];
                    var hold = Vector3.zero;
                    for (var i = 0; i <= f.Frames; i++)
                    {
                        var error = Vector3.zero;
                        var planted = 0;
                        for (var s = 0; s < 2; s++)
                        {
                            // The heel (sole point 0) rides the foot bone: a steady point of a flat or rolling foot.
                            var p = f.Points[s][i][0];
                            var on = Level(f, s, i);
                            if (on && !wasPlanted[s])
                                anchor[s] = p;
                            wasPlanted[s] = on;
                            if (!on)
                                continue;
                            error += p - anchor[s];
                            planted++;
                        }

                        if (planted > 0)
                            hold = error / planted;
                        offset[i] = hold;
                    }
                }

                // Locomotion: each frame cancels the planted contact points' slip (beyond the ground speed).
                for (var i = 1; locomotion && i <= f.Frames; i++)
                {
                    var slip = Vector3.zero;
                    var planted = 0;
                    for (var s = 0; s < 2; s++)
                    {
                        if (!OnFloor(f, s, i))
                            continue;
                        var step = Step(f, s, i);
                        step.y = 0f;
                        step.z += speed * f.Dt;
                        slip += step;
                        planted++;
                    }

                    offset[i] = offset[i - 1] + (planted > 0 ? slip / planted : Vector3.zero);
                }

                // A loop must end where it starts: what is left over is spread evenly over the cycle.
                if (loop)
                {
                    var rest = offset[f.Frames] - offset[0];
                    for (var i = 0; i <= f.Frames; i++)
                        offset[i] -= rest * i / f.Frames;
                }

                cx = Corrected(cx, offset, f, 0, perUnit);
                cz = Corrected(cz, offset, f, 2, perUnit);
                AnimationUtility.SetEditorCurve(clip, bx.Value, cx);
                AnimationUtility.SetEditorCurve(clip, bz.Value, cz);
            }

            // The first frame's centre of mass over the root, where the discarded root motion used to put it.
            AnimationUtility.SetEditorCurve(clip, bx.Value, Shifted(cx, -cx.Evaluate(0f)));
            AnimationUtility.SetEditorCurve(clip, bz.Value, Shifted(cz, -cz.Evaluate(0f)));
            return speed;
        }

        private static AnimationCurve Corrected(AnimationCurve curve, Vector3[] offset, Footing f, int axis, float perUnit)
        {
            // One key per measured frame.
            var result = new AnimationCurve();
            for (var i = 0; i <= f.Frames; i++)
                result.AddKey(new Keyframe(i * f.Dt, curve.Evaluate(i * f.Dt) - offset[i][axis] / perUnit));

            Smooth(result);
            return result;
        }

        /// <summary>
        /// A standing clip entered from or handed back to the idle: the body (RootT.x/z, baked) is moved by one constant so a
        /// heel (<paramref name="side"/> 0 left, 1 right, -1 the mid-point of both) on the first or last frame lands where the
        /// idle's first frame has it. PlantXZ centres the first frame's centre of mass over the root instead, which left the
        /// lift's feet 30 cm behind the idle's and the kick's support foot 24 cm ahead, and popped those blends. A constant
        /// shift changes no pose and adds no slide.
        /// </summary>
        private static void AlignFeet(AnimationClip clip, AnimationClip idle, bool atEnd, int side)
        {
            EditorCurveBinding? bx = null, bz = null;
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.propertyName == "RootT.x")
                    bx = binding;
                else if (binding.propertyName == "RootT.z")
                    bz = binding;
            }

            if (bx == null || bz == null || idle == null)
                return;
            using var rig = new FootRig();
            Vector3 Heels(Footing f, int i) => side >= 0 ? f.Points[side][i][0] : (f.Points[0][i][0] + f.Points[1][i][0]) * 0.5f;
            var reference = Heels(Measure(rig, idle), 0);
            var cx = AnimationUtility.GetEditorCurve(clip, bx.Value);
            var cz = AnimationUtility.GetEditorCurve(clip, bz.Value);
            var before = Measure(rig, clip);
            AnimationUtility.SetEditorCurve(clip, bx.Value, Shifted(cx, 0.1f));
            var shifted = Measure(rig, clip);
            AnimationUtility.SetEditorCurve(clip, bx.Value, cx);
            var frame = atEnd ? before.Frames : 0;
            var perUnit = (Heels(shifted, frame).x - Heels(before, frame).x) / 0.1f;
            if (Mathf.Abs(perUnit) < 1e-4f)
                return;

            var error = Heels(before, frame) - reference;
            AnimationUtility.SetEditorCurve(clip, bx.Value, Shifted(cx, -error.x / perUnit));
            AnimationUtility.SetEditorCurve(clip, bz.Value, Shifted(cz, -error.z / perUnit));
            Debug.Log($"[CampistaFinal] {clip.name}: {(atEnd ? "last" : "first")} frame's feet aligned to the idle's ({error.x * 100f:0.0}, {error.z * 100f:0.0}) cm");
        }

        /// <summary>A standing clip: sway baked into the pose, planted feet held where they landed.</summary>
        private static AnimationClip Stand(AnimationClip clip)
        {
            PlantXZ(InPlace(clip), false);
            return clip;
        }

        /// <summary>
        /// A locomotion cycle: grounded, its body sway and surge baked into the pose, its stance feet travelling back at one
        /// steady ground speed (recorded for LocomotionCadence; the camper moves at a steady speed too).
        /// </summary>
        private static AnimationClip Stride(AnimationClip clip, string name, bool allowLift = false)
        {
            GroundFeet(InPlace(clip), allowLift);
            PlantXZ(clip, true);
            // What the game and the QA see: the median backward speed of the supporting foot at 60 Hz, once planted.
            using var rig = new FootRig();
            GroundSpeeds[name] = MeasureGroundSpeed(Measure(rig, clip, 60f));
            return clip;
        }

        // ---------------------------------------------------------------- swing clearance

        /// <summary>
        /// Lifts each swing foot (the one travelling forward in root space) with a knee bend shaped as a half sine over its
        /// swing, so the walk no longer drags its toes; the size grows until every swing clears <see cref="SwingClearance"/>.
        /// The feet are grounded again after each try.
        /// </summary>
        private static AnimationClip LiftSwing(AnimationClip clip, float maxAmount = 0.8f)
        {
            using var rig = new FootRig();
            var f = Measure(rig, clip);
            // Swing windows per foot: frames moving forward in root space (the stance foot moves back).
            var bump = new float[2][];
            for (var s = 0; s < 2; s++)
            {
                bump[s] = new float[f.Frames + 1];
                // Forward-moving frames, with one- and two-frame gaps closed (a flicker would cut a swing in pieces).
                var moving = new bool[f.Frames + 2];
                for (var i = 1; i <= f.Frames; i++)
                    moving[i] = f.Points[s][i][0].z - f.Points[s][i - 1][0].z > 0.0005f;
                for (var i = 1; i <= f.Frames; i++)
                {
                    if (moving[i])
                        continue;
                    var before = i - 1 >= 1 && moving[i - 1];
                    var after = (i + 1 <= f.Frames && moving[i + 1]) || (i + 2 <= f.Frames && moving[i + 2] && (i - 1 >= 1 && moving[i - 1]));
                    if (before && after)
                        moving[i] = true;
                }

                var start = -1;
                for (var i = 1; i <= f.Frames + 1; i++)
                {
                    var forward = moving[i];
                    if (forward && start < 0)
                        start = i - 1;
                    if (!forward && start >= 0 && i - 1 - start < 4)
                        start = -1;
                    if (!forward && start >= 0)
                    {
                        var end = i - 1;
                        for (var j = start; j <= end; j++)
                            bump[s][j] = Mathf.Max(bump[s][j], Mathf.Sin(Mathf.PI * (j - start) / Mathf.Max(1, end - start)));
                        start = -1;
                    }
                }
            }

            var original = new Dictionary<EditorCurveBinding, AnimationCurve>();
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                var p = binding.propertyName;
                if (p.EndsWith("Upper Leg Front-Back") || p.EndsWith("Lower Leg Stretch") || p == "RootT.y")
                    original[binding] = AnimationUtility.GetEditorCurve(clip, binding);
            }

            var amount = 0f;
            for (var attempt = 0; attempt < 6; attempt++)
            {
                var clearance = SwingPeak(f, bump);
                if (clearance >= SwingClearance || amount >= maxAmount)
                    break;
                amount = Mathf.Min(maxAmount, amount + Mathf.Max(0.1f, (SwingClearance - clearance) * 8f));
                foreach (var pair in original)
                {
                    var p = pair.Key.propertyName;
                    if (p == "RootT.y")
                    {
                        AnimationUtility.SetEditorCurve(clip, pair.Key, pair.Value);
                        continue;
                    }

                    var side = p.StartsWith("Left") ? 0 : 1;
                    var gain = p.EndsWith("Upper Leg Front-Back") ? 0.6f : -1.15f;
                    var values = new float[pair.Value.length];
                    for (var i = 0; i < values.Length; i++)
                    {
                        var frame = Mathf.Clamp(Mathf.RoundToInt(pair.Value[i].time / f.Dt), 0, f.Frames);
                        values[i] = Mathf.Clamp(pair.Value[i].value + gain * amount * bump[side][frame] * Sign(p), -1f, 1f);
                    }

                    var curve = new AnimationCurve();
                    for (var i = 0; i < values.Length; i++)
                        curve.AddKey(new Keyframe(pair.Value[i].time, values[i]));
                    Smooth(curve);
                    AnimationUtility.SetEditorCurve(clip, pair.Key, curve);
                }

                GroundSoles(clip, GroundMode.Exact);
                f = Measure(rig, clip);
            }

            Debug.Log($"[CampistaFinal] Campista_Caminar: swing lift {amount:0.00}, clearance {SwingPeak(f, bump) * 100f:0.0} cm");
            return clip;
        }

        // Lowest peak height of the swings (m).
        private static float SwingPeak(Footing f, float[][] bump)
        {
            var lowest = float.MaxValue;
            for (var s = 0; s < 2; s++)
            {
                var peak = 0f;
                var inSwing = false;
                for (var i = 0; i <= f.Frames; i++)
                {
                    if (bump[s][i] > 0.05f)
                    {
                        inSwing = true;
                        peak = Mathf.Max(peak, f.Height[s][i]);
                    }
                    else if (inSwing)
                    {
                        lowest = Mathf.Min(lowest, peak);
                        inSwing = false;
                        peak = 0f;
                    }
                }

                if (inSwing)
                    lowest = Mathf.Min(lowest, peak);
            }

            return lowest == float.MaxValue ? 0f : lowest;
        }

        // ---------------------------------------------------------------- curves

        /// <summary>Writes LeftFootIK / RightFootIK into <paramref name="clip"/> from its own footing (see the constants above).</summary>
        private static void WriteFootCurves(AnimationClip clip, string name)
        {
            if (!FootPolicies.TryGetValue(name, out var policy))
                return;
            using var rig = new FootRig();
            var f = Measure(rig, clip);
            var groundSpeed = 0f;
            if (name is "Campista_Caminar" or "Campista_Trote" or "Campista_Correr")
            {
                // The speed Stride solved; a clip built otherwise is measured (median speed of its supporting foot).
                if (!GroundSpeeds.TryGetValue(name, out groundSpeed))
                    GroundSpeeds[name] = groundSpeed = MeasureGroundSpeed(Measure(rig, clip, 60f));
            }

            var loop = AnimationUtility.GetAnimationClipSettings(clip).loopTime;
            for (var s = 0; s < 2; s++)
            {
                var target = new float[f.Frames + 1];
                for (var i = 0; i <= f.Frames; i++)
                {
                    if (policy == FootPolicy.Air)
                        continue;
                    var low = f.Height[s][i] < PlantHeight;
                    var still = policy == FootPolicy.HeightOnly
                        || Mathf.Max(GroundVelocity(f, s, Mathf.Max(1, i), groundSpeed), GroundVelocity(f, s, Mathf.Min(f.Frames, i + 1), groundSpeed)) < PlantSpeed;
                    target[i] = low && still ? 1f : 0f;
                }

                // Planted for one frame is noise: fill single-frame gaps and drop single-frame plants.
                for (var i = 1; i < f.Frames; i++)
                {
                    if (target[i - 1] == target[i + 1] && target[i] != target[i - 1])
                        target[i] = target[i - 1];
                }

                var weight = Fade(target, f.Dt, loop);
                // The landing starts at the touch-down: the weight comes in after it, never at full on the first frame.
                if (name == "Campista_Aterrizaje")
                {
                    for (var i = 0; i <= f.Frames; i++)
                        weight[i] = Mathf.Min(weight[i], i * f.Dt / WeightRise);
                }

                var curve = new AnimationCurve();
                for (var i = 0; i <= f.Frames; i++)
                    curve.AddKey(new Keyframe(i * f.Dt, weight[i]));
                for (var i = 0; i < curve.length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                }

                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), s == 0 ? LeftFootCurve : RightFootCurve), curve);
            }
        }

        // Rate-limited weight: falls to 0 over WeightDrop ending at the lift-off, rises over WeightRise after the touch-down.
        private static float[] Fade(float[] target, float dt, bool loop)
        {
            var n = target.Length;
            var cycles = loop ? 3 : 1;
            var w = new float[n * cycles];
            for (var i = 0; i < w.Length; i++)
                w[i] = target[i % n];
            var drop = dt / WeightDrop;
            var rise = dt / WeightRise;
            for (var i = w.Length - 2; i >= 0; i--)
                w[i] = Mathf.Min(w[i], w[i + 1] + drop);
            for (var i = 1; i < w.Length; i++)
                w[i] = Mathf.Min(w[i], w[i - 1] + rise);
            var result = new float[n];
            var offset = loop ? n : 0;
            for (var i = 0; i < n; i++)
                result[i] = w[offset + i];
            if (loop)
                result[n - 1] = result[0];
            return result;
        }

        // ---------------------------------------------------------------- report

        /// <summary>
        /// Footing of every generated clip, as test 2 judges it (contact = sole under 3.2 cm this frame and the next; slide =
        /// over 0.127 m/s): lowest and highest planted sole, slide share, swing clearance, knee flips and ground speed.
        /// </summary>
        [MenuItem("GnoMore/V2/Campista/Medir apoyos de los clips del campista")]
        public static void ReportFeet()
        {
            var sb = new StringBuilder("[CampistaFinal] Apoyos (m del juego, 60 fps)\n");
            using var rig = new FootRig();
            var names = new List<string>(FootPolicies.Keys) { "SRC:reposo" };
            foreach (var name in names)
            {
                var clip = name.StartsWith("SRC:") ? Mixamo(name.Substring(4)) : AssetDatabase.LoadAssetAtPath<AnimationClip>(OutputFolder + name + ".anim");
                if (clip == null)
                    continue;
                var f = Measure(rig, clip, 60f);
                var speed = name is "Campista_Caminar" or "Campista_Trote" or "Campista_Correr" ? MeasureGroundSpeed(f) : 0f;
                float minH = float.MaxValue, maxPlanted = 0f, worstDrift = 0f, kneeFlip = 0f;
                int contact = 0, slide = 0;
                for (var s = 0; s < 2; s++)
                {
                    var drift = 0f;
                    Vector3 lo = Vector3.one * 99f, hi = -Vector3.one * 99f;
                    for (var i = 0; i <= f.Frames; i++)
                    {
                        lo = Vector3.Min(lo, f.Points[s][i][0]);
                        hi = Vector3.Max(hi, f.Points[s][i][0]);
                        minH = Mathf.Min(minH, f.Height[s][i]);
                        if (f.Knee[s][i] < -0.00635f && f.Bend[s][i] >= 15f)
                            kneeFlip = Mathf.Max(kneeFlip, -f.Knee[s][i]);
                        var next = i < f.Frames ? f.Height[s][i + 1] : f.Height[s][i];
                        if (f.Height[s][i] < 0.032f && next < 0.032f)
                        {
                            contact++;
                            var v = GroundVelocity(f, s, i, speed);
                            if (v > PlantSpeed)
                            {
                                slide++;
                                drift = 0f;
                            }
                            else
                            {
                                maxPlanted = Mathf.Max(maxPlanted, f.Height[s][i]);
                                drift += v * f.Dt;
                                worstDrift = Mathf.Max(worstDrift, drift);
                            }
                        }
                        else
                        {
                            drift = 0f;
                        }
                    }

                    sb.Append(s == 0 ? " [heel range L " : " R ").Append(((hi.x - lo.x) * 100f).ToString("0.0")).Append('x').Append(((hi.z - lo.z) * 100f).ToString("0.0")).Append(s == 0 ? "" : "]");
                }

                var c = CultureInfo.InvariantCulture;
                sb.Append(name).Append(": min ").Append((minH * 100f).ToString("0.00", c)).Append(" cm, planted max ")
                    .Append((maxPlanted * 100f).ToString("0.00", c)).Append(" cm, slide ").Append(contact > 0 ? (100f * slide / contact).ToString("0.0", c) : "-")
                    .Append(" %, drift ").Append((worstDrift * 100f).ToString("0.00", c)).Append(" cm, knee flip ")
                    .Append((kneeFlip * 100f).ToString("0.0", c)).Append(" cm");
                if (speed > 0f)
                    sb.Append(", ground speed ").Append(speed.ToString("0.000", c)).Append(" m/s");
                sb.Append('\n');
            }

            Debug.Log(sb.ToString());
        }
    }
}
