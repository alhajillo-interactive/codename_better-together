// V2 editor tool: the gnome-hat fir ("AbetoGorro"), the stylised conifer of the magic forest. It replaces the faceted low-poly
// pines (SM_Pine_01/02) and the stacked-ring candy pine, which read as another game next to the ferns.
// - Same language as the rest of the vegetation: StylizedPlant shader, colour from a deep root to a bright tip, warm edges and a
//   light midrib. Each tier is a drooping skirt whose rim is cut into lobes, and each lobe is laid out like a leaf (uv.y from the
//   trunk to the rim, |uv.x| from the lobe centre to the notch), so the tiers read as clusters of big soft fronds, not facets.
// - Magic and theme: the top curls over like a gnome's hat (nature belongs to the gnomes) and its point glows like a firefly
//   that breathes at night. Tiers sag and their lobes curl up at the tips, the whole crown leans a little: nothing is straight.
// - Three silhouettes (slender, plump, crooked), three colourways (mint, lavender, rare plum), a cheap far version for the fog.
// Visuals only, except the stem capsule SolidStems gives the ones within reach of the clearing.
using System.Collections.Generic;
using UnityEngine;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    internal static partial class AlturasDressing
    {
        private sealed class FirShape
        {
            public Mesh Crown, CrownFar, Tip, Trunk;
            public Vector3 Top;        // Crown top, in crown space (where the hat tip starts).
            public float TrunkHeight;  // The crown sits on the trunk at this height.
            public float Height;       // Total height, tip included, at scale 1.
        }

        private static readonly List<FirShape> _firs = new();
        private static Material[] _firCrown, _firTip;

        private static void PrepareFirs()
        {
            _firs.Clear();
            _firs.Add(FirVariant("Esbelto", 101, 6, 5.2f, 1.7f, 0.25f, 0.95f, 0.9f));
            _firs.Add(FirVariant("Rechoncho", 103, 4, 3.6f, 2.05f, 0.1f, 0.7f, 0.75f));
            _firs.Add(FirVariant("Torcido", 107, 5, 4.6f, 1.6f, 0.75f, 1.25f, 1.0f));

            // Mint is the fir of the south edge (it keeps the old pines' cool note against the warm ferns), lavender mixes into
            // the fern forest, plum is a rare accent.
            _firCrown = new[]
            {
                FirMaterial("AbetoMenta", "#123E5C", "#A8F5DC", "#2F9FA8", "#E8FFF6"),
                FirMaterial("AbetoLavanda", "#2E1F6B", "#E2CCFF", "#8A6AE0", "#F6EEFF"),
                FirMaterial("AbetoCiruela", "#4A1250", "#FFB3E6", "#C8329A", "#FFE6F6"),
            };
            _firTip = new Material[_firCrown.Length];
            for (var i = 0; i < _firCrown.Length; i++)
            {
                // The hat point: same colours, and a firefly glow on the last stretch that breathes slowly.
                var tip = FirMaterial(_firCrown[i].name.Replace("M2P_", string.Empty) + "_Punta", "#000000", "#000000", "#000000", "#000000");
                tip.CopyPropertiesFromMaterial(_firCrown[i]);
                // No dark collar where the hat leaves the crown: its gradient starts halfway to the tip colour.
                tip.SetColor("_RootColor", Color.Lerp(_firCrown[i].GetColor("_RootColor"), _firCrown[i].GetColor("_TipColor"), 0.55f));
                tip.SetColor("_GlowColor", new Color(2.2f, 1.75f, 0.45f));
                tip.SetFloat("_GlowStart", 0.82f);
                tip.SetFloat("_GlowPulse", 0.9f);
                tip.SetFloat("_GlowBreath", 0.55f);
                tip.SetFloat("_GlowRim", 0.6f);
                UnityEditor.EditorUtility.SetDirty(tip);
                _firTip[i] = tip;
            }
        }

        /// <summary>Plants a gnome-hat fir of the given height, colourway by patch so a grove shares its colour.</summary>
        private static void Fir(Transform parent, Vector3 p, float height)
        {
            // Silhouette mostly by patch (a grove shares it), a little mixed.
            var pick = Mathf.Clamp((int)(Noise(p + new Vector3(31f, 0f, 9f), 0.21f) * _firs.Count + (R() - 0.5f) * 0.8f), 0, _firs.Count - 1);
            var shape = _firs[pick];
            var colour = FirColour(p);
            var scale = height / shape.Height;
            var root = S.Spawn(parent, "AbetoGorro", shape.Trunk, Bark(p), p, Quaternion.Euler(R() * 4f - 2f, R() * 360f, R() * 4f - 2f), scale);
            var far = EdgeDistance(new Vector2(p.x, p.z)) > 7f;
            var crown = S.Spawn(root.transform, "Copa", far ? shape.CrownFar : shape.Crown, _firCrown[colour], new Vector3(0f, shape.TrunkHeight, 0f), Quaternion.identity, 1f, local: true);
            S.Spawn(crown.transform, "Gorro", shape.Tip, _firTip[colour], shape.Top, Quaternion.identity, 1f, local: true);
            S.Alive(root, 1.2f, 0.1f, 0.008f).ConfigureReaction(0f, 0f, 0f, null, 0);
        }

        private static int FirColour(Vector3 p)
        {
            var n = Noise(p + new Vector3(-23f, 0f, 41f), 0.09f) + (R() - 0.5f) * 0.1f;
            if (n > 0.78f) return 2;
            return BiomeAt(new Vector2(p.x, p.z)) == Biome.FirGroves && n < 0.62f ? 0 : n < 0.45f ? 0 : 1;
        }

        // ---------------- meshes ----------------

        /// <summary>One silhouette: trunk, crown (near and far detail) and hat tip.</summary>
        private static FirShape FirVariant(string name, int seed, int tiers, float crownHeight, float baseRadius, float lean, float curl, float trunkHeight)
        {
            var random = new System.Random(seed);
            float Rand() => (float)random.NextDouble();

            // The crown's axis leans along +X with a quadratic bend; the hat keeps bending the same way.
            Vector3 Axis(float t) => new(lean * t * t, crownHeight * t, 0f);

            var tierDefs = new List<(float rim, float top, float radius, int lobes, float phase, float wind)>();
            for (var i = 0; i < tiers; i++)
            {
                var s = tiers == 1 ? 0f : i / (tiers - 1f);
                var rim = Mathf.Lerp(0.02f, 0.66f, s) * crownHeight;
                var crestY = rim + crownHeight * 0.34f * (1f - 0.3f * s);
                var radius = baseRadius * Mathf.Lerp(1f, 0.3f, s) * (0.92f + Rand() * 0.16f);
                tierDefs.Add((rim, crestY, radius, 7 + random.Next(4), Rand(), Rand()));
            }

            var near = new MeshBuilder();
            var farBuilder = new MeshBuilder();
            foreach (var tier in tierDefs)
            {
                Tier(near, Axis, crownHeight, tier, 40, 7);
                Tier(farBuilder, Axis, crownHeight, (tier.rim, tier.top, tier.radius, Mathf.Min(tier.lobes, 6), tier.phase, tier.wind), 24, 4);
            }

            // Hat: from the top tier's crest, rising and folding over towards the lean, tapering to a point.
            var crest = tierDefs[^1].top;
            // Sunk into the top tier so the hat grows out of the crown instead of sitting on it.
            var top = Axis((crest - crownHeight * 0.07f) / crownHeight);
            var hatSpine = new List<Vector3>();
            var hatRadii = new List<float>();
            var hatLength = crownHeight * 0.36f;
            for (var k = 0; k <= 16; k++)
            {
                var t = k / 16f;
                var bend = curl * t * t;
                hatSpine.Add(new Vector3(Mathf.Sin(bend) * hatLength * t * 0.9f, hatLength * t * Mathf.Lerp(1f, 0.55f, t * curl * 0.5f), 0f));
                hatRadii.Add(Mathf.Lerp(tierDefs[^1].radius * 0.62f, 0.02f, Mathf.Pow(t, 0.7f)));
            }

            var tip = PlantMeshFactory.TubeBuilder(hatSpine, hatRadii, 12);
            var trunkSpine = new List<Vector3>();
            for (var k = 0; k <= 6; k++)
            {
                var t = k / 6f;
                trunkSpine.Add(new Vector3(Mathf.Sin(t * 1.7f) * 0.05f, (trunkHeight + crownHeight * 0.25f) * t, 0f));
            }

            var trunkRadii = new List<float>();
            for (var k = 0; k < trunkSpine.Count; k++)
                trunkRadii.Add(Mathf.Lerp(0.26f, 0.13f, k / (trunkSpine.Count - 1f)) * (k == 0 ? 1.4f : 1f));

            return new FirShape
            {
                Crown = PlantMeshFactory.Save(near.ToMesh($"Abeto_{name}_Copa")),
                CrownFar = PlantMeshFactory.Save(farBuilder.ToMesh($"Abeto_{name}_CopaLejos")),
                Tip = PlantMeshFactory.Save(tip.ToMesh($"Abeto_{name}_Gorro")),
                Trunk = PlantMeshFactory.Tube($"Abeto_{name}_Tronco", trunkSpine, trunkRadii, 10),
                Top = top,
                TrunkHeight = trunkHeight,
                Height = trunkHeight + top.y + hatSpine[^1].y,
            };
        }

        /// <summary>A drooping skirt around the axis. Rings run from the crest (u 0) to the scalloped rim (u 1); every lobe is
        /// mapped like a leaf so the plant shader draws its midrib, warm edges and bright tip.</summary>
        private static void Tier(MeshBuilder b, System.Func<float, Vector3> axis, float crownHeight,
            (float rim, float top, float radius, int lobes, float phase, float wind) tier, int sides, int rows)
        {
            var ring = sides + 1;
            var start = b.Vertices.Count;
            for (var r = 0; r <= rows; r++)
            {
                var u = r / (float)rows;
                // Bell profile: steep near the crest, flattening, then sagging to the rim.
                var radius = tier.radius * (0.16f + 0.84f * Mathf.Pow(u, 0.85f));
                var y = Mathf.Lerp(tier.top, tier.rim, Mathf.Pow(u, 1.5f));
                var centre = axis(y / crownHeight);
                for (var s = 0; s <= sides; s++)
                {
                    var a = s / (float)sides * Mathf.PI * 2f;
                    var f = a / (Mathf.PI * 2f) * tier.lobes + tier.phase;
                    var across = Mathf.Abs(f - Mathf.Round(f)) * 2f;          // 0 at the lobe centre, 1 at the notch
                    var lobe = 1f - across;                                     // 1 at the lobe centre
                    var lobeShape = lobe * lobe * (3f - 2f * lobe);
                    // Lobes stick out and sag, notches pull in; the lobe tips curl up a little at the very rim.
                    var rr = radius * (1f + u * u * (0.3f * lobeShape - 0.18f));
                    var yy = y - u * u * tier.radius * 0.2f * lobeShape + Mathf.SmoothStep(0f, 1f, (u - 0.82f) / 0.18f) * tier.radius * 0.1f * lobeShape;
                    var position = centre + new Vector3(Mathf.Cos(a) * rr, yy - y, Mathf.Sin(a) * rr);
                    var tint = Color.Lerp(new Color(0.88f, 0.9f, 0.95f), Color.white, lobeShape);
                    tint.a = tier.wind;
                    b.Add(position, new Vector2(across, u), tint);
                }
            }

            for (var r = 0; r < rows; r++)
            for (var s = 0; s < sides; s++)
                b.Quad(start + r * ring + s, start + r * ring + s + 1, start + (r + 1) * ring + s + 1, start + (r + 1) * ring + s);
        }

        private static Material FirMaterial(string name, string root, string tip, string edge, string midrib)
        {
            var material = S.Plant(name, root, tip, edge, 0.3f, midrib, 0.55f, wind: 0.025f, power: 1.3f);
            material.SetFloat("_MidribWidth", 0.09f);
            UnityEditor.EditorUtility.SetDirty(material);
            return material;
        }
    }
}
