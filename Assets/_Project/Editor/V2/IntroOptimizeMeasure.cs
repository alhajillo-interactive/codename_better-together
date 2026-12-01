// V2 editor tool (optimizacion-1): measures the intro's rendering cost per cut (UnityStats + CPU time of a camera render)
// and frame times in Play. Editor only; nothing here ships in the scene.
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using BetterTogether.Cinematics.Intro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;

namespace BetterTogether.EditorTools.V2
{
    public static class IntroOptimizeMeasure
    {
        private static readonly float[] Instants = { 0.1f, 0.5f, 0.9f };

        /// <summary>Per cut and instant: triangles, batches, set-pass calls, skinned meshes and CPU ms of a render. Writes a CSV.</summary>
        public static string Stats(string csvPath, int width = 960, int height = 540)
        {
            var director = Object.FindFirstObjectByType<PlayableDirector>();
            var intro = Object.FindFirstObjectByType<IntroDirector>();
            var camera = Camera.main;
            var brain = camera.GetComponent<CinemachineBrain>();
            var starts = new SerializedObject(intro).FindProperty("_shotStarts");
            var rt = new RenderTexture(width, height, 24);
            var sb = new StringBuilder("cut,at,triangles,batches,setPass,skinned,cpuMs\n");
            long totalTris = 0, totalBatches = 0, totalSetPass = 0;
            double totalMs = 0;
            var samples = 0;
            var previousUpdate = brain.UpdateMethod;
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.ManualUpdate;
            Shader.SetGlobalFloat("_GnoInkStrength", 1f);
            try
            {
                for (var cut = 0; cut < starts.arraySize; cut++)
                {
                    var start = starts.GetArrayElementAtIndex(cut).floatValue;
                    var end = cut + 1 < starts.arraySize ? starts.GetArrayElementAtIndex(cut + 1).floatValue : (float)director.duration;
                    foreach (var at in Instants)
                    {
                        director.time = start + (end - start) * at;
                        director.Evaluate();
                        brain.ManualUpdate();
                        camera.targetTexture = rt;
                        camera.Render();
                        var watch = Stopwatch.StartNew();
                        camera.Render();
                        watch.Stop();
                        var ms = watch.Elapsed.TotalMilliseconds;
                        // UnityStats only refreshes from the Game view, so the camera's own CPU culling is counted here instead.
                        var (tris, visible, materials, active) = CountVisible(camera);
                        sb.AppendLine($"{cut},{at:0.0},{tris},{visible},{materials},{active},{ms:0.00}");
                        totalTris += tris;
                        totalBatches += visible;
                        totalSetPass += materials;
                        totalMs += ms;
                        samples++;
                    }
                }
            }
            finally
            {
                brain.UpdateMethod = previousUpdate;
                Shader.SetGlobalFloat("_GnoInkStrength", 0f);
                camera.targetTexture = null;
                Object.DestroyImmediate(rt);
                director.time = 0;
                director.Evaluate();
            }

            File.WriteAllText(csvPath, sb.ToString());
            return $"samples={samples} avgTris={totalTris / samples} avgRenderers={totalBatches / samples} avgMaterials={totalSetPass / samples} avgCpuMs={totalMs / samples:0.00}";
        }

        private static readonly string[] TimeProps = { "_WindSpeed", "_WaveSpeed", "_GlowPulse" };
        private static readonly Dictionary<(Material, string), float> FrozenMaterials = new();
        private static readonly Dictionary<Unity.Cinemachine.CinemachineBasicMultiChannelPerlin, (float amp, float freq)> FrozenNoise = new();

