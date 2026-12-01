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
        internal static readonly (float from, float to)[] Bays = BurrowRock.Bays;

        /// <summary>True over the stump bay, where the amber cluster hangs (the only one; the other bays keep their honey clusters).</summary>
        internal static bool InAmberBay(float angle) =>
            Enabled && Mathf.DeltaAngle(Bays[0].from, angle) >= 0f && Mathf.DeltaAngle(angle, Bays[0].to) >= 0f;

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

        /// <summary>
        /// The wall's hierarchy (design audit, 2026-11-30): one focus (the densest roots, the moss, the seals and the hero bud,
        /// right of the stump, where the camera sees most), two rests of calm earth (only the main roots and their first
        /// branches cross them), and the rest in between.
        /// </summary>
        internal const float FocusAngle = 229f;
        internal const float FocusHalfWidth = 0.75f;
        internal static readonly (float angle, float halfWidth)[] RestZones = { (205f, 0.45f), (215.5f, 0.35f) };

        /// <summary>2 in the focus, 0 in a rest, 1 elsewhere, at s metres along the wall.</summary>
        internal static int Zone(float s)
        {
            var angle = BurrowLayout.RockAngle(s);
            float Metres(float a) => Mathf.Abs(Mathf.DeltaAngle(angle, a)) * Mathf.Deg2Rad * BurrowLayout.InnerRadius;
            if (Metres(FocusAngle) < FocusHalfWidth)
                return 2;
            foreach (var (a, half) in RestZones)
                if (Metres(a) < half)
                    return 0;
            return 1;
        }
    }

    internal static partial class AlturasDressing
    {
        // Earth (sRGB, converted to linear for the vertex colours): ochre strata with a sandy and a dark clay band, warm shadows.
        private static readonly Color[] EarthTones = { S.Hex("#7A4638"), S.Hex("#6E3E34"), S.Hex("#84503C"), S.Hex("#643430"), S.Hex("#744236") };
        // Roots in three clean values (design audit): warm light, burnt mid, a warm plum shadow.
        private static readonly Color RootLit = S.Hex("#C99A68");
        private static readonly Color BarkInk = S.Hex("#3A1E2A");
        private static readonly Color RootMid = S.Hex("#8F5238");
        private static readonly Color RootShadow = S.Hex("#5A2A3A");
        // Moss in three greens, the shade blue-green, and a light rim toward the light.
        private static readonly Color MossLight = S.Hex("#9BC24A");
        private static readonly Color MossMiddle = S.Hex("#4E8A3A");
        private static readonly Color MossDeep = S.Hex("#1F4A3A");
        private static readonly Color MossRim = S.Hex("#C8E070");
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
        /// <summary>The grid of the bay whose roots are being painted (their depth against the earth), null outside RootBay.</summary>
        private static SculptGrid _paintGrid;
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
            /// <summary>Its id in the depth field (-1 off the wall) and its parent's, so its shade ignores its own family.</summary>
            public int Id = -1, ParentId = -1;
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
            RootBayColliders();
            Physics.SyncTransforms();
            // The bays' earth ceilings cover the whole vault (hatch rim to edge, overlapping at the seams): the old painted vault
            // is not drawn, or its gill stripes and lathe rings poke through near the eaves (Bryan 2026-12-01, "aún se ve la malla").
            var oldVault = house.Find("Techo");
            if (oldVault != null && oldVault.TryGetComponent<MeshRenderer>(out var vaultRenderer))
                vaultRenderer.enabled = false;
            RootStones(root, RootLights());
            try
            {
                for (var b = 0; b < BurrowRoots.Bays.Length; b++)
                    RootBay(root, glow, b);
            }
            finally
            {
                RemoveStoneProbes();
            }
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
            _earthShade = null;
            DesignRoots(g, bay, random, roots);
            BakeEarthShade(g);
            _hero = HeroSpot(roots);
            PlaceSeals(g, roots, random);
            PlaceCracks(g, roots, random);

            // ---- the earth between the roots ----
            var earth = EarthWall(bay, g, roots, lights, out var map);
            var wall = S.Spawn(root, "TierraPared", PlantMeshFactory.Save(earth.ToMesh($"Madriguera_TierraPared{bay}")), PaintedMat($"MadrigueraTierraPared{bay}", map), c,
                Quaternion.identity, 1f);
            Painted(wall);
            var ceiling = EarthCeiling(bay, from, to, lights);
            Painted(S.Spawn(root, "TierraTecho", PlantMeshFactory.Save(ceiling.ToMesh($"Madriguera_TierraTecho{bay}")), _rootsMat, c, Quaternion.identity, 1f));

            // ---- the roots ----
            _paintGrid = g;
            var tubes = new MeshBuilder();
            foreach (var tube in roots)
                PaintTube(tubes, tube, lights);
            Painted(S.Spawn(root, "Raices", PlantMeshFactory.Save(tubes.ToMesh($"Madriguera_Raices{bay}")), _rootsMat, c, Quaternion.identity, 1f));
            var hairs = HangingRootlets(roots, random, lights);
            WallRootlets(hairs, g, roots, random, lights);
            Painted(S.Spawn(root, "RaizColgante", PlantMeshFactory.Save(hairs.ToMesh($"Madriguera_RaicillasTecho{bay}")), _rootsMat, c, Quaternion.identity, 1f));

            // ---- the amber where they knot (only over the stump bay) ----
            if (bay == 0)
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

        /// <summary>Where branches leave their parents (s, y): never two within 35 cm (bunches of same-length shoots read as carrots).</summary>
        private static readonly List<Vector2> _births = new();
        /// <summary>Where the main roots reach the floor (s): a flat moss patch is painted at each.</summary>
        private static readonly List<float> _feet = new();

        /// <summary>The finest level that is still a tube (0 the main roots, 1 their branches, 2 the small roots, 3 the rootlets).</summary>
        private const int FinestLevel = 3;

        /// <summary>The mending seals (s, y, radius) of the bay being built: beside the big roots they reinforce, in the focus and the middle zones.</summary>
        private static readonly List<(float s, float y, float size)> _seals = new();

        /// <summary>Cracks in the earth (wall frame), most in the rests: their side that grows moss, and how much.</summary>
        private static readonly List<(Vector2[] points, float side, float moss)> _cracks = new();

        private static void PlaceCracks(SculptGrid g, List<RootTube> roots, System.Random random)
        {
            _cracks.Clear();
            for (var tries = 0; tries < 300 && _cracks.Count < 6; tries++)
            {
                var s = Next(random, g.S0 + 0.25f, g.S1 - 0.25f);
                var y = Next(random, 0.4f, 2.0f);
                var zone = BurrowRoots.Zone(s);
                if ((zone != 0 && _cracks.Count < 4) || BurrowRock.KeepFade(BurrowLayout.RockAngle(s), y) < 0.97f || NearRoot(roots, s, y, 0.05f))
                    continue;
                var length = Next(random, 0.4f, 0.8f);
                var heading = Next(random, -0.9f, 0.9f) + (random.NextDouble() < 0.5 ? 0f : Mathf.PI);
                var points = new Vector2[6];
                points[0] = new Vector2(s, y);
                for (var k = 1; k < points.Length; k++)
                {
                    heading += Next(random, -0.5f, 0.5f);
                    points[k] = points[k - 1] + new Vector2(Mathf.Cos(heading), Mathf.Sin(heading) * 0.6f - 0.3f).normalized * (length / 5f);
                }

                _cracks.Add((points, random.NextDouble() < 0.5 ? -1f : 1f, Next(random, 0.7f, 1.2f)));
            }
        }

        /// <summary>The hero bud's place on the wall (s, y; x &lt; 0 when there is none), chosen with the roots so the earth can glow round it.</summary>
        private static Vector4 _hero = new(-1f, 0f, 0f, 0f);

        private static Vector4 HeroSpot(List<RootTube> roots)
        {
            foreach (var tube in roots)
            {
                if (tube.Level > 1)
                    continue;
                foreach (var w in tube.Wall)
                    if (BurrowRoots.Zone(w.x) == 2 && w.y > 1.35f && w.y < 1.8f && BurrowRock.KeepFade(BurrowLayout.RockAngle(w.x), w.y) > 0.95f)
                        return w;
            }

            return new Vector4(-1f, 0f, 0f, 0f);
        }

        private static void PlaceSeals(SculptGrid g, List<RootTube> roots, System.Random random)
        {
            _seals.Clear();
            for (var tries = 0; tries < 400 && _seals.Count < 5; tries++)
            {
                var tube = roots[random.Next(roots.Count)];
                if (tube.Level > 1 || tube.Wall.Count < 10)
                    continue;
                var w = tube.Wall[random.Next(tube.Wall.Count)];
                var side = random.NextDouble() < 0.5 ? -1f : 1f;
                var size = Next(random, 0.07f, 0.1f);
                var s = w.x + side * (w.w + size * 1.6f + 0.02f);
                var y = w.y + Next(random, -0.05f, 0.08f);
                var angle = BurrowLayout.RockAngle(s);
                if (y < 0.5f || y > 2.1f || s < g.S0 + 0.2f || s > g.S1 - 0.2f || BurrowRoots.Zone(s) == 0 || BurrowRock.KeepFade(angle, y) < 0.97f ||
                    BurrowLayout.MassDepth(angle, y) > 0f || NearRoot(roots, s, y, size * 1.6f))
                    continue;
                var clear = true;
                foreach (var (os, oy, _) in _seals)
                    clear &= new Vector2(os - s, oy - y).magnitude > 0.6f;
                if (clear)
                    _seals.Add((s, y, size));
            }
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
                // Every other ring (performance), and always the tip.
                var last = travelled + step >= maxLength;
                if (n % 2 == 0 || last)
                {
                    tube.Spine.Add(BurrowLayout.At(r, angle, y) - BurrowLayout.Centre);
                    tube.Radii.Add(radius);
                }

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
        private static float DesignFront(float y, float radius) => radius * 1.55f + 0.05f + 0.2f * Mathf.SmoothStep(0f, 1f, (y - 1.8f) / 0.65f);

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
            var along = 0f;
            var lineA = tube.Sides / 4;
            for (var i = 0; i < tube.Spine.Count; i++)
            {
                if (i > 0)
                    along += Vector3.Distance(tube.Spine[i], tube.Spine[i - 1]);
                // The side the room sees this ring from: into the room on the wall, down under the vault. The section is
                // pressed flat along it (a root pressed into the earth reads wider and calmer than a pipe).
                var spine = tube.Spine[i] + c;
                var spineAngle = Mathf.Atan2(spine.z - c.z, spine.x - c.x) * Mathf.Rad2Deg;
                WallFrame(spineAngle, out var spineAlong, out var spineInward);
                var wallRing = tube.Wall.Count > 0 && i >= tube.WallStart && i - tube.WallStart < tube.Wall.Count && _paintGrid != null;
                var ringWall = wallRing ? tube.Wall[i - tube.WallStart] : Vector4.zero;
                var ringLayer = wallRing ? (ringWall.z - EarthFront(_paintGrid, ringWall.x, Mathf.Max(ringWall.y, 0f)) + ringWall.w * 0.3f) / 0.2f : 0.6f;
                var onVault = spine.y > BurrowLayout.WallTop - 0.05f && new Vector2(spine.x - c.x, spine.z - c.z).magnitude < BurrowLayout.WallRadius(spine.y) - 0.35f;
                var facingAxis = onVault ? Vector3.down : spineInward;
                var toAmber = AmberCentre(0) - spine;
                var amberNear = onVault && toAmber.magnitude < 2f;
                for (var k = 0; k < ring; k++)
                {
                    var offsetFromSpine = built.Vertices[i * ring + k] - tube.Spine[i];
                    var normal = offsetFromSpine.normalized;
                    // The bark is geometry: furrows along the root, twisting, and burls on its sides (never its front, which
                    // hugs the collision envelope).
                    var relief = BarkRelief(tube.Radii[i], tube.Sides, k, along, tube.Tone * 7 + tube.Spine.Count, out var ridge);
                    if (relief > 1f && Vector3.Dot(normal, facingAxis) > 0.3f)
                        relief = 1f;
                    offsetFromSpine *= relief;
                    var v = tube.Spine[i] + offsetFromSpine - facingAxis * (Vector3.Dot(offsetFromSpine, facingAxis) * (tube.Wall.Count > 0 ? 0.08f : 0.2f));
                    var world = v + c;
                    var angle = Mathf.Atan2(world.z - c.z, world.x - c.x) * Mathf.Rad2Deg;
                    WallFrame(angle, out var alongWall, out var inward);
                    var local = new Vector3(Vector3.Dot(normal, alongWall), normal.y, Vector3.Dot(normal, inward));
                    var lambert = Vector3.Dot(local, toLight);
                    var band = lambert > 0.55f ? 2 : lambert > 0.05f ? 1 : 0;
                    // The light value only on the top 30 % of a thick root (the side looking up), so it reads as a solid limb.
                    if (band == 2 && tube.Radii[i] > 0.015f && normal.y < 0.3f && tube.Wall.Count > 0)
                        band = 1;
                    // The fine roots never sink into the darkest value: the web must read against the earth.
                    var fine = tube.Radii[i] < 0.045f;
                    if (fine && band == 0)
                        band = 1;
                    var variation = 0.94f + 0.04f * tube.Tone;
                    var colour = (band == 2 ? RootLit : band == 1 ? RootMid : RootShadow) * variation * (basis.maxColorComponent > 0.8f ? 1.06f : 1f);
                    // One long warm sheen down the lit side, like polished wood.
                    if (lambert > 0.9f)
                        colour = Color.Lerp(colour, WoodSheen, 0.25f);
                    // The belly (the lower third, facing down) sinks into wine, so a root is never a uniform tube (not under the vault).
                    if (normal.y < -0.35f && !onVault)
                        colour = Color.Lerp(colour, RootShadow, 0.45f);
                    // The main roots keep an ochre top (the side looking up), so a trunk has three values and never reads burnt.
                    if (tube.Level == 0 && !onVault && normal.y > 0.35f)
                        colour = Color.Lerp(colour, S.Hex("#B07040"), 0.65f);
                    // Two vault roots in five a step lighter, so the ceiling is not one wine block.
                    if (onVault && tube.Tone % 5 < 2 && band == 0)
                        colour = RootMid * 0.85f;
                    // Ochre veins 20-30 cm along the vault roots.
                    if (onVault && Mathf.Repeat(along * 1.3f + tube.Tone * 0.37f, 1f) < 0.28f && Mathf.Abs(k - lineA) <= 1 && Vector3.Dot(normal, facingAxis) > 0.2f)
                        colour = Color.Lerp(colour, S.Hex("#B07040"), 0.6f);
                    // The amber's light on the side facing it, 2 m round, in three bands.
                    if (amberNear && Vector3.Dot(normal, toAmber.normalized) > 0.35f)
                    {
                        var reachOf = toAmber.magnitude;
                        colour = Color.Lerp(colour, S.Hex("#D9A05A"), reachOf < 0.8f ? 0.8f : reachOf < 1.4f ? 0.5f : 0.25f);
                    }
                    // The furrows' bottoms dark, the ridges catching the raking light warm (on the modelled relief).
                    colour = Color.Lerp(colour, BarkInk, 0.55f * (1f - ridge));
                    if (ridge > 0.85f && lambert > 0.3f)
                        colour = Color.Lerp(colour, WoodSheen, 0.18f);
                    // Depth: shadowed where another root stands in front or between it and the light, lighter the further off the earth.
                    if (wallRing)
                    {
                        var vs = ringWall.x + Vector3.Dot(offsetFromSpine, spineAlong);
                        var vy = ringWall.y + offsetFromSpine.y;
                        var vd = ringWall.z + Vector3.Dot(offsetFromSpine, spineInward);
                        var shade = RootShade(vs, vy, vd, ringLayer, tube.Id, tube.ParentId, out var bright);
                        colour *= bright;
                        colour = Color.Lerp(colour, RootShadow * 0.75f, 0.45f * shade);
                    }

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
                for (var n = 0; n < 1; n++)
                {
                    var index = random.Next(tube.Spine.Count / 4, tube.Spine.Count * 3 / 4);
                    var top = tube.Spine[index] - Vector3.up * tube.Radii[index] * 0.5f;
                    var length = Next(random, 0.15f, 0.42f);
                    if (top.y - length < 2.2f)
                        continue;
                    hair.Spine.Clear();
                    hair.Radii.Clear();
                    var lean = new Vector3(Next(random, -1f, 1f), 0f, Next(random, -1f, 1f)) * 0.06f;
                    for (var k = 0; k <= 5; k++)
                    {
                        var t = k / 5f;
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
            var mossMat = SculptMat("MadrigueraMusgoRaiz", "#2E5A3A", "#9BC24A");
            var vineMat = SculptMat("MadrigueraAtadura", "#3E7038", "#86C05A");
            var magicMat = GlowPlant("MadrigueraMagiaRaiz", "#8EC050", "#B8F070", new Color(0.2f, 0.32f, 0.05f), -1f, 0.9f, 0.35f);
            var sealMat = GlowPlant("MadrigueraSello", "#E0A030", "#FFD36B", new Color(0.55f, 0.36f, 0.06f), -1f, 0.5f, 0.25f);
            var sealHalo = HaloMaterial("M2_HaloSello", new Color(0.24f, 0.16f, 0.03f, 1f));
            var heroMat = GlowPlant("MadrigueraBroteHeroe", "#B8F070", "#F0FFC0", new Color(0.42f, 0.62f, 0.1f), -1f, 0.35f, 0.6f);
            var seals = new MeshBuilder();
            var hero = new MeshBuilder();
            var heroLeaves = new MeshBuilder();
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
                var spacing = tube.Level == 0 ? 1.6f : 1.3f;
                var next = Next(random, 0.1f, spacing);
                var travelled = 0f;
                for (var k = 1; k < tube.Wall.Count; k++)
                {
                    var w = tube.Wall[k];
                    var dir = new Vector2(w.x - tube.Wall[k - 1].x, w.y - tube.Wall[k - 1].y);
                    travelled += dir.magnitude;
                    var crotch = k == 1 && tube.Level > 0 && random.NextDouble() < 0.3;
                    if (!crotch && travelled < next)
                        continue;
                    next = travelled + Next(random, spacing * 0.7f, spacing * 1.6f);
                    var (s, y, centre, radius) = (w.x, w.y, w.z, w.w);
                    if (y < 0.25f || y > 2.3f)
                        continue;
                    var angle = BurrowLayout.RockAngle(s);
                    if (BurrowRock.KeepFade(angle, y) < 0.95f || BurrowLayout.MassDepth(angle, y) > 0f ||
                        Mathf.PerlinNoise(s * 1.2f + 21f, y * 1.2f) < (crotch ? 0.35f : BurrowRoots.Zone(s) == 0 ? 0.42f : 0.5f))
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
                    if (top > 1.5f && BurrowRoots.Zone(s) >= 1 && random.NextDouble() < 0.35)
                        shrooms.Add(foot + c + inward * reach * 0.55f + Vector3.up * 0.035f);
                }
            }

            // ---- six mending pads at eye height (1.0-1.8 m) on the biggest root-earth joints; two bloom with tiny gold flowers ----
            var mends = new List<Vector2>();
            var flowers = 0;
            for (var tries = 0; tries < 400 && mends.Count < 6; tries++)
            {
                var tube = roots[random.Next(roots.Count)];
                if (tube.Level > 1 || tube.Wall.Count < 6)
                    continue;
                var w = tube.Wall[random.Next(tube.Wall.Count)];
                var (s, y, centre, radius) = (w.x, w.y, w.z, w.w);
                var angle = BurrowLayout.RockAngle(s);
                if (y < 1.0f || y > 1.8f || radius < 0.04f || BurrowRock.KeepFade(angle, y) < 0.95f || BurrowLayout.MassDepth(angle, y) > 0f ||
                    (BurrowRoots.Zone(s) != 2 && tries < 250))
                    continue;
                var clear = true;
                foreach (var m in mends)
                    clear &= (m - new Vector2(s, y)).sqrMagnitude > 0.4f * 0.4f;
                if (!clear)
                    continue;
                var side = random.NextDouble() < 0.5 ? -1f : 1f;
                var ps = s + side * radius * 0.9f;
                var back = g.DepthAt(ps, y);
                var reach = Mathf.Min(centre + radius * 0.8f, g.EnvelopeAt(ps, y) - 0.006f) - back;
                if (reach < 0.03f)
                    continue;
                WallFrame(BurrowLayout.RockAngle(ps), out var along, out var inward);
                var foot = BurrowLayout.At(BurrowLayout.WallRadius(y) - back, BurrowLayout.RockAngle(ps), y) - c;
                if (y < 1.7f && InKeepClear(foot + c + inward * reach, keep))
                    continue;
                Cushion(moss, foot, along, inward, Next(random, 0.3f, 0.4f), Next(random, 0.07f, 0.1f), reach, 1.3f, seed++, toLight, lights);
                mends.Add(new Vector2(s, y));
                if (flowers < 2)
                {
                    for (var f = 0; f < 3; f++)
                        Blob(seals, foot + inward * (reach * Next(random, 0.4f, 0.8f)) + along * Next(random, -0.08f, 0.08f) + Vector3.up * Next(random, 0.04f, 0.07f),
                            Vector3.one * 0.03f, Color.white);
                    flowers++;
                }
            }

            // ---- the foot of the wall: a mat of moss cushions on the floor, with gaps ----
            for (var s = g.S0 + 0.15f; s < g.S1 - 0.15f; s += 0.15f + 0.1f * (float)random.NextDouble())
            {
                var angle = BurrowLayout.RockAngle(s);
                if (Mathf.PerlinNoise(s * 1.4f + 31f, 5f) < 0.45f || BurrowRock.KeepFade(angle, 0.1f) < 0.9f || BurrowLayout.MassDepth(angle, 0.05f) > 0f)
                    continue;
                var back = g.DepthAt(s, 0.12f);
                var depth = Mathf.Min(0.1f + 0.1f * (float)random.NextDouble(), g.EnvelopeAt(s, 0.05f) - back - 0.006f);
                if (depth < 0.03f)
                    continue;
                WallFrame(angle, out var along, out var inward);
                var foot = BurrowLayout.At(BurrowLayout.WallRadius(0.02f) - back, angle, 0.02f) - c;
                var length = 0.15f + 0.15f * (float)random.NextDouble();
                var front = foot + c + inward * depth;
                if (InKeepClear(front + along * length * 0.5f, keep) || InKeepClear(front - along * length * 0.5f, keep) || InKeepClear(front, keep))
                    continue;
                Cushion(moss, foot, along, inward, length, 0.06f + 0.1f * (float)random.NextDouble(), depth * Next(random, 0.6f, 1f), 0.4f, seed++, toLight, lights);
                s += 0.08f + 0.12f * (float)random.NextDouble();
                if (random.NextDouble() < 0.25)
                    shrooms.Add(foot + c + inward * depth * 0.5f + Vector3.up * 0.12f);
            }

            // ---- the gnomes' magic: vines bound round the big roots where they hold the earth, and a seal beside each ----
            var halos = 0;
            foreach (var tube in roots)
            {
                if (tube.Level > 1 || tube.Wall.Count < 12)
                    continue;
                for (var k = random.Next(8, 20); k < tube.Wall.Count - 6 && halos < 3; k += random.Next(40, 60))
                {
                    var w = tube.Wall[k];
                    var (s, y, _, radius) = (w.x, w.y, w.z, w.w);
                    var angle = BurrowLayout.RockAngle(s);
                    var index = tube.WallStart + k;
                    if (y < 0.35f || y > 2.1f || index < 4 || index + 4 >= tube.Spine.Count || BurrowRock.KeepFade(angle, y) < 0.95f || BurrowLayout.MassDepth(angle, y) > 0f ||
                        BurrowRoots.Zone(s) == 0)
                        continue;
                    var bud = Binding(vines, magic, tube, index, radius, random);
                    // No loose glow low on the wall: a halo only above 1.5 m.
                    if (halos++ < 3 && bud.y > 1.5f)
                        HaloAt(glow, bud + c, 0.1f, magicHalo);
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
                if (BurrowRock.KeepFade(angle, y) < 0.95f || BurrowLayout.MassDepth(angle, y) > 0f || NearRoot(roots, s, y, 0.07f) || BurrowRoots.Zone(s) == 0)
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

            // ---- the mending seals: a golden spiral on each plate (painted in EarthMap), a soft halo ----
            foreach (var (ss, sy, size) in _seals)
            {
                Seal(seals, g, ss, sy, size, random);
                HaloAt(glow, WallPoint(ss, sy, g.DepthAt(ss, sy) + 0.02f) + c, 0.15f, sealHalo);
            }

            // ---- the hero bud: one big, slow-breathing bud of the gnomes' light in the focus, on a big root ----
            var heroAt = Vector3.zero;
            foreach (var w in _hero.x >= 0f ? new[] { _hero } : new Vector4[0])
            {
                    {
                        var front = Mathf.Min(w.z + w.w * 0.8f + 0.03f, g.EnvelopeAt(w.x, w.y) + 0.2f);
                        heroAt = WallPoint(w.x + w.w * 0.6f, w.y + w.w * 0.4f, front);
                        Blob(hero, heroAt, Vector3.one * 0.09f, Color.white, 8, 6);
                        for (var l = 0; l < 3; l++)
                        {
                            var a = l * 2.1f + 0.4f;
                            Leaf(heroLeaves, g, roots, new Vector2(w.x + w.w * 0.6f, w.y + w.w * 0.4f), new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 0.09f, front - 0.025f, lights, random);
                        }

                        HaloAt(glow, heroAt + c, 0.3f, magicHalo);
                        // A thread of sap runs down from the hero bud over the wall (amber, the tree's own magic).
                        var sap = new List<Vector3>();
                        var sapRadii = new List<float>();
                        var sx = w.x + w.w * 0.6f;
                        for (var k = 0; k <= 16; k++)
                        {
                            var sy = w.y + w.w * 0.4f - 0.05f - k * 0.035f;
                            var ss = sx + 0.015f * Mathf.Sin(k * 0.9f);
                            if (sy < 0.9f)
                                break;
                            sap.Add(WallPoint(ss, sy, Mathf.Min(SurfaceDepth(g, roots, ss, sy) + 0.006f, g.EnvelopeAt(ss, sy) - 0.01f)));
                            sapRadii.Add(Mathf.Lerp(0.007f, 0.003f, k / 16f));
                        }

                        if (sap.Count > 4)
                        {
                            var sapTube = PlantMeshFactory.TubeBuilder(sap, sapRadii, 6);
                            var sapOffset = drops.Vertices.Count;
                            for (var k = 0; k < sapTube.Vertices.Count; k++)
                                drops.Add(sapTube.Vertices[k], sapTube.Uvs[k], AmberLit.linear);
                            foreach (var tri in sapTube.Triangles)
                                drops.Triangles.Add(tri + sapOffset);
                            Gem(drops, sap[^1] - Vector3.up * 0.012f, 0.014f, 1.4f, random.Next(), 1.15f);
                        }
                        break;
                    }
            }

            // ---- two threads of amber sap running down the front of two main roots ----
            var threads = 0;
            foreach (var tube in roots)
            {
                if (tube.Level != 0 || threads >= 2 || random.NextDouble() < 0.4)
                    continue;
                var spine = new List<Vector3>();
                var radii = new List<float>();
                foreach (var w in tube.Wall)
                {
                    if (w.y > 2.0f || w.y < 1.1f)
                        continue;
                    spine.Add(WallPoint(w.x, w.y, w.z + w.w * (tube.Twisted ? 0.68f : 0.76f) + 0.004f));
                    radii.Add(Mathf.Lerp(0.0075f, 0.003f, Mathf.InverseLerp(2.0f, 1.1f, w.y)));
                }

                if (spine.Count < 6)
                    continue;
                var built = PlantMeshFactory.TubeBuilder(spine, radii, 6);
                var offset = drops.Vertices.Count;
                var amberColour = AmberLit.linear;
                for (var i = 0; i < built.Vertices.Count; i++)
                    drops.Add(built.Vertices[i], built.Uvs[i], amberColour);
                foreach (var tri in built.Triangles)
                    drops.Triangles.Add(tri + offset);
                Gem(drops, spine[^1] - Vector3.up * 0.012f, 0.014f, 1.4f, random.Next(), 1.15f);
                threads++;
            }

            // ---- lianas festooning from root to root through the emptiest parts of the wall ----
            ClimbingVines(root, bay, g, roots, lights, magic, random);

            void Put(Transform parent, string name, MeshBuilder b, Material material)
            {
                if (b.Vertices.Count == 0)
                    return;
                Painted(S.Spawn(parent, name, PlantMeshFactory.Save(b.ToMesh($"Madriguera_{name}{bay}")), material, c, Quaternion.identity, 1f));
            }

            Put(root, "MusgoCojines", moss, mossMat);
            Put(root, "Ataduras", vines, vineMat);
            Put(root, "MagiaRaiz", magic, magicMat);
            Put(root, "Sellos", seals, sealMat);
            Put(root, "BroteHeroe", hero, heroMat);
            Put(root, "BroteHojas", heroLeaves, _rootsMat);
            Put(glow, "GotasAmbar", drops, _amberMat);

            // ---- spores drifting in front of the wall, catching the light ----
            var (from, to) = BurrowRoots.Bays[bay];
            var air = new GameObject("Esporas").transform;
            air.SetParent(glow, false);
            // Only round the hero bud, eight at most (design audit).
            air.position = heroAt != Vector3.zero ? heroAt + c : BurrowLayout.At(BurrowLayout.InnerRadius - 0.45f, (from + to) / 2f, 1.5f);
            S.Particles(air, "Esporas", Vector3.zero, "#B8F070", "#F0FFC0", new Vector2(0.006f, 0.012f), new Vector2(0.01f, 0.03f), new Vector2(4f, 7f), -0.002f, 1.5f,
                ParticleSystemShapeType.Sphere, 0.4f, 0f, Vector3.one, 0.12f, 8, additive: true, glow: 1.3f);
        }

        // ------------------------------------------------------------------ the wall's collision, brought forward

        /// <summary>
        /// How far the root bays' collision comes into the room (Bryan, 2026-11-30: "sí, adelántala"), so the roots, the earth and
        /// the vines can be modelled with real volume down to the floor. Never into a station's way round.
        /// </summary>
        internal const float CollisionAdvance = 0.3f;

        /// <summary>
        /// Boxes (every 2 degrees, floor to cap) whose inner face stands CollisionAdvance in front of the innermost wall collision
        /// at that angle, or just outside a station's keep-clear cylinder where that comes first. Named RocaRaices so the
        /// envelope and Verify treat them as wall.
        /// </summary>
        private static void RootBayColliders()
        {
            var group = GameObject.Find("MadrigueraColision");
            if (group == null)
                return;
            for (var i = group.transform.childCount - 1; i >= 0; i--)
                if (group.transform.GetChild(i).name.StartsWith("RocaRaices"))
                    Object.DestroyImmediate(group.transform.GetChild(i).gameObject);
            Physics.SyncTransforms();
            var keep = BurrowLayout.FloorKeepClear();
            var hits = new RaycastHit[16];
            const float slice = 2f;
            foreach (var (from, to) in BurrowRoots.Bays)
            for (var a = from; a < to - 0.01f; a += slice)
            {
                var mid = a + slice / 2f;
                // Door layout: the doorway stays open (its jamb and lintel carry their own collision).
                if (BurrowLayout.DoorExit && Mathf.Abs(Mathf.DeltaAngle(mid, BurrowLayout.DoorAngle)) < BurrowLayout.DoorHalfAngle + slice)
                    continue;
                var inner = float.MaxValue;
                for (var y = 0.1f; y <= 2.2f; y += 0.15f)
                    inner = Mathf.Min(inner, BurrowRock.WallColliderRadius(mid, y, hits));
                if (inner > 99f)
                    continue;
                // The farthest point of any station's keep-clear along this ray (both slice edges and the middle).
                var limit = 0f;
                foreach (var edge in new[] { a, mid, a + slice })
                for (var r = 2.8f; r < 4.9f; r += 0.01f)
                {
                    var p = BurrowLayout.At(r, edge, 0f);
                    var q = new Vector2(p.x, p.z);
                    foreach (var (ka, kb, radius, _) in keep)
                    {
                        var ab = kb - ka;
                        var t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(q - ka, ab) / ab.sqrMagnitude) : 0f;
                        if (Vector2.Distance(q, ka + ab * t) < radius)
                            limit = Mathf.Max(limit, r);
                    }
                }

                var face = Mathf.Max(inner - CollisionAdvance, limit + 0.03f);
                if (face >= inner - 0.02f)
                    continue;
                var back = inner + 0.05f;
                var centre = BurrowLayout.At((face + back) / 2f, mid, 1.6f);
                var width = slice * Mathf.Deg2Rad * back * 1.06f;
                var box = new GameObject("RocaRaices");
                box.transform.SetParent(group.transform);
                box.transform.SetPositionAndRotation(centre, Quaternion.Euler(0f, BurrowLayout.Outward(mid), 0f));
                box.AddComponent<BoxCollider>().size = new Vector3(width, 3.2f, back - face);
            }

            Physics.SyncTransforms();
        }

        // ------------------------------------------------------------------ climbing vines

        private static Vector2 _leafGap = new(0.22f, 0.3f);
        private static Vector2 _leafSize = new(0.1f, 0.1f);

        /// <summary>
        /// Vines that climb the wall like ivy, in every direction: from the foot of the wall and from the roots' forks they wander
        /// up and across, curling, turning toward the emptiest wall (a coverage map), and wherever they meet a root they wind
        /// round it (a helix: over its front, under its back) for a stretch before leaving it; every 35-70 cm a tendril leaves
        /// them and ends in a curl. Dense small leaves, some lifted off the surface, now and then a bud of the gnomes' light.
        /// </summary>
        private static void ClimbingVines(Transform root, int bay, SculptGrid g, List<RootTube> roots, (Vector3 at, float radius, Color tint)[] lights,
            MeshBuilder magic, System.Random random)
        {
            var c = BurrowLayout.Centre;
            const float cell = 0.1f;
            var cols = Mathf.CeilToInt((g.S1 - g.S0) / cell) + 1;
            var rows = Mathf.CeilToInt(BurrowLayout.WallTop / cell) + 1;
            var cover = new float[cols * rows];
            int Cell(float s, float y) => Mathf.Clamp(Mathf.RoundToInt(y / cell), 0, rows - 1) * cols + Mathf.Clamp(Mathf.RoundToInt((s - g.S0) / cell), 0, cols - 1);
            foreach (var tube in roots)
            foreach (var w in tube.Wall)
                cover[Cell(w.x, w.y)] += 0.3f;

            // The roots the vines may wind round: the bigger ones.
            var holds = new List<Vector4>();
            var holdTangent = new List<Vector2>();
            foreach (var tube in roots)
            {
                if (tube.Level > 1)
                    continue;
                for (var k = 1; k < tube.Wall.Count; k++)
                {
                    holds.Add(tube.Wall[k]);
                    holdTangent.Add(new Vector2(tube.Wall[k].x - tube.Wall[k - 1].x, tube.Wall[k].y - tube.Wall[k - 1].y).normalized);
                }
            }

            var stems = new MeshBuilder();
            var leaves = new MeshBuilder();
            var oldGap = _leafGap;
            var oldSize = _leafSize;
            _leafGap = new Vector2(0.15f, 0.24f);
            _leafSize = new Vector2(0.055f, 0.085f);

            void Climb(float s, float y, float heading, float length, int level, int seed)
            {
                var path = new List<Vector2>();
                var hints = new List<float>();
                var travelled = 0f;
                var curl = Next(random, -1.4f, 1.4f);
                var nextTendril = Next(random, 0.35f, 0.7f);
                var wrapping = -1;
                var wrapLeft = 0f;
                var wrapPhase = 0f;
                var cooldown = 0f;
                const float step = 0.025f;
                for (var n = 0; n < 400 && travelled < length; n++)
                {
                    var hint = -1f;
                    if (wrapping >= 0)
                    {
                        // Winding round a root: follow its axis (upward), crossing over its front and back.
                        var w = holds[wrapping];
                        var tangent = holdTangent[wrapping];
                        if (tangent.y < 0f)
                            tangent = -tangent;
                        var perp = new Vector2(-tangent.y, tangent.x);
                        wrapPhase += step / 0.14f * Mathf.PI * 2f;
                        var axis = new Vector2(w.x, w.y);
                        var offset = Mathf.Sin(wrapPhase) * (w.w + 0.012f);
                        s = axis.x + perp.x * offset;
                        y = axis.y + perp.y * offset;
                        // Behind the root (the back half of the turn) the vine is hidden inside it.
                        hint = Mathf.Cos(wrapPhase) < 0f ? w.z : -1f;
                        // Move along the root to the next sample up it.
                        var best = wrapping;
                        var bestScore = float.MaxValue;
                        for (var k = Mathf.Max(0, wrapping - 3); k < Mathf.Min(holds.Count, wrapping + 4); k++)
                        {
                            var d = new Vector2(holds[k].x, holds[k].y) - axis;
                            if (d.magnitude < 0.005f || Vector2.Dot(d, tangent) <= 0f)
                                continue;
                            var score = Mathf.Abs(d.magnitude - step);
                            if (score < bestScore)
                            {
                                bestScore = score;
                                best = k;
                            }
                        }

                        wrapLeft -= step;
                        if (BurrowRock.KeepFade(BurrowLayout.RockAngle(s), y) < 0.98f)
                            wrapLeft = 0f;
                        if (best == wrapping || wrapLeft <= 0f)
                        {
                            heading = Mathf.Atan2(tangent.x, -tangent.y) + Next(random, -0.9f, 0.9f);
                            wrapping = -1;
                            cooldown = 0.25f;
                        }
                        else
                            wrapping = best;
                    }
                    else
                    {
                        // Free climbing: a curl that changes slowly, a little noise, and a pull toward the emptier wall.
                        heading += curl * step + (Mathf.PerlinNoise(travelled * 2.3f + seed, seed * 0.7f) - 0.5f) * 0.35f;
                        if (n % 8 == 0)
                        {
                            float Ahead(float turn)
                            {
                                var h = heading + turn;
                                return cover[Cell(s + Mathf.Sin(h) * 0.2f, y - Mathf.Cos(h) * 0.2f)];
                            }

                            var left = Ahead(-0.6f);
                            var right = Ahead(0.6f);
                            heading += left < right ? -0.25f : 0.25f;
                            if (random.NextDouble() < 0.08)
                                curl = -curl;
                        }

                        // Stay on the bay's wall, off the props and the clay masses, between the floor and the eaves.
                        if (s < g.S0 + 0.15f)
                            heading = Mathf.Lerp(heading, Mathf.PI * 0.5f, 0.4f);
                        if (s > g.S1 - 0.15f)
                            heading = Mathf.Lerp(heading, -Mathf.PI * 0.5f, 0.4f);
                        if (y > BurrowLayout.WallTop - 0.1f)
                            heading = Mathf.Lerp(heading, 0f, 0.4f);
                        if (y < 0.06f)
                            heading = Mathf.Lerp(heading, Mathf.PI, 0.4f);
                        // Never over a wall prop (the signs must read) nor a clay mass: step back and turn away.
                        var ns = s + Mathf.Sin(heading) * step;
                        var ny = Mathf.Clamp(y - Mathf.Cos(heading) * step, 0.03f, BurrowLayout.WallTop - 0.05f);
                        var nextAngle = BurrowLayout.RockAngle(ns);
                        if (BurrowRock.KeepFade(nextAngle, ny) < 0.98f || BurrowLayout.MassDepth(nextAngle, ny) > 0f)
                        {
                            heading += Mathf.PI * 0.6f * (curl >= 0f ? 1f : -1f);
                            continue;
                        }

                        s = ns;
                        y = ny;

                        // Meeting a big root: wind round it for 30-70 cm.
                        cooldown -= step;
                        if (cooldown <= 0f && level <= 1)
                            for (var k = 0; k < holds.Count; k += 2)
                            {
                                var h = holds[k];
                                if (new Vector2(h.x - s, h.y - y).sqrMagnitude < (h.w + 0.03f) * (h.w + 0.03f) && h.w > 0.03f &&
                                    BurrowRock.KeepFade(BurrowLayout.RockAngle(h.x), h.y) > 0.95f)
                                {
                                    wrapping = k;
                                    wrapLeft = Next(random, 0.3f, 0.7f);
                                    wrapPhase = 0f;
                                    break;
                                }
                            }
                    }

                    path.Add(new Vector2(s, y));
                    hints.Add(hint);
                    cover[Cell(s, y)] += 0.12f;
                    travelled += step;

                    if (level < 2 && travelled >= nextTendril && wrapping < 0)
                    {
                        nextTendril = travelled + Next(random, 0.35f, 0.7f);
                        Climb(s, y, heading + (random.NextDouble() < 0.5 ? -1f : 1f) * Next(random, 0.6f, 1.3f), Next(random, 0.2f, 0.55f), level + 1, seed * 3 + n);
                    }
                }

                // A tendril ends in a little curl.
                if (level > 0 && path.Count > 3)
                {
                    var end = path[^1];
                    var turn = random.NextDouble() < 0.5 ? -1f : 1f;
                    for (var k = 1; k <= 10; k++)
                    {
                        var a = heading + turn * k * 0.55f;
                        var r = 0.03f * (1f - k / 11f);
                        end += new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * r * 0.5f;
                        path.Add(end);
                        hints.Add(-1f);
                    }
                }

                if (path.Count >= 6)
                    LayVine(stems, leaves, magic, g, roots, path, lights, random, seed, level == 0 ? 0.75f : level == 1 ? 0.5f : 0.35f, false, hints);
            }

            // Where they start: along the foot of the wall (climbing up) and at the roots' forks.
            var starts = 0;
            for (var tries = 0; tries < 200 && starts < 3; tries++)
            {
                var s = Next(random, g.S0 + 0.3f, g.S1 - 0.3f);
                if (BurrowRoots.Zone(s) == 0 && random.NextDouble() < 0.7)
                    continue;
                if (BurrowRock.KeepFade(BurrowLayout.RockAngle(s), 0.1f) < 0.9f || BurrowLayout.MassDepth(BurrowLayout.RockAngle(s), 0.1f) > 0f)
                    continue;
                Climb(s, 0.05f, Mathf.PI + Next(random, -0.5f, 0.5f), Next(random, 2.2f, 3.6f), 0, 300 + starts);
                starts++;
            }

            foreach (var birth in _births)
            {
                if (random.NextDouble() < 0.85 || BurrowRoots.Zone(birth.x) == 0)
                    continue;
                Climb(birth.x, birth.y, Next(random, 0f, Mathf.PI * 2f), Next(random, 1f, 2f), 0, 500 + starts++);
            }

            _leafGap = oldGap;
            _leafSize = oldSize;
            if (stems.Vertices.Count > 0)
                Painted(S.Spawn(root, "Liana", PlantMeshFactory.Save(stems.ToMesh($"Madriguera_Enredadera{bay}")), _rootsMat, c, Quaternion.identity, 1f));
            if (leaves.Vertices.Count > 0)
                Painted(S.Spawn(root, "LianaHojas", PlantMeshFactory.Save(leaves.ToMesh($"Madriguera_EnredaderaHojas{bay}")), _rootsMat, c, Quaternion.identity, 1f));
        }

        // ------------------------------------------------------------------ the lianas

        private static readonly Color[] LeafTones = { S.Hex("#8CBF5A"), S.Hex("#5E9444"), S.Hex("#3E6A3C") };
        private static readonly Color VineStem = S.Hex("#4E7A3A");

        /// <summary>
        /// Lianas that occupy the wall like a living thing, not scattered: each one starts high on a big root, then festoons from
        /// root to root, choosing the next hold where the wall is still empty (a coverage map of the roots and the lianas already
        /// laid), sagging along the earth between holds, riding over the roots it crosses, and ends in a free curl. Small leaves,
        /// alternate, in three greens, and here and there a bud of the gnomes' light. Everything lies on the wall, inside the
        /// collision envelope.
        /// </summary>
        private static void Lianas(Transform root, int bay, SculptGrid g, List<RootTube> roots, (Vector3 at, float radius, Color tint)[] lights,
            MeshBuilder magic, System.Random random)
        {
            var c = BurrowLayout.Centre;
            const float cell = 0.1f;
            var cols = Mathf.CeilToInt((g.S1 - g.S0) / cell) + 1;
            var rows = Mathf.CeilToInt(BurrowLayout.WallTop / cell) + 1;
            var cover = new float[cols * rows];
            void Mark(float s, float y, float amount)
            {
                var i = Mathf.Clamp(Mathf.RoundToInt((s - g.S0) / cell), 0, cols - 1);
                var j = Mathf.Clamp(Mathf.RoundToInt(y / cell), 0, rows - 1);
                for (var dj = -1; dj <= 1; dj++)
                for (var di = -1; di <= 1; di++)
                {
                    var ii = i + di;
                    var jj = j + dj;
                    if (ii >= 0 && jj >= 0 && ii < cols && jj < rows)
                        cover[jj * cols + ii] += amount * (di == 0 && dj == 0 ? 1f : 0.4f);
                }
            }

            float Cover(float s, float y)
            {
                var i = Mathf.Clamp(Mathf.RoundToInt((s - g.S0) / cell), 0, cols - 1);
                var j = Mathf.Clamp(Mathf.RoundToInt(y / cell), 0, rows - 1);
                return cover[j * cols + i];
            }

            // The holds: samples on the bigger roots, clear of the props and the clay masses.
            var holds = new List<Vector4>();
            foreach (var tube in roots)
            foreach (var w in tube.Wall)
            {
                Mark(w.x, w.y, w.w > 0.05f ? 0.6f : 0.25f);
                if (tube.Level <= 2 && w.w > 0.025f && w.y > 0.35f && w.y < 2.35f && BurrowRoots.Zone(w.x) >= 1 && BurrowRock.KeepFade(BurrowLayout.RockAngle(w.x), w.y) > 0.95f &&
                    BurrowLayout.MassDepth(BurrowLayout.RockAngle(w.x), w.y) <= 0f)
                    holds.Add(w);
            }

            if (holds.Count < 4)
                return;
            var stems = new MeshBuilder();
            var leaves = new MeshBuilder();
            var lowPendants = 0;
            var count = Mathf.Max(2, Mathf.RoundToInt((g.S1 - g.S0) / 2.2f));
            for (var v = 0; v < count; v++)
            {
                // Start: a high hold where the wall is least covered.
                var start = holds[0];
                var best = float.MaxValue;
                for (var tries = 0; tries < 60; tries++)
                {
                    var h = holds[random.Next(holds.Count)];
                    if (h.y < 1.5f)
                        continue;
                    var score = Cover(h.x, h.y) + Cover(h.x, h.y - 0.3f) + (float)random.NextDouble() * 0.4f;
                    if (score < best)
                    {
                        best = score;
                        start = h;
                    }
                }

                var path = new List<Vector2> { new(start.x, start.y) };
                var current = start;
                var spans = random.Next(1, 3);
                var lows = new List<Vector2>();
                for (var k = 0; k < spans; k++)
                {
                    // Next hold: 0.35-0.9 m away, not higher, through the emptiest stretch of wall.
                    var next = current;
                    var bestScore = float.MaxValue;
                    foreach (var h in holds)
                    {
                        var d = new Vector2(h.x - current.x, h.y - current.y);
                        if (d.magnitude < 0.8f || d.magnitude > 2f || d.y > 0.15f || d.y < -0.7f)
                            continue;
                        var mid = new Vector2((h.x + current.x) / 2f, (h.y + current.y) / 2f - 0.15f);
                        var score = Cover(mid.x, mid.y) * 3f + Cover(mid.x, mid.y - 0.4f) * 1.5f + Cover(h.x, h.y) * 0.5f + (float)random.NextDouble() * 0.3f;
                        if (score < bestScore)
                        {
                            bestScore = score;
                            next = h;
                        }
                    }

                    if (next == current)
                        break;
                    // A festoon: the vine sags between the two holds, lying on the wall.
                    var a = new Vector2(current.x, current.y);
                    var b = new Vector2(next.x, next.y);
                    // A deep festoon (sag 22-34 % of the span, Bryan 2026-11-30: "deberían tener curvas"), its low point off centre,
                    // and an S wave along it (two waves, 3-6 cm), so it never reads as a straight stroke.
                    var span = Vector2.Distance(a, b);
                    var sag = Next(random, 0.22f, 0.34f) * span;
                    var skew = Next(random, -0.18f, 0.18f);
                    var normal = new Vector2(-(b - a).y, (b - a).x).normalized;
                    var waveA = Next(random, 0.03f, 0.06f);
                    var waveB = Next(random, 0.015f, 0.03f);
                    var phase = Next(random, 0f, 6.28f);
                    var steps = Mathf.CeilToInt(span / 0.03f);
                    var lowest = a;
                    var lowestY = float.MaxValue;
                    for (var i = 1; i <= steps; i++)
                    {
                        var t = i / (float)steps;
                        var ts = Mathf.Clamp01(t + skew * Mathf.Sin(t * Mathf.PI));
                        var envelope = Mathf.Sin(t * Mathf.PI);
                        var wave = (Mathf.Sin(t * Mathf.PI * 2.5f + phase) * waveA + Mathf.Sin(t * Mathf.PI * 5.3f + phase * 1.7f) * waveB) * envelope;
                        var p = Vector2.Lerp(a, b, t) + Vector2.down * (sag * 4f * ts * (1f - ts)) + normal * wave;
                        path.Add(p);
                        if (p.y < lowestY)
                        {
                            lowestY = p.y;
                            lowest = p;
                        }
                    }

                    lows.Add(lowest);

                    current = next;
                }

                // The tail: hangs a little further and curls.
                var end = path[^1];
                var curl = random.NextDouble() < 0.5 ? -1f : 1f;
                var tail = Next(random, 0.2f, 0.4f);
                for (var i = 1; i <= 16; i++)
                {
                    var t = i / 16f;
                    // Swings one way, then curls hard the other at its tip (a tendril's spiral).
                    var turn = Mathf.Sin(t * 2.2f) * 0.7f * -curl + t * t * t * 4.2f * curl;
                    path.Add(end + new Vector2(Mathf.Sin(turn), -Mathf.Cos(turn)) * (tail * t));
                }

                if (path.Count < 8)
                    continue;
                LayVine(stems, leaves, magic, g, roots, path, lights, random, v, 1f, false);
                foreach (var p in path)
                    Mark(p.x, p.y, 0.5f);
                // A cluster of three pendants (90, 55, 25 cm) from each festoon, their drops 25-60 cm apart, never even.
                foreach (var low in lows)
                {
                    var lengths = new[] { Next(random, 0.8f, 1f), Next(random, 0.48f, 0.62f), Next(random, 0.2f, 0.3f) };
                    var gaps = new[] { 0f, Next(random, 0.25f, 0.6f), 0f };
                    gaps[2] = -Next(random, 0.25f, 0.6f);
                    for (var q = 0; q < 3; q++)
                    {
                        var pendant = new List<Vector2>();
                        var origin = low + new Vector2(gaps[q], 0.04f * Mathf.Abs(gaps[q]) / 0.3f);
                        var sway = Next(random, -0.25f, 0.25f);
                        for (var i = 0; i <= 20; i++)
                        {
                            var t = i / 20f;
                            // A hanging liana is never a plumb line: a slow S (6-10 cm) that widens toward the tip, and a curled end.
                            var bend = Mathf.Sin(t * Mathf.PI * 1.6f + q * 1.3f) * (0.06f + 0.04f * t) + sway * t * t * 0.35f;
                            var tip = Mathf.SmoothStep(0f, 1f, (t - 0.8f) / 0.2f);
                            var p = origin + new Vector2(bend + tip * 0.05f * (sway >= 0f ? 1f : -1f), -lengths[q] * (t - 0.12f * tip * tip));
                            if (p.y < 0.6f || (p.y < 1.3f && lowPendants >= 2))
                                break;
                            pendant.Add(p);
                        }

                        if (pendant.Count >= 4 && pendant[^1].y < 1.3f)
                            lowPendants++;
                        if (pendant.Count >= 4)
                            LayVine(stems, leaves, magic, g, roots, pendant, lights, random, v * 10 + q, 0.55f, true);
                    }
                }
            }

            if (stems.Vertices.Count > 0)
                Painted(S.Spawn(root, "Liana", PlantMeshFactory.Save(stems.ToMesh($"Madriguera_LianaRaiz{bay}")), _rootsMat, c, Quaternion.identity, 1f));
            if (leaves.Vertices.Count > 0)
                Painted(S.Spawn(root, "LianaHojas", PlantMeshFactory.Save(leaves.ToMesh($"Madriguera_LianaHojas{bay}")), _rootsMat, c, Quaternion.identity, 1f));
        }

        /// <summary>Depth (from the wall's profile) of whatever the vine lies on at (s, y): the earth, or a root it rides over.</summary>
        private static float SurfaceDepth(SculptGrid g, List<RootTube> roots, float s, float y)
        {
            var d = g.DepthAt(s, y);
            foreach (var tube in roots)
            foreach (var w in tube.Wall)
            {
                var off = new Vector2(w.x - s, w.y - y).magnitude;
                if (off < w.w * 0.95f)
                    d = Mathf.Max(d, w.z + Mathf.Sqrt(w.w * w.w - off * off) * 0.78f);
            }

            return d;
        }

        private static void LayVine(MeshBuilder stems, MeshBuilder leaves, MeshBuilder magic, SculptGrid g, List<RootTube> roots, List<Vector2> path,
            (Vector3 at, float radius, Color tint)[] lights, System.Random random, int seed, float thickness, bool pendant, List<float> hints = null)
        {
            var c = BurrowLayout.Centre;
            var spine = new List<Vector3>();
            var radii = new List<float>();
            var depths = new float[path.Count];
            for (var i = 0; i < path.Count; i++)
            {
                var (s, y) = (path[i].x, Mathf.Max(path[i].y, 0.03f));
                depths[i] = Mathf.Min(SurfaceDepth(g, roots, s, y) + 0.007f, g.EnvelopeAt(s, y) - 0.012f);
            }

            // Relax the depth so the vine bridges the gaps instead of following every dip.
            for (var pass = 0; pass < 3; pass++)
            for (var i = 1; i < path.Count - 1; i++)
                depths[i] = Mathf.Max(depths[i], (depths[i - 1] + depths[i + 1]) * 0.5f - 0.004f);
            for (var i = 0; i < path.Count; i++)
            {
                var y = Mathf.Max(path[i].y, 0.03f);
                depths[i] = Mathf.Min(depths[i], g.EnvelopeAt(path[i].x, y) - 0.012f);
                // Behind a root it winds round: hidden inside it.
                if (hints != null && hints[i] >= 0f)
                    depths[i] = Mathf.Min(depths[i], hints[i]);
                spine.Add(WallPoint(path[i].x, y, depths[i]));
                var t = i / (float)(path.Count - 1);
                radii.Add(Mathf.Lerp(0.015f, 0.004f, t * t) * thickness);
            }

            // The ink outline: the same stem, wider, just behind it.
            var outlineSpine = new List<Vector3>();
            var outlineRadii = new List<float>();
            for (var i = 0; i < spine.Count; i++)
            {
                outlineSpine.Add(spine[i] + new Vector3(spine[i].x, 0f, spine[i].z).normalized * 0.004f);
                outlineRadii.Add(radii[i] * 1.6f);
            }

            var outline = PlantMeshFactory.TubeBuilder(outlineSpine, outlineRadii, 5);
            var outlineOffset = stems.Vertices.Count;
            var outlineColour = S.Hex("#1F3A26").linear;
            for (var i = 0; i < outline.Vertices.Count; i++)
                stems.Add(outline.Vertices[i], outline.Uvs[i], outlineColour);
            foreach (var tri in outline.Triangles)
                stems.Triangles.Add(tri + outlineOffset);

            var built = PlantMeshFactory.TubeBuilder(spine, radii, 5);
            var offset = stems.Vertices.Count;
            for (var i = 0; i < built.Vertices.Count; i++)
            {
                var light = BakedLightAt(built.Vertices[i] + c, lights) / AverageBakedLight;
                var colour = (VineStem * (0.85f + 0.3f * (i % 6 < 3 ? 1f : 0f))).linear * light;
                colour.a = 1f;
                stems.Add(built.Vertices[i], built.Uvs[i], colour);
            }

            foreach (var tri in built.Triangles)
                stems.Triangles.Add(tri + offset);

            // Leaves: alternate, every 5-8 cm along the stem, smaller toward the tip; a light bud now and then.
            var along = 0f;
            var nextLeaf = Next(random, 0.03f, 0.06f);
            var side = 1f;
            for (var i = 1; i < path.Count; i++)
            {
                along += Vector2.Distance(path[i], path[i - 1]);
                var dir = (path[i] - path[i - 1]).normalized;
                if (along >= nextLeaf && (hints == null || hints[i] < 0f) && BurrowRock.KeepFade(BurrowLayout.RockAngle(path[i].x), path[i].y) > 0.99f)
                {
                    nextLeaf = along + Next(random, _leafGap.x, _leafGap.y);
                    side = -side;
                    var t = i / (float)(path.Count - 1);
                    var size = Next(random, _leafSize.x, _leafSize.y) * Mathf.Lerp(1f, 0.85f, t);
                    var normal = new Vector2(-dir.y, dir.x) * side;
                    var leafDir = (normal * 0.8f + dir * 0.6f + Vector2.down * 0.3f).normalized;
                    Leaf(leaves, g, roots, path[i], leafDir, size, depths[i], lights, random);
                }

            }

            // A pendant ends in a medium bud (3 cm) or a last big leaf.
            if (pendant)
            {
                if (random.NextDouble() < 0.5 && spine[^1].y > 1.5f)
                    Blob(magic, spine[^1] + (-new Vector3(spine[^1].x, 0f, spine[^1].z).normalized) * 0.01f, Vector3.one * 0.03f, Color.white);
                else
                    Leaf(leaves, g, roots, path[^1], Vector2.down, 0.1f, depths[^1], lights, random);
            }
        }

        /// <summary>A small leaf lying on the wall: a pointed oval from (s, y) along a direction, its tip lifted off the surface, two greens split by its vein.</summary>
        private static void Leaf(MeshBuilder b, SculptGrid g, List<RootTube> roots, Vector2 at, Vector2 dir, float size, float baseDepth, (Vector3 at, float radius, Color tint)[] lights,
            System.Random random)
        {
            var c = BurrowLayout.Centre;
            var across = new Vector2(-dir.y, dir.x);
            var tone = random.Next(LeafTones.Length);
            Vector3 P(Vector2 q, float lift)
            {
                var y = Mathf.Max(q.y, 0.03f);
                var d = Mathf.Min(Mathf.Max(baseDepth, g.DepthAt(q.x, y) + 0.006f) + lift, g.EnvelopeAt(q.x, y) - 0.01f);
                return WallPoint(q.x, y, d);
            }

            var basePoint = P(at, 0.002f);
            var mid = at + dir * (size * 0.5f);
            var left = P(mid + across * (size * 0.32f), 0.008f);
            var right = P(mid - across * (size * 0.32f), 0.008f);
            var vein = P(mid, 0.012f);
            var tip = P(at + dir * size, 0.016f);
            // Never into a station's way round (a wavier vine can swing its leaves out there).
            foreach (var q in new[] { basePoint, left, right, tip })
                if (BurrowRock.InKeepClear(q + c, q.y))
                    return;
            var lit = LeafTones[Mathf.Max(tone - 1, 0)];
            var shade = LeafTones[Mathf.Min(tone + 1, LeafTones.Length - 1)];
            void Tri(Vector3 p0, Vector3 p1, Vector3 p2, Color colour)
            {
                var light = BakedLightAt((p0 + p1 + p2) / 3f + c, lights) / AverageBakedLight;
                var col = colour.linear * light;
                col.a = 1f;
                var k = b.Vertices.Count;
                b.Add(p0, Vector2.one, col);
                b.Add(p1, Vector2.one, col);
                b.Add(p2, Vector2.one, col);
                var n = Vector3.Cross(p1 - p0, p2 - p0);
                if (Vector3.Dot(n, -new Vector3(p0.x, 0f, p0.z)) >= 0f)
                    b.Tri(k, k + 1, k + 2);
                else
                    b.Tri(k, k + 2, k + 1);
            }

            // The ink outline: the same leaf, 18 % bigger, just behind.
            Vector3 O(Vector2 q, float lift) => P(at + (q - at) * 1.18f - dir * (size * 0.05f), lift - 0.003f);
            var ink = S.Hex("#1F3A26");
            // An oval, never a spike: five stations along it, widest just before the middle, a rounded tip.
            float[] us = { 0f, 0.22f, 0.5f, 0.8f, 1f };
            float[] ws = { 0f, 0.3f, 0.36f, 0.24f, 0f };
            // Lifted off the wall toward the tip, so the leaves stand in relief.
            float[] lifts = { 0.004f, 0.014f, 0.025f, 0.033f, 0.04f };
            for (var k = 0; k < us.Length - 1; k++)
            {
                Vector2 Edge(int q, float sign) => at + dir * (us[q] * size) + across * (ws[q] * size * sign);
                Vector2 Spine(int q) => at + dir * (us[q] * size);
                Tri(O(Spine(k), lifts[k]), O(Edge(k, 1f), lifts[k]), O(Edge(k + 1, 1f), lifts[k + 1]), ink);
                Tri(O(Spine(k), lifts[k]), O(Edge(k + 1, 1f), lifts[k + 1]), O(Spine(k + 1), lifts[k + 1]), ink);
                Tri(O(Spine(k), lifts[k]), O(Edge(k + 1, -1f), lifts[k + 1]), O(Edge(k, -1f), lifts[k]), ink);
                Tri(O(Spine(k), lifts[k]), O(Spine(k + 1), lifts[k + 1]), O(Edge(k + 1, -1f), lifts[k + 1]), ink);
                Tri(P(Spine(k), lifts[k] + 0.003f), P(Edge(k, 1f), lifts[k]), P(Edge(k + 1, 1f), lifts[k + 1]), lit);
                Tri(P(Spine(k), lifts[k] + 0.003f), P(Edge(k + 1, 1f), lifts[k + 1]), P(Spine(k + 1), lifts[k + 1] + 0.003f), lit);
                Tri(P(Spine(k), lifts[k] + 0.003f), P(Edge(k + 1, -1f), lifts[k + 1]), P(Edge(k, -1f), lifts[k]), shade);
                Tri(P(Spine(k), lifts[k] + 0.003f), P(Spine(k + 1), lifts[k + 1] + 0.003f), P(Edge(k + 1, -1f), lifts[k + 1]), shade);
            }

            _ = basePoint;
            _ = left;
            _ = right;
            _ = vein;
            _ = tip;
            // The light vein, base to tip.
            var veinColour = S.Hex("#B8E070");
            var veinSide = across * 0.0025f;
            Tri(P(at + veinSide, 0.0135f), P(at - veinSide, 0.0135f), P(at + dir * (size * 0.85f), 0.017f), veinColour);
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
                if (Mathf.Sin(theta) > 0.85f && buds.Count < 1)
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
                radii.Add(0.006f);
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
                // A root that arches over another stands off the earth: the earth stays back, a dark gap under it.
                if (centre - radius > EarthFront(g, s, Mathf.Max(y, 0f)) + 0.03f)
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
                basis *= Mathf.Lerp(1.13f, 1f, Mathf.SmoothStep(0f, 1f, (y - 0.9f) / 0.4f));
                // Two broad ochre veins in the rests (40-60 cm), so the calm earth breathes.
                if (BurrowRoots.Zone(s) == 0)
                {
                    var vein = Mathf.Abs(Mathf.Repeat(s + 0.12f * Mathf.Sin(y * 2.3f), 0.9f) - 0.45f);
                    if (vein < 0.2f + 0.05f * Mathf.Sin(y * 3.1f))
                        basis = Color.Lerp(basis, S.Hex("#B07040"), 0.6f);
                }

                var colour = band == 2 ? basis * 1.1f : band == 1 ? basis * 0.84f : Color.Lerp(basis * 0.6f, S.Hex("#5A2A3A"), 0.5f);
                // A warm rim on the edges that look up to the amber.
                if (n.y > 0.62f)
                    colour = Color.Lerp(colour, S.Hex("#C97A4A"), 0.55f);
                // Pebbles in the earth: pale, an inked edge, lit on top.
                const float pebbleCell = 0.16f;
                var gx = Mathf.Floor(s / pebbleCell);
                var gy = Mathf.Floor(y / pebbleCell);
                if (BurrowRock.Hash(gx * 1.7f + 3f, gy * 0.9f + 11f) < (BurrowRoots.Zone(s) == 0 ? 0.2f : 0.1f))
                {
                    var site = new Vector2((gx + 0.25f + 0.5f * BurrowRock.Hash(gx, gy + 5f)) * pebbleCell, (gy + 0.25f + 0.5f * BurrowRock.Hash(gy, gx + 2f)) * pebbleCell);
                    var radius = 0.014f + 0.02f * BurrowRock.Hash(gx + 4f, gy);
                    var offset = new Vector2(s, y) - site;
                    offset.x *= 0.8f;
                    var dist = offset.magnitude;
                    if (dist < radius + 0.004f)
                        colour = dist > radius ? EarthInk : offset.y > radius * 0.3f ? EarthTones[2] * 1.15f : EarthTones[2] * 0.9f;
                    else if (dist < radius + 0.011f && offset.y < -radius * 0.2f)
                        colour *= 0.62f; // its shadow, under it
                }

                // The ink where the earth meets a root (bilinear, so the line is smooth).
                var cu = Mathf.Clamp((s - g.S0) / cell, 0f, cols - 1.001f);
                var cv = Mathf.Clamp(y / cell, 0f, rows - 1.001f);
                var ci = (int)cu;
                var cj = (int)cv;
                cu -= ci;
                cv -= cj;
                var line = Mathf.Lerp(Mathf.Lerp(contact[cj * cols + ci], contact[cj * cols + ci + 1], cu), Mathf.Lerp(contact[(cj + 1) * cols + ci], contact[(cj + 1) * cols + ci + 1], cu), cv);
                // Round the hero bud the earth warms (1.2 m), so the focus reads lighter, not as a dark heap.
                if (_hero.x >= 0f)
                {
                    var glowDistance = new Vector2(s - _hero.x, y - _hero.y).magnitude;
                    colour = Color.Lerp(colour, S.Hex("#C97A4A"), 0.25f * Mathf.Clamp01(1f - glowDistance / 1.2f));
                }

                // The mending seals' plates: a disc of paler, packed earth with an inked rim.
                foreach (var (ss, sy, size) in _seals)
                {
                    var dist = new Vector2(s - ss, y - sy).magnitude;
                    if (dist < size * 1.55f)
                        colour = dist > size * 1.45f ? EarthInk : S.Hex("#C9A770") * (0.92f + 0.08f * (y - sy + size) / size);
                }

                // Cracks: an inked line, moss growing along one lip.
                foreach (var crack in _cracks)
                {
                    var bestDistance = float.MaxValue;
                    var sideOf = 0f;
                    for (var k = 1; k < crack.points.Length; k++)
                    {
                        var a = crack.points[k - 1];
                        var ab = crack.points[k] - a;
                        var q = new Vector2(s, y);
                        var tt = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                        var dd = Vector2.Distance(q, a + ab * tt);
                        if (dd < bestDistance)
                        {
                            bestDistance = dd;
                            sideOf = ab.x * (q - a).y - ab.y * (q - a).x;
                        }
                    }

                    var width = 0.004f + 0.002f * Mathf.PerlinNoise(s * 20f, y * 20f);
                    // Pads, not a line: the moss only where the noise allows, up to 6 cm wide.
                    var pad = Mathf.PerlinNoise(s * 7f + 13f, y * 7f + 2f);
                    var reach = pad > 0.48f ? 0.06f * Mathf.Clamp01((pad - 0.48f) / 0.2f) * crack.moss : 0f;
                    if (bestDistance < width)
                        colour = BarkInk;
                    else if (sideOf * crack.side > 0f && bestDistance < reach)
                        colour = bestDistance > reach - 0.005f ? MossRim : MossMiddle;
                }

                // A flat moss patch (40 cm) at the foot of every main root, its rim toward the light.
                foreach (var foot in _feet)
                {
                    var e = new Vector2((s - foot) / 0.2f, (y - 0.1f) / 0.13f).magnitude + 0.15f * Mathf.PerlinNoise(s * 9f, y * 9f);
                    if (e < 1f)
                        colour = e > 0.95f ? EarthInk : e > 0.86f && y > 0.1f ? MossRim : band == 2 ? MossLight : S.Hex("#3F7A3A");
                }

                // Moss patches painted on the earth: more near the floor (damp) and along the roots, which it binds to the earth.
                var near = Mathf.Clamp01(1f - (line + 0.011f) / 0.08f);
                float Mossy(float ms, float my, float joint) => Mathf.PerlinNoise(ms * 1.6f + 40f, my * 1.6f + 12f) * 0.6f + Mathf.PerlinNoise(ms * 5f + 3f, my * 5f + 8f) * 0.15f
                                                         + 0.52f * joint + 0.16f * Mathf.Clamp01(1f - my / 0.9f);
                var mossy = Mossy(s, y, near);
                if (mossy > 0.7f)
                {
                    // The rim: 1 cm on the side facing the light (up and to the left), dark on the far side.
                    var toward = Mossy(s - 0.006f, y + 0.008f, near);
                    var away = Mossy(s + 0.006f, y - 0.008f, near);
                    colour = toward <= 0.7f ? MossRim : away <= 0.7f ? MossDeep : band == 2 ? MossLight : band == 1 ? MossMiddle : MossDeep;
                }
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
                // The roots' shadow on the earth: dark gaps behind and under the tangle.
                colour = Color.Lerp(colour, S.Hex("#3A2026"), 0.4f * EarthShadeAt(s, y));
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
            var pillow = Mathf.PerlinNoise(s * 1.1f + 11f, y * 1.25f + 4f) * 0.3f + Mathf.PerlinNoise(s * 2.6f + 2f, y * 2.8f + 9f) * 0.06f;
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
        /// <summary>The old vault's height at r as its mesh draws it (AlturasBurrow: a lathe of 16 rings from the hatch to the edge).</summary>
        private static float DrawnVaultHeight(float r)
        {
            var r0 = BurrowLayout.HatchRadius + 0.02f;
            var t = Mathf.Clamp((r - r0) / (CeilingEdge - r0) * 16f, 0f, 15.999f);
            var i = Mathf.FloorToInt(t);
            var ra = Mathf.Lerp(r0, CeilingEdge, i / 16f);
            var rb = Mathf.Lerp(r0, CeilingEdge, (i + 1) / 16f);
            return Mathf.Lerp(CeilingHeight(ra), CeilingHeight(rb), t - i);
        }

        private static MeshBuilder EarthCeiling(int bay, float from, float to, (Vector3 at, float radius, Color tint)[] lights)
        {
            var b = new MeshBuilder();
            var c = BurrowLayout.Centre;
            const int rings = 60;
            const int across = 70;
            var inner = 0.58f;
            var outer = CeilingEdge + 0.01f;
            for (var j = 0; j <= rings; j++)
            {
                var r = Mathf.Lerp(inner, outer, j / (float)rings);
                // Overlapping the next bay a little, so no strip of the old vault shows at a seam.
                var a0 = from - 0.6f;
                var a1 = to + 0.6f;
                for (var i = 0; i <= across; i++)
                {
                    var u = i / (float)across;
                    var angle = Mathf.Lerp(a0, a1, u);
                    var arc = angle * Mathf.Deg2Rad * r;
                    var edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) * 8f) * Mathf.SmoothStep(0f, 1f, (outer - r) / 0.25f) * Mathf.SmoothStep(0f, 1f, (r - inner) / 0.2f);
                    var lump = (0.012f + 0.04f * Mathf.PerlinNoise(arc * 2.2f + 3f, r * 2.2f)) * edge;
                    // Under the old painted vault as it is drawn (16 straight rings, lower than the curve between them), so its
                    // gill stripes never show through (Bryan 2026-12-01: "se ve como malla").
                    var p = BurrowLayout.At(r, angle, Mathf.Min(CeilingHeight(r), DrawnVaultHeight(r)) - 0.006f - lump) - c;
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
            // A warm pool on the floor along the focus of the wall, so its foot never sinks into the dark.
            FloorPool(glow, BurrowLayout.At(BurrowLayout.InnerRadius - 0.55f, BurrowRoots.FocusAngle, 0.048f), 1.2f, _poolAmberCeiling);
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
            CutDoorway(house.transform);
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
                if (!BurrowRoots.InAmberBay(angle))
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
