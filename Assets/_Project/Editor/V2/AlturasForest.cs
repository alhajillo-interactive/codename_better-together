// V2 editor tool: natural distribution for the dressed heights level. Replaces grid rings with how a forest actually grows:
// - Poisson-disc sampling (no rows, no clumping by accident), one pass per layer: understory, shrubs, canopy, distant forest.
// - A ragged forest edge: the distance to the clearing is bent by noise, so the wall of trees advances and recedes.
// - Biomes by direction (fern forest north, mushroom grove west, carnivore swamp east, fir groves south) blended by noise,
//   and species chosen by a low-frequency noise so neighbours share a species: plants come in patches, not in a mix.
// - A gradient across the edge (ecotone): low ferns and flowers in front, shrubs and small trees, then tall canopy behind.
// - Odd-numbered groups anchored to props in the clearing, worn dirt paths along the routes, and grass that is short where people
//   walk and tall at the forest foot. Visuals only: no colliders, so the measured routes are untouched.
using System.Collections.Generic;
using BetterTogether.Environment;
using UnityEngine;
using UnityEngine.Rendering;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    internal static partial class AlturasDressing
    {
        private enum Biome { FernForest, MushroomGrove, CarnivoreSwamp, FirGroves }

        // Gameplay spots that decoration must leave clear (x, z, radius).
        private static readonly Vector3[] KeepClear =
        {
            new(0f, 0f, 3.6f), new(0f, 5f, 3.4f), new(-1f, 1.75f, 1.6f), new(-7.5f, 3.5f, 1.6f), new(-11f, -9f, 2.2f),
            new(9f, 7f, 1.7f), new(-9f, 7f, 1.4f), new(-6.6f, 7.6f, 1.0f), new(10f, 2f, 1.0f), new(8f, 1f, 1.2f),
            new(9f, -3f, 1.2f), new(7f, -6f, 1.2f), new(-3f, -6f, 1.3f), new(2f, -6.5f, 1.1f), new(-6f, -3f, 1.2f),
            new(4.5f, -4.5f, 1.8f), new(-1.3f, -1.2f, 2.4f), new(-4.4f, 6.4f, 1.6f), new(1.6f, 7.4f, 1.4f),
            // The gnomes' mushroom house and its garden (AlturasBurrow).
            new(BurrowLayout.Centre.x, BurrowLayout.Centre.z, BurrowLayout.FlatRadius),
        };

        // Worn paths, as the players will walk them: entrance -> fire -> carnivores, fire -> tent, fire -> caravan back.
        private static readonly Vector2[][] Paths =
        {
            new[] { new Vector2(-11f, -9f), new Vector2(-7.5f, -6.6f), new Vector2(-4.2f, -4.1f), new Vector2(-1.6f, -2.2f) },
            new[] { new Vector2(2.4f, -1.2f), new Vector2(4.6f, -1.6f), new Vector2(6.8f, -0.8f), new Vector2(8.4f, 0.2f) },
            new[] { new Vector2(-2.6f, 1.2f), new Vector2(-4.6f, 2.4f), new Vector2(-6.4f, 3.2f) },
            new[] { new Vector2(2.6f, 2.6f), new Vector2(3.6f, 4.6f), new Vector2(3.0f, 6.9f), new Vector2(1.6f, 7.6f) },
        };

        private static readonly List<Vector3> _placed = new();
        private static System.Random _rng;

        private static float R() => (float)_rng.NextDouble();

        // ---------------- ground: paths and grass ----------------

        private static void NaturalGround(Transform parent)
        {
            var ground = new GameObject("Suelo").transform;
            ground.SetParent(parent);
            _rng = new System.Random(7);

            // Dirt paths: overlapping soft discs of varying width along each route, so the edge is irregular.
            foreach (var path in Paths)
            {
                for (var i = 0; i < path.Length - 1; i++)
                {
                    var a = path[i];
                    var b = path[i + 1];
                    var steps = Mathf.CeilToInt(Vector2.Distance(a, b) / 0.45f);
                    for (var s = 0; s <= steps; s++)
                    {
                        var p = Vector2.Lerp(a, b, s / (float)steps) + new Vector2(R() - 0.5f, R() - 0.5f) * 0.25f;
                        var radius = 0.45f + Mathf.PerlinNoise(p.x * 0.7f, p.y * 0.7f) * 0.35f;
                        var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        disc.name = "Sendero";
                        Object.DestroyImmediate(disc.GetComponent<Collider>());
                        disc.transform.SetParent(ground);
                        disc.transform.position = new Vector3(p.x, 0.004f + R() * 0.002f, p.y);
                        disc.transform.localScale = new Vector3(radius * 2f, 0.002f, radius * 2f * (0.8f + R() * 0.4f));
                        disc.transform.rotation = Quaternion.Euler(0f, R() * 360f, 0f);
                        disc.GetComponent<Renderer>().sharedMaterial = S._soil;
                        disc.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }

            // Grass: short in the trodden middle, tall and dense at the forest foot, none on paths and gameplay floors.
            bool Clear(Vector2 p)
            {
                if (PathDistance(p) < 0.5f || p.magnitude < 3.3f || BurrowLayout.Distance(p) < BurrowLayout.OuterRadius + 0.1f)
                    return false;
                if (Mathf.Abs(p.x) < 3.4f && p.y > 3.6f && p.y < 6.4f)
                    return false;
                return new Vector2(p.x + 7.5f, p.y - 3.5f).magnitude > 1.4f;
            }

            bool Meadow(Vector2 p) => Clear(p) && EdgeDistance(p) < -3.5f && PathDistance(p) > 0.9f;
            bool Foot(Vector2 p) => Clear(p) && EdgeDistance(p) >= -3.5f && EdgeDistance(p) < 2.5f;
            bool Worn(Vector2 p) => Clear(p) && EdgeDistance(p) < -3.5f && PathDistance(p) <= 0.9f;

            var grass = new GameObject("CespedVivo").transform;
            grass.SetParent(parent);
            void Field(string name, int seed, int count, Vector2 height, System.Func<Vector2, bool> keep)
            {
                // One field per 7.5 x 6.5 m chunk: local meshes the camera can cull, instead of a few covering the whole map.
                const int columns = 4;
                const int rows = 4;
                for (var cx = 0; cx < columns; cx++)
                for (var cz = 0; cz < rows; cz++)
                {
                    var rect = new Rect(-15f + cx * 7.5f, -13f + cz * 6.5f, 7.5f, 6.5f);
                    foreach (var mesh in PlantMeshFactory.GrassField($"{name}_{cx}{cz}", seed + cx * 7 + cz * 13, rect, count / (columns * rows), height, keep))
                        S.Spawn(grass, mesh.name, mesh, S._grassBlades, Vector3.zero, Quaternion.identity, 1f).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            Field("CespedPrado", 9, 14000, new Vector2(0.14f, 0.36f), Meadow);
            Field("CespedPie", 13, 18000, new Vector2(0.3f, 0.66f), Foot);
            Field("CespedPisado", 17, 3000, new Vector2(0.06f, 0.14f), Worn);
        }

        // ---------------- forest ----------------

        private static void Forest(Transform parent)
        {
            var forest = new GameObject("Bosque").transform;
            forest.SetParent(parent);
            _rng = new System.Random(31);
            _placed.Clear();

            // Hero landmarks first: one ancient tree fern and one huge parasol that frame the clearing from the north-west and east,
            S.TreeFern(forest, _trunkMesh, S._treeFernSpine[^1], _crown, S._fernSunset, OnGround(new Vector3(-15.5f, 0f, 12.5f)), 11f);
            Mark(new Vector3(-15.5f, 0f, 12.5f), 3f);
            S.Parasol(forest, OnGround(new Vector3(16.5f, 0f, 9.5f)), 7.5f);
            Mark(new Vector3(16.5f, 0f, 9.5f), 3f);
            // ...and an old gnome-hat fir that announces the south groves behind the entrance.
            Fir(forest, OnGround(new Vector3(4.5f, 0f, -15.5f)), 13f);
            Mark(new Vector3(4.5f, 0f, -15.5f), 3f);

            // Canopy first so the smaller layers fill around the trunks, as they would.
            Layer(forest, 3.1f, 3.2f, 12f, Canopy, 0.34f);
            Layer(forest, 1.1f, 0.0f, 10f, Shrub, 0f);
            Layer(forest, 0.72f, -1.8f, 3.2f, Understory, 0f);
            Layer(forest, 4.8f, 12f, 30f, Distant, 0.3f);
            ForestFloor(forest);

            // Mesas far away, uneven, behind the forest.
            S.Model(forest, "NewAssets/SM_Rock_Flat", new Vector3(-52f, 0f, 64f), 22f, 10f, S._coral);
            S.Model(forest, "NewAssets/SM_Rock_01", new Vector3(14f, 0f, 92f), 30f, 60f, S._coral);
            S.Model(forest, "NewAssets/SM_Rock_Flat", new Vector3(66f, 0f, 48f), 15f, 200f, S._vanilla);
            S.Model(forest, "NewAssets/SM_Rock_03", new Vector3(-80f, 0f, -12f), 34f, 30f, S._coral);
            S.Model(forest, "NewAssets/SM_Rock_01", new Vector3(48f, 0f, -70f), 20f, 140f, S._vanilla);
        }

        // Poisson-disc dart throwing over the band [minEdge, maxEdge] of signed distance outside the clearing.
        private static void Layer(Transform parent, float spacing, float minEdge, float maxEdge, System.Action<Transform, Vector3, Biome, float> plant, float glades)
        {
            const int attempts = 16000;
            var extent = new Vector2(Width / 2f + maxEdge + 2f, Depth / 2f + maxEdge + 2f);
            for (var i = 0; i < attempts; i++)
            {
                var p = new Vector3((R() * 2f - 1f) * extent.x, 0f, (R() * 2f - 1f) * extent.y);
                var flat = new Vector2(p.x, p.z);
                var edge = EdgeDistance(flat);
                if (edge < minEdge || edge > maxEdge || Blocked(flat) || Crowded(p, spacing))
                    continue;
                // Glades: a low-frequency noise leaves holes in the canopy, so the forest has clumps and openings.
                if (glades > 0f && Noise(p, 0.12f) < glades)
                    continue;

                // Depth through the band (0 front, 1 back) drives size: plants grow taller away from the light gap.
                var depth = Mathf.InverseLerp(minEdge, maxEdge, edge);
                plant(parent, OnGround(p), BiomeAt(flat), depth);
                Mark(p, spacing);
            }
        }

        private static void Canopy(Transform parent, Vector3 p, Biome biome, float depth)
        {
            var height = Mathf.Lerp(3.8f, 9.5f, depth * depth) * (0.65f + R() * 0.7f);
            switch (biome)
            {
                case Biome.FernForest:
                    var n = Noise(p, 0.17f);
                    if (n < 0.22f)
                        return; // extra glades: the north forest breathes
                    if (n > 0.72f)
                        LightParasol(parent, p, height * 0.7f);
                    else if (n > 0.66f && depth > 0.4f)
                        Fir(parent, p, height * 1.15f); // a few firs where the fern forest meets the south groves
                    else
                        ForestTree(parent, CrownColour(p), p, height);
                    break;
                case Biome.MushroomGrove:
                    if (Noise(p, 0.2f) > 0.45f)
                        LightParasol(parent, p, height * 0.75f);
                    else
                        ForestTree(parent, S._fernSunset, p, height);
                    break;
                case Biome.CarnivoreSwamp:
                    if (Noise(p, 0.25f) > 0.55f)
                        LightParasol(parent, p, height * 0.65f);
                    else
                        ForestTree(parent, S._fernGold, p, height * 0.9f);
                    break;
                default:
                    // Fir groves: clumps of three to five with meadows between them, the tallest in the middle of each clump.
                    var grove = Noise(p, 0.16f);
                    if (grove < 0.36f)
                        return;
                    if (grove < 0.48f || R() < 0.22f)
                        LightFern(parent, p, 2.2f + R(), S._fernTeal); // meadows between groves, and gaps inside them
                    else
                        Fir(parent, p, height * Mathf.Lerp(0.85f, 1.3f, Mathf.InverseLerp(0.48f, 0.8f, grove)));
                    break;
            }
        }

        private static void Shrub(Transform parent, Vector3 p, Biome biome, float depth)
        {
            var size = Mathf.Lerp(1.6f, 3.6f, depth) * (0.75f + R() * 0.6f);
            switch (biome)
            {
                case Biome.FernForest:
                    if (Noise(p, 0.3f) > 0.7f)
                        LightLanterns(parent, p, 2 + _rng.Next(3));
                    else
                        LightFern(parent, p, size * 1.3f, CrownColour(p));
                    break;
                case Biome.MushroomGrove:
                    if (Noise(p, 0.3f) > 0.5f)
                        LightLanterns(parent, p, 3 + _rng.Next(4));
                    else
                        LightParasol(parent, p, size * 1.3f);
                    break;
                case Biome.CarnivoreSwamp:
                    if (Noise(p, 0.35f) > 0.5f)
                        S.Pitcher(parent, p, size * 0.8f, R() * 360f);
                    else
                        LightFern(parent, p, size, S._fernGold);
                    break;
                default:
                    // Young firs at the foot of the groves (only where a grove stands), ferns elsewhere.
                    if (Noise(p, 0.16f) > 0.45f && R() < 0.35f)
                        Fir(parent, p, size * 1.4f);
                    else
                        LightFern(parent, p, size, Patch(p, S._fernTeal, S._fernSunset, S._fernTeal));
                    break;
            }
        }

        private static void Understory(Transform parent, Vector3 p, Biome biome, float depth)
        {
            var pick = R();
            switch (biome)
            {
                case Biome.MushroomGrove:
                    if (pick < 0.45f) LightMushroom(parent, p, 0.3f + R() * 0.6f);
                    else if (pick < 0.75f) LightFern(parent, p, 0.6f + R() * 0.6f, S._fernSunset);
                    else Flowers(parent, p);
                    break;
                case Biome.CarnivoreSwamp:
                    if (pick < 0.35f) LightFern(parent, p, 0.7f + R() * 0.6f, S._fernGold);
                    else if (pick < 0.6f) Rock(parent, p, 0.25f + R() * 0.3f);
                    else Flowers(parent, p);
                    break;
                case Biome.FernForest:
                    if (pick < 0.6f) LightFern(parent, p, 0.6f + R() * 0.7f, CrownColour(p));
                    else if (pick < 0.8f) Fiddlehead(parent, p);
                    else Rock(parent, p, 0.2f + R() * 0.3f);
                    break;
                default:
                    if (pick < 0.5f) Flowers(parent, p);
                    else if (pick < 0.8f) LightFern(parent, p, 0.6f + R() * 0.5f, S._fernTeal);
                    else Rock(parent, p, 0.25f + R() * 0.35f);
                    break;
            }
        }

        private static void Distant(Transform parent, Vector3 p, Biome biome, float depth)
        {
            // Far away the forest reads as masses: fern silhouettes and tall firs, fog does the rest. Firs rise above the ferns
            // here and there in every biome (a varied skyline), and make most of the far south.
            var firs = biome == Biome.FirGroves ? 0.75f : biome == Biome.MushroomGrove ? 0.3f : 0.15f;
            if (Noise(p + new Vector3(7f, 0f, 3f), 0.13f) < firs)
                Fir(parent, p, 10f + R() * 7f);
            else
                ForestTree(parent, CrownColour(p), p, 8f + R() * 6f);
        }

        // Fallen logs and rocks on the forest floor, a few, half sunk.
        private static void ForestFloor(Transform parent)
        {
            for (var i = 0; i < 1400; i++)
            {
                var p = new Vector3((R() * 2f - 1f) * 20f, 0f, (R() * 2f - 1f) * 18f);
                p = OnGround(p);
                var edge = EdgeDistance(new Vector2(p.x, p.z));
                if (edge < 0.5f || edge > 8f || Blocked(new Vector2(p.x, p.z)) || Crowded(p, 3.5f))
                    continue;
                if (R() < 0.3f)
                    S.Model(parent, "NewAssets/SM_Log_Fallen", p + Vector3.down * 0.1f, 0.6f, R() * 360f, S._lilac);
                else
                    Rock(parent, p, 0.5f + R() * 0.9f);
                Mark(p, 1.5f);
                if (_placed.Count > 4000)
                    break;
            }
        }

        // ---------------- garden groups in the clearing ----------------

        private static void Garden(Transform parent)
        {
            var garden = new GameObject("Jardin").transform;
            garden.SetParent(parent);
            _rng = new System.Random(57);

            // Props are anchored by plants at their feet: odd groups, one bigger plant and smaller ones around it.
            Group(garden, new Vector3(-8.6f, 0f, 2.6f), S._fernSunset, 3);   // behind the tent
            Group(garden, new Vector3(-3.2f, 0f, 6.8f), S._fernTeal, 3);     // caravan's west corner
            Group(garden, new Vector3(4.6f, 0f, 6.6f), S._fernGold, 5);      // caravan's east corner
            Group(garden, new Vector3(-10.4f, 0f, -2.6f), S._fernTeal, 5);   // west meadow edge
            Group(garden, new Vector3(11f, 0f, -6.4f), S._fernSunset, 3);    // south-east swamp edge

            // The carnivore corner reads as a swamp: anemones and small pitchers in a loose patch, moss rocks between.
            S.Anemone(garden, new Vector3(10.6f, 0f, -1f), 1.0f);
            S.Anemone(garden, new Vector3(10.2f, 0f, -1.9f), 0.7f);
            S.Anemone(garden, new Vector3(6.2f, 0f, -3.6f), 0.8f);
            S.Pitcher(garden, new Vector3(11.1f, 0f, -4.6f), 0.7f, 40f);
            S.Pitcher(garden, new Vector3(10.6f, 0f, -5.2f), 0.5f, 160f);
            Rock(garden, new Vector3(10.9f, 0f, 0.2f), 0.4f);
            Rock(garden, new Vector3(5.6f, 0f, -7.4f), 0.5f);

            // The mushroom grove spills into the west of the clearing.
            S.LanternCluster(garden, new Vector3(-10.4f, 0f, 4.8f), 5, 11);
            // Framing the mushroom house, clear of its cap and of the grass where whoever slides off it lands.
            S.Mushroom(garden, new Vector3(-9.9f, 0f, -3.4f), 1.4f);
            LightMushroom(garden, new Vector3(-9.2f, 0f, -4.4f), 0.6f);
            LightMushroom(garden, new Vector3(-8.9f, 0f, -3.6f), 0.4f);
            S.Twisted(garden, new Vector3(-11f, 0f, 1.1f), 1.4f, 200f);

            // Flower drifts in the open meadow (south), following the noise like real patches.
            for (var i = 0; i < 700; i++)
            {
                var p = new Vector3((R() * 2f - 1f) * 11f, 0f, -9.5f + R() * 6f);
                var flat = new Vector2(p.x, p.z);
                if (Noise(p, 0.35f) < 0.55f || Blocked(flat) || PathDistance(flat) < 0.8f || Crowded(p, 0.7f))
                    continue;
                Flowers(garden, p);
                Mark(p, 0.7f);
            }

            // Fiddleheads coming up where nobody walks.
            foreach (var p in new[] { new Vector3(-5.2f, 0f, 8.6f), new Vector3(6.4f, 0f, 8.8f), new Vector3(-1.6f, 0f, -9.2f) })
                Fiddlehead(garden, p);
        }

        private static void Group(Transform parent, Vector3 centre, Material material, int count)
        {
            LightFern(parent, centre, 1.6f + R() * 0.4f, material);
            for (var i = 1; i < count; i++)
            {
                var angle = i * 2.4f + R();
                var p = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (0.9f + R() * 0.6f);
                if (i % 2 == 0)
                    Flowers(parent, p);
                else
                    LightFern(parent, p, 0.7f + R() * 0.5f, material);
            }
        }

        // ---------------- light plant spawners (no particles, no touch reactions far from players) ----------------

        private static void LightFern(Transform parent, Vector3 p, float size, Material material)
        {
            var go = S.Spawn(parent, "Helecho", FernMesh(p), material, p, Quaternion.Euler(R() * 6f - 3f, R() * 360f, R() * 6f - 3f), size);
            S.Alive(go, 1.2f, 0.3f, 0.02f).ConfigureReaction(EdgeDistance(new Vector2(p.x, p.z)) < 0f ? 0.7f : 0f, 0.03f, 5f, null, 0);
        }

        private static void LightParasol(Transform parent, Vector3 p, float height)
        {
            var plant = S.Spawn(parent, "Parasol", S._parasolStemMesh, S._parasolStem, p, Quaternion.Euler(R() * 8f - 4f, R() * 360f, R() * 8f - 4f), height / 3.75f);
            S.Spawn(plant.transform, "Sombrero", S._parasolCapMesh, S._parasolCap, new Vector3(0.1f, 3.15f, 0f), Quaternion.Euler(5f, 0f, -4f), 1f, local: true);
            S.Alive(plant, 1.2f, 0.1f, 0.02f).ConfigureReaction(0f, 0f, 0f, null, 0);
        }

        private static void LightMushroom(Transform parent, Vector3 p, float height)
        {
            var plant = S.Spawn(parent, "Seta", S._mushroomStem, S._capStem, p, Quaternion.Euler(R() * 10f - 5f, R() * 360f, 0f), height / 2.9f);
            S.Spawn(plant.transform, "Sombrero", S._mushroomCap, S._capPink, new Vector3(0f, 2.02f, 0f), Quaternion.Euler(4f, 0f, 0f), 1f, local: true);
            S.Alive(plant, 1.5f, 0.12f, 0.03f).ConfigureReaction(0f, 0f, 0f, null, 0);
        }

        private static void LightLanterns(Transform parent, Vector3 centre, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var angle = R() * Mathf.PI * 2f;
                var p = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Mathf.Sqrt(R()) * 0.7f;
                var height = 0.5f + R() * 1.3f;
                var lantern = new GameObject("Farolillo");
                lantern.transform.SetParent(parent);
                lantern.transform.SetPositionAndRotation(p, Quaternion.Euler(R() * 14f - 7f, R() * 360f, 0f));
                var stem = S.Spawn(lantern.transform, "Pie", S._lanternStemMesh, S._lanternStem, Vector3.zero, Quaternion.identity, 1f, local: true);
                stem.transform.localScale = new Vector3(1f, height, 1f);
                S.Spawn(lantern.transform, "Sombrero", S._lanternCapMesh, S._lanternCap, new Vector3(0f, height - 0.05f, 0f), Quaternion.identity, 0.8f + height * 0.35f, local: true);
                S.Alive(lantern, 4f, 0.35f, 0.04f).ConfigureReaction(0f, 0f, 0f, null, 0);
            }
        }

        private static void Fiddlehead(Transform parent, Vector3 p)
        {
            for (var i = 0; i < 3; i++)
            {
                var offset = new Vector3(R() - 0.5f, 0f, R() - 0.5f) * 0.6f;
                var go = S.Spawn(parent, "Brote", _fiddle, S._fiddle, p + offset, Quaternion.Euler(0f, R() * 360f, 0f), (0.5f + R() * 0.7f) / 1.2f);
                S.Alive(go, 5f, 0.25f, 0.03f).ConfigureReaction(0f, 0f, 0f, null, 0);
            }
        }

        private static void Flowers(Transform parent, Vector3 p)
        {
            var purple = Noise(p, 0.5f) > 0.5f;
            S.Model(parent, purple ? "NewAssets/SM_Flowers_Purple" : "NewAssets/SM_Flowers_Yellow", p, 0.25f + R() * 0.2f, R() * 360f, purple ? S._lilac : S._lemon);
        }

        private static void Rock(Transform parent, Vector3 p, float height)
        {
            var models = new[] { "NewAssets/SM_Rock_01", "NewAssets/SM_Rock_02", "NewAssets/SM_Rock_03", "NewAssets/SM_Rock_Flat" };
            var rock = S.Model(parent, models[_rng.Next(models.Length)], p + Vector3.down * height * 0.2f, height, R() * 360f, R() < 0.6f ? S._coral : S._vanilla);
            if (rock != null)
                rock.transform.rotation *= Quaternion.Euler(R() * 14f - 7f, 0f, R() * 14f - 7f);
        }

        // Tree fern for the forest: random lean and yaw, brackets only on some trunks, no touch reaction.
        private static void ForestFern(Transform parent, Material crown, Vector3 p, float height)
        {
            var lean = Quaternion.Euler(R() * 10f - 5f, R() * 360f, R() * 10f - 5f);
            var plant = S.Spawn(parent, "HelechoArboreo", _trunkMesh, S._trunk, p, lean, height / 4.3f);
            var top = S._treeFernSpine[^1];
            S.Spawn(plant.transform, "Copa", _crown, crown, top, Quaternion.Euler(0f, R() * 360f, 0f), 0.8f + R() * 0.45f, local: true);
            if (R() < 0.3f)
            {
                var k = 2 + _rng.Next(5);
                var yaw = R() * 360f;
                var bracket = S.Spawn(plant.transform, "Repisa", S._bracketMesh, S._bracket, S._treeFernSpine[k] + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.14f,
                    Quaternion.Euler(0f, yaw, 0f), 1f, local: true);
                bracket.transform.localScale = new Vector3(0.8f, -0.8f, 0.8f);
            }

            S.Alive(plant, 1.5f, 0.12f, 0.01f).ConfigureReaction(0f, 0f, 0f, null, 0);

            // Skirt: one or two ferns at the foot (trees in a forest rarely stand on bare ground).
            var skirts = R() < 0.75f ? 1 + _rng.Next(2) : 0;
            for (var i = 0; i < skirts; i++)
            {
                var angle = R() * Mathf.PI * 2f;
                var foot = p + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (0.6f + R() * 0.6f);
                S.Spawn(parent, "Faldon", R() < 0.5f ? _fernA : _fernB, crown, foot, Quaternion.Euler(0f, R() * 360f, 0f), 1.2f + R() * 1.1f);
            }
        }

        // ---------------- fields ----------------

        // Signed distance outside the clearing (negative inside), bent by two octaves of noise so the edge is ragged.
        private static float EdgeDistance(Vector2 p)
        {
            var dx = Mathf.Abs(p.x) - Width / 2f;
            var dz = Mathf.Abs(p.y) - Depth / 2f;
            var box = dx > 0f && dz > 0f ? new Vector2(dx, dz).magnitude : Mathf.Max(dx, dz);
            var wobble = (Mathf.PerlinNoise(p.x * 0.11f + 40f, p.y * 0.11f + 7f) - 0.5f) * 3.2f + (Mathf.PerlinNoise(p.x * 0.4f, p.y * 0.4f) - 0.5f) * 1.0f;
            return box + wobble;
        }

        // Biome by direction from the camp, with the borders shifted by noise so they interleave.
        private static Biome BiomeAt(Vector2 p)
        {
            var angle = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg + (Mathf.PerlinNoise(p.x * 0.08f, p.y * 0.08f) - 0.5f) * 70f;
            angle = Mathf.Repeat(angle, 360f);
            if (angle >= 55f && angle < 135f) return Biome.FernForest;
            if (angle >= 135f && angle < 225f) return Biome.MushroomGrove;
            if (angle >= 225f && angle < 300f) return Biome.FirGroves;
            return Biome.CarnivoreSwamp;
        }

        private static float Noise(Vector3 p, float frequency) => Mathf.PerlinNoise(p.x * frequency + 13f, p.z * frequency + 71f);

        // Low-frequency choice between colourways, so neighbouring plants of a species share a colour (patches).
        private static Material Patch(Vector3 p, Material a, Material b, Material c)
        {
            var n = Noise(p, 0.09f);
            return n < 0.38f ? a : n < 0.62f ? b : c;
        }

        private static float PathDistance(Vector2 p)
        {
            var best = float.MaxValue;
            foreach (var path in Paths)
            {
                for (var i = 0; i < path.Length - 1; i++)
                {
                    var a = path[i];
                    var ab = path[i + 1] - a;
                    var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
                }
            }

            return best;
        }

        private static bool Blocked(Vector2 p)
        {
            foreach (var spot in KeepClear)
                if (Vector2.Distance(p, new Vector2(spot.x, spot.y)) < spot.z)
                    return true;
            // The intro's road and landing meadow stay open (BetterTogether.Cinematics.CamperIntroPath).
            return PathDistance(p) < 0.9f || BetterTogether.Cinematics.CamperIntroPath.Open(p);
        }

        private static bool Crowded(Vector3 p, float spacing)
        {
            foreach (var other in _placed)
            {
                var min = Mathf.Max(spacing, other.y) * 0.85f;
                var dx = p.x - other.x;
                var dz = p.z - other.z;
                if (dx * dx + dz * dz < min * min)
                    return true;
            }

            return false;
        }

        // Placed positions keep their spacing in y (x, spacing, z).
        private static void Mark(Vector3 p, float spacing) => _placed.Add(new Vector3(p.x, spacing, p.z));
    }
}
