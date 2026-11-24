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
            sky.SetColor("_ZenithColor", Hex("#6A8EE6"));
            sky.SetColor("_HorizonColor", Hex("#EEDCF0"));
            sky.SetColor("_CloudColor", Hex("#FFF2F6"));
            sky.SetColor("_CloudShadeColor", Hex("#A99BE0"));
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.fogColor = Hex("#E6D6F0");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Hex("#9C95D8");

            // Low golden sun: long warm light across the clearing, cool everywhere it does not reach.
            var sun = RenderSettings.sun;
            if (sun == null)
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.type == LightType.Directional)
                        sun = light;
            if (sun != null)
            {
                sun.color = Hex("#FFD49A");
                sun.intensity = 1.3f;
                sun.transform.rotation = Quaternion.Euler(32f, -48f, 0f);
            }

            PreparePools();
            var lights = new GameObject("PuntosDeLuz").transform;
            lights.SetParent(dressed);

            // Pools under the lantern mushrooms and anemones near the play area, and a big warm one at the fire.
            foreach (var t in dressed.GetComponentsInChildren<Transform>(true))
            {
                var flat = new Vector2(t.position.x, t.position.z);
                if (EdgeDistance(flat) > 3f)
                    continue;
                if (t.name == "Farolillo" || t.name == "Miga")
                    Pool(lights, t.position, 1.1f, _poolCyan);
                else if (t.name == "Anemona")
                    Pool(lights, t.position, 1.6f, _poolPink);
            }

            Pool(lights, Vector3.zero, 3.4f, _poolWarm);
            Pool(lights, new Vector3(2.3f, 0f, 2.3f), 1.4f, _poolWarm);

            // Fireflies: thick at the forest edge and in the dappled shade, a few drifting over the clearing.
            S.Particles(lights, "LuciernagasBorde", new Vector3(0f, 1.2f, 0f), "#FFE45C", "#B8FF7A", new Vector2(0.05f, 0.11f), new Vector2(0.05f, 0.25f),
                new Vector2(4f, 8f), 0f, 26f, ParticleSystemShapeType.Box, 1f, 0f, new Vector3(28f, 2.4f, 24f), 0.7f, 220, up: false, additive: true);
            S.Particles(lights, "LuciernagasClaro", new Vector3(0f, 1.0f, 0f), "#FFF2A0", "#FFD0F0", new Vector2(0.04f, 0.08f), new Vector2(0.05f, 0.2f),
                new Vector2(4f, 7f), 0f, 6f, ParticleSystemShapeType.Box, 1f, 0f, new Vector3(12f, 1.6f, 10f), 0.6f, 60, up: false, additive: true);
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
            _poolWarm = Additive("M2_CharcoCalido", additive, new Color(1f, 0.6f, 0.25f, 0.8f), pool);
            _poolCyan = Additive("M2_CharcoCian", additive, new Color(0.3f, 0.85f, 1f, 0.65f), pool);
            _poolPink = Additive("M2_CharcoRosa", additive, new Color(1f, 0.4f, 0.8f, 0.65f), pool);
        }
    }
}
