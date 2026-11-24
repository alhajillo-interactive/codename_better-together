using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace BetterTogether.Diagnostics
{
    /// <summary>
    /// Development benchmark for a built player: start it with <c>-gnomoreBenchmark &lt;output file&gt;</c> and it parks the main
    /// camera at fixed viewpoints, measures each one (fps, CPU and GPU frame time) and writes a report, then quits.
    /// Does nothing without the argument, so it is harmless in normal builds.
    /// </summary>
    public class SceneBenchmark : MonoBehaviour
    {
        private static readonly (string name, Vector3 position, Vector3 target)[] Views =
        {
            ("general", new Vector3(-6f, 3.2f, -9.5f), new Vector3(-0.5f, 1.4f, 2f)),
            ("bosque", new Vector3(-4.5f, 1.4f, 7.8f), new Vector3(-3f, 2.6f, 16f)),
            ("carnivoras", new Vector3(0f, 1.0f, -3f), new Vector3(6f, 1f, 0f)),
            ("altura gnomo", new Vector3(-8f, 0.35f, -6f), new Vector3(0f, 0.6f, 0f)),
            ("cenital", new Vector3(0f, 26f, -14f), new Vector3(0f, 0f, 0.5f)),
        };

        private string _output;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] != "-gnomoreBenchmark")
                    continue;
                var go = new GameObject("SceneBenchmark");
                DontDestroyOnLoad(go);
                go.AddComponent<SceneBenchmark>()._output = args[i + 1];
                return;
            }
        }

        private IEnumerator Start()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            yield return new WaitForSeconds(3f);

            // The level's own test walker would drive the camera: switch off anything that does.
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (behaviour.GetType().Name == "HeightTestWalker")
                    behaviour.enabled = false;

            var report = new StringBuilder();
            report.AppendLine($"{SystemInfo.graphicsDeviceName} | {SystemInfo.processorType} | {Screen.width}x{Screen.height} | {SystemInfo.graphicsDeviceType}");
            var timings = new FrameTiming[1];
            foreach (var (name, position, target) in Views)
            {
                var camera = Camera.main;
                camera.transform.position = position;
                camera.transform.LookAt(target);
                yield return new WaitForSeconds(1.5f);

                var frames = 0;
                var time = 0f;
                double cpu = 0, gpu = 0;
                var samples = 0;
                var worst = 0f;
                var end = Time.realtimeSinceStartup + 4f;
                while (Time.realtimeSinceStartup < end)
                {
                    yield return null;
                    frames++;
                    time += Time.unscaledDeltaTime;
                    worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
                    {
                        cpu += timings[0].cpuFrameTime;
                        gpu += timings[0].gpuFrameTime;
                        samples++;
                    }
                }

                report.AppendLine($"{name}: {frames / time:0} fps (peor cuadro {worst * 1000f:0} ms) cpu {(samples > 0 ? cpu / samples : 0):0.0} ms gpu {(samples > 0 ? gpu / samples : 0):0.0} ms");
            }

            File.WriteAllText(_output, report.ToString());
            Application.Quit();
        }
    }
}
