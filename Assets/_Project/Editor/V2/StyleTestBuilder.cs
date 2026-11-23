// V2 editor tool: GnoMore/V2/Construir escena de estilo. Builds Scenes/V2/StyleTest.unity, a 20x20 m look-dev set (rock, wall,
// caravan, bushes, camper, gnome, distant landmarks for the aerial perspective) with the «ligne claire» shader, the poster sky and
// the V2 palette (Docs/v2/estilo-visual.md). Also generates the crack texture. Idempotent: materials and texture are overwritten
// in place and the scene is rebuilt from scratch every time.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BetterTogether.EditorTools.V2
{
    public static class StyleTestBuilder
    {
        private const string LogPrefix = "[StyleTestBuilder]";
        private const string MaterialFolder = "Assets/_Project/Materials/V2";
        private const string AutoFolder = "Assets/_Project/Materials/V2/Auto";
        private const string TextureFolder = "Assets/_Project/Art/V2";
        private const string CrackPath = "Assets/_Project/Art/V2/T_Cracks.png";
        private const string ScenePath = "Assets/_Project/Scenes/V2/StyleTest.unity";
        private const string ModelFolder = "Assets/_Project/Models";
        private const int CrackSize = 512;

        // V2 palette: light / shadow pairs. Never grey or black; the darkest ink is aubergine.
        public static class Palette
        {
            public const string Ink = "#3B2A5C";
            public const string Zenith = "#5FC8F0";
            public const string Horizon = "#FFE6DA";
            public const string Sun = "#FFF4E6";
        }

        private static Material _grass, _soil, _coral, _vanilla, _lilac, _lemon, _mint, _aubergine, _teal;
        private static Texture2D _cracks;

        [MenuItem("GnoMore/V2/Construir escena de estilo")]
        public static void Build()
        {
            if (SceneManager.GetActiveScene().isDirty)
            {
                Debug.LogError($"{LogPrefix} Save or discard the open scene first.");
                return;
            }

            EnsureFolder(MaterialFolder);
            EnsureFolder(AutoFolder);
            EnsureFolder(TextureFolder);
            EnsureFolder(Path.GetDirectoryName(ScenePath)!.Replace('\\', '/'));

            _cracks = BuildCrackTexture();
            BuildMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLightingAndSky();
            BuildSet();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"{LogPrefix} {ScenePath} built.");
        }

        // ---------- Materials ----------

        private static void BuildMaterials()
        {
            _grass = Mat("Cesped", "#8FE08A", "#3FA6A0", 0f);
            _soil = Mat("Tierra", "#FFD7A8", "#D58FA6", 0.3f);
            _coral = Mat("Coral", "#FF8F70", "#B0558F", 0.6f);
            _vanilla = Mat("Vainilla", "#FFF1C9", "#C79BD8", 0.4f);
            _lilac = Mat("Lila", "#B98CFF", "#6A4FC0", 0f);
            _lemon = Mat("Limon", "#FFE45C", "#E08A4F", 0f);
            _mint = Mat("Menta", "#6FE3C8", "#3A8FA8", 0.2f);
            _aubergine = Mat("Berenjena", "#6B4E9A", Palette.Ink, 0f);
            _teal = Mat("PinoTurquesa", "#3FC7A6", "#2D6F9A", 0f);
        }

        private static Material Mat(string name, string light, string shadow, float cracks)
        {
            var path = $"{MaterialFolder}/M2_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("GnoMore/LigneClaire"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = Shader.Find("GnoMore/LigneClaire");
            material.SetColor("_BaseColor", Hex(light));
            material.SetColor("_ShadowColor", Hex(shadow));
            material.SetColor("_InkColor", Hex(Palette.Ink));
            material.SetTexture("_CrackMap", _cracks);
            material.SetFloat("_CrackStrength", cracks);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>LigneClaire copy of an imported material: same colour and texture, shadow derived by shifting toward violet.</summary>
        private static Material Convert(Material source)
        {
            var path = $"{AutoFolder}/M2A_{source.name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("GnoMore/LigneClaire"));
                AssetDatabase.CreateAsset(material, path);
            }

            var colour = source.HasProperty("_WatercolorBaseColor") ? source.GetColor("_WatercolorBaseColor")
                : source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor")
                : source.HasProperty("_Color") ? source.color : Color.white;
            if (Accents.TryGetValue(source.name, out var accent))
                colour = Hex(accent);
            var texture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : source.mainTexture;
            material.SetColor("_BaseColor", Vivid(colour));
            material.SetColor("_ShadowColor", ShadowOf(Vivid(colour)));
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_InkColor", Hex(Palette.Ink));
            material.SetTexture("_CrackMap", _cracks);
            material.SetFloat("_CrackStrength", 0f);
            material.SetFloat("_RimDarken", 0.35f);
            EditorUtility.SetDirty(material);
            return material;
        }

        // Character colours that the V2 palette fixes instead of deriving: the camper wears the scene's strongest accent.
        private static readonly Dictionary<string, string> Accents = new()
        {
            { "Clothes_yellow", "#FF7A1A" },
        };

        private static Color Vivid(Color colour)
        {
            Color.RGBToHSV(colour, out var h, out var s, out var v);
            if (v < 0.18f)
                return Hex(Palette.Ink);
            return Color.HSVToRGB(h, Mathf.Clamp01(s * 1.15f), Mathf.Clamp01(v * 1.08f + 0.04f));
        }

        private static Color ShadowOf(Color light)
        {
            Color.RGBToHSV(light, out var h, out var s, out var v);
            const float violet = 0.74f;
            var delta = Mathf.Repeat(violet - h + 0.5f, 1f) - 0.5f;
            h = Mathf.Repeat(h + delta * 0.25f, 1f);
            return Color.HSVToRGB(h, Mathf.Clamp01(s * 1.1f + 0.12f), v * 0.62f);
        }

        // ---------- Crack texture ----------

        private static Texture2D BuildCrackTexture()
        {
            var ink = new float[CrackSize * CrackSize];
            var random = new System.Random(7);
            for (var i = 0; i < 12; i++)
                Crack(ink, random, new Vector2(random.Next(CrackSize), random.Next(CrackSize)), (float)(random.NextDouble() * Mathf.PI * 2), 50 + random.Next(120), 1.5f, 2);

            var texture = new Texture2D(CrackSize, CrackSize, TextureFormat.RGBA32, false, true);
            var pixels = new Color32[ink.Length];
            for (var i = 0; i < ink.Length; i++)
            {
                var b = (byte)(Mathf.Clamp01(ink[i]) * 255f);
                pixels[i] = new Color32(b, b, b, 255);
            }

            texture.SetPixels32(pixels);
            File.WriteAllBytes(CrackPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(CrackPath);

            var importer = (TextureImporter)AssetImporter.GetAtPath(CrackPath);
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(CrackPath);
        }

        // A random walk that thins out, with short branches: an ink crack drawn in one stroke.
        private static void Crack(float[] ink, System.Random random, Vector2 start, float angle, int length, float width, int depth)
        {
            var p = start;
            for (var step = 0; step < length; step++)
            {
                angle += (float)(random.NextDouble() - 0.5) * 0.7f;
                p += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 1.5f;
                var w = Mathf.Lerp(width, 0.45f, step / (float)length);
                Stamp(ink, p, w);
                if (depth > 0 && random.NextDouble() < 0.025)
                    Crack(ink, random, p, angle + (random.NextDouble() < 0.5 ? 0.9f : -0.9f), length / 3, w * 0.8f, depth - 1);
            }
        }

        private static void Stamp(float[] ink, Vector2 centre, float radius)
        {
            var r = Mathf.CeilToInt(radius + 1);
            for (var y = -r; y <= r; y++)
            for (var x = -r; x <= r; x++)
            {
                var px = Mathf.FloorToInt(centre.x) + x;
                var py = Mathf.FloorToInt(centre.y) + y;
                var d = Vector2.Distance(new Vector2(px + 0.5f, py + 0.5f), centre);
                var a = Mathf.Clamp01(radius + 0.5f - d);
                var i = ((py % CrackSize + CrackSize) % CrackSize) * CrackSize + (px % CrackSize + CrackSize) % CrackSize;
                ink[i] = Mathf.Max(ink[i], a);
            }
        }

        // ---------- Scene ----------

        private static void SetupLightingAndSky()
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/M2_Cielo.mat");
            if (sky == null)
            {
                sky = new Material(Shader.Find("GnoMore/PosterSky"));
                AssetDatabase.CreateAsset(sky, $"{MaterialFolder}/M2_Cielo.mat");
            }

            sky.shader = Shader.Find("GnoMore/PosterSky");
            sky.SetColor("_ZenithColor", Hex(Palette.Zenith));
            sky.SetColor("_HorizonColor", Hex(Palette.Horizon));
            sky.SetColor("_SunColor", Hex(Palette.Sun));
            EditorUtility.SetDirty(sky);

            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Hex("#E9DDF5");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Hex(Palette.Horizon);
            RenderSettings.fogStartDistance = 14f;
            RenderSettings.fogEndDistance = 150f;

            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Hex("#FFF8EC");
            sun.intensity = 1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;
            sun.transform.rotation = Quaternion.Euler(48f, -38f, 0f);
            // Flat bands show every speck of acne: this light carries its own, stronger bias.
            var sunData = sun.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            sunData.usePipelineSettings = false;
            sun.shadowBias = 0.6f;
            sun.shadowNormalBias = 0.8f;
            RenderSettings.sun = sun;

            var camera = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camera.AddComponent<Camera>();
            cam.fieldOfView = 52f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.Skybox;
            camera.transform.position = new Vector3(0.4f, 2.4f, -8.5f);
            camera.transform.LookAt(new Vector3(0f, 1.4f, 4f));
            camera.AddComponent<AudioListener>();
        }

        private static void BuildSet()
        {
            var root = new GameObject("EstiloV2").transform;

            // Ground and a sandy path.
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Suelo";
            ground.transform.SetParent(root);
            ground.transform.localScale = new Vector3(40f, 1f, 40f);
            ground.GetComponent<Renderer>().sharedMaterial = _grass;
            Box(root, "Sendero", new Vector3(0.3f, 0.01f, 3f), new Vector3(2.2f, 0.02f, 16f), _soil, 4f);

            // Hand-built stone wall: chunky blocks, each slightly off.
            var random = new System.Random(3);
            for (var row = 0; row < 3; row++)
            for (var i = 0; i < 5 - row; i++)
            {
                // Gaps and depth jitter so no two faces are coplanar (coplanar faces z-fight in stripes).
                var size = new Vector3(1.18f + (float)random.NextDouble() * 0.06f, 0.76f, 0.9f + (float)random.NextDouble() * 0.2f);
                var pos = new Vector3(3.2f + i * 1.3f + row * 0.65f, 0.38f + row * 0.8f, 5.5f + (float)(random.NextDouble() - 0.5) * 0.14f);
                Box(root, "BloquePared", pos, size, _coral, (float)(random.NextDouble() - 0.5) * 3f);
            }

            Box(root, "Losa", new Vector3(-4.2f, 0.25f, 1.5f), new Vector3(1.8f, 0.5f, 1.4f), _coral, 18f);
            Box(root, "Losa", new Vector3(-3.4f, 0.18f, 0.2f), new Vector3(1f, 0.36f, 0.9f), _vanilla, -12f);

            // Caravan.
            var caravan = new GameObject("Caravana").transform;
            caravan.SetParent(root);
            caravan.position = new Vector3(-2.2f, 0f, 8.5f);
            caravan.rotation = Quaternion.Euler(0f, 12f, 0f);
            BoxLocal(caravan, "Cuerpo", new Vector3(0f, 1.45f, 0f), new Vector3(5.2f, 2.1f, 2.3f), _vanilla);
            BoxLocal(caravan, "Franja", new Vector3(0f, 1.15f, -1.16f), new Vector3(5.22f, 0.28f, 0.04f), _coral);
            BoxLocal(caravan, "Techo", new Vector3(0f, 2.55f, 0f), new Vector3(5.0f, 0.12f, 2.1f), _mint);
            BoxLocal(caravan, "Puerta", new Vector3(1.4f, 1.3f, -1.17f), new Vector3(0.8f, 1.6f, 0.04f), _mint);
            BoxLocal(caravan, "Ventana", new Vector3(-1.1f, 1.75f, -1.17f), new Vector3(1.3f, 0.6f, 0.04f), _lilac);
            foreach (var x in new[] { -1.4f, 1.0f })
            {
                var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                wheel.name = "Rueda";
                Object.DestroyImmediate(wheel.GetComponent<Collider>());
                wheel.transform.SetParent(caravan, false);
                wheel.transform.localPosition = new Vector3(x, 0.38f, 0f);
                wheel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                wheel.transform.localScale = new Vector3(0.76f, 1.2f, 0.76f);
                wheel.GetComponent<Renderer>().sharedMaterial = _aubergine;
            }

            // Rocks, bushes and flowers in the palette.
            Model(root, "NewAssets/SM_Rock_Cluster", new Vector3(-5.5f, 0f, 4.5f), 1.6f, 30f, _coral);
            Model(root, "NewAssets/SM_Rock_02", new Vector3(5.8f, 0f, 1.5f), 0.9f, 120f, _vanilla);
            Model(root, "NewAssets/SM_Bush_01", new Vector3(2.2f, 0f, 4.4f), 1.1f, 0f, _lilac);
            Model(root, "NewAssets/SM_Bush_02", new Vector3(-3f, 0f, 5.6f), 0.9f, 70f, _lilac);
            Model(root, "NewAssets/SM_Bush_01", new Vector3(7.5f, 0f, 6.8f), 1.3f, 200f, _mint);
            for (var i = 0; i < 14; i++)
            {
                var pos = new Vector3((float)(random.NextDouble() - 0.5) * 16f, 0f, (float)random.NextDouble() * 9f - 1f);
                if (Mathf.Abs(pos.x - 0.3f) < 1.4f)
                    continue;
                var purple = random.NextDouble() < 0.5;
                Model(root, purple ? "NewAssets/SM_Flowers_Purple" : "NewAssets/SM_Flowers_Yellow", pos, 0.45f, random.Next(360), purple ? _lilac : _lemon);
            }

            // Mid-distance pines and far mesas: the fog carries them to the horizon colour.
            for (var i = 0; i < 9; i++)
            {
                var pos = new Vector3(-26f + i * 6.5f + (float)random.NextDouble() * 3f, 0f, 22f + (float)random.NextDouble() * 10f);
                Model(root, "NewAssets/SM_Pine_01", pos, 6f + (float)random.NextDouble() * 4f, random.Next(360), _teal);
            }

            Model(root, "NewAssets/SM_Rock_Flat", new Vector3(-42f, 0f, 90f), 20f, 10f, _coral);
            Model(root, "NewAssets/SM_Rock_01", new Vector3(8f, 0f, 125f), 30f, 60f, _coral);
            Model(root, "NewAssets/SM_Rock_Flat", new Vector3(58f, 0f, 100f), 16f, 200f, _vanilla);
            Model(root, "NewAssets/SM_Rock_03", new Vector3(30f, 0f, 110f), 34f, 30f, _coral);

            // Players: auto-converted materials keep their colours, pushed a bit more vivid.
            ModelConverted(root, "campista", "Prefabs/Camper", new Vector3(0.9f, 0f, 1.6f), 1.75f, 170f);
            ModelConverted(root, "gnomo1", "Prefabs/Gnome", new Vector3(-1.4f, 0f, 3.2f), 0.9f, 160f);
        }

        private static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material material, float yaw)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent);
            box.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void BoxLocal(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static GameObject Model(Transform parent, string model, Vector3 position, float height, float yaw, Material material)
        {
            var instance = Place(parent, model, position, height, yaw);
            if (instance == null)
                return null;

            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                var materials = new Material[renderer.sharedMaterials.Length];
                for (var i = 0; i < materials.Length; i++)
                    materials[i] = material;
                renderer.sharedMaterials = materials;
            }

            return instance;
        }

        /// <summary>Places a character model with the materials its gameplay prefab gives it (matched by renderer name), converted.</summary>
        private static void ModelConverted(Transform parent, string model, string prefab, Vector3 position, float height, float yaw)
        {
            var instance = Place(parent, model, position, height, yaw);
            if (instance == null)
                return;

            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/{prefab}.prefab");
            var byName = new Dictionary<string, Material[]>();
            if (source != null)
                foreach (var renderer in source.GetComponentsInChildren<Renderer>(true))
                    byName[renderer.name] = renderer.sharedMaterials;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                if (byName.TryGetValue(renderer.name, out var prefabMaterials) && prefabMaterials.Length == renderer.sharedMaterials.Length)
                    renderer.sharedMaterials = prefabMaterials;

            var cache = new Dictionary<Material, Material>();
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null)
                        continue;
                    if (!cache.TryGetValue(materials[i], out var converted))
                        cache[materials[i]] = converted = Convert(materials[i]);
                    materials[i] = converted;
                }

                renderer.sharedMaterials = materials;
            }
        }

        /// <summary>Instantiates a model scaled to a height, standing on y = position.y (its lowest point measured, not assumed).</summary>
        private static GameObject Place(Transform parent, string model, Vector3 position, float height, float yaw)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}/{model}.fbx");
            if (asset == null)
            {
                Debug.LogWarning($"{LogPrefix} Missing model {model}.");
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f) * asset.transform.rotation);
            var bounds = MeasureBounds(instance);
            if (bounds.size.y > 0.001f)
                instance.transform.localScale *= height / bounds.size.y;
            bounds = MeasureBounds(instance);
            instance.transform.position += Vector3.up * (position.y - bounds.min.y);
            return instance;
        }

        private static Bounds MeasureBounds(GameObject instance)
        {
            var renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(instance.transform.position, Vector3.zero);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
                bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        // ---------- Helpers ----------

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var colour) ? colour : Color.magenta;

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
