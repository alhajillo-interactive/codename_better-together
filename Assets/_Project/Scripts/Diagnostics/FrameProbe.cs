using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace BetterTogether.Diagnostics
{
    /// <summary>
    /// Development probe: averages a few profiler markers over the last frames so a frame can be explained without the Profiler
    /// window (used from the editor CLI). Add it at runtime, wait, read <see cref="Report"/>. Not used in matches.
    /// </summary>
    public class FrameProbe : MonoBehaviour
    {
        private static readonly (ProfilerCategory category, string name)[] Markers =
        {
            (ProfilerCategory.Internal, "Main Thread"),
            (ProfilerCategory.Render, "Render Thread"),
            (ProfilerCategory.Scripts, "BehaviourUpdate"),
            (ProfilerCategory.Scripts, "LateBehaviourUpdate"),
            (ProfilerCategory.Render, "Camera.Render"),
            (ProfilerCategory.Render, "Shadows.RenderShadowMap"),
            (ProfilerCategory.Render, "Gfx.WaitForPresentOnGfxThread"),
            (ProfilerCategory.Particles, "ParticleSystem.Update"),
            (ProfilerCategory.Render, "Gfx.WaitForRenderThread"),
            (ProfilerCategory.Internal, "EditorLoop"),
            (ProfilerCategory.Render, "PostLateUpdate.FinishFrameRendering"),
            (ProfilerCategory.Render, "RenderPipelineManager.DoRenderLoop_Internal()"),
            (ProfilerCategory.Render, "UniversalRenderPipeline.RenderSingleCameraInternal: Main Camera"),
            (ProfilerCategory.Render, "MainLightShadow"),
            (ProfilerCategory.Render, "DrawOpaqueObjects"),
            (ProfilerCategory.Render, "DrawTransparentObjects"),
            (ProfilerCategory.Render, "RenderLoop.ScheduleDraw"),
        };

        private ProfilerRecorder[] _recorders;

        private void OnEnable()
        {
            _recorders = new ProfilerRecorder[Markers.Length];
            for (var i = 0; i < Markers.Length; i++)
                _recorders[i] = ProfilerRecorder.StartNew(Markers[i].category, Markers[i].name, 120);
        }

        private void OnDisable()
        {
            foreach (var recorder in _recorders)
                recorder.Dispose();
        }

        /// <summary>Average milliseconds per marker over the recorded frames.</summary>
        public string Report()
        {
            var sb = new StringBuilder();
            for (var i = 0; i < Markers.Length; i++)
            {
                var recorder = _recorders[i];
                if (!recorder.Valid || recorder.Count == 0)
                {
                    sb.Append(Markers[i].name).Append("=n/a; ");
                    continue;
                }

                double sum = 0;
                for (var s = 0; s < recorder.Count; s++)
                    sum += recorder.GetSample(s).Value;
                sb.Append(Markers[i].name).Append('=').Append((sum / recorder.Count / 1e6).ToString("0.00")).Append("ms; ");
            }

            return sb.ToString();
        }
    }
}
