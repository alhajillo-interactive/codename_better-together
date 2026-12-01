// V2 editor tool: renders a contact sheet of the intro animatic (one frame per cut, slate included) from the open IntroCampista
// scene, to review framing and staging at a glance without playing it. Edit mode only: it scrubs the Timeline, lets the
// Cinemachine brain pick the cut's camera and renders the main camera with the intro's canvas moved onto it.
using System.IO;
using BetterTogether.Cinematics.Intro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering.Universal;

namespace BetterTogether.EditorTools.V2
{
    public static class IntroContactSheet
    {
        private const string Output = "Docs/v2/capturas/intro";
        private const int Width = 640, Height = 360, Columns = 6;

        [MenuItem("GnoMore/V2/Hoja de planos de la intro")]
        public static void Menu() => Render(0.6f);

        /// <summary>Renders every cut at <paramref name="at"/> of its length into sheets of 36 frames.</summary>
        public static void Render(float at) => Render(at, -1);

        /// <summary>Renders one cut (by index) at several points of its length into one sheet.</summary>
        public static void RenderCut(int cut) => Render(0f, cut);

        /// <summary>One large frame of a cut (at a fraction of its length), to judge detail and style.</summary>
        public static void RenderFrame(int cut, float at, string path, int width = 1600, int height = 900)
        {
            var director = Object.FindFirstObjectByType<PlayableDirector>();
            var intro = Object.FindFirstObjectByType<IntroDirector>();
            var camera = Camera.main;
            var brain = camera != null ? camera.GetComponent<CinemachineBrain>() : null;
            if (director == null || intro == null || brain == null)
                return;
            var starts = new SerializedObject(intro).FindProperty("_shotStarts");
            var start = starts.GetArrayElementAtIndex(cut).floatValue;
            var end = cut + 1 < starts.arraySize ? starts.GetArrayElementAtIndex(cut + 1).floatValue : (float)director.duration;
            var rt = new RenderTexture(width, height, 24);
            var frame = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previousUpdate = brain.UpdateMethod;
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.ManualUpdate;
            Shader.SetGlobalFloat("_GnoInkStrength", 1f);
            Shader.SetGlobalFloat("_GnoInkThickness", IntroSceneBuilder.TrailerInkThickness);
            try
            {
                director.time = start + (end - start) * at;
                director.Evaluate();
                brain.ManualUpdate();
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                frame.Apply();
                File.WriteAllBytes(path, frame.EncodeToPNG());
            }
            finally
            {
                brain.UpdateMethod = previousUpdate;
                Shader.SetGlobalFloat("_GnoInkStrength", 0f);
                Shader.SetGlobalFloat("_GnoInkThickness", 1f);
                camera.targetTexture = null;
                RenderTexture.active = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(frame);
            }
        }

        /// <summary>Renders the canvas on its own and lays it over the picture (premultiplied "over").</summary>
        private static void Overlay(Camera uiCamera, RenderTexture uiRt, Texture2D ui, Texture2D frame)
        {
            uiCamera.Render();
            RenderTexture.active = uiRt;
            ui.ReadPixels(new Rect(0, 0, uiRt.width, uiRt.height), 0, 0);
            ui.Apply();
            var top = ui.GetPixels32();
            var bottom = frame.GetPixels32();
            for (var i = 0; i < bottom.Length; i++)
            {
                var a = top[i].a / 255f;
                bottom[i] = new Color32((byte)Mathf.Min(255, top[i].r + bottom[i].r * (1f - a)), (byte)Mathf.Min(255, top[i].g + bottom[i].g * (1f - a)),
                    (byte)Mathf.Min(255, top[i].b + bottom[i].b * (1f - a)), 255);
            }

            frame.SetPixels32(bottom);
            frame.Apply();
        }

