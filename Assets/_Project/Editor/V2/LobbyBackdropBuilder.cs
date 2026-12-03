// V2 editor tool: the lobby's background illustration. The lobby keeps its V1 layout (StartMatch_Canvas: centred room code,
// players list, camper info, status, ready/start buttons over the painted backdrop and its vignette); only the picture
// changes. The picture is a still of the main menu's 3D set (the old man on his phone by the motorhome, the gnomes making off
// with the sausage) from another angle, so it is drawn by the game's own style (bands, coloured shadows, grade).
// Menu: GnoMore/V2/Fondo de la sala. Idempotent: re-renders the PNG and reassigns it. The menu scene is opened only for the
// render and the previous scene setup is restored; nothing in the menu scene is saved.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.EditorTools.V2
{
    public static class LobbyBackdropBuilder
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/UI/StartMatch_Canvas.prefab";
        private const string TexturePath = "Assets/_Project/Sprites/UI/BG/LobbyBG.png";
        private const int Width = 1920;
        private const int Height = 1080;

        // The chosen view of the menu set (set space: the menu camera at the origin looking down +z), tight on one diagonal:
        // the two gnomes with the stolen sausage on the path, bottom left; the old man on his phone by the motorhome, top
        // right, clear of the centred players list.
        private static readonly View Chosen = new("sala-fondo", new Vector3(1.6f, 0.9f, 0.4f), new Vector3(0.4f, 0.7f, 9f), 38f);

        // Other views, rendered to Docs/v2/menus/capturas by Candidates to pick from.
        private static readonly View[] CandidateViews =
        {
            new("sala-fondo-c1", new Vector3(0.6f, 1.1f, -0.4f), new Vector3(1.2f, 0.6f, 9f), 34f),
            new("sala-fondo-c2", new Vector3(1.2f, 1.0f, 0.0f), new Vector3(1.0f, 0.6f, 9f), 36f),
            new("sala-fondo-c3", new Vector3(0.0f, 1.3f, -0.6f), new Vector3(1.0f, 0.5f, 9f), 34f),
            new("sala-fondo-c4", new Vector3(1.6f, 0.9f, 0.4f), new Vector3(0.4f, 0.7f, 9f), 38f),
        };

        private readonly struct View
        {
            public readonly string Name;
            public readonly Vector3 Position;
            public readonly Vector3 Target;
            public readonly float Fov;

            public View(string name, Vector3 position, Vector3 target, float fov)
            {
                Name = name;
                Position = position;
                Target = target;
                Fov = fov;
            }
        }

        [MenuItem("GnoMore/V2/Fondo de la sala")]
        public static void BuildMenu() => Debug.Log($"[LobbyBackdrop] {Build()}");

        [MenuItem("GnoMore/V2/Fondo de la sala (candidatos)")]
        public static void CandidatesMenu() => Debug.Log($"[LobbyBackdrop] {Candidates()}");

        /// <summary>Renders the chosen view into the lobby's backdrop sprite and assigns it to the prefab.</summary>
        public static string Build()
        {
            var rendered = InMenuScene(() => Render(Chosen));
            if (rendered == null)
                return "Not rendered: save or close the open scenes, and leave Play Mode.";

            File.Copy(rendered, TexturePath, true);
            AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(TexturePath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TexturePath);
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var backdrop = root.transform.Find("Panel/Lobby/LobbyBackground");
                if (backdrop == null || !backdrop.TryGetComponent<Image>(out var image))
                    return "Panel/Lobby/LobbyBackground not found.";

                image.sprite = sprite;
                image.preserveAspect = false;
                // Cover the screen at any aspect without stretching the picture (16:10 would squash the characters).
                if (!backdrop.TryGetComponent<AspectRatioFitter>(out var fitter))
                    fitter = backdrop.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = (float)Width / Height;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            return $"Lobby backdrop: {TexturePath}";
        }

        /// <summary>Renders every candidate view to Docs/v2/menus/capturas.</summary>
        public static string Candidates() =>
            InMenuScene(() =>
            {
                foreach (var view in CandidateViews)
                    Render(view);
                return $"{CandidateViews.Length} views in {MainMenuSetBuilder.CaptureFolder}";
            }) ?? "Not rendered: save or close the open scenes, and leave Play Mode.";

        // Opens the menu scene alone, runs the render and puts the previous scenes back. Refuses with other unsaved scenes.
        private static string InMenuScene(System.Func<string> render)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return null;
            // Already the only open scene: render in place (the camera is put back; nothing is opened or saved).
            if (EditorSceneManager.sceneCount == 1 && EditorSceneManager.GetActiveScene().path == MainMenuSetBuilder.ScenePath)
                return render();
            for (var i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty)
                    return null;

            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.OpenScene(MainMenuSetBuilder.ScenePath, OpenSceneMode.Single);
                return render();
            }
            finally
            {
                if (setup.Length > 0)
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        // Moves the menu camera (it carries the URP post-processing) to the view, renders, and puts it back.
        private static string Render(View view)
        {
            var camera = Camera.main;
            if (camera == null)
                return null;
            var t = camera.transform;
            var (position, rotation, fov) = (t.position, t.rotation, camera.fieldOfView);
            try
            {
                t.SetPositionAndRotation(view.Position, Quaternion.LookRotation(view.Target - view.Position));
                camera.fieldOfView = view.Fov;
                return MainMenuSetBuilder.Capture(view.Name, Width, Height);
            }
            finally
            {
                t.SetPositionAndRotation(position, rotation);
                camera.fieldOfView = fov;
            }
        }
    }
}
