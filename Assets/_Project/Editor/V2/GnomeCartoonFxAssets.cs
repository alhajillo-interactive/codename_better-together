using System.IO;
using UnityEditor;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// Draws the cartoon effect sprites procedurally (flat fill with an ink outline, like the ligne claire look of the level):
    /// a dust puff, a sweat drop, an impact star, a speed-line strip, a music note, strain marks and a speed streak. Makes one alpha-clipped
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
            var impact = Material("M2_FxImpacto", Texture("T2_FxImpacto", 128, 128, Impact), true);
            foreach (var old in new[] { "Assets/_Project/Materials/V2/M2_FxAlerta.mat", $"{Folder}/T2_FxAlerta.png" })
                AssetDatabase.DeleteAsset(old);
            var line = Material("M2_FxEstela", Texture("T2_FxEstela", 64, 16, Line), true);
            var note = Material("M2_FxNota", Texture("T2_FxNota", 64, 64, Note), false);
            var mark = Material("M2_FxEsfuerzo", Texture("T2_FxEsfuerzo", 64, 64, Mark), false);
            var star = Material("M2_FxEstrellita", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/T2_FxImpacto.png"), false);
            var streak = Material("M2_FxRaya", Texture("T2_FxRaya", 64, 16, Streak), false);

            var root = PrefabUtility.LoadPrefabContents(GnomePrefabPath);
            try
            {
                if (!root.TryGetComponent<BetterTogether.Player.GnomeCartoonFx>(out var fx))
                    fx = root.AddComponent<BetterTogether.Player.GnomeCartoonFx>();
                Assign(fx, puff, drop, impact, line);
                AssignExtras(fx, note, mark, star, streak);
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
            Assign(fx, Load("M2_FxPolvo"), Load("M2_FxGota"), Load("M2_FxImpacto"), Load("M2_FxEstela"));
            AssignExtras(fx, Load("M2_FxNota"), Load("M2_FxEsfuerzo"), Load("M2_FxEstrellita"), Load("M2_FxRaya"));
        }

        private static void AssignExtras(BetterTogether.Player.GnomeCartoonFx fx, Material note, Material mark, Material star, Material streak)
        {
            var serialized = new SerializedObject(fx);
            serialized.FindProperty("_noteMaterial").objectReferenceValue = note;
            serialized.FindProperty("_markMaterial").objectReferenceValue = mark;
            serialized.FindProperty("_starMaterial").objectReferenceValue = star;
            serialized.FindProperty("_streakMaterial").objectReferenceValue = streak;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{name}.mat");

        private static void Assign(BetterTogether.Player.GnomeCartoonFx fx, Material puff, Material drop, Material impact, Material line)
        {
            var serialized = new SerializedObject(fx);
            serialized.FindProperty("_puffMaterial").objectReferenceValue = puff;
            serialized.FindProperty("_dropMaterial").objectReferenceValue = drop;
            serialized.FindProperty("_impactMaterial").objectReferenceValue = impact;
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

        // Impact star: a spiky yellow burst with a white core, ink rim. No symbol: a "!" reads as "you've been spotted".
        private static bool InSpikes(Vector2 p)
        {
            var angle = Mathf.Atan2(p.y, p.x);
            var spike = Mathf.Abs(Mathf.Repeat(angle * 8f / Mathf.PI + 0.5f, 2f) - 1f);
            return p.magnitude < 0.2f + 0.26f * (1f - spike);
        }

        private static Color Impact(Vector2 p)
        {
            var c = Outlined(p, InSpikes, new Color(1f, 0.84f, 0.2f), 1.12f);
            return c.a > 0f && p.magnitude < 0.12f ? Color.white : c;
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

        // Eighth note: tilted oval head, stem and a curved flag.
        private static bool InNote(Vector2 p)
        {
            var head = Quaternion.Euler(0f, 0f, 25f) * (p - new Vector2(-0.1f, -0.24f));
            if (head.x * head.x / (0.17f * 0.17f) + head.y * head.y / (0.12f * 0.12f) < 1f)
                return true;
            if (p.x > 0.02f && p.x < 0.09f && p.y > -0.24f && p.y < 0.38f)
                return true;
            var u = p.x - 0.09f;
            return u > 0f && u < 0.22f && p.y < 0.38f - u * 0.4f && p.y > 0.38f - u * 0.4f - 0.16f + u * 0.3f;
        }

        private static Color Note(Vector2 p) => Rimmed(p, InNote, Color.white, 0.04f);

        // Strain marks: three short thick dashes fanning out from a corner (the "this is heavy" lines).
        private static bool InMark(Vector2 p)
        {
            var corner = new Vector2(-0.32f, -0.32f);
            for (var i = 0; i < 3; i++)
            {
                var angle = (20f + i * 25f) * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                if (Segment(p, corner + direction * 0.35f, corner + direction * 0.78f) < 0.05f)
                    return true;
            }

            return false;
        }

        private static Color Mark(Vector2 p) => Rimmed(p, InMark, Color.white, 0.035f);

        // Speed streak: a horizontal capsule, stretched along the velocity by the particle renderer.
        private static Color Streak(Vector2 p) => Rimmed(new Vector2(p.x, p.y * 0.25f), q => Segment(q, new Vector2(-0.38f, 0f), new Vector2(0.38f, 0f)) < 0.1f, Color.white, 0.03f);

        private static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        // Ink rim of a constant width all round (for thin or off-centre shapes the scaled-copy rim is lopsided).
        private static Color Rimmed(Vector2 p, System.Func<Vector2, bool> inside, Color fill, float width)
        {
            if (!inside(p))
                return Color.clear;
            for (var i = 0; i < 8; i++)
            {
                var a = i * Mathf.PI / 4f;
                if (!inside(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * width))
                    return Ink;
            }

            return fill;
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