        private static void Render(float at, int onlyCut)
        {
            var director = Object.FindFirstObjectByType<PlayableDirector>();
            var intro = Object.FindFirstObjectByType<IntroDirector>();
            var camera = Camera.main;
            var brain = camera != null ? camera.GetComponent<CinemachineBrain>() : null;
            var canvas = Object.FindFirstObjectByType<IntroScreen>()?.GetComponent<Canvas>();
            if (director == null || intro == null || brain == null)
            {
                Debug.LogError("[IntroContactSheet] Open the IntroCampista scene first.");
                return;
            }

            var starts = new SerializedObject(intro).FindProperty("_shotStarts");
            var count = starts.arraySize;
            Directory.CreateDirectory(Output);
            var rt = new RenderTexture(Width, Height, 24);
            var uiRt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var frame = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var ui = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            var previousMode = canvas != null ? canvas.renderMode : RenderMode.ScreenSpaceOverlay;
            // The canvas is drawn by its own camera after the picture, with no post-processing: on the main camera the glasses
            // blur and the ink pass also hit the slate and the words, and 3D props closer than the canvas plane covered it (QA T3).
            const int uiLayer = 5;
            var previousMask = camera.cullingMask;
            var layers = new System.Collections.Generic.List<(GameObject go, int layer)>();
            Camera uiCamera = null;
            if (canvas != null)
            {
                foreach (var t in canvas.GetComponentsInChildren<Transform>(true))
                {
                    layers.Add((t.gameObject, t.gameObject.layer));
                    t.gameObject.layer = uiLayer;
                }

                uiCamera = new GameObject("CamaraHojaUI") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
                // URP clears the colour of every base camera, so the canvas renders to its own transparent texture and is
                // laid over the picture afterwards (Over).
                uiCamera.clearFlags = CameraClearFlags.SolidColor;
                uiCamera.backgroundColor = Color.clear;
                uiCamera.cullingMask = 1 << uiLayer;
                uiCamera.nearClipPlane = 0.01f;
                uiCamera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                uiCamera.targetTexture = uiRt;
                camera.cullingMask &= ~(1 << uiLayer);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = uiCamera;
                canvas.planeDistance = 1f;
            }

            // The illustrated look (ink and paper) is switched on by PostProcessLook only in Play: switch it on for the sheet too.
            Shader.SetGlobalFloat("_GnoInkStrength", 1f);
            Shader.SetGlobalFloat("_GnoInkThickness", IntroSceneBuilder.TrailerInkThickness);
            const int perSheet = 36;
            var previousUpdate = brain.UpdateMethod;
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.ManualUpdate;
            try
            {
                // Samples: one per cut at `at`, or six through a single cut.
                var times = new System.Collections.Generic.List<float>();
                for (var i = 0; i < count; i++)
                {
                    if (onlyCut >= 0 && i != onlyCut)
                        continue;
                    var start = starts.GetArrayElementAtIndex(i).floatValue;
                    var end = i + 1 < count ? starts.GetArrayElementAtIndex(i + 1).floatValue : (float)director.duration;
                    if (onlyCut < 0)
                        times.Add(start + (end - start) * at);
                    else
                        for (var k = 0; k < 6; k++)
                            times.Add(start + (end - start) * (0.05f + k * 0.18f));
                }

                for (var sheetIndex = 0; sheetIndex * perSheet < times.Count; sheetIndex++)
                {
                    var first = sheetIndex * perSheet;
                    var cells = Mathf.Min(perSheet, times.Count - first);
                    var rows = Mathf.CeilToInt(cells / (float)Columns);
                    var sheet = new Texture2D(Width * Columns, Height * rows, TextureFormat.RGB24, false);
                    for (var c = 0; c < cells; c++)
                    {
                        director.time = times[first + c];
                        director.Evaluate();
                        brain.ManualUpdate();
                        camera.targetTexture = rt;
                        camera.Render();
                        RenderTexture.active = rt;
                        frame.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                        frame.Apply();
                        if (uiCamera != null)
                            Overlay(uiCamera, uiRt, ui, frame);
                        var x = (c % Columns) * Width;
                        var y = (rows - 1 - c / Columns) * Height;
                        sheet.SetPixels(x, y, Width, Height, frame.GetPixels());
                    }

                    sheet.Apply();
                    var path = onlyCut >= 0 ? $"{Output}/corte-{onlyCut}.png" : $"{Output}/planos-{sheetIndex + 1}.png";
                    File.WriteAllBytes(path, sheet.EncodeToPNG());
                    Object.DestroyImmediate(sheet);
                    Debug.Log($"[IntroContactSheet] {path} ({cells} frames).");
                }
            }
            finally
            {
                brain.UpdateMethod = previousUpdate;
                Shader.SetGlobalFloat("_GnoInkStrength", 0f);
                Shader.SetGlobalFloat("_GnoInkThickness", 1f);
                camera.targetTexture = null;
                RenderTexture.active = null;
                if (canvas != null)
                {
                    canvas.renderMode = previousMode;
                    canvas.worldCamera = null;
                }

                foreach (var (go, layer) in layers)
                    if (go != null)
                        go.layer = layer;
                camera.cullingMask = previousMask;
                if (uiCamera != null)
                    Object.DestroyImmediate(uiCamera.gameObject);

                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(uiRt);
                Object.DestroyImmediate(frame);
                Object.DestroyImmediate(ui);
                director.time = 0;
                director.Evaluate();
            }
        }
    }
}
