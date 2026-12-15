#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace BetterTogether.Diagnostics.AnimQa
{
    /// <summary>One camper run of a test: where it starts and what the "player" does (a coroutine script).</summary>
    public sealed class QaRun
    {
        public string Name;
        public string Steps;
        public Vector3 Start;
        public float Yaw;
        public bool WithIK = true;
        public bool WithDriver = true;
        public bool CheckRestJitter = true;
        public int Seed = 1;
        public int Capacity = 2400;
        public Func<QaCtx, IEnumerator> Script;
        /// <summary>Extra checks on the recorded frames (weight rules...), run before the metrics.</summary>
        public Action<QaRun, List<ProbeFrame>> PostCheck;
        /// <summary>Approved exceptions: (metric, frames, frame index, left foot) -> true skips that violation (counted apart).</summary>
        public Func<QaMetric, IReadOnlyList<ProbeFrame>, int, bool, bool> Exempt;

        // Filled while running.
        public CamperQaRig Rig;
        public readonly List<QaEvent> Events = new List<QaEvent>();
        public List<ProbeFrame> Frames;
        public object State;
        /// <summary>Probe frames that belong to the run: later frames (other runs of the batch still playing) are not measured.</summary>
        public int EndCount = -1;
    }

    /// <summary>What a run's script can do: wait, expect states, report failures.</summary>
    public sealed class QaCtx
    {
        public QaRun Run;
        public CamperQaRig Rig => Run.Rig;
        public CamperQaDriver D => Run.Rig.Driver;
        public Animator A => Run.Rig.Animator;
        /// <summary>Index the probe will give the frame being played now.</summary>
        public int FrameIndex => Run.Rig.Probe.Count;

        public IEnumerator Wait(float seconds)
        {
            var end = Time.time + seconds - 1e-4f;
            while (Time.time < end)
                yield return null;
        }

        public IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++)
                yield return null;
        }

        public bool InState(int layer, string state)
        {
            var hash = Animator.StringToHash(state);
            return A.GetCurrentAnimatorStateInfo(layer).shortNameHash == hash
                || (A.IsInTransition(layer) && A.GetNextAnimatorStateInfo(layer).shortNameHash == hash);
        }

        public bool InTransition(int layer, float minProgress) =>
            A.IsInTransition(layer) && A.GetAnimatorTransitionInfo(layer).normalizedTime >= minProgress;

        /// <summary>Waits until one of the states plays (current or next) on the layer; a timeout is a stuck / missing state (P0).</summary>
        public IEnumerator Expect(int layer, string states, float within, string what)
        {
            var names = states.Split('|');
            var end = Time.time + within;
            while (Time.time <= end)
            {
                foreach (var name in names)
                {
                    if (InState(layer, name))
                        yield break;
                }

                yield return null;
            }

            Fail(QaMetric.Stuck, $"{what}: no llegó a {states} en {within:0.00} s (capa {layer}, quedó en {AnimatorStateNames.Name(A.GetCurrentAnimatorStateInfo(layer).shortNameHash)})",
                within, $"esperado {states} ({what})");
        }

        /// <summary>Waits for a condition; on timeout records a failure (or just a note when <paramref name="judged"/> is false).</summary>
        public IEnumerator WaitUntil(Func<bool> condition, float timeout, string what, bool judged = true)
        {
            var end = Time.time + timeout;
            while (Time.time <= end)
            {
                if (condition())
                    yield break;
                yield return null;
            }

            if (judged)
                Fail(QaMetric.Stuck, what + $" (no ocurrió en {timeout:0.00} s)", timeout, what);
            else
                Note(what + " (no ocurrió)");
        }

        public void Fail(QaMetric metric, string detail, float value = 1f, string context = null) =>
            Run.Events.Add(new QaEvent { Metric = metric, Detail = detail, Value = value, Frame = FrameIndex, Context = context });

        public void Note(string detail) => Run.Events.Add(new QaEvent { Detail = detail, Judged = false, Frame = FrameIndex });

        public void Mark(int marker) => Run.Rig.Probe.Marker = marker;

        public void Walk(bool sprint = false, float stick = 1f)
        {
            D.Move = new Vector2(0f, stick);
            D.Sprint = sprint;
        }

        public void Stop()
        {
            D.Move = Vector2.zero;
            D.Sprint = false;
        }
    }

    /// <summary>
    /// Runs the animation QA tests of the quality manual (2.4) on the real camper without Fusion: builds the arena, the rigs,
    /// plays the scripted runs in parallel (one rig per run, deterministic: 60 fps captured frame rate, fixed seeds), measures
    /// with <see cref="AnimQaMetrics"/> and writes CSV + markdown into Logs/anim-qa/&lt;date&gt;/. Entry point for the Play mode
    /// tests (called by reflection from the test assembly, which cannot reference Assembly-CSharp).
    /// </summary>
    public static partial class AnimQaSuite
    {
        public const int Fps = 60;

        /// <summary>Failure text of the last test (null = it passed). Read by the test wrapper.</summary>
        public static string LastFailure { get; private set; }
        /// <summary>Leg length measured on the avatar (m) and k = leg / 0.9.</summary>
        public static float LegLength { get; private set; }
        public static float K => LegLength / 0.9f;

        private static string _outDir;
        private static QaThresholds _thresholds;

        public static string OutDir
        {
            get
            {
                if (_outDir != null)
                    return _outDir;
                var env = System.Environment.GetEnvironmentVariable("ANIM_QA_OUT");
                var project = Directory.GetParent(Application.dataPath).FullName;
                _outDir = !string.IsNullOrEmpty(env) ? env : Path.Combine(project, "Logs", "anim-qa", DateTime.Now.ToString("yyyy-MM-dd"));
                Directory.CreateDirectory(_outDir);
                return _outDir;
            }
        }

        public static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;

        /// <summary>Runs test <paramref name="id"/> ("02".."13", "99" = summary). Sets <see cref="LastFailure"/>.</summary>
        public static IEnumerator Run(string id)
        {
            LastFailure = null;
            var previousCapture = Time.captureFramerate;
            Time.captureFramerate = Fps;
            AnimQaArena.Create();
            yield return null;
            if (LegLength <= 0f)
                yield return MeasureLeg();
            _thresholds = new QaThresholds(LegLength);
            IEnumerator test = id switch
            {
                "02" => Test02(),
                "03" => Test03(),
                "04" => Test04(),
                "05" => Test05(),
                "06" => Test06(),
                "07" => Test07(),
                "08" => Test08(),
                "09" => Test09(),
                "12" => Test12(),
                "13" => Test13(),
                "99" => Summary(),
                _ => null,
            };
            if (test == null)
                LastFailure = "Prueba desconocida: " + id;
            else
                yield return test;
            Time.captureFramerate = previousCapture;
            AnimQaArena.Destroy();
            yield return null;
        }

        private static IEnumerator MeasureLeg()
        {
            var rig = CamperQaRig.Create("QA_Leg", new Vector3(0f, 0f, -250f), 0f, true, true, 1, 64);
            yield return null;
            yield return null;
            rig.Probe.Bind();
            LegLength = rig.IK != null && rig.IK.LeftLegLength > 0f ? 0.5f * (rig.IK.LeftLegLength + rig.IK.RightLegLength) : rig.Probe.LegLength;
            var c = CultureInfo.InvariantCulture;
            File.WriteAllText(Path.Combine(OutDir, "pierna.txt"),
                $"leg_length_m={LegLength.ToString("0.0000", c)}\nk={K.ToString("0.0000", c)}\nprobe_leg_length_m={rig.Probe.LegLength.ToString("0.0000", c)}\n" +
                $"animator_culling_original={rig.OriginalCulling}\nanimator_update_mode={rig.Animator.updateMode}\napply_root_motion={rig.Animator.applyRootMotion}\n" +
                $"keep_state_on_disable={rig.Animator.keepAnimatorStateOnDisable}\nmodel_scale={rig.Animator.transform.localScale.x.ToString("0.0000", c)}\n");
            rig.Destroy();
            yield return null;
        }

        // ---------------------------------------------------------------- scheduler and batches

        private sealed class Script
        {
            public readonly Stack<IEnumerator> Stack = new Stack<IEnumerator>();
            public bool Done;
        }

        // Advances one script by one frame: nested enumerators run inline, a null yield ends the frame.
        private static void Step(Script s)
        {
            while (s.Stack.Count > 0)
            {
                var top = s.Stack.Peek();
                if (!top.MoveNext())
                {
                    s.Stack.Pop();
                    continue;
                }

                if (top.Current is IEnumerator nested)
                {
                    s.Stack.Push(nested);
                    continue;
                }

                return;
            }

            s.Done = true;
        }

        /// <summary>
        /// Plays every run at once (one rig each), then measures them. Also appends their frames to the test's CSV.
        /// </summary>
        private static IEnumerator Batch(List<QaRun> runs, AnimQaMetrics metrics, TextWriter csv, float maxSeconds = 120f, int warmup = 60)
        {
            foreach (var run in runs)
            {
                run.Events.Clear();
                run.EndCount = -1;
                run.Rig = CamperQaRig.Create(run.Name, run.Start, run.Yaw, run.WithIK, run.WithDriver, run.Seed, run.Capacity);
            }

            for (var i = 0; i < warmup; i++)
                yield return null;

            var scripts = new List<Script>(runs.Count);
            foreach (var run in runs)
            {
                run.Rig.Probe.Bind();
                run.Rig.Probe.Clear();
                run.Rig.Probe.Marker = 0;
                var s = new Script();
                s.Stack.Push(run.Script(new QaCtx { Run = run }));
                scripts.Add(s);
            }

            var deadline = Time.time + maxSeconds;
            while (Time.time < deadline)
            {
                var all = true;
                for (var k = 0; k < scripts.Count; k++)
                {
                    var s = scripts[k];
                    if (s.Done)
                        continue;
                    Step(s);
                    if (s.Done)
                        runs[k].EndCount = runs[k].Rig.Probe.Count; // frames sampled while the script was still running
                    all &= s.Done;
                }

                if (all)
                    break;
                yield return null;
            }

            // One more frame so the last input is recorded.
            yield return null;
            foreach (var run in runs)
            {
                var probe = run.Rig.Probe;
                if (probe.Count >= run.Capacity)
                    metrics.Notes.Add(run.Name + ": el registro se llenó (" + run.Capacity + " frames); se midieron solo los últimos.");
                var count = run.EndCount > 0 && probe.Count < run.Capacity ? Mathf.Min(probe.Count, run.EndCount) : probe.Count;
                run.Frames = new List<ProbeFrame>(count);
                for (var i = 0; i < count; i++)
                    run.Frames.Add(probe.Get(i));
                run.PostCheck?.Invoke(run, run.Frames);
                metrics.Evaluate(run.Frames, run.Name, run.Steps, run.Events, run.CheckRestJitter, run.Exempt);
                probe.WriteCsv(csv, run.Name, count);
                run.Rig.Destroy();
                run.Rig = null;
            }

            csv.Flush();
            yield return null;
        }

        // ---------------------------------------------------------------- outputs

        private static TextWriter OpenCsv(string file)
        {
            var writer = new StreamWriter(Path.Combine(OutDir, file + ".csv"), false, new UTF8Encoding(false));
            writer.WriteLine(CamperFootProbe.CsvHeader());
            return writer;
        }

        /// <summary>Writes the test's markdown fragment and bug table, and sets LastFailure if any metric failed.</summary>
        private static void Finish(string file, string title, string how, AnimQaMetrics metrics, List<QaRun> allRuns, string extra = null)
        {
            metrics.FinishBugs();
            var c = CultureInfo.InvariantCulture;
            var md = new StringBuilder();
            md.AppendLine("## " + title);
            md.AppendLine();
            md.AppendLine(how);
            md.AppendLine();
            md.AppendLine($"Corridas: {metrics.Runs}. Resultado: **{(metrics.AllPass() ? "aprueba" : "falla")}**. CSV: `{file}.csv`.");
            md.AppendLine();
            md.Append(metrics.MarkdownTable());
            if (!string.IsNullOrEmpty(extra))
            {
                md.AppendLine();
                md.AppendLine(extra);
            }

            if (metrics.Notes.Count > 0)
            {
                md.AppendLine();
                md.AppendLine("Notas:");
                var shown = 0;
                foreach (var n in metrics.Notes)
                {
                    if (shown++ >= 20)
                    {
                        md.AppendLine($"- … y {metrics.Notes.Count - 20} más.");
                        break;
                    }

                    md.AppendLine("- " + n);
                }
            }

            File.WriteAllText(Path.Combine(OutDir, file + ".md"), md.ToString(), new UTF8Encoding(false));

            var tsv = new StringBuilder();
            foreach (var b in metrics.Bugs)
            {
                tsv.Append(file).Append('\t').Append(b.Severity).Append('\t').Append(AnimQaMetrics.Name(b.Metric)).Append('\t').Append(b.Context)
                    .Append('\t').Append(b.Owner).Append('\t').Append(b.Runs).Append('\t').Append(b.TotalRuns).Append('\t').Append(b.Frames)
                    .Append('\t').Append(b.Worst.ToString("0.###", c)).Append('\t').Append(AnimQaMetrics.Unit(b.Metric)).Append('\t').Append(b.WorstRun)
                    .Append('\t').Append(b.WorstFrame).Append('\t').Append(b.Foot).Append('\t').Append((b.Steps ?? "").Replace('\t', ' ').Replace('\n', ' '))
                    .Append('\t').Append(metrics.Threshold(b.Metric)).Append('\n');
            }

            File.WriteAllText(Path.Combine(OutDir, file + ".bugs.tsv"), tsv.ToString(), new UTF8Encoding(false));
            if (!metrics.AllPass())
                LastFailure = title + " — " + metrics.FailureSummary() + " (detalle en " + Path.Combine(OutDir, file + ".md") + ")";
        }

        private static IEnumerator Summary()
        {
            var c = CultureInfo.InvariantCulture;
            var md = new StringBuilder();
            md.AppendLine("# QA de animación del campista — resumen automático");
            md.AppendLine();
            md.AppendLine($"Generado: {DateTime.Now:yyyy-MM-dd HH:mm}. Unity {Application.unityVersion}. Largo de pierna (cadera a tobillo, avatar): {LegLength.ToString("0.000", c)} m; k = {K.ToString("0.000", c)}.");
            md.AppendLine();
            var files = Directory.GetFiles(OutDir, "*.md");
            Array.Sort(files, StringComparer.Ordinal);
            foreach (var f in files)
            {
                var name = Path.GetFileName(f);
                if (name.StartsWith("resumen", StringComparison.Ordinal))
                    continue;
                md.AppendLine(File.ReadAllText(f));
                md.AppendLine();
            }

            var bugs = new List<string[]>();
            foreach (var f in Directory.GetFiles(OutDir, "*.bugs.tsv"))
            {
                foreach (var line in File.ReadAllLines(f))
                {
                    if (line.Length > 0)
                        bugs.Add(line.Split('\t'));
                }
            }

            bugs.Sort((a, b) =>
            {
                var s = string.CompareOrdinal(a[1], b[1]);
                if (s != 0) return s;
                return int.Parse(b[7], c).CompareTo(int.Parse(a[7], c));
            });
            md.AppendLine("## Bugs (todos, por gravedad)");
            md.AppendLine();
            md.AppendLine("| # | Gravedad | Título | Estado y transición | Prueba | Frecuencia | Valor (peor) | Umbral | Etapa | Peor caso | Pasos |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            var n = 0;
            foreach (var b in bugs)
            {
                n++;
                md.Append("| ").Append(n).Append(" | ").Append(b[1]).Append(" | ").Append(b[2]).Append(" en ").Append(b[3]).Append(" | ").Append(b[3])
                    .Append(" | ").Append(b[0]).Append(" | ").Append(b[5]).Append('/').Append(b[6]).Append(" corridas, ").Append(b[7]).Append(" frames")
                    .Append(" | ").Append(b[8]).Append(' ').Append(b[9]).Append(" | ").Append(b[14]).Append(" | ").Append(b[4])
                    .Append(" | ").Append(b[10]).Append(" f").Append(b[11]).Append(b[12].Length > 0 ? " (" + b[12] + ")" : "").Append(" | ").Append(b[13]).AppendLine(" |");
            }

            File.WriteAllText(Path.Combine(OutDir, "resumen.md"), md.ToString(), new UTF8Encoding(false));
            yield return null;
        }
    }
}
#endif
