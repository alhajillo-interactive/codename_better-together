// V2 editor tool: tree variety for the magic forest. Five species instead of one tree fern repeated, each with several trunk and
// crown shapes, so no two neighbours read the same:
// - Tree fern: straight, curved (S), leaning and short-stocky trunks; full, sparse-spiky, weeping and tiered (two crowns) heads.
// - Twin fern: one trunk that forks into two heads.
// - Bottle palm: a swollen, bulbous trunk with a small tight crown.
// - Candy pine: stacked frond rings (a stylised conifer) in lilac and teal.
// - Lollipop tree: a slim trunk with a round, dotted canopy ball.
// Trunks come in three barks (purple, teal, coral). All are visuals only and sway; none has colliders.
using System.Collections.Generic;
using BetterTogether.Environment;
using UnityEditor;
using UnityEngine;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    internal static partial class AlturasDressing
    {
        private sealed class TrunkShape
        {
            public Mesh Mesh;
            public List<Vector3> Spine;
            public float Height;
        }

        private static readonly List<TrunkShape> _trunks = new();
        private static readonly List<Mesh> _crowns = new();
        private static readonly List<Mesh> _crownsLow = new();

        // Deep in the forest the fog hides detail: those trees use the low-poly crowns.
        private static List<Mesh> CrownsFor(Vector3 p) => EdgeDistance(new Vector2(p.x, p.z)) > 7f ? _crownsLow : _crowns;
        private static Mesh _weeping, _sparse, _ring, _ball, _bottle, _bottleCrown;
        private static Material _barkPurple, _barkTeal, _barkCoral, _lollipop, _candyLilac, _candyTeal;

        private static void PrepareTrees()
        {
            _trunks.Clear();
            _crowns.Clear();

            // Trunk shapes: straight, S curve, strong lean and short stocky.
            _trunks.Add(Trunk("Tronco_Recto", 3.5f, t => new Vector3(Mathf.Sin(t * 2.2f) * 0.12f, 0f, 0f), 0.24f, 0.15f));
            _trunks.Add(Trunk("Tronco_S", 3.6f, t => new Vector3(Mathf.Sin(t * Mathf.PI * 2f) * 0.35f, 0f, Mathf.Sin(t * Mathf.PI) * 0.2f), 0.22f, 0.13f));
            _trunks.Add(Trunk("Tronco_Inclinado", 3.4f, t => new Vector3(t * t * 1.1f, 0f, Mathf.Sin(t * 1.4f) * 0.2f), 0.26f, 0.14f));
            _trunks.Add(Trunk("Tronco_Bajo", 2.2f, t => new Vector3(Mathf.Sin(t * 3f) * 0.08f, 0f, 0f), 0.34f, 0.22f));

            // Crowns: full, sparse and spiky (few long fronds pointing up), wide flat.
            _crowns.Add(PlantMeshFactory.Rosette("Copa_Llena", 57, 15, 2.3f, 0.36f, 0.2f, 30f, -55f));
            _crowns.Add(PlantMeshFactory.Rosette("Copa_Rala", 61, 8, 2.6f, 0.3f, 0.15f, 55f, -10f));
            _crowns.Add(PlantMeshFactory.Rosette("Copa_Plana", 67, 13, 2.8f, 0.4f, 0.25f, 12f, -30f));
            // Low-poly crowns for trees deep in the fog: a third of the segments, same silhouette.
            _crownsLow.Clear();
            _crownsLow.Add(PlantMeshFactory.Rosette("CopaLejos_Llena", 57, 13, 2.3f, 0.36f, 0.2f, 30f, -55f, 8));
            _crownsLow.Add(PlantMeshFactory.Rosette("CopaLejos_Rala", 61, 8, 2.6f, 0.3f, 0.15f, 55f, -10f, 8));
            _crownsLow.Add(PlantMeshFactory.Rosette("CopaLejos_Plana", 67, 11, 2.8f, 0.4f, 0.25f, 12f, -30f, 8));
            _weeping = PlantMeshFactory.Rosette("Copa_Llorona", 71, 18, 2.6f, 0.26f, 0.2f, 40f, -85f);
            _sparse = PlantMeshFactory.Rosette("Copa_Pequena", 73, 10, 1.2f, 0.28f, 0.2f, 35f, -40f);
            _ring = PlantMeshFactory.Rosette("Copa_Anillo", 79, 12, 1.6f, 0.3f, 0.2f, 5f, -45f);
            _bottleCrown = PlantMeshFactory.Rosette("Copa_Botella", 83, 11, 1.5f, 0.32f, 0.2f, 60f, -20f);

            // Bottle palm trunk: a lathe that swells low and narrows to a neck.
            _bottle = PlantMeshFactory.Lathe("Tronco_Botella", new[]
            {
                new Vector2(0.3f, 0f), new Vector2(0.55f, 0.4f), new Vector2(0.62f, 0.9f), new Vector2(0.5f, 1.4f),
                new Vector2(0.28f, 1.9f), new Vector2(0.18f, 2.4f), new Vector2(0.16f, 2.9f), new Vector2(0.2f, 3.0f),
            }, 18);

            // Lollipop canopy: a ball (uv.y up the sphere so the gradient runs bottom to top).
            _ball = PlantMeshFactory.Lathe("Copa_Bola", Ball(1f, 12), 20);

            _crownColours = new[]
            {
                S._fernTeal, S._fernSunset, S._fernGold,
                Crown("CopaMagenta", "#5A1468", "#FF7AD9", "#C8329A", "#FFD0F2"),
                Crown("CopaLima", "#1C6E4F", "#D8FF6A", "#58C24A", "#F4FFC0"),
                Crown("CopaCian", "#123E7A", "#7CF5FF", "#2F8FD8", "#E0FCFF"),
                Crown("CopaMelocoton", "#8A2A3A", "#FFC48A", "#FF7A5C", "#FFEBD0"),
                Crown("CopaLavanda", "#3B2A7A", "#E2CCFF", "#8A6AE0", "#F6EEFF"),
            };

            _barkPurple = S._trunk;
            _barkTeal = Bark("CortezaTurquesa", "#1F5F7A", "#5FC7C0", new Color(0.08f, 0.2f, 0.3f, 0.9f));
            _barkCoral = Bark("CortezaCoral", "#8A3A4A", "#FF9A7A", new Color(0.35f, 0.1f, 0.2f, 0.9f));

            _lollipop = Mat("ArbolPiruleta", "#FF6FB0", "#FFE45C", new Color(1f, 1f, 0.95f, 0.85f));
            _candyLilac = Mat("PinoCaramelo", "#6A4FC0", "#D8B4FF", new Color(0f, 0f, 0f, 0f));
            _candyTeal = Mat("PinoMenta", "#1F7A70", "#9BF0D8", new Color(0f, 0f, 0f, 0f));
        }

        // ---------------- species ----------------

        /// <summary>Picks a species by patch noise (neighbours agree) and plants it.</summary>
        private static void ForestTree(Transform parent, Material crown, Vector3 p, float height)
        {
            var n = Noise(p, 0.15f);
            var pick = n + (R() - 0.5f) * 0.18f; // mostly by patch, a little mixed at the borders
            if (pick < 0.2f) TwinFern(parent, crown, p, height);
            else if (pick < 0.32f) BottlePalm(parent, crown, p, height * 0.7f);
            else if (pick < 0.68f) TreeFernVariant(parent, crown, p, height);
            else if (pick < 0.82f) CandyPine(parent, p, height);
            else Lollipop(parent, p, height * 0.75f);
        }

        private static void TreeFernVariant(Transform parent, Material crown, Vector3 p, float height)
        {
            var shape = _trunks[_rng.Next(_trunks.Count)];
            var scale = height / (shape.Height + 0.8f);
            var plant = S.Spawn(parent, "HelechoArboreo", shape.Mesh, Bark(p), p, Quaternion.Euler(R() * 8f - 4f, R() * 360f, R() * 8f - 4f), scale);
            var top = shape.Spine[^1];
            var kind = R();
            if (kind < 0.18f)
            {
                // Weeping: long fronds hanging like a willow.
                S.Spawn(plant.transform, "Copa", _weeping, crown, top, Quaternion.Euler(0f, R() * 360f, 0f), 0.9f + R() * 0.3f, local: true);
            }
            else if (kind < 0.32f)
            {
                // Tiered: a second, smaller crown halfway up the trunk.
                S.Spawn(plant.transform, "Copa", _crowns[0], crown, top, Quaternion.Euler(0f, R() * 360f, 0f), 0.85f, local: true);
                S.Spawn(plant.transform, "CopaMedia", _sparse, crown, shape.Spine[shape.Spine.Count / 2], Quaternion.Euler(0f, R() * 360f, 0f), 1f, local: true);
            }
            else
            {
                var crowns = CrownsFor(p);
                S.Spawn(plant.transform, "Copa", crowns[_rng.Next(crowns.Count)], crown, top, Quaternion.Euler(0f, R() * 360f, 0f), 0.75f + R() * 0.5f, local: true);
            }

            if (R() < 0.3f)
            {
                var k = 2 + _rng.Next(shape.Spine.Count - 4);
                var yaw = R() * 360f;
                var bracket = S.Spawn(plant.transform, "Repisa", S._bracketMesh, S._bracket, shape.Spine[k] + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.16f,
                    Quaternion.Euler(0f, yaw, 0f), 1f, local: true);
                bracket.transform.localScale = new Vector3(0.8f, -0.8f, 0.8f);
            }

            Sway(plant);
            Skirt(parent, crown, p);
        }

        private static void TwinFern(Transform parent, Material crown, Vector3 p, float height)
        {
            var root = new GameObject("HelechoGemelo").transform;
            root.SetParent(parent);
            root.SetPositionAndRotation(p, Quaternion.Euler(0f, R() * 360f, 0f));
            var shape = _trunks[1];
            var scale = height / (shape.Height + 0.8f);
            var bark = Bark(p);
            for (var side = -1; side <= 1; side += 2)
            {
                var stem = S.Spawn(root, "Tronco", shape.Mesh, bark, Vector3.zero, Quaternion.Euler(0f, 0f, side * (14f + R() * 8f)), scale * (side < 0 ? 1f : 0.8f), local: true);
                var crowns = CrownsFor(p);
                S.Spawn(stem.transform, "Copa", crowns[_rng.Next(crowns.Count)], crown, shape.Spine[^1], Quaternion.Euler(0f, R() * 360f, 0f), 0.75f, local: true);
            }

            Sway(root.gameObject);
            Skirt(parent, crown, p);
        }

        private static void BottlePalm(Transform parent, Material crown, Vector3 p, float height)
        {
            var plant = S.Spawn(parent, "PalmaBotella", _bottle, Bark(p), p, Quaternion.Euler(R() * 6f - 3f, R() * 360f, 0f), height / 3.6f);
            S.Spawn(plant.transform, "Copa", _bottleCrown, crown, new Vector3(0f, 3f, 0f), Quaternion.Euler(0f, R() * 360f, 0f), 1f, local: true);
            Sway(plant);
        }

        private static void CandyPine(Transform parent, Vector3 p, float height)
        {
            var material = Noise(p, 0.2f) > 0.5f ? _candyLilac : _candyTeal;
            var root = S.Spawn(parent, "PinoCaramelo", _trunks[0].Mesh, _barkCoral, p, Quaternion.Euler(0f, R() * 360f, 0f), height / 4.3f);
            var tiers = 4 + _rng.Next(2);
            for (var i = 0; i < tiers; i++)
            {
                var t = (i + 1f) / (tiers + 1f);
                var y = Mathf.Lerp(1.2f, 3.7f, t);
                S.Spawn(root.transform, "Piso", _ring, material, new Vector3(0f, y, 0f), Quaternion.Euler(0f, i * 37f, 0f), Mathf.Lerp(1.4f, 0.45f, t), local: true);
            }

            Sway(root);
        }

        private static void Lollipop(Transform parent, Vector3 p, float height)
        {
            var root = S.Spawn(parent, "ArbolPiruleta", _trunks[_rng.Next(2)].Mesh, _barkPurple, p, Quaternion.Euler(R() * 6f - 3f, R() * 360f, 0f), height / 4.6f);
            var ball = S.Spawn(root.transform, "Copa", _ball, _lollipop, new Vector3(0f, 3.5f + 0.9f, 0f), Quaternion.identity, 1f, local: true);
            ball.transform.localScale = new Vector3(1.1f, 0.95f, 1.1f) * (0.8f + R() * 0.4f);
            Sway(root);
        }

        private static Material[] _crownColours;

        /// <summary>Crown colourway by patch noise over eight palettes, so groves differ and the far forest is not one tone.</summary>
        private static Material CrownColour(Vector3 p)
        {
            var n = Mathf.Clamp01(Noise(p + new Vector3(17f, 0f, 3f), 0.11f) * 1.25f - 0.12f + (R() - 0.5f) * 0.12f);
            return _crownColours[Mathf.Min((int)(n * _crownColours.Length), _crownColours.Length - 1)];
        }

        private static Material Crown(string name, string root, string tip, string edge, string midrib)
        {
            var path = $"Assets/_Project/Materials/V2/M2P_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(S._fernTeal);
                AssetDatabase.CreateAsset(material, path);
            }

            material.CopyPropertiesFromMaterial(S._fernTeal);
            material.shaderKeywords = S._fernTeal.shaderKeywords;
            material.SetColor("_RootColor", Hex(root));
            material.SetColor("_TipColor", Hex(tip));
            material.SetColor("_EdgeColor", Hex(edge));
            var rib = Hex(midrib);
            rib.a = 0.8f;
            material.SetColor("_MidribColor", rib);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------------- helpers ----------------

        private static void Sway(GameObject go) => S.Alive(go, 1.5f, 0.12f, 0.01f).ConfigureReaction(0f, 0f, 0f, null, 0);

        private static void Skirt(Transform parent, Material crown, Vector3 p)
        {
            var skirts = R() < 0.75f ? 1 + _rng.Next(2) : 0;
            for (var i = 0; i < skirts; i++)
            {
                var angle = R() * Mathf.PI * 2f;
                var foot = OnGround(p + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (0.6f + R() * 0.6f));
                S.Spawn(parent, "Faldon", FernMesh(foot), crown, foot, Quaternion.Euler(0f, R() * 360f, 0f), 1.2f + R() * 1.1f);
            }
        }

        // Bark by patch, so a grove shares its bark colour.
        private static Material Bark(Vector3 p)
        {
            var n = Noise(p + new Vector3(50f, 0f, 50f), 0.1f);
            return n < 0.5f ? _barkPurple : n < 0.75f ? _barkTeal : _barkCoral;
        }

        private static TrunkShape Trunk(string name, float height, System.Func<float, Vector3> bend, float baseRadius, float topRadius)
        {
            var spine = new List<Vector3>();
            for (var i = 0; i <= 12; i++)
            {
                var t = i / 12f;
                spine.Add(bend(t) + Vector3.up * height * t);
            }

            var radii = new float[spine.Count];
            for (var i = 0; i < radii.Length; i++)
                radii[i] = Mathf.Lerp(baseRadius, topRadius, i / (float)(radii.Length - 1)) * (i == 0 ? 1.35f : 1f);
            return new TrunkShape { Mesh = PlantMeshFactory.Tube(name, spine, radii, 12), Spine = spine, Height = height };
        }

        private static Vector2[] Ball(float radius, int rings)
        {
            var profile = new Vector2[rings + 1];
            for (var i = 0; i <= rings; i++)
            {
                var a = -Mathf.PI / 2f + i / (float)rings * Mathf.PI;
                profile[i] = new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius);
            }

            return profile;
        }

        private static Material Bark(string name, string root, string tip, Color spots)
        {
            var material = Mat(name, root, tip, spots);
            material.SetFloat("_SpotDensity", 7f);
            material.SetFloat("_SpotSize", 0.3f);
            return material;
        }

        private static Material Mat(string name, string root, string tip, Color spots)
        {
            var path = $"Assets/_Project/Materials/V2/M2P_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(S._trunk);
                AssetDatabase.CreateAsset(material, path);
            }

            material.CopyPropertiesFromMaterial(S._trunk);
            material.SetColor("_RootColor", Hex(root));
            material.SetColor("_TipColor", Hex(tip));
            material.SetColor("_EdgeColor", Hex(tip));
            material.SetColor("_SpotColor", spots);
            material.SetFloat("_SpotDensity", 3f);
            material.SetFloat("_SpotSize", 0.22f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }
}
