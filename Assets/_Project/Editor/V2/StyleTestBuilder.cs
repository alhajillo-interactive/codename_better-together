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
        private const string ScenePath = "Assets/_Project/_Archive/Scenes/V2/StyleTest.unity";
        private const string ModelFolder = "Assets/_Project/Models";

        // V2 palette: light / shadow pairs. Never grey or black; the darkest ink is aubergine.
        public static class Palette
        {
            public const string Ink = "#3B2A5C";
            public const string Zenith = "#5FC8F0";
            public const string Horizon = "#FFE6DA";
            public const string Sun = "#FFF4E6";
        }

        internal static Material _grass, _soil, _coral, _vanilla, _lilac, _lemon, _mint, _aubergine, _teal;
        internal static Material _fernGold, _fernSunset, _fernTeal, _grassBlades, _trapSkin, _trapTeeth, _trapLeaf, _stem, _pitcher, _capPink, _capStem, _fiddle;
        internal static Material _pitcherLidMat, _lip, _spot, _trunk, _trapLip, _anemoneStalk, _anemoneDew;
        internal static Material _lanternCap, _lanternStem, _parasolCap, _parasolStem, _puff, _bracket, _twistCap, _twistStem;
        internal static Vector3 _cameraPosition;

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

        internal static void BuildMaterials()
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
            _grassBlades.SetFloat("_TouchStrength", 1.4f);
            foreach (var fern in new[] { _fernGold, _fernSunset, _fernTeal })
            {
                fern.SetFloat("_GustStrength", 0.35f);
                fern.SetFloat("_TouchStrength", 0.55f);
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
            BuildMagicMaterials();
        }

        // Carnivores glow from the inside; mushrooms come in five more species, each with one magic trick.
        internal static void BuildMagicMaterials()
        {
            _trapSkin.SetColor("_SpotColor", new Color(0.62f, 0.06f, 0.24f, 0.75f));
            _trapSkin.SetFloat("_SpotDensity", 9f);
            _trapSkin.SetFloat("_SpotSize", 0.14f);
            Glow(_trapSkin, new Color(1.8f, 0.12f, 0.9f), 0.35f, true, 0.3f, breath: 0.1f, rim: 0.6f);
            _trapLip = Plant("TrampaLabio", "#B0154F", "#FF3D6E", "#FF3D6E", 0f, "#FFFFFF", 0f, wind: 0f);
            Glow(_pitcher, new Color(1.6f, 0.15f, 1.2f), 0.78f, true, 0.3f, breath: 0.1f, rim: 0.5f);
            _pitcherLidMat.SetColor("_SpotColor", new Color(0.45f, 0.08f, 0.4f, 0.8f));
            _pitcherLidMat.SetFloat("_SpotDensity", 8f);
            _pitcherLidMat.SetFloat("_SpotSize", 0.18f);
            _pitcherLidMat.SetColor("_InnerColor", Hex("#FFB0D8"));
            _pitcherLidMat.SetFloat("_InnerMix", 1f);

            _anemoneStalk = Plant("AnemonaTallo", "#1F8A57", "#FF5FA8", "#FF5FA8", 0f, "#FFFFFF", 0f, wind: 0.06f, power: 1.6f);
            _anemoneStalk.SetFloat("_TouchStrength", 1.2f);
            _anemoneStalk.SetFloat("_GustStrength", 0.3f);
            _anemoneDew = Plant("AnemonaRocio", "#FFD6F0", "#FFFFFF", "#FFFFFF", 0f, "#FFFFFF", 0f, wind: 0.06f);
            _anemoneDew.SetFloat("_TouchStrength", 1.2f);
            _anemoneDew.SetFloat("_GustStrength", 0.3f);
            _anemoneDew.SetFloat("_Translucency", 0f);
            Glow(_anemoneDew, new Color(2.4f, 0.25f, 1.8f), -1f, false, 0.3f, breath: 0.08f);

            _lanternCap = Plant("FarolilloSombrero", "#3B3FB8", "#7CF5FF", "#7CF5FF", 0f, "#FFFFFF", 0f, wind: 0f, power: 1.4f);
            _lanternCap.SetColor("_InnerColor", Hex("#2A2F8F"));
            _lanternCap.SetFloat("_InnerMix", 1f);
            // Neon lanterns: steady saturated cyan with a white-hot tube along the silhouette (the halo is GnoMore/GlowHalo).
            Glow(_lanternCap, new Color(0.08f, 1.6f, 2.0f), 0.55f, false, 0.3f, breath: 0.08f, rim: 0.9f);
            _lanternStem = Plant("FarolilloPie", "#BFB2F0", "#F2FBFF", "#F2FBFF", 0f, "#FFFFFF", 0f, wind: 0f);

            _parasolCap = Plant("ParasolSombrero", "#7A4FE0", "#F2D6FF", "#F2D6FF", 0f, "#FFFFFF", 0f, wind: 0f);
            _parasolCap.SetColor("_SpotColor", new Color(1f, 0.97f, 0.9f, 0.9f));
            _parasolCap.SetFloat("_SpotDensity", 2.4f);
            _parasolCap.SetFloat("_SpotSize", 0.2f);
            _parasolCap.SetColor("_InnerColor", Hex("#FFE9A8"));
            _parasolCap.SetFloat("_InnerMix", 1f);
            _parasolCap.SetColor("_GillColor", new Color(0.95f, 0.75f, 0.45f, 0.8f));
            _parasolCap.SetFloat("_GillCount", 70f);
            _parasolStem = Plant("ParasolPie", "#E3D4FF", "#FFFFFF", "#FFFFFF", 0f, "#FFFFFF", 0f, wind: 0f);

            _puff = Plant("Bejin", "#1F9E95", "#C8FFF2", "#C8FFF2", 0f, "#FFFFFF", 0f, wind: 0f);
            _puff.SetColor("_SpotColor", new Color(1f, 1f, 0.95f, 0.85f));
            _puff.SetFloat("_SpotDensity", 6f);
            _puff.SetFloat("_SpotSize", 0.22f);

            _bracket = Plant("Repisa", "#E2552A", "#FFE45C", "#FFF3A0", 0.12f, "#FFFFFF", 0f, wind: 0f);
            _bracket.SetColor("_InnerColor", Hex("#FFF1C9"));
            _bracket.SetFloat("_InnerMix", 1f);
            _bracket.SetColor("_GillColor", new Color(0.9f, 0.7f, 0.5f, 0.6f));
            _bracket.SetFloat("_GillCount", 40f);

            _twistCap = Plant("RetorcidoSombrero", "#FF4F6E", "#FFB84D", "#FFB84D", 0f, "#FFFFFF", 0f, wind: 0f);
            _twistCap.SetColor("_SpotColor", new Color(1f, 1f, 0.9f, 0.85f));
            _twistCap.SetFloat("_SpotDensity", 5f);
            _twistCap.SetFloat("_SpotSize", 0.2f);
            _twistCap.SetColor("_InnerColor", Hex("#FFE0C0"));
            _twistCap.SetFloat("_InnerMix", 1f);
            _twistStem = Plant("RetorcidoPie", "#FFD9A8", "#FFF6E0", "#FFF6E0", 0f, "#FFFFFF", 0f, wind: 0f);
        }

        /// <param name="breath">How deep the glow breathes (0 steady, 1 fades out fully).</param>
        /// <param name="rim">Fresnel halo around the silhouette, times the glow colour.</param>
        internal static void Glow(Material material, Color colour, float start, bool backOnly, float pulse, float breath = 0.3f, float rim = 0f)
        {
            material.SetColor("_GlowColor", colour);
            material.SetFloat("_GlowStart", start);
            material.SetFloat("_GlowBackOnly", backOnly ? 1f : 0f);
            material.SetFloat("_GlowPulse", pulse);
            material.SetFloat("_GlowBreath", breath);
            material.SetFloat("_GlowRim", rim);
        }

        internal static Material Plant(string name, string root, string tip, string edge, float edgeWidth, string midrib, float midribStrength,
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
            if (cut > 0f)
                material.EnableKeyword("_LEAFLETS");
            else
                material.DisableKeyword("_LEAFLETS");
            material.SetFloat("_CutDepth", 0.2f);
            material.SetFloat("_LeafSlant", 2.2f);
            material.SetColor("_SpotColor", new Color(0f, 0f, 0f, 0f));
            material.SetColor("_GillColor", new Color(0f, 0f, 0f, 0f));
            material.SetFloat("_WindStrength", wind);
            material.SetFloat("_GradientPower", power);
            material.SetFloat("_InnerMix", 0f);
            material.SetFloat("_GustStrength", 0f);
            material.SetFloat("_TouchStrength", 0f);
            material.SetColor("_GlowColor", Color.black);
            material.SetFloat("_GlowStart", 0.7f);
            material.SetFloat("_GlowBackOnly", 0f);
            material.SetFloat("_GlowPulse", 1.5f);
            material.SetFloat("_GlowBreath", 0.3f);
            material.SetFloat("_GlowRim", 0f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static Material Mat(string name, string light, string shadow)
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
        internal static Material Convert(Material source)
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
        internal static readonly Dictionary<string, string> Accents = new()
        {
            { "Clothes_yellow", "#FF7A1A" },
        };

        internal static Color Vivid(Color colour)
        {
            Color.RGBToHSV(colour, out var h, out var s, out var v);
            if (v < 0.18f)
                return Hex(Palette.Ink);
            return Color.HSVToRGB(h, Mathf.Clamp01(s * 1.15f), Mathf.Clamp01(v * 1.08f + 0.04f));
        }

        internal static Color ShadowOf(Color light)
        {
            Color.RGBToHSV(light, out var h, out var s, out var v);
            const float violet = 0.74f;
            var delta = Mathf.Repeat(violet - h + 0.5f, 1f) - 0.5f;
            h = Mathf.Repeat(h + delta * 0.25f, 1f);
            return Color.HSVToRGB(h, Mathf.Clamp01(s * 1.1f + 0.12f), v * 0.62f);
        }

        // ---------- Scene ----------

        internal static void SetupLightingAndSky()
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

        internal static void BuildSet()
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
            _treeFernSpine = trunkSpine;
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
            Anemone(root, new Vector3(10.8f, 0f, 4.6f), 1.3f);
            Anemone(root, new Vector3(11.4f, 0f, 10.2f), 1.0f);
            Anemone(root, new Vector3(3.0f, 0f, 9.6f), 0.9f);

            // Fireflies over the carnivorous corner.
            Particles(root, "Luciernagas", new Vector3(6.5f, 1.6f, 6.5f), "#FFE45C", "#7CF5FF", new Vector2(0.06f, 0.12f), new Vector2(0.05f, 0.2f),
                new Vector2(4f, 7f), 0f, 10f, ParticleSystemShapeType.Box, 1f, 0f, new Vector3(9f, 2.5f, 9f), 0.6f, 80, up: false, additive: true);

            // Giant mushrooms and fiddleheads curling out of the grass.
            BuildMushroomMeshes();
            Mushroom(root, new Vector3(-6.6f, 0f, 6.1f), 3.3f);
            Mushroom(root, new Vector3(-8.2f, 0f, 3.0f), 2.0f);
            Mushroom(root, new Vector3(-4.4f, 0f, 11.2f), 4.4f);
            Mushroom(root, new Vector3(-3.6f, 0f, 2.6f), 0.9f);
            BuildMushroomVariants();
            LanternCluster(root, new Vector3(-9.6f, 0f, 5.6f), 7, 11);
            LanternCluster(root, new Vector3(-4.2f, 0f, 7.0f), 5, 23);
            Parasol(root, new Vector3(-12.0f, 0f, 9.5f), 4.2f);
            Parasol(root, new Vector3(-7.8f, 0f, 12.8f), 3.4f);
            Puffballs(root, new Vector3(-6.0f, 0f, 0.6f), 5, 31);
            Puffballs(root, new Vector3(-7.4f, 0f, -2.4f), 4, 37);
            Twisted(root, new Vector3(-5.2f, 0f, 4.2f), 2.2f, 20f);
            Twisted(root, new Vector3(-9.8f, 0f, 1.4f), 1.6f, 200f);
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

        internal static void BuildGrass(Transform root)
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

        internal static void Fern(Transform root, Mesh mesh, Material material, Vector3 position, float size)
        {
            var yaw = Mathf.Repeat(position.x * 53f + position.z * 31f, 360f);
            var go = Spawn(root, "Helecho", mesh, material, position, Quaternion.Euler(0f, yaw, 0f), size);
            // Brushing a fern shakes it and throws a few bright flecks in its own colours.
            var flecks = Particles(go.transform, "Hojitas", new Vector3(0f, 0.35f, 0f), HexOf(material, "_TipColor"), HexOf(material, "_EdgeColor"),
                new Vector2(0.05f, 0.1f), new Vector2(1f, 2.4f), new Vector2(0.7f, 1.3f), 0.8f, 0f, ParticleSystemShapeType.Hemisphere, 0.5f, 0f, Vector3.one, 0.3f, 60);
            Alive(go, 1.2f, 0.3f, 0.02f).ConfigureReaction(0.7f, 0.03f, 5f, flecks, 8);
        }

        internal static readonly List<Vector3> _pitcherRim = new();
        internal static readonly List<Vector3> _trapSpine = new();
        internal static Mesh _trapLipMesh, _trapCollar, _trapStemLeaf, _pitcherTendril, _anemone, _anemoneDrops;
        internal static Mesh _lanternStemMesh, _lanternCapMesh, _parasolStemMesh, _parasolSkirt, _parasolCapMesh, _puffMesh, _bracketMesh, _twistStemMesh, _twistCapMesh;
        internal static Vector3 _twistTop;
        internal static Vector3 _lidAnchor;
        internal static List<Vector3> _treeFernSpine;

        internal static void TreeFern(Transform root, Mesh trunk, Vector3 top, Mesh crown, Material crownMaterial, Vector3 position, float height)
        {
            var yaw = Mathf.Repeat(position.x * 29f + position.z * 47f, 360f);
            var plant = Spawn(root, "HelechoArboreo", trunk, _trunk, position, Quaternion.Euler(0f, yaw, 0f), height / 4.3f);
            Spawn(plant.transform, "Copa", crown, crownMaterial, top, Quaternion.identity, 1f, local: true);
            // Bracket fungi climbing the trunk.
            if (_bracketMesh == null)
                _bracketMesh = PlantMeshFactory.Lobe("Repisa", 1.3f, 0.85f, 0.16f);
            for (var k = 0; k < 3; k++)
            {
                var point = _treeFernSpine[3 + k * 2];
                var bracketYaw = yaw * 0.5f + k * 125f;
                var outward = Quaternion.Euler(0f, bracketYaw, 0f) * Vector3.forward;
                var bracket = Spawn(plant.transform, "Repisa", _bracketMesh, _bracket, point + outward * 0.14f, Quaternion.Euler(0f, bracketYaw, 0f), 1f, local: true);
                var size = 1.1f - k * 0.22f;
                bracket.transform.localScale = new Vector3(size, -size, size);
            }
            Alive(plant, 1.8f, 0.15f, 0.012f).ConfigureReaction(0.7f, 0.04f, 4f, null, 0);
        }

        internal static Mesh _trapStem, _trapLobe, _trapTeethMesh, _trapLeaves, _pitcherBody, _pitcherLid, _pitcherLip, _mushroomCap, _mushroomStem;

        private const float TrapUnitHeight = 3f;
        private const float JawWidth = 1.5f;
        private const float JawLength = 1.9f;
        private const float JawCup = 0.5f;

        internal static void BuildCarnivoreMeshes()
        {
            var spine = new List<Vector3>();
            for (var i = 0; i <= 16; i++)
            {
                var t = i / 16f;
                spine.Add(new Vector3(Mathf.Sin(t * Mathf.PI) * 0.25f, TrapUnitHeight * t, Mathf.Sin(t * Mathf.PI * 1.5f) * 0.3f));
            }

            _trapSpine.Clear();
            _trapSpine.AddRange(spine);
            _trapStem = PlantMeshFactory.Tube("Trampa_Tallo", spine, Taper(17, 0.2f, 0.12f), 12);
            // Pod jaws: a pointed mouth seen from the front, a closed bean pod when it bites.
            _trapLobe = PlantMeshFactory.PodJaw("Trampa_Mandibula", JawWidth, JawLength, JawCup);
            _trapTeethMesh = PlantMeshFactory.PodTeeth("Trampa_Dientes", JawWidth, JawLength, JawCup, 22, 0.5f);
            var lip = PlantMeshFactory.PodRim(JawWidth, JawLength, JawCup);
            var lipRadii = new float[lip.Count];
            for (var i = 0; i < lipRadii.Length; i++)
                lipRadii[i] = 0.075f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.08f, 0.92f, i / (float)(lipRadii.Length - 1)));
            _trapLipMesh = PlantMeshFactory.Tube("Trampa_Labio", lip, lipRadii, 8);
            _trapCollar = PlantMeshFactory.Rosette("Trampa_Collar", 77, 7, 0.75f, 0.2f, 0.2f, 15f, -45f);
            _trapStemLeaf = PlantMeshFactory.Save(PlantMeshFactory.Frond(1.0f, 0.22f, 35f, -15f, 0.2f, 25f).ToMesh("Trampa_HojaTallo"));
            _trapLeaves = PlantMeshFactory.Rosette("Trampa_Hojas", 41, 8, 1.5f, 0.3f, 0.2f);

            _pitcherRim.Clear();
            _pitcherBody = PlantMeshFactory.Pitcher("Jarra_Cuerpo", new[]
            {
                new Vector2(0.06f, 0f), new Vector2(0.34f, 0.1f), new Vector2(0.55f, 0.38f), new Vector2(0.58f, 0.7f),
                new Vector2(0.44f, 1.05f), new Vector2(0.28f, 1.35f), new Vector2(0.24f, 1.55f), new Vector2(0.32f, 1.75f),
                new Vector2(0.46f, 1.88f), new Vector2(0.56f, 1.95f),
            }, 0.35f, 0.55f, _pitcherRim, 48);
            _pitcherLid = PlantMeshFactory.Lobe("Jarra_Tapa", 0.95f, 0.85f, 0.32f);
            // Ribbed peristome: the lip swells and pinches every other point.
            var ribs = new float[_pitcherRim.Count];
            for (var i = 0; i < ribs.Length; i++)
                ribs[i] = i % 2 == 0 ? 0.1f : 0.075f;
            _pitcherLip = PlantMeshFactory.Tube("Jarra_Labio", _pitcherRim, ribs, 8);
            var tendril = new List<Vector3>();
            for (var i = 0; i <= 40; i++)
            {
                var t = i / 40f;
                var a = t * Mathf.PI * 5f;
                var r = 0.09f * (1f - t * 0.5f);
                tendril.Add(new Vector3(0.62f + Mathf.Cos(a) * r, 1.25f * t, Mathf.Sin(a) * r));
            }

            _pitcherTendril = PlantMeshFactory.Tube("Jarra_Zarcillo", tendril, Taper(tendril.Count, 0.035f, 0.012f), 6);
            _anemone = PlantMeshFactory.Anemone("Anemona", 91, 34, 1.3f, out _anemoneDrops);
            _lidAnchor = _pitcherRim[0];
            foreach (var point in _pitcherRim)
                if (point.z < _lidAnchor.z)
                    _lidAnchor = point;
        }

        internal static void BuildMushroomMeshes()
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

        internal static void Flytrap(Transform root, Vector3 position, float height)
        {
            var scale = height / (TrapUnitHeight + 0.6f);
            var plant = new GameObject("Atrapamoscas").transform;
            plant.SetParent(root);
            plant.SetPositionAndRotation(position, Quaternion.Euler(0f, FaceCamera(position), 0f));
            plant.localScale = Vector3.one * scale;

            Spawn(plant, "Hojas", _trapLeaves, _trapLeaf, Vector3.zero, Quaternion.identity, 1f, local: true);
            Spawn(plant, "Tallo", _trapStem, _stem, Vector3.zero, Quaternion.identity, 1f, local: true);
            // Two leaves up the stem and a ruff of leaves under the head.
            Spawn(plant, "HojaTallo", _trapStemLeaf, _trapLeaf, _trapSpine[6], Quaternion.Euler(0f, 90f, 0f), 1f, local: true);
            Spawn(plant, "HojaTallo", _trapStemLeaf, _trapLeaf, _trapSpine[9], Quaternion.Euler(0f, -110f, 0f), 0.85f, local: true);
            Spawn(plant, "Collar", _trapCollar, _trapLeaf, _trapSpine[^1] + Vector3.down * 0.35f, Quaternion.identity, 0.8f, local: true);

            // The head sits on the stem tip, tilted a little forward; jaws hinge at the back of the head.
            var head = new GameObject("Cabeza").transform;
            head.SetParent(plant, false);
            head.localPosition = _trapSpine[^1];
            head.localRotation = Quaternion.Euler(12f, 0f, 0f);
            var lower = Jaw(head, "MandibulaInferior", false);
            var upper = Jaw(head, "MandibulaSuperior", true);
            // A short neck bulb fills the gap between the stem tip and the jaws.
            var neck = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            neck.name = "Cuello";
            Object.DestroyImmediate(neck.GetComponent<Collider>());
            neck.transform.SetParent(head, false);
            neck.transform.localPosition = new Vector3(0f, 0.02f, 0.05f);
            neck.transform.localScale = new Vector3(0.34f, 0.42f, 0.34f);
            neck.GetComponent<Renderer>().sharedMaterial = _stem;
            plant.gameObject.AddComponent<CarnivoreTrap>().Configure(upper, lower, head, 38f);
            Alive(plant.gameObject, 2.5f, 0.2f, 0.015f).ConfigureReaction(0.6f, 0.06f, 6f, null, 0);
        }

        internal static Transform Jaw(Transform head, string name, bool upper)
        {
            var jaw = new GameObject(name).transform;
            jaw.SetParent(head, false);
            // Hinge at the back of the head, a little behind the stem so the pod balances on it.
            jaw.localPosition = new Vector3(0f, JawCup + 0.3f, -0.7f);
            jaw.localScale = new Vector3(1f, upper ? -1f : 1f, 1f);
            Spawn(jaw, "Piel", _trapLobe, _trapSkin, Vector3.zero, Quaternion.identity, 1f, local: true);
            Spawn(jaw, "Dientes", _trapTeethMesh, _trapTeeth, Vector3.zero, Quaternion.identity, 1f, local: true);
            Spawn(jaw, "Labio", _trapLipMesh, _trapLip, Vector3.zero, Quaternion.identity, 1f, local: true);
            return jaw;
        }

        internal static void Pitcher(Transform root, Vector3 position, float height, float yaw)
        {
            var plant = Spawn(root, "Jarra", _pitcherBody, _pitcher, position, Quaternion.Euler(0f, yaw, 0f), height / 1.95f);
            Spawn(plant.transform, "Labio", _pitcherLip, _lip, Vector3.zero, Quaternion.identity, 1f, local: true);
            // The lid grows from the back of the rim and leans over the mouth like a hood.
            var lid = Spawn(plant.transform, "Tapa", _pitcherLid, _pitcherLidMat, _lidAnchor + Vector3.up * 0.04f, Quaternion.Euler(-58f, 0f, 0f), 1f, local: true);
            lid.transform.localScale = new Vector3(1f, -1f, 1f);
            Spawn(plant.transform, "Hojas", _trapLeaves, _trapLeaf, Vector3.zero, Quaternion.identity, 0.6f, local: true);
            Spawn(plant.transform, "Zarcillo", _pitcherTendril, _stem, Vector3.zero, Quaternion.identity, 1f, local: true);
            // Bump a pitcher and it wobbles and burps bubbles out of its mouth.
            var mouth = Vector3.zero;
            foreach (var point in _pitcherRim)
                mouth += point;
            mouth /= Mathf.Max(_pitcherRim.Count, 1);
            var bubbles = Particles(plant.transform, "Burbujas", mouth, "#FF9AD0", "#D8B4FF", new Vector2(0.08f, 0.2f), new Vector2(1.2f, 2.6f),
                new Vector2(1.1f, 1.9f), 0.25f, 0f, ParticleSystemShapeType.Cone, 0.25f, 18f, Vector3.one, 0.4f, 60);
            Alive(plant, 2f, 0.18f, 0.03f).ConfigureReaction(1.1f, 0.16f, 9f, bubbles, 14);
        }

        internal static void Mushroom(Transform root, Vector3 position, float height)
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

        internal static void Anemone(Transform root, Vector3 position, float size)
        {
            var yaw = Mathf.Repeat(position.x * 23f + position.z * 11f, 360f);
            var plant = Spawn(root, "Anemona", _anemone, _anemoneStalk, position, Quaternion.Euler(0f, yaw, 0f), size);
            Spawn(plant.transform, "Rocio", _anemoneDrops, _anemoneDew, Vector3.zero, Quaternion.identity, 1f, local: true);
            Spawn(plant.transform, "Hojas", _trapLeaves, _trapLeaf, Vector3.zero, Quaternion.identity, 0.45f, local: true);
            var sparks = Particles(plant.transform, "Destellos", new Vector3(0f, 1.1f, 0f), "#FF9AE0", "#FFFFFF", new Vector2(0.04f, 0.09f), new Vector2(0.6f, 1.6f),
                new Vector2(0.8f, 1.6f), -0.05f, 0f, ParticleSystemShapeType.Sphere, 0.6f, 0f, Vector3.one, 0.5f, 60, up: false, additive: true);
            Alive(plant, 3f, 0.3f, 0.03f).ConfigureReaction(1.1f, 0.18f, 12f, sparks, 18);
        }

        internal static void BuildMushroomVariants()
        {
            var lanternSpine = new List<Vector3>();
            for (var i = 0; i <= 8; i++)
                lanternSpine.Add(new Vector3(Mathf.Sin(i / 8f * Mathf.PI) * 0.06f, i / 8f, 0f));
            _lanternStemMesh = PlantMeshFactory.Tube("Farolillo_Pie", lanternSpine, Taper(9, 0.045f, 0.03f), 8);
            // Profile from the top down so uv.y = 1 at the glowing rim.
            _lanternCapMesh = PlantMeshFactory.Lathe("Farolillo_Sombrero", new[]
            {
                new Vector2(0f, 0.42f), new Vector2(0.1f, 0.41f), new Vector2(0.2f, 0.34f), new Vector2(0.27f, 0.2f),
                new Vector2(0.3f, 0.07f), new Vector2(0.34f, 0f),
            }, 20);

            var parasolSpine = new List<Vector3>();
            for (var i = 0; i <= 12; i++)
            {
                var t = i / 12f;
                parasolSpine.Add(new Vector3(Mathf.Sin(t * Mathf.PI * 1.5f) * 0.18f, 3.2f * t, 0f));
            }

            _parasolStemMesh = PlantMeshFactory.Tube("Parasol_Pie", parasolSpine, Taper(13, 0.17f, 0.12f), 12);
            _parasolSkirt = PlantMeshFactory.Lathe("Parasol_Falda", new[] { new Vector2(0.48f, -0.28f), new Vector2(0.3f, -0.08f), new Vector2(0.15f, 0f) }, 28, 0.25f, 10);
            _parasolCapMesh = PlantMeshFactory.Lathe("Parasol_Sombrero", new[]
            {
                new Vector2(1.9f, 0f), new Vector2(1.8f, 0.12f), new Vector2(1.4f, 0.32f), new Vector2(0.8f, 0.46f),
                new Vector2(0.3f, 0.52f), new Vector2(0f, 0.54f),
            }, 72, 0.07f, 9);

            _puffMesh = PlantMeshFactory.Lathe("Bejin", new[]
            {
                new Vector2(0f, 0f), new Vector2(0.3f, 0.05f), new Vector2(0.45f, 0.25f), new Vector2(0.43f, 0.5f),
                new Vector2(0.26f, 0.68f), new Vector2(0f, 0.73f),
            }, 22);

            var twist = new List<Vector3>();
            for (var i = 0; i <= 24; i++)
            {
                var t = i / 24f;
                var a = t * Mathf.PI * 2.5f;
                twist.Add(new Vector3(Mathf.Cos(a) * 0.2f * t, 2.2f * t, Mathf.Sin(a) * 0.2f * t));
            }

            _twistTop = twist[^1];
            _twistStemMesh = PlantMeshFactory.Tube("Retorcido_Pie", twist, Taper(twist.Count, 0.14f, 0.09f), 10);
            _twistCapMesh = PlantMeshFactory.Lathe("Retorcido_Sombrero", new[]
            {
                new Vector2(0.75f, 0f), new Vector2(0.6f, 0.18f), new Vector2(0.36f, 0.45f), new Vector2(0.16f, 0.75f),
                new Vector2(0.05f, 0.95f), new Vector2(0f, 1f),
            }, 24, 0.1f, 7);
        }

        /// <summary>Bell-capped lanterns of different heights whose rims glow and breathe.</summary>
        internal static void LanternCluster(Transform root, Vector3 centre, int count, int seed)
        {
            var random = new System.Random(seed);
            for (var i = 0; i < count; i++)
            {
                var angle = (float)random.NextDouble() * Mathf.PI * 2f;
                var reach = Mathf.Sqrt((float)random.NextDouble()) * 0.8f;
                var position = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * reach;
                var height = Mathf.Lerp(0.6f, 1.9f, (float)random.NextDouble());
                var lantern = new GameObject("Farolillo");
                lantern.transform.SetParent(root);
                lantern.transform.SetPositionAndRotation(position, Quaternion.Euler(((float)random.NextDouble() - 0.5f) * 14f, (float)random.NextDouble() * 360f, 0f));
                var stem = Spawn(lantern.transform, "Pie", _lanternStemMesh, _lanternStem, Vector3.zero, Quaternion.identity, 1f, local: true);
                stem.transform.localScale = new Vector3(1f, height, 1f);
                var capSize = 0.8f + height * 0.35f;
                Spawn(lantern.transform, "Sombrero", _lanternCapMesh, _lanternCap, new Vector3(0.06f * 0f, height - 0.05f, 0f), Quaternion.Euler(((float)random.NextDouble() - 0.5f) * 20f, 0f, 0f), capSize, local: true);
                var motes = Particles(lantern.transform, "Motas", new Vector3(0f, height, 0f), "#7CF5FF", "#C8B4FF", new Vector2(0.03f, 0.07f), new Vector2(0.3f, 0.9f),
                    new Vector2(1.2f, 2.4f), -0.08f, 0.6f, ParticleSystemShapeType.Sphere, 0.25f, 0f, Vector3.one, 0.5f, 30, up: false, additive: true, glow: 3f);
                Alive(lantern, 4f, 0.35f, 0.04f).ConfigureReaction(0.6f, 0.22f, 14f, motes, 10);
            }
        }

        /// <summary>A tall parasol with a frilly lilac cap, cream spots and a ruffled skirt on the stem.</summary>
        internal static void Parasol(Transform root, Vector3 position, float height)
        {
            var plant = Spawn(root, "Parasol", _parasolStemMesh, _parasolStem, position, Quaternion.Euler(0f, position.x * 37f, 0f), height / 3.75f);
            Spawn(plant.transform, "Falda", _parasolSkirt, _parasolStem, new Vector3(0.1f, 2.6f, 0f), Quaternion.identity, 1f, local: true);
            Spawn(plant.transform, "Sombrero", _parasolCapMesh, _parasolCap, new Vector3(0.1f, 3.15f, 0f), Quaternion.Euler(5f, 0f, -4f), 1f, local: true);
            var spores = Particles(plant.transform, "Esporas", new Vector3(0f, 3.05f, 0f), "#E6CCFF", "#FFF1C9", new Vector2(0.06f, 0.14f), new Vector2(0.3f, 1f),
                new Vector2(3f, 5f), -0.03f, 0f, ParticleSystemShapeType.Circle, 1.6f, 0f, Vector3.one, 0.5f, 120);
            Alive(plant, 1.2f, 0.1f, 0.02f).ConfigureReaction(1.2f, 0.12f, 4f, spores, 30);
        }

        /// <summary>A family of round puffballs that squash hard and puff a cloud when touched.</summary>
        internal static void Puffballs(Transform root, Vector3 centre, int count, int seed)
        {
            var random = new System.Random(seed);
            for (var i = 0; i < count; i++)
            {
                var angle = (float)random.NextDouble() * Mathf.PI * 2f;
                var position = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ((float)random.NextDouble() * 0.9f);
                var size = Mathf.Lerp(0.5f, 1.3f, (float)random.NextDouble());
                var ball = Spawn(root, "Bejin", _puffMesh, _puff, position, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), size);
                var puff = Particles(ball.transform, "Nube", new Vector3(0f, 0.7f, 0f), "#B8FFF0", "#FFFFFF", new Vector2(0.1f, 0.25f), new Vector2(0.6f, 1.8f),
                    new Vector2(1.2f, 2.4f), -0.05f, 0f, ParticleSystemShapeType.Hemisphere, 0.2f, 0f, Vector3.one, 0.6f, 60);
                Alive(ball, 0.5f, 0.2f, 0.05f).ConfigureReaction(0.7f, 0.4f, 6f, puff, 24);
            }
        }

        /// <summary>A mushroom whose stem corkscrews up to a tilted witch-hat cap.</summary>
        internal static void Twisted(Transform root, Vector3 position, float height, float yaw)
        {
            var plant = Spawn(root, "Retorcido", _twistStemMesh, _twistStem, position, Quaternion.Euler(0f, yaw, 0f), height / 3.1f);
            Spawn(plant.transform, "Sombrero", _twistCapMesh, _twistCap, _twistTop - Vector3.up * 0.1f, Quaternion.Euler(18f, 0f, 10f), 1f, local: true);
            Alive(plant, 3f, 0.2f, 0.03f).ConfigureReaction(0.9f, 0.18f, 10f, null, 0);
        }

        internal static float[] Taper(int count, float from, float to)
        {
            var radii = new float[count];
            for (var i = 0; i < count; i++)
                radii[i] = Mathf.Lerp(from, to, i / (float)(count - 1));
            return radii;
        }

        internal static float FaceCamera(Vector3 position)
        {
            var toCamera = _cameraPosition - position;
            return Mathf.Atan2(toCamera.x, toCamera.z) * Mathf.Rad2Deg;
        }

        internal static GameObject Spawn(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Quaternion rotation, float scale, bool local = false)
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

        internal static LivingPlant Alive(GameObject go, float swayDegrees, float swaySpeed, float breath)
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

        internal static Material _particleSoft, _particleAdd;

        // Particle colours are 8-bit, so an HDR glow (bright enough to bloom) comes from the material's base colour instead.
        private static Material GlowParticleMaterial(float glow)
        {
            var path = $"Assets/_Project/Materials/V2/M2_ParticulaBrillo{Mathf.RoundToInt(glow * 10f)}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(_particleAdd);
                AssetDatabase.CreateAsset(material, path);
            }

            material.CopyPropertiesFromMaterial(_particleAdd);
            material.SetColor("_BaseColor", new Color(glow, glow, glow, 1f));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Soft-dot particle system. Rate 0 = burst only (LivingPlant.Kick emits); up = cone/hemisphere pointing up.</summary>
        internal static ParticleSystem Particles(Transform parent, string name, Vector3 localPosition, string colourA, string colourB, Vector2 size,
            Vector2 speed, Vector2 life, float gravity, float rate, ParticleSystemShapeType shape, float radius, float angle, Vector3 box,
            float noise, int max, bool up = true, bool additive = false, float glow = 1f)
        {
            if (_particleSoft == null)
                _particleSoft = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Feel/FeelSoft.mat");
            if (_particleAdd == null)
                _particleAdd = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Feel/FeelAdd.mat");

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

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = additive ? (glow > 1f ? GlowParticleMaterial(glow) : _particleAdd) : _particleSoft;
            return system;
        }

        internal static string HexOf(Material material, string property) => "#" + ColorUtility.ToHtmlStringRGB(material.GetColor(property));

        // ---------- Post-processing ----------

        private const string ProfilePath = "Assets/_Project/Settings/V2/PP_EstiloV2.asset";

        /// <summary>Light bloom so translucent tips glow, a soft aubergine vignette and a touch more saturation.</summary>
        internal static void SetupPostProcess(Camera camera)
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
            // Cheap bloom: quarter resolution, few iterations, no high-quality filter (it was ~8 ms of GPU in the forest).
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(4);
            bloom.highQualityFiltering.Override(false);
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

        internal static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material material, float yaw)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent);
            box.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
        }

        internal static void BoxLocal(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
        }

        internal static GameObject Model(Transform parent, string model, Vector3 position, float height, float yaw, Material material)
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
        internal static GameObject ModelConverted(Transform parent, string model, string prefab, Vector3 position, float height, float yaw)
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
        internal static GameObject Place(Transform parent, string model, Vector3 position, float height, float yaw)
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

        /// <summary>
        /// World bounds of the visible geometry, from the real vertices (skinned meshes baked in their pose). Renderer bounds are
        /// conservative (a skinned mesh's reach the whole rig), which left characters floating up to 12 cm above the ground.
        /// </summary>
        internal static Bounds MeasureBounds(GameObject instance)
        {
            var found = false;
            var bounds = new Bounds(instance.transform.position, Vector3.zero);
            var baked = new Mesh();
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                Mesh mesh = null;
                var matrix = renderer.transform.localToWorldMatrix;
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    skinned.BakeMesh(baked, true);
                    mesh = baked;
                }
                else if (renderer.TryGetComponent<MeshFilter>(out var filter))
                {
                    mesh = filter.sharedMesh;
                }

                // Editor scripts can read mesh data even when the import keeps it non-readable at runtime.
                if (mesh == null)
                {
                    if (!found) { bounds = renderer.bounds; found = true; } else bounds.Encapsulate(renderer.bounds);
                    continue;
                }

                foreach (var vertex in mesh.vertices)
                {
                    var point = matrix.MultiplyPoint3x4(vertex);
                    if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; } else bounds.Encapsulate(point);
                }
            }

            Object.DestroyImmediate(baked);
            return bounds;
        }

        // ---------- Helpers ----------

        internal static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var colour) ? colour : Color.magenta;

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
