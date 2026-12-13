// V2 editor tool: the burrow door's open sound and its test shortcut (P in the look-dev Alturas scene only, BurrowKeyLookDev;
// Bryan 2026-12-05). The sound is set by the builder (AlturasBurrowDoor.BurrowDoor); ApplyToScenes() writes the same value into the
// look-dev scene already built, so it doesn't need the full rebuild (raíces ~9 min). Sheet() renders the door closed and open.
using System.IO;
using BetterTogether.Audio;
using BetterTogether.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    public static class BurrowDoorOpenKeyTools
    {
        internal const string OpenSfxPath = "Assets/_Project/Audio/SFX/SFX_CageOpen.asset";

        private static readonly string[] Scenes =
        {
            "Assets/_Project/Scenes/V2/Alturas.unity",
        };

        /// <summary>
        /// Sets every BurrowDoor's open sound in the built scenes (same value the builder sets) and saves them. Scenes that are not
        /// loaded are opened additively and closed again, so whatever is open (even with unsaved changes) is left alone; a loaded
        /// scene with unsaved changes is skipped and reported.
        /// </summary>
        public static string ApplyToScenes()
        {
            if (EditorApplication.isPlaying)
                return "stop play mode first";
            var cue = AssetDatabase.LoadAssetAtPath<SoundCue>(OpenSfxPath);
            if (cue == null)
                return $"{OpenSfxPath} not found";

            var report = "";
            foreach (var path in Scenes)
            {
                var name = Path.GetFileNameWithoutExtension(path);
                var scene = EditorSceneManager.GetSceneByPath(path);
                var wasLoaded = scene.IsValid() && scene.isLoaded;
                if (wasLoaded && scene.isDirty)
                {
                    report += $"{name}: skipped (open with unsaved changes); ";
                    continue;
                }

                if (!wasLoaded)
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                var count = 0;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var door in root.GetComponentsInChildren<BurrowDoor>(true))
                    {
                        var so = new SerializedObject(door);
                        so.FindProperty("_openSfx").objectReferenceValue = cue;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        count++;
                    }
                }

                if (count > 0)
                    EditorSceneManager.SaveScene(scene);
                if (!wasLoaded)
                    EditorSceneManager.CloseScene(scene, true);
                report += $"{name}: {count} door(s); ";
            }

            return report;
        }

        /// <summary>
        /// Contact sheet of the door in the active scene, from inside and outside, closed (top row) and open (bottom row). The hinge
        /// is put back exactly as it was and nothing is saved.
        /// </summary>
        public static string Sheet(string outPath)
        {
            Physics.SyncTransforms();
            var door = Object.FindFirstObjectByType<BurrowDoor>(FindObjectsInactive.Include);
            if (door == null)
                return "no BurrowDoor in the active scene";
            var hinge = door.transform.Find("Bisagra");
            var centre = door.Centre;
            var outward = hinge != null ? hinge.forward : door.transform.forward;
            outward.y = 0f;
            outward.Normalize();
            var side = Vector3.Cross(Vector3.up, outward);

            const int w = 960, h = 640;
            var sheet = new Texture2D(w * 2, h * 2, TextureFormat.RGB24, false);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var go = new GameObject("SheetCam");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.03f;
            cam.targetTexture = rt;
            var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;

            // (eye, look target): from the room at gnome-ish height, and from the clearing outside.
            var views = new[]
            {
                (centre - outward * 3.2f + side * 0.6f + Vector3.up * 0.15f, centre),
                (centre + outward * 4.2f - side * 1.4f + Vector3.up * 0.5f, centre),
            };

            var closed = hinge != null ? hinge.localRotation : Quaternion.identity;
            for (var row = 0; row < 2; row++)
            {
                if (hinge != null)
                    hinge.localRotation = row == 0 ? closed : closed * Quaternion.Euler(0f, -100f, 0f);
                Physics.SyncTransforms();
                for (var col = 0; col < 2; col++)
                {
                    go.transform.position = views[col].Item1;
                    go.transform.LookAt(views[col].Item2);
                    cam.Render();
                    RenderTexture.active = rt;
                    var tile = new Texture2D(w, h, TextureFormat.RGB24, false);
                    tile.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tile.Apply();
                    sheet.SetPixels(col * w, (1 - row) * h, w, h, tile.GetPixels());
                    Object.DestroyImmediate(tile);
                }
            }

            RenderTexture.active = null;
            if (hinge != null)
                hinge.localRotation = closed;
            Object.DestroyImmediate(go);
            rt.Release();
            Object.DestroyImmediate(rt);
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllBytes(outPath, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            return outPath;
        }
    }
}
