#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace BetterTogether.Diagnostics.AnimQa
{
    /// <summary>
    /// Frame strips (PNG) of a test's worst moments, for the visual reviews (manual tests 10, 11 and 14): the worst run is
    /// replayed alone (same start, seed and script, so the same frames) with a side camera, and the 13 frames around the
    /// worst frame are tiled left to right. Needs a graphics device (batchmode without -nographics).
    /// </summary>
    public static partial class AnimQaSuite
    {
        private const int StripHalf = 6;
        private const int StripWidth = 240, StripHeight = 300;

        /// <summary>Strips of the worst moments, then the test's report (see Finish).</summary>
        private static IEnumerator Close(string file, string title, string how, AnimQaMetrics metrics, List<QaRun> runs, string extra = null)
        {
            var report = new StringBuilder();
            if (!string.IsNullOrEmpty(extra))
                report.AppendLine(extra);
            report.AppendLine("Tiras de fotogramas (peores momentos, para las revisiones visuales 10, 11 y 14):");
            yield return Filmstrips(file, metrics, runs, report);
            Finish(file, title, how, metrics, runs, report.ToString());
        }

        private static IEnumerator Filmstrips(string file, AnimQaMetrics metrics, List<QaRun> runs, StringBuilder report, int count = 2)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                report.AppendLine("Tiras de fotogramas: no generadas (sin dispositivo gráfico: Unity corre con -nographics).");
                yield break;
            }

            var byName = new Dictionary<string, QaRun>();
            foreach (var r in runs)
                byName[r.Name] = r;
            var bugs = new List<QaBug>(metrics.Bugs);
            bugs.Sort((a, b) =>
            {
                var s = string.CompareOrdinal(a.Severity, b.Severity);
                return s != 0 ? s : b.Frames.CompareTo(a.Frames);
            });

            var done = 0;
            var used = new HashSet<string>();
            foreach (var bug in bugs)
            {
                if (done >= count)
                    break;
                if (bug.WorstRun == null || !byName.TryGetValue(bug.WorstRun, out var run) || !used.Add(bug.WorstRun + bug.WorstFrame))
                    continue;
                var png = Path.Combine(OutDir, "tiras", $"{file}_{done + 1}_{Safe(run.Name)}_f{bug.WorstFrame}.png");
                var result = new string[1];
                yield return Strip(run, bug.WorstFrame, png, result);
                report.AppendLine($"- Tira {done + 1}: {bug.Severity} {AnimQaMetrics.Name(bug.Metric)} en {bug.Context} — `tiras/{Path.GetFileName(png)}` {result[0]}");
                done++;
            }

            if (done == 0)
                report.AppendLine("Tiras de fotogramas: ninguna (sin bugs en esta prueba).");
        }

        private static string Safe(string name)
        {
            var sb = new StringBuilder(name.Length);
            foreach (var ch in name)
                sb.Append(char.IsLetterOrDigit(ch) ? ch : '_');
            return sb.ToString();
        }

        private static IEnumerator Strip(QaRun spec, int frame, string png, string[] result)
        {
            var run = new QaRun
            {
                Name = spec.Name + "_tira", Start = spec.Start, Yaw = spec.Yaw, WithIK = spec.WithIK, WithDriver = spec.WithDriver,
                Seed = spec.Seed, Capacity = spec.Capacity, Script = spec.Script,
            };
            run.Rig = CamperQaRig.Create(run.Name, run.Start, run.Yaw, run.WithIK, run.WithDriver, run.Seed, run.Capacity);
            for (var i = 0; i < 20; i++)
                yield return null;
            run.Rig.Probe.Bind();
            run.Rig.Probe.Clear();
            var script = new Script();
            script.Stack.Push(run.Script(new QaCtx { Run = run }));

            var cameraObject = new GameObject("QA_StripCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 35f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.82f, 0.86f, 0.9f);
            camera.enabled = false;
            var rt = new RenderTexture(StripWidth, StripHeight, 24);
            camera.targetTexture = rt;
            var strip = new Texture2D(StripWidth * (2 * StripHalf + 1), StripHeight, TextureFormat.RGB24, false);
            var tile = new Texture2D(StripWidth, StripHeight, TextureFormat.RGB24, false);
            var hips = run.Rig.Animator.GetBoneTransform(HumanBodyBones.Hips);
            var captured = 0;
            var variance = 0f;
            var deadline = Time.time + 120f;
            while (!script.Done && Time.time < deadline)
            {
                // At this point the transforms still hold the previous frame's final pose (recorded as index Count - 1).
                var shown = run.Rig.Probe.Count - 1;
                if (shown >= frame - StripHalf && shown <= frame + StripHalf && run.Rig.Root.activeInHierarchy)
                {
                    var model = run.Rig.Animator.transform;
                    var center = hips.position + Vector3.down * 0.25f;
                    camera.transform.position = center + model.right * 2.4f + Vector3.up * 0.15f;
                    camera.transform.LookAt(center);
                    camera.Render();
                    var previous = RenderTexture.active;
                    RenderTexture.active = rt;
                    tile.ReadPixels(new Rect(0, 0, StripWidth, StripHeight), 0, 0);
                    tile.Apply();
                    RenderTexture.active = previous;
                    strip.SetPixels(StripWidth * (shown - frame + StripHalf), 0, StripWidth, StripHeight, tile.GetPixels());
                    var px = tile.GetPixel(StripWidth / 2, StripHeight / 2);
                    variance += Mathf.Abs(px.r - camera.backgroundColor.r) + Mathf.Abs(px.g - camera.backgroundColor.g);
                    captured++;
                }

                if (shown > frame + StripHalf)
                    break;
                Step(script);
                yield return null;
            }

            strip.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(png));
            File.WriteAllBytes(png, strip.EncodeToPNG());
            result[0] = captured == 0 ? "(sin cuadros capturados)" : variance < 0.01f ? $"({captured} cuadros; parecen vacíos: revisar el render en batchmode)" : $"({captured} cuadros, frame central = peor)";
            Object.Destroy(strip);
            Object.Destroy(tile);
            camera.targetTexture = null;
            rt.Release();
            Object.Destroy(rt);
            Object.Destroy(cameraObject);
            run.Rig.Destroy();
            yield return null;
        }
    }
}
#endif
