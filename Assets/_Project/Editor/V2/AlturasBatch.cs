// Batch entry point (Unity -batchmode -executeMethod BetterTogether.EditorTools.V2.AlturasBatch.BuildAndCapture):
// rebuilds the dressed heights level (standalone and network) and renders a few shots of the standalone scene to
// the folder given in the GNOMORE_SHOTS environment variable. For when the editor is not open.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    public static class AlturasBatch
    {
        public static void BuildAndCapture()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            HeightsBlockoutBuilder.Build();
            var folder = System.Environment.GetEnvironmentVariable("GNOMORE_SHOTS");
            if (!string.IsNullOrEmpty(folder))
                Capture(folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            HeightsBlockoutBuilder.BuildNetwork();
        }

        private static void Capture(string folder)
        {
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/V2/Alturas.unity");
            var camera = Camera.main;
            if (camera == null)
                return;

            Shot(camera, folder, "vestido_a", new Vector3(-6f, 3.2f, -9.5f), new Vector3(-0.5f, 1.4f, 2f));
            Shot(camera, folder, "vestido_b", new Vector3(7f, 2.6f, -8f), new Vector3(0f, 1.6f, 2f));
            Shot(camera, folder, "vestido_c", new Vector3(-3f, 1.0f, -3.5f), new Vector3(-6f, 1.6f, 6f));
            Shot(camera, folder, "vestido_d", new Vector3(3.5f, 1.2f, -1.5f), new Vector3(9f, 1.8f, -2f));
            Shot(camera, folder, "vestido_norte", new Vector3(-4.5f, 1.4f, 7.8f), new Vector3(-3f, 2.6f, 16f));
            Shot(camera, folder, "vestido_cenital", new Vector3(0f, 26f, -14f), new Vector3(0f, 0f, 0.5f));
        }

        private static void Shot(Camera camera, string folder, string name, Vector3 position, Vector3 target)
        {
            camera.transform.position = position;
            camera.transform.LookAt(target);
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), texture.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(texture);
            rt.Release();
        }
    }
}
