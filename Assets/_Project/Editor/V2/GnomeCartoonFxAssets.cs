using System.IO;
using UnityEditor;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// Draws the cartoon effect sprites procedurally (flat fill with an ink outline, like the ligne claire look of the level):
    /// a dust puff, a sweat drop, an alert burst with an exclamation mark and a speed-line strip. Makes one alpha-clipped
    /// unlit material per sprite and wires them, with the comic font, into GnomeCartoonFx on the Gnome prefab. Idempotent.
    /// </summary>
    public static class GnomeCartoonFxAssets
    {
        private const string Folder = "Assets/_Project/Textures/V2/Fx";
        private const string MaterialFolder = "Assets/_Project/Materials/V2";
        private const string GnomePrefabPath = "Assets/_Project/Prefabs/Gnome.prefab";
        private const string FontPath = "Assets/_Project/Fonts/LilitaOne/LilitaOne-Regular SDF.asset";
        private const string FontMaterialPath = "Assets/_Project/Fonts/LilitaOne/LilitaOne-Regular SDF Outline.mat";

        private static readonly Color Ink = new(0.16f, 0.11f, 0.22f, 1f);

        [MenuItem("GnoMore/V2/Efectos cartoon del gnomo")]
        public static void Build()
        {
            EnsureFolder(Folder);
            var puff = Material("M2_FxPolvo", Texture("T2_FxPolvo", 128, 128, Puff), false);
            var drop = Material("M2_FxGota", Texture("T2_FxGota", 64, 64, Drop), false);
            var alert = Material("M2_FxAlerta", Texture("T2_FxAlerta", 128, 128, Alert), true);
            var line = Material("M2_FxEstela", Texture("T2_FxEstela", 64, 16, Line), true);

            var root = PrefabUtility.LoadPrefabContents(GnomePrefabPath);
            try
            {
                if (!root.TryGetComponent<BetterTogether.Player.GnomeCartoonFx>(out var fx))
                    fx = root.AddComponent<BetterTogether.Player.GnomeCartoonFx>();
                Assign(fx, puff, drop, alert, line);
                PrefabUtility.SaveAsPrefabAsset(root, GnomePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[GnomeCartoonFxAssets] Sprites, materials and the Gnome prefab are ready.");
        }

        /// <summary>Wires the effect assets into a GnomeCartoonFx (prefab or a look-dev instance).</summary>
        public static void Assign(BetterTogether.Player.GnomeCartoonFx fx)
        {
            Assign(fx, Load("M2_FxPolvo"), Load("M2_FxGota"), Load("M2_FxAlerta"), Load("M2_FxEstela"));
        }

        private static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{name}.mat");

        private static void Assign(BetterTogether.Player.GnomeCartoonFx fx, Material puff, Material drop, Material alert, Material line)
        {
            var serialized = new SerializedObject(fx);
            serialized.FindProperty("_puffMaterial").objectReferenceValue = puff;
            serialized.FindProperty("_dropMaterial").objectReferenceValue = drop;
            serialized.FindProperty("_alertMaterial").objectReferenceValue = alert;
            serialized.FindProperty("_trailMaterial").objectReferenceValue = line;
            serialized.FindProperty("_font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(FontPath);
            serialized.FindProperty("_fontMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(FontMaterialPath);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------- Sprites ----------------

        private delegate Color Shader2D(Vector2 p); // p in [-0.5, 0.5]²

        // Cloud: five overlapping circles, cream fill, ink rim (inside the shape but outside a slightly smaller copy).
        private static bool InPuff(Vector2 p)
        {
            if (p.magnitude < 0.27f)
                return true;
            for (var i = 0; i < 5; i++)
            {
                var a = (90f + i * 72f) * Mathf.Deg2Rad;
                if ((p - new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.2f).magnitude < 0.2f)
                    return true;
            }

            return false;
        }

        private static Color Puff(Vector2 p) => Outlined(p, InPuff, Color.white, 1.14f);

        private static bool InDrop(Vector2 p)
        {
            var q = p - new Vector2(0f, -0.12f);
            if (q.magnitude < 0.25f)
                return true;
            return p.y > -0.12f && p.y < 0.42f && Mathf.Abs(p.x) < 0.25f * (0.42f - p.y) / 0.54f;
        }

        private static Color Drop(Vector2 p) => Outlined(p, InDrop, new Color(0.72f, 0.9f, 1f), 1.18f);

        private static bool InBurst(Vector2 p)
        {
            var angle = Mathf.Atan2(p.y, p.x);
            return p.magnitude < 0.41f + 0.07f * Mathf.Cos(12f * angle);
        }

        private static Color Alert(Vector2 p)
        {
            var c = Outlined(p, InBurst, new Color(1f, 0.84f, 0.2f), 1.1f);
            if (c.a <= 0f)
                return c;
            var bar = Mathf.Abs(p.x) < 0.055f + 0.02f * (p.y + 0.02f) / 0.3f && p.y > -0.03f && p.y < 0.27f;
            var dot = (p - new Vector2(0f, -0.15f)).magnitude < 0.065f;
            return bar || dot ? Ink : c;
        }

        // Speed-line strip: white core, ink edges, fading towards the tail (u = 0 head, 1 tail).
        private static Color Line(Vector2 p)
        {
            var v = Mathf.Abs(p.y) * 2f;
            var tail = p.x + 0.5f;
            if (v > 0.9f - 0.5f * tail)
                return Color.clear;
            return v > 0.62f - 0.35f * tail ? Ink : Color.white;
        }

        private static Color Outlined(Vector2 p, System.Func<Vector2, bool> inside, Color fill, float rim)
        {
            if (!inside(p))
                return Color.clear;
            return inside(p * rim) ? fill : Ink;
        }

        private static Texture2D Texture(string name, int width, int height, Shader2D shader)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            const int samples = 3; // supersampled edges, then the alpha clip keeps them crisp
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var sum = Color.clear;
                    for (var sy = 0; sy < samples; sy++)
                    {
                        for (var sx = 0; sx < samples; sx++)
                        {
                            var p = new Vector2((x + (sx + 0.5f) / samples) / width - 0.5f, (y + (sy + 0.5f) / samples) / height - 0.5f);
                            sum += shader(p);
                        }
                    }

                    var c = sum / (samples * samples);
                    // Colour from the opaque part only, so the edge doesn't darken towards transparent black.
                    if (c.a > 0.001f)
                        c = new Color(c.r / c.a, c.g / c.a, c.b / c.a, c.a);
                    texture.SetPixel(x, y, c);
                }
            }

            var path = $"{Folder}/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // Alpha-clipped so the sprites have hard comic edges and sort like opaque geometry. Particles use the particle shader
        // (vertex colour tints them); quads and trails use plain unlit.
        private static Material Material(string name, Texture2D texture, bool unlit)
        {
            var path = $"{MaterialFolder}/{name}.mat";
            var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Particles/Unlit");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetFloat("_Cull", 0f);
            material.renderQueue = 2450;
            EditorUtility.SetDirty(material);
            return material;
        }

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
