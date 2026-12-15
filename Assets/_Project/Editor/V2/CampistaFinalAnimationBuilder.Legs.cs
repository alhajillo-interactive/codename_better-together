using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// Leg solver of the camper's clips: plants each foot on the floor while it is down and lifts it clear while it is up,
    /// by adding small offsets to three leg muscles per frame (the pose above the hips is untouched).
    /// </summary>
    public static partial class CampistaFinalAnimationBuilder
    {
        // Clips whose feet the leg solver plants. Left out: the air (no contact), the tumbles (the body is on the floor and
        // the feet scrape by design).
        private static readonly HashSet<string> LegSolved = new HashSet<string>
        {
            "Campista_Idle", "Campista_Caminar", "Campista_Trote", "Campista_Correr", "Campista_Aterrizaje", "Campista_Arranque",
            "Campista_Derrape", "Campista_Impaciencia", "Campista_Patada", "Campista_AlzarGnomo", "Campista_Cargar",
            "Campista_Interactuar", "Campista_ApuntarCamara", "Campista_SacarFoto",
        };

        // The leg muscles the solver may bend, per side: they move the foot forward-back, sideways and up-down.
        private static readonly string[] LegMuscles = { "Upper Leg Front-Back", "Upper Leg In-Out", "Lower Leg Stretch" };

        // Heights a foot must respect so it reads as planted or as lifted (the QA's thresholds with k = 0.635).
        private const float ContactHeight = 0.0318f;   // below it (this frame and the next) a foot is "on the ground"
        private const float PlanMargin = 0.01f;        // a foot this close above the contact height is planned as low too
        private const float LiftHeight = 0.036f;       // a foot that is not planted passes at least this high
        private const float SolveRate = 60f;           // the game's rate: a slip between 30 Hz keys would show
        private const int ReleaseFrames = 8;           // frames over which a planted foot's correction is let go
        private const float MaxMuscleOffset = 0.8f;    // the solver never bends a leg muscle further than this

        /// <summary>
        /// Plants the feet of a finished clip. Each low stretch of a foot (below the contact height) is either a stance (long
        /// enough and, in locomotion, not swinging forward), held still on the floor (locomotion: travelling back at the
        /// ground speed), or a foot that only brushes the floor, lifted clear. At lift-off the planted foot leaves the floor in
        /// two short steps (0.5 cm, 1.5 cm) so no frame reads as a floating planted foot. The offsets are solved per frame
        /// against the legs' measured response (finite differences on the whole clip), a few passes.
        /// </summary>
        private static AnimationClip PlantFeet(AnimationClip clip, float groundSpeed, bool locomotion)
        {
            using var rig = new FootRig();
            var loop = AnimationUtility.GetAnimationClipSettings(clip).loopTime;
            var origin = Measure(rig, clip, SolveRate);
            var n = origin.Frames;
            var plans = new[] { Plan(origin, 0, groundSpeed, loop, locomotion), Plan(origin, 1, groundSpeed, loop, locomotion) };

            var bindings = new EditorCurveBinding[2, 3];
            var bases = new AnimationCurve[2, 3];
            var delta = new float[2, 3][];
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                for (var s = 0; s < 2; s++)
                {
                    for (var m = 0; m < 3; m++)
                    {
                        if (binding.propertyName == SideName(s) + " " + LegMuscles[m])
                            bindings[s, m] = binding;
                    }
                }
            }

            for (var s = 0; s < 2; s++)
            {
                for (var m = 0; m < 3; m++)
                {
                    if (string.IsNullOrEmpty(bindings[s, m].propertyName))
                        bindings[s, m] = EditorCurveBinding.FloatCurve("", typeof(Animator), SideName(s) + " " + LegMuscles[m]);
                    bases[s, m] = AnimationUtility.GetEditorCurve(clip, bindings[s, m]) ?? AnimationCurve.Constant(0f, clip.length, 0f);
                    delta[s, m] = new float[n + 1];
                }
            }

            // The body's height is the seventh unknown: a straight leg cannot reach down, so the hips lower and the other
            // knee bends instead (and the body rises where both feet would sink).
            var rootBinding = RootY(clip);
            var rootBase = rootBinding != null ? AnimationUtility.GetEditorCurve(clip, rootBinding.Value) : null;
            var rootDelta = new float[n + 1];
            var unknowns = rootBase != null ? 7 : 6;

            // Both legs at once: bending one leg moves the hips (the humanoid body position is the centre of mass), and
            // with them the other foot, so the muscles are solved together against both feet.
            const float eps = 0.05f;
            for (var pass = 0; pass < 6; pass++)
            {
                var shifted = new Footing[unknowns];
                for (var q = 0; q < unknowns; q++)
                {
                    ApplyLegs(clip, bindings, bases, delta, origin, q, eps);
                    if (q == 6)
                        ApplyRoot(clip, rootBinding.Value, rootBase, rootDelta, origin, eps);
                    shifted[q] = Measure(rig, clip, SolveRate);
                    if (q == 6)
                        ApplyRoot(clip, rootBinding.Value, rootBase, rootDelta, origin, 0f);
                }

                ApplyLegs(clip, bindings, bases, delta, origin, -1, 0f);
                var f = Measure(rig, clip, SolveRate);
                var j = new float[6, unknowns];
                var r = new float[6];
                for (var i = 0; i <= n; i++)
                {
                    for (var s = 0; s < 2; s++)
                    {
                        // Wanted: the foot moved by C from the original (xz), its lowest vertex at origin height + Cy.
                        var moved = f.Points[s][i][0] - origin.Points[s][i][0];
                        var c = plans[s].C[i];
                        r[s * 3] = c.x - moved.x;
                        r[s * 3 + 1] = origin.Height[s][i] + c.y - f.Height[s][i];
                        r[s * 3 + 2] = c.z - moved.z;
                        for (var q = 0; q < unknowns; q++)
                        {
                            var d = shifted[q].Points[s][i][0] - f.Points[s][i][0];
                            j[s * 3, q] = d.x / eps;
                            j[s * 3 + 1, q] = (shifted[q].Height[s][i] - f.Height[s][i]) / eps;
                            j[s * 3 + 2, q] = d.z / eps;
                        }
                    }

                    var step = SolveDamped(j, r, 2e-3f);
                    for (var q = 0; q < 6; q++)
                        delta[q / 3, q % 3][i] = Mathf.Clamp(delta[q / 3, q % 3][i] + 0.8f * step[q], -MaxMuscleOffset, MaxMuscleOffset);
                    if (unknowns == 7)
                        rootDelta[i] += 0.8f * step[6];
                }

                SmoothSeries(rootDelta, loop, 2);

                // Frame-by-frame solutions jitter where a leg is nearly straight: the corrections are smoothed over time.
                for (var q = 0; q < 6; q++)
                    SmoothSeries(delta[q / 3, q % 3], loop, 2);
            }

            ApplyLegs(clip, bindings, bases, delta, origin, -1, 0f);
            if (unknowns == 7)
                ApplyRoot(clip, rootBinding.Value, rootBase, rootDelta, origin, 0f);
            // Whatever the solver could not reach must not sink into the floor.
            return GroundSoles(clip, GroundMode.LiftOnly);
        }

        private static void ApplyRoot(AnimationClip clip, EditorCurveBinding binding, AnimationCurve baseCurve, float[] delta, Footing f, float shift)
        {
            var curve = new AnimationCurve();
            for (var i = 0; i <= f.Frames; i++)
                curve.AddKey(new Keyframe(i * f.Dt, baseCurve.Evaluate(i * f.Dt) + delta[i] + shift));
            Smooth(curve);
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        private static void SmoothSeries(float[] values, bool loop, int passes)
        {
            var n = values.Length - 1;
            var copy = new float[values.Length];
            for (var pass = 0; pass < passes; pass++)
            {
                System.Array.Copy(values, copy, values.Length);
                for (var i = 0; i <= n; i++)
                {
                    var prev = i > 0 ? copy[i - 1] : loop ? copy[n - 1] : copy[i];
                    var next = i < n ? copy[i + 1] : loop ? copy[1] : copy[i];
                    values[i] = (prev + 2f * copy[i] + next) * 0.25f;
                }
            }
        }

        private static string SideName(int side) => side == 0 ? "Left" : "Right";

        private static void ApplyLegs(AnimationClip clip, EditorCurveBinding[,] bindings, AnimationCurve[,] bases, float[,][] delta,
            Footing f, int shiftMuscle, float shift)
        {
            for (var s = 0; s < 2; s++)
            {
                for (var m = 0; m < 3; m++)
                {
                    var curve = new AnimationCurve();
                    for (var i = 0; i <= f.Frames; i++)
                    {
                        var t = i * f.Dt;
                        var value = bases[s, m].Evaluate(t) + delta[s, m][i] + (s * 3 + m == shiftMuscle ? shift : 0f);
                        curve.AddKey(new Keyframe(t, Mathf.Clamp(value, -1f, 1f)));
                    }

                    Smooth(curve);
                    AnimationUtility.SetEditorCurve(clip, bindings[s, m], curve);
                }
            }
        }

        // Damped least squares: (J^T J + lambda I) x = J^T r, by Gaussian elimination with partial pivoting.
        private static float[] SolveDamped(float[,] j, float[] r, float lambda)
        {
            var size = j.GetLength(1);
            var rows = r.Length;
            var a = new float[size, size + 1];
            for (var p = 0; p < size; p++)
            {
                for (var q = 0; q < size; q++)
                {
                    var sum = p == q ? lambda : 0f;
                    for (var k = 0; k < rows; k++)
                        sum += j[k, p] * j[k, q];
                    a[p, q] = sum;
                }

                var b = 0f;
                for (var k = 0; k < rows; k++)
                    b += j[k, p] * r[k];
                a[p, size] = b;
            }

            for (var col = 0; col < size; col++)
            {
                var pivot = col;
                for (var row = col + 1; row < size; row++)
                {
                    if (Mathf.Abs(a[row, col]) > Mathf.Abs(a[pivot, col]))
                        pivot = row;
                }

                for (var k = 0; k <= size; k++)
                    (a[col, k], a[pivot, k]) = (a[pivot, k], a[col, k]);
                if (Mathf.Abs(a[col, col]) < 1e-12f)
                    return new float[size];
                for (var row = 0; row < size; row++)
                {
                    if (row == col)
                        continue;
                    var factor = a[row, col] / a[col, col];
                    for (var k = col; k <= size; k++)
                        a[row, k] -= factor * a[col, k];
                }
            }

            var x = new float[size];
            for (var p = 0; p < size; p++)
                x[p] = a[p, size] / a[p, p];
            return x;
        }

        /// <summary>Per frame: how far the foot must move from the original clip (xz) and how much higher its sole goes (y).</summary>
        private sealed class LegPlan
        {
            public Vector3[] C;
            public bool[] Stance;
        }

        private static LegPlan Plan(Footing f, int s, float speed, bool loop, bool locomotion)
        {
            var n = f.Frames;
            // A looping clip's last frame is its first: work on 0..n-1 circularly and copy frame 0 to n at the end.
            var count = loop ? n : n + 1;
            int Wrap(int i) => loop ? ((i % count) + count) % count : i;
            var plan = new LegPlan { C = new Vector3[n + 1], Stance = new bool[n + 1] };
            var h = f.Height[s];
            var low = new bool[count];
            for (var i = 0; i < count; i++)
                low[i] = h[i] < ContactHeight + PlanMargin;

            // Low stretches (start, length), circular for loops.
            var windows = new List<Vector2Int>();
            var all = true;
            for (var i = 0; i < count; i++)
                all &= low[i];
            if (all)
            {
                windows.Add(new Vector2Int(0, count));
            }
            else
            {
                var first = 0;
                if (loop)
                {
                    while (low[first])
                        first++;
                }

                for (var k = 0; k < count; k++)
                {
                    var i = loop ? Wrap(first + k) : k;
                    if (!low[i] || (k > 0 && low[Wrap(i - 1)] && (loop || i > 0)))
                        continue;
                    var length = 0;
                    while (length < count && (loop || i + length < count) && low[Wrap(i + length)])
                        length++;
                    windows.Add(new Vector2Int(i, length));
                }
            }

            var stance = new bool[count];
            var c = new Vector3[count];
            var set = new bool[count];
            var lift = new float[count];
            var releases = new List<Vector3Int>();   // (end frame, next window start distance, window index)
            foreach (var w in windows)
            {
                // Mean backward travel decides, in locomotion, between a stance and a foot swinging forward low.
                var travel = 0f;
                for (var k = 1; k < w.y; k++)
                    travel += f.Points[s][Wrap(w.x + k)][0].z - f.Points[s][Wrap(w.x + k - 1)][0].z;
                var isStance = w.y >= 4 && (!locomotion || travel <= 0f);
                if (!isStance)
                {
                    var lowest = float.MaxValue;
                    for (var k = 0; k < w.y; k++)
                        lowest = Mathf.Min(lowest, h[Wrap(w.x + k)]);
                    var amount = Mathf.Max(0f, LiftHeight - lowest);
                    for (var k = -3; k < w.y + 3; k++)
                    {
                        var i = Wrap(w.x + k);
                        if (i < 0 || i >= count)
                            continue;
                        var weight = k < 0 ? (4 + k) / 4f : k >= w.y ? (w.y + 3 - k) / 4f : 1f;
                        lift[i] = Mathf.Max(lift[i], amount * Mathf.SmoothStep(0f, 1f, weight));
                    }

                    continue;
                }

                // Planted: the contact vertex does not move (locomotion: moves back at the ground speed).
                var whole = w.y >= count;
                var held = Vector3.zero;
                for (var k = 0; k < w.y; k++)
                {
                    var i = Wrap(w.x + k);
                    var prev = Wrap(i - 1);
                    if (k > 0 && prev >= 0)
                    {
                        var v = f.Index[s][i];
                        var step = f.Shoe[s][i][v] - f.Shoe[s][prev][v];
                        held.x -= step.x;
                        held.z -= step.z + speed * f.Dt;
                    }

                    // Last two frames before lift-off: the sole leaves in short steps (0.5 cm, then 1.5 cm).
                    var target = 0f;
                    var endsInClip = loop || w.x + w.y < count;
                    if (!whole && endsInClip && k == w.y - 2)
                        target = 0.005f;
                    else if (!whole && endsInClip && k == w.y - 1)
                        target = 0.015f;
                    c[i] = new Vector3(held.x, Mathf.Min(h[i], target) - h[i], held.z);
                    stance[i] = true;
                    set[i] = true;
                }

                if (whole)
                {
                    // A foot planted for the whole loop: the slip left at the seam is spread over the cycle.
                    var v = f.Index[s][0];
                    var seam = f.Shoe[s][0][v] - f.Shoe[s][count - 1][v];
                    var close = new Vector3(held.x - seam.x, 0f, held.z - seam.z - speed * f.Dt);
                    for (var k = 0; k < count; k++)
                        c[k] -= new Vector3(close.x, 0f, close.z) * k / count;
                    continue;
                }

                // Let the correction go after lift-off, before the next touch-down.
                var end = w.x + w.y - 1;
                var gap = 0;
                while (gap < count && (loop || end + 1 + gap < count) && !low[Wrap(end + 1 + gap)])
                    gap++;
                releases.Add(new Vector3Int(Wrap(end), Mathf.Min(ReleaseFrames, gap), 0));
            }

            foreach (var r in releases)
            {
                var from = c[r.x];
                for (var k = 1; k <= r.y; k++)
                {
                    var i = Wrap(r.x + k);
                    if (i < 0 || i >= count || set[i])
                        continue;
                    var weight = 1f - Mathf.SmoothStep(0f, 1f, k / (float)r.y);
                    c[i] = new Vector3(from.x * weight, 0f, from.z * weight);
                }
            }

            for (var i = 0; i < count; i++)
            {
                if (!stance[i])
                    c[i].y = lift[i];
                plan.C[i] = c[i];
                plan.Stance[i] = stance[i];
            }

            if (loop)
            {
                plan.C[n] = plan.C[0];
                plan.Stance[n] = plan.Stance[0];
            }

            return plan;
        }
    }
}
