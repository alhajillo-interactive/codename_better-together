// V2 editor tool: the lighting mood of the heights level. A periwinkle-violet world lit by a low golden sun: lavender fog and
// sky, warm sun, and points of light that are part of the world (lantern mushrooms, anemones, the fire, fireflies) with soft
// light pools on the ground around them. Our shaders take only the main light, so the pools are additive glow discs, not lights.
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    internal static partial class AlturasDressing
    {
        private const string PoolTexturePath = "Assets/_Project/Materials/V2/T_CharcoLuz.png";
        private static Material _poolWarm, _poolCyan, _poolPink;
        private static Material _haloCyan, _haloPink;
        private static readonly System.Collections.Generic.List<Vector3> _lit = new();
        // Plants closer than this (m) to one already lit share its pool and halo.
        private const float ClusterRadius = 1.6f;
        // Largest halo radius (m): the biggest lantern caps made 1.6 m discs.
        private const float MaxHaloRadius = 0.9f;

        private static bool Unlit(Vector3 at)
        {
            foreach (var lit in _lit)
                if ((lit - at).sqrMagnitude < ClusterRadius * ClusterRadius)
                    return false;
            _lit.Add(at);
            return true;
        }

        // Dimmer than the first pass so the magic lights carry the frame; HeightsBlockoutBuilder gives the same values to the
        // match scene's day cycle (SkyLighting), which otherwise rewrites the ambient and the sun every frame.
        internal static readonly Color AmbientColour = new(0.47f, 0.44f, 0.72f);
        internal static readonly Color NightAmbientColour = new(0.1f, 0.08f, 0.2f);
        internal const float SunIntensity = 0.65f;
        internal const float SunYaw = -48f;

        private static void Lighting(Transform dressed)
        {
            // Sky and fog in the violet range; the horizon matches the fog so the far forest melts into it.
            var baseSky = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/V2/M2_Cielo.mat");
            var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/V2/M2_CieloAlturas.mat");
            if (sky == null)
            {
                sky = new Material(baseSky);
                AssetDatabase.CreateAsset(sky, "Assets/_Project/Materials/V2/M2_CieloAlturas.mat");
            }

            sky.CopyPropertiesFromMaterial(baseSky);
            // A deeper dusk than the first pass, so the glowing plants stand out against the sky and the fog.
            sky.SetColor("_ZenithColor", Hex("#363888"));
            sky.SetColor("_HorizonColor", Hex("#A08ACB"));
            sky.SetColor("_CloudColor", Hex("#FFF2F6"));
            sky.SetColor("_CloudShadeColor", Hex("#8676CC"));
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.fogColor = Hex("#9682C4");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = AmbientColour;

            // Low golden sun: long warm light across the clearing, cool everywhere it does not reach.
            var sun = RenderSettings.sun;
            if (sun == null)
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.type == LightType.Directional)
                        sun = light;
            if (sun != null)
            {
                sun.color = Hex("#FFC48A");
                sun.intensity = SunIntensity;
                sun.transform.rotation = Quaternion.Euler(32f, -48f, 0f);
            }

            PreparePools();
            var lights = new GameObject("PuntosDeLuz").transform;
            lights.SetParent(dressed);

            // Pools under the lantern mushrooms and anemones near the play area, and a big warm one at the fire.
            // A cluster gets one pool and one halo (on its first plant), not one per plant: stacked additive light was too bright.
            _lit.Clear();
            foreach (var t in dressed.GetComponentsInChildren<Transform>(true))
            {
                var flat = new Vector2(t.position.x, t.position.z);
                if (EdgeDistance(flat) > 3f)
                    continue;
                if ((t.name == "Farolillo" || t.name == "Miga") && Unlit(t.position))
                {
                    Pool(lights, t.position, 1.8f, _poolCyan);
                    Halo(t, "Sombrero", 2.4f, _haloCyan);
                }
                else if (t.name == "Anemona" && Unlit(t.position))
                {
                    Pool(lights, t.position, 2.2f, _poolPink);
                    Halo(t, "Rocio", 1.6f, _haloPink);
                }
            }

            Pool(lights, Vector3.zero, 4.2f, _poolWarm);
            Pool(lights, new Vector3(2.3f, 0f, 2.3f), 1.4f, _poolWarm);

            // Fireflies: thick at the forest edge and in the dappled shade, a few drifting over the clearing.
            S.Particles(lights, "LuciernagasBorde", new Vector3(0f, 1.2f, 0f), "#FFE45C", "#B8FF7A", new Vector2(0.07f, 0.15f), new Vector2(0.05f, 0.25f),
                new Vector2(4f, 8f), 0f, 26f, ParticleSystemShapeType.Box, 1f, 0f, new Vector3(28f, 2.4f, 24f), 0.7f, 220, up: false, additive: true, glow: 2f);
            S.Particles(lights, "LuciernagasClaro", new Vector3(0f, 1.0f, 0f), "#FFF2A0", "#FFD0F0", new Vector2(0.06f, 0.12f), new Vector2(0.05f, 0.2f),
                new Vector2(4f, 7f), 0f, 6f, ParticleSystemShapeType.Box, 1f, 0f, new Vector3(12f, 1.6f, 10f), 0.6f, 60, up: false, additive: true, glow: 2f);
        }

        // The plant's own bloom: a soft camera-facing disc (GnoMore/GlowHalo) centred on its glowing part, radius = that part's
        // size times spread. A child of the plant, so it goes wherever the plant goes; no collider, no shadow.
        private static void Halo(Transform plant, string glowingPart, float spread, Material material)
        {
            var part = plant.Find(glowingPart);
            var renderer = part != null ? part.GetComponent<Renderer>() : null;
            if (renderer == null)
                return;

            var bounds = renderer.bounds;
            var radius = Mathf.Min(Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z) * spread, MaxHaloRadius);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Halo";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(plant, false);
            quad.transform.position = bounds.center;
            quad.transform.rotation = Quaternion.identity;
            var parentScale = Mathf.Max(0.0001f, plant.lossyScale.x);
            quad.transform.localScale = Vector3.one * (radius / parentScale);
            var haloRenderer = quad.GetComponent<MeshRenderer>();
            haloRenderer.sharedMaterial = material;
            haloRenderer.shadowCastingMode = ShadowCastingMode.Off;
            haloRenderer.receiveShadows = false;
            // The shader moves the vertices around the centre: keep it from being culled when the quad itself is edge-on.
            haloRenderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 2f);
        }

        private static Material HaloMaterial(string name, Color colour)
        {
            var path = $"Assets/_Project/Materials/V2/{name}.mat";
            var shader = Shader.Find("GnoMore/GlowHalo");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetColor("_Color", colour);
            // In front of the glowing part (so its own surface never hides the centre), in three flat neon bands.
            material.SetFloat("_Bands", 3f);
            material.SetFloat("_Falloff", 1.6f);
            material.SetFloat("_InnerRadius", 0.32f);
            material.SetFloat("_InnerBoost", 0.45f);
            material.SetFloat("_Breath", 0.06f);
            // Very slow: one breath every ~20 s.
            material.SetFloat("_Pulse", 0.3f);
            material.SetFloat("_SoftDistance", 0.5f);
            material.SetFloat("_TowardCamera", 1f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Pool(Transform parent, Vector3 at, float radius, Material material)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "CharcoLuz";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent);
            quad.transform.SetPositionAndRotation(new Vector3(at.x, 0.03f, at.z), Quaternion.Euler(90f, 0f, 0f));
            quad.transform.localScale = Vector3.one * radius * 2f;
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static void PreparePools()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f)));
            }

            texture.Apply();
            File.WriteAllBytes(PoolTexturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(PoolTexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(PoolTexturePath);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            var pool = AssetDatabase.LoadAssetAtPath<Texture2D>(PoolTexturePath);
            var additive = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Feel/FeelAdd.mat");
            _poolWarm = Additive("M2_CharcoCalido", additive, new Color(1.1f, 0.6f, 0.22f, 1f), pool);
            _poolCyan = Additive("M2_CharcoCian", additive, new Color(0.3f, 0.95f, 1.05f, 1f), pool);
            _poolPink = Additive("M2_CharcoRosa", additive, new Color(1.05f, 0.42f, 0.9f, 1f), pool);
            // Neon: pure, saturated colours (the shader whitens only the inner disc).
            _haloCyan = HaloMaterial("M2_HaloCian", new Color(0.05f, 1.0f, 1.45f, 1f));
            _haloPink = HaloMaterial("M2_HaloRosa", new Color(1.3f, 0.08f, 1.0f, 1f));
        }
    }
}
