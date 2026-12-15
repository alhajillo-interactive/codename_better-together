// V2 editor tool: the sculpted rock of the gnomes' burrow (Docs/v2/escenario/CONTEXTO.md §6, references in
// Docs/v2/escenario/referencias). The rock face of AlturasBurrow (RockHeight: a few big masses, 0.11-0.4 m of relief) reads flat;
// a sculpted bay replaces it with a dense faceted mesh (3 cm): slabs in tilted strata, each block with its own lean, a rounded
// lip and an undercut (ledges and overhangs), chiselled facets, chips; moss painted on the ledges, the cracks and the foot, moss
// cushions on the bigger ledges and along the floor, roots and flowering vines from the vault, ferns and mushrooms in the cracks.
// Visual only: the collision stays the boxes of BurrowLayout.BuildColliders, and the sculpt never stands in front of them (its
// depth is capped by raycasts against those colliders; BurrowSculptTools.Verify checks it again on the built mesh).
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>Where the sculpted bays are and the shape of their rock.</summary>
    internal static class BurrowRock
    {
        /// <summary>
        /// The sculpted bays (wall angles, counter-clockwise), the whole ring: each seam sits behind a buttress (22, 95, 128, 240,
        /// 322) or the chimney's flank (197), where the two bays fade into the same old relief. The stump bay (the first pass,
        /// approved by Bryan on 2026-11-30) stays first so it keeps its random draws. The last bay stops just short of 22 + 360:
        /// RockS starts again from 0 there.
        /// </summary>
        internal static readonly (float from, float to)[] Bays =
        {
            (197f, 243f), (243f, 322f), (322f, 381.9f), (22f, 95f), (95f, 128f), (128f, 197f),
        };

        /// <summary>True where the floor of the bench or the alcove covers the foot of the wall up to this height.</summary>
        internal static bool UnderFurniture(float angle, float y)
        {
            var bench = Mathf.DeltaAngle(BurrowLayout.BenchFrom - 3f, angle) > 0f && Mathf.DeltaAngle(angle, BurrowLayout.BenchTo + 3f) > 0f;
            var alcove = Mathf.DeltaAngle(BurrowLayout.AlcoveFrom - 2f, angle) > 0f && Mathf.DeltaAngle(angle, BurrowLayout.AlcoveTo + 2f) > 0f;
            return (bench && y < BurrowLayout.BenchTop + 0.1f) || (alcove && y < BurrowLayout.AlcoveRise + 0.12f);
        }

        /// <summary>
        /// Step of the bay's sampling grid (metres): the collision envelope, the depth the moss, roots and ferns read, and the
        /// mortar behind the stones (drawn at three steps).
        /// </summary>
        internal const float Step = 0.04f;
        // AlturasDressing.RockBay's grid step: the bay ends snap to its columns, so the two meshes meet without overlapping.
        private const float OldStep = 0.055f;
        /// <summary>Rows above the wall top, pinned to the vault: the rock grows into the ceiling with a ragged edge.</summary>
        internal const float Lift = 0.45f;
        /// <summary>Shallowest rock (relief from the wall's profile): the clay behind a bay is flat (HobbitWall), the stalk 2.3 cm out.</summary>
        internal const float Floor = 0.012f;
        /// <summary>The rock may reach this far into the room above the reach of the gnomes (from 2.2 to 2.55 m).</summary>
        internal const float EaveDepth = 0.48f;
        /// <summary>
        /// Above this height the rock may stand in front of the wall collision (Bryan, 2026-11-30: more relief, accepting that a
        /// tower of three or a thrown gnome can clip into it there); below it, never.
        /// </summary>
        internal const float FreeFrom = 1.3f;
        /// <summary>
        /// The extra depth starts this far above FreeFrom: a big mass's face spans up to about 0.4 m, and one running from a
        /// corner in the free zone down to one below it must not pass the collision at FreeFrom.
        /// </summary>
        internal const float FreeMargin = 0.4f;
        /// <summary>How far the rock may stand out above FreeFrom (metres from the wall's profile), reached over 0.3 m.</summary>
        internal const float FreeDepth = 0.42f;
        /// <summary>The relief fades into the old rock over this length at each end of a bay.</summary>
        internal const float Seam = 0.4f;


        /// <summary>
        /// The carved-rock option (Bryan, 2026-11-30: "guarda esta opción"): true builds it all round the room; false brings
        /// back the old rock face, boulders and plants, untouched. Kept while the root-and-earth burrow is tried instead.
        /// </summary>
        internal static readonly bool Enabled = false;

        /// <summary>True when a wall angle is inside a sculpted bay.</summary>
        internal static bool Covers(float angle)
        {
            // With the rock off, the root-and-earth bays (AlturasBurrowRoots.cs) take its hooks.
            if (!Enabled)
                return BurrowRoots.Covers(angle);
            foreach (var (from, to) in Bays)
                if (Mathf.DeltaAngle(from, angle) >= 0f && Mathf.DeltaAngle(angle, to) >= 0f)
                    return true;
            return false;
        }

        /// <summary>True when the old rock face must not draw at s (metres along the face): inside a bay, snapped to its grid.</summary>
        internal static bool Hides(float s)
        {
            if (!Enabled)
                return BurrowRoots.Hides(s);
            foreach (var (from, to) in Bays)
                if (s >= SFrom(from) - 1e-4f && s <= STo(to) + 1e-4f)
                    return true;
            return false;
        }

        internal static float SFrom(float from) => Snap(BurrowLayout.RockS(from));
        internal static float STo(float to) => Snap(BurrowLayout.RockS(to));

        private static float Snap(float s)
        {
            var cell = BurrowLayout.RockLength / Mathf.CeilToInt(BurrowLayout.RockLength / OldStep);
            return Mathf.Round(s / cell) * cell;
        }

        /// <summary>0 at a wall prop's flat patch (the old RockKeepOut), 1 clear of every prop.</summary>
        internal static float KeepFade(float angle, float y)
        {
            var fade = 1f;
            foreach (var (ka, ky, kr) in BurrowLayout.RockKeepOut)
            {
                var dist = new Vector2(Mathf.DeltaAngle(angle, ka) * Mathf.Deg2Rad * BurrowLayout.InnerRadius, y - ky).magnitude;
                // A short falloff: the flat patch hugs the prop (the old rock used 0.25 m).
                fade *= Mathf.SmoothStep(0f, 1f, (dist - kr * 0.85f) / 0.12f);
            }

            return fade;
        }

        internal static float Hash(float x, float y)
        {
            var h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        private static float Square(float x) => x * x;

        // The masses: Voronoi cells about this wide and tall (metres), wider than tall, like the reference.
        // Bryan, 2026-11-30: bigger masses, mixed with flat zones.
        private const float MassWidth = 1.35f;
        private const float MassHeight = 0.85f;
        /// <summary>Share of the masses that are flat zones: low, nearly level slabs between the big carved ones.</summary>
        private const float FlatShare = 0.35f;

        /// <summary>
        /// One mass of the carved rock (a Voronoi cell of the sites below): its outline in the wall's frame (s, y), the peak its
        /// faces fall from, how far it stands out, its colour. Every outline vertex falls from the peak at its own steepness, so
        /// the fan of faces from the peak to the outline is chiselled, each face a flat plane with straight ridges.
        /// </summary>
        internal sealed class Mass
        {
            public Vector2[] Outline;
            public Vector2 Peak, Key;
            public float Base, Steepness = 1f;
            public int Tone;

            /// <summary>The carving at a point (metres from the shallowest rock): the peak, falling to the outline.</summary>
            public float Raw(Vector2 p, int vertex)
            {
                var steep = Steepness * (vertex < 0 ? AverageSteep : 0.28f + 0.3f * Hash(Key.x + vertex * 1.7f, Key.y + 9.3f));
                return Mathf.Max(Base + 0.04f - steep * (p - Peak).magnitude, Foot(p.y));
            }
        }

        private const float AverageSteep = 0.43f;

        // A rock foot at the floor: the lowest masses always stand out, for the moss to lean on.
        private static float Foot(float y) => 0.18f * (1f - y / 0.3f);

        /// <summary>The site of mass (i, j) in the wall's frame: rows shifted half a cell every other row, jittered in the cell.</summary>
        private static Vector2 Site(int i, int j) =>
            new((i + (j & 1) * 0.5f + 0.15f + 0.7f * Hash(i + 0.31f, j + 4.7f)) * MassWidth, (j + 0.15f + 0.7f * Hash(i + 8.9f, j + 0.53f)) * MassHeight);

        private static Mass MassAt(int i, int j)
        {
            var site = Site(i, j);
            var h1 = Hash(i + 0.37f, j + 0.71f);
            var h3 = Hash(i + 4.13f, j + 0.29f);
            // A flat zone: set back, its faces barely tilted, so it reads as a broad plane between the carved masses.
            if (Hash(i + 5.5f, j + 2.2f) < FlatShare)
                return new Mass
                {
                    Key = new Vector2(i, j), Peak = site, Base = 0.01f + 0.04f * h1, Steepness = 0.2f,
                    Tone = Mathf.Clamp(Mathf.FloorToInt(Hash(i + 9.1f, j + 4.3f) * 5f), 0, 4),
                };
            return new Mass
            {
                Key = new Vector2(i, j),
                Peak = site + new Vector2((Hash(i + 2.2f, j + 1.1f) - 0.5f) * 0.25f * MassWidth, (Hash(i + 3.3f, j + 6.1f) - 0.5f) * 0.25f * MassHeight),
                Base = 0.1f + 0.2f * h1 + 0.04f * h3 * Mathf.Clamp01(1f - site.y / 1.2f),
                Tone = Mathf.Clamp(Mathf.FloorToInt(Hash(i + 9.1f, j + 4.3f) * 5f), 0, 4),
            };
        }

        /// <summary>The carving at s and y (the mass whose site is nearest), with its tone and how close to a cleft (0-1).</summary>
        internal static float Carve(float s, float y, out int tone, out float crease, out Vector2 slope)
        {
            var ci = Mathf.FloorToInt(s / MassWidth);
            var cj = Mathf.FloorToInt(y / MassHeight);
            float best = float.MaxValue, second = float.MaxValue;
            var key = Vector2Int.zero;
            var p = new Vector2(s, y);
            for (var dj = -1; dj <= 1; dj++)
            for (var di = -2; di <= 2; di++)
            {
                var d = (Site(ci + di, cj + dj) - p).sqrMagnitude;
                if (d < best)
                {
                    second = best;
                    best = d;
                    key = new Vector2Int(ci + di, cj + dj);
                }
                else if (d < second)
                {
                    second = d;
                }
            }

            var mass = MassAt(key.x, key.y);
            tone = mass.Tone;
            crease = Mathf.Clamp01(1f - (Mathf.Sqrt(second) - Mathf.Sqrt(best)) / 0.06f);
            slope = Vector2.zero;
            return mass.Raw(p, -1);
        }

        /// <summary>
        /// The masses covering s0-s1 from the floor to the top: each Voronoi cell clipped by its neighbours' bisectors and the
        /// bay's box, shrunk by 6 mm (a hairline cleft), every edge split at its middle so the fan has twice the faces.
        /// </summary>
        internal static List<Mass> Masses(float s0, float s1, float top)
        {
            var list = new List<Mass>();
            var i0 = Mathf.FloorToInt(s0 / MassWidth) - 2;
            var i1 = Mathf.CeilToInt(s1 / MassWidth) + 2;
            var j1 = Mathf.CeilToInt(top / MassHeight) + 1;
            for (var j = -1; j <= j1; j++)
            for (var i = i0; i <= i1; i++)
            {
                var site = Site(i, j);
                var poly = new List<Vector2>
                {
                    site + new Vector2(-2f * MassWidth, -2f * MassHeight), site + new Vector2(2f * MassWidth, -2f * MassHeight),
                    site + new Vector2(2f * MassWidth, 2f * MassHeight), site + new Vector2(-2f * MassWidth, 2f * MassHeight),
                };
                for (var dj = -2; dj <= 2 && poly.Count >= 3; dj++)
                for (var di = -3; di <= 3 && poly.Count >= 3; di++)
                {
                    if (di == 0 && dj == 0)
                        continue;
                    var other = Site(i + di, j + dj);
                    poly = Clip(poly, (site + other) / 2f, other - site);
                }

                poly = Clip(poly, new Vector2(s0, 0f), new Vector2(-1f, 0f));
                poly = Clip(poly, new Vector2(s1, 0f), new Vector2(1f, 0f));
                poly = Clip(poly, new Vector2(0f, -0.04f), new Vector2(0f, -1f));
                poly = Clip(poly, new Vector2(0f, top), new Vector2(0f, 1f));
                if (poly.Count < 3)
                    continue;
                var centre = Vector2.zero;
                foreach (var q in poly)
                    centre += q;
                centre /= poly.Count;
                var outline = new List<Vector2>();
                for (var k = 0; k < poly.Count; k++)
                {
                    var a = Vector2.MoveTowards(poly[k], centre, 0.006f);
                    var b = Vector2.MoveTowards(poly[(k + 1) % poly.Count], centre, 0.006f);
                    outline.Add(a);
                    if ((b - a).magnitude > 0.18f)
                        outline.Add((a + b) / 2f);
                }

                var mass = MassAt(i, j);
                mass.Outline = outline.ToArray();
                // The peak stays inside its (clipped) cell.
                mass.Peak = Vector2.Lerp(centre, mass.Peak, 0.5f);
                list.Add(mass);
            }

            return list;
        }

        /// <summary>Keeps the part of a convex polygon on the side of the line (through a point) that the normal points away from.</summary>
        private static List<Vector2> Clip(List<Vector2> poly, Vector2 point, Vector2 normal)
        {
            var result = new List<Vector2>();
            for (var k = 0; k < poly.Count; k++)
            {
                var a = poly[k];
                var b = poly[(k + 1) % poly.Count];
                var da = Vector2.Dot(a - point, normal);
                var db = Vector2.Dot(b - point, normal);
                if (da <= 0f)
                    result.Add(a);
                if ((da <= 0f) != (db <= 0f))
                    result.Add(Vector2.Lerp(a, b, da / (da - db)));
            }

            return result;
        }

        /// <summary>
        /// A carving (metres from the shallowest rock) placed at s and y: scaled into the collision envelope and eased under it
        /// (never above), flattened to the old patch behind a wall prop, kept behind the clay masses.
        /// </summary>
        internal static float Fit(SculptGrid g, float s, float y, float raw)
        {
            var angle = BurrowLayout.RockAngle(s);
            // 1.5 cm short of the envelope: the faces between two fitted corners never reach past it.
            var envelope = g.EnvelopeAt(s, y) - 0.015f;
            var scale = Mathf.Clamp((envelope - Floor) / 0.28f, 0.6f, 1.3f);
            var d = Floor + raw * scale;
            const float k = 0.04f;
            var h = Mathf.Clamp01(0.5f + 0.5f * (envelope - d) / k);
            d = Mathf.Lerp(envelope, d, h) - k * h * (1f - h);
            d = Mathf.Max(d, Floor);
            d = Mathf.Lerp(BurrowLayout.RockInset, d, KeepFade(angle, y));
            var mass = BurrowLayout.MassDepth(angle, y);
            if (mass > 0f)
                d = Mathf.Min(d, Mathf.Max(BurrowLayout.RockInset, mass - 0.04f));
            // Never into a station's way round (the stool under the window stands close to the wall): step back until clear.
            for (var tries = 0; tries < 40 && d > Floor && InKeepClear(BurrowLayout.At(BurrowLayout.WallRadius(y) - d, angle, y), y); tries++)
                d -= 0.01f;
            return d;
        }

        private static (Vector2 a, Vector2 b, float radius, float top)[] _keep;

        /// <summary>True when a wall point (world) is inside a station's keep-clear cylinder, up to its top and 0.4 m more.</summary>
        internal static bool InKeepClear(Vector3 point, float y)
        {
            _keep ??= BurrowLayout.FloorKeepClear();
            var p = new Vector2(point.x, point.z);
            foreach (var (ka, kb, radius, top) in _keep)
            {
                if (y > top + 0.4f)
                    continue;
                var ab = kb - ka;
                var t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - ka, ab) / ab.sqrMagnitude) : 0f;
                if (Vector2.Distance(p, ka + ab * t) < radius + 0.02f)
                    return true;
            }

            return false;
        }

        /// <summary>The rock's depth from the wall's profile at s and y (for the moss, roots and ferns), with its tone and clefts.</summary>
        internal static float FinalDepth(SculptGrid g, float s, float y, out int tone, out float crease, out Vector2 slope)
        {
            var raw = Carve(s, y, out tone, out crease, out slope);
            crease *= KeepFade(BurrowLayout.RockAngle(s), y);
            return Fit(g, s, y, raw);
        }

        /// <summary>The burrow's wall collision (not the stations): the sculpt stays behind these.</summary>
        internal static bool IsWallCollider(Collider collider)
        {
            if (collider.isTrigger)
                return false;
            var name = collider.name;
            return name == "Pared" || name == "Roca" || name == "RocaBloque" || name == "Chimenea" || name == "BocaFuego" || name.StartsWith("Contrafuerte") ||
                   name.StartsWith("Jamba") || name.StartsWith("RocaRaices");
        }

        /// <summary>Distance from the room's axis of the first wall collider at a wall angle and height (by a ray from the room).</summary>
        internal static float WallColliderRadius(float angle, float y, RaycastHit[] hits)
        {
            const float from = 2.6f;
            var origin = BurrowLayout.At(from, angle, y);
            var a = angle * Mathf.Deg2Rad;
            var count = Physics.RaycastNonAlloc(origin, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), hits, 3f, ~0, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            for (var i = 0; i < count; i++)
                if (IsWallCollider(hits[i].collider))
                    best = Mathf.Min(best, from + hits[i].distance);
            return best;
        }
    }

    /// <summary>One sculpted bay's grid: positions and depths shared by the rock, its moss and its life.</summary>
    internal sealed class SculptGrid
    {
        public int Columns, Rows;
        public float S0, S1, Top;
        public float[] Depth, Envelope, Crack, Tone, Under, Fade;
        public Vector3[] Points;
        public bool[] Hidden, Pinned;

        public int Index(int i, int j) => j * (Columns + 1) + i;
        public float SAt(int i) => Mathf.Lerp(S0, S1, i / (float)Columns);
        public float YAt(int j) => Top * j / Rows;

        /// <summary>Rock depth (from the wall's profile) at s and y, bilinear on the grid.</summary>
        public float DepthAt(float s, float y) => Sample(Depth, s, y);
        public float EnvelopeAt(float s, float y) => Sample(Envelope, s, y);

        private float Sample(float[] values, float s, float y)
        {
            var u = Mathf.Clamp((s - S0) / (S1 - S0) * Columns, 0f, Columns - 0.001f);
            var v = Mathf.Clamp(y / Top * Rows, 0f, Rows - 0.001f);
            var i = (int)u;
            var j = (int)v;
            var fu = u - i;
            var fv = v - j;
            return Mathf.Lerp(Mathf.Lerp(values[Index(i, j)], values[Index(i + 1, j)], fu), Mathf.Lerp(values[Index(i, j + 1)], values[Index(i + 1, j + 1)], fu), fv);
        }
    }

    internal static partial class AlturasDressing
    {
        // One carved rock (Bryan's reference, 2026-11-30): a warm earth rock in a few close tones, ochre and red-clay masses here
        // and there; warm red-brown shadows, never grey; the faces of the steps painted near-black, like ink round each mass.
        // Painted in sRGB and converted to linear for the vertex colours (the project is linear).
        private static readonly Color[] RockTones = { S.Hex("#A88C72"), S.Hex("#A08268"), S.Hex("#B39672"), S.Hex("#B8946A"), S.Hex("#A27C64") };
        private static readonly Color RockShadowTint = new(1f, 0.84f, 0.74f);
        private static readonly Color RockInk = S.Hex("#35241C");
        private static readonly Color MossLit = S.Hex("#9CC25A");
        private static readonly Color MossMid = S.Hex("#6A9A48");
        private static readonly Color MossShade = S.Hex("#3E6E58");

        private static void SculptedBays(Transform house)
        {
            if (!BurrowRock.Enabled)
            {
                RootBays(house);
                return;
            }

            var root = new GameObject("RocaEsculpida").transform;
            root.SetParent(house, false);
            Physics.SyncTransforms();
            for (var b = 0; b < BurrowRock.Bays.Length; b++)
                SculptBay(root, b, BurrowRock.Bays[b].from, BurrowRock.Bays[b].to);
        }

        /// <summary>Plain painted material on the plant shader: the vertex colour is the colour seen (no shadow tint, no wind).</summary>
        private static Material SculptMat(string name, string root, string tip)
        {
            var material = S.Plant(name, root, tip, tip, 0f, "#FFFFFF", 0f, wind: 0f);
            material.SetColor("_ShadowTint", Color.white);
            material.SetFloat("_Translucency", 0f);
            return material;
        }

        private static void SculptBay(Transform root, int bay, float from, float to)
        {
            var c = BurrowLayout.Centre;
            var grid = SculptBayGrid(bay, from, to);
            var lights = BakedLights();

            var builder = ChiselledMasses(grid, lights, null);
            var mesh = builder.ToMesh($"Madriguera_RocaEsculpida{bay}");
            mesh.RecalculateNormals();
            var rock = S.Spawn(root, "ParedEsculpida", PlantMeshFactory.Save(mesh), SculptMat("MadrigueraRocaEsculpida", "#FFFFFF", "#FFFFFF"), c, Quaternion.identity, 1f);
            var renderer = rock.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            SculptMoss(root, bay, grid, lights);
            SculptLife(root, bay, grid, lights);
        }

        /// <summary>A point of the wall's frame (s along, y up, z into the room) relative to Centre, never above the vault.</summary>
        private static Vector3 WallPoint(float s, float y, float z)
        {
            var r = BurrowLayout.WallRadius(y) - z;
            return BurrowLayout.At(r, BurrowLayout.RockAngle(s), Mathf.Min(y, CeilingHeight(r))) - BurrowLayout.Centre;
        }

        /// <summary>
        /// The colour of one facet: three values from the raking light (warm shadows) on the mass's own tone; the faces of the
        /// steps (turned sideways or down) near-black like ink; moss on the faces looking up, in patches, and at the foot.
        /// </summary>
        private static Color FacetColour(Vector3 normal, Vector3 shape, Vector3 toLight, Vector3 world, int tone)
        {
            var basis = RockTones[Mathf.Clamp(tone, 0, RockTones.Length - 1)];
            var lambert = Vector3.Dot(normal, toLight);
            var band = lambert > 0.72f ? 2 : lambert > 0.38f ? 1 : 0;
            var colour = band == 2 ? basis * 1.12f : band == 1 ? basis * 0.84f : basis * 0.56f * RockShadowTint;
            var c = BurrowLayout.Centre;
            var s = BurrowLayout.RockS(Mathf.Atan2(world.z - c.z, world.x - c.x) * Mathf.Rad2Deg);
            var moss = Mathf.PerlinNoise(s * 1.3f + 31f, world.y * 1.3f + 5f);
            // A step's face: the rock turns away from the room (sideways or under a ledge).
            if (shape.z < 0.4f && shape.y < 0.35f)
                return Color.Lerp(colour, RockInk, 0.8f);
            if ((normal.y > 0.45f && moss > 0.42f) || (world.y < 0.06f + 0.2f * moss && normal.y > -0.2f))
                return band == 2 ? MossLit : band == 1 ? MossMid : MossShade;
            return colour;
        }

        /// <summary>
        /// The carved rock's masses on a bay's grid: one per Voronoi cell (BurrowRock.Masses), a chiselled fan of flat faces from
        /// its peak and its sides down to the wall, so neighbouring masses meet in steps; each face painted from its own normal.
        /// keep (optional) picks which masses are built (the root bays mix a few with the earth).
        /// </summary>
        internal static MeshBuilder ChiselledMasses(SculptGrid grid, (Vector3 at, float radius, Color tint)[] lights, System.Predicate<BurrowRock.Mass> keep)
        {
            var c = BurrowLayout.Centre;
            var builder = new MeshBuilder();
            var toLight = BurrowLayout.RockLight;
            void Face(Vector3 a, Vector3 b, Vector3 z, int tone)
            {
                var mid = (a + b + z) / 3f;
                var inward = -new Vector3(mid.x, 0f, mid.z).normalized;
                var normal = Vector3.Cross(b - a, z - a);
                if (normal.sqrMagnitude < 1e-10f)
                    return;
                if (Vector3.Dot(normal, inward) < 0f)
                {
                    (b, z) = (z, b);
                    normal = -normal;
                }

                normal.Normalize();
                var along = new Vector3(-inward.z, 0f, inward.x);
                var local = new Vector3(Vector3.Dot(normal, along), normal.y, Vector3.Dot(normal, inward));
                var colour = FacetColour(local, local, toLight, mid + c, tone);
                colour = colour.linear * (BakedLightAt(mid + c, lights) / AverageBakedLight);
                colour.a = 1f;
                var k = builder.Vertices.Count;
                builder.Add(a, Vector2.zero, colour);
                builder.Add(b, Vector2.zero, colour);
                builder.Add(z, Vector2.zero, colour);
                builder.Tri(k, k + 1, k + 2);
            }

            foreach (var mass in BurrowRock.Masses(grid.S0, grid.S1, BurrowLayout.WallTop - 0.01f))
            {
                if (keep != null && !keep(mass))
                    continue;
                var outline = mass.Outline;
                var n = outline.Length;
                var fire = false;
                foreach (var q in outline)
                    fire |= BurrowLayout.InFireMouth(BurrowLayout.RockAngle(q.x), q.y);
                var peakDepth = BurrowRock.Fit(grid, mass.Peak.x, mass.Peak.y, mass.Raw(mass.Peak, -1));
                if (fire || BurrowLayout.MassDepth(BurrowLayout.RockAngle(mass.Peak.x), mass.Peak.y) > peakDepth + 0.08f)
                    continue;
                var peak = WallPoint(mass.Peak.x, mass.Peak.y, peakDepth);
                var front = new Vector3[n];
                var back = new Vector3[n];
                for (var k = 0; k < n; k++)
                {
                    var q = outline[k];
                    // Never higher than the peak: the faces always fall from it.
                    var d = Mathf.Min(BurrowRock.Fit(grid, q.x, q.y, mass.Raw(q, k)), peakDepth);
                    front[k] = WallPoint(q.x, q.y, d);
                    back[k] = WallPoint(q.x, q.y, BurrowRock.Floor - 0.004f);
                }

                for (var k = 0; k < n; k++)
                {
                    var m = (k + 1) % n;
                    Face(peak, front[k], front[m], mass.Tone);
                    Face(front[k], back[k], back[m], mass.Tone);
                    Face(front[k], back[m], front[m], mass.Tone);
                }
            }

            return builder;
        }


        /// <summary>
        /// The bay's grid: the envelope from the wall colliders (raycast, eroded then blurred so it never passes them), the sculpt
        /// scaled into it, faded into the old rock at the ends and at every wall prop, kept behind the clay masses, out of the fire
        /// mouth, and pinned to the vault above the wall top.
        /// </summary>
        private static SculptGrid SculptBayGrid(int bay, float from, float to)
        {
            var c = BurrowLayout.Centre;
            var g = new SculptGrid { S0 = BurrowRock.SFrom(from), S1 = BurrowRock.STo(to), Top = BurrowLayout.WallTop + BurrowRock.Lift };
            g.Columns = Mathf.CeilToInt((g.S1 - g.S0) / BurrowRock.Step);
            g.Rows = Mathf.CeilToInt(g.Top / BurrowRock.Step);
            var count = (g.Columns + 1) * (g.Rows + 1);
            g.Depth = new float[count];
            g.Envelope = new float[count];
            g.Crack = new float[count];
            g.Tone = new float[count];
            g.Under = new float[count];
            g.Fade = new float[count];
            g.Points = new Vector3[count];
            g.Hidden = new bool[count];
            g.Pinned = new bool[count];

            // Envelope: how far the rock may stand out, from the first wall collider a ray meets (up to 2.25 m; the same above).
            const float reach = 2.25f;
            var hits = new RaycastHit[16];
            var raw = new float[count];
            for (var j = 0; j <= g.Rows; j++)
            for (var i = 0; i <= g.Columns; i++)
            {
                var y = Mathf.Min(g.YAt(j), reach);
                var angle = BurrowLayout.RockAngle(g.SAt(i));
                var radius = BurrowRock.WallColliderRadius(angle, y, hits);
                raw[g.Index(i, j)] = radius < 99f ? BurrowLayout.WallRadius(y) - radius + 0.01f : 0.4f;
            }

            // Erode (a minimum over 12 cm each way), then blur over 9 cm: the result never passes the raw envelope.
            var eroded = new float[count];
            var erode = Mathf.CeilToInt(0.12f / BurrowRock.Step);
            var blur = Mathf.Max(1, Mathf.FloorToInt(0.09f / BurrowRock.Step));
            for (var j = 0; j <= g.Rows; j++)
            for (var i = 0; i <= g.Columns; i++)
            {
                var v = float.MaxValue;
                for (var dj = -erode; dj <= erode; dj++)
                for (var di = -erode; di <= erode; di++)
                {
                    var ii = Mathf.Clamp(i + di, 0, g.Columns);
                    var jj = Mathf.Clamp(j + dj, 0, g.Rows);
                    v = Mathf.Min(v, raw[g.Index(ii, jj)]);
                }

                eroded[g.Index(i, j)] = v;
            }

            for (var j = 0; j <= g.Rows; j++)
            for (var i = 0; i <= g.Columns; i++)
            {
                var sum = 0f;
                var n = 0;
                for (var dj = -blur; dj <= blur; dj++)
                for (var di = -blur; di <= blur; di++)
                {
                    sum += eroded[g.Index(Mathf.Clamp(i + di, 0, g.Columns), Mathf.Clamp(j + dj, 0, g.Rows))];
                    n++;
                }

                var y = g.YAt(j);
                var e = Mathf.Min(sum / n, 0.45f);
                // Above 1.3 m the rock may stand in front of the collision, and lean out further still as an eave under the vault.
                var free = Mathf.Lerp(BurrowRock.FreeDepth, BurrowRock.EaveDepth, Mathf.SmoothStep(0f, 1f, (y - 2.2f) / 0.35f));
                g.Envelope[g.Index(i, j)] = Mathf.Lerp(e, Mathf.Max(e, free), Mathf.SmoothStep(0f, 1f, (y - BurrowRock.FreeFrom - BurrowRock.FreeMargin) / 0.3f));
            }

            // The depth the moss, roots and ferns read: the carved rock itself.
            for (var index = 0; index < count; index++)
            {
                var i = index % (g.Columns + 1);
                var j = index / (g.Columns + 1);
                var s = g.SAt(i);
                var y = g.YAt(j);
                var angle = BurrowLayout.RockAngle(s);
                var d = BurrowRock.FinalDepth(g, s, y, out var tone, out var crease, out _);
                g.Depth[index] = d;
                g.Tone[index] = tone;
                g.Crack[index] = crease;
                g.Under[index] = crease;
                g.Fade[index] = BurrowRock.KeepFade(angle, y);
                g.Hidden[index] = BurrowLayout.InFireMouth(angle, y) || BurrowLayout.MassDepth(angle, y) > d + 0.08f;
                var r = BurrowLayout.WallRadius(y) - d;
                g.Pinned[index] = y >= CeilingHeight(r);
                g.Points[index] = WallPoint(s, y, d);
            }

            return g;
        }

        /// <summary>A lumpy moss cushion in the wall's frame (x along, y up, z into the room), its back on the rock, drooping over the lip.</summary>
        private static void Cushion(MeshBuilder b, Vector3 foot, Vector3 along, Vector3 inward, float length, float height, float depth, float droop, int seed,
            Vector3 toLight, (Vector3 at, float radius, Color tint)[] lights)
        {
            const int across = 10;
            const int around = 8;
            var start = b.Vertices.Count;
            var c = BurrowLayout.Centre;
            for (var i = 0; i <= across; i++)
            {
                var u = i / (float)across * 2f - 1f;
                var end = Mathf.Pow(Mathf.Max(1f - u * u, 0f), 0.45f);
                for (var k = 0; k <= around; k++)
                {
                    var theta = k / (float)around * Mathf.PI; // 0 on top, pi underneath
                    var lump = 1f + 0.28f * (Mathf.PerlinNoise(u * 2.6f + seed * 3.1f, theta * 1.4f + seed) - 0.5f);
                    var up = Mathf.Cos(theta);
                    var y = up * (up > 0f ? height : height * droop) * end * lump;
                    var z = -0.02f + (depth + 0.02f) * Mathf.Sin(theta) * end * lump;
                    // The lower half tucks back into the undercut beneath the ledge, so from below the cushion is never hollow.
                    if (up < 0f)
                        z -= 0.14f * (1f - Mathf.Sin(theta));
                    var x = u * length * 0.5f * (1f + 0.1f * Mathf.Sin(theta * 2f + seed));
                    var p = foot + along * x + Vector3.up * y + inward * z;
                    // Painted like the rock: three values from the same raking light (normal of the ellipsoid, flattened).
                    var normal = new Vector3(u * 0.6f, up / Mathf.Max(height, 0.01f) * 0.08f, Mathf.Sin(theta)).normalized;
                    var lambert = Vector3.Dot(normal, toLight);
                    var value = lambert > 0.7f ? 1.15f : lambert > 0.35f ? 0.8f : 0.62f;
                    var colour = BakedLightAt(p + c, lights) / AverageBakedLight * value;
                    colour.a = 1f;
                    b.Add(p, new Vector2(u * 0.5f + 0.5f, 0.5f + 0.5f * up), colour);
                }
            }

            const int ring = around + 1;
            for (var i = 0; i < across; i++)
            for (var k = 0; k < around; k++)
            {
                var a = start + i * ring + k;
                b.Quad(a, a + ring, a + ring + 1, a + 1);
            }

            // The winding faces into the room (the cushion's outside).
            var mid = start + across / 2 * ring + around / 2;
            var n = Vector3.Cross(b.Vertices[mid + ring] - b.Vertices[mid], b.Vertices[mid + 1] - b.Vertices[mid]);
            if (Vector3.Dot(n, inward) < 0f)
                for (var t = b.Triangles.Count - across * around * 6; t < b.Triangles.Count; t += 3)
                    (b.Triangles[t + 1], b.Triangles[t + 2]) = (b.Triangles[t + 2], b.Triangles[t + 1]);
        }

        private static void WallFrame(float angle, out Vector3 along, out Vector3 inward)
        {
            var a = angle * Mathf.Deg2Rad;
            inward = new Vector3(-Mathf.Cos(a), 0f, -Mathf.Sin(a));
            along = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
        }

        /// <summary>Moss cushions on the ledges (scanned on the built grid) and along the foot, never past the wall collision.</summary>
        private static void SculptMoss(Transform root, int bay, SculptGrid g, (Vector3 at, float radius, Color tint)[] lights)
        {
            var c = BurrowLayout.Centre;
            var b = new MeshBuilder();
            var random = new System.Random(311 + bay);
            float Next() => (float)random.NextDouble();
            var toLight = BurrowLayout.RockLight;
            var seed = 0;

            // Ledges: where the rock steps back by 6 cm or more within 9 cm of height, and only in the mossy patches (a face looking up), between 0.35 and 2.3 m.
            // About every 0.3-0.4 m, each cushion longer than the gap, so the kept ones join into mats along a few ledges (ref3).
            for (var i = 4; i < g.Columns - 4; i += Mathf.RoundToInt(0.3f / BurrowRock.Step) + random.Next(3))
            {
                var s = g.SAt(i);
                var angle = BurrowLayout.RockAngle(s);
                for (var j = Mathf.CeilToInt(0.35f / BurrowRock.Step); j < g.Rows - 4; j++)
                {
                    var y = g.YAt(j);
                    if (y > 2.3f)
                        break;
                    var lower = g.Depth[g.Index(i, j - 1)];
                    var upper = g.Depth[g.Index(i, j + 2)];
                    if (lower - upper < 0.06f || g.Fade[g.Index(i, j)] < 0.9f || g.Hidden[g.Index(i, j)] || g.Pinned[g.Index(i, j + 3)])
                        continue;
                    if (Mathf.PerlinNoise(s * 1.4f + 31f, y * 1.4f + 5f) < 0.6f)
                    {
                        j += 6;
                        continue;
                    }

                    var front = 0f;
                    var back = 1f;
                    for (var q = 0; q <= 3; q++)
                    {
                        front = Mathf.Max(front, g.Depth[g.Index(i, Mathf.Max(j - q, 0))]);
                        back = Mathf.Min(back, g.Depth[g.Index(i, Mathf.Min(j + q, g.Rows))]);
                    }

                    var depth = Mathf.Min(front - back + 0.05f, g.Envelope[g.Index(i, j)] - back - 0.005f);
                    if (depth > 0.03f)
                    {
                        WallFrame(angle, out var along, out var inward);
                        var foot = BurrowLayout.At(BurrowLayout.WallRadius(y) - back, angle, y) - c;
                        Cushion(b, foot, along, inward, 0.34f + 0.18f * Next(), 0.065f + 0.035f * Next(), depth, 1.2f + 0.6f * Next(), seed++, toLight, lights);
                    }

                    j += Mathf.RoundToInt(0.24f / BurrowRock.Step);
                }
            }

            var keep = BurrowLayout.FloorKeepClear();
            // The foot: a near-continuous mat of cushions on the floor against the rock, with gaps.
            for (var s = g.S0 + 0.15f; s < g.S1 - 0.15f; s += 0.16f + 0.1f * Next())
            {
                var angle = BurrowLayout.RockAngle(s);
                if (Mathf.PerlinNoise(s * 1.4f + 31f, 5f) < 0.28f || BurrowRock.KeepFade(angle, 0.1f) < 0.9f || BurrowLayout.MassDepth(angle, 0.05f) > 0f ||
                    BurrowRock.UnderFurniture(angle, 0f))
                    continue;
                var back = g.DepthAt(s, 0.12f);
                var depth = Mathf.Min(0.1f + 0.1f * Next(), g.EnvelopeAt(s, 0.05f) - back - 0.005f);
                if (depth < 0.03f)
                    continue;
                WallFrame(angle, out var along, out var inward);
                var foot = BurrowLayout.At(BurrowLayout.WallRadius(0.02f) - back, angle, 0.02f) - c;
                var length = 0.28f + 0.22f * Next();
                var height = 0.1f + 0.08f * Next();
                // Never into a station's way round (the stool under the window stands close to the wall).
                var front = foot + c + inward * depth;
                if (InKeepClear(front + along * length * 0.5f, keep) || InKeepClear(front - along * length * 0.5f, keep) || InKeepClear(front, keep))
                    continue;
                Cushion(b, foot, along, inward, length, height, depth, 0.4f, seed++, toLight, lights);
            }

            if (b.Vertices.Count == 0)
                return;
            var mesh = b.ToMesh($"Madriguera_MusgoCojines{bay}");
            mesh.RecalculateNormals();
            var go = S.Spawn(root, "MusgoCojines", PlantMeshFactory.Save(mesh), SculptMat("MadrigueraMusgoCojin", "#4E8452", "#A2CC5A"), c, Quaternion.identity, 1f);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>True when a point (world) is inside a station's keep-clear cylinder in plan.</summary>
        private static bool InKeepClear(Vector3 point, (Vector2 a, Vector2 b, float radius, float top)[] keep)
        {
            var p = new Vector2(point.x, point.z);
            foreach (var (ka, kb, radius, _) in keep)
            {
                var ab = kb - ka;
                var t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - ka, ab) / ab.sqrMagnitude) : 0f;
                if (Vector2.Distance(p, ka + ab * t) < radius + 0.02f)
                    return true;
            }

            return false;
        }

        /// <summary>A small closed ellipsoid (leaves, flowers, buds).</summary>
        private static void Blob(MeshBuilder b, Vector3 centre, Vector3 size, Color colour, int lon = 5, int lat = 3)
        {
            var start = b.Vertices.Count;
            for (var j = 0; j <= lat; j++)
            {
                var phi = j / (float)lat * Mathf.PI;
                for (var i = 0; i <= lon; i++)
                {
                    var theta = i / (float)lon * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta) * size.x, Mathf.Cos(phi) * size.y, Mathf.Sin(phi) * Mathf.Sin(theta) * size.z);
                    b.Add(centre + p, new Vector2(i / (float)lon, 1f - j / (float)lat), colour);
                }
            }

            for (var j = 0; j < lat; j++)
            for (var i = 0; i < lon; i++)
            {
                var a = start + j * (lon + 1) + i;
                b.Quad(a, a + 1, a + lon + 2, a + lon + 1);
            }
        }

        /// <summary>Roots and flowering vines from the vault, ferns in the cracks, little mushrooms on the ledges.</summary>
        private static void SculptLife(Transform root, int bay, SculptGrid g, (Vector3 at, float radius, Color tint)[] lights)
        {
            var c = BurrowLayout.Centre;
            var random = new System.Random(733 + bay);
            float Next() => (float)random.NextDouble();
            var top = BurrowLayout.WallTop;

            // A point on the rock's face, out by `off` (metres) into the room.
            Vector3 OnFace(float s, float y, float off)
            {
                var angle = BurrowLayout.RockAngle(s);
                var r = BurrowLayout.WallRadius(y) - g.DepthAt(s, y) - off;
                return BurrowLayout.At(r, angle, Mathf.Min(y, CeilingHeight(r))) - c;
            }

            // The front of the rock over a span of heights at s (strands hang clear of the ledges below their root).
            float Proud(float s, float y0, float y1)
            {
                var best = 0f;
                for (var y = y0; y <= y1; y += 0.03f)
                    best = Mathf.Max(best, g.DepthAt(s, y));
                return best;
            }

            bool Clear(float s, float y) => BurrowRock.KeepFade(BurrowLayout.RockAngle(s), y) > 0.85f;
            float SpanS(float t) => Mathf.Lerp(g.S0 + BurrowRock.Seam, g.S1 - BurrowRock.Seam, t);

            // Roots: three tangles of two or three strands hanging from the vault, lying on the rock, never on a prop.
            var roots = new MeshBuilder();
            foreach (var t in new[] { 0.1f, 0.42f, 0.9f })
            {
                var s0 = SpanS(t);
                if (!Clear(s0, top - 0.3f))
                    continue;
                var strands = 2 + random.Next(2);
                for (var strand = 0; strand < strands; strand++)
                {
                    var reach = (strand == 0 ? 0.9f : 0.45f) + 0.45f * Next();
                    var lean = (Next() - 0.5f) * 0.4f;
                    var spine = new List<Vector3>();
                    for (var k = 0; k <= 16; k++)
                    {
                        var f = k / 16f;
                        var y = top + 0.05f - f * (reach + 0.05f);
                        if (!Clear(s0 + (strand - 1) * 0.09f + lean * f, y))
                            break;
                        var s = s0 + (strand - 1) * 0.09f + lean * f + 0.05f * Mathf.Sin(f * 8f + strand * 2f);
                        // Lie on the rock: as proud as the most salient point a hand above, so the strand drapes over the lips.
                        var off = Proud(s, y, Mathf.Min(y + 0.15f, top)) - g.DepthAt(s, y) + 0.03f;
                        spine.Add(OnFace(s, y, off));
                    }

                    if (spine.Count < 4)
                        continue;
                    var tube = PlantMeshFactory.Tube($"Madriguera_RaizEsculpidaTmp", spine, S.Taper(spine.Count, strand == 0 ? 0.022f : 0.014f, 0.004f), 6);
                    var vb = new MeshBuilder();
                    var verts = tube.vertices;
                    var uvs = tube.uv;
                    var tris = tube.triangles;
                    for (var v = 0; v < verts.Length; v++)
                    {
                        var colour = BakedLightAt(verts[v] + c, lights) / AverageBakedLight;
                        colour.a = 1f;
                        vb.Add(verts[v], v < uvs.Length ? uvs[v] : Vector2.zero, colour);
                    }

                    vb.Triangles.AddRange(tris);
                    roots.Append(vb, Matrix4x4.identity, Color.white, 0f);
                    AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(tube));
                }
            }

            if (roots.Vertices.Count > 0)
            {
                var mesh = roots.ToMesh($"Madriguera_RaicesEsculpida{bay}");
                mesh.RecalculateNormals();
                var rootMat = SculptMat("MadrigueraRaizEsculpida", "#5A3624", "#9A6A44");
                S.Spawn(root, "Raices", PlantMeshFactory.Save(mesh), rootMat, c, Quaternion.identity, 1f).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // Flowering vines (ref1): thin green strands with leaves and little yellow flowers, down to 1.0-1.6 m.
            var vines = new MeshBuilder();
            var flowers = new MeshBuilder();
            foreach (var t in new[] { 0.25f, 0.58f, 0.75f })
            {
                var s0 = SpanS(t);
                var end = 1.0f + 0.6f * Next();
                var spine = new List<Vector3>();
                for (var y = top + 0.05f; y >= end; y -= 0.05f)
                {
                    var s = s0 + 0.04f * Mathf.Sin(y * 5f + t * 9f);
                    if (!Clear(s, y))
                        break;
                    var off = Proud(s, y, Mathf.Min(y + 0.2f, top)) - g.DepthAt(s, y) + 0.04f;
                    spine.Add(OnFace(s, y, off));
                }

                if (spine.Count < 4)
                    continue;
                for (var k = 0; k < spine.Count - 1; k++)
                {
                    var p = spine[k];
                    var dir = (spine[k + 1] - p).normalized;
                    var side = Vector3.Cross(dir, -new Vector3(p.x, 0f, p.z).normalized).normalized;
                    // Stem: a thin quad strip seen from the room is enough at this size; a blob every step reads as a beaded vine.
                    Blob(vines, p, new Vector3(0.008f, 0.03f, 0.008f), BakedLightAt(p + c, lights) / AverageBakedLight, 4, 2);
                    if (k % 2 == 0)
                        Blob(vines, p + side * ((k % 4 == 0 ? 1f : -1f) * 0.025f), new Vector3(0.024f, 0.011f, 0.018f), BakedLightAt(p + c, lights) / AverageBakedLight * 1.1f);
                    if (k > 2 && Next() < 0.45f)
                    {
                        var at = p + side * ((Next() - 0.5f) * 0.06f) + Vector3.down * 0.01f;
                        for (var f = 0; f < 2; f++)
                            Blob(flowers, at + new Vector3((Next() - 0.5f) * 0.03f, -f * 0.018f, (Next() - 0.5f) * 0.03f), Vector3.one * 0.011f, Color.white);
                    }
                }
            }

            if (vines.Vertices.Count > 0)
            {
                var mesh = vines.ToMesh($"Madriguera_Liana{bay}");
                mesh.RecalculateNormals();
                S.Spawn(root, "Liana", PlantMeshFactory.Save(mesh), SculptMat("MadrigueraLiana", "#3E7038", "#86C05A"), c, Quaternion.identity, 1f)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                var flowerMesh = flowers.ToMesh($"Madriguera_LianaFlor{bay}");
                flowerMesh.RecalculateNormals();
                S.Spawn(root, "LianaFlor", PlantMeshFactory.Save(flowerMesh), WarmMat("MadrigueraFlorLiana", "#FFD84A", "#D89A2E"),
                    c, Quaternion.identity, 1f).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // Ferns in the notches under the slabs, and little honey mushrooms on the ledges.
            var fern = S.Plant("MadrigueraHelecho", "#3E5E34", "#98B862", "#7E9E50", 0.28f, "#D2E8A0", 0.6f, wind: 0.02f, leaflets: 11f, cut: 0.36f);
            fern.SetColor("_ShadowTint", new Color(0.62f, 0.66f, 0.55f));
            var frond = PlantMeshFactory.Rosette("Madriguera_Helecho", 7, 8, 0.42f, 0.11f, 0.25f, 55f, -20f, 12);
            var mushroom = PlantMeshFactory.Lathe("Madriguera_SetaGrieta", new[]
            {
                new Vector2(0f, 0f), new Vector2(0.011f, 0f), new Vector2(0.009f, 0.045f), new Vector2(0.034f, 0.04f), new Vector2(0.03f, 0.058f),
                new Vector2(0.016f, 0.07f), new Vector2(0f, 0.073f),
            }, 12);
            var placed = new List<Vector2>();
            bool Far(float s, float y, float gap)
            {
                foreach (var q in placed)
                    if ((q - new Vector2(s, y)).sqrMagnitude < gap * gap)
                        return false;
                return true;
            }

            var keep = BurrowLayout.FloorKeepClear();
            var ferns = 0;
            var shrooms = 0;
            for (var tries = 0; tries < 600 && (ferns < 7 || shrooms < 4); tries++)
            {
                var s = SpanS(Next());
                var y = 0.2f + 1.5f * Next();
                var i = Mathf.RoundToInt((s - g.S0) / (g.S1 - g.S0) * g.Columns);
                var j = Mathf.RoundToInt(y / g.Top * g.Rows);
                var index = g.Index(i, j);
                // Ferns reach about 0.3 m into the room: none over a station's way round.
                if (g.Fade[index] < 0.95f || g.Hidden[index] || !Far(s, y, 0.4f) || BurrowRock.UnderFurniture(BurrowLayout.RockAngle(s), y) ||
                    (y < 1.3f && InKeepClear(OnFace(s, y, 0.3f) + c, keep)))
                    continue;
                var angle = BurrowLayout.RockAngle(s);
                WallFrame(angle, out var along, out var inward);
                var ledge = g.Depth[g.Index(i, j - 1)] - g.Depth[g.Index(i, Mathf.Min(j + 2, g.Rows))];
                if (ferns < 7 && g.Under[index] > 0.6f && g.Crack[index] < 0.9f)
                {
                    // Out of the notch, leaning into the room and a little down, like the photos.
                    var go = S.Spawn(root, "HelechoGrieta", frond, fern, OnFace(s, y, -0.02f) + c,
                        Quaternion.LookRotation(along, (Vector3.up * 0.55f + inward).normalized) * Quaternion.Euler(0f, Next() * 360f, 0f), 0.45f + 0.25f * Next());
                    go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    placed.Add(new Vector2(s, y));
                    ferns++;
                }
                else if (shrooms < 4 && ledge > 0.06f && y > 0.4f)
                {
                    var foot = BurrowLayout.At(BurrowLayout.WallRadius(y) - (g.Depth[g.Index(i, j - 1)] + g.DepthAt(s, y + 0.06f)) / 2f, angle, y);
                    for (var m = 0; m < 3; m++)
                    {
                        var go = S.Spawn(root, "SetaGrieta", mushroom, _burrowBell, foot + along * ((m - 1) * 0.04f) + inward * (0.01f * m),
                            Quaternion.Euler((Next() - 0.5f) * 20f, Next() * 360f, (Next() - 0.5f) * 20f), 0.8f + 0.6f * Next() - m * 0.15f);
                        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    }

                    placed.Add(new Vector2(s, y));
                    shrooms++;
                }
            }
        }

        /// <summary>Rebuilds only the sculpted bays in the open Alturas scene (the rest of the burrow must already be built).</summary>
        internal static string RebuildSculptedBays()
        {
            var house = GameObject.Find("Madriguera");
            if (house == null)
                return "no Madriguera in the open scene";
            var old = house.transform.Find("RocaEsculpida");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            BurrowMaterials();
            SculptedBays(house.transform);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(house.scene);
            EditorSceneManager.SaveScene(house.scene);
            return "ok";
        }
    }

    /// <summary>Entry points for the command line: rebuild the sculpted bays, check them with raycasts, and a contact sheet.</summary>
    public static class BurrowSculptTools
    {
        public static string Rebuild() => AlturasDressing.RebuildSculptedBays();

        /// <summary>Relief of the built rock (a histogram of its depth from the wall, 5 cm bins) and the collision envelope.</summary>
        public static string Stats()
        {
            var go = GameObject.Find("ParedEsculpida");
            if (go == null)
                return "no ParedEsculpida";
            var report = new StringBuilder("depth:");
            var bins = new int[12];
            foreach (var p in go.GetComponent<MeshFilter>().sharedMesh.vertices)
                bins[Mathf.Clamp((int)((BurrowLayout.WallRadius(p.y) - new Vector2(p.x, p.z).magnitude) / 0.05f), 0, 11)]++;
            for (var i = 0; i < bins.Length; i++)
                report.Append($" {i * 5}:{bins[i]}");
            var hits = new RaycastHit[16];
            var (from, to) = BurrowRock.Bays[0];
            for (var y = 0.1f; y < 2.3f; y += 0.3f)
            {
                report.Append($"\nenvelope y {y:0.0}:");
                for (var a = from; a <= to; a += 4f)
                    report.Append($" {BurrowLayout.WallRadius(y) - BurrowRock.WallColliderRadius(a, y, hits):0.00}");
            }

            return report.ToString();
        }

        /// <summary>
        /// Raycast checks of the built sculpt: from the room toward the wall (every 0.25 degrees, every 5 cm up to 2.2 m) the
        /// sculpt is never met more than 2 cm before the wall collision; no vertex inside a station's keep-clear cylinder or
        /// near the way out (bracket, pillar, hatch, all around the room's axis).
        /// </summary>
        public static string Verify() => Check("RocaEsculpida", BurrowRock.Bays);

        /// <summary>The checks above on the sculpt under <paramref name="rootName"/>, over <paramref name="bays"/>.</summary>
        internal static string Check(string rootName, (float from, float to)[] bays)
        {
            var root = GameObject.Find(rootName);
            var collision = GameObject.Find("MadrigueraColision");
            if (root == null || collision == null)
                return $"missing {rootName} or MadrigueraColision";
            var temporary = new List<MeshCollider>();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.name is "HelechoGrieta" or "Liana" or "LianaFlor" or "RaizColgante")
                    continue;
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                temporary.Add(collider);
            }

            Physics.SyncTransforms();
            var report = new StringBuilder();
            var hits = new RaycastHit[16];
            var rays = 0;
            var ahead = 0;
            var worst = 0f;
            var worstAt = Vector2.zero;
            foreach (var (from, to) in bays)
            for (var a = from; a <= to; a += 0.25f)
            for (var y = 0.05f; y <= BurrowRock.FreeFrom; y += 0.05f)
            {
                // Door layout: the doorway has no wall to stand in front of.
                if (BurrowLayout.InDoorway(a, y, 0.15f))
                    continue;
                var wall = BurrowRock.WallColliderRadius(a, y, hits);
                var origin = BurrowLayout.At(2.6f, a, y);
                var ray = new Ray(origin, (BurrowLayout.At(5f, a, y) - origin).normalized);
                var seen = float.MaxValue;
                foreach (var collider in temporary)
                    if (collider.Raycast(ray, out var hit, 3f))
                        seen = Mathf.Min(seen, 2.6f + hit.distance);
                rays++;
                if (seen < wall - 0.02f)
                {
                    ahead++;
                    if (wall - seen > worst)
                    {
                        worst = wall - seen;
                        worstAt = new Vector2(a, y);
                    }
                }
            }

            report.AppendLine($"rays {rays} up to {BurrowRock.FreeFrom} m: sculpt in front of the wall collision by more than 2 cm: {ahead} (worst {worst * 100f:0.0} cm at {worstAt.x:0.0} deg, {worstAt.y:0.00} m)");
            // Above FreeFrom it may stand out by design: how far, for the record.
            var above = 0f;
            foreach (var (from, to) in bays)
            for (var a = from; a <= to; a += 0.5f)
            for (var y = BurrowRock.FreeFrom + 0.05f; y <= 2.2f; y += 0.05f)
            {
                if (BurrowLayout.InDoorway(a, y, 0.15f))
                    continue;
                var wall = BurrowRock.WallColliderRadius(a, y, hits);
                var origin = BurrowLayout.At(2.6f, a, y);
                var ray = new Ray(origin, (BurrowLayout.At(5f, a, y) - origin).normalized);
                foreach (var collider in temporary)
                    if (collider.Raycast(ray, out var hit, 3f))
                        above = Mathf.Max(above, wall - 2.6f - hit.distance);
            }

            report.AppendLine($"above {BurrowRock.FreeFrom} m (allowed): the sculpt stands up to {above * 100f:0} cm in front of the collision");

            // Stations and the way out, on every sculpt vertex (rock, moss, roots, ferns, mushrooms).
            var keep = BurrowLayout.FloorKeepClear();
            var inside = 0;
            var where = new SortedDictionary<string, int>();
            var axis = float.MaxValue;
            var c = new Vector2(BurrowLayout.Centre.x, BurrowLayout.Centre.z);
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var matrix = filter.transform.localToWorldMatrix;
                foreach (var v in filter.sharedMesh.vertices)
                {
                    var w = matrix.MultiplyPoint3x4(v);
                    var p = new Vector2(w.x, w.z);
                    axis = Mathf.Min(axis, Vector2.Distance(p, c));
                    for (var station = 0; station < keep.Length; station++)
                    {
                        var (ka, kb, radius, top) = keep[station];
                        var ab = kb - ka;
                        var t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - ka, ab) / ab.sqrMagnitude) : 0f;
                        if (Vector2.Distance(p, ka + ab * t) < radius && w.y < top + 0.4f)
                        {
                            inside++;
                            var key = $"station {station} {filter.name}";
                            where[key] = where.TryGetValue(key, out var n) ? n + 1 : 1;
                        }
                    }
                }
            }

            report.AppendLine($"vertices inside a station's keep-clear (radius with the 0.35 m way round, up to its top + 0.4 m): {inside}");
            foreach (var pair in where)
                report.AppendLine($"  {pair.Key}: {pair.Value}");
            report.AppendLine($"closest sculpt vertex to the room's axis (bracket 0.72, pillar 0.78, hatch 0.55): {axis:0.00} m");
            foreach (var collider in temporary)
                Object.DestroyImmediate(collider);
            return report.ToString();
        }

        /// <summary>A contact sheet of the first sculpted bay (3 x 2 views at 800 x 450), with the scene's post-processing.</summary>
        public static string Sheet(string path)
        {
            var scene = SceneManager.GetActiveScene().path;
            EditorSceneManager.OpenScene(scene);
            Physics.SyncTransforms();
            var (from, to) = BurrowRock.Bays[0];
            var mid = (from + to) / 2f;
            (Vector3 eye, Vector3 at, float fov)[] views =
            {
                (BurrowLayout.At(1.2f, mid, 1.2f), BurrowLayout.At(4.5f, mid, 1.15f), 68f),            // the bay from the room
                (BurrowLayout.At(3.0f, to - 8f, 0.35f), BurrowLayout.At(4.45f, to - 5f, 1.1f), 70f),    // a gnome's eye, looking up (right of the stump)
                (BurrowLayout.At(3.7f, from + 6f, 1.0f), BurrowLayout.At(4.35f, from + 17f, 1.1f), 60f), // grazing along the wall (left of the stump)
                (BurrowLayout.At(0.6f, mid, 2.45f), BurrowLayout.At(4.3f, mid, 0.7f), 62f),               // from the pillar top, the ledges
                (BurrowLayout.At(1.0f, to + 10f, 1.35f), BurrowLayout.At(4.4f, from + 8f, 1.2f), 80f),   // wide, with the old rock on each side
                (BurrowLayout.At(3.2f, from + 11f, 1.0f), BurrowLayout.At(4.35f, from + 13f, 2.5f), 66f), // up to the vault
            };
            return Render(path, views);
        }

        /// <summary>A contact sheet of the whole room: six views from near the pillar, one every 60 degrees of wall.</summary>
        public static string SheetRoom(string path)
        {
            var scene = SceneManager.GetActiveScene().path;
            EditorSceneManager.OpenScene(scene);
            Physics.SyncTransforms();
            var views = new (Vector3 eye, Vector3 at, float fov)[6];
            for (var v = 0; v < views.Length; v++)
            {
                var angle = 10f + v * 60f;
                views[v] = (BurrowLayout.At(1.4f, angle, 1.25f), BurrowLayout.At(4.5f, angle, 1.2f), 78f);
            }

            return Render(path, views);
        }

        internal static string Render(string path, (Vector3 eye, Vector3 at, float fov)[] views)
        {
            const int w = 800;
            const int h = 450;
            var sheet = new Texture2D(w * 3, h * 2, TextureFormat.RGB24, false);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("CapturaHojaTmp");
            try
            {
                var camera = go.AddComponent<Camera>();
                if (Camera.main != null)
                    camera.CopyFrom(Camera.main);
                var data = camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.volumeTrigger = go.transform;
                camera.nearClipPlane = 0.03f;
                camera.farClipPlane = 200f;
                camera.targetTexture = rt;
                var frame = new Texture2D(w, h, TextureFormat.RGB24, false);
                for (var v = 0; v < views.Length; v++)
                {
                    go.transform.position = views[v].eye;
                    go.transform.rotation = Quaternion.LookRotation(views[v].at - views[v].eye);
                    camera.fieldOfView = views[v].fov;
                    camera.Render();
                    camera.Render();
                    RenderTexture.active = rt;
                    frame.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    frame.Apply();
                    RenderTexture.active = null;
                    sheet.SetPixels(v % 3 * w, (1 - v / 3) * h, w, h, frame.GetPixels());
                }

                Object.DestroyImmediate(frame);
            }
            finally
            {
                RenderTexture.active = null;
                Object.DestroyImmediate(go);
                rt.Release();
                Object.DestroyImmediate(rt);
            }

            sheet.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            return path;
        }
    }
}
