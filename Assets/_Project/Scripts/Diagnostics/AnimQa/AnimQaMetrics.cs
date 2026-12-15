#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace BetterTogether.Diagnostics.AnimQa
{
    public enum QaMetric
    {
        Slide, Drift, Penetration, Float, Pop, RotationJump, KneeFlip, Overstretch, FootRotation, WeightStep, AirIK, RestJitter,
        Stuck, TPose, Cost, Rule,
    }

    /// <summary>
    /// The thresholds of the quality manual (Docs/animacion-ik/manual-calidad.md, section 2.3), scaled by
    /// k = camper leg length / 0.9 m. Every distance is scaled (the manual says distances are written for a 0.9 m leg);
    /// speeds in m/s too. Angles, frame counts and the CPU budget are not.
    /// </summary>
    public sealed class QaThresholds
    {
        public readonly float K;
        public float ContactHeight => 0.05f * K;
        public float SlideSpeed => 0.2f * K;
        public const float SlideFraction = 0.02f;
        public float StanceDrift => 0.01f * K;
        public float Penetration => 0.005f * K;
        public float FloatHeight => 0.01f * K;
        public const float PopFactor = 3f;
        // Pop: expected speed of a foot = max(its own speed last frame, twice the root's, a floor) — see AnimQaMetrics.
        public float PopFloorSpeed => 0.5f * K;
        public const float RotationStep = 25f;
        public const float KneeFlipMinBend = 15f;  // deg between thigh and shin below which the leg counts as straight
        public float KneeBehind => 0.01f * K;      // tolerance before a knee counts as behind the hip-ankle line
        public const float WorldReach = 1.0f;
        public const float FootAngle = 45f;
        public const float WeightStepMax = 1f / 3f; // 0 -> 1 in no fewer than 3 frames
        public const float AirWeight = 0.001f;
        public const float AirShift = 0.001f;       // CamperIK's LateUpdate may not move the foot in the air (m)
        public const float RestJitter = 0.001f;     // m/s (manual: "less than 1 mm per second"; not scaled: a perception limit)
        public const float CostMs = 0.2f;

        public QaThresholds(float legLength) => K = legLength / 0.9f;
    }

    /// <summary>A failure the scenario saw itself (expected state not reached, weight rule broken), at a recorded frame.</summary>
    public sealed class QaEvent
    {
        public QaMetric Metric;
        public float Value = 1f;
        public int Frame;
        public string Context;
        public string Detail = "";
        public bool Judged = true;
    }

    public sealed class QaBug
    {
        public QaMetric Metric;
        public string Context;      // state / transition at the worst frame
        public string Severity;
        public int Owner;
        public int Runs, TotalRuns, Frames;
        public float Worst;
        public string WorstRun;
        public int WorstFrame;
        public string Foot;
        public string Test;
        public string Steps;
    }

    public sealed class QaMetricStats
    {
        public QaMetric Metric;
        public bool Judged = true;
        public int Violations, Denominator, RunsFailed, Runs;
        public float Worst = float.NegativeInfinity;   // in the metric's unit (see AnimQaMetrics.Unit)
        public float WorstFraction;                    // slide only: worst fraction of contact frames
        public string WorstRun = "";
        public int WorstFrame = -1;
        public string WorstContext = "";
        public string WorstFoot = "";
        public bool Pass => !Judged || RunsFailed == 0;
    }

    /// <summary>Evaluates recorded runs against the thresholds and groups the violations into bugs.</summary>
    public sealed class AnimQaMetrics
    {
        private readonly QaThresholds _t;
        private readonly int _test;
        private readonly string _testName;
        private readonly Dictionary<QaMetric, QaMetricStats> _stats = new Dictionary<QaMetric, QaMetricStats>();
        private readonly Dictionary<string, QaBug> _bugs = new Dictionary<string, QaBug>();
        private readonly HashSet<string> _runBugKeys = new HashSet<string>();
        private readonly HashSet<QaMetric> _runFailed = new HashSet<QaMetric>();
        private int _runs;
        public readonly List<string> Notes = new List<string>();

        public bool JudgeCost;
        public bool JudgeWeights = true;   // off in the pure-clip test (no IK)
        public bool PureClip;              // test 2: owner of contact problems is the clip (stage 4)

        // Approved exceptions of the run being evaluated (null = none) and how many violations they skipped.
        private System.Func<QaMetric, IReadOnlyList<ProbeFrame>, int, bool, bool> _exempt;
        private IReadOnlyList<ProbeFrame> _exemptFrames;
        private readonly Dictionary<QaMetric, int> _exempted = new Dictionary<QaMetric, int>();

        private bool Exempt(QaMetric m, int i, bool left)
        {
            if (_exempt == null || !_exempt(m, _exemptFrames, i, left))
                return false;
            _exempted[m] = _exempted.TryGetValue(m, out var n) ? n + 1 : 1;
            return true;
        }

        public AnimQaMetrics(QaThresholds thresholds, int test, string testName)
        {
            _t = thresholds;
            _test = test;
            _testName = testName;
            foreach (QaMetric m in System.Enum.GetValues(typeof(QaMetric)))
                _stats[m] = new QaMetricStats { Metric = m };
        }

        public IReadOnlyDictionary<QaMetric, QaMetricStats> Stats => _stats;
        public IEnumerable<QaBug> Bugs => _bugs.Values;
        public int Runs => _runs;

        public static string Name(QaMetric m) => m switch
        {
            QaMetric.Slide => "Deslizamiento",
            QaMetric.Drift => "Deriva por apoyo",
            QaMetric.Penetration => "Penetración",
            QaMetric.Float => "Flotación en contacto",
            QaMetric.Pop => "Salto de pose (pop)",
            QaMetric.RotationJump => "Salto de rotación",
            QaMetric.KneeFlip => "Rodilla volteada",
            QaMetric.Overstretch => "Pierna sobreestirada",
            QaMetric.FootRotation => "Rotación del pie",
            QaMetric.WeightStep => "Cambio del peso del IK",
            QaMetric.AirIK => "IK en el aire",
            QaMetric.RestJitter => "Temblor en reposo",
            QaMetric.Stuck => "Estado atascado / esperado",
            QaMetric.TPose => "T-pose",
            QaMetric.Cost => "Costo del IK",
            QaMetric.Rule => "Reglas de peso (tabla 2.1)",
            _ => m.ToString(),
        };

        public string Threshold(QaMetric m)
        {
            var c = CultureInfo.InvariantCulture;
            return m switch
            {
                QaMetric.Slide => $"≤2 % de frames de contacto con v > {_t.SlideSpeed.ToString("0.000", c)} m/s",
                QaMetric.Drift => $"≤ {(_t.StanceDrift * 100f).ToString("0.00", c)} cm por apoyo plantado",
                QaMetric.Penetration => $"≤ {(_t.Penetration * 100f).ToString("0.00", c)} cm",
                QaMetric.Float => $"≤ {(_t.FloatHeight * 100f).ToString("0.00", c)} cm",
                QaMetric.Pop => "≤ 3 × velocidad esperada × dt",
                QaMetric.RotationJump => "≤ 25°/frame",
                QaMetric.KneeFlip => "nunca",
                QaMetric.Overstretch => "≤ 100 % del largo",
                QaMetric.FootRotation => "≤ 45°",
                QaMetric.WeightStep => "≥ 3 frames de 0 a 1",
                QaMetric.AirIK => "peso 0 y sin corrección",
                QaMetric.RestJitter => "< 1 mm/s",
                QaMetric.Stuck => "0 casos",
                QaMetric.TPose => "0 casos",
                QaMetric.Cost => "≤ 0,2 ms/frame",
                QaMetric.Rule => "0 violaciones",
                _ => "",
            };
        }

        public static string Unit(QaMetric m) => m switch
        {
            QaMetric.Slide => "m/s",
            QaMetric.Drift or QaMetric.Penetration or QaMetric.Float or QaMetric.KneeFlip => "cm",
            QaMetric.Pop => "× esperado",
            QaMetric.RotationJump or QaMetric.FootRotation => "°",
            QaMetric.Overstretch => "%",
            QaMetric.WeightStep => "Δpeso/frame",
            QaMetric.AirIK => "peso / mm",
            QaMetric.RestJitter => "mm/s",
            QaMetric.Cost => "ms",
            _ => "",
        };

        public static string Severity(QaMetric m) => m switch
        {
            QaMetric.KneeFlip or QaMetric.Stuck or QaMetric.TPose => "P0",
            QaMetric.Float or QaMetric.FootRotation or QaMetric.RestJitter or QaMetric.Cost => "P2",
            _ => "P1",
        };

        public static string Label(in ProbeFrame f)
        {
            var label = f.InTransition0 ? AnimatorStateNames.Name(f.State0) + "->" + AnimatorStateNames.Name(f.Next0) : AnimatorStateNames.Name(f.State0);
            var arms = f.InTransition1 ? AnimatorStateNames.Name(f.State1) + "->" + AnimatorStateNames.Name(f.Next1) : AnimatorStateNames.Name(f.State1);
            return arms == "Libre" || arms.Length == 0 ? label : label + " | " + arms;
        }

        // Owner stage (manual 2.5): 3 rig/import, 4 clips, 5 Animator, 6 IK, 7 integration.
        private int Owner(QaMetric m, in ProbeFrame f)
        {
            if (PureClip)
                return 4;
            var transition = f.InTransition0 || f.InTransition1;
            return m switch
            {
                QaMetric.Slide => transition ? 5 : 7,
                QaMetric.Drift => transition ? 6 : 7,
                QaMetric.Pop or QaMetric.RotationJump => transition ? 5 : 6,
                QaMetric.Stuck or QaMetric.TPose => 5,
                QaMetric.Overstretch => Mathf.Abs(f.ScaleUp - 1f) > 0.01f ? 7 : 6,
                QaMetric.Cost => 7,
                _ => 6,
            };
        }

        private void Violation(QaMetric m, float value, float excessRatio, string run, int frame, in ProbeFrame f, string foot, string steps, string contextOverride = null)
        {
            var s = _stats[m];
            s.Violations++;
            _runFailed.Add(m);
            if (value > s.Worst)
            {
                s.Worst = value;
                s.WorstRun = run;
                s.WorstFrame = frame;
                s.WorstContext = contextOverride ?? (PureClip ? run : Label(in f));
                s.WorstFoot = foot;
            }

            var context = contextOverride ?? (PureClip ? run : Label(in f));
            var key = m + "|" + context;
            if (!_bugs.TryGetValue(key, out var bug))
            {
                bug = new QaBug
                {
                    Metric = m, Context = context, Severity = Severity(m), Owner = Owner(m, in f), Worst = float.NegativeInfinity,
                    Test = _testName, Steps = steps,
                };
                _bugs[key] = bug;
            }

            bug.Frames++;
            if (_runBugKeys.Add(key))
                bug.Runs++;
            if (value > bug.Worst)
            {
                bug.Worst = value;
                bug.WorstRun = run;
                bug.WorstFrame = frame;
                bug.Foot = foot;
                bug.Steps = steps;
            }

            // A float visible at normal speed (twice the threshold) is P1 (manual 2.3).
            if (m == QaMetric.Float && excessRatio > 2f)
                bug.Severity = "P1";
        }

        /// <summary>Adds a failure found by the scenario itself (expected state not reached, weight rule broken...).</summary>
        public void AddEvent(QaMetric m, float value, string run, int frame, in ProbeFrame f, string steps, string contextOverride = null)
        {
            Violation(m, value, 1f, run, frame, in f, "", steps, contextOverride);
        }

        public void BeginRun()
        {
            _runBugKeys.Clear();
            _runFailed.Clear();
        }

        public void EndRun()
        {
            _runs++;
            foreach (var s in _stats.Values)
            {
                s.Runs++;
                if (_runFailed.Contains(s.Metric))
                    s.RunsFailed++;
            }
        }

        /// <summary>Evaluates one recorded run. <paramref name="frames"/> starts at the first recorded frame.</summary>
        public void Evaluate(IReadOnlyList<ProbeFrame> frames, string run, string steps, IReadOnlyList<QaEvent> events, bool checkRestJitter = true,
            System.Func<QaMetric, IReadOnlyList<ProbeFrame>, int, bool, bool> exempt = null)
        {
            BeginRun();
            _exempt = exempt;
            _exemptFrames = frames;
            _exempted.Clear();
            if (events != null)
            {
                foreach (var e in events)
                {
                    var at = Mathf.Clamp(e.Frame, 0, Mathf.Max(0, frames.Count - 1));
                    var f = frames.Count > 0 ? frames[at] : default;
                    if (e.Judged)
                        AddEvent(e.Metric, e.Value, run, at, in f, steps + (e.Detail.Length > 0 ? " — " + e.Detail : ""), e.Context);
                    else
                        Notes.Add(run + ": " + e.Detail);
                }
            }

            EvaluateFoot(frames, run, steps, true);
            EvaluateFoot(frames, run, steps, false);
            EvaluateBody(frames, run, steps, checkRestJitter);
            if (_exempted.Count > 0)
            {
                var note = new StringBuilder(run).Append(": excepciones aprobadas aplicadas (frames-pie no juzgados):");
                foreach (var kv in _exempted)
                    note.Append(' ').Append(Name(kv.Key)).Append(' ').Append(kv.Value).Append(';');
                Notes.Add(note.ToString());
            }

            _exempt = null;
            _exemptFrames = null;
            EndRun();
        }

        private static FootSample Foot(in ProbeFrame f, bool left) => left ? f.Left : f.Right;

        private void EvaluateFoot(IReadOnlyList<ProbeFrame> frames, string run, string steps, bool left)
        {
            var side = left ? "izq" : "der";
            var n = frames.Count;
            int contactFrames = 0, slideFrames = 0;
            var worstSlide = 0f;
            int worstSlideFrame = -1;
            var stanceDrift = 0f;
            var stanceStart = -1;
            for (var i = 0; i < n; i++)
            {
                var f = frames[i];
                var s = Foot(in f, left);
                var hasNext = i + 1 < n;
                var nextHeight = hasNext ? Foot(frames[i + 1], left).SoleHeight : s.SoleHeight;
                var contact = s.SoleHeight < _t.ContactHeight && nextHeight < _t.ContactHeight;

                // Penetration: any frame.
                if (!float.IsInfinity(s.SoleHeight) && s.SoleHeight < -_t.Penetration)
                    Violation(QaMetric.Penetration, -s.SoleHeight * 100f, -s.SoleHeight / _t.Penetration, run, i, in f, side, steps);

                if (contact)
                {
                    var sliding = s.ContactSpeed > _t.SlideSpeed;
                    // An approved slide exception takes the frame out of the slide count (numerator and denominator).
                    var slideJudged = !Exempt(QaMetric.Slide, i, left);
                    if (slideJudged)
                        contactFrames++;
                    if (sliding && slideJudged)
                    {
                        slideFrames++;
                        if (s.ContactSpeed > worstSlide)
                        {
                            worstSlide = s.ContactSpeed;
                            worstSlideFrame = i;
                        }
                    }

                    // Planted = in contact and not moving faster than the slide speed (the foot should rest on the ground).
                    if (!sliding && s.SoleHeight > _t.FloatHeight && !Exempt(QaMetric.Float, i, left))
                        Violation(QaMetric.Float, s.SoleHeight * 100f, s.SoleHeight / _t.FloatHeight, run, i, in f, side, steps);
                    if (!sliding && s.FootNormalAngle > QaThresholds.FootAngle)
                        Violation(QaMetric.FootRotation, s.FootNormalAngle, s.FootNormalAngle / QaThresholds.FootAngle, run, i, in f, side, steps);

                    // Drift: creep of the contact point along one continuous planted stance. A frame sliding faster
                    // than the slide speed ends the stance (it is a slide, judged above), so a foot that never
                    // leaves the contact height does not turn a whole walk into one 5 m "stance".
                    if (!sliding)
                    {
                        if (stanceStart < 0)
                        {
                            stanceStart = i;
                            stanceDrift = 0f;
                        }
                        else
                        {
                            stanceDrift += s.ContactSpeed * f.Dt;
                        }
                    }
                    else if (stanceStart >= 0)
                    {
                        CloseStance(frames, stanceStart, i - 1, stanceDrift, run, steps, side, left);
                        stanceStart = -1;
                    }
                }
                else if (stanceStart >= 0)
                {
                    CloseStance(frames, stanceStart, i - 1, stanceDrift, run, steps, side, left);
                    stanceStart = -1;
                }

                // Pop: displacement of the ankle against what the previous frame predicts.
                if (i > 0 && f.Dt > 0f && frames[i - 1].Dt > 0f)
                {
                    var p = Foot(frames[i - 1], left);
                    var expected = Mathf.Max(p.AnkleStep / frames[i - 1].Dt, Mathf.Max(2f * f.RootSpeed, _t.PopFloorSpeed));
                    var ratio = s.AnkleStep / (expected * f.Dt);
                    if (ratio > QaThresholds.PopFactor && !Exempt(QaMetric.Pop, i, left))
                        Violation(QaMetric.Pop, ratio, ratio / QaThresholds.PopFactor, run, i, in f, side, steps);
                }

                if (s.MaxJointStep > QaThresholds.RotationStep && !Exempt(QaMetric.RotationJump, i, left))
                    Violation(QaMetric.RotationJump, s.MaxJointStep, s.MaxJointStep / QaThresholds.RotationStep, run, i, in f, side, steps);
                // Knee flip needs a bent knee: on a (nearly) straight leg the knee's side of the hip-ankle line is
                // noise of a few mm, not a knee bending backwards.
                if (s.KneeForward < -_t.KneeBehind && s.KneeAngle >= QaThresholds.KneeFlipMinBend)
                    Violation(QaMetric.KneeFlip, -s.KneeForward * 100f, -s.KneeForward / _t.KneeBehind, run, i, in f, side, steps);
                if (s.WorldReach > QaThresholds.WorldReach)
                    Violation(QaMetric.Overstretch, s.WorldReach * 100f, s.WorldReach, run, i, in f, side, steps);
            }

            if (stanceStart >= 0)
                CloseStance(frames, stanceStart, n - 1, stanceDrift, run, steps, side, left);

            var slide = _stats[QaMetric.Slide];
            slide.Denominator += contactFrames;
            if (contactFrames > 0)
            {
                var fraction = slideFrames / (float)contactFrames;
                if (fraction > QaThresholds.SlideFraction)
                {
                    // One bug entry for the run, located at its worst sliding frame.
                    var wf = frames[worstSlideFrame];
                    Violation(QaMetric.Slide, worstSlide, fraction / QaThresholds.SlideFraction, run, worstSlideFrame, in wf, side, steps);
                    slide.Violations += slideFrames - 1;
                    slide.WorstFraction = Mathf.Max(slide.WorstFraction, fraction);
                }
                else
                {
                    slide.WorstFraction = Mathf.Max(slide.WorstFraction, fraction);
                }
            }
        }

        private void CloseStance(IReadOnlyList<ProbeFrame> frames, int from, int to, float drift, string run, string steps, string side, bool left)
        {
            _stats[QaMetric.Drift].Denominator++;
            if (to - from < 2 || drift <= _t.StanceDrift || Exempt(QaMetric.Drift, from, left))
                return;
            var f = frames[from];
            Violation(QaMetric.Drift, drift * 100f, drift / _t.StanceDrift, run, from, in f, side, steps);
        }

        private static readonly int Locomotion = Animator.StringToHash("Locomocion");
        private static readonly int Free = Animator.StringToHash("Libre");
        private static readonly int Jump = Animator.StringToHash("Salto");
        private static readonly int Fall = Animator.StringToHash("Caida");

        private void EvaluateBody(IReadOnlyList<ProbeFrame> frames, string run, string steps, bool checkRestJitter)
        {
            var n = frames.Count;
            var tposeRun = 0;
            var restTime = 0f;
            var restPath = 0f;
            for (var i = 0; i < n; i++)
            {
                var f = frames[i];
                if (JudgeWeights && i > 0)
                {
                    var step = Mathf.Abs(f.FeetWeight - frames[i - 1].FeetWeight);
                    _stats[QaMetric.WeightStep].Denominator++;
                    if (step > QaThresholds.WeightStepMax + 1e-4f)
                        Violation(QaMetric.WeightStep, step, step / QaThresholds.WeightStepMax, run, i, in f, "", steps);
                }

                // Air: the movement's airborne flag (IsJump) and a jump / fall state on the base layer.
                var aerialState = f.State0 == Jump || f.State0 == Fall || (f.InTransition0 && (f.Next0 == Jump || f.Next0 == Fall));
                if (JudgeWeights && f.Jump && aerialState)
                {
                    _stats[QaMetric.AirIK].Denominator++;
                    var shift = Mathf.Max(f.Left.PreLateShift, f.Right.PreLateShift);
                    if (f.FeetWeight > QaThresholds.AirWeight || shift > QaThresholds.AirShift)
                        Violation(QaMetric.AirIK, Mathf.Max(f.FeetWeight, shift * 1000f), 1f, run, i, in f, f.FeetWeight > QaThresholds.AirWeight ? "peso" : "suelo", steps);
                }

                // T-pose: arms level and out to the sides, legs straight, for 3 frames.
                var tpose = f.ArmsLevel < 0.17f && f.ArmsSideways > 0.95f && f.Left.Reach > 0.99f && f.Right.Reach > 0.99f;
                tposeRun = tpose ? tposeRun + 1 : 0;
                if (tposeRun == 3)
                    Violation(QaMetric.TPose, 1f, 1f, run, i, in f, "", steps);

                if (JudgeCost && f.IKTicks > 0)
                {
                    var ms = (float)(f.IKTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
                    _stats[QaMetric.Cost].Denominator++;
                    if (ms > QaThresholds.CostMs)
                        Violation(QaMetric.Cost, ms, ms / QaThresholds.CostMs, run, i, in f, "", steps);
                }

                // Rest jitter: standing idle (no move, no transition, arms free) for at least half a second.
                var resting = checkRestJitter && f.State0 == Locomotion && !f.InTransition0 && f.Movement < 0.01f && f.RootSpeed < 0.001f
                    && (f.State1 == Free || f.State1 == 0) && !f.InTransition1 && f.Left.SoleHeight < _t.ContactHeight && f.Right.SoleHeight < _t.ContactHeight;
                if (resting && i > 0)
                {
                    restTime += f.Dt;
                    if (restTime > 0.5f)
                        restPath += Mathf.Max(f.Left.ContactSpeed, f.Right.ContactSpeed) * f.Dt;
                }
                else
                {
                    CloseRest(frames, i, restTime, restPath, run, steps);
                    restTime = restPath = 0f;
                }
            }

            CloseRest(frames, n - 1, restTime, restPath, run, steps);
        }

        private void CloseRest(IReadOnlyList<ProbeFrame> frames, int at, float time, float path, string run, string steps)
        {
            if (time < 1.5f)
                return;
            _stats[QaMetric.RestJitter].Denominator++;
            var speed = path / (time - 0.5f);
            if (speed >= QaThresholds.RestJitter)
            {
                var f = frames[Mathf.Max(0, at - 1)];
                Violation(QaMetric.RestJitter, speed * 1000f, speed / QaThresholds.RestJitter, run, at, in f, "", steps);
            }
        }

        // ---------------------------------------------------------------- report

        public string MarkdownTable()
        {
            var c = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("| Métrica | Resultado | Peor valor | Umbral | Corridas con falla | Violaciones | Peor corrida / frame | Estado o transición |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (QaMetric m in System.Enum.GetValues(typeof(QaMetric)))
            {
                var s = _stats[m];
                if (!Applicable(m, s))
                {
                    sb.Append("| ").Append(Name(m)).AppendLine(" | n/a | | | | | | |");
                    continue;
                }

                var worst = s.Violations == 0 ? "—" : s.Worst.ToString("0.###", c) + " " + Unit(m);
                if (m == QaMetric.Slide)
                    worst = (s.WorstFraction * 100f).ToString("0.0", c) + " % de contacto" + (s.Violations > 0 ? $" (máx {s.Worst.ToString("0.00", c)} m/s)" : "");
                sb.Append("| ").Append(Name(m)).Append(" | ").Append(s.Pass ? "aprueba" : "**falla**").Append(" | ").Append(worst)
                    .Append(" | ").Append(Threshold(m)).Append(" | ").Append(s.RunsFailed).Append('/').Append(s.Runs)
                    .Append(" | ").Append(s.Violations).Append(s.Denominator > 0 ? " / " + s.Denominator : "")
                    .Append(" | ").Append(s.Violations > 0 ? s.WorstRun + " f" + s.WorstFrame + (s.WorstFoot.Length > 0 ? " (" + s.WorstFoot + ")" : "") : "")
                    .Append(" | ").Append(s.Violations > 0 ? s.WorstContext : "").AppendLine(" |");
            }

            return sb.ToString();
        }

        private bool Applicable(QaMetric m, QaMetricStats s)
        {
            if (!s.Judged)
                return false;
            if (s.Violations > 0)
                return true;
            return m switch
            {
                QaMetric.Cost => JudgeCost,
                QaMetric.WeightStep or QaMetric.AirIK => JudgeWeights && s.Denominator > 0,
                QaMetric.RestJitter or QaMetric.Drift => s.Denominator > 0,
                _ => true,
            };
        }

        public bool AllPass()
        {
            foreach (var s in _stats.Values)
            {
                if (!s.Pass)
                    return false;
            }

            return true;
        }

        public string FailureSummary()
        {
            var sb = new StringBuilder();
            foreach (var s in _stats.Values)
            {
                if (!s.Pass)
                    sb.Append(Name(s.Metric)).Append(": ").Append(s.RunsFailed).Append('/').Append(s.Runs).Append(" corridas, peor ")
                        .Append(s.Worst.ToString("0.###", CultureInfo.InvariantCulture)).Append(' ').Append(Unit(s.Metric)).Append(" en ")
                        .Append(s.WorstContext).Append("; ");
            }

            return sb.ToString();
        }

        public void FinishBugs()
        {
            foreach (var b in _bugs.Values)
                b.TotalRuns = _runs;
        }
    }
}
#endif
