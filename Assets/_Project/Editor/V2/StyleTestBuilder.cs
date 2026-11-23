// V2 editor tool: GnoMore/V2/Construir escena de estilo. Builds Scenes/V2/StyleTest.unity, a 20x20 m look-dev set (rock, wall,
// caravan, lush stylised vegetation, a carnivorous plant corner, camper, gnome, distant landmarks for the aerial perspective) with the
// «ligne claire» world shader, the StylizedPlant shader, the poster sky and the V2 palette (Docs/v2/estilo-visual.md).
// Idempotent: materials and generated meshes are overwritten in place and the scene is rebuilt from scratch every time.
using System.Collections.Generic;
using System.IO;
using BetterTogether.Diagnostics;
using BetterTogether.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace BetterTogether.EditorTools.V2
{
    public static class StyleTestBuilder
    {
        private const string LogPrefix = "[StyleTestBuilder]";
        private const string MaterialFolder = "Assets/_Project/Materials/V2";
        private const string AutoFolder = "Assets/_Project/Materials/V2/Auto";
        private const string ScenePath = "Assets/_Project/Scenes/V2/StyleTest.unity";
        private const string ModelFolder = "Assets/_Project/Models";

        // V2 palette: light / shadow pairs. Never grey or black; the darkest ink is aubergine.
        public static class Palette
        {
            public const string Ink = "#3B2A5C";
            public const string Zenith = "#5FC8F0";
            public const string Horizon = "#FFE6DA";
            public const string Sun = "#FFF4E6";
        }

        private static Material _grass, _soil, _coral, _vanilla, _lilac, _lemon, _mint, _aubergine, _teal;
        private static Material _fernGold, _fernSunset, _fernTeal, _grassBlades, _trapSkin, _trapTeeth, _trapLeaf, _stem, _pitcher, _capPink, _capStem, _fiddle;
        private static Material _pitcherLidMat, _lip, _spot, _trunk;
        private static Vector3 _cameraPosition;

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
            EnsureFolder(PlantMeshFactory.Folder);
            EnsureFolder(Path.GetDirectoryName(ScenePath)!.Replace('\\', '/'));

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
            _grass = Mat("Cesped", "#6CCB7E", "#2F8F86");
            _grass.SetColor("_PatchColor", Hex("#9BE36F"));
            _grass.SetFloat("_PatchStrength", 1f);
            _grass.SetFloat("_PatchScale", 0.09f);
            _grass.SetFloat("_PatchCover", 0.56f);
            _grass.SetFloat("_GroundGradient", 0f);
            _soil = Mat("Tierra", "#FFD7A8", "#D58FA6");
            _soil.SetFloat("_GroundGradient", 0f);
            _coral = Mat("Coral", "#FF8F70", "#B0558F");
            _vanilla = Mat("Vainilla", "#FFF1C9", "#C79BD8");
            _lilac = Mat("Lila", "#B98CFF", "#6A4FC0");
            _lemon = Mat("Limon", "#FFE45C", "#E08A4F");
            _mint = Mat("Menta", "#6FE3C8", "#3A8FA8");
            _aubergine = Mat("Berenjena", "#6B4E9A", Palette.Ink);
            _teal = Mat("PinoTurquesa", "#3FC7A6", "#2D6F9A");

            // Vegetation: colour runs root -> tip, warm edges, light midrib, leaflets cut out of the blade.
            _fernGold = Plant("HelechoDorado", "#C2243F", "#FFC93C", "#E0303F", 0.3f, "#FFE7A0", 0.8f, leaflets: 11f, cut: 0.36f);
            _fernSunset = Plant("HelechoAtardecer", "#6E1A6B", "#FF8A3D", "#E0206E", 0.3f, "#FFD08A", 0.7f, leaflets: 10f, cut: 0.36f);
            _fernTeal = Plant("HelechoTurquesa", "#1F3F95", "#EAF3B0", "#3A62D0", 0.28f, "#F7FAD8", 0.8f, leaflets: 11f, cut: 0.36f);
            _grassBlades = Plant("CespedVivo", "#2F9A80", "#C2F26E", "#C2F26E", 0f, "#FFFFFF", 0f, wind: 0.07f);
            _grassBlades.SetFloat("_Translucency", 0.7f);
            _grassBlades.SetColor("_ShadowTint", new Color(0.78f, 0.74f, 0.9f));
            // Juice: gusts roll over the grass and everything parts around the players.
            _grassBlades.SetFloat("_GustStrength", 0.6f);
            _grassBlades.SetFloat("_TouchStrength", 1.3f);
            foreach (var fern in new[] { _fernGold, _fernSunset, _fernTeal })
            {
                fern.SetFloat("_GustStrength", 0.35f);
                fern.SetFloat("_TouchStrength", 0.9f);
            }

            _trapSkin = Plant("TrampaPiel", "#1F8A57", "#B8F04A", "#FF2E5A", 0.14f, "#FFFFFF", 0f, wind: 0f);
            _trapSkin.SetColor("_InnerColor", Hex("#FF3D86"));
            _trapSkin.SetFloat("_InnerMix", 1f);
            _trapTeeth = Plant("TrampaDientes", "#FFE2B0", "#FFFFFF", "#FFFFFF", 0f, "#FFFFFF", 0f, wind: 0f);
            _trapLeaf = Plant("TrampaHoja", "#1F8A57", "#9BE85A", "#FF4D6A", 0.12f, "#D8FF9A", 0.6f, wind: 0.04f);
            _stem = Plant("Tallo", "#1C6E4F", "#6FD46A", "#6FD46A", 0f, "#FFFFFF", 0f, wind: 0f);
            _pitcher = Plant("Jarra", "#5B2A9E", "#FF6FB0", "#FFD84D", 0f, "#FFFFFF", 0f, wind: 0f, power: 1.5f);
            _pitcher.SetColor("_InnerColor", Hex("#2B1450"));
            _pitcher.SetFloat("_InnerMix", 1f);
            _pitcher.SetColor("_SpotColor", new Color(0.24f, 0.07f, 0.4f, 0.85f));
            _pitcher.SetFloat("_SpotDensity", 6f);
            _pitcher.SetFloat("_SpotSize", 0.2f);
            _trunk = Plant("TroncoHelecho", "#4A2366", "#9A5CB0", "#9A5CB0", 0f, "#FFFFFF", 0f, wind: 0f);
            _trunk.SetColor("_SpotColor", new Color(0.18f, 0.08f, 0.3f, 0.9f));
            _trunk.SetFloat("_SpotDensity", 7f);
            _trunk.SetFloat("_SpotSize", 0.3f);
            _pitcherLidMat = Plant("JarraTapa", "#FF6FB0", "#FFD84D", "#FFD84D", 0.15f, "#FFFFFF", 0f, wind: 0.03f);
            _lip = Plant("JarraLabio", "#FFD84D", "#FFD84D", "#FFD84D", 0f, "#FFFFFF", 0f, wind: 0f);
            _spot = Mat("Lunar", "#FFF8EC", "#E6C8F2");
            _capPink = Plant("SombreroSeta", "#E2408F", "#FFC2E0", "#FFC2E0", 0f, "#FFFFFF", 0f, wind: 0f);
            _capPink.SetColor("_InnerColor", Hex("#FFF1C9"));
            _capPink.SetFloat("_InnerMix", 1f);
            _capPink.SetColor("_GillColor", new Color(0.92f, 0.62f, 0.82f, 0.9f));
            _capPink.SetFloat("_GillCount", 56f);
            _capStem = Plant("PieSeta", "#D9C2F0", "#FFF6E0", "#FFF6E0", 0f, "#FFFFFF", 0f, wind: 0f);
            _fiddle = Plant("Brote", "#1F8A57", "#C8F25A", "#C8F25A", 0f, "#FFFFFF", 0f, wind: 0f);
            _trapLeaf.SetFloat("_TouchStrength", 0.6f);
            _fiddle.SetFloat("_TouchStrength", 0.4f);
        }

        private static Material Plant(string name, string root, string tip, string edge, float edgeWidth, string midrib, float midribStrength,
            float leaflets = 0f, float cut = 0f, float wind = 0.05f, float power = 1f)
        {
            var path = $"{MaterialFolder}/M2P_{name}.mat";
            var shader = Shader.Find("GnoMore/StylizedPlant");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetColor("_RootColor", Hex(root));
            material.SetColor("_TipColor", Hex(tip));
            material.SetColor("_EdgeColor", Hex(edge));
            material.SetFloat("_EdgeWidth", edgeWidth);
            var rib = Hex(midrib);
            rib.a = midribStrength;
            material.SetColor("_MidribColor", rib);
            material.SetFloat("_Leaflets", leaflets);
            material.SetFloat("_CutWidth", cut);
            material.SetFloat("_CutDepth", 0.2f);
            material.SetFloat("_LeafSlant", 2.2f);
            material.SetColor("_SpotColor", new Color(0f, 0f, 0f, 0f));
            material.SetColor("_GillColor", new Color(0f, 0f, 0f, 0f));
            material.SetFloat("_WindStrength", wind);
            material.SetFloat("_GradientPower", power);
            material.SetFloat("_InnerMix", 0f);
            material.SetFloat("_GustStrength", 0f);
            material.SetFloat("_TouchStrength", 0f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Mat(string name, string light, string shadow)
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
            _cameraPosition = camera.transform.position;
            camera.transform.LookAt(new Vector3(0f, 1.4f, 4f));
            camera.AddComponent<AudioListener>();
            SetupPostProcess(cam);
        }

        private static void BuildSet()
        {
            var root = new GameObject("EstiloV2").transform;
            var random = new System.Random(3);

            // Floor: flat two-tone patches under a field of live grass; a sandy path that the grass avoids.
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Suelo";
            ground.transform.SetParent(root);
            ground.transform.localScale = new Vector3(40f, 1f, 40f);
            ground.GetComponent<Renderer>().sharedMaterial = _grass;
            Box(root, "Sendero", new Vector3(0.3f, 0.01f, 3f), new Vector3(2.2f, 0.02f, 16f), _soil, 4f);
            BuildGrass(root);

            // Caravan: the one human thing in the clearing.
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

            Model(root, "NewAssets/SM_Rock_Cluster", new Vector3(-2.9f, 0f, 4.6f), 1.1f, 30f, _coral);
            Model(root, "NewAssets/SM_Rock_02", new Vector3(2.9f, 0f, 6.4f), 0.8f, 120f, _vanilla);
            Model(root, "NewAssets/SM_Bush_01", new Vector3(-0.9f, 0f, 6.3f), 0.9f, 0f, _lilac);

            // Lush ferns: three colourways, from knee-high to taller than the camper.
            var fernA = PlantMeshFactory.Rosette("Helecho_A", 11, 16, 1f, 0.2f, 0.22f);
            var fernB = PlantMeshFactory.Rosette("Helecho_B", 23, 13, 0.8f, 0.17f, 0.28f);
            Fern(root, fernA, _fernGold, new Vector3(-3.2f, 0f, -3.5f), 1.8f);
            Fern(root, fernB, _fernTeal, new Vector3(3.8f, 0f, -2.5f), 2.1f);
            Fern(root, fernB, _fernSunset, new Vector3(-1.8f, 0f, -0.6f), 1.1f);
            Fern(root, fernA, _fernGold, new Vector3(2.2f, 0f, 2.6f), 1.2f);
            Fern(root, fernA, _fernTeal, new Vector3(-4.8f, 0f, 1.8f), 1.6f);
            Fern(root, fernB, _fernSunset, new Vector3(5.6f, 0f, 1.0f), 1.4f);
            Fern(root, fernA, _fernSunset, new Vector3(-5.8f, 0f, 10.5f), 2.6f);
            Fern(root, fernB, _fernGold, new Vector3(1.6f, 0f, 11.8f), 2.2f);
            Fern(root, fernA, _fernTeal, new Vector3(-0.6f, 0f, 4.2f), 0.8f);

            // Tree ferns: a scaly trunk with a crown of fronds, the vertical layer of the jungle.
            var crown = PlantMeshFactory.Rosette("Helecho_Copa", 57, 15, 2.3f, 0.36f, 0.2f, 30f, -55f);
            var trunkSpine = new List<Vector3>();
            for (var i = 0; i <= 12; i++)
            {
                var t = i / 12f;
                trunkSpine.Add(new Vector3(Mathf.Sin(t * 2.2f) * 0.35f, 3.5f * t, Mathf.Sin(t * 1.4f) * 0.2f));
            }

            var trunk = PlantMeshFactory.Tube("Helecho_Tronco", trunkSpine, Taper(trunkSpine.Count, 0.24f, 0.15f), 12);
            TreeFern(root, trunk, trunkSpine[^1], crown, _fernTeal, new Vector3(-8.2f, 0f, 8.4f), 4.6f);
            TreeFern(root, trunk, trunkSpine[^1], crown, _fernSunset, new Vector3(9.4f, 0f, 12.6f), 5.2f);
            TreeFern(root, trunk, trunkSpine[^1], crown, _fernGold, new Vector3(11.6f, 0f, 0.4f), 3.8f);
            TreeFern(root, trunk, trunkSpine[^1], crown, _fernTeal, new Vector3(-10.5f, 0f, -1.5f), 3.4f);

            // Carnivorous corner: giant flytraps panting and snapping, pitchers taller than a gnome.
            BuildCarnivoreMeshes();
            Flytrap(root, new Vector3(5.2f, 0f, 6.5f), 3.6f);
            Flytrap(root, new Vector3(8.6f, 0f, 3.2f), 2.6f);
            Flytrap(root, new Vector3(7.2f, 0f, 10.6f), 4.6f);
            Pitcher(root, new Vector3(3.7f, 0f, 4.8f), 1.8f, 20f);
            Pitcher(root, new Vector3(9.9f, 0f, 7.6f), 2.9f, 140f);
            Pitcher(root, new Vector3(6.3f, 0f, 2.9f), 1.3f, 260f);

            // Giant mushrooms and fiddleheads curling out of the grass.
            BuildMushroomMeshes();
            Mushroom(root, new Vector3(-6.6f, 0f, 6.1f), 3.3f);
            Mushroom(root, new Vector3(-8.2f, 0f, 3.0f), 2.0f);
            Mushroom(root, new Vector3(-4.4f, 0f, 11.2f), 4.4f);
            Mushroom(root, new Vector3(-3.6f, 0f, 2.6f), 0.9f);
            var fiddleSpine = PlantMeshFactory.FiddleheadSpine(1.2f, 0.32f);
            var fiddle = PlantMeshFactory.Tube("Brote", fiddleSpine, Taper(fiddleSpine.Count, 0.075f, 0.018f));
            foreach (var (pos, h) in new[] { (new Vector3(-1.2f, 0f, 1.9f), 1.0f), (new Vector3(1.9f, 0f, 0.4f), 0.8f), (new Vector3(-2.6f, 0f, 6.4f), 1.4f), (new Vector3(4.4f, 0f, 8.6f), 1.7f), (new Vector3(-0.2f, 0f, -1.6f), 0.7f) })
            {
                var go = Spawn(root, "Brote", fiddle, _fiddle, pos, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), h / 1.2f);
                Alive(go, 5f, 0.25f, 0.03f);
            }

            // Mid-distance pines with a few giant ferns among them; far mesas fade into the horizon.
            for (var i = 0; i < 9; i++)
            {
                var pos = new Vector3(-26f + i * 6.5f + (float)random.NextDouble() * 3f, 0f, 22f + (float)random.NextDouble() * 10f);
                Model(root, "NewAssets/SM_Pine_01", pos, 6f + (float)random.NextDouble() * 4f, random.Next(360), _teal);
            }

            Fern(root, fernA, _fernSunset, new Vector3(-12f, 0f, 19f), 7f);
            Fern(root, fernB, _fernTeal, new Vector3(13f, 0f, 21f), 8f);
            Fern(root, fernA, _fernGold, new Vector3(3f, 0f, 27f), 9f);

            Model(root, "NewAssets/SM_Rock_Flat", new Vector3(-42f, 0f, 90f), 20f, 10f, _coral);
            Model(root, "NewAssets/SM_Rock_01", new Vector3(8f, 0f, 125f), 30f, 60f, _coral);
            Model(root, "NewAssets/SM_Rock_Flat", new Vector3(58f, 0f, 100f), 16f, 200f, _vanilla);
            Model(root, "NewAssets/SM_Rock_03", new Vector3(30f, 0f, 110f), 34f, 30f, _coral);

            // Players: auto-converted materials keep their colours, pushed a bit more vivid.
            var camper = ModelConverted(root, "campista", "Prefabs/Camper", new Vector3(0.9f, 0f, 1.6f), 1.75f, 170f);
            var gnome = ModelConverted(root, "gnomo1", "Prefabs/Gnome", new Vector3(-1.4f, 0f, 3.2f), 0.9f, 160f);
            if (gnome != null)
                gnome.AddComponent<PlantToucher>();

            // Look-dev walker: WASD through the set to feel the vegetation react. Autopilot route for unattended captures.
            var player = new GameObject("Jugador");
            player.transform.SetParent(root);
            player.transform.SetPositionAndRotation(new Vector3(0.9f, 0f, 1.6f), Quaternion.Euler(0f, 170f, 0f));
            if (camper != null)
                camper.transform.SetParent(player.transform, true);
            player.AddComponent<PlantToucher>();
            player.AddComponent<StyleTestWalker>().Configure(camper != null ? camper.transform : null, new[]
            {
                new Vector3(0.6f, 0f, -3.5f), new Vector3(-2.6f, 0f, -3.2f), new Vector3(-1.7f, 0f, -0.4f), new Vector3(-5.4f, 0f, 5.6f),
                new Vector3(-0.6f, 0f, 4.2f), new Vector3(2.4f, 0f, 2.8f), new Vector3(4.6f, 0f, 3.6f), new Vector3(5.3f, 0f, 4.6f),
                new Vector3(3.6f, 0f, -1.8f),
            }, false);

            new GameObject("InteraccionPlantas").AddComponent<PlantInteractionHub>();

            // Pollen drifting over the whole clearing.
            Particles(root, "Polen", new Vector3(0f, 1.6f, 5f), "#FFF39A", "#FFC2E8", new Vector2(0.04f, 0.1f), new Vector2(0.05f, 0.25f),
                new Vector2(6f, 10f), -0.01f, 30f, ParticleSystemShapeType.Box, 1f, 0f, new Vector3(30f, 3f, 26f), 0.35f, 400, up: false);
        }

        // ---------- Vegetation ----------

        private static void BuildGrass(Transform root)
        {
            const float pathYaw = 4f * Mathf.Deg2Rad;
            bool Keep(Vector2 p)
            {
                var acrossPath = Mathf.Abs(p.x - 0.3f - (p.y - 3f) * Mathf.Tan(pathYaw));
                if (acrossPath < 1.2f && p.y > -5.2f && p.y < 11.2f)
                    return false;
                var c = new Vector2(p.x + 2.2f, p.y - 8.5f);
                return Mathf.Abs(c.x) > 2.8f || Mathf.Abs(c.y) > 1.4f;
            }

            var meshes = PlantMeshFactory.GrassField("CespedVivo", 5, new Rect(-16f, -7f, 32f, 30f), 28000, new Vector2(0.18f, 0.55f), Keep);
            var parent = new GameObject("CespedVivo").transform;
            parent.SetParent(root);
            foreach (var mesh in meshes)
            {
                var go = Spawn(parent, mesh.name, mesh, _grassBlades, Vector3.zero, Quaternion.identity, 1f);
                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void Fern(Transform root, Mesh mesh, Material material, Vector3 position, float size)
        {
            var yaw = Mathf.Repeat(position.x * 53f + position.z * 31f, 360f);
            var go = Spawn(root, "Helecho", mesh, material, position, Quaternion.Euler(0f, yaw, 0f), size);
            // Brushing a fern shakes it and throws a few bright flecks in its own colours.
            var flecks = Particles(go.transform, "Hojitas", new Vector3(0f, 0.35f, 0f), HexOf(material, "_TipColor"), HexOf(material, "_EdgeColor"),
                new Vector2(0.05f, 0.1f), new Vector2(1f, 2.4f), new Vector2(0.7f, 1.3f), 0.8f, 0f, ParticleSystemShapeType.Hemisphere, 0.5f, 0f, Vector3.one, 0.3f, 60);
            Alive(go, 1.2f, 0.3f, 0.02f).ConfigureReaction(1.0f, 0.1f, 10f, flecks, 10);
        }

        private static readonly List<Vector3> _pitcherRim = new();
        private static Vector3 _lidAnchor;
        private static void TreeFern(Transform root, Mesh trunk, Vector3 top, Mesh crown, Material crownMaterial, Vector3 position, float height)
        {
            var yaw = Mathf.Repeat(position.x * 29f + position.z * 47f, 360f);
            var plant = Spawn(root, "HelechoArboreo", trunk, _trunk, position, Quaternion.Euler(0f, yaw, 0f), height / 4.3f);
            Spawn(plant.transform, "Copa", crown, crownMaterial, top, Quaternion.identity, 1f, local: true);
            Alive(plant, 1.8f, 0.15f, 0.012f).ConfigureReaction(0.7f, 0.04f, 4f, null, 0);
        }

        private static Mesh _trapStem, _trapLobe, _trapTeethMesh, _trapLeaves, _pitcherBody, _pitcherLid, _pitcherLip, _mushroomCap, _mushroomStem;

        private const float TrapUnitHeight = 3f;

        private static void BuildCarnivoreMeshes()
        {
            var spine = new List<Vector3>();
            for (var i = 0; i <= 16; i++)
            {
                var t = i / 16f;
                spine.Add(new Vector3(Mathf.Sin(t * Mathf.PI) * 0.25f, TrapUnitHeight * t, Mathf.Sin(t * Mathf.PI * 1.5f) * 0.3f));
            }

            _trapStem = PlantMeshFactory.Tube("Trampa_Tallo", spine, Taper(17, 0.14f, 0.09f));
            _trapLobe = PlantMeshFactory.Lobe("Trampa_Mandibula", 2.0f, 1.5f, 0.6f);
            _trapTeethMesh = PlantMeshFactory.Teeth("Trampa_Dientes", 2.0f, 1.5f, 0.6f, 17, 0.45f);
            _trapLeaves = PlantMeshFactory.Rosette("Trampa_Hojas", 41, 8, 1.5f, 0.3f, 0.2f);

            _pitcherRim.Clear();
            _pitcherBody = PlantMeshFactory.Pitcher("Jarra_Cuerpo", new[]
            {
                new Vector2(0.06f, 0f), new Vector2(0.34f, 0.1f), new Vector2(0.55f, 0.38f), new Vector2(0.58f, 0.7f),
                new Vector2(0.44f, 1.05f), new Vector2(0.28f, 1.35f), new Vector2(0.24f, 1.55f), new Vector2(0.32f, 1.75f),
                new Vector2(0.46f, 1.88f), new Vector2(0.56f, 1.95f),
            }, 0.35f, 0.55f, _pitcherRim);
            _pitcherLid = PlantMeshFactory.Save(PlantMeshFactory.Frond(0.8f, 0.42f, 75f, 15f, 0.15f).ToMesh("Jarra_Tapa"));
            _pitcherLip = PlantMeshFactory.Tube("Jarra_Labio", _pitcherRim, Taper(_pitcherRim.Count, 0.08f, 0.08f), 8);
            _lidAnchor = _pitcherRim[0];
            foreach (var point in _pitcherRim)
                if (point.z < _lidAnchor.z)
                    _lidAnchor = point;
        }

        private static void BuildMushroomMeshes()
        {
            _mushroomCap = PlantMeshFactory.Lathe("Seta_Sombrero", new[]
            {
                new Vector2(1.2f, 0f), new Vector2(1.16f, 0.16f), new Vector2(1.0f, 0.42f), new Vector2(0.7f, 0.66f),
                new Vector2(0.32f, 0.8f), new Vector2(0f, 0.85f),
            }, 28);
            var spine = new List<Vector3>();
            for (var i = 0; i <= 10; i++)
                spine.Add(new Vector3(Mathf.Sin(i / 10f * Mathf.PI) * 0.12f, 2.1f * i / 10f, 0f));
            _mushroomStem = PlantMeshFactory.Tube("Seta_Pie", spine, Taper(11, 0.24f, 0.15f), 14);
        }

        private static void Flytrap(Transform root, Vector3 position, float height)
        {
            var scale = height / (TrapUnitHeight + 0.6f);
            var plant = new GameObject("Atrapamoscas").transform;
            plant.SetParent(root);
            plant.SetPositionAndRotation(position, Quaternion.Euler(0f, FaceCamera(position), 0f));
            plant.localScale = Vector3.one * scale;

            Spawn(plant, "Hojas", _trapLeaves, _trapLeaf, Vector3.zero, Quaternion.identity, 1f, local: true);
            Spawn(plant, "Tallo", _trapStem, _stem, Vector3.zero, Quaternion.identity, 1f, local: true);

            // The head sits on the stem tip, tilted a little forward; jaws hinge at the back of the head.
            var head = new GameObject("Cabeza").transform;
            head.SetParent(plant, false);
            head.localPosition = new Vector3(0f, TrapUnitHeight, 0f);
            head.localRotation = Quaternion.Euler(12f, 0f, 0f);
            var lower = Jaw(head, "MandibulaInferior", false);
            var upper = Jaw(head, "MandibulaSuperior", true);
            plant.gameObject.AddComponent<CarnivoreTrap>().Configure(upper, lower, head, 38f);
            Alive(plant.gameObject, 2.5f, 0.2f, 0.015f).ConfigureReaction(0.6f, 0.06f, 6f, null, 0);
        }

        private static Transform Jaw(Transform head, string name, bool upper)
        {
            var jaw = new GameObject(name).transform;
            jaw.SetParent(head, false);
            jaw.localPosition = new Vector3(0f, 0f, -0.7f);
            jaw.localScale = new Vector3(1f, upper ? -1f : 1f, 1f);
            Spawn(jaw, "Piel", _trapLobe, _trapSkin, Vector3.zero, Quaternion.identity, 1f, local: true);
            Spawn(jaw, "Dientes", _trapTeethMesh, _trapTeeth, Vector3.zero, Quaternion.identity, 1f, local: true);
            return jaw;
        }

        private static void Pitcher(Transform root, Vector3 position, float height, float yaw)
        {
            var plant = Spawn(root, "Jarra", _pitcherBody, _pitcher, position, Quaternion.Euler(0f, yaw, 0f), height / 1.95f);
            Spawn(plant.transform, "Labio", _pitcherLip, _lip, Vector3.zero, Quaternion.identity, 1f, local: true);
            // The lid grows from the back of the rim and leans over the mouth.
            Spawn(plant.transform, "Tapa", _pitcherLid, _pitcherLidMat, _lidAnchor, Quaternion.Euler(-5f, 0f, 0f), 1f, local: true);
            // Bump a pitcher and it wobbles and burps bubbles out of its mouth.
            var mouth = Vector3.zero;
            foreach (var point in _pitcherRim)
                mouth += point;
            mouth /= Mathf.Max(_pitcherRim.Count, 1);
            var bubbles = Particles(plant.transform, "Burbujas", mouth, "#FF9AD0", "#D8B4FF", new Vector2(0.08f, 0.2f), new Vector2(1.2f, 2.6f),
                new Vector2(1.1f, 1.9f), 0.25f, 0f, ParticleSystemShapeType.Cone, 0.25f, 18f, Vector3.one, 0.4f, 60);
            Alive(plant, 2f, 0.18f, 0.03f).ConfigureReaction(1.1f, 0.16f, 9f, bubbles, 14);
        }

        private static void Mushroom(Transform root, Vector3 position, float height)
        {
            var scale = height / 2.9f;
            var yaw = Mathf.Repeat(position.x * 41f + position.z * 17f, 360f);
            var plant = Spawn(root, "Seta", _mushroomStem, _capStem, position, Quaternion.Euler(0f, yaw, 0f), scale);
            var cap = Spawn(plant.transform, "Sombrero", _mushroomCap, _capPink, new Vector3(0f, 2.02f, 0f), Quaternion.Euler(4f, 0f, 0f), 1f, local: true);
            for (var i = 0; i < 7; i++)
            {
                // Spots sit on the cap surface: radius along the profile, height read from the same profile.
                var radius = i == 0 ? 0f : 0.45f + (i % 2) * 0.35f;
                var angle = i * 2.4f;
                var height2 = radius < 0.5f ? 0.82f : radius < 0.9f ? 0.6f : 0.36f;
                var spot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                spot.name = "Lunar";
                Object.DestroyImmediate(spot.GetComponent<Collider>());
                spot.transform.SetParent(cap.transform, false);
                spot.transform.localPosition = new Vector3(Mathf.Cos(angle) * radius, height2, Mathf.Sin(angle) * radius);
                spot.transform.localRotation = Quaternion.FromToRotation(Vector3.up, new Vector3(Mathf.Cos(angle) * radius, 0.9f, Mathf.Sin(angle) * radius).normalized);
                spot.transform.localScale = new Vector3(0.26f, 0.06f, 0.26f) * (i == 0 ? 1.3f : 1f);
                spot.GetComponent<Renderer>().sharedMaterial = _spot;
            }

            // Touch a mushroom and it boings, puffing glowing spores from under the cap.
            var spores = Particles(plant.transform, "Esporas", new Vector3(0f, 1.95f, 0f), "#FFD6EE", "#FFF1C9", new Vector2(0.06f, 0.14f), new Vector2(0.4f, 1.3f),
                new Vector2(2.5f, 4f), -0.04f, 0f, ParticleSystemShapeType.Circle, 1.1f, 0f, Vector3.one, 0.5f, 120);
            Alive(plant, 1.5f, 0.12f, 0.03f).ConfigureReaction(1.3f, 0.3f, 5f, spores, 30);
        }

        private static float[] Taper(int count, float from, float to)
        {
            var radii = new float[count];
            for (var i = 0; i < count; i++)
                radii[i] = Mathf.Lerp(from, to, i / (float)(count - 1));
            return radii;
        }

        private static float FaceCamera(Vector3 position)
        {
            var toCamera = _cameraPosition - position;
            return Mathf.Atan2(toCamera.x, toCamera.z) * Mathf.Rad2Deg;
        }

        private static GameObject Spawn(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Quaternion rotation, float scale, bool local = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (local)
            {
                go.transform.localPosition = position;
                go.transform.localRotation = rotation;
            }
            else
            {
                go.transform.SetPositionAndRotation(position, rotation);
            }

            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static LivingPlant Alive(GameObject go, float swayDegrees, float swaySpeed, float breath)
        {
            var plant = go.AddComponent<LivingPlant>();
            var so = new SerializedObject(plant);
            so.FindProperty("_swayDegrees").floatValue = swayDegrees;
            so.FindProperty("_swaySpeed").floatValue = swaySpeed;
            so.FindProperty("_breath").floatValue = breath;
            so.ApplyModifiedPropertiesWithoutUndo();
            return plant;
        }

        // ---------- Particles ----------

        private static Material _particleSoft;

        /// <summary>Soft-dot particle system. Rate 0 = burst only (LivingPlant.Kick emits); up = cone/hemisphere pointing up.</summary>
        private static ParticleSystem Particles(Transform parent, string name, Vector3 localPosition, string colourA, string colourB, Vector2 size,
            Vector2 speed, Vector2 life, float gravity, float rate, ParticleSystemShapeType shape, float radius, float angle, Vector3 box,
            float noise, int max, bool up = true)
        {
            if (_particleSoft == null)
                _particleSoft = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Feel/FeelSoft.mat");

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            if (up)
                go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.playOnAwake = true;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(Hex(colourA), Hex(colourB));
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = max;

            var emission = system.emission;
            emission.rateOverTime = rate;

            var shapeModule = system.shape;
            shapeModule.shapeType = shape;
            shapeModule.radius = radius;
            shapeModule.angle = angle;
            shapeModule.scale = box;

            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            colour.color = fade;

            var sizeModule = system.sizeOverLifetime;
            sizeModule.enabled = true;
            sizeModule.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0.3f)));

            if (noise > 0f)
            {
                var noiseModule = system.noise;
                noiseModule.enabled = true;
                noiseModule.strength = noise;
                noiseModule.frequency = 0.4f;
                noiseModule.scrollSpeed = 0.25f;
            }

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = _particleSoft;
            return system;
        }

        private static string HexOf(Material material, string property) => "#" + ColorUtility.ToHtmlStringRGB(material.GetColor(property));

        // ---------- Post-processing ----------

        private const string ProfilePath = "Assets/_Project/Settings/V2/PP_EstiloV2.asset";

        /// <summary>Light bloom so translucent tips glow, a soft aubergine vignette and a touch more saturation.</summary>
        private static void SetupPostProcess(Camera camera)
        {
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            EnsureFolder(Path.GetDirectoryName(ProfilePath)!.Replace('\\', '/'));
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath) != null)
                AssetDatabase.DeleteAsset(ProfilePath);

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(0.12f);
            bloom.scatter.Override(0.5f);
            var vignette = profile.Add<Vignette>(true);
            vignette.color.Override(Hex(Palette.Ink));
            vignette.intensity.Override(0.08f);
            vignette.smoothness.Override(0.55f);
            var grade = profile.Add<ColorAdjustments>(true);
            grade.saturation.Override(12f);
            grade.contrast.Override(4f);
            foreach (var component in profile.components)
                AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volume = new GameObject("Postproceso").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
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
        private static GameObject ModelConverted(Transform parent, string model, string prefab, Vector3 position, float height, float yaw)
        {
            var instance = Place(parent, model, position, height, yaw);
            if (instance == null)
                return null;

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

            return instance;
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
