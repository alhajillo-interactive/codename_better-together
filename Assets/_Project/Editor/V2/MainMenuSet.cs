// V2 editor tool: the 3D set behind the main menu (Docs/v2/menus/menu-principal-estudio.html, option A «De puntillas»).
// Nothing is modelled: the set reuses the Alturas style assets (plants, mushrooms, trees, light pools, halos, beams, grade),
// the camper's motorhome and folding chair, the old man's puppet and the gnome's visual model, recomposed for one camera:
// - three gnomes tiptoe in single file along an S path towards the old man, asleep in his chair under the motorhome;
// - a giant mushroom frames the logo (cap) and the menu column (stem); ferns and fronds close the other corners;
// - warm pools on the gnome side, cold cyan on the old man's side; a beam from the canopy gap falls on the lead gnome.
// Visual only (no colliders, no network). Idempotent: the "MenuSet" root is rebuilt on every run. Menu: GnoMore/V2/Construir set del menú.
using System.Collections.Generic;
using System.IO;
using BetterTogether.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    public static class MainMenuSetBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        public const string CaptureFolder = "Docs/v2/menus/capturas";

        [MenuItem("GnoMore/V2/Construir set del menú")]
        public static void BuildMenu() => Build();

        /// <summary>Opens the main menu scene, rebuilds the set and saves the scene.</summary>
        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return "Leave Play Mode first.";

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var report = AlturasDressing.BuildMainMenuSet();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return report;
        }

        /// <summary>Like Capture, with the overlay canvases drawn too (switched to camera space only for the render).</summary>
        public static string CaptureWithUi(string name, int width, int height, string panel = "MainMenu")
        {
            var camera = Camera.main;
            // In edit mode every panel is laid out at once (the controller hides them at run time): show only one.
            var shown = new List<(GameObject go, bool active)>();
            var main = GameObject.Find("Canvas");
            if (main != null)
                foreach (Transform child in main.transform)
                {
                    shown.Add((child.gameObject, child.gameObject.activeSelf));
                    child.gameObject.SetActive(child.name == panel);
                }

            var canvases = new List<(Canvas canvas, RenderMode mode, Camera cam, float distance)>();
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    if (canvas.gameObject != main)
                    {
                        shown.Add((canvas.gameObject, true));
                        canvas.gameObject.SetActive(false);
                        continue;
                    }

                    canvases.Add((canvas, canvas.renderMode, canvas.worldCamera, canvas.planeDistance));
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 0.2f;
                }

            try
            {
                // Button tints only run in play mode: show the first item focused and the rest at rest.
                var first = true;
                if (main != null)
                    foreach (var button in main.GetComponentsInChildren<UnityEngine.UI.Button>())
                    {
                        if (button.targetGraphic != null)
                            button.targetGraphic.canvasRenderer.SetColor(first ? button.colors.selectedColor : button.colors.normalColor);
                        first = false;
                    }

                Canvas.ForceUpdateCanvases();
                return Capture(name, width, height);
            }
            finally
            {
                foreach (var (canvas, mode, cam, distance) in canvases)
                {
                    canvas.renderMode = mode;
                    canvas.worldCamera = cam;
                    canvas.planeDistance = distance;
                }

                foreach (var (go, active) in shown)
                    go.SetActive(active);
            }
        }

        /// <summary>
        /// Contact sheet helper: one gnome per clip, posed at the given phase, far from the set, each rendered from 3/4 front
        /// to Docs/v2/menus/capturas/clip-{name}.png. The temporary gnomes are removed afterwards (the scene is not saved).
        /// </summary>
        public static string ClipSheet(string clips, float phase)
        {
            var names = clips.Split(',');
            var parent = new GameObject("HojaClips").transform;
            try
            {
                for (var i = 0; i < names.Length; i++)
                {
                    var at = new Vector3(200f + i * 3f, 0f, 200f);
                    var gnome = AlturasDressing.PreviewGnome(parent, names[i].Trim(), phase, at);
                    if (gnome == null)
                        continue;
                    var centre = StyleTestBuilder.MeasureBounds(gnome).center;
                    CaptureView($"clip-{names[i].Trim()}", centre + new Vector3(0.45f, 0.05f, -0.75f), centre, 32f);
                }
            }
            finally
            {
                Object.DestroyImmediate(parent.gameObject);
            }

            return $"{names.Length} clips";
        }

        /// <summary>Renders a temporary camera looking at a point (close-ups to tune poses).</summary>
        public static string CaptureView(string name, Vector3 position, Vector3 target, float fov)
        {
            var main = Camera.main;
            var go = new GameObject("CapturaTemporal");
            try
            {
                var camera = go.AddComponent<Camera>();
                camera.CopyFrom(main);
                camera.fieldOfView = fov;
                go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
                main.enabled = false;
                go.tag = "MainCamera";
                return Capture(name, 960, 960);
            }
            finally
            {
                main.enabled = true;
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>Renders the menu camera at the given size to Docs/v2/menus/capturas/{name}.png (3D only, no UI).</summary>
        public static string Capture(string name, int width, int height)
        {
            var camera = Camera.main;
            if (camera == null)
                return "No main camera.";

            foreach (var system in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                system.Simulate(6f, true, true);

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var previous = camera.targetTexture;
            camera.targetTexture = rt;
            camera.Render();
            camera.targetTexture = previous;
            RenderTexture.active = rt;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory(CaptureFolder);
            var path = $"{CaptureFolder}/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            rt.Release();
            Object.DestroyImmediate(rt);
            return path;
        }
    }

    internal static partial class AlturasDressing
    {
        private const string MenuRootName = "MenuSet";
        private const string GnomePrefabPath = "Assets/_Project/Prefabs/Gnome.prefab";
        private const string GnomeClipFolder = "Assets/_Project/Models/GnomoAnimation/V2";

        // Camera: at a gnome's eye height, tilted up so the horizon falls on the lower third and the canopy frames the logo.
        private static readonly Vector3 MenuCameraPosition = new(0f, 0.35f, 0f);
        private static readonly Vector3 MenuCameraEuler = new(-7f, 0f, 0f);
        private const float MenuCameraFov = 40f;

        // Subjects. One gnome right against the lens, filling the frame's height, playing with the camera; behind him two
        // gnomes run off from the old man's camp towards the forest: the first with the stolen sausage in his hand, the second
        // looking back over his shoulder.
        private static readonly Vector3 CloseGnome = new(0.36f, 0f, 0.95f);
        private static readonly Vector3 LeadGnome = new(-0.2f, 0f, 3.0f);
        private static readonly Vector3 LootGnome = new(0.45f, 0f, 3.9f);
        private static readonly Vector3 OldMan = new(2.75f, 0f, 8.6f);
        private static readonly Vector3 Motorhome = new(6.2f, 0f, 13.5f);
        private const float GnomeHeight = 0.42f;
        // The taunting gnome faces the camp side (degrees): enough to the right to mock the old man, enough to us to read his face.
        private const float TauntYaw = 100f;
        // Seat height of the camping kit's director's chair (CampKitBuilder).
        private const float ChairSeatHeight = 0.42f;

        // Light: sun direction (degrees) and how far the ambient is lifted towards white (0 = the Alturas ambient).
        private const float MenuSunPitch = 24f;
        private const float MenuSunYaw = -45f;
        private const float MenuAmbientLift = 0.18f;

        // Depth of field: focus distance (m) and aperture (f-stop; higher = more in focus).
        private const float MenuFocusDistance = 1.6f;
        private const float MenuAperture = 10f;

        // The S path from the camera's feet to the old man's feet (x, z).
        private static readonly Vector2[] PathPoints =
        {
            new(-0.5f, 0.6f), new(-0.45f, 1.6f), new(-0.15f, 2.6f), new(0.05f, 3.6f), new(0.35f, 4.8f), new(0.75f, 5.9f),
            new(1.3f, 6.9f), new(1.9f, 7.7f), new(2.4f, 8.2f),
        };

        internal static string BuildMainMenuSet()
        {
            var old = GameObject.Find(MenuRootName);
            if (old != null)
                Object.DestroyImmediate(old);

            _rng = new System.Random(91);
            PrepareStyleAssets();
            PreparePools();
            var root = new GameObject(MenuRootName).transform;

            MenuSky();
            MenuCamera();
            MenuGround(root);
            MenuPath(root);
            MenuForest(root);
            MenuFraming(root);
            MenuMagic(root);
            MenuCamp(root);
            MenuGnomes(root);
            MenuPost(root);
            Optimise(root);
            HideFlatBackdrop();
            RemoveLegacySet();
            MenuUi();
            LocalizeTexts();
            return $"Menu set built: {root.GetComponentsInChildren<Renderer>(true).Length} renderers.";
        }

        // ---------------- sky, sun, camera ----------------

        private static void MenuSky()
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/V2/M2_CieloAlturas.mat");
            if (sky != null)
                RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Flat;
            // A little brighter than Alturas: the menu has no torch-lit gameplay to read, only its characters.
            RenderSettings.ambientLight = Color.Lerp(AmbientColour, Color.white, MenuAmbientLift);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Hex("#9682C4");
            // Aerial perspective: the far forest melts into lavender, the subjects stay clear.
            RenderSettings.fogStartDistance = 9f;
            RenderSettings.fogEndDistance = 55f;

            Light sun = null;
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (light.type == LightType.Directional)
                    sun = light;
            if (sun == null)
                sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.gameObject.SetActive(true);
            sun.type = LightType.Directional;
            sun.color = Hex("#FFC48A");
            sun.intensity = SunIntensity;
            sun.shadows = LightShadows.Soft;
            // Low sun from the camera's right, ahead of the gnomes: our shaders take only this light, so it must hit the side
            // of them we see (their faces and the camera side) and the old man's front; the shadows fall back towards the left.
            sun.transform.rotation = Quaternion.Euler(MenuSunPitch, MenuSunYaw, 0f);
            RenderSettings.sun = sun;
        }

        private static void MenuCamera()
        {
            var camera = Camera.main;
            if (camera == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                camera = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }

            camera.transform.SetPositionAndRotation(MenuCameraPosition, Quaternion.Euler(MenuCameraEuler));
            camera.fieldOfView = MenuCameraFov;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 90f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            S._cameraPosition = MenuCameraPosition;
        }

        // ---------------- ground and path ----------------

        // A gentle rise towards the motorhome: the old man sits a little higher, like a trophy.
        private static float MenuGroundHeight(float x, float z)
        {
            var rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 14f, z)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-2f, 6f, x)) * 0.55f;
            var far = Mathf.Max(0f, z - 18f) * 0.08f;
            var bumps = (Mathf.PerlinNoise(x * 0.25f + 3f, z * 0.25f + 8f) - 0.5f) * 0.18f * Mathf.InverseLerp(3f, 10f, z);
            return rise + far + bumps;
        }

        private static Vector3 MenuGround(Vector3 p) => new(p.x, MenuGroundHeight(p.x, p.z), p.z);

        private static void MenuGround(Transform root)
        {
            const float size = 70f;
            const int cells = 70;
            var b = new MeshBuilder();
            for (var z = 0; z <= cells; z++)
            for (var x = 0; x <= cells; x++)
            {
                var w = new Vector2(-size / 2f + x * size / cells, -6f + z * size / cells);
                b.Add(new Vector3(w.x, MenuGroundHeight(w.x, w.y), w.y), new Vector2((w.x + TerrainSize / 2f) / TerrainSize, (w.y + TerrainSize / 2f) / TerrainSize), Color.white);
            }

            var row = cells + 1;
            for (var z = 0; z < cells; z++)
            for (var x = 0; x < cells; x++)
                b.Quad(z * row + x, (z + 1) * row + x, (z + 1) * row + x + 1, z * row + x + 1);
            var mesh = FlipUp(b.ToMesh("Menu_Suelo"));
            mesh = PlantMeshFactory.Save(mesh);
            var go = new GameObject("Suelo");
            go.transform.SetParent(root);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GroundMaterial();
        }

        private static void MenuPath(Transform root)
        {
            // A ribbon along a Catmull-Rom through the points, wider near the camera, lifted 1 cm over the ground.
            var b = new MeshBuilder();
            var samples = new List<Vector3>();
            for (var i = 0; i < PathPoints.Length - 1; i++)
            for (var s = 0; s < 8; s++)
            {
                var t = s / 8f;
                var p0 = PathPoints[Mathf.Max(i - 1, 0)];
                var p1 = PathPoints[i];
                var p2 = PathPoints[i + 1];
                var p3 = PathPoints[Mathf.Min(i + 2, PathPoints.Length - 1)];
                var q = 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);
                samples.Add(new Vector3(q.x, 0f, q.y));
            }

            samples.Add(new Vector3(PathPoints[^1].x, 0f, PathPoints[^1].y));
            for (var i = 0; i < samples.Count; i++)
            {
                var ahead = samples[Mathf.Min(i + 1, samples.Count - 1)] - samples[Mathf.Max(i - 1, 0)];
                var side = Vector3.Cross(Vector3.up, ahead.normalized);
                var t = i / (float)(samples.Count - 1);
                var half = Mathf.Lerp(0.42f, 0.3f, t) * (0.9f + Mathf.PerlinNoise(t * 9f, 2f) * 0.2f);
                foreach (var sign in new[] { -1f, 1f })
                {
                    var p = samples[i] + side * half * sign;
                    b.Add(new Vector3(p.x, MenuGroundHeight(p.x, p.z) + 0.012f, p.z), new Vector2(sign < 0 ? 0f : 1f, t), Color.white);
                }
            }

            for (var i = 0; i < samples.Count - 1; i++)
                b.Quad(i * 2, i * 2 + 2, i * 2 + 3, i * 2 + 1);
            var mesh = PlantMeshFactory.Save(FlipUp(b.ToMesh("Menu_Sendero")));
            var go = new GameObject("Sendero");
            go.transform.SetParent(root);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = S.Mat("MenuSendero", "#F4C9A6", "#B786A8");
        }

        private static Mesh FlipUp(Mesh mesh)
        {
            mesh.RecalculateNormals();
            if (mesh.normals.Length > 0 && mesh.normals[mesh.normals.Length / 2].y < 0f)
            {
                var triangles = mesh.triangles;
                for (var i = 0; i < triangles.Length; i += 3)
                    (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
                mesh.triangles = triangles;
                mesh.RecalculateNormals();
            }

            return mesh;
        }

        // ---------------- forest: tall verticals in layers, a canopy gap upper left ----------------

        private static void MenuForest(Transform root)
        {
            var forest = new GameObject("Bosque").transform;
            forest.SetParent(root);
            // Three depth layers of tall trees; the gap behind the logo (upper left) stays open to the sky.
            for (var layer = 0; layer < 3; layer++)
            {
                var z = 15f + layer * 7f;
                for (var x = -16f; x <= 18f; x += 3.2f + R() * 1.6f)
                {
                    var p = new Vector3(x + R() * 1.2f, 0f, z + R() * 3f);
                    if (layer == 0 && p.x > -7f && p.x < -1.5f)
                        continue;
                    ForestTree(forest, CrownColour(p), MenuGround(p), 7f + layer * 1.5f + R() * 3f);
                }
            }

            // A few middle-ground trees around the camp, to frame the motorhome.
            foreach (var p in new[] { new Vector3(10.5f, 0f, 11f), new Vector3(-6.5f, 0f, 11f) })
                ForestTree(forest, CrownColour(p), MenuGround(p), 6.5f + R() * 2f);
        }

        // ---------------- framing: giant mushroom (logo and menu), ferns, hanging fronds ----------------

        private static void MenuFraming(Transform root)
        {
            var frame = new GameObject("Marco").transform;
            frame.SetParent(root);
            // The giant mushroom in the near left: its cap roofs the logo, its stem is the menu's column.
            S.Parasol(frame, new Vector3(-0.95f, 0f, 1.3f), 1.05f);
            // Ferns in the near corners, dark and blurred by the depth of field.
            S.Fern(frame, _fernA, S._fernTeal, new Vector3(0.95f, 0f, 1.25f), 0.75f);
            S.Fern(frame, _fernB, S._fernSunset, new Vector3(1.25f, 0f, 1.9f), 0.6f);
            S.Fern(frame, _fernB, S._fernTeal, new Vector3(-0.95f, 0f, 0.9f), 0.45f);
            // Hanging fronds closing the upper right corner.
            var crown = S.Spawn(frame, "FrondasColgantes", _weeping, S._fernTeal, new Vector3(2.3f, 2.6f, 4.2f), Quaternion.Euler(0f, 30f, 0f), 0.9f);
            Sway(crown);
        }

        // ---------------- magic: lanterns, halos, pools, beams, fireflies ----------------

        private static void MenuMagic(Transform root)
        {
            var magic = new GameObject("Magia").transform;
            magic.SetParent(root);
            var garden = new GameObject("Farolillos").transform;
            garden.SetParent(magic);
            S.LanternCluster(garden, new Vector3(-1.2f, 0f, 8.2f), 3, 5);
            S.Mushroom(garden, new Vector3(1.15f, 0f, 7.1f), 0.55f);

            _lit.Clear();
            foreach (var t in garden.GetComponentsInChildren<Transform>(true))
                if (t.name == "Farolillo" && Unlit(t.position))
                {
                    Pool(magic, t.position, 1.5f, _poolCyan);
                    Halo(t, "Sombrero", 2.4f, _haloCyan);
                }

            // Warm pools where the gnomes step; a cold one under the old man (his tablet).
            Pool(magic, LeadGnome, 0.9f, _poolWarm);
            Pool(magic, LootGnome, 0.7f, _poolWarm);
            Pool(magic, OldMan + new Vector3(-0.3f, 0f, -0.2f), 1.1f, _poolCyan);

            // Light shafts from the canopy gap: the main one falls on the lead gnome, the second on the loot.
            var beam = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/V2/M2_Haz.mat");
            if (beam != null)
            {
                Shaft(magic, beam, new Vector3(-3.4f, 7.5f, 9f), LeadGnome + Vector3.up * 0.1f, 0.9f);
                Shaft(magic, beam, new Vector3(-2.2f, 7.5f, 11f), LootGnome + Vector3.up * 0.1f, 0.6f);
            }

            S.Particles(magic, "Luciernagas", new Vector3(0.5f, 0.9f, 5f), "#FFE45C", "#FFD0F0", new Vector2(0.03f, 0.07f), new Vector2(0.03f, 0.15f),
                new Vector2(4f, 8f), 0f, 10f, ParticleSystemShapeType.Box, 1f, 0f, new Vector3(6f, 1.4f, 8f), 0.6f, 80, up: false, additive: true, glow: 2f);
        }

        private static void Shaft(Transform parent, Material material, Vector3 top, Vector3 bottom, float width)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Haz";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent);
            var axis = top - bottom;
            var centre = (top + bottom) * 0.5f;
            var toCamera = (MenuCameraPosition - centre).normalized;
            var normal = Vector3.ProjectOnPlane(toCamera, axis.normalized).normalized;
            quad.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(-normal, axis.normalized));
            quad.transform.localScale = new Vector3(width, axis.magnitude, 1f);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // ---------------- the camper's camp: motorhome, chair, the old man asleep ----------------

        private static void MenuCamp(Transform root)
        {
            var camp = new GameObject("Campamento").transform;
            camp.SetParent(root);

            var van = Object.Instantiate(CaravanCartoonBuilder.LoadOrBuild(), camp);
            van.name = "Caravana";
            van.transform.SetPositionAndRotation(MenuGround(Motorhome), Quaternion.Euler(0f, -8f, 0f));

            // The old man faces the coming gnomes (camera left), three quarters to us.
            var facing = Quaternion.Euler(0f, 215f, 0f);
            var chairPrefab = CampKitBuilder.LoadOrBuild().chair;
            var chair = Object.Instantiate(chairPrefab, camp);
            chair.name = "Silla";
            chair.transform.SetPositionAndRotation(MenuGround(OldMan), facing);

            PlaceMenuCamper(camp);
        }

        private static void PlaceMenuCamper(Transform camp)
        {
            // The camper faces the coming gnomes (camera left), three quarters to us; the chair is already there.
            var facing = Quaternion.Euler(0f, 215f, 0f);
            // The camper glued to his phone in his folding chair (the intro puppet's Phone pose, held still by MenuOldManGag):
            // a man squinting at a phone at arm's length reads, and it is the city parody. Same puppet as the intro.
            var man = (GameObject)PrefabUtility.InstantiatePrefab(LoadMenuCamper(), camp);
            man.name = "Campista";
            var puppet = man.GetComponentInChildren<BetterTogether.Cinematics.IntroPuppet>(true);
            // Seated: the hips (HipHeight above the root) on the seat, a little forward on it.
            var hip = puppet != null ? puppet.HipHeight : 0.78f;
            man.transform.SetPositionAndRotation(MenuGround(OldMan) + facing * new Vector3(0f, ChairSeatHeight - hip, 0.06f), facing);
            if (puppet != null)
            {
                var gag = man.AddComponent<BetterTogether.UI.MenuOldManGag>();
                var so = new SerializedObject(gag);
                so.FindProperty("_puppet").objectReferenceValue = puppet;
                // Still: Bryan wants the old man quiet in the menu (the loop stays available with Animate).
                so.FindProperty("_animate").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                // A still frame of the phone pose, so the scene (and its captures) look right out of play mode too.
                gag.Preview(1f);
            }
        }

        // The final camper's intro puppet; generated by its animation builder if it is missing.
        private static GameObject LoadMenuCamper()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CampistaFinalAnimationBuilder.IntroPuppetPath);
            if (prefab == null)
            {
                CampistaFinalAnimationBuilder.BuildIntro();
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CampistaFinalAnimationBuilder.IntroPuppetPath);
            }

            return prefab;
        }

        /// <summary>Swaps only the menu's seated character for the final camper, without rebuilding the rest of the set.</summary>
        [MenuItem("GnoMore/V2/Menú/Cambiar el viejito del menú por el campista final")]
        public static void SwapMenuCamper()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(MainMenuSetBuilder.ScenePath);
            var camp = GameObject.Find(MenuRootName + "/Campamento");
            if (camp == null)
            {
                Debug.LogError("[MainMenuSet] No MenuSet/Campamento in the menu.");
                return;
            }

            foreach (var name in new[] { "Viejito", "Campista" })
            {
                var old = camp.transform.Find(name);
                if (old != null)
                    Object.DestroyImmediate(old.gameObject);
            }

            PlaceMenuCamper(camp.transform);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log("[MainMenuSet] Menu camper swapped.");
        }

        // ---------------- the gnomes ----------------

        private static void MenuGnomes(Transform root)
        {
            var gnomes = new GameObject("Gnomos").transform;
            gnomes.SetParent(root);
            // Clean poses straight from the gnome's own clips (hand-twisted bones looked broken).
            var close = Gnome(gnomes, "G1_Camara", "Mesh01", "Gnomo_AsentirSenalar", 0.45f, CloseGnome, 212f);
            var thief = Gnome(gnomes, "G2_Salchicha", "Mesh01", "Gnomo_Correr", 0.35f, LeadGnome, 245f);
            // The second one stops on the path to taunt the old man (the clip's mocking pose), turned towards the camp in
            // profile so his face reads: a different silhouette from the runner, and the cheek of the whole gang.
            var runner = Gnome(gnomes, "G3_Burla", "Mesh01", "Gnomo_Burla", 0.5f, LootGnome, TauntYaw);

            // A warm glow behind the runners (GlowHalo, the plants' bloom): the dusk would otherwise swallow their silhouettes.
            var halo = HaloMaterial("M2_HaloCalidoMenu", new Color(0.95f, 0.45f, 0.15f, 1f));
            halo.SetFloat("_Breath", 0.04f);
            // Behind the gnome, not pulled towards the camera like the plants' halos (it would wash him out).
            halo.SetFloat("_TowardCamera", 0f);
            foreach (var (gnome, size) in new[] { (close, 0.45f), (thief, 0.3f), (runner, 0.24f) })
                GnomeGlow(gnome, halo, size);

            // The loot: the camper's sausage in the thief's camera-side hand (he runs to camera left, so his left side faces us),
            // parented to the hand bone so it moves with it.
            var hand = Bone(thief, "LeftHand");
            if (hand != null)
            {
                var sausage = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                sausage.name = "Salchicha";
                Object.DestroyImmediate(sausage.GetComponent<Collider>());
                // Gripped across the palm, held out to the side as he runs.
                sausage.transform.SetPositionAndRotation(hand.position - thief.transform.right * 0.03f,
                    Quaternion.AngleAxis(20f, thief.transform.forward) * Quaternion.FromToRotation(Vector3.up, thief.transform.forward));
                sausage.transform.localScale = new Vector3(0.065f, 0.1f, 0.065f);
                sausage.GetComponent<MeshRenderer>().sharedMaterial = S.Mat("MenuSalchicha", "#E0603C", "#8A2E44");
                sausage.transform.SetParent(hand, true);
            }
        }

        private static Transform Bone(GameObject gnome, string bone)
        {
            if (gnome == null)
                return null;
            foreach (var t in gnome.GetComponentsInChildren<Transform>(true))
                if (t.name == "mixamorig:" + bone)
                    return t;
            return null;
        }

        /// <summary>A gnome posed by one clip, facing the -Z (the contact sheet's camera side).</summary>
        internal static GameObject PreviewGnome(Transform parent, string clipName, float phase, Vector3 at) =>
            Gnome(parent, clipName, "Mesh01", clipName, phase, at, 180f);

        private static GameObject Gnome(Transform parent, string name, string mesh, string clipName, float phase, Vector3 at, float yaw)
        {
            var copy = Visual(GnomePrefabPath, mesh);
            if (copy == null)
                return null;

            copy.name = name;
            copy.transform.SetParent(parent, true);
            // Sample the pose first: the clips also write the root, so the placement comes after.
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{GnomeClipFolder}/{clipName}.anim");
            if (clip != null)
                clip.SampleAnimation(copy, clip.length * phase);
            foreach (var animator in copy.GetComponentsInChildren<Animator>(true))
                Object.DestroyImmediate(animator);
            // The gnome model looks down its local +Z: yaw is the direction he faces.
            copy.transform.SetPositionAndRotation(MenuGround(at), Quaternion.Euler(0f, yaw, 0f));

            var bounds = S.MeasureBounds(copy);
            if (bounds.size.y > 0.001f)
                copy.transform.localScale *= GnomeHeight / bounds.size.y;
            bounds = S.MeasureBounds(copy);
            copy.transform.position += Vector3.up * (MenuGroundHeight(at.x, at.z) - bounds.min.y);
            return copy;
        }

        private static void GnomeGlow(GameObject gnome, Material material, float radius)
        {
            if (gnome == null)
                return;
            var bounds = S.MeasureBounds(gnome);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "HaloCalido";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            // Just behind the gnome as seen from the camera, centred on his chest.
            var away = (bounds.center - MenuCameraPosition).normalized;
            quad.transform.position = bounds.center + away * 0.35f;
            quad.transform.SetParent(gnome.transform, true);
            quad.transform.localScale = Vector3.one * (radius / Mathf.Max(0.0001f, gnome.transform.lossyScale.x));
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 2f);
        }

        /// <summary>A plain (non-prefab) copy of a prefab's visual child, without its gameplay or network components.</summary>
        private static GameObject Visual(string prefabPath, string childName)
        {
            var contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var source = childName == null ? FirstRendererObject(contents) : contents.transform.Find(childName)?.gameObject;
                if (source == null)
                    return null;

                var scale = source.transform.lossyScale;
                var copy = Object.Instantiate(source);
                copy.SetActive(true);
                copy.transform.localScale = scale;
                foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true))
                    Object.DestroyImmediate(behaviour);
                foreach (var collider in copy.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(collider);
                foreach (var system in copy.GetComponentsInChildren<ParticleSystem>(true))
                    Object.DestroyImmediate(system.gameObject);
                return copy;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static GameObject FirstRendererObject(GameObject root)
        {
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                if (renderer.GetComponent<MeshFilter>() != null)
                    return renderer.gameObject;
            return null;
        }

        // ---------------- post: Alturas grade, depth of field on the lead gnome, ink ----------------

        private static void MenuPost(Transform root)
        {
            var post = new GameObject("Postproceso").transform;
            post.SetParent(root);
            // The shared Alturas grade, loaded (never rebuilt here: Profile() recreates the asset and would break the
            // references of the Alturas scenes).
            var grade = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{ProfileFolder}/PP_Alturas.asset");
            if (grade != null)
                Volume(post, "Global", grade, true, GradePriority);
            Volume(post, "Enfoque", Profile("PP_MenuPrincipal", p =>
            {
                // Gentle bokeh between the accomplice and the old man: the near mushroom and ferns soften, the far forest
                // melts, and every character stays readable.
                var dof = p.Add<DepthOfField>(true);
                dof.mode.Override(DepthOfFieldMode.Bokeh);
                dof.focusDistance.Override(MenuFocusDistance);
                dof.focalLength.Override(38f);
                dof.aperture.Override(MenuAperture);
            }), true, GradePriority + 1f);
            var look = post.gameObject.AddComponent<PostProcessLook>();
            var so = new SerializedObject(look);
            so.FindProperty("_dappleStrength").floatValue = 0.3f;
            so.FindProperty("_sunnyClearing").vector3Value = new Vector3(0f, 0f, 3f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // The V1 menu set, now useless and still loaded even when switched off: the old camp (with a terrain), the world-space
        // logo sprite, a full network gnome, and the day cycle (SkyLighting), which rewrote the sun and ambient every frame.
        // Deleted (git keeps them).
        private static readonly string[] LegacyRoots = { "CampSite", "GnomeLogo", "Gnome", "DayNightCycle" };

        private static void RemoveLegacySet()
        {
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (System.Array.IndexOf(LegacyRoots, go.name) >= 0)
                    Object.DestroyImmediate(go);
        }

        // The set is a picture: no physics, no particles that only fire on touch, no shadows from the far forest.
        private const float ShadowlessBeyond = 12f;

        private static void Optimise(Transform root)
        {
            foreach (var collider in root.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(collider);
            foreach (var system in root.GetComponentsInChildren<ParticleSystem>(true))
                if (system.emission.rateOverTime.constantMax <= 0f && system.emission.burstCount == 0)
                    Object.DestroyImmediate(system.gameObject);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                if (renderer.bounds.center.z > ShadowlessBeyond)
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------- languages ----------------

        // Labels the code rewrites (statuses, values, list rows): they must not carry a fixed key.
        private static readonly string[] CodeDrivenLabels = { "Status", "Value", "State", "Players", "Name", "TalkKey" };

        /// <summary>
        /// Gives every fixed menu label a LocalizedText whose key is found by its current Spanish text (Resources/Textos.txt),
        /// in the scene and in the SettingsPanel prefab (also used in matches).
        /// </summary>
        private static void LocalizeTexts()
        {
            BetterTogether.Localization.Loc.Reload();
            foreach (var text in Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Localize(text);

            const string settingsPath = "Assets/_Project/Prefabs/UI/SettingsPanel.prefab";
            var contents = PrefabUtility.LoadPrefabContents(settingsPath);
            try
            {
                var changed = false;
                foreach (var text in contents.GetComponentsInChildren<TMPro.TMP_Text>(true))
                    changed |= Localize(text);
                changed |= TidySettingsToggles(contents.transform);
                if (changed)
                    PrefabUtility.SaveAsPrefabAsset(contents, settingsPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        /// <summary>
        /// The settings toggles added after the theme pass were unstyled (dark boxes, default font) and the display row held three
        /// of them, which overlapped once the bot chat clone joined. Now they wear the microphone button's style and sit two per
        /// row: map + bot chat (cloned at run time next to the map), resolution + speed effects.
        /// </summary>
        private static bool TidySettingsToggles(Transform panel)
        {
            var window = panel.Find("Content/Window");
            var template = window != null ? window.Find("MicMode") : null;
            var row = window != null ? window.Find("Row_Display") : null;
            if (template == null || row == null)
                return false;

            var secondRow = window.Find("Row_Display2");
            if (secondRow == null)
            {
                secondRow = Object.Instantiate(row.gameObject, window).transform;
                secondRow.name = "Row_Display2";
                for (var i = secondRow.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(secondRow.GetChild(i).gameObject);
                secondRow.SetSiblingIndex(row.GetSiblingIndex() + 1);
            }

            window.Find("Row_Display/RenderScale")?.SetParent(secondRow, false);
            window.Find("SpeedFx")?.SetParent(secondRow, false);

            var templateImage = template.GetComponent<UnityEngine.UI.Image>();
            var templateText = template.GetComponentInChildren<TMPro.TMP_Text>(true);
            foreach (var parent in new[] { row, secondRow })
            foreach (Transform toggle in parent)
            {
                if (toggle.TryGetComponent<UnityEngine.UI.Image>(out var image) && templateImage != null)
                {
                    image.sprite = templateImage.sprite;
                    image.type = templateImage.type;
                    image.color = templateImage.color;
                    image.pixelsPerUnitMultiplier = templateImage.pixelsPerUnitMultiplier;
                }

                var text = toggle.GetComponentInChildren<TMPro.TMP_Text>(true);
                if (text != null && templateText != null)
                {
                    text.font = templateText.font;
                    text.fontSharedMaterial = templateText.fontSharedMaterial;
                    text.color = templateText.color;
                    text.fontSize = 26f;
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 18f;
                    text.fontSizeMax = 26f;
                }

                if (!toggle.TryGetComponent<UnityEngine.UI.LayoutElement>(out var element))
                    element = toggle.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                element.flexibleWidth = 1f;
            }

            return true;
        }

        private static bool Localize(TMPro.TMP_Text text)
        {
            if (System.Array.IndexOf(CodeDrivenLabels, text.name) >= 0 || text.GetComponent<BetterTogether.Localization.LocalizedText>() != null)
                return false;
            var source = text.text;
            if (text.transform.parent != null && text.transform.parent.TryGetComponent<TMPro.TMP_InputField>(out _))
                return false;
            var key = BetterTogether.Localization.Loc.KeyForSpanish(source);
            if (key == null)
                return false;
            var localized = text.gameObject.AddComponent<BetterTogether.Localization.LocalizedText>();
            var so = new SerializedObject(localized);
            so.FindProperty("_key").stringValue = key;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static void HideFlatBackdrop()
        {
            // The V1 painted forest behind the menu: the 3D set replaces it. Only the picture goes: the image sits on the
            // MainMenu panel itself, which must stay.
            foreach (var image in Object.FindObjectsByType<UnityEngine.UI.Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (image.sprite != null && image.sprite.name == "MainMenuBG")
                    image.enabled = false;
        }

        // ---------------- the main menu UI over the set ----------------

        // Reference 1920x1080 scaled by height: the column is anchored to the 16:10 safe frame (1728 units wide, also the
        // Steam Deck), so on ultrawide it stays next to the subject and the extra width is only forest.
        private const float SafeHalfWidth = 864f;
        private const float ColumnInset = 70f;
        private const float ItemHeight = 66f;
        private const float ItemWidth = 430f;
        private const float ItemFont = 48f;
        private const string ShadeTexturePath = "Assets/_Project/Sprites/UI/T_MenuSombraIzquierda.png";

        private static void MenuUi()
        {
            var canvas = GameObject.Find("Canvas");
            if (canvas == null)
                return;
            var theme = BetterTogether.UI.UiTheme.Current;
            if (canvas.TryGetComponent<UnityEngine.UI.CanvasScaler>(out var scaler))
                scaler.matchWidthOrHeight = 1f;

            var panel = canvas.transform.Find("MainMenu");
            if (panel == null)
                return;

            // Soft aubergine shade behind the column, so cream text reads over any part of the set.
            var shade = panel.Find("SombraIzquierda");
            if (shade == null)
            {
                shade = new GameObject("SombraIzquierda", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image)).transform;
                shade.SetParent(panel, false);
            }

            shade.SetSiblingIndex(0);
            var shadeRect = (RectTransform)shade;
            shadeRect.anchorMin = new Vector2(0f, 0f);
            shadeRect.anchorMax = new Vector2(0f, 1f);
            shadeRect.pivot = new Vector2(0f, 0.5f);
            shadeRect.anchoredPosition = Vector2.zero;
            shadeRect.sizeDelta = new Vector2(820f, 0f);
            var shadeImage = shade.GetComponent<UnityEngine.UI.Image>();
            shadeImage.sprite = ShadeSprite();
            shadeImage.color = new Color(0.09f, 0.05f, 0.16f, 0.78f);
            shadeImage.raycastTarget = false;

            // Logo under the giant mushroom's cap.
            var logo = (RectTransform)panel.Find("Logo");
            if (logo != null)
            {
                logo.anchorMin = logo.anchorMax = new Vector2(0.5f, 1f);
                logo.pivot = new Vector2(0f, 1f);
                logo.sizeDelta = new Vector2(760f, 507f);
                logo.anchoredPosition = new Vector2(-SafeHalfWidth + ColumnInset - 40f, -150f);
                if (logo.TryGetComponent<UnityEngine.UI.Image>(out var logoImage))
                {
                    logoImage.preserveAspect = true;
                    // Its rect overlaps the first button: as a raycast target it stole the clicks on the top half of it.
                    logoImage.raycastTarget = false;
                }
            }

            // The menu: a column of words; the focused one sits on a wood plate (mouse hover and gamepad selection alike).
            var list = (RectTransform)panel.Find("Buttons");
            if (list == null)
                return;
            list.anchorMin = list.anchorMax = new Vector2(0.5f, 1f);
            list.pivot = new Vector2(0f, 1f);
            list.anchoredPosition = new Vector2(-SafeHalfWidth + ColumnInset, -600f);
            var order = new[] { "CrearBTN", "UnirseBTN", "PublicBTN", "SettingsBTN", "CreditosBTN", "ExitBTN" };
            for (var i = 0; i < order.Length; i++)
                list.Find(order[i])?.SetSiblingIndex(i);
            list.sizeDelta = new Vector2(ItemWidth, order.Length * ItemHeight + (order.Length - 1) * 4f);
            if (list.TryGetComponent<UnityEngine.UI.VerticalLayoutGroup>(out var layout))
            {
                layout.spacing = 4f;
                layout.childAlignment = TextAnchor.UpperLeft;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
            }

            var pill = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Sprites/UI/Pill.png");
            foreach (RectTransform item in list)
            {
                // The theme tool would turn these back into wood boards: this menu styles them here.
                if (item.TryGetComponent<BetterTogether.UI.UiStyleRole>(out var role))
                    role.Role = BetterTogether.UI.UiRole.Skip;
                if (!item.TryGetComponent<UnityEngine.UI.LayoutElement>(out var element))
                    element = item.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                element.preferredHeight = ItemHeight;
                element.minHeight = ItemHeight;

                if (item.TryGetComponent<UnityEngine.UI.Image>(out var image))
                {
                    if (pill != null)
                        image.sprite = pill;
                    image.type = UnityEngine.UI.Image.Type.Sliced;
                    image.color = theme != null ? theme.wood : Hex("#C2622F");
                }

                if (item.TryGetComponent<UnityEngine.UI.Button>(out var button))
                {
                    button.transition = UnityEngine.UI.Selectable.Transition.ColorTint;
                    var colours = button.colors;
                    colours.normalColor = new Color(1f, 1f, 1f, 0f);
                    colours.highlightedColor = Color.white;
                    colours.selectedColor = Color.white;
                    colours.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
                    colours.disabledColor = new Color(1f, 1f, 1f, 0f);
                    colours.fadeDuration = 0.08f;
                    button.colors = colours;
                }

                var label = item.GetComponentInChildren<TMPro.TMP_Text>(true);
                if (label != null)
                {
                    var labelRect = label.rectTransform;
                    labelRect.anchorMin = Vector2.zero;
                    labelRect.anchorMax = Vector2.one;
                    labelRect.offsetMin = new Vector2(26f, 0f);
                    labelRect.offsetMax = new Vector2(-16f, 0f);
                    label.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
                    label.enableAutoSizing = false;
                    label.fontSize = ItemFont;
                    label.color = theme != null ? theme.cream : Hex("#FFF4DE");
                    if (theme != null && theme.titleOutline != null)
                        label.fontSharedMaterial = theme.titleOutline;
                }

                // Four of these are MenuBTN prefab instances: edits made by script are lost on save unless recorded as overrides.
                Record(item, image, button, element, role, label, label != null ? label.rectTransform : null);
            }

            Record(list, layout, logo, scaler);
            ConnectBackButton(canvas.transform);
        }

        // The connect screen had no way back for a mouse (only Esc): a "Volver" button under "Unirse", wired to the controller.
        private static void ConnectBackButton(Transform canvas)
        {
            var buttons = canvas.Find("ConnectScreen/Buttons");
            var join = buttons != null ? buttons.Find("UnirseBTN") : null;
            var controller = canvas.GetComponent<BetterTogether.UI.MainMenuController>();
            if (join == null || controller == null)
                return;

            var back = buttons.Find("VolverBTN");
            if (back == null)
            {
                back = Object.Instantiate(join.gameObject, buttons).transform;
                back.name = "VolverBTN";
            }

            back.SetAsLastSibling();
            var label = back.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (label != null)
            {
                if (!label.TryGetComponent<BetterTogether.Localization.LocalizedText>(out var localized))
                    localized = label.gameObject.AddComponent<BetterTogether.Localization.LocalizedText>();
                var keySo = new SerializedObject(localized);
                keySo.FindProperty("_key").stringValue = "menu.volver";
                keySo.ApplyModifiedPropertiesWithoutUndo();
                label.text = "Volver";
            }

            var so = new SerializedObject(controller);
            so.FindProperty("backBTN").objectReferenceValue = back.GetComponent<UnityEngine.UI.Button>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Record(params Object[] objects)
        {
            foreach (var o in objects)
                if (o != null && PrefabUtility.IsPartOfPrefabInstance(o))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(o);
        }

        private static Sprite ShadeSprite()
        {
            // Horizontal alpha ramp: opaque at the left edge, gone by the right.
            const int width = 256;
            var texture = new Texture2D(width, 4, TextureFormat.RGBA32, false);
            for (var x = 0; x < width; x++)
            {
                var a = Mathf.Pow(1f - x / (width - 1f), 1.7f);
                for (var y = 0; y < 4; y++)
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }

            texture.Apply();
            PngFiles.Write(ShadeTexturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(ShadeTexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(ShadeTexturePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(ShadeTexturePath);
        }
    }
}
