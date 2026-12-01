// V2 editor tool: the natural randomness pass of the dressed heights level.
// - Material variants: every plant and pine material gets a few siblings with small hue, saturation and value shifts; each
//   instance takes one, so a patch shares a species but no two plants are the exact same colour.
// - Shape variants: each plant gets its own girth (x/z) and, where its pivot is at its foot, its own height.
// - Ground: a visual terrain mesh replaces the flat plane: the play area stays at y = 0 (the measured routes and the
//   invisible collider plane are untouched), the forest floor rolls into mounds and hills, and a painted colour map gives
//   it moss, lime and teal patches, dry soil at the forest foot and leaf litter under the trees.
// - Floor details: pebbles, fallen leaves, twigs and tiny mushrooms scattered on bare ground and paths.
using System.Collections.Generic;
using System.IO;
using BetterTogether.Environment;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    internal static partial class AlturasDressing
    {
        private const string VariantFolder = "Assets/_Project/Materials/V2/Variantes";
        private const string GroundTexturePath = "Assets/_Project/Materials/V2/T_SueloAlturas.png";
        private const int VariantsPerMaterial = 5;
        private const float TerrainSize = 80f;
        private const int TerrainCells = 96;

        private static readonly Dictionary<Material, Material[]> _variants = new();
        private static readonly string[] ColourProperties = { "_RootColor", "_TipColor", "_EdgeColor", "_InnerColor", "_BaseColor", "_ShadowColor", "_PatchColor" };

        // ---------------- terrain height (visual) ----------------

        /// <summary>Visual ground height: 0 in the play area and its grass foot, mounds and hills further into the forest.</summary>
        private static float GroundHeight(Vector2 p)
        {
            var edge = EdgeDistance(p);
            var rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.5f, 9f, edge));
            var hills = Mathf.PerlinNoise(p.x * 0.07f + 3f, p.y * 0.07f + 11f) * 2.6f + Mathf.PerlinNoise(p.x * 0.23f, p.y * 0.23f) * 0.6f;
            var far = Mathf.Max(0f, edge - 14f) * 0.12f;
            return rise * (hills + far) * BurrowLayout.Flatten(p);
        }

        private static Vector3 OnGround(Vector3 p) => new(p.x, GroundHeight(new Vector2(p.x, p.z)), p.z);

        // ---------------- ground mesh and colour map ----------------

        private static void Terrain(Transform parent)
        {
            var b = new MeshBuilder();
            var half = TerrainSize / 2f;
            var step = TerrainSize / TerrainCells;
            for (var z = 0; z <= TerrainCells; z++)
            for (var x = 0; x <= TerrainCells; x++)
            {
                var w = new Vector2(-half + x * step, -half + z * step);
                // Tiny bumps everywhere outside the measured play floor, so bare ground never reads as a sheet.
                var micro = EdgeDistance(w) > 0.5f ? (Mathf.PerlinNoise(w.x * 0.9f, w.y * 0.9f) - 0.5f) * 0.12f * BurrowLayout.Flatten(w) : 0f;
                b.Add(new Vector3(w.x, GroundHeight(w) + micro, w.y), new Vector2(x / (float)TerrainCells, z / (float)TerrainCells), Color.white);
            }

            var row = TerrainCells + 1;
            for (var z = 0; z < TerrainCells; z++)
            for (var x = 0; x < TerrainCells; x++)
                b.Quad(z * row + x, (z + 1) * row + x, (z + 1) * row + x + 1, z * row + x + 1);

            var mesh = b.ToMesh("SueloAlturas");
            if (mesh.normals[row * (TerrainCells / 2) + TerrainCells / 2].y < 0f)
            {
                var triangles = mesh.triangles;
                for (var i = 0; i < triangles.Length; i += 3)
                    (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
                mesh.triangles = triangles;
                mesh.RecalculateNormals();
            }

            mesh = PlantMeshFactory.Save(mesh);
            var material = GroundMaterial();
            var go = new GameObject("Terreno");
            go.transform.SetParent(parent);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;

            // The flat plane keeps its collider for the routes; only its picture goes.
            var plane = Find("Suelo");
            if (plane != null && plane.TryGetComponent<MeshRenderer>(out var flat))
                flat.enabled = false;
        }

        private static Material GroundMaterial()
        {
            const int size = 512;
            var texture = new Texture2D(size, size, TextureFormat.RGB24, true);
            var half = TerrainSize / 2f;
            var meadow = Hex("#6FDA6A");
            var lime = Hex("#A8F25E");
            var teal = Hex("#3CC49C");
            var moss = Hex("#E2EC5E");
            var soil = Hex("#D9A27E");
            var litterA = Hex("#C77AA8");
            var litterB = Hex("#E8A25C");
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var w = new Vector2(-half + (x + 0.5f) / size * TerrainSize, -half + (y + 0.5f) / size * TerrainSize);
                var edge = EdgeDistance(w);
                var n1 = Mathf.PerlinNoise(w.x * 0.18f + 5f, w.y * 0.18f + 9f);
                var n2 = Mathf.PerlinNoise(w.x * 0.55f + 21f, w.y * 0.55f + 2f);
                var c = Color.Lerp(meadow, n1 > 0.5f ? lime : teal, Mathf.Abs(n1 - 0.5f) * 1.6f);
                c = Color.Lerp(c, moss, Mathf.SmoothStep(0.62f, 0.75f, n2) * 0.6f);
                // Dry soil shows through at the forest foot, where grass thins.
                var foot = Mathf.Clamp01(1f - Mathf.Abs(edge - 1.5f) / 2.5f);
                c = Color.Lerp(c, soil, foot * Mathf.SmoothStep(0.45f, 0.65f, n2) * 0.7f);
                // Under the trees: leaf litter in the canopy colours.
                var under = Mathf.SmoothStep(1f, 5f, edge);
                var litter = Color.Lerp(litterA, litterB, Mathf.PerlinNoise(w.x * 0.9f, w.y * 0.9f));
                c = Color.Lerp(c, Color.Lerp(teal, litter, 0.5f), under * 0.55f);
                // Fine grain so close-up ground has texture.
                c *= 0.94f + Mathf.PerlinNoise(w.x * 4f, w.y * 4f) * 0.12f;
                pixels[y * size + x] = c;
            }

            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(GroundTexturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(GroundTexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(GroundTexturePath);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();

            var path = "Assets/_Project/Materials/V2/M2_SueloAlturas.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(S._grass);
                AssetDatabase.CreateAsset(material, path);
            }

            material.CopyPropertiesFromMaterial(S._grass);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(GroundTexturePath));
            material.SetColor("_BaseColor", new Color(1.12f, 1.12f, 1.1f));
            material.SetColor("_ShadowColor", Hex("#5A86A8"));
            material.SetFloat("_PatchStrength", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------------- floor details ----------------

        private static void FloorDetails(Transform parent)
        {
            var details = new GameObject("DetallesSuelo").transform;
            details.SetParent(parent);
            _rng = new System.Random(91);
            var leaf = PlantMeshFactory.Save(PlantMeshFactory.Frond(0.22f, 0.07f, 4f, -4f, 0.2f, 0f, 6).ToMesh("HojaCaida"));
            var leafMaterials = new[] { S._fernSunset, S._fernGold, S._trapLeaf, S._lilac };

            for (var i = 0; i < 1500; i++)
            {
                var flat = new Vector2((R() * 2f - 1f) * 18f, (R() * 2f - 1f) * 16f);
                var edge = EdgeDistance(flat);
                if (edge > 7f || InsideKeepClearCore(flat))
                    continue;

                var onPath = PathDistance(flat) < 0.7f || flat.magnitude < 3.3f;
                var p = OnGround(new Vector3(flat.x, 0f, flat.y));
                var pick = R();
                if (onPath)
                {
                    // Paths: pebbles and a few fallen leaves blown in.
                    if (pick < 0.55f)
                        Pebble(details, p, 0.05f + R() * 0.07f);
                    else if (pick < 0.75f)
                        Leaf(details, leaf, leafMaterials, p);
                }
                else if (edge > -1.5f)
                {
                    // Forest foot and floor: leaves, twigs, tiny mushrooms, a pebble now and then.
                    if (pick < 0.5f)
                        Leaf(details, leaf, leafMaterials, p);
                    else if (pick < 0.65f)
                        Twig(details, p);
                    else if (pick < 0.78f)
                        TinyMushrooms(details, p);
                    else if (pick < 0.85f)
                        Pebble(details, p, 0.08f + R() * 0.12f);
                }
                else if (pick < 0.06f)
                {
                    Pebble(details, p, 0.05f + R() * 0.06f);
                }
            }
        }

        // Details may lie anywhere except right on gameplay props.
        private static bool InsideKeepClearCore(Vector2 p)
        {
            foreach (var spot in KeepClear)
                if (Vector2.Distance(p, new Vector2(spot.x, spot.y)) < spot.z * 0.6f)
                    return true;
            return false;
        }

        private static void Pebble(Transform parent, Vector3 p, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Guijarro";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(p + Vector3.up * size * 0.2f, Quaternion.Euler(R() * 30f, R() * 360f, R() * 30f));
            go.transform.localScale = new Vector3(size * (1f + R() * 0.6f), size * (0.45f + R() * 0.3f), size);
            go.GetComponent<Renderer>().sharedMaterial = Variant(R() < 0.5f ? S._vanilla : S._coral);
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void Leaf(Transform parent, Mesh leaf, Material[] materials, Vector3 p)
        {
            var go = S.Spawn(parent, "HojaCaida", leaf, Variant(materials[_rng.Next(materials.Length)]), p + Vector3.up * 0.015f,
                Quaternion.Euler(R() * 10f - 5f, R() * 360f, R() * 10f - 5f), 0.7f + R() * 0.9f);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void Twig(Transform parent, Vector3 p)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Ramita";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(p + Vector3.up * 0.02f, Quaternion.Euler(90f + R() * 8f, R() * 360f, 0f));
            go.transform.localScale = new Vector3(0.025f, 0.15f + R() * 0.2f, 0.025f);
            go.GetComponent<Renderer>().sharedMaterial = Variant(S._lilac);
        }

        private static void TinyMushrooms(Transform parent, Vector3 p)
        {
            var count = 1 + _rng.Next(4);
            for (var i = 0; i < count; i++)
            {
                var q = p + new Vector3(R() - 0.5f, 0f, R() - 0.5f) * 0.25f;
                var height = 0.06f + R() * 0.12f;
                var plant = S.Spawn(parent, "Setita", S._mushroomStem, Variant(S._capStem), q, Quaternion.Euler(R() * 16f - 8f, R() * 360f, 0f), height / 2.9f);
                S.Spawn(plant.transform, "Sombrero", S._mushroomCap, Variant(R() < 0.6f ? S._capPink : S._lanternCap), new Vector3(0f, 2.02f, 0f), Quaternion.identity, 1f, local: true);
            }
        }

        // ---------------- variation pass ----------------

        /// <summary>Gives every plant under the given roots its own colour variant and girth/height.</summary>
        private static void Vary(params Transform[] roots)
        {
            _rng = new System.Random(123);
            foreach (var root in roots)
            {
                if (root == null)
                    continue;

                for (var c = 0; c < root.childCount; c++)
                {
                    var plant = root.GetChild(c);
                    // One variant index per plant, so its trunk, crown and skirt stay consistent.
                    var index = _rng.Next(VariantsPerMaterial);
                    foreach (var renderer in plant.GetComponentsInChildren<Renderer>(true))
                    {
                        if (renderer is ParticleSystemRenderer)
                            continue;
                        var materials = renderer.sharedMaterials;
                        for (var m = 0; m < materials.Length; m++)
                            materials[m] = Variant(materials[m], index);
                        renderer.sharedMaterials = materials;
                    }

                    var girth = 0.8f + R() * 0.45f;
                    var tall = plant.GetComponent<LivingPlant>() != null ? 0.85f + R() * 0.35f : 1f;
                    var s = plant.localScale;
                    plant.localScale = new Vector3(s.x * girth, s.y * tall, s.z * girth);
                }
            }
        }

        private static Material Variant(Material source) => Variant(source, _rng.Next(VariantsPerMaterial));

        private static Material Variant(Material source, int index)
        {
            if (source == null || !source.HasProperty("_BaseColor") && !source.HasProperty("_RootColor"))
                return source;
            if (source.name.StartsWith("V_"))
                return source;

            if (!_variants.TryGetValue(source, out var list))
            {
                S.EnsureFolder(VariantFolder);
                list = new Material[VariantsPerMaterial];
                var random = new System.Random(source.name.GetHashCode());
                for (var i = 0; i < VariantsPerMaterial; i++)
                {
                    var path = $"{VariantFolder}/V_{source.name}_{i}.mat";
                    var variant = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (variant == null)
                    {
                        variant = new Material(source);
                        AssetDatabase.CreateAsset(variant, path);
                    }

                    variant.CopyPropertiesFromMaterial(source);
                    variant.shaderKeywords = source.shaderKeywords;
                    // Variant 0 is the original look; the others drift in hue (±0.035), saturation (±18%) and value (±14%).
                    var dh = i == 0 ? 0f : ((float)random.NextDouble() - 0.5f) * 0.07f;
                    var ds = i == 0 ? 1f : 0.82f + (float)random.NextDouble() * 0.36f;
                    var dv = i == 0 ? 1f : 0.86f + (float)random.NextDouble() * 0.28f;
                    foreach (var property in ColourProperties)
                    {
                        if (!variant.HasProperty(property))
                            continue;
                        var colour = variant.GetColor(property);
                        Color.RGBToHSV(colour, out var h, out var sat, out var v);
                        var shifted = Color.HSVToRGB(Mathf.Repeat(h + dh, 1f), Mathf.Clamp01(sat * ds), v * dv, true);
                        shifted.a = colour.a;
                        variant.SetColor(property, shifted);
                    }

                    EditorUtility.SetDirty(variant);
                    list[i] = variant;
                }

                _variants[source] = list;
            }

            return list[Mathf.Clamp(index, 0, list.Length - 1)];
        }
    }
}
