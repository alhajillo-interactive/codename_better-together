// V2 editor tool: the root-and-earth burrow (Docs/v2/escenario/CONTEXTO.md §6, Bryan 2026-11-30; references
// Docs/v2/escenario/referencias/madriguera-raices-ref1..3). Earth walls held by the roots of a tree: thick, twisted roots come
// out of a knot in the vault, run across the ceiling, bend over the eaves like ribs, branch and thin down the wall and grip the
// floor; packed ochre earth bulges between them in soft strata. Where the roots knot, a big cluster of amber (the tree's resin)
// gives the room a soft warm glow (emissive + GlowHalo + Pool, no real light). The floor is stylized mud with its spots.
// Visual only: the wall collision stays the boxes of BurrowLayout.BuildColliders; under 1.3 m nothing stands in front of them
// (the envelope of AlturasBurrowRock's SculptBayGrid, checked again by BurrowRootTools.Verify on the built meshes).
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>Where the root-and-earth bays are, and where their roots knot in the vault.</summary>
    internal static class BurrowRoots
    {
        /// <summary>The root-and-earth burrow (tried 2026-11-30 instead of the carved rock, BurrowRock.Enabled = false).</summary>
        internal static readonly bool Enabled = true;

        /// <summary>
        /// The bays built so far (wall angles, counter-clockwise). First pass: the stump bay, between the chimney's flank (197)
        /// and the buttress at 240, so both seams hide behind a clay mass. The rest of the ring keeps the old rock until Bryan
        /// approves the look.
        /// </summary>
        internal static readonly (float from, float to)[] Bays = { (197f, 243f) };

        /// <summary>Distance from the room's axis where the roots knot in the vault (the hatch is 0.55, the pillar's cap 0.78).</summary>
        internal const float KnotRadius = 1.0f;
        /// <summary>The amber cluster: its centre's distance from the axis and the lowest any of it may hang (pillar top 2.05).</summary>
        internal const float AmberRadius = 1.3f;
        internal const float AmberLowest = 2.6f;
        /// <summary>Nothing of the amber comes closer than this to the axis: the tower of three climbs on the pillar's cap (0.78).</summary>
        internal const float AmberInner = 0.9f;

        /// <summary>True when a wall angle is inside a root bay.</summary>
        internal static bool Covers(float angle)
        {
            if (!Enabled)
                return false;
            foreach (var (from, to) in Bays)
                if (Mathf.DeltaAngle(from, angle) >= 0f && Mathf.DeltaAngle(angle, to) >= 0f)
                    return true;
            return false;
        }

        /// <summary>True when the old rock face must not draw at s (metres along the face): inside a root bay, on its grid.</summary>
        internal static bool Hides(float s)
        {
            if (!Enabled)
                return false;
            foreach (var (from, to) in Bays)
                if (s >= BurrowRock.SFrom(from) - 1e-4f && s <= BurrowRock.STo(to) + 1e-4f)
                    return true;
            return false;
        }

        internal static float MidAngle(int bay) => (Bays[bay].from + Bays[bay].to) / 2f;
    }

    internal static partial class AlturasDressing
    {
        // Earth (sRGB, converted to linear for the vertex colours): ochre strata with a sandy and a dark clay band, warm shadows.
        private static readonly Color[] EarthTones = { S.Hex("#8E5A38"), S.Hex("#80502F"), S.Hex("#9C6A44"), S.Hex("#6A3E28"), S.Hex("#885434") };
        private static readonly Color EarthShadowTint = new(1f, 0.84f, 0.72f);
        private static readonly Color EarthInk = S.Hex("#33211A");
        // Roots: golden and toasted wood, bark fissures near-black, a warm sheen on the lit side.
        private static readonly Color[] WoodTones = { S.Hex("#B47A44"), S.Hex("#A26C3C"), S.Hex("#BC8248"), S.Hex("#9A6438") };
        private static readonly Color WoodSheen = S.Hex("#E8B070");
        private static readonly Color WoodShadowTint = new(1f, 0.8f, 0.68f);
        private static readonly Color RootHair = S.Hex("#4A2A18");
        private const float HairCell = 0.0025f;
        private static readonly Color AmberDark = S.Hex("#7A3010");
        private static readonly Color AmberMid = S.Hex("#C0601A");
        private static readonly Color AmberLit = S.Hex("#E89038");
        private static readonly Color AmberCore = S.Hex("#F4A844");

        private static Material _rootsMat;
        private static Material _amberMat;
        private static Material _poolAmberCeiling;

        /// <summary>One root: a tube (spine and radii relative to Centre) and, for its run down the wall, samples (s, y, centre depth, radius) the earth hugs.</summary>
        private sealed class RootTube
        {
            public readonly List<Vector3> Spine = new();
            public readonly List<float> Radii = new();
            public readonly List<Vector4> Wall = new();
            public int Tone;
            public int Sides = 12;
            /// <summary>A main root: drawn as two strands twisting round each other (Twine), not one smooth pipe.</summary>
            public bool Twisted;
            /// <summary>Branching level (0 a main root) and where its run down the wall starts in Spine (Wall[k] is Spine[WallStart + k]).</summary>
            public int Level;
            public int WallStart;
        }

        private static (Vector3 at, float radius, Color tint)[] RootLights()
        {
            var lights = new List<(Vector3 at, float radius, Color tint)>(BakedLights())
            {
                (AmberCentre(0), 3.4f, new Color(0.5f, 0.3f, 0.09f)),
                // Its soft glow over the whole room (Bryan: "da un brillo leve al lugar"), reaching down the walls.
                (AmberCentre(0) + Vector3.down * 0.6f, 5.4f, new Color(1.05f, 0.62f, 0.18f)),
            };
            return lights.ToArray();
        }

        private static Vector3 AmberCentre(int bay)
        {
            var angle = BurrowRoots.MidAngle(bay);
            return BurrowLayout.At(BurrowRoots.AmberRadius, angle, CeilingHeight(BurrowRoots.AmberRadius) - 0.14f);
        }

        /// <summary>Builds every root bay (called from SculptedBays when the carved rock is off).</summary>
        private static void RootBays(Transform house)
        {
            if (!BurrowRoots.Enabled)
                return;
            _rootsMat = SculptMat("MadrigueraTierraRaices", "#FFFFFF", "#FFFFFF");
            _amberMat = GlowPlant("MadrigueraAmbarTecho", "#FFFFFF", "#FFFFFF", new Color(0.07f, 0.025f, 0.0f), -1f, 0.25f, 0.08f);
            var pool = AssetDatabase.LoadAssetAtPath<Texture2D>(PoolTexturePath);
            var additive = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Feel/FeelAdd.mat");
            _poolAmberCeiling = Additive("M2_CharcoAmbarTecho", additive, new Color(0.34f, 0.19f, 0.05f, 1f), pool);

            var root = new GameObject("RaicesTierra").transform;
            root.SetParent(house, false);
            var glow = new GameObject("AmbarTecho").transform;
            glow.SetParent(house, false);
            Physics.SyncTransforms();
            for (var b = 0; b < BurrowRoots.Bays.Length; b++)
                RootBay(root, glow, b);
            MudFloor(house);
        }

        private static void RootBay(Transform root, Transform glow, int bay)
        {
            var (from, to) = BurrowRoots.Bays[bay];
            var c = BurrowLayout.Centre;
            var g = SculptBayGrid(bay, from, to);
            var lights = RootLights();
            var random = new System.Random(4100 + bay);

            var roots = new List<RootTube>();
            DesignRoots(g, bay, random, roots);

            // ---- the earth between the roots ----
            var earth = EarthWall(bay, g, roots, lights, out var map);
            var wall = S.Spawn(root, "TierraPared", PlantMeshFactory.Save(earth.ToMesh($"Madriguera_TierraPared{bay}")), PaintedMat($"MadrigueraTierraPared{bay}", map), c,
                Quaternion.identity, 1f);
            Painted(wall);
            var ceiling = EarthCeiling(bay, from, to, lights);
            Painted(S.Spawn(root, "TierraTecho", PlantMeshFactory.Save(ceiling.ToMesh($"Madriguera_TierraTecho{bay}")), _rootsMat, c, Quaternion.identity, 1f));

            // ---- the roots ----
            var tubes = new MeshBuilder();
            foreach (var tube in roots)
                if (tube.Twisted)
                    foreach (var strand in Twine(tube))
                        PaintTube(tubes, strand, lights);
                else
                    PaintTube(tubes, tube, lights);
            Painted(S.Spawn(root, "Raices", PlantMeshFactory.Save(tubes.ToMesh($"Madriguera_Raices{bay}")), _rootsMat, c, Quaternion.identity, 1f));
            var hairs = HangingRootlets(roots, random, lights);
            Painted(S.Spawn(root, "RaizColgante", PlantMeshFactory.Save(hairs.ToMesh($"Madriguera_RaicillasTecho{bay}")), _rootsMat, c, Quaternion.identity, 1f));

            // ---- the amber where they knot ----
            AmberCluster(glow, bay, random);

            // ---- the life the gnomes keep on it ----
            LivingWall(root, glow, bay, g, roots, lights, random);
        }

        private static void Painted(GameObject go)
        {
            go.GetComponent<MeshFilter>().sharedMesh.RecalculateNormals();
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // ------------------------------------------------------------------ the roots' design

        /// <summary>Root hairs painted on the earth (wall frame: s, y; width in metres): the last, finest level of the branching.</summary>
        private static readonly List<(Vector2 a, Vector2 b, float width)> _hairs = new();

        /// <summary>The finest level that is still a tube (0 the main roots, 1 their branches, 2 the small roots, 3 the rootlets).</summary>
        private const int FinestLevel = 3;

        /// <summary>
        /// The bay's roots, grown like a tree turned upside down (a fractal branching, Leonardo's rule: a parent loses some of its
        /// thickness to every child). Main roots every 0.8 m come out of the knot in the vault, run across the ceiling shedding
        /// branches, bend over the eaves as ribs and run down the wall to the floor, where they curl along its foot. Each level
        /// sheds the next: big branches, small roots, rootlets, and at the end root hairs painted on the earth. The finer a root,
        /// the more it wanders and the less it cares for gravity, so the wall fills with a dense, natural web.
        /// </summary>
        private static void DesignRoots(SculptGrid g, int bay, System.Random random, List<RootTube> roots)
        {
            _hairs.Clear();
            var (from, to) = BurrowRoots.Bays[bay];
            var length = g.S1 - g.S0;
            var count = Mathf.Max(2, Mathf.RoundToInt(length / 0.8f));
            var knot = BurrowRoots.MidAngle(bay);
            for (var i = 0; i < count; i++)
            {
                var s = g.S0 + (i + 0.5f) * length / count + Next(random, -0.1f, 0.1f);
                var top = Next(random, 0.15f, 0.19f);
                var tube = new RootTube { Tone = random.Next(WoodTones.Length), Sides = SidesFor(top), Twisted = true };
                // Across the vault, from the knot (where they bunch, a few degrees apart) out to the eaves, shedding branches.
                var knotAngle = knot + (i - (count - 1) / 2f) * 4f;
                var wallAngle = BurrowLayout.RockAngle(s);
                var eaveFront = RootFront(g, s, BurrowLayout.WallTop - 0.04f, DesignFront(BurrowLayout.WallTop - 0.04f, top), top);
                var eaveRadius = BurrowLayout.WallRadius(BurrowLayout.WallTop) - (eaveFront - top);
                const int across = 40;
                var nextBranch = random.Next(3, 7);
                var side = random.NextDouble() < 0.5 ? -1f : 1f;
                for (var k = 0; k <= across; k++)
                {
                    var t = k / (float)across;
                    var r = Mathf.Lerp(BurrowRoots.KnotRadius + 0.06f * (i % 2), eaveRadius, t);
                    var angle = Mathf.LerpAngle(knotAngle, wallAngle, Mathf.SmoothStep(0f, 1f, Mathf.Pow(t, 0.8f))) + 1.6f * Mathf.Sin(t * 7f + i * 1.7f) * Mathf.Sin(t * Mathf.PI);
                    var radius = Mathf.Lerp(0.22f, top, t) * Knobs(t * 3.5f, i);
                    // Half sunk into the vault, sagging a little in the middle; the last points round the corner onto the wall.
                    var y = CeilingHeight(r) - radius * 0.5f - 0.035f * Mathf.Sin(t * Mathf.PI);
                    if (t > 0.97f)
                        y = Mathf.Min(y, BurrowLayout.WallTop + 0.02f);
                    tube.Spine.Add(BurrowLayout.At(r, angle, y) - BurrowLayout.Centre);
                    tube.Radii.Add(radius);
                    if (k == nextBranch && k < across - 5)
                    {
                        side = random.NextDouble() < 0.75 ? -side : side;
                        VaultBranch(roots, r, angle, side * Next(random, 0.5f, 1.1f), radius * Next(random, 0.4f, 0.6f), 1, LevelLength(1, random) * 1.3f, random, from, to,
                            i * 53 + k);
                        nextBranch += random.Next(5, 9);
                    }
                }

                // Down the wall: the main root runs to the floor, shedding branches as it goes.
                WallBranch(g, roots, tube, s, BurrowLayout.WallTop - 0.06f, Next(random, -0.15f, 0.15f), top, 0, 99f, random, i * 31 + 7);
            }

            // More roots out of the knot, fanning across the vault, each with its own branches.
            var fan = count * 2;
            for (var k = 0; k < fan; k++)
            {
                var angle = knot + Next(random, -12f, 12f);
                var target = Mathf.Lerp(from + 4f, to - 4f, (k + Next(random, 0.2f, 0.8f)) / fan);
                var phi = Mathf.Clamp(Mathf.DeltaAngle(angle, target) * 0.05f, -0.8f, 0.8f);
                VaultBranch(roots, BurrowRoots.KnotRadius + 0.12f, angle, phi, Next(random, 0.06f, 0.095f), 1, Next(random, 1.8f, 3f), random, from, to, 900 + k);
            }
        }

        /// <summary>
        /// A main root as two strands twisting round each other (the references' roots are ropes of wood, never pipes): each
        /// strand 0.62 of the root's radius, its axis turning round the root's once every 0.9 m, the turn squashed toward the
        /// wall or the vault so the pair never stands further out than the root itself did (the collision envelope holds).
        /// </summary>
        private static RootTube[] Twine(RootTube root)
        {
            var c = BurrowLayout.Centre;
            var strands = new[] { new RootTube { Tone = root.Tone, Sides = SidesFor(root.Radii[0] * 0.62f) }, new RootTube { Tone = (root.Tone + 1) % WoodTones.Length, Sides = SidesFor(root.Radii[0] * 0.62f) } };
            var along = 0f;
            for (var i = 0; i < root.Spine.Count; i++)
            {
                if (i > 0)
                    along += Vector3.Distance(root.Spine[i], root.Spine[i - 1]);
                var tangent = (root.Spine[Mathf.Min(i + 1, root.Spine.Count - 1)] - root.Spine[Mathf.Max(i - 1, 0)]).normalized;
                var spine = root.Spine[i] + c;
                WallFrame(Mathf.Atan2(spine.z - c.z, spine.x - c.x) * Mathf.Rad2Deg, out _, out var inward);
                var onVault = spine.y > BurrowLayout.WallTop - 0.05f && new Vector2(spine.x - c.x, spine.z - c.z).magnitude < BurrowLayout.WallRadius(spine.y) - 0.35f;
                var facing = onVault ? Vector3.down : inward;
                var side = Vector3.Cross(tangent, facing).normalized;
                var front = (facing - tangent * Vector3.Dot(facing, tangent)).normalized;
                var radius = root.Radii[i];
                // The strands part a little at the very ends, so the twist frays out instead of stopping.
                var end = Mathf.Min(i, root.Spine.Count - 1 - i) / 6f;
                var spread = Mathf.Lerp(0.55f, 0.42f, Mathf.Clamp01(end));
                for (var k = 0; k < 2; k++)
                {
                    var theta = along / 0.9f * Mathf.PI * 2f + k * Mathf.PI;
                    var offset = (side * Mathf.Cos(theta) * spread + front * Mathf.Sin(theta) * 0.25f) * radius;
                    strands[k].Spine.Add(root.Spine[i] + offset);
                    strands[k].Radii.Add(radius * (0.62f + 0.05f * Mathf.Sin(theta * 0.5f + k)));
                }
            }

            return strands;
        }

        private static int SidesFor(float radius) => radius > 0.1f ? 14 : radius > 0.05f ? 10 : radius > 0.025f ? 7 : 5;

        /// <summary>How far a root of a level runs before it ends in a tip.</summary>
        private static float LevelLength(int level, System.Random random) =>
            level <= 1 ? Next(random, 0.7f, 1.5f) : level == 2 ? Next(random, 0.3f, 0.75f) : Next(random, 0.12f, 0.32f);

        /// <summary>
        /// Grows one root down the wall from (s, y) along a heading (radians from straight down, + along s), shedding branches
        /// of the next level, and adds it to the list. The main roots (level 0) run to the floor and curl along its foot; the
        /// others run their length, thinning to a tip, the finest ending in painted root hairs.
        /// </summary>
        private static void WallBranch(SculptGrid g, List<RootTube> roots, RootTube tube, float s, float y, float heading, float radius, int level, float maxLength,
            System.Random random, int seed)
        {
            tube ??= new RootTube { Tone = random.Next(WoodTones.Length), Sides = SidesFor(radius) };
            tube.Level = level;
            if (tube.Wall.Count == 0)
                tube.WallStart = tube.Spine.Count;
            var step = level == 0 ? 0.035f : level == 1 ? 0.03f : 0.022f;
            var start = tube.Spine.Count;
            var r0 = radius;
            var travelled = 0f;
            var nextBranch = Next(random, 0.15f, 0.3f) * (level == 0 ? 1.5f : 1f);
            var side = random.NextDouble() < 0.5 ? -1f : 1f;
            var curl = random.NextDouble() < 0.5 ? -1f : 1f;
            var byLength = false;
            for (var n = 0; n < 400; n++)
            {
                var foot = level <= 1 && y < 0.22f;
                // The finer the root, the more it wanders and the less it hangs straight.
                heading += (Mathf.PerlinNoise(travelled * (1.6f + level * 0.5f) + seed * 3.7f, seed * 0.31f) - 0.5f) * (0.14f + 0.05f * level);
                if (s < g.S0 + 0.25f)
                    heading = Mathf.Max(heading, 0.3f);
                if (s > g.S1 - 0.25f)
                    heading = Mathf.Min(heading, -0.3f);
                var gravity = level == 0 ? 0.035f : level == 1 ? 0.03f : level == 2 ? 0.022f : 0.015f;
                var limit = level == 0 ? 0.9f : 1.15f;
                heading = foot ? Mathf.Lerp(heading, curl * 1.35f, 0.3f) : Mathf.Clamp(Mathf.Lerp(heading, 0f, gravity), -limit, limit);
                var f = Mathf.Clamp01(travelled / maxLength);
                radius = r0 * (level == 0 ? Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(y / BurrowLayout.WallTop)) : Mathf.Lerp(1f, 0.25f, f)) * Knobs(travelled * 2.2f, seed);
                // A branch flares where it leaves its parent, so the joint reads as one piece of wood.
                if (start == 0)
                    radius *= 1f + 0.35f * Mathf.Exp(-travelled / (0.04f + 0.6f * r0));
                var depthY = Mathf.Max(y, 0f);
                // Big roots stand by design (ribs under the eaves); small ones lie on the earth, a third sunk in it.
                var design = level <= 1 ? DesignFront(depthY, radius) : BurrowRock.Fit(g, s, depthY, EarthRelief(s, depthY, out _, out _)) + 0.68f * radius;
                var front = RootFront(g, s, depthY, design, radius);
                var centre = front - radius;
                var height = foot ? Mathf.Max(y, -radius * 0.6f) : y;
                var p = WallPoint(s, Mathf.Max(height, -0.1f), centre);
                p.y = height;
                tube.Spine.Add(p);
                tube.Radii.Add(radius);
                tube.Wall.Add(new Vector4(s, height, centre, radius));

                // Fine roots grow tufts of hair as they go.
                if (level >= 2 && random.NextDouble() < 0.12)
                    Hairs(s, y, heading + (random.NextDouble() < 0.5 ? -1f : 1f) * Next(random, 0.9f, 1.5f), Next(random, 0.04f, 0.09f), 1, random);

                if (level < FinestLevel && travelled >= nextBranch && y > 0.1f && y < BurrowLayout.WallTop - 0.15f && f < 0.85f)
                {
                    side = random.NextDouble() < 0.7 ? -side : side;
                    var child = radius * Next(random, 0.42f, 0.66f);
                    if (child >= 0.011f)
                    {
                        WallBranch(g, roots, null, s, y, heading + side * Next(random, 0.3f, 0.75f), child, level + 1, LevelLength(level + 1, random), random, seed * 7 + n);
                        if (level == 0)
                            r0 *= Mathf.Sqrt(1f - 0.3f * (child / radius) * (child / radius));
                    }

                    nextBranch = travelled + Next(random, 0.14f, 0.32f) * (level == 0 ? 1.4f : level == 1 ? 1f : 0.7f);
                }

                s += Mathf.Sin(heading) * step;
                y -= (foot ? Mathf.Max(Mathf.Cos(heading), 0.18f) : Mathf.Cos(heading)) * step;
                travelled += step;
                if (level > 0 && travelled >= maxLength)
                {
                    byLength = true;
                    break;
                }

                if (y < -radius * 0.6f || y > BurrowLayout.WallTop - 0.05f)
                    break;
            }

            // The tip: thin to a point; the finest end in a spray of hairs on the earth.
            var count = tube.Spine.Count - start;
            if (byLength && count > 2)
            {
                var span = Mathf.Min(5, count - 1);
                for (var k = 0; k < span; k++)
                {
                    var index = tube.Spine.Count - 1 - k;
                    tube.Radii[index] = Mathf.Lerp(0.005f, tube.Radii[index], k / (float)span);
                }

                if (level >= 2)
                    Hairs(s, y, heading, Next(random, 0.06f, 0.12f), 2, random);
            }

            Smooth(tube, level == 0 ? 2 : 1);
            roots.Add(tube);
        }

        /// <summary>A spray of painted root hairs from (s, y): a bent stroke, then two shorter ones from its end, depth times.</summary>
        private static void Hairs(float s, float y, float heading, float length, int depth, System.Random random)
        {
            var a = new Vector2(s, y);
            var bend = heading + Next(random, -0.35f, 0.35f);
            var m = a + new Vector2(Mathf.Sin(heading), -Mathf.Cos(heading)) * length * 0.5f;
            var e = m + new Vector2(Mathf.Sin(bend), -Mathf.Cos(bend)) * length * 0.5f;
            var width = 0.0011f + 0.0007f * depth;
            _hairs.Add((a, m, width));
            _hairs.Add((m, e, width * 0.85f));
            if (depth <= 0)
                return;
            for (var k = -1; k <= 1; k += 2)
                if (random.NextDouble() < 0.85)
                    Hairs(e.x, e.y, bend + k * Next(random, 0.3f, 0.75f), length * Next(random, 0.5f, 0.7f), depth - 1, random);
        }

        /// <summary>
        /// Grows one root across the vault from (r, angle) along phi (radians in the vault's plane: 0 straight out toward the
        /// wall, + toward larger angles), hanging half sunk under the cap, shedding branches; its tip sinks into the ceiling.
        /// </summary>
        private static void VaultBranch(List<RootTube> roots, float r, float angle, float phi, float radius, int level, float maxLength, System.Random random,
            float from, float to, int seed)
        {
            var tube = new RootTube { Tone = random.Next(WoodTones.Length), Sides = SidesFor(radius) };
            const float step = 0.03f;
            var r0 = radius;
            var travelled = 0f;
            var nextBranch = Next(random, 0.25f, 0.5f);
            var side = random.NextDouble() < 0.5 ? -1f : 1f;
            for (var n = 0; n < 300; n++)
            {
                phi += (Mathf.PerlinNoise(travelled * 1.6f + seed * 2.3f, seed * 0.7f) - 0.5f) * (0.22f + 0.12f * level);
                phi = Mathf.Lerp(phi, 0f, 0.015f);
                if (Mathf.DeltaAngle(from + 2f, angle) < 0f)
                    phi = Mathf.Max(phi, 0.35f);
                if (Mathf.DeltaAngle(angle, to - 2f) < 0f)
                    phi = Mathf.Min(phi, -0.35f);
                var f = Mathf.Clamp01(travelled / maxLength);
                radius = r0 * Mathf.Lerp(1f, 0.22f, f) * Knobs(travelled * 2.4f, seed);
                radius *= 1f + 0.35f * Mathf.Exp(-travelled / (0.04f + 0.6f * r0));
                var y = CeilingHeight(r) - radius * 0.5f;
                if (f > 0.88f)
                    y += radius * 1.3f * (f - 0.88f) / 0.12f;
                tube.Spine.Add(BurrowLayout.At(r, angle, y) - BurrowLayout.Centre);
                tube.Radii.Add(radius);

                if (level < FinestLevel && travelled >= nextBranch && f < 0.8f)
                {
                    side = random.NextDouble() < 0.7 ? -side : side;
                    var child = radius * Next(random, 0.45f, 0.65f);
                    if (child >= 0.012f)
                        VaultBranch(roots, r, angle, phi + side * Next(random, 0.5f, 1.1f), child, level + 1, LevelLength(level + 1, random), random, from, to, seed * 5 + n);
                    nextBranch = travelled + Next(random, 0.15f, 0.35f);
                }

                r += Mathf.Cos(phi) * step;
                angle += Mathf.Sin(phi) * step / Mathf.Max(r, 0.5f) * Mathf.Rad2Deg;
                travelled += step;
                if (travelled >= maxLength || r > CeilingEdge - 0.08f || r < BurrowRoots.KnotRadius)
                    break;
            }

            Smooth(tube, 1);
            roots.Add(tube);
        }

        /// <summary>How far a root's front stands from the wall's profile by design: low on the wall, a rib off it under the eaves.</summary>
        private static float DesignFront(float y, float radius) => radius * 0.9f + 0.03f + 0.26f * Mathf.SmoothStep(0f, 1f, (y - 1.8f) / 0.65f);

        /// <summary>
        /// A root's front (metres from the wall's profile) at s and y: its design, never past the collision envelope (2 cm short),
        /// behind the flat patch of a wall prop and behind the clay masses, and out of a station's way round.
        /// </summary>
        private static float RootFront(SculptGrid g, float s, float y, float design, float radius)
        {
            var angle = BurrowLayout.RockAngle(s);
            var front = Mathf.Min(design, g.EnvelopeAt(s, y) - 0.02f);
            front = Mathf.Min(front, Mathf.Lerp(BurrowLayout.RockInset - 0.015f, 1f, BurrowRock.KeepFade(angle, y)));
            var mass = BurrowLayout.MassDepth(angle, y);
            if (mass > 0f)
                front = Mathf.Min(front, Mathf.Max(BurrowLayout.RockInset, mass - 0.04f) - 0.015f);
            for (var tries = 0; tries < 40 && front > -radius && BurrowRock.InKeepClear(BurrowLayout.At(BurrowLayout.WallRadius(y) - front, angle, y), y); tries++)
                front -= 0.01f;
            return front;
        }

        private static float Knobs(float t, int seed) => 1f + 0.12f * Mathf.Max(0f, Mathf.Sin(t * 2.3f + seed * 1.3f) * Mathf.Sin(t * 5.1f + seed)) - 0.04f * Mathf.Sin(t * 3.7f + seed);

        private static float Next(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

        /// <summary>Chaikin-style relaxation of a spine (ends kept), so the corners of a run read as bends.</summary>
        private static void Smooth(RootTube tube, int passes)
        {
            for (var pass = 0; pass < passes; pass++)
            for (var i = 1; i < tube.Spine.Count - 1; i++)
                tube.Spine[i] = Vector3.Lerp(tube.Spine[i], (tube.Spine[i - 1] + tube.Spine[i + 1]) * 0.5f, 0.5f);
        }

        // ------------------------------------------------------------------ painting the roots

        /// <summary>
        /// The tube of one root, painted per vertex: its wood tone in three values from the raking light, bark fissures that
        /// twist along it, a warm sheen on the lit side, near-black where it sinks into the earth, and the baked light.
        /// </summary>
        private static void PaintTube(MeshBuilder into, RootTube tube, (Vector3 at, float radius, Color tint)[] lights)
        {
            if (tube.Spine.Count < 2)
                return;
            var c = BurrowLayout.Centre;
            var built = PlantMeshFactory.TubeBuilder(tube.Spine, tube.Radii, tube.Sides);
            var ring = tube.Sides + 1;
            // The finest roots are younger wood, a little paler: the web reads against the dark earth.
            var basis = WoodTones[tube.Tone] * (tube.Radii.Count > 0 && tube.Radii[0] < 0.045f ? 1.15f : 1f);
            var toLight = BurrowLayout.RockLight;
            var offset = into.Vertices.Count;
            for (var i = 0; i < tube.Spine.Count; i++)
            {
                // The side the room sees this ring from: into the room on the wall, down under the vault. The section is
                // pressed flat along it (a root pressed into the earth reads wider and calmer than a pipe).
                var spine = tube.Spine[i] + c;
                var spineAngle = Mathf.Atan2(spine.z - c.z, spine.x - c.x) * Mathf.Rad2Deg;
                WallFrame(spineAngle, out _, out var spineInward);
                var onVault = spine.y > BurrowLayout.WallTop - 0.05f && new Vector2(spine.x - c.x, spine.z - c.z).magnitude < BurrowLayout.WallRadius(spine.y) - 0.35f;
                var facingAxis = onVault ? Vector3.down : spineInward;
                for (var k = 0; k < ring; k++)
                {
                    var offsetFromSpine = built.Vertices[i * ring + k] - tube.Spine[i];
                    var normal = offsetFromSpine.normalized;
                    var v = tube.Spine[i] + offsetFromSpine - facingAxis * (Vector3.Dot(offsetFromSpine, facingAxis) * 0.25f);
                    var world = v + c;
                    var angle = Mathf.Atan2(world.z - c.z, world.x - c.x) * Mathf.Rad2Deg;
                    WallFrame(angle, out var alongWall, out var inward);
                    var local = new Vector3(Vector3.Dot(normal, alongWall), normal.y, Vector3.Dot(normal, inward));
                    var lambert = Vector3.Dot(local, toLight);
                    var band = lambert > 0.55f ? 2 : lambert > 0.05f ? 1 : 0;
                    // The fine roots never sink into the darkest value: the web must read against the earth.
                    var fine = tube.Radii[i] < 0.045f;
                    if (fine && band == 0)
                        band = 1;
                    var colour = band == 2 ? basis * 1.02f : band == 1 ? basis * 0.76f : basis * 0.52f * WoodShadowTint;
                    // One long warm sheen down the lit side, like polished wood.
                    if (lambert > 0.88f)
                        colour = Color.Lerp(colour, WoodSheen, 0.3f);
                    // The outline: where the root turns away from the room, ink (the global ink misses steps this shallow).
                    var facing = Vector3.Dot(normal, facingAxis);
                    if (facing < (fine ? 0.0f : 0.2f))
                        colour = Color.Lerp(colour, EarthInk, facing < -0.1f ? 0.9f : 0.75f);
                    colour = colour.linear * (BakedLightAt(world, lights) / AverageBakedLight);
                    colour.a = 1f;
                    into.Add(v, built.Uvs[i * ring + k], colour);
                }
            }

            foreach (var t in built.Triangles)
                into.Triangles.Add(t + offset);
        }

        /// <summary>A few hair roots dangling from the vault roots, high above the gnomes' reach.</summary>
        private static MeshBuilder HangingRootlets(List<RootTube> roots, System.Random random, (Vector3 at, float radius, Color tint)[] lights)
        {
            var b = new MeshBuilder();
            var hair = new RootTube { Tone = 1, Sides = 5 };
            foreach (var tube in roots)
            {
                if (tube.Wall.Count > 0 || tube.Spine.Count < 10 || tube.Radii[0] < 0.05f)
                    continue;
                for (var n = 0; n < 2; n++)
                {
                    var index = random.Next(tube.Spine.Count / 4, tube.Spine.Count * 3 / 4);
                    var top = tube.Spine[index] - Vector3.up * tube.Radii[index] * 0.5f;
                    var length = Next(random, 0.15f, 0.42f);
                    if (top.y - length < 2.2f)
                        continue;
                    hair.Spine.Clear();
                    hair.Radii.Clear();
                    var lean = new Vector3(Next(random, -1f, 1f), 0f, Next(random, -1f, 1f)) * 0.06f;
                    for (var k = 0; k <= 8; k++)
                    {
                        var t = k / 8f;
                        hair.Spine.Add(top + Vector3.down * (length * t) + lean * (t * t) + new Vector3(Mathf.Sin(t * 6f + n), 0f, 0f) * 0.01f);
                        hair.Radii.Add(Mathf.Lerp(0.009f, 0.003f, t));
                    }

                    PaintTube(b, hair, lights);
                }
            }

            return b;
        }

        // ------------------------------------------------------------------ the living wall

        /// <summary>
        /// The life of an old wall the gnomes keep (Bryan, 2026-11-30: "una pared viva construida con la magia de los gnomos"):
        /// moss cushions on the backs of the big roots and in their forks, a moss mat along the foot, so the moss seems to pin the
        /// roots to the earth; where a root holds the earth, the gnomes' natural magic: a green vine bound round it with glowing
        /// buds that breathe, and a glowing spiral seal pressed into the earth beside it; ferns out of the earth pockets, little
        /// honey mushrooms on the moss, drops of amber resin under the roots, and a few spores drifting in front of the wall.
        /// Everything stays inside the collision envelope (the ferns, soft, may lean out above the stations' way round).
        /// </summary>
        private static void LivingWall(Transform root, Transform glow, int bay, SculptGrid g, List<RootTube> roots, (Vector3 at, float radius, Color tint)[] lights,
            System.Random random)
        {
            var c = BurrowLayout.Centre;
            var toLight = BurrowLayout.RockLight;
            var keep = BurrowLayout.FloorKeepClear();
            var mossMat = SculptMat("MadrigueraMusgoRaiz", "#3E6A44", "#86AE56");
            var vineMat = SculptMat("MadrigueraAtadura", "#3E7038", "#86C05A");
            var magicMat = GlowPlant("MadrigueraMagiaRaiz", "#7CC060", "#C8EE88", new Color(0.16f, 0.4f, 0.1f), -1f, 0.9f, 0.35f);
            var magicHalo = HaloMaterial("M2_HaloMagiaRaiz", new Color(0.22f, 0.5f, 0.14f, 1f));
            var moss = new MeshBuilder();
            var vines = new MeshBuilder();
            var magic = new MeshBuilder();
            var drops = new MeshBuilder();
            var shrooms = new List<Vector3>();
            var seed = 0;

            // ---- moss on the backs of the big roots and in their forks ----
            foreach (var tube in roots)
            {
                if (tube.Wall.Count < 4 || tube.Level > 1)
                    continue;
                var spacing = tube.Level == 0 ? 0.75f : 0.6f;
                var next = Next(random, 0.1f, spacing);
                var travelled = 0f;
                for (var k = 1; k < tube.Wall.Count; k++)
                {
                    var w = tube.Wall[k];
                    var dir = new Vector2(w.x - tube.Wall[k - 1].x, w.y - tube.Wall[k - 1].y);
                    travelled += dir.magnitude;
                    var crotch = k == 1 && tube.Level > 0;
                    if (!crotch && travelled < next)
                        continue;
                    next = travelled + Next(random, spacing * 0.7f, spacing * 1.6f);
                    var (s, y, centre, radius) = (w.x, w.y, w.z, w.w);
                    if (y < 0.25f || y > 2.3f)
                        continue;
                    var angle = BurrowLayout.RockAngle(s);
                    if (BurrowRock.KeepFade(angle, y) < 0.95f || BurrowLayout.MassDepth(angle, y) > 0f || Mathf.PerlinNoise(s * 1.2f + 21f, y * 1.2f) < (crotch ? 0.35f : 0.5f))
                        continue;
                    var top = y + radius * 0.75f;
                    var back = g.DepthAt(s, top);
                    var reach = Mathf.Min(centre + radius + 0.015f, g.EnvelopeAt(s, top) - 0.006f) - back;
                    if (reach < 0.03f)
                        continue;
                    WallFrame(angle, out var along, out var inward);
                    var foot = BurrowLayout.At(BurrowLayout.WallRadius(top) - back, angle, top) - c;
                    var front = foot + c + inward * reach;
                    if (top < 1.7f && InKeepClear(front, keep))
                        continue;
                    var flat = Mathf.Abs(dir.normalized.x);
                    var length = Mathf.Lerp(0.16f, 0.36f, flat) * (crotch ? 0.85f : 1f) + radius;
                    Cushion(moss, foot, along, inward, length, 0.045f + 0.035f * (float)random.NextDouble(), reach, 1.6f, seed++, toLight, lights);
                    if (top > 1.5f && random.NextDouble() < 0.35)
                        shrooms.Add(foot + c + inward * reach * 0.55f + Vector3.up * 0.035f);
                }
            }

            // ---- the foot of the wall: a mat of moss cushions on the floor, with gaps ----
            for (var s = g.S0 + 0.15f; s < g.S1 - 0.15f; s += 0.15f + 0.1f * (float)random.NextDouble())
            {
                var angle = BurrowLayout.RockAngle(s);
                if (Mathf.PerlinNoise(s * 1.4f + 31f, 5f) < 0.22f || BurrowRock.KeepFade(angle, 0.1f) < 0.9f || BurrowLayout.MassDepth(angle, 0.05f) > 0f)
                    continue;
                var back = g.DepthAt(s, 0.12f);
                var depth = Mathf.Min(0.1f + 0.1f * (float)random.NextDouble(), g.EnvelopeAt(s, 0.05f) - back - 0.006f);
                if (depth < 0.03f)
                    continue;
                WallFrame(angle, out var along, out var inward);
                var foot = BurrowLayout.At(BurrowLayout.WallRadius(0.02f) - back, angle, 0.02f) - c;
                var length = 0.26f + 0.22f * (float)random.NextDouble();
                var front = foot + c + inward * depth;
                if (InKeepClear(front + along * length * 0.5f, keep) || InKeepClear(front - along * length * 0.5f, keep) || InKeepClear(front, keep))
                    continue;
                Cushion(moss, foot, along, inward, length, 0.09f + 0.08f * (float)random.NextDouble(), depth, 0.4f, seed++, toLight, lights);
                if (random.NextDouble() < 0.25)
                    shrooms.Add(foot + c + inward * depth * 0.5f + Vector3.up * 0.12f);
            }

            // ---- the gnomes' magic: vines bound round the big roots where they hold the earth, and a seal beside each ----
            var halos = 0;
            foreach (var tube in roots)
            {
                if (tube.Level > 1 || tube.Wall.Count < 12)
                    continue;
                for (var k = random.Next(8, 20); k < tube.Wall.Count - 6; k += random.Next(28, 44))
                {
                    var w = tube.Wall[k];
                    var (s, y, _, radius) = (w.x, w.y, w.z, w.w);
                    var angle = BurrowLayout.RockAngle(s);
                    var index = tube.WallStart + k;
                    if (y < 0.35f || y > 2.1f || index < 4 || index + 4 >= tube.Spine.Count || BurrowRock.KeepFade(angle, y) < 0.95f || BurrowLayout.MassDepth(angle, y) > 0f)
                        continue;
                    var bud = Binding(vines, magic, tube, index, radius, random);
                    var side = random.NextDouble() < 0.5 ? -1f : 1f;
                    if (tube.Level == 0 && random.NextDouble() < 0.6)
                        Seal(magic, g, s + side * (radius + Next(random, 0.12f, 0.18f)), y + Next(random, -0.06f, 0.1f), Next(random, 0.08f, 0.11f), random);
                    if (halos++ < 8)
                        HaloAt(glow, bud + c, 0.12f, magicHalo);
                }
            }

            // ---- amber resin dripping from the roots (high on the wall and under the vault) ----
            foreach (var tube in roots)
            {
                if (tube.Level > 1 || random.NextDouble() < 0.4)
                    continue;
                var index = random.Next(tube.Spine.Count / 5, tube.Spine.Count * 4 / 5);
                var p = tube.Spine[index];
                if (p.y < 1.75f)
                    continue;
                var size = Next(random, 0.016f, 0.028f);
                var stretch = Next(random, 1.2f, 2f);
                Gem(drops, p - Vector3.up * (tube.Radii[index] * 0.7f + size * 0.6f), size, stretch, random.Next(), 1.1f);
            }

            // ---- ferns out of the earth pockets, clear of the roots and of the stations' way round ----
            var fern = S.Plant("MadrigueraHelecho", "#3E5E34", "#98B862", "#7E9E50", 0.28f, "#D2E8A0", 0.6f, wind: 0.02f, leaflets: 11f, cut: 0.36f);
            fern.SetColor("_ShadowTint", new Color(0.62f, 0.66f, 0.55f));
            var frond = PlantMeshFactory.Rosette("Madriguera_Helecho", 7, 8, 0.42f, 0.11f, 0.25f, 55f, -20f, 12);
            var placedFerns = new List<Vector2>();
            for (var tries = 0; tries < 500 && placedFerns.Count < 6; tries++)
            {
                var s = Next(random, g.S0 + 0.3f, g.S1 - 0.3f);
                var y = Next(random, 0.45f, 2.1f);
                var angle = BurrowLayout.RockAngle(s);
                if (BurrowRock.KeepFade(angle, y) < 0.95f || BurrowLayout.MassDepth(angle, y) > 0f || NearRoot(roots, s, y, 0.07f))
                    continue;
                var clear = true;
                foreach (var q in placedFerns)
                    clear &= (q - new Vector2(s, y)).sqrMagnitude > 0.45f * 0.45f;
                var mouth = BurrowLayout.At(BurrowLayout.WallRadius(y) - g.DepthAt(s, y) - 0.3f, angle, y);
                if (!clear || (y < 1.7f && BurrowRock.InKeepClear(mouth, y)))
                    continue;
                WallFrame(angle, out var along, out var inward);
                var at = BurrowLayout.At(BurrowLayout.WallRadius(y) - g.DepthAt(s, y) + 0.02f, angle, y);
                var go = S.Spawn(root, "HelechoGrieta", frond, fern, at,
                    Quaternion.LookRotation(along, (Vector3.up * 0.55f + inward).normalized) * Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), 0.38f + 0.2f * (float)random.NextDouble());
                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                placedFerns.Add(new Vector2(s, y));
            }

            // ---- little honey mushrooms on the moss ----
            var mushroom = PlantMeshFactory.Lathe("Madriguera_SetaGrieta", new[]
            {
                new Vector2(0f, 0f), new Vector2(0.011f, 0f), new Vector2(0.009f, 0.045f), new Vector2(0.034f, 0.04f), new Vector2(0.03f, 0.058f),
                new Vector2(0.016f, 0.07f), new Vector2(0f, 0.073f),
            }, 12);
            foreach (var foot in shrooms)
            {
                var angle = Mathf.Atan2(foot.z - c.z, foot.x - c.x) * Mathf.Rad2Deg;
                WallFrame(angle, out var along, out var inward);
                var count = random.Next(2, 4);
                for (var m = 0; m < count; m++)
                {
                    var go = S.Spawn(root, "SetaGrieta", mushroom, _burrowBell, foot + along * ((m - 1) * 0.035f) - inward * (0.01f * m),
                        Quaternion.Euler(((float)random.NextDouble() - 0.5f) * 25f, (float)random.NextDouble() * 360f, ((float)random.NextDouble() - 0.5f) * 25f),
                        0.6f + 0.5f * (float)random.NextDouble() - m * 0.12f);
                    go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            void Put(Transform parent, string name, MeshBuilder b, Material material)
            {
                if (b.Vertices.Count == 0)
                    return;
                Painted(S.Spawn(parent, name, PlantMeshFactory.Save(b.ToMesh($"Madriguera_{name}{bay}")), material, c, Quaternion.identity, 1f));
            }

            Put(root, "MusgoCojines", moss, mossMat);
            Put(root, "Ataduras", vines, vineMat);
            Put(root, "MagiaRaiz", magic, magicMat);
            Put(glow, "GotasAmbar", drops, _amberMat);

            // ---- spores drifting in front of the wall, catching the light ----
            var (from, to) = BurrowRoots.Bays[bay];
            var air = new GameObject("Esporas").transform;
            air.SetParent(glow, false);
            air.position = BurrowLayout.At(BurrowLayout.InnerRadius - 0.45f, (from + to) / 2f, 1.5f);
            S.Particles(air, "Esporas", Vector3.zero, "#C8F08A", "#FFE9A0", new Vector2(0.006f, 0.014f), new Vector2(0.01f, 0.04f), new Vector2(4f, 7f), -0.002f, 4f,
                ParticleSystemShapeType.Sphere, 1.1f, 0f, Vector3.one, 0.15f, 30, additive: true, glow: 1.3f);
        }

        /// <summary>True when (s, y) on the wall is within <paramref name="margin"/> of a root's side.</summary>
        private static bool NearRoot(List<RootTube> roots, float s, float y, float margin)
        {
            foreach (var tube in roots)
            foreach (var w in tube.Wall)
                if (new Vector2(w.x - s, w.y - y).sqrMagnitude < (w.w + margin) * (w.w + margin))
                    return true;
            return false;
        }

        /// <summary>
        /// A green vine bound round a root (2.5 turns over about 0.25 m, its ends sinking into the earth behind the root), with
        /// three glowing buds on its front. Returns the middle bud (relative to Centre).
        /// </summary>
        private static Vector3 Binding(MeshBuilder vines, MeshBuilder magic, RootTube tube, int index, float radius, System.Random random)
        {
            var c = BurrowLayout.Centre;
            var spine = new List<Vector3>();
            var radii = new List<float>();
            var buds = new List<Vector3>();
            const int steps = 48;
            var turns = 2.5f;
            var phase = (float)random.NextDouble() * Mathf.PI * 2f;
            var sideExtent = (tube.Twisted ? 1.18f : 1.0f) * radius + 0.008f;
            var frontExtent = (tube.Twisted ? 0.7f : 0.78f) * radius + 0.008f;
            for (var k = 0; k <= steps; k++)
            {
                var u = k / (float)steps;
                var f = index - 3 + u * 6f;
                var i0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, tube.Spine.Count - 2);
                var axis = Vector3.Lerp(tube.Spine[i0], tube.Spine[i0 + 1], f - i0);
                var tangent = (tube.Spine[i0 + 1] - tube.Spine[i0]).normalized;
                var world = axis + c;
                WallFrame(Mathf.Atan2(world.z - c.z, world.x - c.x) * Mathf.Rad2Deg, out _, out var inward);
                var side = Vector3.Cross(tangent, inward).normalized;
                var front = (inward - tangent * Vector3.Dot(inward, tangent)).normalized;
                var theta = u * turns * Mathf.PI * 2f + phase;
                var p = axis + side * (Mathf.Cos(theta) * sideExtent) + front * (Mathf.Sin(theta) * frontExtent);
                spine.Add(p);
                radii.Add(Mathf.Lerp(0.004f, 0.007f, Mathf.Sin(u * Mathf.PI)));
                if (Mathf.Sin(theta) > 0.85f && buds.Count < 2 && (buds.Count == 0 || (buds[^1] - p).sqrMagnitude > 0.08f * 0.08f))
                    buds.Add(p + front * 0.009f);
            }

            var built = PlantMeshFactory.TubeBuilder(spine, radii, 5);
            var offset = vines.Vertices.Count;
            for (var i = 0; i < built.Vertices.Count; i++)
                vines.Add(built.Vertices[i], new Vector2(0f, 0.5f + 0.5f * built.Uvs[i].y), Color.white);
            foreach (var t in built.Triangles)
                vines.Triangles.Add(t + offset);
            foreach (var b in buds)
                Blob(magic, b, Vector3.one * 0.013f, Color.white);
            return buds.Count > 0 ? buds[buds.Count / 2] : spine[steps / 2];
        }

        /// <summary>A glowing spiral seal pressed into the earth at (s, y): one and a half turns, a dot at its heart.</summary>
        private static void Seal(MeshBuilder magic, SculptGrid g, float s, float y, float size, System.Random random)
        {
            var angle = BurrowLayout.RockAngle(s);
            if (s < g.S0 + 0.1f || s > g.S1 - 0.1f || BurrowRock.KeepFade(angle, y) < 0.95f || BurrowLayout.MassDepth(angle, y) > 0f)
                return;
            var spine = new List<Vector3>();
            var radii = new List<float>();
            var turn = random.NextDouble() < 0.5 ? -1f : 1f;
            const int steps = 40;
            for (var k = 0; k <= steps; k++)
            {
                var u = k / (float)steps;
                var theta = u * Mathf.PI * 3f;
                var r = size * (0.15f + 0.85f * u);
                var ps = s + Mathf.Cos(theta * turn) * r;
                var py = y + Mathf.Sin(theta * turn) * r;
                spine.Add(WallPoint(ps, py, g.DepthAt(ps, py) + 0.004f));
                radii.Add(0.0035f);
            }

            var built = PlantMeshFactory.TubeBuilder(spine, radii, 4);
            var offset = magic.Vertices.Count;
            for (var i = 0; i < built.Vertices.Count; i++)
                magic.Add(built.Vertices[i], built.Uvs[i], Color.white);
            foreach (var t in built.Triangles)
                magic.Triangles.Add(t + offset);
            Blob(magic, WallPoint(s, y, g.DepthAt(s, y) + 0.006f), Vector3.one * 0.009f, Color.white);
        }

        // ------------------------------------------------------------------ the earth

        /// <summary>
        /// The earth between the roots, on the bay's grid: soft pillows and leaning strata scaled into the collision envelope
        /// (BurrowRock.Fit), packed up around each root so it sits half buried, flat at the props' patches. Painted per vertex:
        /// the stratum's tone in three values from the raking light, an inked line under each stratum and along every root, the
        /// foot darker and damp, and the baked light.
        /// </summary>
        private static MeshBuilder EarthWall(int bay, SculptGrid g, List<RootTube> roots, (Vector3 at, float radius, Color tint)[] lights, out Texture2D map)
        {
            var count = (g.Columns + 1) * (g.Rows + 1);
            var hug = new float[count];
            for (var i = 0; i < count; i++)
                hug[i] = float.MinValue;

            // Rasterise the roots' runs down the wall: the earth rises to a little above each root's axis beside it.
            foreach (var tube in roots)
            foreach (var w in tube.Wall)
            {
                var (s, y, centre, radius) = (w.x, w.y, w.z, w.w);
                if (radius < 0.04f)
                    continue;
                var reach = radius + 0.06f + 1.1f * radius;
                var i0 = Mathf.Max(0, Mathf.FloorToInt((s - reach - g.S0) / (g.S1 - g.S0) * g.Columns));
                var i1 = Mathf.Min(g.Columns, Mathf.CeilToInt((s + reach - g.S0) / (g.S1 - g.S0) * g.Columns));
                var j0 = Mathf.Max(0, Mathf.FloorToInt((y - reach) / g.Top * g.Rows));
                var j1 = Mathf.Min(g.Rows, Mathf.CeilToInt((y + reach) / g.Top * g.Rows));
                for (var j = j0; j <= j1; j++)
                for (var i = i0; i <= i1; i++)
                {
                    var index = g.Index(i, j);
                    var d = new Vector2(g.SAt(i) - s, g.YAt(j) - y).magnitude;
                    var shoulder = centre + 0.3f * radius;
                    var target = d < radius ? shoulder : shoulder - (shoulder - BurrowRock.Floor) * Mathf.SmoothStep(0f, 1f, (d - radius) / (0.06f + 1.1f * radius));
                    // Under the eaves the roots stand off the wall as ribs: the earth stays back and lets them arch free.
                    target = Mathf.Min(target, Mathf.Lerp(float.MaxValue / 4f, BurrowRock.Floor + 0.04f + 0.5f * radius, Mathf.SmoothStep(0f, 1f, (g.YAt(j) - 1.5f) / 0.4f)));
                    hug[index] = Mathf.Max(hug[index], target);
                }
            }

            // The depth field.
            var depth = new float[count];
            for (var j = 0; j <= g.Rows; j++)
            for (var i = 0; i <= g.Columns; i++)
            {
                var index = g.Index(i, j);
                var s = g.SAt(i);
                var y = g.YAt(j);
                var raw = EarthRelief(s, y, out _, out _);
                var d = BurrowRock.Fit(g, s, y, raw);
                if (hug[index] > d)
                    d = Mathf.Min(hug[index], g.EnvelopeAt(s, y) - 0.015f);
                d = Mathf.Max(d, BurrowRock.Floor);
                var angle = BurrowLayout.RockAngle(s);
                d = Mathf.Lerp(BurrowLayout.RockInset, d, BurrowRock.KeepFade(angle, y));
                depth[index] = d;
                g.Depth[index] = d;
                g.Hidden[index] = BurrowLayout.InFireMouth(angle, y) || BurrowLayout.MassDepth(angle, y) > d + 0.08f;
                g.Points[index] = WallPoint(s, y, d);
            }

            // Normals of the earth in the wall's frame (x along, y up, z into the room), per grid vertex, for the painted values.
            var normals = new Vector3[count];
            var step = (g.S1 - g.S0) / g.Columns;
            for (var j = 0; j <= g.Rows; j++)
            for (var i = 0; i <= g.Columns; i++)
            {
                var ds = (depth[g.Index(Mathf.Min(i + 1, g.Columns), j)] - depth[g.Index(Mathf.Max(i - 1, 0), j)]) / (2f * step);
                var dy = (depth[g.Index(i, Mathf.Min(j + 1, g.Rows))] - depth[g.Index(i, Mathf.Max(j - 1, 0))]) / (2f * g.Top / g.Rows);
                normals[g.Index(i, j)] = new Vector3(-ds, -dy, 1f).normalized;
            }

            var b = new MeshBuilder();
            for (var j = 0; j <= g.Rows; j++)
            for (var i = 0; i <= g.Columns; i++)
                b.Add(g.Points[g.Index(i, j)], new Vector2(i / (float)g.Columns, j / (float)g.Rows), Color.white);
            map = EarthMap(bay, g, roots, depth, normals, lights);

            for (var j = 0; j < g.Rows; j++)
            for (var i = 0; i < g.Columns; i++)
            {
                var a = g.Index(i, j);
                var e = g.Index(i + 1, j);
                var f = g.Index(i + 1, j + 1);
                var h = g.Index(i, j + 1);
                if (g.Hidden[a] || g.Hidden[e] || g.Hidden[f] || g.Hidden[h])
                    continue;
                EarthQuad(b, a, e, f, h);
            }

            return b;
        }

        /// <summary>
        /// The earth's colour map (u along the bay, v up to the grid's top, about 2 mm a pixel): the stratum's tone in three values
        /// from the raking light (normals interpolated, so the value edges are smooth curves), an inked line under each stratum and
        /// along every root where it sinks in, a few pebbles, the foot damp and darker, and the baked light.
        /// </summary>
        private static Texture2D EarthMap(int bay, SculptGrid g, List<RootTube> roots, float[] depth, Vector3[] normals, (Vector3 at, float radius, Color tint)[] lights)
        {
            // Where each root meets the earth (1 cm cells): distance to the line where the earth's shoulder cuts the root.
            const float cell = 0.005f;
            var cols = Mathf.CeilToInt((g.S1 - g.S0) / cell) + 1;
            var rows = Mathf.CeilToInt(g.Top / cell) + 1;
            var contact = new float[cols * rows];
            for (var i = 0; i < contact.Length; i++)
                contact[i] = float.MaxValue;
            foreach (var tube in roots)
                for (var k = 1; k < tube.Wall.Count; k++)
                {
                    var a = new Vector2(tube.Wall[k - 1].x, tube.Wall[k - 1].y);
                    var e = new Vector2(tube.Wall[k].x, tube.Wall[k].y);
                    var radius = Mathf.Max(tube.Wall[k - 1].w, tube.Wall[k].w);
                    var reach = radius + 0.03f;
                    var i0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, e.x) - reach - g.S0) / cell));
                    var i1 = Mathf.Min(cols - 1, Mathf.CeilToInt((Mathf.Max(a.x, e.x) + reach - g.S0) / cell));
                    var j0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, e.y) - reach) / cell));
                    var j1 = Mathf.Min(rows - 1, Mathf.CeilToInt((Mathf.Max(a.y, e.y) + reach) / cell));
                    var ab = e - a;
                    for (var j = j0; j <= j1; j++)
                    for (var i = i0; i <= i1; i++)
                    {
                        var p = new Vector2(g.S0 + i * cell, j * cell);
                        var t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                        var r = Mathf.Lerp(tube.Wall[k - 1].w, tube.Wall[k].w, t);
                        var d = Vector2.Distance(p, a + ab * t);
                        var index = j * cols + i;
                        contact[index] = Mathf.Min(contact[index], Mathf.Abs(d - r * 0.95f) - Mathf.Min(0.011f, 0.003f + 0.2f * r));
                    }
                }

            // The root hairs (2.5 mm cells): distance to the nearest stroke, less its width.
            var hairCols = Mathf.CeilToInt((g.S1 - g.S0) / HairCell) + 1;
            var hairRows = Mathf.CeilToInt(g.Top / HairCell) + 1;
            var hairs = new float[hairCols * hairRows];
            for (var i = 0; i < hairs.Length; i++)
                hairs[i] = float.MaxValue;
            foreach (var (a, e, width) in _hairs)
            {
                var i0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, e.x) - 0.006f - g.S0) / HairCell));
                var i1 = Mathf.Min(hairCols - 1, Mathf.CeilToInt((Mathf.Max(a.x, e.x) + 0.006f - g.S0) / HairCell));
                var j0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, e.y) - 0.006f) / HairCell));
                var j1 = Mathf.Min(hairRows - 1, Mathf.CeilToInt((Mathf.Max(a.y, e.y) + 0.006f) / HairCell));
                var ab = e - a;
                for (var j = j0; j <= j1; j++)
                for (var i = i0; i <= i1; i++)
                {
                    var p = new Vector2(g.S0 + i * HairCell, j * HairCell);
                    var t = ab.sqrMagnitude > 1e-10f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                    var index = j * hairCols + i;
                    hairs[index] = Mathf.Min(hairs[index], Vector2.Distance(p, a + ab * t) - width);
                }
            }

            var c = BurrowLayout.Centre;
            var toLight = BurrowLayout.RockLight;
            const int size = 2048;
            return BakeTexture($"MadrigueraTierraPared{bay}", size, size, (u, v) =>
            {
                var s = Mathf.Lerp(g.S0, g.S1, u);
                var y = v * g.Top;
                var fu = u * g.Columns;
                var fv = v * g.Rows;
                var i = Mathf.Min((int)fu, g.Columns - 1);
                var j = Mathf.Min((int)fv, g.Rows - 1);
                fu -= i;
                fv -= j;
                var n = Vector3.Lerp(Vector3.Lerp(normals[g.Index(i, j)], normals[g.Index(i + 1, j)], fu),
                    Vector3.Lerp(normals[g.Index(i, j + 1)], normals[g.Index(i + 1, j + 1)], fu), fv).normalized;
                var d = Mathf.Lerp(Mathf.Lerp(depth[g.Index(i, j)], depth[g.Index(i + 1, j)], fu), Mathf.Lerp(depth[g.Index(i, j + 1)], depth[g.Index(i + 1, j + 1)], fu), fv);
                EarthRelief(s, y, out var layer, out _);
                var lambert = Vector3.Dot(n, toLight);
                var band = lambert > 0.74f ? 2 : lambert > 0.42f ? 1 : 0;
                var basis = EarthTones[layer % EarthTones.Length];
                basis *= 0.97f + 0.06f * Mathf.PerlinNoise(s * 2f + 7f, y * 2f + 3f);
                var colour = band == 2 ? basis * 1.1f : band == 1 ? basis * 0.84f : basis * 0.58f * EarthShadowTint;
                // Pebbles in the earth: pale, an inked edge, lit on top.
                const float pebbleCell = 0.16f;
                var gx = Mathf.Floor(s / pebbleCell);
                var gy = Mathf.Floor(y / pebbleCell);
                if (BurrowRock.Hash(gx * 1.7f + 3f, gy * 0.9f + 11f) < 0.1f)
                {
                    var site = new Vector2((gx + 0.25f + 0.5f * BurrowRock.Hash(gx, gy + 5f)) * pebbleCell, (gy + 0.25f + 0.5f * BurrowRock.Hash(gy, gx + 2f)) * pebbleCell);
                    var radius = 0.014f + 0.02f * BurrowRock.Hash(gx + 4f, gy);
                    var offset = new Vector2(s, y) - site;
                    offset.x *= 0.8f;
                    var dist = offset.magnitude;
                    if (dist < radius + 0.004f)
                        colour = dist > radius ? EarthInk : offset.y > radius * 0.3f ? EarthTones[2] * 1.15f : EarthTones[2] * 0.9f;
                }

                // The ink where the earth meets a root (bilinear, so the line is smooth).
                var cu = Mathf.Clamp((s - g.S0) / cell, 0f, cols - 1.001f);
                var cv = Mathf.Clamp(y / cell, 0f, rows - 1.001f);
                var ci = (int)cu;
                var cj = (int)cv;
                cu -= ci;
                cv -= cj;
                var line = Mathf.Lerp(Mathf.Lerp(contact[cj * cols + ci], contact[cj * cols + ci + 1], cu), Mathf.Lerp(contact[(cj + 1) * cols + ci], contact[(cj + 1) * cols + ci + 1], cu), cv);
                // Moss patches painted on the earth: more near the floor (damp) and along the roots, which it binds to the earth.
                var near = Mathf.Clamp01(1f - (line + 0.011f) / 0.08f);
                var mossy = Mathf.PerlinNoise(s * 1.6f + 40f, y * 1.6f + 12f) * 0.75f + Mathf.PerlinNoise(s * 5f + 3f, y * 5f + 8f) * 0.25f
                            + 0.22f * near + 0.18f * Mathf.Clamp01(1f - y / 0.9f);
                if (mossy > 0.7f)
                    colour = mossy < 0.715f ? S.Hex("#2E4A2A") : band == 2 ? MossLit : band == 1 ? MossMid : MossShade;
                if (line < 0f)
                    colour = Color.Lerp(colour, EarthInk, 0.88f);
                // Root hairs: fine dark strokes, the last level of the branching.
                var hu = Mathf.Clamp((s - g.S0) / HairCell, 0f, hairCols - 1.001f);
                var hv = Mathf.Clamp(y / HairCell, 0f, hairRows - 1.001f);
                var hi = (int)hu;
                var hj = (int)hv;
                hu -= hi;
                hv -= hj;
                var hair = Mathf.Lerp(Mathf.Lerp(hairs[hj * hairCols + hi], hairs[hj * hairCols + hi + 1], hu), Mathf.Lerp(hairs[(hj + 1) * hairCols + hi], hairs[(hj + 1) * hairCols + hi + 1], hu), hv);
                if (hair < 0f)
                    colour = Color.Lerp(colour, RootHair, 0.85f);
                var damp = Mathf.Clamp01((0.16f + 0.06f * Mathf.PerlinNoise(s * 3f, 1.7f) - y) / 0.12f);
                colour = Color.Lerp(colour, EarthTones[3] * 0.7f, damp * 0.8f);
                var world = WallPoint(s, y, d) + c;
                return Shade(colour * BakedLightAt(world, lights) / AverageBakedLight, 1f);
            }, TextureWrapMode.Clamp);
        }

        /// <summary>A quad of the earth with its front face into the room (the plant shader lights both, but the normals matter).</summary>
        private static void EarthQuad(MeshBuilder b, int a, int e, int f, int h)
        {
            var pa = b.Vertices[a];
            var normal = Vector3.Cross(b.Vertices[e] - pa, b.Vertices[h] - pa);
            var inward = -new Vector3(pa.x, 0f, pa.z);
            if (Vector3.Dot(normal, inward) >= 0f)
                b.Quad(a, e, f, h);
            else
                b.Quad(a, h, f, e);
        }

        /// <summary>
        /// The earth's relief (metres above the shallowest, before fitting): soft pillows, and strata 0.22-0.42 m thick that lean
        /// out a little going up and step back at the next one. Returns the stratum and how far below its top edge a point is.
        /// </summary>
        private static float EarthRelief(float s, float y, out int layer, out float lip)
        {
            // Big soft clumps of packed earth (0.6-0.9 m), a gentler swell inside each: shapes, not noise.
            var pillow = Mathf.PerlinNoise(s * 1.1f + 11f, y * 1.25f + 4f) * 0.15f + Mathf.PerlinNoise(s * 2.6f + 2f, y * 2.8f + 9f) * 0.03f;
            // Colour strata only (no step, no ink): broad wavy bands about 0.55 m tall.
            var wave = 0.12f * (Mathf.PerlinNoise(s * 0.7f + 5f, 3.3f) - 0.5f) + 0.04f * Mathf.Sin(s * 2.3f);
            var k = Mathf.FloorToInt((y + wave) / 0.55f);
            layer = Mathf.Abs(k * 7 + Mathf.FloorToInt(BurrowRock.Hash(k, 3f) * 5f));
            lip = 1f;
            return pillow;
        }

        /// <summary>
        /// The earth on the vault over the bay, from the knot out to the wall: shallow lumps hanging from the cap's underside,
        /// flush at its ragged edges; darker than the walls, warm toward the amber.
        /// </summary>
        private static MeshBuilder EarthCeiling(int bay, float from, float to, (Vector3 at, float radius, Color tint)[] lights)
        {
            var b = new MeshBuilder();
            var c = BurrowLayout.Centre;
            const int rings = 60;
            const int across = 70;
            var inner = BurrowRoots.KnotRadius - 0.05f;
            var outer = CeilingEdge + 0.01f;
            for (var j = 0; j <= rings; j++)
            {
                var r = Mathf.Lerp(inner, outer, j / (float)rings);
                var a0 = from + 1.5f * Mathf.PerlinNoise(r * 1.3f + bay, 2f);
                var a1 = to - 1.5f * Mathf.PerlinNoise(r * 1.3f + bay, 7f);
                for (var i = 0; i <= across; i++)
                {
                    var u = i / (float)across;
                    var angle = Mathf.Lerp(a0, a1, u);
                    var arc = angle * Mathf.Deg2Rad * r;
                    var edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) * 8f) * Mathf.SmoothStep(0f, 1f, (outer - r) / 0.25f);
                    var lump = (0.012f + 0.04f * Mathf.PerlinNoise(arc * 2.2f + 3f, r * 2.2f)) * edge;
                    var p = BurrowLayout.At(r, angle, CeilingHeight(r) - 0.006f - lump) - c;
                    var basis = EarthTones[(int)(Mathf.PerlinNoise(arc * 0.8f, r * 0.8f + 5f) * 5f) % 5] * 0.82f;
                    // Lumps read by value: their crowns (lowest) lighter, the hollows between in warm shade.
                    var value = lump > 0.034f * edge ? 1.05f : lump > 0.022f * edge ? 0.82f : 0.6f;
                    var colour = basis * value;
                    if (value < 0.7f)
                        colour *= EarthShadowTint;
                    colour = colour.linear * (BakedLightAt(p + c, lights) / AverageBakedLight);
                    colour.a = 1f;
                    b.Add(p, new Vector2(u, j / (float)rings), colour);
                }
            }

            var row = across + 1;
            for (var j = 0; j < rings; j++)
            for (var i = 0; i < across; i++)
            {
                var a = j * row + i;
                // Front face down, into the room.
                var n = Vector3.Cross(b.Vertices[a + 1] - b.Vertices[a], b.Vertices[a + row] - b.Vertices[a]);
                if (n.y < 0f)
                    b.Quad(a, a + 1, a + row + 1, a + row);
                else
                    b.Quad(a, a + row, a + row + 1, a + 1);
            }

            return b;
        }

        // ------------------------------------------------------------------ the amber

        /// <summary>
        /// The big cluster of amber where the roots knot: three or four globes, a crowd of smaller stones and resin drips hanging
        /// under them, all faceted (three values per facet) and glowing; one wide soft halo, two small ones, a faint warm pool on
        /// the floor. Never nearer the axis than AmberInner nor lower than AmberLowest (the way out climbs under it).
        /// </summary>
        private static void AmberCluster(Transform glow, int bay, System.Random random)
        {
            var c = BurrowLayout.Centre;
            var centre = AmberCentre(bay);
            var mid = BurrowRoots.MidAngle(bay);
            var b = new MeshBuilder();
            var placed = 0;
            for (var n = 0; n < 600 && placed < 44; n++)
            {
                var big = placed < 7;
                var drip = placed >= 24;
                var radius = big ? Next(random, 0.22f, 0.32f) : drip ? Next(random, 0.04f, 0.08f) : Next(random, 0.09f, 0.16f);
                var stretch = big ? Next(random, 0f, 0.2f) : drip ? Next(random, 1.2f, 2.2f) : Next(random, 0.1f, 0.5f);
                var r = BurrowRoots.AmberRadius + (big ? Next(random, -0.2f, 0.25f) : Next(random, -0.4f, 0.55f));
                var angle = mid + (big ? Next(random, -11f, 11f) : Next(random, -17f, 17f));
                if (r - radius < BurrowRoots.AmberInner)
                    continue;
                var ceiling = CeilingHeight(r);
                var y = ceiling - radius * (big ? 0.3f : drip ? Next(random, 1.0f, 2.0f) : Next(random, 0.5f, 1.2f));
                if (y - radius * (1f + stretch) < BurrowRoots.AmberLowest)
                    continue;
                Gem(b, BurrowLayout.At(r, angle, y) - c, radius, stretch, random.Next(), big ? 1.1f : drip ? 1.2f : 0.95f);
                placed++;
            }

            var cluster = S.Spawn(glow, "Ambar", PlantMeshFactory.Save(b.ToMesh($"Madriguera_AmbarTecho{bay}")), _amberMat, c, Quaternion.identity, 1f);
            Painted(cluster);
            // A soft halo (dimmer than the mushrooms'): the amber is a faint glow over the room, not a lamp.
            var halo = HaloMaterial("M2_HaloAmbarTecho", new Color(0.42f, 0.2f, 0.04f, 1f));
            HaloAt(glow, centre + Vector3.down * 0.12f, 0.5f, halo);
            HaloAt(glow, BurrowLayout.At(BurrowRoots.AmberRadius + 0.35f, mid - 8f, centre.y - 0.15f), 0.3f, halo);
            HaloAt(glow, BurrowLayout.At(BurrowRoots.AmberRadius - 0.1f, mid + 9f, centre.y - 0.2f), 0.26f, halo);
            FloorPool(glow, BurrowLayout.At(BurrowRoots.AmberRadius + 0.5f, mid, 0.047f), 2.2f, _poolAmberCeiling);
            foreach (var renderer in glow.GetComponentsInChildren<MeshRenderer>())
                renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>One faceted amber stone (flat facets, each its own value): a rounded gem, drawn out downward into a drip.</summary>
        private static void Gem(MeshBuilder b, Vector3 centre, float radius, float stretch, int seed, float bright)
        {
            const int lon = 7;
            const int lat = 6;
            var random = new System.Random(seed);
            var twist = (float)random.NextDouble() * Mathf.PI * 2f;
            var points = new Vector3[(lat + 1) * lon];
            for (var k = 0; k <= lat; k++)
            {
                var phi = k / (float)lat * Mathf.PI;
                var up = Mathf.Cos(phi);
                var rho = Mathf.Sin(phi);
                var y = up >= 0f ? up * 0.85f : up * (1f + stretch);
                if (up < 0f)
                    rho *= Mathf.Lerp(1f, 0.45f, -up * stretch / (1f + stretch));
                for (var i = 0; i < lon; i++)
                {
                    var a = (i + (k % 2) * 0.5f) / lon * Mathf.PI * 2f + twist;
                    var jitter = 1f + 0.14f * ((float)random.NextDouble() - 0.5f);
                    points[k * lon + i] = centre + new Vector3(Mathf.Cos(a) * rho * jitter, y, Mathf.Sin(a) * rho * jitter) * radius;
                }
            }

            var toLight = new Vector3(0.3f, -0.55f, 0.4f).normalized;
            void Facet(Vector3 p0, Vector3 p1, Vector3 p2)
            {
                var normal = Vector3.Cross(p1 - p0, p2 - p0);
                if (normal.sqrMagnitude < 1e-12f)
                    return;
                var mid = (p0 + p1 + p2) / 3f;
                if (Vector3.Dot(normal, mid - centre) < 0f)
                {
                    (p1, p2) = (p2, p1);
                    normal = -normal;
                }

                normal.Normalize();
                // The glow comes from inside: the facets looking down (into the room) the brightest, three values in all.
                var lambert = Vector3.Dot(normal, toLight);
                var tone = normal.y < -0.6f ? AmberCore : lambert > 0.3f ? AmberLit : lambert > -0.2f ? AmberMid : AmberDark;
                var colour = (tone * bright).linear;
                colour.a = 1f;
                var k0 = b.Vertices.Count;
                b.Add(p0, new Vector2(0f, 1f), colour);
                b.Add(p1, new Vector2(0f, 1f), colour);
                b.Add(p2, new Vector2(0f, 1f), colour);
                b.Tri(k0, k0 + 1, k0 + 2);
            }

            for (var k = 0; k < lat; k++)
            for (var i = 0; i < lon; i++)
            {
                var a = points[k * lon + i];
                var e = points[k * lon + (i + 1) % lon];
                var f = points[(k + 1) * lon + (i + 1) % lon];
                var h = points[(k + 1) * lon + i];
                Facet(a, h, f);
                Facet(a, f, e);
            }
        }

        // ------------------------------------------------------------------ the mud floor

        /// <summary>The floor's colour map becomes stylized mud (the whole floor: a ring cut at the bay would read as a seam).</summary>
        private static void MudFloor(Transform house)
        {
            var floor = house.Find("Suelo");
            if (floor == null)
                return;
            const float size = 6.4f * BurrowLayout.Plan;
            floor.GetComponent<MeshRenderer>().sharedMaterial = PaintedMat("MadrigueraSueloBarro", MudFloorMap(size));
        }

        /// <summary>
        /// Stylized mud (u, v over the floor, size metres): three mud values in big soft patches, dark wet puddles with a light
        /// crust rim and a glint, scattered spots (dark dots, pale pebbles with an inked edge), the foot of the wall darker, and
        /// the baked light (the old floor's shading toward the wall kept).
        /// </summary>
        private static Texture2D MudFloorMap(float size)
        {
            var lights = RootLights();
            var mudLight = S.Hex("#A8784A");
            var mudMid = S.Hex("#946540");
            var mudDark = S.Hex("#7C5234");
            var wet = S.Hex("#5A3722");
            var crust = S.Hex("#BE8C58");
            var glint = S.Hex("#E6C08A");
            var dot = S.Hex("#4C2E1C");
            var pebble = S.Hex("#CFA670");
            var ink = S.Hex("#33211A");
            var toLight = new Vector2(-0.6f, 0.8f);
            const float cell = 0.13f;
            return BakeTexture("MadrigueraSueloBarro", 2048, 2048, (u, v) =>
            {
                var x = (u - 0.5f) * size;
                var z = (v - 0.5f) * size;
                var point = new Vector2(x, z);
                var r = point.magnitude;
                var m = Mathf.PerlinNoise(x * 0.55f + 13f, z * 0.55f + 7f) * 0.65f + Mathf.PerlinNoise(x * 1.8f + 3f, z * 1.8f + 21f) * 0.35f;
                var colour = m > 0.55f ? mudLight : m > 0.42f ? mudMid : mudDark;

                // Puddles of wet mud: a light crust round them, a glint inside on the light's side.
                float Wet(Vector2 q) => Mathf.PerlinNoise(q.x * 0.5f + 71f, q.y * 0.5f + 33f) * 0.85f + Mathf.PerlinNoise(q.x * 2.6f + 9f, q.y * 2.6f + 4f) * 0.15f;
                var w = Wet(point);
                if (w > 0.63f)
                {
                    colour = wet;
                    if (Wet(point + toLight * 0.05f) < 0.63f && Wet(point + toLight * 0.09f) < 0.63f)
                        colour = Color.Lerp(wet, glint, 0.65f);
                }
                else if (w > 0.605f)
                {
                    colour = crust;
                }

                // Spots: one per jittered cell at most.
                var gx = Mathf.Floor(x / cell);
                var gz = Mathf.Floor(z / cell);
                for (var dz = -1; dz <= 1; dz++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    var cx = gx + dx;
                    var cz = gz + dz;
                    var kind = BurrowRock.Hash(cx * 1.3f + 7f, cz * 0.7f + 2f);
                    if (kind > 0.62f)
                        continue;
                    var site = new Vector2((cx + 0.2f + BurrowRock.Hash(cx, cz) * 0.6f) * cell, (cz + 0.2f + BurrowRock.Hash(cz + 3f, cx) * 0.6f) * cell);
                    var size2 = 0.006f + 0.016f * BurrowRock.Hash(cx + 9f, cz + 1f);
                    var d = (point - site).magnitude;
                    if (kind < 0.42f)
                    {
                        if (d < size2)
                            colour = Color.Lerp(colour, dot, 0.75f);
                    }
                    else if (d < size2 * 1.25f)
                    {
                        colour = d > size2 ? ink : Vector2.Dot((point - site).normalized, toLight) > 0.3f ? Color.Lerp(pebble, Color.white, 0.25f) : pebble;
                    }
                }

                // The foot of the wall: damp and darker.
                colour = Color.Lerp(colour, mudDark * 0.8f, Mathf.Clamp01((r - (BurrowLayout.InnerRadius - 0.45f)) / 0.35f) * 0.7f);
                var world = BurrowLayout.Centre + new Vector3(x, 0.02f, z);
                var shade = 1f - 0.2f * Mathf.Clamp01((r - 2.6f * BurrowLayout.Plan) / (0.4f * BurrowLayout.Plan));
                return Shade(colour * BakedLightAt(world, lights) / AverageBakedLight, shade);
            }, TextureWrapMode.Clamp);
        }

        /// <summary>Rebuilds only the root bays in the open Alturas scene (the rest of the burrow must already be built without the rock bays).</summary>
        internal static string RebuildRootBays()
        {
            var house = GameObject.Find("Madriguera");
            if (house == null)
                return "no Madriguera in the open scene";
            foreach (var name in new[] { "RaicesTierra", "AmbarTecho" })
            {
                var old = house.transform.Find(name);
                if (old != null)
                    Object.DestroyImmediate(old.gameObject);
            }

            BurrowMaterials();
            RootBays(house.transform);
            RemoveHoneyClusters(house.transform);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(house.scene);
            EditorSceneManager.SaveScene(house.scene);
            return "ok";
        }
    }

    internal static partial class AlturasDressing
    {
        /// <summary>Removes the old honey clusters (and their halo and pool) hanging over a root bay, as BurrowLights now skips them.</summary>
        private static void RemoveHoneyClusters(Transform house)
        {
            var lights = house.Find("LucesSetas");
            if (lights == null)
                return;
            foreach (var angle in HoneyClusterAngles)
            {
                if (!BurrowRoots.Covers(angle))
                    continue;
                var at = BurrowLayout.At(HoneyClusterRadius, angle, 0f);
                for (var i = lights.childCount - 1; i >= 0; i--)
                {
                    var child = lights.GetChild(i);
                    var p = child.position;
                    if (child.name is "RacimoMiel" or "Halo" or "CharcoLuz" && new Vector2(p.x - at.x, p.z - at.z).magnitude < 0.3f)
                        Object.DestroyImmediate(child.gameObject);
                }
            }
        }
    }

    /// <summary>Entry points for the command line: rebuild the root bays, check them with raycasts, and a contact sheet.</summary>
    public static class BurrowRootTools
    {
        public static string Rebuild() => AlturasDressing.RebuildRootBays();

        private const string AlturasScene = "Assets/_Project/Scenes/V2/Alturas.unity";

        /// <summary>
        /// One iteration on the shared editor: opens Alturas, rebuilds the root bays, verifies them, renders the sheet, and opens
        /// again whatever scene was open before (another session may be working in it).
        /// </summary>
        public static string Iterate(string sheetPath)
        {
            var previous = SceneManager.GetActiveScene().path;
            if (SceneManager.GetActiveScene().isDirty)
                return $"the open scene {previous} has unsaved changes: not touching it";
            try
            {
                EditorSceneManager.OpenScene(AlturasScene);
                var rebuilt = Rebuild();
                var verify = Verify();
                Sheet(sheetPath);
                return rebuilt + "\n" + verify;
            }
            finally
            {
                if (!string.IsNullOrEmpty(previous) && previous != AlturasScene)
                    EditorSceneManager.OpenScene(previous);
            }
        }

        /// <summary>The same checks as the carved rock (collision, stations, way out) on the root bays, plus the amber's clearance.</summary>
        public static string Verify()
        {
            var report = BurrowSculptTools.Check("RaicesTierra", BurrowRoots.Bays);
            var amber = GameObject.Find("Ambar");
            if (amber == null)
                return report + "no Ambar";
            var lowest = float.MaxValue;
            var inner = float.MaxValue;
            var c = new Vector2(BurrowLayout.Centre.x, BurrowLayout.Centre.z);
            var matrix = amber.transform.localToWorldMatrix;
            foreach (var v in amber.GetComponent<MeshFilter>().sharedMesh.vertices)
            {
                var w = matrix.MultiplyPoint3x4(v);
                lowest = Mathf.Min(lowest, w.y);
                inner = Mathf.Min(inner, Vector2.Distance(new Vector2(w.x, w.z), c));
            }

            return report + $"amber: lowest point {lowest:0.00} m (pillar top {BurrowLayout.PillarTop}, hatch {BurrowLayout.HatchTop}), nearest the axis {inner:0.00} m (pillar cap {BurrowLayout.PillarCapRadius})";
        }

        /// <summary>A contact sheet of the first root bay: the wall, a gnome's eye, along it, the vault and the amber, wide.</summary>
        public static string Sheet(string path)
        {
            var scene = SceneManager.GetActiveScene().path;
            EditorSceneManager.OpenScene(scene);
            Physics.SyncTransforms();
            var (from, to) = BurrowRoots.Bays[0];
            var mid = (from + to) / 2f;
            (Vector3 eye, Vector3 at, float fov)[] views =
            {
                (BurrowLayout.At(2.6f, mid + 16f, 1.95f), BurrowLayout.At(4.6f, from + 8f, 1.1f), 66f),    // the left half, over the stump
                (BurrowLayout.At(2.6f, from + 4f, 1.95f), BurrowLayout.At(4.6f, mid + 10f, 1.1f), 66f),    // the right half, over the stump
                (BurrowLayout.At(1.1f, mid - 6f, 1.7f), BurrowLayout.At(4.6f, mid, 0.8f), 84f),            // wide from the room, the mud floor
                (BurrowLayout.At(2.8f, to + 7f, 1.2f), BurrowLayout.At(1.3f, mid, 3.0f), 70f),            // up to the amber, the roots converging
                (BurrowLayout.At(4.05f, mid + 12f, 0.25f), BurrowLayout.At(4.6f, mid + 3f, 1.3f), 78f),   // a gnome's eye at the foot, looking up
                (BurrowLayout.At(3.3f, mid + 12f, 1.1f), BurrowLayout.At(3.2f, mid - 4f, 2.9f), 80f),      // over the eaves into the vault
            };
            return BurrowSculptTools.Render(path, views);
        }
    }
}