        /// <summary>Stops the shaders' wind and the cameras' handheld noise (both follow real time), so two renders of the same
        /// frame are identical and sheets can be compared by pixel. Call again with false to restore everything.</summary>
        public static string Freeze(bool on)
        {
            if (on)
            {
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    foreach (var m in r.sharedMaterials)
                        if (m != null)
                            foreach (var prop in TimeProps)
                                if (m.HasProperty(prop) && !FrozenMaterials.ContainsKey((m, prop)))
                                {
                                    FrozenMaterials[(m, prop)] = m.GetFloat(prop);
                                    m.SetFloat(prop, 0f);
                                }

                foreach (var noise in Object.FindObjectsByType<Unity.Cinemachine.CinemachineBasicMultiChannelPerlin>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (!FrozenNoise.ContainsKey(noise))
                    {
                        FrozenNoise[noise] = (noise.AmplitudeGain, noise.FrequencyGain);
                        noise.AmplitudeGain = 0f;
                    }
            }
            else
            {
                foreach (var kv in FrozenMaterials)
                    if (kv.Key.Item1 != null)
                        kv.Key.Item1.SetFloat(kv.Key.Item2, kv.Value);
                foreach (var kv in FrozenNoise)
                    if (kv.Key != null)
                        kv.Key.AmplitudeGain = kv.Value.amp;
            }

            var summary = $"frozen materials={FrozenMaterials.Count} noise={FrozenNoise.Count} on={on}";
            if (!on)
            {
                FrozenMaterials.Clear();
                FrozenNoise.Clear();
            }

            return summary;
        }

        private static readonly Dictionary<Mesh, int> MeshTriangles = new();

        /// <summary>Triangles, renderers and distinct materials inside the camera frustum, plus the active renderer count.</summary>
        private static (long tris, int renderers, int materials, int active) CountVisible(Camera camera)
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(camera);
            var mats = new HashSet<Material>();
            long tris = 0;
            var visible = 0;
            var active = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled)
                    continue;
                active++;
                if (!GeometryUtility.TestPlanesAABB(planes, r.bounds))
                    continue;
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer smr)
                    mesh = smr.sharedMesh;
                else if (r.TryGetComponent<MeshFilter>(out var mf))
                    mesh = mf.sharedMesh;
                if (mesh == null)
                    continue;
                if (!MeshTriangles.TryGetValue(mesh, out var count))
                {
                    for (var i = 0; i < mesh.subMeshCount; i++)
                        count += (int)(mesh.GetIndexCount(i) / 3);
                    MeshTriangles[mesh] = count;
                }

                tris += count;
                visible++;
                foreach (var m in r.sharedMaterials)
                    if (m != null)
                        mats.Add(m);
            }

            return (tris, visible, mats.Count, active);
        }

        // ---------- Play frame times ----------

        private static readonly List<float> Frames = new();
        private static bool _recording;
        private static float _startedAt;
        private static int _lastFrame;

        /// <summary>Starts recording an unscaled delta per rendered frame (call right after entering Play).</summary>
        public static void BeginPlayRecording()
        {
            Frames.Clear();
            _recording = true;
            _startedAt = -1f;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            _lastFrame = -1;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
        }

        private static void Tick()
        {
            if (!_recording || !Application.isPlaying || Time.frameCount == _lastFrame)
                return;
            _lastFrame = Time.frameCount;
            if (_startedAt < 0f)
                _startedAt = Time.realtimeSinceStartup;
            // Skip the first second (loading, shader warm-up).
            if (Time.realtimeSinceStartup - _startedAt > 1f)
                Frames.Add(Time.unscaledDeltaTime);
        }

        /// <summary>Seconds recorded, mean and p95 frame time in ms.</summary>
        public static string PlayResult()
        {
            _recording = false;
            EditorApplication.update -= Tick;
            if (Frames.Count == 0)
                return "no frames";
            var sorted = new List<float>(Frames);
            sorted.Sort();
            double sum = 0;
            foreach (var f in sorted)
                sum += f;
            var p95 = sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * 0.95f))];
            var p99 = sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * 0.99f))];
            return $"frames={sorted.Count} seconds={sum:0.0} meanMs={sum / sorted.Count * 1000:0.00} p95Ms={p95 * 1000:0.00} p99Ms={p99 * 1000:0.00} res={Screen.width}x{Screen.height}";
        }
    }
}
