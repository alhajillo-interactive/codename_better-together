// V2 editor tool: the gnomes' mushroom house, start zone and future lobby (Docs/v2/trailer/bocetos/madriguera-gnomos-v2.svg,
// variant B, as revised by Bryan on 2026-11-29). A giant button mushroom at the west edge of the Alturas clearing:
// - the hollow stalk is the round room (5.6 m) on the clearing floor; the cap is the roof, its glowing gills the ceiling;
// - the way out is a hatch at the top of the cap, reached by cooperating (nivel-D §2 heights): a bracket at 0.85 m (tower of two),
//   the central mushroom pillar at 2.05 m (boost from the bracket) and the hatch rim at 3.3 m (tower of three on the pillar);
//   out of the hatch the cap slopes down to a clean drop onto open grass (the faceplant). The ground door is decorative and barred;
// - practice stations stay apart along the wall (log 0.45, stool 0.85 under the window, stump 1.2, hearth), as approved;
// - all light comes from glowing mushrooms (ember nest, honey clusters, amber brackets, a gold one at the way out);
// - a small back garden, fenced like the rest of the border, catches whoever slides off the far side of the cap.
// Visual and collision only: no gameplay scripts, triggers or network state. Built by HeightsBlockoutBuilder (colliders) and
// AlturasDressing.Dress (visuals) in the standalone Alturas scene only (InNetworkScene).
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>Measurements of the mushroom house shared by the colliders, the visuals and the level dressing.</summary>
    internal static partial class BurrowLayout
    {
        // ---- Pending decisions (Bryan): the defaults applied, one switch each ----
        /// <summary>Only the standalone look-dev scene gets the house for now; the match scene (AlturasRed) keeps its border.</summary>
        internal const bool InNetworkScene = false;
        /// <summary>Carved signs with the action word in Spanish next to the stations (pending: words, or drawing + key only).</summary>
        internal const bool SignsWithWords = true;

        /// <summary>The wall finish (pasada 7): three earth treatments to compare in the engine; the map is generated per style.</summary>
        internal enum WallStyle { CarvedStone, MudBrick, MyceliumEarth, RockFace }
        /// <summary>RockFace (pasada 8 prototype, pasada 9 the whole room): natural rock with 3D outcrops all around the wall.</summary>
        internal const WallStyle Wall = WallStyle.RockFace;

        /// <summary>
        /// Plan scale of the room (pasada 7: Bryan asked for a 50 % bigger place). Every horizontal measure of the architecture,
        /// the furniture distances and the stations multiply by it; the play heights below never do (they belong to the tower).
        /// </summary>
        internal const float Plan = 1.5f;

        // Pasada 7: moved 1.8 m west and 1.4 m north so the bigger stalk keeps clear of the south border and of the gnome
        // entrance (-11, -9), and only its foot (0.7 m) enters the clearing, as before.
        internal static readonly Vector3 Centre = new(-16.0f, 0f, -5.2f);
        internal const float InnerRadius = 3.0f * Plan;   // inner face of the stalk wall (4.5 m)
        internal const float OuterRadius = 3.12f * Plan;  // outer face at the foot
        private const float WallColliderOuter = 3.32f * Plan;

        // Gnome reach from Docs/v2/nivel-D-alturas.md §2 (measured in the game).
        internal const float Jump = 0.45f;
        internal const float TowerOfTwo = 0.85f;
        internal const float Boost = 1.2f;
        internal const float TowerOfThree = 1.25f;
        internal const float ShelfTop = Boost;                          // practice stump: boost from the floor
        internal const float BracketTop = TowerOfTwo;                   // the way out, step 1: tower of two
        internal const float PillarTop = BracketTop + Boost;            // step 2: boost from the bracket (2.05 m)
        internal const float HatchTop = PillarTop + TowerOfThree;       // step 3: tower of three on the pillar (3.3 m)
        internal const float HatchRadius = 0.55f;
        internal const float PillarCapRadius = 0.78f;
        internal const float CapThickness = 0.15f;

        /// <summary>Upper surface of the cap, (radius, height) from the rim to the hatch.</summary>
        /// <remarks>
        /// Pasada 7: the radii grow by Plan and the rim rises 0.1 m (1.3 m: the drop stays under 2 m), so the room is not squashed:
        /// the wall top goes from 2.3 to about 2.55 m while the hatch keeps its height.
        /// </remarks>
        internal static readonly Vector2[] CapTop =
        {
            new(6.15f, 1.3f), new(6.08f, 1.55f), new(5.75f, 1.95f), new(5.2f, 2.38f), new(4.5f, 2.72f), new(3.6f, 3.02f),
            new(2.6f, 3.2f), new(1.6f, 3.28f), new(0.9f, HatchTop), new(HatchRadius, HatchTop),
        };

        // Station angles (degrees, counter-clockwise from east; north is +Z).
        internal const float DoorAngle = -20f;
        internal const float BracketAngle = -55f;
        // The first step of the way out (2026-11-30, tutorial with bots): deep enough for two gnomes clear of the pillar's cap
        // (radius PillarCapRadius), so one can boost the other onto the pillar. It was 0.8 x 0.9 m (r 0.32 to 1.12).
        internal const float BracketInner = 0.32f;   // radius of its inner end, against the stalk
        internal const float BracketDepth = 2.3f;    // radial length (outer end at r 2.62): the boosted gnome starts ~1 m out from the cap rim, its helper behind it
        internal const float BracketWidth = 1.1f;    // across
        /// <summary>The window: in the window bay (hatch layout) or over the hammocks (door layout: the north wall is the gallery).</summary>
        internal static float WindowAngle => DoorExit ? 296f : 50f;
        internal const float LogAngle = 112f;
        internal const float BellAngle = 140f;
        internal const float HearthAngle = 180f;
        internal const float ShelfAngle = 220f;
        internal const float HammockAngle = 285f;
        internal const float PuffballAngle = 250f;
        internal const float TableAngle = 150f;
        internal const float TableRadius = 2.05f * Plan;
        internal const float TableTop = 0.3f;
        internal static float WindowHeight => DoorExit ? 1.8f : 1.65f;
        // Practice stations (distance from the axis) and the puffball.
        internal const float LogRadius = 2.15f * Plan;
        internal const float StoolRadius = 2.35f * Plan;
        internal const float StumpRadius = 2.3f * Plan;
        internal const float PuffballRadius = 1.75f * Plan;

        // The back garden fence (west half of a circle) joins the border that HeightsBlockoutBuilder shortens to start at BorderStartZ.
        // Pasada 7: its ends land inside the west border (66 degrees, x -12.5) and the south border (315 degrees, z -11.4).
        internal const float GardenRadius = 5.8f * Plan;
        internal const float FenceFrom = 66f;
        internal const float FenceTo = 315f;
        internal const float BorderStartZ = 2.35f;
        /// <summary>The south border starts east of the cap's overhang, at the fence's south end (HeightsBlockoutBuilder).</summary>
        internal static float SouthBorderStartX => At(GardenRadius, FenceTo, 0f).x - 0.2f;
        // The ground is flat around the house (the forest floor rises beyond the fence).
        internal const float FlatRadius = 6.2f * Plan;
        private const float FlatBlend = 1.6f * Plan;

        // ---- Hobbit pass (pasada 4, Docs/v2/trailer/bocetos/madriguera-texturas-v2.svg) ----
        /// <summary>Root beams under the ceiling, each landing on a clay buttress, on the chimney or (352) on a corbel.</summary>
        internal static readonly float[] BeamAngles = { 22f, 95f, 128f, 165f, 200f, 240f, 322f, 352f };
        /// <summary>
        /// Clay buttresses (angle, depth from the wall, half width at the wall). 95 and 128 are shallow pilasters so the log keeps
        /// about 0.35 m clear; 322 holds the coat hooks (the door and the hammock pegs left no room for a standing rack).
        /// </summary>
        internal static readonly (float angle, float depth, float halfWidth)[] Piers =
        {
            // Bryan 2026-12-02: the buttress at 22 went (it stood in front of the Mark painting); its beam lands on the eaves.
            (95f, 0.2f * Plan, 0.2f * Plan), (128f, 0.2f * Plan, 0.2f * Plan), (240f, 0.4f * Plan, 0.24f * Plan),
            (322f, 0.4f * Plan, 0.24f * Plan),
        };
        // Pasada 7: up with the higher wall (2.3 -> 2.55 m), so the beams still spring a hand under the eaves.
        internal const float PierTop = 2.15f;
        /// <summary>The chimney breast fills the bay behind the fire, between the beams at 165 and 200.</summary>
        internal const float ChimneyAngle = 182.5f;
        internal const float ChimneyHalfWidth = 0.92f * Plan;
        internal const float ChimneyDepth = 0.5f * Plan;
        internal const float FireMouthTop = 0.72f;
        internal const float FireMouthHalfWidth = 0.52f * Plan;
        internal const float FireRadius = 2.72f * Plan;
        // Built-in clay bench behind the low table, and the raised alcove floor under the hammocks: decoration only, no station.
        internal const float BenchFrom = 135f;
        internal const float BenchTo = 158f;
        internal const float BenchInner = 2.7f * Plan;
        internal const float BenchTop = 0.45f;
        internal const float AlcoveFrom = 247f;
        internal const float AlcoveTo = 316f;
        internal const float AlcoveInner = 2.4f * Plan;
        internal const float AlcoveRise = 0.15f;

        /// <summary>Height of the top of the inner wall (just under the cap's underside at the stalk).</summary>
        internal static float WallTop => CapHeight(OuterRadius) - CapThickness * 0.5f - 0.02f;

        /// <summary>Radius of the inner face of the stalk wall at a height (the same profile as the drawn wall).</summary>
        internal static float WallRadius(float y)
        {
            var top = WallTop;
            float[] heights = { 0f, 0.4f, 1.0f, 1.7f, top };
            float[] radii = { 3.105f * Plan, 3.085f * Plan, 3.045f * Plan, 3.005f * Plan, 2.985f * Plan };
            for (var i = 0; i < heights.Length - 1; i++)
                if (y <= heights[i + 1])
                    return Mathf.Lerp(radii[i], radii[i + 1], Mathf.InverseLerp(heights[i], heights[i + 1], y));
            return radii[^1];
        }

        /// <summary>Cap underside height (the ceiling collider) at a distance from the axis.</summary>
        internal static float Underside(float radius) => CapHeight(radius) - CapThickness;

        /// <summary>
        /// A soft clay mass leaning on the wall (buttress, chimney breast): a D-shaped section lofted through the rows
        /// (height, half width at the wall, depth into the room), closed at the bottom and top. Positions are relative to Centre.
        /// </summary>
        internal static Mesh WallMassMesh(string name, float angle, IReadOnlyList<Vector3> rows, float lumps = 0.015f, float ceilingOffset = -0.03f, int across = 14)
        {
            var b = new MeshBuilder();
            var ring = across + 1;
            for (var j = 0; j < rows.Count; j++)
            {
                var (y, half, depth) = (rows[j].x, rows[j].y, rows[j].z);
                var back = WallRadius(y) + 0.005f;
                for (var i = 0; i <= across; i++)
                {
                    var u = i / (float)across;
                    var bulge = Mathf.Pow(Mathf.Max(Mathf.Sin(u * Mathf.PI), 0f), 0.4f);
                    var lump = 1f + lumps * Mathf.Sin(y * 9f + u * 7f + angle);
                    var r = back - depth * bulge * lump;
                    var a = angle + Mathf.Cos(u * Mathf.PI) * half / back * Mathf.Rad2Deg;
                    var p = At(r, a, y) - Centre;
                    // Never through the cap: a row set above the ceiling follows its slope instead.
                    var height = Mathf.Min(y, Underside(r) + ceilingOffset);
                    b.Add(new Vector3(p.x, height, p.z), new Vector2(0f, j / (float)(rows.Count - 1)), Color.white);
                }
            }

            for (var j = 0; j < rows.Count - 1; j++)
            for (var i = 0; i < across; i++)
                b.Quad(j * ring + i, (j + 1) * ring + i, (j + 1) * ring + i + 1, j * ring + i + 1);
            // Caps: a fan from the middle of the first and last rows.
            foreach (var j in new[] { 0, rows.Count - 1 })
            {
                var mid = Vector3.zero;
                for (var i = 0; i <= across; i++)
                    mid += b.Vertices[j * ring + i];
                var centre = b.Add(mid / ring, new Vector2(0f, j == 0 ? 0f : 1f), Color.white);
                for (var i = 0; i < across; i++)
                    if (j == 0)
                        b.Tri(centre, j * ring + i + 1, j * ring + i);
                    else
                        b.Tri(centre, j * ring + i, j * ring + i + 1);
            }

            return PlantMeshFactory.Save(b.ToMesh(name));
        }

        /// <summary>Rows of a buttress: wide foot, a soft belly, narrowing to the beam it carries.</summary>
        internal static Vector3[] PierRows(float depth, float half, float top)
        {
            return new[]
            {
                new Vector3(0f, half * 1.2f, depth * 1.12f), new Vector3(0.25f, half * 1.08f, depth * 1.04f), new Vector3(0.9f, half, depth),
                new Vector3(1.5f, half * 0.95f, depth * 0.95f), new Vector3(top - 0.15f, half * 0.85f, depth * 0.8f), new Vector3(top, half * 0.6f, depth * 0.5f),
            };
        }

        /// <summary>Rows of the chimney breast above the fire mouth, up to the ceiling (the jambs are separate masses).</summary>
        internal static Vector3[] ChimneyRows()
        {
            const float top = 3.5f; // clamped to the ceiling's slope
            return new[]
            {
                new Vector3(FireMouthTop, ChimneyHalfWidth, ChimneyDepth), new Vector3(1.05f, ChimneyHalfWidth, ChimneyDepth),
                new Vector3(1.25f, ChimneyHalfWidth * 0.8f, ChimneyDepth * 0.82f), new Vector3(1.7f, ChimneyHalfWidth * 0.55f, ChimneyDepth * 0.6f),
                new Vector3(top, ChimneyHalfWidth * 0.45f, ChimneyDepth * 0.5f),
            };
        }

        internal static float JambAngle(float side) => ChimneyAngle + side * (ChimneyHalfWidth + FireMouthHalfWidth) / 2f / InnerRadius * Mathf.Rad2Deg;

        internal static Vector3[] JambRows()
        {
            var half = (ChimneyHalfWidth - FireMouthHalfWidth) / 2f + 0.03f;
            return new[] { new Vector3(0f, half * 1.1f, ChimneyDepth * 1.04f), new Vector3(FireMouthTop + 0.02f, half, ChimneyDepth) };
        }

        internal static Vector3 At(float radius, float angle, float y)
        {
            var a = angle * Mathf.Deg2Rad;
            return new Vector3(Centre.x + Mathf.Cos(a) * radius, y, Centre.z + Mathf.Sin(a) * radius);
        }

        /// <summary>Yaw that turns local +Z outward along <paramref name="angle"/>.</summary>
        internal static float Outward(float angle) => 90f - angle;

        internal static float Distance(Vector2 p) => Vector2.Distance(p, new Vector2(Centre.x, Centre.z));

        /// <summary>1 far away, 0 near the house: multiplies the visual terrain height so the garden is level with the floor.</summary>
        internal static float Flatten(Vector2 p) => Mathf.SmoothStep(0f, 1f, (Distance(p) - FlatRadius) / FlatBlend);

        /// <summary>Height of the cap's upper surface at a distance from the axis (the rim height beyond it).</summary>
        internal static float CapHeight(float radius)
        {
            for (var i = 0; i < CapTop.Length - 1; i++)
            {
                var a = CapTop[i];
                var b = CapTop[i + 1];
                if (radius <= a.x && radius >= b.x)
                    return Mathf.Lerp(a.y, b.y, (a.x - radius) / Mathf.Max(a.x - b.x, 1e-4f));
            }

            return radius > CapTop[0].x ? CapTop[0].y : HatchTop;
        }

        /// <summary>Set by the network scene builders (AlturasRed and AlturasTutorial) while they build: the match copy gets the house too.</summary>
        internal static bool ForceInNetwork;

        internal static bool Builds(bool network) => !network || InNetworkScene || ForceInNetwork;


        // ---- Rock face (pasada 8 prototype on one bay, pasada 9 the whole room): natural rock, WallStyle.RockFace ----
        /// <summary>
        /// The rock runs once around the room from behind the buttress at 22 degrees, so its seam (where the relief fades to the
        /// inset) hides behind that buttress. s is the distance along the wall from there, counter-clockwise.
        /// </summary>
        internal const float RockFrom = 22f;
        /// <summary>How far the relief may stand out of the wall into the room (metres); the 3D rocks stand out further.</summary>
        internal const float RockDepth = 0.4f;
        // Always proud of the clay wall behind (its lumps reach 9 cm), so no patch of rock shows the wall through.
        internal const float RockInset = 0.11f;
        // The relief fades to its inset over this length at the seam behind the buttress at 22 degrees.
        private const float RockSeam = 0.35f;
        /// <summary>The strata fractures run up to the right at this slant (radians, about 22 degrees).</summary>
        internal const float StrataTilt = 0.38f;
        // Mean spacing of the strata fractures (metres); each one is shifted up to 15 cm from it.
        private const float StrataSpacing = 1.15f;

        // Wall props placed by AlturasDressing whose spot the rock must respect (pasada 9 keeps their place on the rock face).
        /// <summary>
        /// Wall shelves (angle, height, books or jars): two by the barred door, two over the hammocks. Pasada 9: the door pair
        /// moves from 8 to 2 degrees, so the corner against the buttress at 22 can take an outcrop.
        /// </summary>
        internal static (float angle, float y, bool books)[] WallShelves => DoorExit ? PantryShelves : DoorShelves;
        private static readonly (float angle, float y, bool books)[] DoorShelves = { (2f, 1.0f, false), (2f, 1.4f, true), (281f, 1.5f, true), (301f, 1.5f, false) };
        /// <summary>Door layout: the pair by the door moves to the pantry beside the hearth (the ledge and the button take that wall).</summary>
        private static readonly (float angle, float y, bool books)[] PantryShelves = { (212f, 1.0f, false), (212f, 1.45f, true), (224f, 1.0f, false), (224f, 1.45f, false) };
        /// <summary>Hooks with bundles of drying twigs (angle, height).</summary>
        internal static (float angle, float y)[] TwigHooks => DoorExit ? PantryHooks : WallHooks;
        private static readonly (float angle, float y)[] WallHooks = { (136f, 1.62f), (229f, 1.42f), (60f, 1.95f) };
        private static readonly (float angle, float y)[] PantryHooks = { (160f, 1.75f) };
        /// <summary>The small round window low in the window bay (angle, centre height, glass radius).</summary>
        internal const float LookoutAngle = 85f;
        internal const float LookoutHeight = 0.95f;
        internal const float LookoutRadius = 0.2f;
        /// <summary>The spore-jar niche: in the log bay (hatch layout) or in the pantry (door layout).</summary>
        internal static float NicheAngle => DoorExit ? 233f : 112f;
        /// <summary>The cyan bell mushrooms: over the window bay (hatch layout) or crowning the MARCAR painting (door layout).</summary>
        internal static float BellShroomAngle => DoorExit ? 141f : 78f;
        internal static float BellShroomLift => DoorExit ? 0.1f : 0f;
        /// <summary>The alcove's little mushroom, clear of the window's curtains in the door layout.</summary>
        internal static float NookAngle => DoorExit ? 268f : HammockAngle;
        internal const float NicheHeight = 1.62f;
        internal const float PortraitHeight = 1.28f;
        /// <summary>
        /// The twig firewood stacked on the floor beside the hearth (centre angle, distance from the axis). Pasada 9: from 210 to
        /// the end of the hearth slab, in front of the right jamb, so the outcrop on the hearth's flank can come down to the floor.
        /// </summary>
        internal const float FirewoodAngle = 200f;
        internal const float FirewoodRadius = 2.4f * Plan;

        /// <summary>
        /// Wall props (angle, height, radius in metres): the rock settles into a smooth flat patch there (at RockInset), so each
        /// prop sits on stone, never in a hole, and no 3D rock covers it: the window and its curtains, the signs, the station
        /// brackets, the bell mushrooms, the niche, the portrait, the hooks, the shelves, the hammocks, the door and the corbel.
        /// </summary>
        /// <summary>The warm bracket mushrooms over the stations (log, stool, stump): angle and height.</summary>
        internal static (float angle, float height)[] StationTiers => DoorExit
            ? new[] { (96f, 2.25f), (128.5f, 2.25f), (22.5f, 2.25f) }
            : new[] { (LogAngle + 6f / Plan, 0.9f), (WindowAngle + 14f / Plan, 1.25f), (ShelfAngle, 1.6f) };

        internal static (float angle, float y, float radius)[] RockKeepOut => DoorExit ? _keepDoor ??= KeepOuts() : _keepHatch ??= KeepOuts();
        private static (float angle, float y, float radius)[] _keepDoor, _keepHatch;

        private static (float angle, float y, float radius)[] KeepOuts()
        {
            var list = new List<(float, float, float)>
            {
                // Window bay: the window, its two leaf curtains, the two signs, the bracket tier and the bell mushrooms.
                (WindowAngle, WindowHeight, 0.85f), (WindowAngle - 10f, 1.7f, 0.3f), (WindowAngle + 10f, 1.7f, 0.3f), (LookoutAngle, LookoutHeight, 0.5f),
                (ClimbSignAngle, 0.8f, 0.4f), (MarkSignAngle, 0.8f, 0.4f), (StationTiers[1].angle, StationTiers[1].height + 0.15f, 0.35f), (BellShroomAngle, 1.8f + BellShroomLift, 0.32f),
                // Log bay: the sign, the bracket tier and the niche with its jar.
                (LogAngle - 6f / Plan, 0.8f, 0.4f), (LogAngle + 6f / Plan, 1.05f, 0.4f), (NicheAngle, NicheHeight, 0.3f),
                // Bench bay: the ancestor's portrait. Stump bay: the sign and the bracket tier.
                (TableAngle, PortraitHeight, 0.4f), (BoostSignAngle, 0.8f, 0.4f), (StationTiers[2].angle, StationTiers[2].height + 0.15f, 0.4f),
                // The corbel that carries the beam at 352, and the little alcove mushroom.
                (352f, 1.95f, 0.4f), (NookAngle, 1.7f, 0.25f),
            };
            // The barred door (hatch layout) or the big door with its ledge and button (door layout).
            if (DoorExit)
            {
                list.AddRange(DoorKeepOuts());
                list.AddRange(GalleryKeepOuts());
            }
            else
                list.Add((360f + DoorAngle, 0.45f, 0.65f));
            // The three hammocks: both pegs (0.95 m) and the leaf's belly, which sags 0.4 m.
            for (var k = -1; k <= 1; k++)
                list.AddRange(new[] { (HammockAngle + k * 20f - 7f, 0.95f, 0.3f), (HammockAngle + k * 20f + 7f, 0.95f, 0.3f), (HammockAngle + k * 20f, 0.65f, 0.5f) });
            foreach (var (angle, y, _) in WallShelves)
                list.Add((angle, y, 0.45f));
            foreach (var (angle, y) in TwigHooks)
                list.Add((angle, y - 0.07f, 0.25f));
            return list.ToArray();
        }

        internal static float RockLength => Mathf.PI * 2f * InnerRadius;

        /// <summary>True where the wall is rock (pasada 9: everywhere, with WallStyle.RockFace).</summary>
        internal static bool InRockBay(float angle) => Wall == WallStyle.RockFace;

        /// <summary>Distance along the rock face (metres from the seam, counter-clockwise) of a wall angle.</summary>
        internal static float RockS(float angle) => Mathf.Repeat(angle - RockFrom, 360f) * Mathf.Deg2Rad * InnerRadius;

        /// <summary>Wall angle of a distance along the rock face.</summary>
        internal static float RockAngle(float s) => RockFrom + s / InnerRadius * Mathf.Rad2Deg;

        /// <summary>
        /// Radius of the visible wall face for mounting a prop: the rock's face (the relief, not the 3D rocks: no 3D rock covers
        /// a prop's spot), InnerRadius with the mud brick.
        /// </summary>
        internal static float WallSurface(float angle, float y)
        {
            if (!InRockBay(angle))
                return InnerRadius;
            return WallRadius(y) - RockHeight(RockS(angle), y, out _, out _);
        }

        /// <summary>Rock relief at s metres along the face and height y (see the overload with the crease distance).</summary>
        internal static float RockHeight(float s, float y, out float edge, out float crack) => RockHeight(s, y, out edge, out crack, out _);

        /// <summary>
        /// Rock relief at s metres along the face and height y: how far the face stands into the room. pasada 8 v2: a few big
        /// masses (1-2 m) between uneven diagonal strata fractures and sparse slanted cross fractures, each mass a low cap of three
        /// big facets plus one corner cut, leaning out (overhang) or back (ledge); deep cracks along the fractures, a rock foot at
        /// the floor, smooth flat patches behind the wall props, faded at the seam and under the vault. Pasada 9: endless strata
        /// (the face goes round the room), and never through a buttress, the chimney breast or a jamb.
        /// <paramref name="edge"/> is the distance to a mass border, <paramref name="crack"/> how deep in a crack (0-1),
        /// <paramref name="fine"/> the distance to the crease between two big facets of the same mass.
        /// </summary>
        internal static float RockHeight(float s, float y, out float edge, out float crack, out float fine)
        {
            var cos = Mathf.Cos(StrataTilt);
            var sin = Mathf.Sin(StrataTilt);
            var a = s * cos + y * sin;
            var b = -s * sin + y * cos;
            // Strata fractures, parallel but unevenly spaced, gently wavy (any number of them: the face runs round the room).
            float Stratum(int i) => i * StrataSpacing + (Hash01(i + 0.5f, 77f) - 0.5f) * 0.3f + 0.09f * Mathf.Sin(a * 1.1f + i * 2.3f) + 0.05f * Mathf.Sin(a * 2.9f + i);
            var k = Mathf.FloorToInt(b / StrataSpacing);
            while (b < Stratum(k))
                k--;
            while (b >= Stratum(k + 1))
                k++;
            var low = Stratum(k);
            var high = Stratum(k + 1);
            var mid = (low + high) / 2f;
            var dStrata = Mathf.Min(b - low, high - b);
            // Cross fractures inside the band: slanted, 2-3 m apart, uneven.
            const float cell = 2.5f;
            const float slant = 0.55f;
            var ac = a - (b - mid) * slant;
            var offset = Hash01(k + 3f, 5f) * cell;
            float Cross(float j) => offset + j * cell + (Hash01(j + 7f, k + 1f) - 0.5f) * 1.1f;
            var jj = Mathf.Floor((ac - offset) / cell);
            if (ac < Cross(jj))
                jj--;
            else if (ac >= Cross(jj + 1f))
                jj++;
            var x0 = Cross(jj);
            var x1 = Cross(jj + 1f);
            var dCross = Mathf.Min(ac - x0, x1 - ac) / Mathf.Sqrt(1f + slant * slant);
            edge = Mathf.Min(dStrata, dCross);

            // The mass: a low cap of three big facets meeting near its middle and one facet cutting a corner.
            var centre = new Vector2((x0 + x1) / 2f + (Hash01(jj + 21f, k) - 0.5f) * 0.4f, mid + (Hash01(jj, k + 23f) - 0.5f) * 0.2f);
            var here = new Vector2(ac, b);
            float best = 99f, second = 99f;
            for (var p = 0; p < 4; p++)
            {
                var turn = Hash01(jj + p * 5f, k + p * 3f) * 0.8f + p * 2.09f;
                var dir = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
                var slope = p < 3 ? 0.26f + 0.3f * Hash01(jj + p, k + 31f) : 0.8f;
                var at = p < 3 ? centre : centre + dir * (0.45f + 0.3f * Hash01(jj, k + 37f));
                var value = -slope * Vector2.Dot(here - at, dir);
                if (value < best)
                {
                    second = best;
                    best = value;
                }
                else if (value < second)
                {
                    second = value;
                }
            }

            fine = second - best;
            var lean = (Hash01(jj + 17f, k) - 0.6f) * 0.3f;
            var height = 0.2f + 0.18f * Hash01(jj + 11f, k + 13f) + lean * (b - mid) + best;
            crack = 0f;
            if (dStrata < 0.09f)
                crack = 1f - dStrata / 0.09f;
            if (dCross < 0.06f && Hash01(jj + 41f, k) > 0.25f)
                crack = Mathf.Max(crack, 1f - dCross / 0.06f);
            height -= 0.2f * crack * crack;
            // A rock foot at the floor, so the face meets the ground like the photos (no clay skirting with the rock).
            height = Mathf.Max(height, Mathf.Lerp(0.3f, 0f, y / 0.45f));
            height = Mathf.Clamp(height, RockInset, RockDepth);
            var fade = Mathf.SmoothStep(0f, 1f, s / RockSeam) * Mathf.SmoothStep(0f, 1f, (RockLength - s) / RockSeam) * Mathf.SmoothStep(0f, 1f, (WallTop - 0.05f - y) / 0.3f);
            var angle = RockAngle(s);
            foreach (var (ka, ky, kr) in RockKeepOut)
            {
                var dist = new Vector2(Mathf.DeltaAngle(angle, ka) * Mathf.Deg2Rad * InnerRadius, y - ky).magnitude;
                fade *= Mathf.SmoothStep(0f, 1f, (dist - kr) / 0.25f);
            }

            height = RockInset + (height - RockInset) * fade;
            // Never through a clay mass: behind a buttress, the chimney breast or a jamb the rock stays a hand behind its face.
            var mass = MassDepth(angle, y);
            if (mass > 0f)
                height = Mathf.Min(height, Mathf.Max(RockInset, mass - 0.04f));
            return height;
        }

        // The clay masses leaning on the wall (angle, rows of height, half width, depth), as drawn by WallMassMesh.
        private static readonly (float angle, Vector3[] rows)[] Masses = WallMasses();

        private static (float angle, Vector3[] rows)[] WallMasses()
        {
            var list = new List<(float, Vector3[])>();
            foreach (var (angle, depth, half) in Piers)
                list.Add((angle, PierRows(depth, half, PierTop)));
            list.Add((ChimneyAngle, ChimneyRows()));
            list.Add((JambAngle(-1f), JambRows()));
            list.Add((JambAngle(1f), JambRows()));
            return list.ToArray();
        }

        /// <summary>
        /// How far a clay mass (a buttress, the chimney breast or a jamb) stands into the room at a wall angle and height, from
        /// the wall face: the same D section as WallMassMesh (0 where there is none).
        /// </summary>
        internal static float MassDepth(float angle, float y)
        {
            var best = 0f;
            foreach (var (massAngle, rows) in Masses)
            {
                if (y < rows[0].x || y > rows[^1].x)
                    continue;
                var i = 0;
                while (i < rows.Length - 2 && y > rows[i + 1].x)
                    i++;
                var t = Mathf.InverseLerp(rows[i].x, rows[i + 1].x, y);
                var half = Mathf.Lerp(rows[i].y, rows[i + 1].y, t);
                var lateral = Mathf.Abs(Mathf.DeltaAngle(angle, massAngle)) * Mathf.Deg2Rad * InnerRadius / half;
                if (lateral < 1f)
                    best = Mathf.Max(best, Mathf.Lerp(rows[i].z, rows[i + 1].z, t) * Mathf.Pow(1f - lateral * lateral, 0.2f));
            }

            return best;
        }

        /// <summary>The open fire mouth between the jambs: no rock in there (the soot-dark back wall shows).</summary>
        internal static bool InFireMouth(float angle, float y) =>
            y < FireMouthTop + 0.03f && Mathf.Abs(Mathf.DeltaAngle(angle, ChimneyAngle)) * Mathf.Deg2Rad * InnerRadius < FireMouthHalfWidth + 0.03f;

        private static float Hash01(float x, float y)
        {
            var h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        /// <summary>
        /// Collision of the rock face: boxes every 3 degrees from the floor to the cap, whose inner face is the relief's most
        /// salient point in that slice (up to 2.2 m), so there is no ledge to stand on and nothing walks into the drawn rock.
        /// </summary>
        private static void RockColliders(Transform parent)
        {
            var top = CapHeight(OuterRadius) - CapThickness;
            const float slice = 3f;
            for (var a0 = 0f; a0 < 360f - 0.01f; a0 += slice)
            {
                // The box's inner face is the rock's most salient point in this slice (up to 2.2 m), less 3 cm of skin.
                var inner = InnerRadius;
                for (var a = a0; a <= a0 + slice + 0.001f; a += 0.5f)
                {
                    var s = RockS(a);
                    for (var y = 0f; y <= 2.2f; y += 0.04f)
                        inner = Mathf.Min(inner, WallRadius(y) - RockHeight(s, y, out _, out _));
                }

                inner += 0.03f;
                if (inner > InnerRadius - 0.02f || (DoorExit && Mathf.Abs(Mathf.DeltaAngle(a0 + slice / 2f, DoorAngle)) < DoorHalfAngle + slice))
                    continue;
                var mid = a0 + slice / 2f;
                var length = 2f * InnerRadius * Mathf.Tan(slice / 2f * Mathf.Deg2Rad);
                Box(parent, "Roca", At((inner + InnerRadius + 0.05f) / 2f, mid, top / 2f), new Vector3(length, top, InnerRadius + 0.05f - inner), Outward(mid));
            }
        }

        // ---- Pasada 9: 3D rocks pushing out of the face in outcrops (groups) all around the room ----
        /// <summary>
        /// The outcrops (angle of the big rock, its centre height, scale, side of the stratum it spreads to: +1 up the slant,
        /// -1 down it, roots hanging in front). Heavy and low in the corners by the buttresses and on the flanks of the hearth,
        /// small and high under the vault; the window, the door, the middle of the bench and the hammocks are left to breathe.
        /// Each anchor is only an intent: PlaceOutcrops moves it to the nearest spot that keeps every prop and station clear.
        /// </summary>
        internal static readonly (float angle, float y, float scale, int side, bool roots)[] Outcrops =
        {
            (12f, 0.5f, 1.0f, -1, true),      // door wall, against the buttress at 22 (its left): low and heavy
            (33f, 0.3f, 0.6f, 1, false),      // window bay, low at the buttress foot (right)
            (30f, 1.95f, 0.6f, 1, true),      // window bay, the same corner high up (roots)
            (71f, 0.3f, 0.65f, 1, false),     // window bay, low, leading into the heavy corner
            (80f, 0.25f, 0.65f, 1, true),     // window bay, low under the little lookout window, toward the pilaster at 95
            (100f, 0.3f, 0.6f, 1, false),     // log bay, low against the pilaster at 95 (behind the log, a way left)
            (124f, 0.3f, 0.55f, -1, false),   // log bay, low against the pilaster at 128
            (139f, 0.8f, 0.6f, 1, false),     // bench, left end, on its back
            (158f, 0.85f, 0.75f, -1, true),   // bench, right end: frames the hearth
            (209f, 0.5f, 1.15f, 1, true),     // the hearth's right flank: low and heavy
            (232f, 0.3f, 0.5f, -1, false),    // stump bay, low against the buttress at 240
            (249.5f, 0.55f, 0.85f, 1, true),  // alcove mouth, against the buttress at 240: frames the alcove
            (315f, 1.8f, 0.6f, -1, true),     // alcove end, high, against the buttress at 322 (roots)
            (331f, 1.75f, 0.65f, 1, false),   // door wall, high corner by the buttress at 322
            (353f, 0.35f, 0.75f, -1, false),  // door wall, low, between the door and the shelves
        };

        /// <summary>
        /// The 3D rocks: (s along the face, centre height, half width, half height, how far they stand out of the wall face,
        /// tilt of the top facet toward the room in degrees, seed = outcrop * 8 + member + 1). Placed and checked by PlaceOutcrops.
        /// </summary>
        internal static (float s, float y, float halfWidth, float halfHeight, float depth, float topTilt, int seed)[] Boulders =>
            DoorExit ? _bouldersDoor ??= PlaceOutcrops() : _bouldersHatch ??= PlaceOutcrops();
        private static (float s, float y, float halfWidth, float halfHeight, float depth, float topTilt, int seed)[] _bouldersDoor, _bouldersHatch;

        /// <summary>Outcrop (index into Outcrops) a 3D rock belongs to.</summary>
        internal static int BoulderGroup(int index) => (Boulders[index].seed - 1) / 8;

        // Way kept clear around every station and piece of furniture on the floor (metres beyond its edge): the gnome's
        // controller is 0.24 m wide, so 0.35 m lets one walk round every station.
        private const float StationClear = 0.35f;

        /// <summary>Floor stations and furniture in plan (segment ends in XZ, radius with the clearance, top height).</summary>
        internal static (Vector2 a, Vector2 b, float radius, float top)[] FloorKeepClear()
        {
            Vector2 Xz(float radius, float angle)
            {
                var p = At(radius, angle, 0f);
                return new Vector2(p.x, p.z);
            }

            var log = Xz(LogRadius, LogAngle);
            var tangent = new Vector2(-Mathf.Sin(LogAngle * Mathf.Deg2Rad), Mathf.Cos(LogAngle * Mathf.Deg2Rad)) * 0.65f;
            var stool = Xz(StoolRadius, StoolAngle);
            var stump = Xz(StumpRadius, StumpAngle);
            var table = Xz(TableRadius, TableAngle);
            var puff = Xz(PuffballRadius, PuffballAngle);
            var wood = Xz(FirewoodRadius, FirewoodAngle);
            var list = new[]
            {
                (log - tangent, log + tangent, Jump / 2f + StationClear, Jump), (stool, stool, 0.54f + StationClear, TowerOfTwo),
                (stump, stump, 0.5f + StationClear, ShelfTop), (table, table, 0.34f + StationClear, TableTop), (puff, puff, 0.17f + StationClear, 0.3f),
                (wood, wood, 0.3f, 0.15f),
            };
            // Door layout: the ledge under the button and the walk through the doorway stay clear too.
            return DoorExit ? list.Concat(DoorKeepClear()).ToArray() : list;
        }

        /// <summary>
        /// Whether a 3D rock (s, centre height, half width, half height, depth) fits: inside the wall's height, clear of every
        /// prop spot, buttress, the chimney breast and the stations on the floor (with a gnome's way round them), sitting on the
        /// bench or the alcove floor where it is over them, not too deep near the vault, and not on top of another outcrop.
        /// </summary>
        private static bool RockFits(float s, float y, float hw, float hh, float depth, List<(float s, float y, float halfWidth, float halfHeight, float depth, float topTilt, int seed)> placed,
            int group, (Vector2 a, Vector2 b, float radius, float top)[] floor)
        {
            if (s - hw < 0f || s + hw > RockLength || y < hh * 0.5f || y + hh > WallTop - 0.1f)
                return false;
            if (y > 1.5f && depth > 0.55f)
                return false;
            var angle = RockAngle(s);
            foreach (var (ka, ky, kr) in RockKeepOut)
            {
                var ds = Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(angle, ka)) * Mathf.Deg2Rad * InnerRadius - hw * 0.85f, 0f);
                var dy = Mathf.Max(Mathf.Abs(y - ky) - hh * 0.85f, 0f);
                if (ds * ds + dy * dy < kr * kr)
                    return false;
            }

            // Against a buttress, not into it (its foot is a fifth wider than its belly).
            foreach (var (pa, _, half) in Piers)
                if (y - hh < PierTop && Mathf.Abs(Mathf.DeltaAngle(angle, pa)) * Mathf.Deg2Rad * InnerRadius - hw * 0.85f < half * (y - hh < 0.3f ? 1.25f : 1.05f))
                    return false;
            if (Mathf.Abs(Mathf.DeltaAngle(angle, ChimneyAngle)) * Mathf.Deg2Rad * InnerRadius - hw * 0.85f < ChimneyHalfWidth + 0.1f)
                return false;
            bool Over(float from, float to) => Mathf.DeltaAngle(from, RockAngle(s + hw)) > 0f && Mathf.DeltaAngle(RockAngle(s - hw), to) > 0f;
            if (Over(BenchFrom - 2f, BenchTo + 2f) && (y - hh < BenchTop - 0.08f || depth > 0.42f))
                return false;
            if (Over(AlcoveFrom, AlcoveTo) && y - hh < AlcoveRise - 0.1f)
                return false;

            // The floor in front: sample the rock's front edge in plan against each station (only if the rock comes down to it).
            for (var t = -1f; t <= 1.01f; t += 0.5f)
            {
                var a = RockAngle(s + t * hw * 0.9f);
                var front = At(WallRadius(y) - depth * (1f - 0.55f * t * t), a, 0f);
                var p = new Vector2(front.x, front.z);
                foreach (var (sa, sb, radius, top) in floor)
                {
                    if (y - hh > top + 0.7f)
                        continue;
                    var ab = sb - sa;
                    var along = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - sa, ab) / ab.sqrMagnitude);
                    if (Vector2.Distance(p, sa + ab * along) < radius)
                        return false;
                }
            }

            foreach (var other in placed)
                if ((other.seed - 1) / 8 != group && Mathf.Abs(other.s - s) < (other.halfWidth + hw) * 0.8f && Mathf.Abs(other.y - y) < (other.halfHeight + hh) * 0.8f)
                    return false;
            return true;
        }

        /// <summary>
        /// Grows each outcrop: a big rock (moved to the nearest spot that fits), one or two medium ones along its stratum and up
        /// the strata, and one or two small ones at its foot. A rock that does not fit is made shallower, then dropped. Any rock
        /// whose top is higher than a jump gets a ridge instead of a ledge (nobody stands on it).
        /// </summary>
        private static (float s, float y, float halfWidth, float halfHeight, float depth, float topTilt, int seed)[] PlaceOutcrops()
        {
            var placed = new List<(float s, float y, float halfWidth, float halfHeight, float depth, float topTilt, int seed)>();
            if (!InRockBay(0f))
                return placed.ToArray();
            var floor = FloorKeepClear();
            var along = new Vector2(Mathf.Cos(StrataTilt), Mathf.Sin(StrataTilt));
            var up = new Vector2(-Mathf.Sin(StrataTilt), Mathf.Cos(StrataTilt));
            float[] nudges = { 0f, -0.15f, 0.15f, -0.3f, 0.3f, -0.45f, 0.45f, -0.6f, 0.6f };
            for (var g = 0; g < Outcrops.Length; g++)
            {
                var (angle, y0, scale, side, _) = Outcrops[g];
                var random = new System.Random(g * 977 + 13);
                float R() => (float)random.NextDouble();

                bool Add(Vector2 at, float hw, float hh, float depth, int member)
                {
                    // Shallower first (the room decides how far it may stand out), then a size down.
                    for (var shrink = 0; shrink < 3; shrink++)
                    {
                        for (var d = depth; d >= 0.22f; d *= 0.85f)
                            if (RockFits(at.x, at.y, hw, hh, d, placed, g, floor))
                            {
                                var top = at.y + hh;
                                // Only the foot pebbles (under a step and a half) keep a ledge.
                                var tilt = top > 0.3f ? 50f : 20f + 8f * R();
                                placed.Add((at.x, at.y, hw, hh, d, tilt, g * 8 + member + 1));
                                return true;
                            }

                        hw *= 0.8f;
                        hh *= 0.8f;
                    }

                    return false;
                }

                // The big rock: its anchor, else the nearest nudge along the wall (and a little up or down) that fits.
                var bigW = 0.55f * scale;
                var bigH = 0.47f * scale;
                var bigD = Mathf.Clamp(0.8f * scale, 0.3f, 0.8f);
                var anchor = new Vector2(RockS(angle), y0);
                var found = false;
                foreach (var dy in new[] { 0f, 0.12f, -0.12f })
                {
                    foreach (var ds in nudges)
                    {
                        var at = anchor + new Vector2(ds, dy);
                        if (!Add(at, bigW, bigH, bigD, 0))
                            continue;
                        anchor = at;
                        found = true;
                        break;
                    }

                    if (found)
                        break;
                }

                if (!found)
                    continue;
                var big = placed[^1];
                // Medium: along the stratum, leaning on the big one.
                var mw = big.halfWidth * (0.56f + 0.1f * R());
                var mh = big.halfHeight * (0.56f + 0.12f * R());
                Add(anchor + along * side * (big.halfWidth + mw * 0.55f) - up * 0.1f * big.halfHeight, mw, mh, big.depth * 0.7f, 1);
                // A second medium one stacked up the strata on the bigger outcrops.
                if (scale >= 0.75f)
                {
                    var m2w = big.halfWidth * (0.5f + 0.1f * R());
                    var m2h = big.halfHeight * (0.5f + 0.1f * R());
                    Add(anchor + up * (big.halfHeight * 0.9f + m2h * 0.45f) - along * side * 0.25f * big.halfWidth, m2w, m2h, big.depth * 0.6f, 2);
                }

                // Small ones at the foot, on the other side, and at the end of the stratum.
                var sw = big.halfWidth * (0.3f + 0.08f * R());
                Add(anchor - along * side * (big.halfWidth + sw * 0.4f) - up * big.halfHeight * 0.45f, sw, sw * 0.9f, Mathf.Max(0.25f, big.depth * 0.45f), 3);
                if (scale >= 0.9f)
                {
                    var s2 = big.halfWidth * (0.26f + 0.06f * R());
                    Add(anchor + along * side * (big.halfWidth * 1.9f + s2) - up * 0.2f * big.halfHeight, s2, s2 * 0.85f, Mathf.Max(0.22f, big.depth * 0.4f), 4);
                }
            }

            if (placed.Count > BoulderBlocksPerRow * BoulderAtlasRows)
                placed.RemoveRange(BoulderBlocksPerRow * BoulderAtlasRows, placed.Count - BoulderBlocksPerRow * BoulderAtlasRows);
            return placed.ToArray();
        }

        // ---- The 3D rocks' painted atlas (pasada 9): per rock one block of cells (4 value bands x 5 projection axes) ----
        // How far a 3D rock reaches behind the wall face (metres): less than the stalk's thickness.
        private const float RockBack = 0.01f;
        internal const int BoulderCell = 128;
        internal const int BoulderBands = 4;
        internal const int BoulderAxes = 5;
        internal const int BoulderAtlasWidth = 8192;
        internal const int BoulderAtlasHeight = 2048;
        internal const int BoulderBlocksPerRow = BoulderAtlasWidth / (BoulderCell * BoulderBands);
        internal const int BoulderAtlasRows = BoulderAtlasHeight / (BoulderCell * BoulderAxes);
        // Cell padding (texels) so the mipmaps of a cell do not bleed much into its neighbours.
        internal const int BoulderPad = 6;
        /// <summary>The painted light of the rock (wall frame: x along the wall counter-clockwise, y up, z into the room).</summary>
        internal static readonly Vector3 RockLight = new Vector3(-0.45f, 0.72f, 0.55f).normalized;

        /// <summary>Local frame of a 3D rock: origin on the wall face at its centre height (relative to Centre), along, inward.</summary>
        internal static void BoulderFrame(int index, out Vector3 origin, out Vector3 along, out Vector3 inward)
        {
            var (s, yc, _, _, _, _, _) = Boulders[index];
            var angle = RockAngle(s);
            var a = angle * Mathf.Deg2Rad;
            inward = new Vector3(-Mathf.Cos(a), 0f, -Mathf.Sin(a));
            along = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
            origin = At(WallRadius(yc), angle, yc) - Centre;
        }

        /// <summary>Extents of a rock's local box (x along, y up, z out of the wall) that the atlas cells map.</summary>
        internal static void BoulderBox(int index, out Vector3 min, out Vector3 max)
        {
            var (_, _, halfWidth, halfHeight, depth, _, _) = Boulders[index];
            min = new Vector3(-halfWidth * 1.08f, -halfHeight * 1.08f, -RockBack - 0.02f);
            max = new Vector3(halfWidth * 1.08f, halfHeight * 1.08f, depth * 1.02f);
        }

        /// <summary>
        /// Value band of a facet from its local normal: 0 lit (faces the painted light), 1 light middle, 2 middle, 3 shadow. The
        /// same light as the face's map; a small jitter keyed to the facet's plane, so a big facet keeps one value.
        /// </summary>
        internal static int BoulderBand(Vector3 normal, int seed)
        {
            var key = new Vector3(Mathf.Round(normal.x * 12f), Mathf.Round(normal.y * 12f), Mathf.Round(normal.z * 12f));
            var lambert = Vector3.Dot(normal, RockLight) + (Hash01(key.x + key.z * 3.1f + seed, key.y + 9.7f) - 0.5f) * 0.14f;
            return lambert > 0.8f ? 0 : lambert > 0.64f ? 1 : lambert > 0.46f ? 2 : 3;
        }

        /// <summary>Projection axis of a facet: 0 front (out of the wall), 1 / 2 the sides (+x / -x), 3 top, 4 underneath.</summary>
        internal static int BoulderAxis(Vector3 normal)
        {
            var ax = Mathf.Abs(normal.x);
            var ay = Mathf.Abs(normal.y);
            var az = Mathf.Abs(normal.z);
            if (az >= ax && az >= ay)
                return 0;
            if (ax >= ay)
                return normal.x > 0f ? 1 : 2;
            return normal.y > 0f ? 3 : 4;
        }

        /// <summary>The two cell coordinates (0-1) of a local point projected along an axis.</summary>
        internal static Vector2 BoulderCellCoords(Vector3 p, int axis, Vector3 min, Vector3 max)
        {
            var n = new Vector3(Mathf.InverseLerp(min.x, max.x, p.x), Mathf.InverseLerp(min.y, max.y, p.y), Mathf.InverseLerp(min.z, max.z, p.z));
            return axis == 0 ? new Vector2(n.x, n.y) : axis <= 2 ? new Vector2(n.z, n.y) : new Vector2(n.x, n.z);
        }

        /// <summary>Atlas uv of a cell point (rock, band, axis, cell coordinates 0-1).</summary>
        internal static Vector2 BoulderUv(int index, int band, int axis, Vector2 cell)
        {
            var x0 = index % BoulderBlocksPerRow * BoulderCell * BoulderBands + band * BoulderCell + BoulderPad;
            var y0 = index / BoulderBlocksPerRow * BoulderCell * BoulderAxes + axis * BoulderCell + BoulderPad;
            const float inner = BoulderCell - 2 * BoulderPad;
            return new Vector2((x0 + cell.x * inner) / BoulderAtlasWidth, (y0 + cell.y * inner) / BoulderAtlasHeight);
        }

        /// <summary>
        /// One 3D rock as a closed, convex, flat-faceted mesh (positions relative to Centre): an ellipsoid cut by a few big
        /// planes (front, a top ledge or a ridge, an overhang underneath, two strata-parallel sides, one corner, a few chips) and
        /// flat behind, inside the wall. Each facet maps into the atlas cell of its value band and projection axis.
        /// </summary>
        internal static Mesh BoulderMesh(int index, string name, int lon = 20, int lat = 12)
        {
            var (_, _, halfWidth, halfHeight, depth, topTilt, seed) = Boulders[index];
            BoulderFrame(index, out var origin, out var along, out var inward);
            BoulderBox(index, out var boxMin, out var boxMax);
            var rz = depth * 0.85f;
            var centre = new Vector3(0f, 0f, depth * 0.25f);
            float Support(Vector3 n) => Vector3.Dot(n, centre) + Mathf.Sqrt(Mathf.Pow(halfWidth * n.x, 2f) + Mathf.Pow(halfHeight * n.y, 2f) + Mathf.Pow(rz * n.z, 2f));
            var tilt = topTilt * Mathf.Deg2Rad;
            var random = new System.Random(seed * 131);
            float R() => (float)random.NextDouble();
            // Pasada 9: the top and the underside lie along the strata (turned up the slant), so each rock reads as a piece of its layer.
            var cosT = Mathf.Cos(StrataTilt);
            var sinT = Mathf.Sin(StrataTilt);
            Vector3 Strata(Vector3 v) => new Vector3(v.x * cosT - v.y * sinT, v.x * sinT + v.y * cosT, v.z).normalized;
            var cuts = new List<(Vector3 n, float d)>
            {
                (Vector3.forward, depth),
                (Strata(new Vector3((R() - 0.5f) * 0.3f, Mathf.Cos(tilt), Mathf.Sin(tilt))), 0f),
                (Strata(new Vector3((R() - 0.5f) * 0.3f, -0.75f, 0.66f)), 0f),
                (new Vector3(0.8f, 0.35f, 0.5f).normalized, 0f),
                (new Vector3(-0.75f, -0.25f, 0.6f).normalized, 0f),
                (new Vector3(R() > 0.5f ? 0.55f : -0.55f, R() > 0.5f ? 0.5f : -0.5f, 0.7f).normalized, 0f),
                // Flat behind, just inside the wall face: the stalk is only a few centimetres thick, so nothing shows outside.
                (Vector3.back, RockBack),
            };
            float[] reach = { 0.88f, 0.72f, 0.58f, 0.74f, 0.74f, 0.72f, 1f };
            cuts[0] = (Vector3.forward, depth * reach[0]);
            for (var k = 1; k < cuts.Count - 1; k++)
                cuts[k] = (cuts[k].n, Support(cuts[k].n) * reach[k]);
            // A few more chips at random, mostly facing the room, so no patch of the ellipsoid stays round.
            for (var k = 0; k < 4; k++)
            {
                var chipUp = (R() * 2f - 1f) * 0.6f;
                // On a ridged rock every chip faces down or sideways, so none opens a flat perch on top.
                if (topTilt >= 40f)
                    chipUp = -Mathf.Abs(chipUp);
                var n = new Vector3(R() * 2f - 1f, chipUp, 0.4f + R()).normalized;
                cuts.Add((n, Support(n) * (0.76f + 0.1f * R())));
            }

            // Ridged rocks: two 50-degree slopes meeting in a ridge instead of a crown, so nobody stands on top. Pasada 9: both
            // planes pass through a ridge point under the top of the rock, a little in front of the wall, so even a deep rock
            // (whose support is mostly depth) loses its dome.
            if (topTilt >= 40f)
            {
                var ridge = new Vector3(0f, halfHeight * 0.75f, depth * 0.5f);
                var front = cuts[1].n;
                var back = Strata(new Vector3(0f, Mathf.Cos(tilt), -Mathf.Sin(tilt)));
                cuts[1] = (front, Mathf.Min(cuts[1].d, Vector3.Dot(front, ridge)));
                cuts.Add((back, Vector3.Dot(back, ridge)));
            }

            // A dense ellipsoid, a little lumpy, pressed onto every cut plane: the planes become the big flat facets.
            var grid = new Vector3[(lon + 1) * (lat + 1)];
            for (var j = 0; j <= lat; j++)
            for (var i = 0; i <= lon; i++)
            {
                var theta = j / (float)lat * Mathf.PI;
                var phi = i / (float)lon * Mathf.PI * 2f;
                var lump = 1f + 0.05f * Mathf.Sin(phi * 3f + seed) * Mathf.Sin(theta * 2f + seed * 0.7f);
                var p = centre + new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi) * halfWidth, Mathf.Cos(theta) * halfHeight, Mathf.Sin(theta) * Mathf.Sin(phi) * rz) * lump;
                for (var pass = 0; pass < 3; pass++)
                    foreach (var (n, d) in cuts)
                    {
                        var over = Vector3.Dot(n, p) - d;
                        if (over > 0f)
                            p -= n * over;
                    }

                grid[j * (lon + 1) + i] = p;
            }

            Vector3 World(Vector3 p)
            {
                // The flat back is a chord of the round wall: pull anything behind the wall face back in (the stalk is thin).
                var w = origin + along * p.x + Vector3.up * p.y + inward * p.z;
                var flat = new Vector2(w.x, w.z);
                var limit = WallRadius(w.y) - 0.005f;
                if (flat.magnitude > limit)
                {
                    flat = flat.normalized * limit;
                    w = new Vector3(flat.x, w.y, flat.y);
                }

                return w;
            }
            var b = new MeshBuilder();
            void Facet(Vector3 p0, Vector3 p1, Vector3 p2)
            {
                // Outward facing (away from the rock's centre), each triangle with its own vertices: flat facets.
                var mid = (p0 + p1 + p2) / 3f;
                var cross = Vector3.Cross(p1 - p0, p2 - p0);
                if (cross.sqrMagnitude < 1e-10f)
                    return;
                if (Vector3.Dot(cross, mid - centre) < 0f)
                {
                    (p1, p2) = (p2, p1);
                    cross = -cross;
                }

                var normal = cross.normalized;
                var band = BoulderBand(normal, seed);
                var axis = BoulderAxis(normal);
                var k = b.Vertices.Count;
                foreach (var p in new[] { p0, p1, p2 })
                    b.Add(World(p), BoulderUv(index, band, axis, BoulderCellCoords(p, axis, boxMin, boxMax)), Color.white);
                b.Tri(k, k + 1, k + 2);
            }

            for (var j = 0; j < lat; j++)
            for (var i = 0; i < lon; i++)
            {
                var p00 = grid[j * (lon + 1) + i];
                var p10 = grid[j * (lon + 1) + i + 1];
                var p01 = grid[(j + 1) * (lon + 1) + i];
                var p11 = grid[(j + 1) * (lon + 1) + i + 1];
                Facet(p00, p10, p11);
                Facet(p00, p11, p01);
            }

            return PlantMeshFactory.Save(b.ToMesh(name));
        }

        /// <summary>The 3D rocks as convex colliders (the same meshes), named RocaBloque so the props can find their faces.</summary>
        private static void BoulderColliders(Transform parent)
        {
            for (var i = 0; i < Boulders.Length; i++)
            {
                var go = new GameObject("RocaBloque");
                go.transform.SetParent(parent);
                go.transform.position = Centre;
                var collider = go.AddComponent<MeshCollider>();
                // Coarser than the drawn rock (10 x 7), so the convex hull stays under PhysX's 256 polygons and matches the drawing.
                collider.sharedMesh = BoulderMesh(i, $"Madriguera_ColRocaBloque{i}", 10, 7);
                collider.convex = true;
            }
        }

        // ---------------- colliders (HeightsBlockoutBuilder) ----------------

        /// <summary>The measured collision of the house: wall ring, cap shell, pillar, bracket, stations and the garden fence.</summary>
        internal static void BuildColliders(Transform root)
        {
            var group = new GameObject("MadrigueraColision").transform;
            group.SetParent(root);

            // Stalk wall: a ring of boxes up to the cap's underside (the door is closed).
            var wallTop = CapHeight(OuterRadius) - CapThickness;
            const int segments = 40;
            var chord = 2f * WallColliderOuter * Mathf.Tan(Mathf.PI / segments) * 1.08f;
            for (var i = 0; i < segments; i++)
            {
                var angle = i * 360f / segments;
                if (WallBoxSkipped(angle))
                    continue;
                Box(group, "Pared", At((InnerRadius + WallColliderOuter) / 2f, angle, wallTop / 2f), new Vector3(chord, wallTop, WallColliderOuter - InnerRadius),
                    Outward(angle));
            }

            // Cap: a closed shell (top, hatch shaft, underside), so it stops both a gnome thrown from inside and one walking on top.
            var cap = new GameObject("Sombrero");
            cap.transform.SetParent(group);
            cap.transform.position = Centre;
            cap.AddComponent<MeshCollider>().sharedMesh = CapSolidMesh();

            // The way out: pillar, its cap platform and the bracket on its side (hatch layout only: in the door layout the
            // pillar has no part in the route and would hide the gallery, so the middle of the room stays open).
            if (!DoorExit)
            {
                var pillar = new GameObject("PilarSeta");
                pillar.transform.SetParent(group);
                pillar.transform.position = Centre;
                var stem = pillar.AddComponent<CapsuleCollider>();
                stem.radius = 0.34f;
                stem.height = PillarTop;
                stem.center = new Vector3(0f, PillarTop / 2f - 0.05f, 0f);
                var platform = new GameObject("PilarSombrero");
                platform.transform.SetParent(group);
                platform.transform.position = Centre;
                platform.AddComponent<MeshCollider>().sharedMesh = PillarCapMesh();
                platform.GetComponent<MeshCollider>().convex = true;
            }
            // The bracket's collider is its own mesh (AlturasBurrowBracket): look and collision are the same shape.
            // Door layout: no bracket on the pillar (the way out is the door); the door's own colliders instead.
            if (DoorExit)
                DoorColliders(group);
            else
            {
                var bracket = new GameObject("RepisaSeta");
                bracket.transform.SetParent(group);
                bracket.transform.SetPositionAndRotation(BracketHinge, BracketRotation);
                var bracketCollider = bracket.AddComponent<MeshCollider>();
                bracketCollider.sharedMesh = BracketMesh();
                bracketCollider.convex = true;
            }

            // Practice stations along the wall.
            var log = new GameObject("Tronco");
            log.transform.SetParent(group);
            log.transform.SetPositionAndRotation(At(LogRadius, LogAngle, Jump / 2f), Quaternion.Euler(0f, Outward(LogAngle) + 90f, 0f));
            var logCollider = log.AddComponent<CapsuleCollider>();
            logCollider.direction = 2;
            logCollider.radius = Jump / 2f;
            logCollider.height = 1.3f;
            // Door layout: straight-sided stations (the flared hull let a gnome climb them by spamming jump, 2026-12-01).
            if (DoorExit)
            {
                StraightStump(group, "Taburete", At(StoolRadius, StoolAngle, 0f), 0.45f, TowerOfTwo);
                StraightStump(group, "Tocon", At(StumpRadius, StumpAngle, 0f), 0.42f, ShelfTop);
            }
            else
            {
                Stump(group, "Taburete", At(StoolRadius, StoolAngle, 0f), 0.45f, TowerOfTwo);
                Stump(group, "Tocon", At(StumpRadius, StumpAngle, 0f), 0.42f, ShelfTop);
            }
            // Hobbit structure: buttresses and the chimney breast are solid up to the cap's underside (no ledge to stand on),
            // the fire mouth is closed by a box, the bench and the alcove floor are low steps (no station, no route shortcut).
            foreach (var (angle, depth, half) in Piers)
                WallMassCollider(group, $"Contrafuerte{Mathf.RoundToInt(angle)}", angle, PierRows(depth, half, PierTop), 3.5f);
            WallMassCollider(group, "Chimenea", ChimneyAngle, ChimneyRows(), 3.5f);
            foreach (var side in new[] { -1f, 1f })
                WallMassCollider(group, side < 0f ? "JambaIzq" : "JambaDer", JambAngle(side), JambRows(), FireMouthTop + 0.05f);
            Box(group, "BocaFuego", At(InnerRadius - ChimneyDepth / 2f + 0.02f, ChimneyAngle, FireMouthTop / 2f), new Vector3(FireMouthHalfWidth * 2f, FireMouthTop, ChimneyDepth),
                Outward(ChimneyAngle));
            ArcBoxes(group, "Banco", BenchFrom, BenchTo, BenchInner, InnerRadius + 0.05f, BenchTop);
            ArcBoxes(group, "TarimaAlcoba", AlcoveFrom, AlcoveTo, AlcoveInner, InnerRadius + 0.05f, AlcoveRise);
            Stump(group, "Mesa", At(TableRadius, TableAngle, 0f), 0.34f, TableTop);
            if (Wall == WallStyle.RockFace)
            {
                RockColliders(group);
                BoulderColliders(group);
            }
            var puff = new GameObject("BejinEstornudo");
            puff.transform.SetParent(group);
            puff.transform.position = At(PuffballRadius, PuffballAngle, 0.14f);
            puff.AddComponent<SphereCollider>().radius = 0.17f;

            // Back garden fence, invisible like the rest of the border.
            const int fence = 24;
            for (var i = 0; i < fence; i++)
            {
                var a0 = Mathf.Lerp(FenceFrom, FenceTo, i / (float)fence);
                var a1 = Mathf.Lerp(FenceFrom, FenceTo, (i + 1) / (float)fence);
                var p0 = At(GardenRadius, a0, 0f);
                var p1 = At(GardenRadius, a1, 0f);
                var length = Vector3.Distance(p0, p1) + 0.4f;
                var yaw = Mathf.Atan2(p1.x - p0.x, p1.z - p0.z) * Mathf.Rad2Deg;
                Box(group, "Valla", (p0 + p1) / 2f + Vector3.up * 2f, new Vector3(0.4f, 4f, length), yaw);
            }
        }

        /// <summary>Convex collider of a wall mass: the drawn rows plus one more row at <paramref name="top"/> (clamped to the cap).</summary>
        private static void WallMassCollider(Transform parent, string name, float angle, Vector3[] rows, float top)
        {
            var extended = new List<Vector3>(rows) { new(top, rows[^1].y, rows[^1].z) };
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = Centre;
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = WallMassMesh($"Madriguera_Col{name}", angle, extended, 0f, 0.05f);
            collider.convex = true;
        }

        /// <summary>A low curved step along the wall as chained boxes (6 degrees each), top at <paramref name="top"/>.</summary>
        private static void ArcBoxes(Transform parent, string name, float from, float to, float inner, float outer, float top)
        {
            var count = Mathf.CeilToInt((to - from) / 6f);
            for (var i = 0; i < count; i++)
            {
                var a0 = Mathf.Lerp(from, to, i / (float)count);
                var a1 = Mathf.Lerp(from, to, (i + 1) / (float)count);
                var mid = (a0 + a1) / 2f;
                var length = 2f * outer * Mathf.Tan((a1 - a0) / 2f * Mathf.Deg2Rad);
                Box(parent, name, At((inner + outer) / 2f, mid, top / 2f), new Vector3(length, top, outer - inner), Outward(mid));
            }
        }

        private static void Box(Transform parent, string name, Vector3 centre, Vector3 size, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(centre, Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<BoxCollider>().size = size;
        }

        private static void Stump(Transform parent, string name, Vector3 foot, float radius, float height)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = foot;
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = StumpMesh(radius, height);
            collider.convex = true;
        }

        // ---------------- shared meshes ----------------

        /// <summary>Closed cap shell for the collider: top from the rim to the hatch, down the shaft, underside back to the rim.</summary>
        internal static Mesh CapSolidMesh()
        {
            var profile = new List<Vector2>(CapTop);
            for (var i = CapTop.Length - 1; i >= 0; i--)
                profile.Add(CapTop[i] - new Vector2(0f, CapThickness));
            profile.Add(CapTop[0]);
            return PlantMeshFactory.Lathe("Madriguera_SombreroSolido", profile.ToArray(), 40);
        }

        /// <summary>The pillar's flat-topped cap (top exactly at PillarTop), drawn and used as its convex collider.</summary>
        internal static Mesh PillarCapMesh()
        {
            return PlantMeshFactory.Lathe("Madriguera_PilarSombrero", new[]
            {
                new Vector2(0f, PillarTop - 0.16f), new Vector2(0.5f, PillarTop - 0.12f), new Vector2(PillarCapRadius, PillarTop - 0.06f),
                new Vector2(PillarCapRadius + 0.02f, PillarTop - 0.02f), new Vector2(PillarCapRadius - 0.05f, PillarTop), new Vector2(0f, PillarTop),
            }, 28);
        }

        /// <summary>A round mushroom stump of the given top height (flat top, flared foot).</summary>
        internal static Mesh StumpMesh(float radius, float height)
        {
            return PlantMeshFactory.Lathe($"Madriguera_Tocon_{Mathf.RoundToInt(radius * 100f)}_{Mathf.RoundToInt(height * 100f)}", new[]
            {
                new Vector2(0f, 0f), new Vector2(radius * 1.2f, 0f), new Vector2(radius * 1.05f, height * 0.25f), new Vector2(radius, height * 0.8f),
                new Vector2(radius * 1.04f, height - 0.03f), new Vector2(radius * 0.92f, height), new Vector2(0f, height),
            }, 22);
        }
    }

    internal static partial class AlturasDressing
    {
        private static Material _burrowCap, _burrowStalk, _burrowFloor, _burrowRugA, _burrowRugB, _burrowRugC, _burrowStone, _burrowWood,
            _burrowRings, _burrowBark, _burrowEmber, _burrowHoney, _burrowAmber, _burrowGold, _burrowSkylight, _burrowWindow, _burrowRoot,
            _burrowLeaf, _burrowMoss, _burrowAcorn, _burrowBell, _burrowPlank;
        // Interior-only materials: inside, everything sits in the cap's shade, so each shadow colour IS the colour the eye reads.
        private static Material _inWall, _inMossBand, _inPillar, _inFloor, _inWood, _inRoot, _inStone, _inPlank, _inRugCream, _inRugTerra, _inRugHoney,
            _inCup, _inJar, _inBookGreen, _inBookCoral, _inBookLilac, _inPortrait, _inBeard, _inHat, _inDark, _inNose,
            _inCeiling, _inClay, _inPot, _inNiche, _inEmberBall, _inFloorEarth, _inClayMass, _inBeam, _inGill, _inBoards;
        private static Material _poolCyanSmall, _poolDusk, _beamDusk;
        private static Material _poolEmber, _poolHoney, _poolAmber, _haloHoney, _haloEmber;
        private static Mesh _burrowPebble, _burrowDisc;

        /// <summary>The mushroom house's visuals, lights and interior grade (see BurrowLayout for the measurements).</summary>
        private static void Burrow(Transform dressed)
        {
            var house = new GameObject("Madriguera").transform;
            house.SetParent(dressed);
            BurrowMaterials();
            BurrowShell(house);
            BurrowWayOut(house);
            BurrowStations(house);
            BurrowLights(house);
            BurrowOutside(house);
            CutDoorway(house);
            BurrowGrade(dressed);
        }

        private static void BurrowMaterials()
        {
            // The house is a mushroom: the plant shader (two-sided) with the outside and the inside of each surface.
            _burrowCap = S.Plant("MadrigueraSombrero", "#C2456A", "#FF9B7A", "#FF9B7A", 0f, "#FFFFFF", 0f, wind: 0f, power: 1.3f);
            _burrowCap.SetColor("_SpotColor", new Color(1f, 0.94f, 0.84f, 0.9f));
            _burrowCap.SetFloat("_SpotDensity", 1.3f);
            _burrowCap.SetFloat("_SpotSize", 0.16f);
            _burrowCap.SetColor("_InnerColor", S.Hex("#FFE2A0"));
            _burrowCap.SetFloat("_InnerMix", 1f);
            _burrowCap.SetColor("_GillColor", new Color(1f, 0.96f, 0.8f, 0.9f));
            _burrowCap.SetFloat("_GillCount", 96f);
            _burrowCap.SetColor("_ShadowTint", new Color(0.72f, 0.46f, 0.6f));
            // The gills glow honey from below: the ceiling inside, a warm ring under the rim outside.
            S.Glow(_burrowCap, new Color(0.22f, 0.13f, 0.04f), -1f, true, 0.4f, breath: 0.12f);

            _burrowStalk = S.Plant("MadrigueraPie", "#CDB3E6", "#FFF2E2", "#FFF2E2", 0f, "#FFFFFF", 0f, wind: 0f, power: 0.8f);
            _burrowStalk.SetColor("_InnerColor", S.Hex("#C98552"));
            _burrowStalk.SetFloat("_InnerMix", 1f);
            _burrowStalk.SetColor("_ShadowTint", new Color(0.74f, 0.5f, 0.62f));

            _burrowFloor = WarmMat("MadrigueraSuelo", "#D9714A", "#8E3E52");
            _burrowRugA = WarmMat("MadrigueraAlfombraCrema", "#F4CE96", "#B0706E");
            _burrowRugB = WarmMat("MadrigueraAlfombraMiel", "#E3A857", "#9A4F5E");
            _burrowRugC = WarmMat("MadrigueraAlfombraCoral", "#FF8F70", "#A8435E");
            _burrowStone = WarmMat("MadrigueraCanto", "#B9B6DC", "#6C5FA0");
            _burrowWood = WarmMat("MadrigueraMadera", "#E3A857", "#9A4F5E");
            _burrowRings = WarmMat("MadrigueraAnillos", "#F2C38B", "#C0806A");
            _burrowBark = WarmMat("MadrigueraCorteza", "#8A6AC8", "#4E3A8A");
            _burrowRoot = WarmMat("MadrigueraRaiz", "#A4643F", "#55304E");
            _burrowAcorn = WarmMat("MadrigueraBellota", "#C98552", "#6A3A55");
            _burrowBell = WarmMat("MadrigueraCampana", "#FFB81F", "#C2541E");
            _burrowPlank = WarmMat("MadrigueraTabla", "#E3A857", "#9A4F5E");

            _burrowEmber = GlowPlant("MadrigueraBrasa", "#B8321C", "#FF8A3D", new Color(2.2f, 0.8f, 0.15f), 0.25f, 2.6f, 0.35f);
            _burrowHoney = GlowPlant("MadrigueraMiel", "#C9743A", "#FFC46B", new Color(2.2f, 1.25f, 0.35f), 0.2f, 0.4f, 0.15f);
            _burrowAmber = GlowPlant("MadrigueraAmbar", "#C05A1E", "#FFA63D", new Color(0.9f, 0.42f, 0.08f), 0.55f, 0.3f, 0.12f);
            _burrowGold = GlowPlant("MadrigueraOro", "#C2541E", "#FFB81F", new Color(1.3f, 0.85f, 0.05f), 0.5f, 0.6f, 0.2f);
            _burrowSkylight = GlowPlant("MadrigueraTragaluz", "#FFC46B", "#FFE9B0", new Color(1.5f, 0.9f, 0.3f), -1f, 0.3f, 0.1f);
            // Windows: the back face looks out and glows honey (the lit house); the front, inside, shows the dusk outside.
            _burrowWindow = S.Plant("MadrigueraVentana", "#5E57B8", "#A08ACB", "#A08ACB", 0f, "#FFFFFF", 0f, wind: 0f);
            S.Glow(_burrowWindow, new Color(1.6f, 0.95f, 0.3f), -1f, true, 0.3f, breath: 0.1f);
            _burrowLeaf = S.Plant("MadrigueraHamaca", "#4E8A5A", "#9FD06A", "#C8F08A", 0.12f, "#E8FFB0", 0.6f, wind: 0.02f);
            _burrowLeaf.SetColor("_ShadowTint", new Color(0.55f, 0.6f, 0.62f));
            _burrowMoss = S.Plant("MadrigueraMusgo", "#3E6E62", "#8FB85A", "#B8E070", 0f, "#FFFFFF", 0f, wind: 0.01f);

            // Inside (pasada 4, hobbit): earth tones, sienna and ochre shadows, never lilac. Big surfaces use the plant shader so the
            // baked mushroom light (vertex colour, BakeLight) warms them near the fire and lets the corners sink.
            // EarthPlant(name, colour seen at the start of the uv, colour seen at the end): what the eye reads in the cap's shade.
            _inWall = EarthPlant("MadrigueraPared", "#B89470", "#957250");
            _inMossBand = S.Plant("MadrigueraZocalo", "#4E6A3A", "#86A85E", "#86A85E", 0f, "#FFFFFF", 0f, wind: 0f);
            _inMossBand.SetColor("_ShadowTint", new Color(0.95f, 0.9f, 0.8f));
            _inPillar = EarthPlant("MadrigueraPilar", "#6E5640", "#8A7052");
            // Ceiling vaults: dark umber at the hatch, warm lime plaster where they meet the wall; only a faint warmth of their own.
            _inCeiling = EarthPlant("MadrigueraTecho", "#5A4232", "#A88460");
            S.Glow(_inCeiling, new Color(0.06f, 0.035f, 0.012f), 0.7f, false, 0.3f, breath: 0.1f);
            _inFloorEarth = EarthPlant("MadrigueraSueloTierra", "#8A6A4C", "#6E5440");
            _inClayMass = EarthPlant("MadrigueraBarroMasa", "#8E5640", "#A86C50");
            _inBeam = EarthPlant("MadrigueraViga", "#3A1E10", "#4E2A16");
            _inGill = EarthPlant("MadrigueraLamina", "#2E2016", "#B8845A");
            _inBoards = EarthPlant("MadrigueraTablas", "#A0703E", "#8E6034");
            _inClay = WarmMat("MadrigueraBarro", "#C8885A", "#8A5A38");
            _inPot = WarmMat("MadrigueraOlla", "#7A6068", "#5A4650");
            _inNiche = WarmMat("MadrigueraNicho", "#6A4A38", "#4A3226");
            _inEmberBall = GlowPlant("MadrigueraBrasaViva", "#FF6A1F", "#FFD27A", new Color(2f, 0.7f, 0.12f), -1f, 3f, 0.4f);
            _inFloor = WarmMat("MadrigueraSueloDentro", "#A88A66", "#6E5440");
            _inWood = WarmMat("MadrigueraMaderaDentro", "#E0A868", "#A8743E");
            _inRoot = WarmMat("MadrigueraRaizDentro", "#A87A50", "#6E4426");
            _inStone = WarmMat("MadrigueraCantoDentro", "#D8CBB4", "#9A8670");
            _inPlank = WarmMat("MadrigueraTablaDentro", "#FFF1D2", "#E6D2A8");
            _inRugCream = WarmMat("MadrigueraAlfombraCremaDentro", "#F2E2C0", "#CDB48A");
            _inRugTerra = WarmMat("MadrigueraAlfombraTerracota", "#D8805A", "#A84E34");
            _inRugHoney = WarmMat("MadrigueraAlfombraMielDentro", "#E8B868", "#B88A3A");
            _inBookGreen = WarmMat("MadrigueraLibroVerde", "#98B870", "#62844A");
            _inBookCoral = WarmMat("MadrigueraLibroCoral", "#E89070", "#A8583A");
            _inBookLilac = WarmMat("MadrigueraLibroLila", "#A8BC84", "#6E8656");
            _inPortrait = WarmMat("MadrigueraRetrato", "#F2CF86", "#DDB46C");
            _inBeard = WarmMat("MadrigueraRetratoBarba", "#B5FFF7", "#94E0D8");
            _inHat = WarmMat("MadrigueraGorro", "#E3579F", "#B83C80");
            _inDark = WarmMat("MadrigueraRetratoTinta", "#3B2A5C", "#2A2238");
            _inNose = WarmMat("MadrigueraRetratoNariz", "#FF8C45", "#D8682E");
            // Acorn cups: two-sided, the inside shows the tea.
            _inCup = S.Plant("MadrigueraTaza", "#9A5E3A", "#D49248", "#D49248", 0f, "#FFFFFF", 0f, wind: 0f);
            _inCup.SetColor("_InnerColor", S.Hex("#7A3A2A"));
            _inCup.SetFloat("_InnerMix", 1f);
            _inCup.SetColor("_ShadowTint", new Color(0.9f, 0.75f, 0.7f));
            // Spore jars: a faint cool glow, the only cold note besides the wall bell mushrooms.
            _inJar = GlowPlant("MadrigueraFrasco", "#5FB3A8", "#B8FFF0", new Color(0.25f, 0.7f, 0.55f), 0.1f, 0.5f, 0.2f);

            var pool = AssetDatabase.LoadAssetAtPath<Texture2D>(PoolTexturePath);
            var additive = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Feel/FeelAdd.mat");
            _poolEmber = Additive("M2_CharcoBrasa", additive, new Color(1.25f, 0.45f, 0.1f, 1f), pool);
            _poolHoney = Additive("M2_CharcoMiel", additive, new Color(0.45f, 0.3f, 0.12f, 1f), pool);
            _poolAmber = Additive("M2_CharcoAmbar", additive, new Color(0.7f, 0.38f, 0.12f, 1f), pool);
            _poolCyanSmall = Additive("M2_CharcoCianSuave", additive, new Color(0.15f, 0.45f, 0.55f, 1f), pool);
            // The dusk outside, let in by the hatch and the window: the only cool light in the warm room.
            _poolDusk = Additive("M2_CharcoCrepusculo", additive, new Color(0.3f, 0.26f, 0.62f, 1f), pool);
            // Its own soft map: bright at the hatch, fading toward the pillar, feathered at the sides (black adds nothing).
            var shaftMap = BakeTexture("MadrigueraHaz", 64, 128, (u, v) =>
            {
                var side = Mathf.Exp(-Mathf.Pow((u - 0.5f) / 0.22f, 2f));
                var fall = Mathf.Pow(v, 1.6f) * Mathf.SmoothStep(0f, 0.15f, 1f - v + 0.15f);
                return Color.white * (side * fall);
            }, TextureWrapMode.Clamp);
            _beamDusk = Additive("M2_HazCrepusculo", additive, new Color(0.5f, 0.46f, 0.95f, 0.4f), shaftMap);
            _haloHoney = HaloMaterial("M2_HaloMiel", new Color(1.3f, 0.72f, 0.16f, 1f));
            _haloEmber = HaloMaterial("M2_HaloBrasa", new Color(1.5f, 0.42f, 0.06f, 1f));

            _burrowPebble = PlantMeshFactory.Lathe("Madriguera_Canto", new[]
            {
                new Vector2(0f, 0f), new Vector2(0.42f, 0.04f), new Vector2(0.5f, 0.22f), new Vector2(0.42f, 0.42f), new Vector2(0f, 0.5f),
            }, 16);
            // A flat disc of unit radius facing up (rim to centre, so the front face is the top).
            _burrowDisc = PlantMeshFactory.Lathe("Madriguera_Disco", new[] { new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f) }, 32);
        }

        // Interior surfaces: warm shadow (never grey), no ground gradient (the whole room sits at the ground).
        private static Material WarmMat(string name, string light, string shadow)
        {
            var material = S.Mat(name, light, shadow);
            material.SetFloat("_GroundGradient", 0f);
            return material;
        }

        // Big interior surfaces: flat earth colour on the plant shader, which multiplies the baked vertex light (BakeLight). The
        // albedo is chosen so that, in the cap's shade and under an average baked light, the eye reads exactly `seenStart`/`seenEnd`.
        private static Material EarthPlant(string name, string seenStart, string seenEnd)
        {
            var tint = new Color(0.94f, 0.86f, 0.76f);
            string Albedo(string seen)
            {
                var c = S.Hex(seen);
                return "#" + ColorUtility.ToHtmlStringRGB(new Color(Mathf.Clamp01(c.r / (tint.r * AverageBakedLight)),
                    Mathf.Clamp01(c.g / (tint.g * AverageBakedLight)), Mathf.Clamp01(c.b / (tint.b * AverageBakedLight))));
            }

            var material = S.Plant(name, Albedo(seenStart), Albedo(seenEnd), Albedo(seenEnd), 0f, "#FFFFFF", 0f, wind: 0f);
            material.SetColor("_ShadowTint", tint);
            material.SetFloat("_Translucency", 0f);
            return material;
        }

        /// <summary>The pillar's cap inside: the house's coral, desaturated into the earth palette (its gills and spots kept).</summary>
        private static Material PillarCapMaterial()
        {
            const string path = "Assets/_Project/Materials/V2/M2P_MadrigueraSombreroPilar.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(_burrowCap);
                AssetDatabase.CreateAsset(material, path);
            }

            material.CopyPropertiesFromMaterial(_burrowCap);
            material.SetColor("_RootColor", S.Hex("#94504E"));
            material.SetColor("_TipColor", S.Hex("#C08A6E"));
            material.SetColor("_EdgeColor", S.Hex("#C08A6E"));
            material.SetColor("_ShadowTint", new Color(0.86f, 0.74f, 0.66f));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material GlowPlant(string name, string root, string tip, Color glow, float start, float pulse, float breath)
        {
            var material = S.Plant(name, root, tip, tip, 0f, "#FFFFFF", 0f, wind: 0f);
            material.SetColor("_ShadowTint", new Color(0.85f, 0.6f, 0.55f));
            S.Glow(material, glow, start, false, pulse, breath: breath, rim: 0.4f);
            return material;
        }

        // ---------------- shell: stalk, cap, floor, rug ----------------

        private static void BurrowShell(Transform house)
        {
            var c = BurrowLayout.Centre;
            var wallTop = BurrowLayout.CapHeight(BurrowLayout.OuterRadius) - BurrowLayout.CapThickness * 0.5f;
            const float p = BurrowLayout.Plan;
            var stalk = PlantMeshFactory.Lathe("Madriguera_Pie", new[]
            {
                new Vector2(3.12f * p, 0f), new Vector2(3.1f * p, 0.4f), new Vector2(3.06f * p, 1.0f), new Vector2(3.02f * p, 1.7f), new Vector2(3.0f * p, wallTop),
            }, 64);
            S.Spawn(house, "Pie", stalk, _burrowStalk, c, Quaternion.identity, 1f);

            var cap = PlantMeshFactory.Lathe("Madriguera_Sombrero", BurrowLayout.CapTop, 96, 0.015f, 11);
            S.Spawn(house, "Sombrero", cap, _burrowCap, c, Quaternion.identity, 1f);
            // Rolled rim (the gutter of the gills): a fat lip so the edge never reads as paper.
            var rim = new List<Vector3>();
            var radii = new List<float>();
            var lip = BurrowLayout.CapTop[0].x - 0.06f;
            for (var i = 0; i <= 96; i++)
            {
                var a = i / 96f * Mathf.PI * 2f;
                rim.Add(new Vector3(Mathf.Cos(a) * lip, BurrowLayout.CapTop[0].y + 0.02f, Mathf.Sin(a) * lip));
                radii.Add(0.14f);
            }

            S.Spawn(house, "Canalon", PlantMeshFactory.Tube("Madriguera_Canalon", rim, radii, 10), _burrowCap, c, Quaternion.identity, 1f);

            WeldSeam(stalk, 64);
            WeldSeam(cap, 96);

            // Inner wall: hand-smoothed clay just inside the stalk (soft lumps pushed in, never out), with a moss skirting.
            // Pasada 5: wall, vault and floor carry a generated colour map (motif + baked mushroom light) on LigneClaire.
            _inWall = PaintedMat("MadrigueraParedPintada", WallMap(BurrowLayout.Wall));
            var wall = S.Spawn(house, "Pared", HobbitWall(), _inWall, c, Quaternion.identity, 1f);
            wall.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var ceiling = new List<Vector2>();
            for (var i = 0; i <= 16; i++)
            {
                var r = Mathf.Lerp(BurrowLayout.HatchRadius + 0.02f, CeilingEdge, i / 16f);
                ceiling.Add(new Vector2(r, CeilingHeight(r)));
            }

            var ceilingMesh = PlantMeshFactory.Lathe("Madriguera_Techo", ceiling.ToArray(), 128);
            WeldSeam(ceilingMesh, 128);
            LatheUv(ceilingMesh, 128);
            _inCeiling = PaintedMat("MadrigueraTechoPintado", CeilingMap());
            var ceilingGo = S.Spawn(house, "Techo", ceilingMesh, _inCeiling, c, Quaternion.identity, 1f);
            ceilingGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            WallStructure(house);
            if (BurrowLayout.Wall == BurrowLayout.WallStyle.RockFace)
                RockBay(house);
            // With the rock face the rock itself comes down to the floor (its foot), with ferns: no clay skirting.
            if (!BurrowLayout.InRockBay(0f))
            {
                var skirting = S.Spawn(house, "Zocalo", PlantMeshFactory.Lathe("Madriguera_Zocalo", new[] { new Vector2(2.96f * p, 0.17f), new Vector2(3.0f * p, 0.08f), new Vector2(3.08f * p, 0f) }, 128),
                    _inMossBand, c, Quaternion.identity, 1f);
                skirting.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                BakeLight(skirting);
            }

            // Packed earth floor (rim to centre, so it faces up), dense enough to carry the baked firelight.
            var floorProfile = new Vector2[9];
            for (var i = 0; i < floorProfile.Length; i++)
                floorProfile[i] = new Vector2(Mathf.Lerp(BurrowLayout.InnerRadius + 0.15f, 0f, i / (float)(floorProfile.Length - 1)), 0f);
            const float floorMap = 6.4f * p;
            var floorMesh = PlantMeshFactory.Lathe("Madriguera_SueloHobbit", floorProfile, 96);
            PlanarUv(floorMesh, floorMap);
            _inFloorEarth = PaintedMat("MadrigueraSueloPintado", FloorMap(floorMap));
            var floor = S.Spawn(house, "Suelo", floorMesh, _inFloorEarth, c + Vector3.up * 0.02f, Quaternion.identity, 1f);
            floor.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // The root-and-earth burrow (AlturasBurrowRoots.cs) paints the floor as mud.
            if (BurrowRoots.Enabled && !BurrowRock.Enabled)
                MudFloor(house);
            // Bryan 2026-12-02: the braided rug did not fit the style; the trunk's roots, moss and stepping stones instead
            // (AlturasBurrowRootRing.cs).
            RootRing(house);
        }

        // ---------------- the way out ----------------

        private static void BurrowWayOut(Transform house)
        {
            var c = BurrowLayout.Centre;
            // Central mushroom pillar: flared stem and a flat cap at PillarTop (hatch layout only; see BuildColliders).
            if (!BurrowLayout.DoorExit)
            {
                var pillar = S.Spawn(house, "PilarSeta", FlutedColumn(), _inPillar, c, Quaternion.identity, 1f);
                BakeLight(pillar, ClayFibres);
                PillarLife(house);
                S.Spawn(pillar.transform, "Sombrero", BurrowLayout.PillarCapMesh(), PillarCapMaterial(), Vector3.zero, Quaternion.identity, 1f, local: true);
                // Two gold brackets under the platform: the way up is the brightest warm thing in the room.
                for (var k = 0; k < 2; k++)
                {
                    var angle = BurrowLayout.BracketAngle + 150f + k * 70f;
                    Bracket(house, BurrowLayout.At(0.3f, angle, BurrowLayout.PillarTop - 0.45f - k * 0.2f), angle, 0.32f, _burrowGold);
                }
            }

            // Step 1: the big bracket at 0.85 m (top surface = collider top).
            // The same mesh as its collider (AlturasBurrowBracket), so a gnome stands exactly on what it sees.
            if (!BurrowLayout.DoorExit)
                S.Spawn(house, "RepisaSeta", BurrowLayout.BracketMesh(), _burrowAmber, BurrowLayout.BracketHinge, BurrowLayout.BracketRotation, 1f);

            // The hatch: a tree-ring lid hinged on the west side, open, and the gold lever on the rim.
            var hinge = new GameObject("Trampilla").transform;
            hinge.SetParent(house);
            hinge.SetPositionAndRotation(BurrowLayout.At(BurrowLayout.HatchRadius + 0.05f, 180f, BurrowLayout.HatchTop), Quaternion.Euler(0f, 90f, 0f));
            var lid = Slice(hinge, "Tapa", 0.5f);
            lid.localPosition = new Vector3(0f, 0.5f, -0.04f);
            // Door layout: the hatch is shut (an amber skylight over the room); hatch layout: open for the way out.
            lid.localRotation = Quaternion.Euler(BurrowLayout.DoorExit ? 0f : -80f, 0f, 0f);
            if (BurrowLayout.DoorExit)
                AmberSkylight(house);
            var lever = new GameObject("Palanca").transform;
            lever.SetParent(house);
            lever.SetPositionAndRotation(BurrowLayout.At(0.75f, 40f, BurrowLayout.HatchTop), Quaternion.Euler(0f, BurrowLayout.Outward(40f), 0f));
            S.Spawn(lever, "Mango", PlantMeshFactory.Tube("Madriguera_Palanca", new[] { Vector3.zero, new Vector3(0f, 0.18f, 0.04f), new Vector3(0f, 0.32f, 0.1f) },
                new[] { 0.03f, 0.025f, 0.022f }, 8), _burrowRoot, Vector3.zero, Quaternion.identity, 1f, local: true);
            Ball(lever, "Pomo", lever.TransformPoint(new Vector3(0f, 0.34f, 0.11f)), 0.075f, _burrowBell);
            // Rolled root ladder hanging under the rim, for the others once someone is up.
            var ladder = new GameObject("EscaleraRaices").transform;
            ladder.SetParent(house);
            ladder.position = BurrowLayout.At(BurrowLayout.HatchRadius + 0.05f, 10f, BurrowLayout.HatchTop - 0.25f);
            var coil = new List<Vector3>();
            for (var i = 0; i <= 30; i++)
            {
                var a = i / 30f * Mathf.PI * 5f;
                var r = 0.05f + i / 30f * 0.07f;
                coil.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, i / 30f * 0.25f - 0.12f));
            }

            S.Spawn(ladder, "Rollo", PlantMeshFactory.Tube("Madriguera_EscaleraRollo", coil, S.Taper(coil.Count, 0.025f, 0.025f), 6), _burrowRoot, Vector3.zero,
                Quaternion.Euler(0f, 90f - 10f, 0f), 1f, local: true);
        }

        // ---------------- practice stations, hearth, hammocks, bell, puffball ----------------

        private static void BurrowStations(Transform house)
        {
            // Door layout: bark-textured stations (AlturasBurrowProps).
            if (PropsV2)
                StationsV2(house);
            else
            {
            // Log 0.45 m (jump alone).
            var logSpine = new List<Vector3>();
            for (var i = 0; i <= 6; i++)
                logSpine.Add(new Vector3(0f, Mathf.Sin(i / 6f * Mathf.PI) * 0.03f, -0.65f + 1.3f * i / 6f));
            var log = S.Spawn(house, "Tronco", PlantMeshFactory.Tube("Madriguera_Tronco", logSpine, S.Taper(7, BurrowLayout.Jump / 2f, BurrowLayout.Jump / 2f - 0.02f), 14),
                _inWood, BurrowLayout.At(BurrowLayout.LogRadius, BurrowLayout.LogAngle, BurrowLayout.Jump / 2f), Quaternion.Euler(0f, BurrowLayout.Outward(BurrowLayout.LogAngle) + 90f, 0f), 1f);
            foreach (var end in new[] { -0.66f, 0.66f })
            {
                var face = S.Spawn(log.transform, "Anillos", _burrowDisc, _burrowRings, new Vector3(0f, 0f, end), Quaternion.Euler(end > 0f ? 90f : -90f, 0f, 0f),
                    BurrowLayout.Jump / 2f - 0.01f, local: true);
                face.transform.localScale = Vector3.one * (BurrowLayout.Jump / 2f - 0.01f);
            }

            // Stool 0.85 m under the window (tower of two to look out), stump 1.2 m (boost practice).
            S.Spawn(house, "Taburete", BurrowLayout.StumpMesh(0.45f, BurrowLayout.TowerOfTwo), _inWood, BurrowLayout.At(BurrowLayout.StoolRadius, BurrowLayout.StoolAngle, 0f), Quaternion.identity, 1f);
            BakeLight(S.Spawn(house, "Tocon", BurrowLayout.StumpMesh(0.42f, BurrowLayout.ShelfTop), _inPillar, BurrowLayout.At(BurrowLayout.StumpRadius, BurrowLayout.StumpAngle, 0f), Quaternion.identity, 1f));
            }

            // Acorn jars on the stump: something worth reaching (the angle step shrinks with the radius, so they stay on its top).
            for (var i = 0; i < 3; i++)
                Acorn(house, BurrowLayout.At(BurrowLayout.StumpRadius + (i - 1) * 0.18f, BurrowLayout.StumpAngle + (i - 1) * 6f / BurrowLayout.Plan, BurrowLayout.ShelfTop), 0.16f + i * 0.02f);

            Window(house, BurrowLayout.WindowAngle, BurrowLayout.WindowHeight, 0.3f);
            Hearth(house);
            Hammocks(house);
            BurrowHome(house);

            // Acorn bell hanging from the gills (a throw target) and the sneezing puffball by the hammocks.
            var bellTop = BurrowLayout.At(1.55f * BurrowLayout.Plan, BurrowLayout.BellAngle, BurrowLayout.CapHeight(1.55f * BurrowLayout.Plan) - BurrowLayout.CapThickness);
            var bell = new GameObject("Campana").transform;
            bell.SetParent(house);
            bell.position = bellTop;
            S.Spawn(bell, "Cuerda", PlantMeshFactory.Tube("Madriguera_CampanaCuerda", new[] { Vector3.zero, Vector3.down * 0.4f }, new[] { 0.015f, 0.015f }, 6),
                _burrowRoot, Vector3.zero, Quaternion.identity, 1f, local: true);
            S.Spawn(bell, "Campana", PlantMeshFactory.Lathe("Madriguera_Campana", new[]
            {
                new Vector2(0f, -0.69f), new Vector2(0.2f, -0.72f), new Vector2(0.18f, -0.66f), new Vector2(0.13f, -0.55f), new Vector2(0.11f, -0.46f), new Vector2(0.06f, -0.4f), new Vector2(0f, -0.39f),
            }, 18), _burrowBell, Vector3.zero, Quaternion.identity, 1f, local: true);
            var puff = S.Spawn(house, "BejinEstornudo", S._puffMesh, S._puff, BurrowLayout.At(BurrowLayout.PuffballRadius, BurrowLayout.PuffballAngle, 0f), Quaternion.identity, 0.42f);
            S.Alive(puff, 0.5f, 0.2f, 0.05f);

            if (BurrowLayout.DoorExit)
            {
                // Door layout: the big door with its button (AlturasBurrowDoor) and the illustrated signs, in circuit order.
                BurrowDoor(house);
                BurrowGallery(house);
                return;
            }

            // The front door is barred from inside by a root grown across it: everybody uses the hatch.
            var inside = BurrowLayout.At(BurrowLayout.InnerRadius - 0.02f, BurrowLayout.DoorAngle, 0.45f);
            var doorIn = Slice(house, "PuertaDentro", 0.42f);
            doorIn.SetPositionAndRotation(inside, Quaternion.Euler(90f, BurrowLayout.Outward(BurrowLayout.DoorAngle) + 180f, 0f));
            var doorRing = new List<Vector3>();
            for (var i = 0; i <= 24; i++)
            {
                var t = i / 24f * Mathf.PI * 2f;
                doorRing.Add(new Vector3(Mathf.Cos(t) * 0.47f, Mathf.Sin(t) * 0.47f, 0f));
            }

            // Thick round root frame (hobbit pass): the door reads as a door from across the room.
            BakeLight(S.Spawn(house, "MarcoPuerta", PlantMeshFactory.Tube("Madriguera_MarcoPuerta", doorRing, S.Taper(doorRing.Count, 0.09f, 0.09f), 10), _inBeam,
                BurrowLayout.At(BurrowLayout.InnerRadius - 0.06f, BurrowLayout.DoorAngle, 0.45f), Quaternion.Euler(0f, BurrowLayout.Outward(BurrowLayout.DoorAngle), 0f), 1f));
            var across = Quaternion.Euler(0f, BurrowLayout.Outward(BurrowLayout.DoorAngle) + 90f, 0f);
            S.Spawn(house, "RaizAtranco", PlantMeshFactory.Tube("Madriguera_Atranco", new[] { new Vector3(0f, -0.25f, -0.7f), new Vector3(0f, 0.05f, 0f), new Vector3(0f, 0.3f, 0.7f) },
                new[] { 0.1f, 0.08f, 0.1f }, 10), _inRoot, inside + Quaternion.Euler(0f, BurrowLayout.Outward(BurrowLayout.DoorAngle), 0f) * Vector3.back * 0.12f, across, 1f);

            if (BurrowLayout.SignsWithWords)
            {
                // Pasada 7: the same distance along the wall as before (the angles shrink with the bigger radius).
                Sign(house, BurrowLayout.LogAngle - 6f / BurrowLayout.Plan, "SALTAR", "Espacio");
                Sign(house, BurrowLayout.WindowAngle - 17f / BurrowLayout.Plan, "SUBIRTE", "Clic");
                Sign(house, BurrowLayout.ShelfAngle + 10f / BurrowLayout.Plan, "AUPAR", "R");
                Sign(house, BurrowLayout.WindowAngle + 17f / BurrowLayout.Plan, "MARCAR", "F");

            }
        }

        private static void Hearth(Transform house)
        {
            var a = BurrowLayout.ChimneyAngle;
            var c = BurrowLayout.Centre;
            var inward = Quaternion.Euler(0f, BurrowLayout.Outward(a) + 180f, 0f);
            // Chimney-niche (hobbit pass): a clay breast up to the vault over the fire mouth, two jambs, a lintel of river stones,
            // a mantel with jars, the soot-dark back and a stone hearth slab. Same rows as the colliders (BurrowLayout).
            BakeLight(S.Spawn(house, "Chimenea", BurrowLayout.WallMassMesh("Madriguera_Chimenea", a, BurrowLayout.ChimneyRows(), 0.02f, across: 64), _inClayMass, c, Quaternion.identity, 1f), ClayFibres);
            foreach (var side in new[] { -1f, 1f })
                BakeLight(S.Spawn(house, "Jamba", BurrowLayout.WallMassMesh(side < 0f ? "Madriguera_JambaI" : "Madriguera_JambaD", BurrowLayout.JambAngle(side),
                    BurrowLayout.JambRows(), across: 24), _inClayMass, c, Quaternion.identity, 1f), ClayFibres);
            var front = BurrowLayout.InnerRadius - BurrowLayout.ChimneyDepth;
            if (PropsV2)
                HearthV2(house, a, front);
            else
            {
                for (var k = 0; k <= 8; k++)
                {
                    var t = k / 8f;
                    var lateral = Mathf.Lerp(-BurrowLayout.FireMouthHalfWidth - 0.04f, BurrowLayout.FireMouthHalfWidth + 0.04f, t);
                    var at = BurrowLayout.At(front - 0.02f, a + lateral / front * Mathf.Rad2Deg, BurrowLayout.FireMouthTop - 0.03f + Mathf.Sin(t * Mathf.PI) * 0.04f);
                    S.Spawn(house, "Dintel", _burrowPebble, _inStone, at, inward * Quaternion.Euler(0f, k * 53f, 90f), 0.2f + (k % 2) * 0.03f);
                }

                var mantel = S.Spawn(house, "Repisa", Board(), _inWood, BurrowLayout.At(front - 0.02f, a, 1.05f), Quaternion.Euler(0f, BurrowLayout.Outward(a), 0f), 1f);
                mantel.transform.localScale = new Vector3(BurrowLayout.ChimneyHalfWidth * 0.95f, 0.45f, 0.14f);
                var pot = PlantMeshFactory.Lathe("Madriguera_Tarro", new[]
                {
                    new Vector2(0f, 0f), new Vector2(0.4f, 0.02f), new Vector2(0.5f, 0.45f), new Vector2(0.36f, 0.85f), new Vector2(0.42f, 1f), new Vector2(0f, 1f),
                }, 14);
                for (var k = 0; k < 5; k++)
                {
                    var lateral = (k - 2f) * 0.42f;
                    S.Spawn(house, "TarroRepisa", pot, k % 2 == 0 ? _inClay : _inBookGreen, BurrowLayout.At(front - 0.05f, a + lateral / front * Mathf.Rad2Deg, 1.077f),
                        Quaternion.identity, 0.13f + (k % 3) * 0.03f);
                }
            }

            var soot = S.Spawn(house, "Hollin", _burrowDisc, _inNiche, BurrowLayout.At(BurrowLayout.WallRadius(0.35f) - 0.01f, a, 0.36f),
                Quaternion.Euler(90f, BurrowLayout.Outward(a) + 180f, 0f), 1f);
            soot.transform.localScale = new Vector3(BurrowLayout.FireMouthHalfWidth + 0.04f, 1f, 0.42f);
            var slab = S.Spawn(house, "Solera", _burrowPebble, _inStone, BurrowLayout.At(front - 0.18f, a, 0.0f), Quaternion.Euler(0f, BurrowLayout.Outward(a), 0f), 1f);
            slab.transform.localScale = new Vector3(1.2f * BurrowLayout.Plan, 0.08f, 0.5f * BurrowLayout.Plan);

            // Fire ring of stones inside the mouth, crossed twig logs and live embers in it (a quarter bigger with the wider mouth).
            var ring = BurrowLayout.At(BurrowLayout.FireRadius, a, 0f);
            for (var k = 0; k < 11; k++)
            {
                var t = k / 11f * Mathf.PI * 2f;
                S.Spawn(house, "AroPiedra", _burrowPebble, _inStone, ring + new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)) * 0.33f, Quaternion.Euler(0f, k * 47f, 0f), 0.18f + (k % 3) * 0.025f);
            }

            var logMesh = PlantMeshFactory.Tube("Madriguera_LenoFuego", new[] { new Vector3(0f, 0f, -0.24f), new Vector3(0f, 0.015f, 0f), new Vector3(0f, 0f, 0.24f) },
                new[] { 0.04f, 0.045f, 0.035f }, 8);
            for (var k = 0; k < 3; k++)
                S.Spawn(house, "LenoFuego", logMesh, _inRoot, ring + Vector3.up * (0.04f + k * 0.03f), Quaternion.Euler(k == 2 ? -12f : 0f, k * 60f + 20f, 0f), 0.95f);
            var sparkRandom = new System.Random(9);
            for (var k = 0; k < 7; k++)
            {
                var t = (float)sparkRandom.NextDouble() * Mathf.PI * 2f;
                var r = (float)sparkRandom.NextDouble() * 0.14f;
                Ball(house, "Brasa", ring + new Vector3(Mathf.Cos(t) * r, 0.03f, Mathf.Sin(t) * r), 0.03f + (float)sparkRandom.NextDouble() * 0.02f, _inEmberBall);
            }

            // A plum iron pot hangs from under the lintel over the fire.
            var chain = new List<Vector3>();
            for (var k = 0; k <= 4; k++)
                chain.Add(new Vector3(Mathf.Sin(k * 1.3f) * 0.008f, -0.22f * k / 4f, 0f));
            S.Spawn(house, "Cadena", PlantMeshFactory.Tube("Madriguera_Cadena", chain, S.Taper(chain.Count, 0.012f, 0.012f), 6), _inRoot,
                ring + Vector3.up * (BurrowLayout.FireMouthTop - 0.01f), Quaternion.identity, 1f);
            S.Spawn(house, "Olla", PlantMeshFactory.Lathe("Madriguera_Olla", new[]
            {
                new Vector2(0f, 0f), new Vector2(0.11f, 0.015f), new Vector2(0.16f, 0.09f), new Vector2(0.155f, 0.18f), new Vector2(0.115f, 0.23f),
                new Vector2(0.125f, 0.25f), new Vector2(0.1f, 0.265f), new Vector2(0f, 0.27f),
            }, 18), _inPot, ring + Vector3.up * 0.26f, Quaternion.identity, 0.85f);

            // Ember nest: a handful of small glowing mushrooms, the room's fire.
            var nest = new GameObject("NidoBrasa").transform;
            nest.SetParent(house);
            nest.position = ring;
            var random = new System.Random(5);
            for (var i = 0; i < 7; i++)
            {
                var angle = (float)random.NextDouble() * Mathf.PI * 2f;
                var p = nest.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (0.05f + (float)random.NextDouble() * 0.12f);
                var height = 0.08f + (float)random.NextDouble() * 0.09f;
                var shroom = S.Spawn(nest, "SetaBrasa", S._mushroomStem, S._capStem, p, Quaternion.Euler(((float)random.NextDouble() - 0.5f) * 20f, (float)random.NextDouble() * 360f, 0f), height / 2.9f);
                S.Spawn(shroom.transform, "Sombrero", S._mushroomCap, _burrowEmber, new Vector3(0f, 2.02f, 0f), Quaternion.Euler(6f, 0f, 0f), 1.15f, local: true);
            }

            S.Particles(nest, "Chispas", new Vector3(0f, 0.25f, 0f), "#FFB84D", "#FFE9A0", new Vector2(0.02f, 0.05f), new Vector2(0.2f, 0.6f),
                new Vector2(0.8f, 1.6f), -0.15f, 6f, ParticleSystemShapeType.Circle, 0.2f, 0f, Vector3.one, 0.4f, 30, additive: true, glow: 2.5f);
        }

        private static void Hammocks(Transform house)
        {
            for (var k = 0; k < 3; k++)
            {
                // Pasada 7: hammocks keep their gnome size (the pegs are 7 degrees apart on the bigger wall).
                var angle = BurrowLayout.HammockAngle + (k - 1) * 20f;
                // Pegs driven into the wall face (rock or clay), 2 cm proud of it.
                var a = BurrowLayout.At(BurrowLayout.WallSurface(angle - 7f, 0.95f) - 0.02f, angle - 7f, 0.95f);
                var b = BurrowLayout.At(BurrowLayout.WallSurface(angle + 7f, 0.95f) - 0.02f, angle + 7f, 0.95f);
                // A leaf slung between two wall pegs: a sagging strip, two-sided, with its midrib.
                var builder = new MeshBuilder();
                const int along = 12;
                var across = (b - a).normalized;
                var outward = Vector3.Cross(Vector3.up, across).normalized;
                for (var i = 0; i <= along; i++)
                {
                    var t = i / (float)along;
                    var sag = Mathf.Sin(t * Mathf.PI);
                    var mid = Vector3.Lerp(a, b, t) - Vector3.up * sag * 0.38f - outward * sag * 0.32f;
                    var width = 0.12f + sag * 0.22f;
                    builder.Add(mid - outward * width + Vector3.up * sag * 0.08f - BurrowLayout.Centre, new Vector2(-1f, t), Color.white);
                    builder.Add(mid + outward * width + Vector3.up * sag * 0.08f - BurrowLayout.Centre, new Vector2(1f, t), Color.white);
                }

                for (var i = 0; i < along; i++)
                    builder.Quad(i * 2, i * 2 + 1, i * 2 + 3, i * 2 + 2);
                S.Spawn(house, "Hamaca", PlantMeshFactory.Save(builder.ToMesh($"Madriguera_Hamaca{k}")), _burrowLeaf, BurrowLayout.Centre, Quaternion.identity, 1f);
                foreach (var peg in new[] { a, b })
                    Ball(house, "Clavija", peg, 0.05f, _inRoot);
                // A cushion in the hollow of each hammock.
                var hollow = Vector3.Lerp(a, b, 0.5f) - Vector3.up * 0.3f - outward * 0.32f;
                var cushion = S.Spawn(house, "Cojin", _burrowPebble, new[] { _inBookCoral, _inBookLilac, _inBookGreen }[k], hollow, Quaternion.LookRotation(across), 1f);
                cushion.transform.localScale = new Vector3(0.3f, 0.16f, 0.22f);
                if (PropsV2)
                    HammockDressing(house, a, b, outward, k);
            }
        }

        // ---------------- lights: only mushrooms ----------------

        private static void BurrowLights(Transform house)
        {
            var lights = new GameObject("LucesSetas").transform;
            lights.SetParent(house);
            var c = BurrowLayout.Centre;

            // Ember nest: the warmest pool and halo.
            var nest = BurrowLayout.At(BurrowLayout.FireRadius, BurrowLayout.ChimneyAngle, 0f);
            FloorPool(lights, BurrowLayout.At(BurrowLayout.FireRadius - 0.75f, BurrowLayout.ChimneyAngle, 0.045f), 2.8f, _poolEmber);
            HaloAt(lights, nest + Vector3.up * 0.2f, 0.32f, _haloEmber);
            // The firelight climbs the chimney breast above the mantel.
            WallGlow(lights, BurrowLayout.ChimneyAngle, 1.5f, 1.5f, _poolAmber, BurrowLayout.InnerRadius - BurrowLayout.ChimneyDepth * 0.72f);

            // Candle mushrooms on the buttresses: a little honey cluster at shoulder height, its glow on the clay and the floor.
            foreach (var angle in CandleAngles)
            {
                var face = PierFront(angle, 1.45f);
                for (var k = 0; k < 3; k++)
                {
                    var root = BurrowLayout.At(face + 0.02f, angle + (k - 1) * 2.4f, 1.4f + (k == 1 ? 0.08f : 0f));
                    var tilt = Quaternion.Euler(0f, BurrowLayout.Outward(angle) + 180f, 0f) * Quaternion.Euler(35f + k * 8f, (k - 1) * 25f, 0f);
                    var shroom = S.Spawn(lights, "SetaCandil", S._mushroomStem, S._capStem, root, tilt, (0.12f + k * 0.03f) / 2.9f);
                    S.Spawn(shroom.transform, "Sombrero", S._mushroomCap, _burrowHoney, new Vector3(0f, 2.02f, 0f), Quaternion.Euler(-8f, 0f, 0f), 1.1f, local: true);
                }

                WallGlow(lights, angle, 1.5f, 1.1f, _poolAmber, face - 0.03f);
                FloorPool(lights, BurrowLayout.At(face - 0.6f, angle, 0.045f), 0.7f, _poolHoney);
            }

            // The alcove keeps one tiny mushroom: intimate, nearly dark.
            var nook = BurrowLayout.At(BurrowLayout.WallSurface(BurrowLayout.NookAngle, 1.7f) - 0.02f, BurrowLayout.NookAngle, 1.7f);
            var nookShroom = S.Spawn(lights, "SetaAlcoba", S._mushroomStem, S._capStem, nook,
                Quaternion.Euler(0f, BurrowLayout.Outward(BurrowLayout.HammockAngle) + 180f, 0f) * Quaternion.Euler(40f, 0f, 0f), 0.11f / 2.9f);
            S.Spawn(nookShroom.transform, "Sombrero", S._mushroomCap, _burrowHoney, new Vector3(0f, 2.02f, 0f), Quaternion.identity, 1.1f, local: true);
            FloorPool(lights, BurrowLayout.At((BurrowLayout.AlcoveInner + BurrowLayout.InnerRadius) / 2f, BurrowLayout.HammockAngle, BurrowLayout.AlcoveRise + 0.02f), 0.35f, _poolHoney);

            // Two cool notes: the dusk falls through the open hatch onto the pillar (the way out lights itself) and through the window.
            var shaft = new GameObject("HazTrampilla").transform;
            shaft.SetParent(lights);
            shaft.position = c + Vector3.up * ((BurrowLayout.HatchTop + BurrowLayout.PillarTop) / 2f);
            for (var k = 0; k < 4; k++)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Haz";
                Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.transform.SetParent(shaft, false);
                quad.transform.localRotation = Quaternion.Euler(0f, k * 45f, 0f);
                quad.transform.localScale = new Vector3(BurrowLayout.HatchRadius * 1.9f, BurrowLayout.HatchTop - BurrowLayout.PillarTop, 1f);
                var renderer = quad.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = _beamDusk;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Dust motes drifting down through the shaft: it reads as light, not as a solid column.
            S.Particles(shaft, "Motas", new Vector3(0f, (BurrowLayout.HatchTop - BurrowLayout.PillarTop) / 2f - 0.05f, 0f), "#C8C0FF", "#FFF2E0", new Vector2(0.008f, 0.02f),
                new Vector2(0.02f, 0.06f), new Vector2(3f, 5f), 0.01f, 5f, ParticleSystemShapeType.Circle, BurrowLayout.HatchRadius * 0.8f, 0f, Vector3.one, 0.2f, 24,
                additive: true, glow: 1.2f);
            FloorPool(lights, BurrowLayout.At(1.8f * BurrowLayout.Plan, BurrowLayout.WindowAngle - 4f, 0.05f), 0.75f, _poolDusk);

            // Three honey clusters growing down from the gills: small mushrooms on a knot, tilted every way, caps glowing.
            var random = new System.Random(23);
            foreach (var angle in HoneyClusterAngles)
            {
                // Over a root bay the amber (AlturasBurrowRoots.cs) lights the vault instead.
                if (BurrowRoots.InAmberBay(angle) && !BurrowRock.Enabled)
                    continue;
                var top = BurrowLayout.At(HoneyClusterRadius, angle, BurrowLayout.CapHeight(HoneyClusterRadius) - BurrowLayout.CapThickness);
                var cluster = new GameObject("RacimoMiel").transform;
                cluster.SetParent(lights);
                cluster.position = top;
                Ball(cluster, "Nudo", top + Vector3.down * 0.03f, 0.09f, _burrowAcorn);
                for (var i = 0; i < 6; i++)
                {
                    var length = 0.28f + (float)random.NextDouble() * 0.3f;
                    var tilt = Quaternion.Euler(180f + ((float)random.NextDouble() - 0.5f) * 70f, i * 60f + (float)random.NextDouble() * 30f, 0f);
                    var shroom = S.Spawn(cluster, "SetaMiel", S._mushroomStem, S._capStem, top, Quaternion.Euler(0f, i * 60f, 0f) * tilt, length / 2.9f);
                    S.Spawn(shroom.transform, "Sombrero", S._mushroomCap, _burrowHoney, new Vector3(0f, 2.02f, 0f), Quaternion.Euler(-6f, 0f, 0f), 1f, local: true);
                }

                HaloAt(lights, top - Vector3.up * 0.4f, 0.3f, _haloHoney);
                FloorPool(lights, new Vector3(top.x, 0.045f, top.z), 1.1f, _poolHoney);
            }

            // Amber brackets lighting each practice station from the wall (they guide without a sign).
            // Pools lie on the floor in front of each station (a pool wider than a stump top would hang in the air).
            foreach (var (angle, height) in StationBrackets)
            {
                // A tier of three shelf fungi, smaller going up, so they read as a growth and not as one thin blade.
                for (var k = 0; k < 3; k++)
                    Bracket(lights, BurrowLayout.At(BurrowLayout.WallSurface(angle + (k - 1) * 4f, height + k * 0.14f) - 0.02f, angle + (k - 1) * 4f, height + k * 0.14f), angle + 180f, 0.46f - k * 0.1f, _burrowAmber);
                FloorPool(lights, BurrowLayout.At(1.75f * BurrowLayout.Plan, angle, 0.045f), 0.85f, _poolAmber);
                WallGlow(lights, angle, height + 0.1f, 1.2f, _poolAmber);
            }

            // The way up: a honey pool on the pillar's flat top, narrower than the top itself.
            if (!BurrowLayout.DoorExit)
                FloorPool(lights, c + Vector3.up * (BurrowLayout.PillarTop + 0.02f), BurrowLayout.PillarCapRadius - 0.15f, _poolHoney);

            // Cool accent: little bell mushrooms sprouting from the wall, stems curling up, rims glowing cyan.
            foreach (var angle in new[] { BurrowLayout.BellShroomAngle })
            {
                for (var k = 0; k < 3; k++)
                {
                    var a = angle + (k - 1) * 5f;
                    var rootY = 1.75f + BurrowLayout.BellShroomLift + k * 0.12f - (k == 1 ? 0.1f : 0f);
                    var root = BurrowLayout.At(BurrowLayout.WallSurface(a, rootY) - 0.01f, a, rootY);
                    var inward = Quaternion.Euler(0f, BurrowLayout.Outward(a) + 180f, 0f);
                    var reach = 0.14f + k * 0.04f;
                    var spine = new[] { Vector3.zero, new Vector3(0f, 0.03f, reach * 0.6f), new Vector3(0f, 0.1f, reach), new Vector3(0f, 0.18f, reach * 1.05f) };
                    var stem = S.Spawn(lights, "CampanillaPie", PlantMeshFactory.Tube($"Madriguera_CampanillaPie{k}", spine, new[] { 0.03f, 0.024f, 0.02f, 0.018f }, 8),
                        S._lanternStem, root, inward, 1f);
                    S.Spawn(stem.transform, "CampanillaSombrero", S._lanternCapMesh, S._lanternCap, spine[^1] - Vector3.up * 0.02f, Quaternion.Euler(0f, k * 40f, 0f), 0.42f + k * 0.08f, local: true);
                }

                FloorPool(lights, BurrowLayout.At(2.6f * BurrowLayout.Plan, angle, 0.05f), 0.6f, _poolCyanSmall);
            }

            foreach (var renderer in lights.GetComponentsInChildren<MeshRenderer>(true))
                renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void FloorPool(Transform parent, Vector3 at, float radius, Material material)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "CharcoLuz";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent);
            quad.transform.SetPositionAndRotation(at, Quaternion.Euler(90f, 0f, 0f));
            quad.transform.localScale = Vector3.one * radius * 2f;
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static void HaloAt(Transform parent, Vector3 centre, float radius, Material material)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Halo";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent);
            quad.transform.SetPositionAndRotation(centre, Quaternion.identity);
            quad.transform.localScale = Vector3.one * radius;
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 2f);
        }

        // ---------------- outside: a mushroom someone lives in ----------------

        private static void BurrowOutside(Transform house)
        {
            // Front door (decorative, barred inside), stepping stones and the acorn mailbox.
            var doorFoot = BurrowLayout.At(BurrowLayout.OuterRadius + 0.06f, BurrowLayout.DoorAngle, 0.45f);
            // Door layout: the big door (AlturasBurrowDoor) is seen from both sides; no small decorative door.
            if (!BurrowLayout.DoorExit)
            {
                var door = Slice(house, "Puerta", 0.42f);
                door.SetPositionAndRotation(doorFoot, Quaternion.Euler(90f, BurrowLayout.Outward(BurrowLayout.DoorAngle), 0f));
            }
            for (var i = 0; i < 3; i++)
            {
                var p = BurrowLayout.At(BurrowLayout.OuterRadius + 0.45f + i * 0.42f, BurrowLayout.DoorAngle + (i % 2 == 0 ? 3f : -4f), -0.06f);
                S.Spawn(house, "Escalon", _burrowPebble, _burrowStone, p, Quaternion.Euler(0f, i * 50f, 0f), 0.36f - i * 0.03f).transform.localScale =
                    new Vector3(0.38f, 0.16f, 0.32f);
            }

            var post = BurrowLayout.At(BurrowLayout.OuterRadius + 0.55f, BurrowLayout.DoorAngle - 13f, 0f);
            S.Spawn(house, "PosteBuzon", PlantMeshFactory.Tube("Madriguera_Poste", new[] { Vector3.zero, new Vector3(0.02f, 0.3f, 0f), new Vector3(0f, 0.55f, 0.02f) },
                new[] { 0.035f, 0.03f, 0.028f }, 8), _burrowRoot, post, Quaternion.identity, 1f);
            Acorn(house, post + Vector3.up * 0.53f, 0.3f).name = "BuzonBellota";

            // Round windows with root frames (one is the inside's lookout over the stool).
            Window(house, BurrowLayout.LookoutAngle, BurrowLayout.LookoutHeight, BurrowLayout.LookoutRadius);

            // Skylights: a few cap spots that glow honey from inside.
            foreach (var (r0, angle) in new[] { (1.8f, 10f), (2.5f, 60f), (2.2f, -60f), (3.0f, 25f), (1.4f, 150f), (3.4f, -25f), (3.1f, 110f) })
            {
                var radius = r0 * BurrowLayout.Plan;
                var p = BurrowLayout.At(radius, angle, BurrowLayout.CapHeight(radius) + 0.01f);
                var normal = (Quaternion.Euler(0f, BurrowLayout.Outward(angle), 0f) * new Vector3(0f, 1f, Mathf.Clamp((BurrowLayout.CapHeight(radius - 0.1f) - BurrowLayout.CapHeight(radius + 0.1f)) / 0.2f, 0f, 2f))).normalized;
                var spot = Ball(house, "Tragaluz", p, 0.22f, _burrowSkylight);
                spot.rotation = Quaternion.FromToRotation(Vector3.up, normal);
                spot.localScale = new Vector3(0.46f, 0.07f, 0.46f);
            }

            // Little chimney mushroom on the cap above the hearth, puffing a lazy smoke.
            var chimneyRadius = 2.75f * BurrowLayout.Plan;
            var chimneyFoot = BurrowLayout.At(chimneyRadius, BurrowLayout.HearthAngle, BurrowLayout.CapHeight(chimneyRadius) - 0.05f);
            var chimney = S.Spawn(house, "SetaChimenea", S._mushroomStem, S._capStem, chimneyFoot, Quaternion.Euler(0f, 0f, 8f), 0.8f / 2.9f);
            S.Spawn(chimney.transform, "Tapa", S._mushroomCap, S._capPink, new Vector3(0f, 2.02f, 0f), Quaternion.Euler(4f, 0f, 0f), 0.9f, local: true);
            S.Particles(chimney.transform, "Humo", new Vector3(0f, 2.6f, 0f), "#EFE7FF", "#D9CCF2", new Vector2(0.12f, 0.3f), new Vector2(0.15f, 0.35f),
                new Vector2(2.5f, 4f), -0.02f, 2.5f, ParticleSystemShapeType.Circle, 0.05f, 0f, Vector3.one, 0.3f, 20);

            // Moss and baby mushrooms at the foot: the house grew here.
            var random = new System.Random(17);
            var moss = PlantMeshFactory.Rosette("Madriguera_Musgo", 3, 9, 0.22f, 0.09f, 0.3f, 20f, -10f, 6);
            for (var i = 0; i < 24; i++)
            {
                var angle = (float)random.NextDouble() * 360f;
                if (Mathf.Abs(Mathf.DeltaAngle(angle, BurrowLayout.DoorAngle)) < 12f)
                    continue;
                var p = BurrowLayout.At(BurrowLayout.OuterRadius + 0.08f + (float)random.NextDouble() * 0.18f, angle, 0f);
                S.Spawn(house, "Musgo", moss, _burrowMoss, p, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), 0.8f + (float)random.NextDouble() * 0.7f)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            foreach (var (angle, height) in new[] { (-48f, 0.55f), (-41f, 0.35f), (95f, 0.45f) })
                S.Mushroom(house, BurrowLayout.At(BurrowLayout.OuterRadius + 0.35f, angle, 0f), height);

            // The house casts its big shadow on the clearing (the room keeps the dusk inside); small things do not cast.
            foreach (var renderer in house.GetComponentsInChildren<MeshRenderer>(true))
                if (renderer.bounds.size.y < 0.8f && renderer.name != "Tapa")
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------- a lived-in home (gnome scale, off the routes and the measured stations) ----------------

        private static Mesh Board() => PlantMeshFactory.Lathe("Madriguera_Tabla", new[]
        {
            new Vector2(0f, -0.06f), new Vector2(0.95f, -0.06f), new Vector2(1f, 0f), new Vector2(0.95f, 0.06f), new Vector2(0f, 0.06f),
        }, 18);

        private static Mesh SpareHat() => PlantMeshFactory.Lathe("Madriguera_GorroRepuesto", new[]
        {
            new Vector2(0f, 0f), new Vector2(0.17f, 0f), new Vector2(0.15f, 0.06f), new Vector2(0.09f, 0.2f), new Vector2(0.035f, 0.33f), new Vector2(0f, 0.37f),
        }, 14);

        private static void BurrowHome(Transform house)
        {
            // Low table with acorn cups, under the bell; the ancestor's portrait above it.
            var table = BurrowLayout.At(BurrowLayout.TableRadius, BurrowLayout.TableAngle, 0f);
            var cup = PlantMeshFactory.Lathe("Madriguera_Taza", new[]
            {
                new Vector2(0.42f, 1f), new Vector2(0.5f, 0.8f), new Vector2(0.46f, 0.35f), new Vector2(0.28f, 0.06f), new Vector2(0f, 0f),
            }, 14);
            if (PropsV2)
                TableV2(house, table, cup);
            else
            {
                S.Spawn(house, "MesaPie", BurrowLayout.StumpMesh(0.14f, BurrowLayout.TableTop - 0.04f), _inRoot, table, Quaternion.identity, 1f);
                var top = S.Spawn(house, "MesaTablero", Board(), _inWood, table + Vector3.up * (BurrowLayout.TableTop - 0.018f), Quaternion.identity, 1f);
                top.transform.localScale = new Vector3(0.34f, 0.3f, 0.34f);
                for (var i = 0; i < 3; i++)
                {
                    var a = i * 2.1f + 0.4f;
                    S.Spawn(house, "TazaBellota", cup, _inCup, table + new Vector3(Mathf.Cos(a) * 0.17f, BurrowLayout.TableTop, Mathf.Sin(a) * 0.17f), Quaternion.identity, 0.07f);
                }
            }

            Portrait(house, BurrowLayout.TableAngle, BurrowLayout.PortraitHeight);
            // Floor cushions around the low table: the hearth corner.
            foreach (var (angle, radius, material) in new[] { (BurrowLayout.TableAngle - 7f, BurrowLayout.TableRadius + 0.3f, _inBookCoral), (BurrowLayout.TableAngle + 7f, BurrowLayout.TableRadius + 0.36f, _inBookLilac) })
            {
                var cushion = S.Spawn(house, "CojinSuelo", _burrowPebble, material, BurrowLayout.At(radius, angle, 0f), Quaternion.Euler(0f, angle * 3f, 0f), 1f);
                cushion.transform.localScale = new Vector3(0.36f, 0.22f, 0.32f);
            }

            // Carved shelf on the wall by the barred door: spore jars below, leaf books above.
            var jar = PlantMeshFactory.Lathe("Madriguera_Frasco", new[]
            {
                new Vector2(0f, 0f), new Vector2(0.5f, 0.04f), new Vector2(0.55f, 0.5f), new Vector2(0.34f, 0.74f), new Vector2(0.38f, 0.86f), new Vector2(0f, 0.9f),
            }, 14);
            // Shelves: two by the barred door, two over the hammocks (the hammock corner).
            var shelfSeed = 0;
            foreach (var (shelfAngle, height, books) in BurrowLayout.WallShelves)
            {
                if (PropsV2)
                {
                    ShelfV2(house, shelfAngle, height, books, shelfSeed++);
                    continue;
                }

                // Half sunk into the wall face (rock or clay), like a board slid into a groove.
                var face = BurrowLayout.WallSurface(shelfAngle, height);
                var board = S.Spawn(house, "Estante", Board(), _inWood, BurrowLayout.At(face, shelfAngle, height), Quaternion.Euler(0f, BurrowLayout.Outward(shelfAngle), 0f), 1f);
                board.transform.localScale = new Vector3(0.42f, 0.3f, 0.24f);
                for (var k = 0; k < 4; k++)
                {
                    var spot = BurrowLayout.At(face - 0.12f, shelfAngle + (k - 1.5f) * 4.2f / BurrowLayout.Plan, height + 0.018f);
                    if (books)
                    {
                        var book = S.Spawn(house, "LibroHoja", _burrowPebble, new[] { _inBookGreen, _inBookCoral, _inBookLilac, _inBookGreen }[k], spot,
                            Quaternion.Euler(0f, BurrowLayout.Outward(shelfAngle) + 90f, (k - 1.5f) * 6f), 1f);
                        book.transform.localScale = new Vector3(0.045f, 0.34f - (k % 2) * 0.05f, 0.24f);
                    }
                    else if (k != 2)
                    {
                        S.Spawn(house, "FrascoEsporas", jar, _inJar, spot, Quaternion.identity, 0.12f + (k % 2) * 0.03f);
                    }
                }
            }

            // Two hooks and two spare hats on the face of the buttress by the door (the hall's coat rack).
            var rack = BurrowLayout.At(PierFront(322f, 0.85f) + 0.02f, 322f, 0f);
            var rackYaw = Quaternion.Euler(0f, BurrowLayout.Outward(322f) + 180f, 0f);
            var hook = PlantMeshFactory.Tube("Madriguera_Gancho", new[] { Vector3.zero, new Vector3(0.09f, 0.05f, 0f), new Vector3(0.16f, 0.12f, 0f) }, new[] { 0.018f, 0.014f, 0.01f }, 6);
            foreach (var side in new[] { -1f, 1f })
            {
                var height = 0.8f + side * 0.06f;
                S.Spawn(house, "Gancho", hook, _inRoot, rack + Vector3.up * height, rackYaw * Quaternion.Euler(0f, side > 0f ? 0f : 180f, 0f), 1f);
                var tip = rack + Vector3.up * (height + 0.12f) + rackYaw * new Vector3(side * 0.16f, 0f, 0f);
                S.Spawn(house, "GorroRepuesto", SpareHat(), _inHat, tip - Vector3.up * 0.2f, rackYaw * Quaternion.Euler(0f, 0f, side * -16f), 1f);
            }

            // Twig firewood by the hearth.
            var twig = PlantMeshFactory.Tube("Madriguera_Ramita", new[] { new Vector3(0f, 0f, -0.2f), new Vector3(0f, 0.01f, 0f), new Vector3(0f, 0f, 0.2f) },
                new[] { 0.03f, 0.032f, 0.026f }, 7);
            for (var i = 0; i < 6; i++)
            {
                var at = BurrowLayout.At(BurrowLayout.FirewoodRadius, BurrowLayout.FirewoodAngle - 2f + (i % 3) * 2f, 0.035f + (i / 3) * 0.06f);
                S.Spawn(house, "Ramita", twig, _inRoot, at, Quaternion.Euler(0f, BurrowLayout.Outward(200f) + 90f + i * 9f, 0f), 1f);
            }

            // Hooks with bundles of drying twigs, and a little niche with a spore jar, so no stretch of wall is bare.
            foreach (var (angle, height) in BurrowLayout.TwigHooks)
            {
                var inward = Quaternion.Euler(0f, BurrowLayout.Outward(angle) + 180f, 0f);
                var peg = BurrowLayout.At(BurrowLayout.WallSurface(angle, height) - 0.02f, angle, height);
                Ball(house, "Gancho", peg, 0.035f, _inRoot);
                for (var k = 0; k < 4; k++)
                    S.Spawn(house, "Hatillo", twig, _inRoot, peg + inward * new Vector3((k - 1.5f) * 0.025f, -0.2f, 0.05f), inward * Quaternion.Euler(90f + (k - 1.5f) * 8f, 0f, 0f), 0.6f);
            }

            // The niche and its jar on the wall face (rock or clay).
            var nicheFace = BurrowLayout.WallSurface(BurrowLayout.NicheAngle, BurrowLayout.NicheHeight);
            var nicheAt = BurrowLayout.At(nicheFace - 0.015f, BurrowLayout.NicheAngle, BurrowLayout.NicheHeight);
            var nicheRot = Quaternion.Euler(90f, BurrowLayout.Outward(BurrowLayout.NicheAngle) + 180f, 0f);
            S.Spawn(house, "Nicho", _burrowDisc, _inNiche, nicheAt, nicheRot, 0.17f);
            S.Spawn(house, "NichoMarco", PlantMeshFactory.Lathe("Madriguera_NichoMarco", new[] { new Vector2(1.18f, 0f), new Vector2(1f, 0.08f) }, 24), _inWood, nicheAt, nicheRot, 0.17f);
            S.Spawn(house, "FrascoEsporas", jar, _inJar, BurrowLayout.At(nicheFace - 0.1f, BurrowLayout.NicheAngle, BurrowLayout.NicheHeight - 0.12f), Quaternion.identity, 0.16f);

            // Leaf curtains drawn at the sides of the inside window.
            foreach (var side in new[] { -1f, 1f })
                LeafCurtain(house, BurrowLayout.WindowAngle + side * 10f, side);


            // Moss tufts along the foot of the wall, away from the stations.
            var random = new System.Random(41);
            var moss = PlantMeshFactory.Rosette("Madriguera_Musgo", 3, 9, 0.22f, 0.09f, 0.3f, 20f, -10f, 6);
            foreach (var angle in new[] { -5f, 32f, 85f, 210f, 229f, 333f, 345f })
            {
                var yaw = (float)random.NextDouble() * 360f;
                var size = 0.7f + (float)random.NextDouble() * 0.5f;
                // The rock bay grows its own moss and ferns at the foot.
                if (BurrowLayout.InRockBay(angle))
                    continue;
                S.Spawn(house, "MusgoDentro", moss, _burrowMoss, BurrowLayout.At(BurrowLayout.InnerRadius - 0.08f, angle, 0f),
                    Quaternion.Euler(0f, yaw, 0f), size).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void Portrait(Transform house, float angle, float height)
        {
            // An oval painted portrait of a bearded ancestor: hat, beard, round glasses and a ball nose (no painted eyes).
            var frame = new GameObject("RetratoAntepasado").transform;
            frame.SetParent(house);
            frame.SetPositionAndRotation(BurrowLayout.At(BurrowLayout.WallSurface(angle, height) - 0.03f, angle, height), Quaternion.Euler(0f, BurrowLayout.Outward(angle) + 180f, 0f));
            var canvas = S.Spawn(frame, "Lienzo", _burrowDisc, _inPortrait, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), 1f, local: true);
            canvas.transform.localScale = new Vector3(0.17f, 1f, 0.22f);
            var ring = new List<Vector3>();
            for (var i = 0; i <= 24; i++)
            {
                var a = i / 24f * Mathf.PI * 2f;
                ring.Add(new Vector3(Mathf.Cos(a) * 0.18f, Mathf.Sin(a) * 0.23f, 0.01f));
            }

            S.Spawn(frame, "Marco", PlantMeshFactory.Tube("Madriguera_RetratoMarco", ring, S.Taper(ring.Count, 0.025f, 0.025f), 8), _inWood, Vector3.zero, Quaternion.identity, 1f, local: true);
            var hat = S.Spawn(frame, "Gorro", SpareHat(), _inHat, new Vector3(0f, 0.02f, 0.012f), Quaternion.identity, 1f, local: true);
            hat.transform.localScale = new Vector3(0.62f, 0.52f, 0.08f);
            var beard = S.Spawn(frame, "Barba", _burrowPebble, _inBeard, new Vector3(0f, -0.16f, 0.012f), Quaternion.identity, 1f, local: true);
            beard.transform.localScale = new Vector3(0.24f, 0.2f, 0.06f);
            var lens = new List<Vector3>();
            for (var i = 0; i <= 14; i++)
            {
                var a = i / 14f * Mathf.PI * 2f;
                lens.Add(new Vector3(Mathf.Cos(a) * 0.024f, Mathf.Sin(a) * 0.024f, 0f));
            }

            var glasses = PlantMeshFactory.Tube("Madriguera_RetratoGafas", lens, S.Taper(lens.Count, 0.006f, 0.006f), 5);
            foreach (var x in new[] { -0.035f, 0.035f })
                S.Spawn(frame, "Gafas", glasses, _inDark, new Vector3(x, 0.005f, 0.025f), Quaternion.identity, 1f, local: true);
            Ball(frame, "Nariz", frame.TransformPoint(new Vector3(0f, -0.035f, 0.03f)), 0.022f, _inNose);
        }

        private static void LeafCurtain(Transform house, float angle, float side)
        {
            // A long leaf hanging from above the window, gathered toward the bottom: a two-sided strip with its midrib.
            var builder = new MeshBuilder();
            const int along = 10;
            var inward = Quaternion.Euler(0f, BurrowLayout.Outward(angle) + 180f, 0f);
            var top = BurrowLayout.At(BurrowLayout.WallSurface(angle, BurrowLayout.WindowHeight + 0.34f) - 0.05f, angle, BurrowLayout.WindowHeight + 0.34f);
            var tangent = inward * Vector3.right;
            for (var i = 0; i <= along; i++)
            {
                var t = i / (float)along;
                var width = Mathf.Lerp(0.13f, 0.05f, t);
                var centre = top + Vector3.down * 0.62f * t + inward * Vector3.forward * (0.04f + Mathf.Sin(t * Mathf.PI) * 0.05f) + tangent * side * 0.06f * t;
                builder.Add(centre - tangent * width - BurrowLayout.Centre, new Vector2(-1f, t), Color.white);
                builder.Add(centre + tangent * width - BurrowLayout.Centre, new Vector2(1f, t), Color.white);
            }

            for (var i = 0; i < along; i++)
                builder.Quad(i * 2, i * 2 + 1, i * 2 + 3, i * 2 + 2);
            S.Spawn(house, "CortinaHoja", PlantMeshFactory.Save(builder.ToMesh(side > 0f ? "Madriguera_CortinaD" : "Madriguera_CortinaI")), _burrowLeaf,
                BurrowLayout.Centre, Quaternion.identity, 1f);
        }

        // ---------------- structure: inner ceiling, wall ribs and roots, the pillar ----------------

        // The inner ceiling sits just under the cap's underside (the collider), so nothing hanging from it floats.
        private static float CeilingHeight(float radius) => BurrowLayout.CapHeight(radius) - BurrowLayout.CapThickness - 0.03f;

        private static void WallStructure(Transform house)
        {
            var c = BurrowLayout.Centre;
            // Clay buttresses leaning on the wall (hobbit pass): they break the round room into bays and carry the root beams.
            foreach (var (angle, depth, half) in BurrowLayout.Piers)
                BakeLight(S.Spawn(house, "Contrafuerte", BurrowLayout.WallMassMesh($"Madriguera_Contrafuerte{Mathf.RoundToInt(angle)}", angle,
                    BurrowLayout.PierRows(depth, half, BurrowLayout.PierTop), across: 40), _inClayMass, c, Quaternion.identity, 1f), ClayFibres);
            // A corbel carries the beam at 352 (the door and the shelves beside it leave no room for a buttress).
            const float plan = BurrowLayout.Plan;
            var top = BurrowLayout.PierTop;
            BakeLight(S.Spawn(house, "Mensula", BurrowLayout.WallMassMesh("Madriguera_Mensula", 352f, new[]
            {
                new Vector3(top - 0.45f, 0.07f * plan, 0.02f * plan), new Vector3(top - 0.23f, 0.15f * plan, 0.13f * plan), new Vector3(top, 0.17f * plan, 0.2f * plan),
            }, across: 24), _inClayMass, c, Quaternion.identity, 1f), ClayFibres);

            // Root beams: from the top of their support up the vault to the crown ring around the hatch, hanging a little lower
            // near the wall so the eaves feel low and the middle high.
            const float crown = 1.4f;
            var eaves = BurrowLayout.InnerRadius - 0.1f * plan;
            foreach (var angle in BurrowLayout.BeamAngles)
            {
                var pier = System.Array.FindIndex(BurrowLayout.Piers, p => Mathf.Approximately(p.angle, angle));
                var foot = pier >= 0 ? BurrowLayout.InnerRadius - BurrowLayout.Piers[pier].depth * 0.5f : eaves;
                var footY = pier >= 0 ? BurrowLayout.PierTop - 0.12f : angle > 300f ? BurrowLayout.PierTop - 0.1f : CeilingHeight(eaves) - 0.3f;
                var radii = new[] { foot, foot - 0.06f, 2.45f * plan, 1.95f * plan, 1.5f * plan, crown + 0.03f };
                var spine = new List<Vector3>();
                var thickness = new List<float>();
                for (var i = 0; i < radii.Length; i++)
                {
                    var r = radii[i];
                    var y = i == 0 ? footY : CeilingHeight(r) - (0.08f + 0.12f * Mathf.Clamp01((r - crown) / (1.6f * plan))) - (i == 1 ? 0.06f : 0f);
                    var p = BurrowLayout.At(r, angle + Mathf.Sin(i * 1.7f + angle) * 0.6f, y) - c;
                    spine.Add(new Vector3(p.x, y, p.z));
                    thickness.Add(Mathf.Lerp(0.15f, 0.085f, i / (float)(radii.Length - 1)) * (1f + 0.08f * Mathf.Sin(i * 2.3f + angle)));
                }

                var (fine, fineRadii) = Resample(spine, thickness, 40);
                var length = 0f;
                for (var i = 1; i < fine.Count; i++)
                    length += Vector3.Distance(fine[i - 1], fine[i]);
                BakeLight(S.Spawn(house, "Viga", PlantMeshFactory.Tube($"Madriguera_Viga{Mathf.RoundToInt(angle)}", fine, fineRadii, 12), _inBeam, c, Quaternion.identity, 1f),
                    RootGrain(12, length));
            }

            var ring = new List<Vector3>();
            for (var i = 0; i <= 48; i++)
            {
                var a = i / 48f * Mathf.PI * 2f;
                ring.Add(new Vector3(Mathf.Cos(a) * crown, CeilingHeight(crown) - 0.07f, Mathf.Sin(a) * crown));
            }

            BakeLight(S.Spawn(house, "Corona", PlantMeshFactory.Tube("Madriguera_Corona", ring, S.Taper(ring.Count, 0.09f, 0.09f), 10), _inBeam, c, Quaternion.identity, 1f),
                RootGrain(10, Mathf.PI * 2f * crown));
            BakeLight(S.Spawn(house, "Laminas", CeilingGills(crown), _inGill, c, Quaternion.identity, 1f));

            // Built-in clay bench behind the low table (wood plank on top) and the raised plank floor of the hammock alcove.
            BakeLight(S.Spawn(house, "Banco", ArcBlock("Madriguera_Banco", BurrowLayout.BenchFrom, BurrowLayout.BenchTo, BurrowLayout.BenchInner + 0.03f, 0f,
                BurrowLayout.BenchTop - 0.05f, 0.03f), _inClayMass, c, Quaternion.identity, 1f));
            BakeLight(S.Spawn(house, "BancoTabla", ArcBlock("Madriguera_BancoTabla", BurrowLayout.BenchFrom - 1f, BurrowLayout.BenchTo + 1f, BurrowLayout.BenchInner - 0.02f,
                BurrowLayout.BenchTop - 0.05f, BurrowLayout.BenchTop, 0f, 96, 8), _inBoards, c, Quaternion.identity, 1f), BenchPlanks);
            BakeLight(S.Spawn(house, "TarimaAlcoba", ArcBlock("Madriguera_Tarima", BurrowLayout.AlcoveFrom, BurrowLayout.AlcoveTo, BurrowLayout.AlcoveInner, 0f,
                BurrowLayout.AlcoveRise, 0.02f, 160, 6), _inBoards, c, Quaternion.identity, 1f), FloorBoards);
            var lip = new List<Vector3>();
            for (var i = 0; i <= 36; i++)
            {
                var p = BurrowLayout.At(BurrowLayout.AlcoveInner - 0.01f, Mathf.Lerp(BurrowLayout.AlcoveFrom, BurrowLayout.AlcoveTo, i / 36f), 0f) - c;
                lip.Add(new Vector3(p.x, BurrowLayout.AlcoveRise - 0.045f, p.z));
            }

            BakeLight(S.Spawn(house, "TarimaBorde", PlantMeshFactory.Tube("Madriguera_TarimaBorde", lip, S.Taper(lip.Count, 0.045f, 0.045f), 8), _inBeam, c, Quaternion.identity, 1f));

            // A few knobbly roots still climb the bare wall between the bays.
            foreach (var angle in new[] { 10f, 50f, 285f, 305f })
            {
                if (BurrowLayout.InRockBay(angle))
                    continue;
                var spine = new List<Vector3>();
                var radii = new List<float>();
                for (var i = 0; i <= 6; i++)
                {
                    var t = i / 6f;
                    var p = BurrowLayout.At(BurrowLayout.InnerRadius - 0.05f * plan - (1f - t) * 0.06f * plan, angle + Mathf.Sin(t * 9f + angle) * 1.1f, t * 0.85f) - c;
                    spine.Add(new Vector3(p.x, t * 0.85f, p.z));
                    radii.Add(Mathf.Lerp(0.075f, 0.025f, t));
                }

                S.Spawn(house, "RaizPared", PlantMeshFactory.Tube($"Madriguera_RaizPared{Mathf.RoundToInt(angle)}", spine, radii, 8), _inRoot, c, Quaternion.identity, 1f);
            }
        }

        /// <summary>The inner wall: the stalk's inner profile with soft clay lumps pushed into the room (0 at the floor and the ceiling).</summary>
        private static Mesh HobbitWall()
        {
            var b = new MeshBuilder();
            const int sides = 180;
            const int rows = 18;
            var top = BurrowLayout.WallTop;
            for (var j = 0; j <= rows; j++)
            {
                var t = j / (float)rows;
                var y = Mathf.Lerp(top, 0f, t);
                for (var i = 0; i <= sides; i++)
                {
                    var a = i / (float)sides * Mathf.PI * 2f;
                    var lump = (0.022f * (1f + Mathf.Sin(a * 5f + 1.3f) * Mathf.Sin(y * 2.3f + a * 3f)) + 0.008f * (1f + Mathf.Sin(a * 17f + y * 5f))) * BurrowLayout.Plan;
                    // Behind a sculpted bay the clay stays flat, so the rock's deepest cracks never show it.
                    var degrees = a * Mathf.Rad2Deg;
                    if (BurrowRock.Covers(degrees) || BurrowRock.Covers(degrees - 2.5f) || BurrowRock.Covers(degrees + 2.5f))
                        lump = 0f;
                    var r = BurrowLayout.WallRadius(y) - lump * Mathf.Sqrt(Mathf.Max(Mathf.Sin(t * Mathf.PI), 0f));
                    b.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), new Vector2(i / (float)sides, t), Color.white);
                }
            }

            const int ring = sides + 1;
            for (var j = 0; j < rows; j++)
            for (var i = 0; i < sides; i++)
                b.Quad(j * ring + i, (j + 1) * ring + i, (j + 1) * ring + i + 1, j * ring + i + 1);
            var mesh = PlantMeshFactory.Save(b.ToMesh("Madriguera_ParedHobbit"));
            WeldSeam(mesh, sides);
            return mesh;
        }

        /// <summary>
        /// The cap's gills peeking between the beams: thin two-sided blades hanging under the vault, long and short ones in turn,
        /// deepest halfway along. uv.y goes from the ceiling (0) to the free edge (1), which the material lights a little.
        /// </summary>
        private static Mesh CeilingGills(float crown)
        {
            var b = new MeshBuilder();
            var beams = new List<float>(BurrowLayout.BeamAngles);
            beams.Sort();
            const int steps = 10;
            for (var k = 0; k < beams.Count; k++)
            {
                var a0 = beams[k];
                var a1 = k + 1 < beams.Count ? beams[k + 1] : beams[0] + 360f;
                var count = Mathf.FloorToInt((a1 - a0) / 5f) - 1;
                for (var g = 1; g <= count; g++)
                {
                    var angle = Mathf.Lerp(a0, a1, g / (float)(count + 1));
                    // The root bays (AlturasBurrowRoots.cs) hang their own earth from the vault.
                    if (BurrowRoots.Covers(angle))
                        continue;
                    var from = g % 2 == 0 ? 1.9f * BurrowLayout.Plan : crown + 0.15f;
                    var start = b.Vertices.Count;
                    for (var s = 0; s <= steps; s++)
                    {
                        var t = s / (float)steps;
                        var r = Mathf.Lerp(from, BurrowLayout.InnerRadius - 0.15f * BurrowLayout.Plan, t);
                        var depth = (g % 2 == 0 ? 0.065f : 0.1f) * Mathf.Pow(Mathf.Max(Mathf.Sin(t * Mathf.PI), 0f), 0.6f);
                        var p = BurrowLayout.At(r, angle, 0f) - BurrowLayout.Centre;
                        var ceiling = CeilingHeight(r);
                        b.Add(new Vector3(p.x, ceiling + 0.02f, p.z), new Vector2(0f, 0f), Color.white);
                        b.Add(new Vector3(p.x, ceiling - depth, p.z), new Vector2(0f, 1f), Color.white);
                    }

                    for (var s = 0; s < steps; s++)
                        b.Quad(start + s * 2, start + s * 2 + 1, start + s * 2 + 3, start + s * 2 + 2);
                }
            }

            return PlantMeshFactory.Save(b.ToMesh("Madriguera_LaminasTecho"));
        }

        /// <summary>A curved block against the wall (bench, raised floor): rounded front face, flat top, closed ends; the back is in the wall.</summary>
        private static Mesh ArcBlock(string name, float from, float to, float inner, float y0, float y1, float bulge, int steps = 16, int rings = 1)
        {
            var b = new MeshBuilder();
            var c = BurrowLayout.Centre;
            Vector3 P(float r, float a, float y)
            {
                var p = BurrowLayout.At(r, a, y) - c;
                return new Vector3(p.x, y, p.z);
            }

            float Front(float t) => inner - bulge * Mathf.Sin(t * Mathf.PI);
            var wallTop = BurrowLayout.WallRadius(y1) + 0.005f;
            // Front face and top face, each with its own vertices so the edge stays crisp.
            var front = b.Vertices.Count;
            for (var i = 0; i <= steps; i++)
            {
                var t = i / (float)steps;
                var a = Mathf.Lerp(from, to, t);
                b.Add(P(Front(t), a, y0), new Vector2(0f, 0f), Color.white);
                b.Add(P(Front(t), a, y1), new Vector2(0f, 0.8f), Color.white);
            }

            for (var i = 0; i < steps; i++)
                b.Quad(front + i * 2, front + i * 2 + 1, front + i * 2 + 3, front + i * 2 + 2);
            var top = b.Vertices.Count;
            var row = rings + 1;
            for (var i = 0; i <= steps; i++)
            {
                var t = i / (float)steps;
                var a = Mathf.Lerp(from, to, t);
                for (var k = 0; k <= rings; k++)
                    b.Add(P(Mathf.Lerp(Front(t), wallTop, k / (float)rings), a, y1), new Vector2(0f, Mathf.Lerp(0.8f, 1f, k / (float)rings)), Color.white);
            }

            for (var i = 0; i < steps; i++)
            for (var k = 0; k < rings; k++)
                b.Quad(top + i * row + k, top + i * row + k + 1, top + (i + 1) * row + k + 1, top + (i + 1) * row + k);
            foreach (var (a, r) in new[] { (from, Front(0f)), (to, Front(1f)) })
            {
                var e = b.Vertices.Count;
                b.Add(P(r, a, y0), new Vector2(0f, 0f), Color.white);
                b.Add(P(r, a, y1), new Vector2(0f, 0.8f), Color.white);
                b.Add(P(BurrowLayout.WallRadius(y1) + 0.005f, a, y1), new Vector2(0f, 1f), Color.white);
                b.Add(P(BurrowLayout.WallRadius(y0) + 0.005f, a, y0), new Vector2(0f, 1f), Color.white);
                b.Quad(e, e + 1, e + 2, e + 3);
            }

            return PlantMeshFactory.Save(b.ToMesh(name));
        }

        // ---------------- baked mushroom light (vertex colour on the plant-shader surfaces) ----------------

        /// <summary>The baked light an EarthPlant surface is designed for: its colour reads as specified where the bake equals this.</summary>
        private const float AverageBakedLight = 0.75f;

        private static readonly float[] CandleAngles = { 128f, 240f, 322f };   // 22 went with its buttress (2026-12-02)
        private static readonly float[] HoneyClusterAngles = { 112f, 218f, 296f };
        private const float HoneyClusterRadius = 1.75f * BurrowLayout.Plan;
        /// <summary>Outer edge of the painted vault, just past the top of the wall so they meet without a gap.</summary>
        private const float CeilingEdge = BurrowLayout.InnerRadius - 0.015f;
        private static (float angle, float height)[] StationBrackets => BurrowLayout.StationTiers;

        /// <summary>
        /// The room's painted light sources (no real lights: the shaders read only the sun): the hearth is the key, buttress candle
        /// mushrooms and the station brackets are small warm islands, the window and the hatch two cool notes.
        /// </summary>
        private static (Vector3 at, float radius, Color tint)[] BakedLights()
        {
            // Pasada 7: positions follow the plan scale, reaches grow a third (the room is wider, the lights stay mushrooms).
            const float plan = BurrowLayout.Plan;
            const float reach = 1.33f;
            var lights = new List<(Vector3, float, Color)>
            {
                (BurrowLayout.At(BurrowLayout.FireRadius, BurrowLayout.ChimneyAngle, 0.3f), 3.4f * reach, new Color(1.1f, 0.72f, 0.4f)),
                (BurrowLayout.At(2.95f * plan, BurrowLayout.WindowAngle, BurrowLayout.WindowHeight), 1.2f * reach, new Color(0.1f, 0.1f, 0.22f)),
                (BurrowLayout.Centre + Vector3.up * 3.2f, 1.4f, new Color(0.08f, 0.08f, 0.2f)),
                (BurrowLayout.Centre + Vector3.up * 2.1f, 0.9f, new Color(0.2f, 0.14f, 0.05f)),
                (BurrowLayout.At(2.85f * plan, BurrowLayout.HammockAngle, 1.65f), 0.8f * reach, new Color(0.18f, 0.12f, 0.05f)),
            };
            foreach (var angle in CandleAngles)
                lights.Add((BurrowLayout.At(PierFront(angle, 1.45f) - 0.08f, angle, 1.45f), 1.6f * reach, new Color(0.5f, 0.36f, 0.18f)));
            foreach (var (angle, height) in StationBrackets)
                lights.Add((BurrowLayout.At(2.8f * plan, angle, height), 1.0f * reach, new Color(0.25f, 0.16f, 0.06f)));
            foreach (var angle in HoneyClusterAngles)
                lights.Add((BurrowLayout.At(HoneyClusterRadius, angle, 2.4f), 1.3f * reach, new Color(0.3f, 0.21f, 0.09f)));
            // Door layout: the amber skylight that seals the hatch lights the whole room softly from above, each painting's lit sill
            // warms its stretch of wall, and the hearth reaches a little further into the darker room.
            if (BurrowLayout.DoorExit)
            {
                lights.Add((BurrowLayout.Centre + Vector3.up * 2.95f, 3.4f * reach, new Color(0.42f, 0.27f, 0.1f)));
                foreach (var (_, angle, y, _, height, _) in BurrowLayout.Gallery)
                    lights.Add((BurrowLayout.At(BurrowLayout.InnerRadius - 0.35f, angle, y - height * 0.5f), 1.4f, new Color(0.55f, 0.36f, 0.12f)));
                lights.Add((BurrowLayout.At(BurrowLayout.FireRadius, BurrowLayout.ChimneyAngle, 0.3f), 4.6f * reach, new Color(0.35f, 0.2f, 0.08f)));
            }
            return lights.ToArray();
        }

        /// <summary>Front radius of the buttress at an angle and height (the wall where there is none).</summary>
        private static float PierFront(float angle, float y)
        {
            var radius = BurrowLayout.WallRadius(y);
            foreach (var (a, depth, half) in BurrowLayout.Piers)
                if (Mathf.Abs(Mathf.DeltaAngle(a, angle)) * Mathf.Deg2Rad * radius < half)
                    radius = Mathf.Min(radius, BurrowLayout.WallRadius(y) - depth);
            return radius;
        }

        /// <summary>
        /// Light the mushrooms paint at a point of the room (pasada 5: darker base so the unlit bays and the alcove sit in
        /// penumbra and the light sources read as warm islands). Multiplies a surface colour designed for AverageBakedLight.
        /// </summary>
        private static Color BakedLightAt(Vector3 world, (Vector3 at, float radius, Color tint)[] lights)
        {
            var c = BurrowLayout.Centre;
            var r = new Vector2(world.x - c.x, world.z - c.z).magnitude;
            // Door layout (Bryan 2026-12-01): a darker room, so the hearth, the mushrooms, the amber and the paintings light it.
            var light = BurrowLayout.DoorExit ? 0.2f : 0.36f;
            light *= 1f - 0.3f * Mathf.Clamp01((world.y - 2.2f) / 0.9f);
            light *= 1f - 0.25f * Mathf.Clamp01((0.35f - world.y) / 0.35f) * Mathf.Clamp01((r - 2.3f * BurrowLayout.Plan) / (0.6f * BurrowLayout.Plan));
            var colour = new Color(light, light * 0.97f, light * 0.92f);
            foreach (var (at, radius, tint) in lights)
            {
                var f = Mathf.Clamp01(1f - Vector3.Distance(world, at) / radius);
                colour += tint * (f * f);
            }

            return new Color(Mathf.Min(colour.r, 1.6f), Mathf.Min(colour.g, 1.5f), Mathf.Min(colour.b, 1.4f), 1f);
        }

        /// <summary>
        /// Paints the mushroom light into a surface's vertex colours (the plant shader multiplies its albedo by them), times an
        /// optional surface motif (uv, vertex index, world position) that returns a value factor around 1 (fibres, grain).
        /// </summary>
        private static void BakeLight(GameObject go, System.Func<Vector2, int, Vector3, float> motif = null)
        {
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            var lights = BakedLights();
            var vertices = mesh.vertices;
            var uvs = mesh.uv;
            var colours = new Color[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                var world = go.transform.TransformPoint(vertices[i]);
                var colour = BakedLightAt(world, lights);
                if (motif != null)
                    colour *= motif(i < uvs.Length ? uvs[i] : Vector2.zero, i, world);
                colour.a = 1f;
                colours[i] = colour;
            }

            mesh.colors = colours;
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
        }

        // ---------------- surface motifs (pasada 5): ink-and-paper marks, a value change of 10-15 % at most ----------------

        private static float Hash(float x, float y)
        {
            var h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        /// <summary>Soft vertical clay fibres on the buttresses and the chimney (world space, so every mass shares them).</summary>
        private static float ClayFibres(Vector2 uv, int index, Vector3 world)
        {
            var c = BurrowLayout.Centre;
            var angle = Mathf.Atan2(world.z - c.z, world.x - c.x);
            var lateral = angle * 3f;
            var wave = Mathf.Sin(lateral * 55f + 2.2f * Mathf.Sin(world.y * 4.5f + lateral * 7f));
            var streak = Mathf.Sin(lateral * 13f + 1.3f);
            return 1f + 0.16f * wave + 0.08f * streak;
        }

        /// <summary>Alcove floor: boards running out from the wall, an inked seam every 4.5 degrees, grain along each board.</summary>
        private static float FloorBoards(Vector2 uv, int index, Vector3 world)
        {
            var c = BurrowLayout.Centre;
            var angle = Mathf.Atan2(world.z - c.z, world.x - c.x) * Mathf.Rad2Deg;
            var r = new Vector2(world.x - c.x, world.z - c.z).magnitude;
            var board = Mathf.Repeat(angle / 4.5f, 1f);
            var seam = Mathf.Clamp01(1f - Mathf.Min(board, 1f - board) / 0.09f);
            var grain = Mathf.Sin(board * 26f + 2f * Mathf.Sin(r * 7f + Mathf.Floor(angle / 4.5f)));
            var tone = (Hash(Mathf.Floor(angle / 4.5f), 3f) - 0.5f) * 0.18f;
            return (1f + 0.12f * grain + tone) * (1f - 0.45f * seam);
        }

        /// <summary>Bench top: two long planks along the bench, an inked seam between them, grain along the planks.</summary>
        private static float BenchPlanks(Vector2 uv, int index, Vector3 world)
        {
            var c = BurrowLayout.Centre;
            var r = new Vector2(world.x - c.x, world.z - c.z).magnitude;
            var across = Mathf.InverseLerp(BurrowLayout.BenchInner - 0.02f, BurrowLayout.InnerRadius, r);
            var seam = Mathf.Clamp01(1f - Mathf.Abs(across - 0.5f) / 0.08f);
            var lateral = Mathf.Atan2(world.z - c.z, world.x - c.x) * r;
            var grain = Mathf.Sin(across * 40f + 2.5f * Mathf.Sin(lateral * 5f + (across > 0.5f ? 2f : 0f)));
            return (1f + 0.14f * grain + (across > 0.5f ? 0.06f : -0.04f)) * (1f - 0.45f * seam);
        }

        /// <summary>Wavy grain along a root beam (Tube: uv.y runs along the spine; the vertex index gives the angle around it).</summary>
        private static System.Func<Vector2, int, Vector3, float> RootGrain(int sides, float length)
        {
            return (uv, index, world) =>
            {
                var around = (index % (sides + 1)) / (float)sides * Mathf.PI * 2f;
                var along = uv.y * length;
                var grain = Mathf.Sin(along * 14f + 1.8f * Mathf.Sin(around * 2f + along * 3f));
                var knot = Mathf.Exp(-Mathf.Pow((along % 0.9f) - 0.45f, 2f) * 60f) * Mathf.Sin(around * 3f);
                return 1f + 0.22f * grain + 0.1f * knot;
            };
        }

        // ---- pasada 7: painted wall finishes (the map wraps around the room, so every pattern is periodic in s) ----

        /// <summary>Length of the wall around the room (metres of s in the wall map).</summary>
        private const float WallLength = Mathf.PI * 2f * BurrowLayout.InnerRadius;

        /// <summary>Cells of about <paramref name="size"/> metres that fit a whole number of times around the wall.</summary>
        private static float WallCell(float size, out int count)
        {
            count = Mathf.Max(1, Mathf.RoundToInt(WallLength / size));
            return WallLength / count;
        }

        /// <summary>Hash of a wall cell, wrapped around the room so the seam at u = 0 never shows.</summary>
        private static float WallHash(float cell, int count, float salt) => Hash(Mathf.Repeat(cell, count) + salt * 13.7f, salt * 3.1f + 1.7f);

        /// <summary>Perlin noise cross-faded over the wall length, so it wraps around the room.</summary>
        private static float WallNoise(float s, float y, float frequency)
        {
            var a = Mathf.PerlinNoise(s * frequency + 300f, y * frequency + 40f);
            var b = Mathf.PerlinNoise((s - WallLength) * frequency + 300f, y * frequency + 40f);
            return Mathf.Lerp(a, b, s / WallLength);
        }

        private static float Wave(float s, int turns, float phase) => Mathf.Sin(s / WallLength * Mathf.PI * 2f * turns + phase);

        /// <summary>Distance from p to the segment ab.</summary>
        private static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>Height of the clay skirting band (the same in the three finishes).</summary>
        private static float SkirtingTop(float s) => 0.85f + 0.05f * Wave(s, 9, 0f) + 0.03f * Wave(s, 24, 1f);

        /// <summary>Finger marks in the clay band: groups of three short wavy grooves.</summary>
        private static float FingerMarks(float s, float y)
        {
            var cell = WallCell(0.42f * BurrowLayout.Plan, out var count);
            var cx = Mathf.Floor(s / cell);
            var value = 0f;
            for (var i = -1; i <= 1; i++)
            {
                var g = cx + i;
                var x0 = (g + 0.2f + WallHash(g, count, 3f) * 0.6f) * cell;
                var y0 = 0.12f + WallHash(g, count, 9f) * 0.25f;
                var length = 0.22f + WallHash(g, count, 5f) * 0.18f;
                if (y < y0 || y > y0 + length)
                    continue;
                var t = (y - y0) / length;
                for (var f = 0; f < 3; f++)
                {
                    var x = x0 + f * 0.045f + Mathf.Sin(t * 5f + g) * 0.015f;
                    var dx = Mathf.Abs(s - x);
                    value -= Mathf.Clamp01(1f - dx / 0.012f) * 0.24f * Mathf.Sin(t * Mathf.PI);
                    value += Mathf.Clamp01(1f - Mathf.Abs(dx - 0.017f) / 0.006f) * 0.14f * Mathf.Sin(t * Mathf.PI);
                }
            }

            return value;
        }

        /// <summary>
        /// A: rock carved out with a brush. Soft wavy strata of sandstone (a few close tones, a broken ink line on some
        /// boundaries and a shadow under each), patches of parallel chisel strokes and a few long pale veins. No blocks.
        /// </summary>
        private static Color CarvedStone(float s, float y)
        {
            Color[] strata = { S.Hex("#CDB08A"), S.Hex("#B8966E"), S.Hex("#D8BF98"), S.Hex("#AE8C66"), S.Hex("#C6A47C") };
            var ink = S.Hex("#5A3E2C");
            var vein = S.Hex("#EADAB8");
            const float layer = 0.34f;
            var warp = 0.07f * Wave(s, 5, y * 1.3f) + 0.05f * Wave(s, 13, 2f) + (WallNoise(s, y, 0.9f) - 0.5f) * 0.12f;
            var level = (y + warp) / layer;
            var index = Mathf.FloorToInt(level);
            var within = (level - index) * layer;
            var colour = strata[Mathf.Abs(index * 7 + 3) % strata.Length];
            // A soft shade just under each boundary (the ledge above it), and a broken ink line on about half of them.
            colour = Shade(colour, 1f - 0.16f * Mathf.Clamp01(1f - (layer - within) / 0.06f));
            if (layer - within < 0.014f && WallNoise(s, index * 3.1f, 1.9f) > 0.32f)
                colour = Color.Lerp(colour, ink, 0.75f);

            // Chisel strokes: about half of the cells hold a patch of 4-5 parallel strokes at a slant.
            var cell = WallCell(0.55f, out var count);
            var cx = Mathf.Floor(s / cell);
            var cy = Mathf.Floor(y / 0.42f);
            for (var i = -1; i <= 1; i++)
            for (var j = -1; j <= 1; j++)
            {
                var gx = cx + i;
                var gy = cy + j;
                if (WallHash(gx, count, gy + 1f) < 0.48f)
                    continue;
                var centre = new Vector2((gx + 0.2f + WallHash(gx, count, gy + 2f) * 0.6f) * cell, (gy + 0.25f + WallHash(gx, count, gy + 3f) * 0.5f) * 0.42f);
                var slant = (WallHash(gx, count, gy + 4f) > 0.5f ? 1f : -1f) * (0.45f + WallHash(gx, count, gy + 5f) * 0.4f);
                var along = new Vector2(Mathf.Cos(slant), Mathf.Sin(slant));
                var acrossDir = new Vector2(-along.y, along.x);
                var d = new Vector2(s, y) - centre;
                var a = Vector2.Dot(d, along);
                var b = Vector2.Dot(d, acrossDir) - 0.6f * a * a;
                const float spacing = 0.034f;
                var strokes = 4 + (WallHash(gx, count, gy + 6f) > 0.5f ? 1 : 0);
                var k = Mathf.Round(b / spacing);
                if (Mathf.Abs(k) > (strokes - 1) / 2f + 0.01f)
                    continue;
                var length = 0.08f + 0.05f * Hash(k + Mathf.Repeat(gx, count), gy);
                if (Mathf.Abs(a) > length)
                    continue;
                var taper = 1f - Mathf.Pow(Mathf.Abs(a) / length, 3f);
                var off = b - k * spacing;
                if (Mathf.Abs(off) < 0.0065f * taper)
                    colour = Shade(colour, 0.7f);
                else if (Mathf.Abs(off - 0.009f) < 0.003f * taper)
                    colour = Shade(colour, 1.1f);
            }

            // Three long pale veins wandering around the room, drawn only where they surface.
            for (var v = 0; v < 3; v++)
            {
                var path = 0.75f + v * 0.62f + 0.18f * Wave(s, 3 + v, v * 2.1f) + 0.07f * Wave(s, 11 + v * 2, v);
                if (Mathf.Abs(y - path) < 0.0055f && WallNoise(s, v * 7.3f + 20f, 1.1f) > 0.5f)
                    colour = Color.Lerp(colour, vein, 0.8f);
            }

            return Shade(colour, 1f + (WallNoise(s, y, 0.6f) - 0.5f) * 0.08f);
        }

        /// <summary>
        /// B: hand-made mud bricks. Courses of uneven height that wave a little, bricks of uneven length with soft corners and
        /// a clean ink edge, wide mud joints, and a straw fleck or two in some bricks. Straw-ochre bricks, never the red clay.
        /// </summary>
        private static Color MudBrick(float s, float y)
        {
            Color[] bricks = { S.Hex("#C49A68"), S.Hex("#B88C5C"), S.Hex("#CCA674"), S.Hex("#AE8456"), S.Hex("#C09464"), S.Hex("#D2AE7E") };
            var mortar = S.Hex("#86684A");
            var ink = S.Hex("#4E3424");
            var straw = S.Hex("#E6CC94");
            // Courses: about 0.24 m, each a little taller or shorter, gently waving along the wall.
            var lift = y - SkirtingTop(s);
            var course = Mathf.FloorToInt((lift + 0.025f * Wave(s, 7, 0f)) / 0.24f);
            var c0 = course * 0.24f + (Hash(course, 1f) - 0.5f) * 0.05f;
            var c1 = (course + 1) * 0.24f + (Hash(course + 1, 1f) - 0.5f) * 0.05f;
            var wave = 0.025f * Wave(s, 7, 0f);
            var local = lift + wave;
            if (local < c0)
            {
                course--;
                c1 = c0;
                c0 = course * 0.24f + (Hash(course, 1f) - 0.5f) * 0.05f;
            }
            else if (local > c1)
            {
                course++;
                c0 = c1;
                c1 = (course + 1) * 0.24f + (Hash(course + 1, 1f) - 0.5f) * 0.05f;
            }

            // Bricks along the course: a jittered row, shifted half a brick on every other course.
            var cell = WallCell(0.5f, out var count);
            var shifted = s + (course % 2 == 0 ? 0f : cell * 0.5f) + Hash(course, 5f) * 0.1f;
            float Edge(float i) => (i + (WallHash(i, count, course + 20f) - 0.5f) * 0.32f) * cell;
            var b = Mathf.Floor(shifted / cell);
            if (shifted < Edge(b))
                b--;
            else if (shifted > Edge(b + 1f))
                b++;
            var x0 = Edge(b);
            var x1 = Edge(b + 1f);
            var centre = new Vector2((x0 + x1) / 2f, (c0 + c1) / 2f);
            var half = new Vector2((x1 - x0) / 2f, (c1 - c0) / 2f);
            // Rounded box distance, inset by half a joint, its outline a little wobbly (hand-shaped).
            const float joint = 0.022f;
            const float corner = 0.045f;
            var p = new Vector2(shifted, local) - centre;
            var q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - (half - new Vector2(joint + corner, joint + corner));
            var outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - corner;
            outside += 0.006f * Mathf.Sin(Mathf.Atan2(p.y, p.x) * 5f + b * 1.7f + course);
            if (outside > 0f)
                return Shade(mortar, 1f + (WallNoise(s, y, 1.2f) - 0.5f) * 0.1f);
            if (outside > -0.011f)
                return Color.Lerp(bricks[0], ink, 0.85f);
            var id = Hash(Mathf.Repeat(b, count) + 0.37f, course + 7.3f);
            var colour = bricks[Mathf.Min((int)(id * bricks.Length), bricks.Length - 1)];
            // Soft bevel: the top edge catches a little light, the bottom one sinks.
            if (outside > -0.03f)
                colour = Shade(colour, p.y > 0f ? 1.07f : 0.93f);
            // A straw fleck or two in some bricks.
            for (var f = 0; f < 2; f++)
            {
                if (Hash(id * 31f + f, course) < 0.55f)
                    continue;
                var at = new Vector2((Hash(id * 17f + f, 3f) - 0.5f) * half.x * 1.2f, (Hash(id * 11f + f, 5f) - 0.5f) * half.y);
                var angle = (Hash(id * 7f + f, 9f) - 0.5f) * 1.2f;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (0.035f + 0.02f * Hash(id, f));
                if (Segment(p, at - dir, at + dir) < 0.0045f)
                    colour = Color.Lerp(colour, straw, 0.85f);
            }

            return colour;
        }

        /// <summary>
        /// C: packed earth in layers, held by the mushroom's own mycelium. Rammed lifts of ochre, sand and umber (a compaction
        /// line between them), small ink-ringed pebbles in some layers, and pale hyphae hanging from the vault and creeping
        /// up from the skirting, forking as they go. It is what a mushroom grows in, and the only cream note of the old lime.
        /// </summary>
        private static Color MyceliumEarth(float s, float y)
        {
            Color[] layers = { S.Hex("#C49C68"), S.Hex("#CDAE80"), S.Hex("#B8946A"), S.Hex("#C8A26C"), S.Hex("#D2B88E"), S.Hex("#BE9A6E") };
            var ink = S.Hex("#4E3826");
            var thread = S.Hex("#F2E6C8");
            // Lifts of uneven thickness (0.14-0.3 m), counted from the floor, waving a little.
            var wave = 0.045f * Wave(s, 6, 0.4f) + 0.03f * Wave(s, 17, 1.9f) + (WallNoise(s, y, 0.7f) - 0.5f) * 0.09f;
            var h = y + wave;
            var lift = 0;
            var bottom = 0f;
            var thickness = 0.2f;
            for (var i = 0; i < 24; i++)
            {
                thickness = 0.14f + 0.16f * Hash(i, 2.7f);
                if (h < bottom + thickness)
                {
                    lift = i;
                    break;
                }

                bottom += thickness;
                lift = i;
            }

            var within = h - bottom;
            var colour = layers[(lift * 5 + 1) % layers.Length];
            // Compaction line on top of each lift and a faint tamped light just under it.
            if (thickness - within < 0.006f)
                colour = Color.Lerp(colour, ink, 0.35f);
            else if (thickness - within < 0.028f)
                colour = Shade(colour, 1.05f);
            // Pebbles in the darker lifts.
            if (lift % 3 == 2)
            {
                var cell = WallCell(0.2f, out var count);
                var cx = Mathf.Floor(s / cell);
                for (var i = -1; i <= 1; i++)
                {
                    var g = cx + i;
                    if (WallHash(g, count, lift + 40f) < 0.55f)
                        continue;
                    var centre = new Vector2((g + 0.5f) * cell + (WallHash(g, count, lift + 41f) - 0.5f) * cell * 0.6f,
                        bottom + thickness * (0.3f + 0.4f * WallHash(g, count, lift + 42f)));
                    var radius = 0.025f + 0.025f * WallHash(g, count, lift + 43f);
                    var d = new Vector2(s, h) - centre;
                    d.y *= 1.35f;
                    var dist = d.magnitude - radius;
                    if (dist < 0f)
                        colour = Shade(layers[(lift + 3) % layers.Length], dist > -0.01f && d.y > 0f ? 1.12f : 0.95f);
                    else if (dist < 0.007f)
                        colour = Color.Lerp(colour, ink, 0.8f);
                }
            }

            // Mycelium: strands hanging from the vault and short ones creeping up from the skirting, each forking once.
            var top = BurrowLayout.WallTop;
            var strandCell = WallCell(0.9f, out var strands);
            var sc = Mathf.Floor(s / strandCell);
            var best = 1f;
            for (var i = -1; i <= 1; i++)
            {
                var g = sc + i;
                var fromTop = WallHash(g, strands, 60f) > 0.3f;
                var x0 = (g + 0.2f + WallHash(g, strands, 61f) * 0.6f) * strandCell;
                var reach = fromTop ? 0.45f + 0.75f * WallHash(g, strands, 62f) : 0.25f + 0.35f * WallHash(g, strands, 62f);
                var t = fromTop ? (top - y) / reach : (y - SkirtingTop(s)) / reach;
                if (t < 0f || t > 1f)
                    continue;
                for (var k = 0; k < 3; k++)
                {
                    // Strand 0 runs the full length; 1 and 2 branch off at a third and at two thirds.
                    var start = k == 0 ? 0f : k / 3f;
                    if (t < start)
                        continue;
                    var lean = (WallHash(g, strands, 63f + k) - 0.5f) * 0.5f + (k == 0 ? 0f : (k == 1 ? 0.22f : -0.22f));
                    var x = x0 + (t - start) * reach * lean + 0.03f * Mathf.Sin(t * 7f + g + k) + (k == 0 ? 0f : start * reach * (WallHash(g, strands, 63f) - 0.5f) * 0.5f);
                    var width = Mathf.Lerp(0.009f, 0.003f, t) * (k == 0 ? 1f : 0.8f);
                    best = Mathf.Min(best, Mathf.Abs(s - x) / width);
                }
            }

            if (best < 1f)
                colour = Color.Lerp(colour, thread, 0.85f);
            else if (best < 1.9f)
                colour = Shade(colour, 0.9f);
            return colour;
        }

        /// <summary>Writes a generated colour map (sRGB) to the project and imports it with mipmaps.</summary>
        private static Texture2D BakeTexture(string name, int width, int height, System.Func<float, float, Color> pixel, TextureWrapMode wrapU)
        {
            var path = $"Assets/_Project/Materials/V2/T_{name}.png";
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                pixels[y * width + x] = pixel((x + 0.5f) / width, (y + 0.5f) / height);
            texture.SetPixels(pixels);
            texture.Apply();
            PngFiles.Write(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapModeU = wrapU;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.sRGBTexture = true;
            importer.anisoLevel = 4;
            importer.maxTextureSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(width, height)), 2048, 8192);
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>A LigneClaire material that shows its colour map as is (the map already carries the motif and the baked light).</summary>
        private static Material PaintedMat(string name, Texture2D map)
        {
            var material = WarmMat(name, "#FFFFFF", "#FFFFFF");
            material.SetTexture("_BaseMap", map);
            material.SetColor("_ShadowColor", new Color(1.1f, 1.1f, 1.1f));
            material.SetFloat("_MottleStrength", 0f);
            material.SetFloat("_PatchStrength", 0f);
            material.SetFloat("_RimDarken", 0f);
            return material;
        }

        private static Color Shade(Color colour, float factor) => new(colour.r * factor, colour.g * factor, colour.b * factor, 1f);

        /// <summary>
        /// The wall's colour map (u: around from east, v: top to floor). One of three earth finishes (WallStyle) above a wavy
        /// clay band with finger marks, an inked line between them, contact shade at the floor, the ceiling and beside every
        /// buttress, and the baked mushroom light.
        /// </summary>
        private static Texture2D WallMap(BurrowLayout.WallStyle style)
        {
            var lights = BakedLights();
            var top = BurrowLayout.WallTop;
            var clay = S.Hex("#A8664A");
            var line = S.Hex("#4E2E22");
            // With the rock face the clay wall only shows in the fire mouth: a small map is enough (and saves minutes of baking).
            var rock = style == BurrowLayout.WallStyle.RockFace;
            return BakeTexture("MadrigueraPared", rock ? 1024 : 8192, rock ? 128 : 1024, (u, v) =>
            {
                var angle = u * 360f;
                var y = Mathf.Lerp(top, 0f, v);
                var s = u * WallLength;
                var band = SkirtingTop(s);
                Color colour;
                if (rock)
                {
                    colour = S.Hex("#5E4C3E");
                }
                else if (y > band)
                {
                    colour = style switch
                    {
                        BurrowLayout.WallStyle.CarvedStone => CarvedStone(s, y),
                        BurrowLayout.WallStyle.MudBrick => MudBrick(s, y),
                        _ => MyceliumEarth(s, y),
                    };
                }
                else
                {
                    colour = Shade(clay, 1f + FingerMarks(s, y) + (WallNoise(s, y, 1.3f) - 0.5f) * 0.1f);
                }

                // Behind the rock face the wall is the deep rock itself (seen only in the fire mouth).
                if (!rock && Mathf.Abs(y - band) < 0.016f)
                    colour = Color.Lerp(colour, line, 0.85f);
                // Contact shade: floor, ceiling and the flanks of the buttresses and the chimney.
                var shade = 1f - 0.18f * Mathf.Clamp01((0.25f - y) / 0.25f) - 0.15f * Mathf.Clamp01((y - (top - 0.25f)) / 0.25f);
                foreach (var (a, depth, half) in BurrowLayout.Piers)
                    shade *= FlankShade(angle, a, half, 0.22f * BurrowLayout.Plan);
                shade *= FlankShade(angle, BurrowLayout.ChimneyAngle, BurrowLayout.ChimneyHalfWidth, 0.3f * BurrowLayout.Plan);
                var world = BurrowLayout.At(BurrowLayout.WallRadius(y), angle, y);
                return Shade(colour * BakedLightAt(world, lights) / AverageBakedLight, shade);
            }, TextureWrapMode.Repeat);
        }

        private static float FlankShade(float angle, float massAngle, float half, float reach)
        {
            var lateral = Mathf.Abs(Mathf.DeltaAngle(angle, massAngle)) * Mathf.Deg2Rad * BurrowLayout.InnerRadius - half;
            return lateral < 0f ? 1f : 1f - 0.22f * Mathf.Clamp01(1f - lateral / reach);
        }

        /// <summary>
        /// The floor's colour map (planar, square on the house), pasada 7: illustrated flagstones. Soft rounded slabs of varied
        /// size (a power diagram with rounded corners), flat earth tones with a terracotta or mossy one now and then, moss joints
        /// with a clean ink edge, a lit bevel on the side facing the light, at most one painted crack or highlight per slab,
        /// and the baked light (the hearth glow is the brightest floor).
        /// </summary>
        private static Texture2D FloorMap(float size)
        {
            var lights = BakedLights();
            Color[] stones = { S.Hex("#9A8A70"), S.Hex("#8C7D66"), S.Hex("#A69478"), S.Hex("#857762"), S.Hex("#96866A"), S.Hex("#A08C6E") };
            var terracotta = S.Hex("#A8644A");
            var mossStone = S.Hex("#80865A");
            var moss = S.Hex("#5E7A42");
            var mossDeep = S.Hex("#506C38");
            var ink = S.Hex("#38281E");
            var highlight = S.Hex("#CDBC9A");
            var toLight = new Vector2(-0.6f, 0.8f);
            const float cell = 0.6f;
            const float joint = 0.026f;
            const float outline = 0.013f;
            const float round = 0.035f;
            var sites = new Vector2[9];
            var weights = new float[9];
            var ids = new float[9];
            return BakeTexture("MadrigueraSuelo", 2048, 2048, (u, v) =>
            {
                var x = (u - 0.5f) * size;
                var z = (v - 0.5f) * size;
                var point = new Vector2(x, z);
                var gx = Mathf.Floor(x / cell);
                var gz = Mathf.Floor(z / cell);
                // Power diagram: each slab has its own weight, so sizes vary while the joints stay even.
                var best = 0;
                var bestPower = float.MaxValue;
                for (var i = 0; i < 9; i++)
                {
                    var cx = gx + i % 3 - 1;
                    var cz = gz + i / 3 - 1;
                    sites[i] = new Vector2((cx + 0.15f + Hash(cx, cz) * 0.7f) * cell, (cz + 0.15f + Hash(cz, cx) * 0.7f) * cell);
                    weights[i] = (Hash(cx + 11f, cz + 5f) - 0.5f) * 0.11f;
                    ids[i] = Hash(cx + 31f, cz + 17f);
                    var power = (point - sites[i]).sqrMagnitude - weights[i];
                    if (power < bestPower)
                    {
                        bestPower = power;
                        best = i;
                    }
                }

                // Distance to the slab's border: a soft minimum over the bisectors, which rounds every corner.
                var sum = 0f;
                for (var i = 0; i < 9; i++)
                {
                    if (i == best)
                        continue;
                    var span = (sites[i] - sites[best]).magnitude;
                    var gap = ((point - sites[i]).sqrMagnitude - weights[i] - bestPower) / (2f * Mathf.Max(span, 1e-4f));
                    sum += Mathf.Exp(-gap / round);
                }

                var edge = -round * Mathf.Log(Mathf.Max(sum, 1e-12f));
                // A gentle bulge so no edge is ruler-straight.
                edge += 0.008f * Mathf.Sin(Mathf.Atan2(z - sites[best].y, x - sites[best].x) * 3f + ids[best] * 20f);
                var r = point.magnitude;
                Color colour;
                if (edge < joint)
                {
                    colour = Mathf.PerlinNoise(x * 0.7f + 50f, z * 0.7f) > 0.55f ? mossDeep : moss;
                }
                else if (edge < joint + outline)
                {
                    colour = ink;
                }
                else
                {
                    var id = ids[best];
                    colour = id < 0.14f ? terracotta : id < 0.24f ? mossStone : stones[Mathf.Min((int)((id - 0.24f) / 0.76f * stones.Length), stones.Length - 1)];
                    var toward = (point - sites[best]).normalized;
                    // Bevel: a lit rim on the side facing the light, a darker one opposite.
                    if (edge < joint + outline + 0.026f)
                    {
                        var facing = Vector2.Dot(toward, toLight);
                        if (facing > 0.25f)
                            colour = Color.Lerp(colour, highlight, 0.4f);
                        else if (facing < -0.35f)
                            colour = Shade(colour, 0.9f);
                    }

                    // One painted mark per slab at most: a crack running in from the edge, or a curved highlight.
                    var mark = Hash(id * 53f, 7f);
                    var reach = Mathf.Sqrt(cell * cell * 0.25f + weights[best]);
                    if (mark < 0.3f)
                    {
                        var a = Hash(id * 19f, 3f) * Mathf.PI * 2f;
                        var from = sites[best] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * reach;
                        var bend = sites[best] + new Vector2(Mathf.Cos(a + 0.5f), Mathf.Sin(a + 0.5f)) * reach * 0.5f;
                        var end = sites[best] + new Vector2(Mathf.Cos(a - 0.3f), Mathf.Sin(a - 0.3f)) * reach * 0.18f;
                        var d = Mathf.Min(Segment(point, from, bend), Segment(point, bend, end));
                        var t = Mathf.Clamp01((point - end).magnitude / reach);
                        if (d < 0.003f + 0.004f * t)
                            colour = Color.Lerp(colour, ink, 0.8f);
                    }
                    else if (mark < 0.58f)
                    {
                        var c = sites[best] + toLight * reach * 0.15f;
                        var ring = Mathf.Abs((point - c).magnitude - reach * 0.55f);
                        var spread = Vector2.Dot((point - c).normalized, toLight);
                        if (ring < 0.007f * Mathf.Clamp01((spread - 0.55f) / 0.25f) && spread > 0.55f)
                            colour = Color.Lerp(colour, highlight, 0.7f);
                    }
                }

                var world = BurrowLayout.Centre + new Vector3(x, 0.02f, z);
                var shade = 1f - 0.2f * Mathf.Clamp01((r - 2.6f * BurrowLayout.Plan) / (0.4f * BurrowLayout.Plan));
                return Shade(colour * BakedLightAt(world, lights) / AverageBakedLight, shade);
            }, TextureWrapMode.Clamp);
        }

        /// <summary>
        /// The vault's colour map (u: around, v: hatch to wall): dark umber, a little lighter toward the eaves, with the gill
        /// grooves drawn between the real blades (a dark valley and a light edge every 3 degrees) and the baked light.
        /// </summary>
        private static Texture2D CeilingMap()
        {
            var lights = BakedLights();
            var deep = S.Hex("#3E2C20");
            var eaves = S.Hex("#6E5038");
            var edgeLight = S.Hex("#9A7450");
            return BakeTexture("MadrigueraTecho", 2048, 256, (u, v) =>
            {
                var angle = u * 360f;
                var r = Mathf.Lerp(BurrowLayout.HatchRadius + 0.02f, CeilingEdge, v);
                var colour = Color.Lerp(deep, eaves, Mathf.SmoothStep(0f, 1f, v));
                var groove = Mathf.Repeat(angle / 3f, 1f);
                if (groove < 0.16f)
                    colour = Shade(colour, 0.65f);
                else if (groove < 0.3f)
                    colour = Color.Lerp(colour, edgeLight, 0.55f * v);
                colour = Shade(colour, 1f + (Mathf.PerlinNoise(angle * 0.15f, r * 2f) - 0.5f) * 0.1f);
                var world = BurrowLayout.At(r, angle, CeilingHeight(r));
                return colour * BakedLightAt(world, lights) / AverageBakedLight;
            }, TextureWrapMode.Repeat);
        }

        /// <summary>Lathe uv for a colour map: u around (column index), v along the profile (row index).</summary>
        private static void LatheUv(Mesh mesh, int sides)
        {
            var uvs = mesh.uv;
            var ring = sides + 1;
            for (var i = 0; i < uvs.Length; i++)
                uvs[i] = new Vector2((i % ring) / (float)sides, uvs[i].y);
            mesh.uv = uvs;
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
        }

        /// <summary>Planar uv over a square of <paramref name="size"/> metres centred on the house (the floor's colour map).</summary>
        private static void PlanarUv(Mesh mesh, float size)
        {
            var vertices = mesh.vertices;
            var uvs = new Vector2[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
                uvs[i] = new Vector2(vertices[i].x / size + 0.5f, vertices[i].z / size + 0.5f);
            mesh.uv = uvs;
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
        }

        /// <summary>A Catmull-Rom resample of a spine (and its radii), so a beam has enough rings to carry its grain.</summary>
        private static (List<Vector3> spine, List<float> radii) Resample(IReadOnlyList<Vector3> points, IReadOnlyList<float> radii, int count)
        {
            var spine = new List<Vector3>();
            var thickness = new List<float>();
            var segments = points.Count - 1;
            for (var k = 0; k < count; k++)
            {
                var t = k / (float)(count - 1) * segments;
                var i = Mathf.Min((int)t, segments - 1);
                var f = t - i;
                var p0 = points[Mathf.Max(i - 1, 0)];
                var p1 = points[i];
                var p2 = points[i + 1];
                var p3 = points[Mathf.Min(i + 2, segments)];
                var f2 = f * f;
                var f3 = f2 * f;
                spine.Add(0.5f * (2f * p1 + (-p0 + p2) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f2 + (-p0 + 3f * p1 - 3f * p2 + p3) * f3));
                thickness.Add(Mathf.Lerp(radii[i], radii[i + 1], f));
            }

            return (spine, thickness);
        }

        /// <summary>The central pillar's stem: a fluted mushroom stalk (vertical ridges), flared at the foot, under its flat cap.</summary>
        private static Mesh FlutedColumn()
        {
            var b = new MeshBuilder();
            const int sides = 64;
            const int rows = 12;
            var height = BurrowLayout.PillarTop - 0.1f;
            for (var j = 0; j <= rows; j++)
            {
                var t = j / (float)rows;
                var radius = Mathf.Lerp(0.5f, 0.31f, Mathf.Sqrt(Mathf.Clamp01(t * 3f))) + Mathf.Sin(t * Mathf.PI) * 0.015f + (t > 0.85f ? (t - 0.85f) * 0.4f : 0f);
                for (var i = 0; i <= sides; i++)
                {
                    var a = i / (float)sides * Mathf.PI * 2f;
                    var ridge = 1f + 0.06f * Mathf.Abs(Mathf.Sin(a * 7f));
                    b.Add(new Vector3(Mathf.Cos(a) * radius * ridge, t * height, Mathf.Sin(a) * radius * ridge), new Vector2(0f, t), Color.white);
                }
            }

            const int ring = sides + 1;
            for (var j = 0; j < rows; j++)
            for (var i = 0; i < sides; i++)
                b.Quad(j * ring + i, (j + 1) * ring + i, (j + 1) * ring + i + 1, j * ring + i + 1);
            var mesh = PlantMeshFactory.Save(b.ToMesh("Madriguera_PilarEstriado"));
            WeldSeam(mesh, sides);
            return mesh;
        }

        private static void PillarLife(Transform house)
        {
            var c = BurrowLayout.Centre;
            // Little mushrooms sprouting from the stalk, away from the bracket side (the way up).
            var random = new System.Random(61);
            foreach (var (angle, height) in new[] { (60f, 0.45f), (100f, 1.2f), (150f, 0.7f), (200f, 1.55f), (250f, 0.3f), (30f, 1.7f) })
            {
                var foot = BurrowLayout.At(0.31f, angle, height);
                var size = 0.14f + (float)random.NextDouble() * 0.08f;
                var shroom = S.Spawn(house, "SetitaPilar", S._mushroomStem, S._capStem, foot, Quaternion.Euler(0f, BurrowLayout.Outward(angle), 0f) * Quaternion.Euler(55f, 0f, 0f), size / 2.9f);
                S.Spawn(shroom.transform, "Sombrero", S._mushroomCap, S._capPink, new Vector3(0f, 2.02f, 0f), Quaternion.Euler(-30f, 0f, 0f), 1f, local: true);
            }

            // A root coiled around the stalk like a banister, broken where the bracket (the first step) grows.
            var segment = new List<Vector3>();
            var count = 0;
            for (var i = 0; i <= 60; i++)
            {
                var t = i / 60f;
                var angle = 30f + t * 540f;
                var y = 0.05f + t * 1.8f;
                var nearStep = Mathf.Abs(Mathf.DeltaAngle(angle, BurrowLayout.BracketAngle)) < 35f && y > 0.6f && y < 1.15f;
                var radius = Mathf.Lerp(0.5f, 0.34f, Mathf.Sqrt(Mathf.Clamp01(t * 3f))) + 0.03f;
                if (!nearStep)
                {
                    var p = BurrowLayout.At(radius, angle, y) - c;
                    segment.Add(new Vector3(p.x, y, p.z));
                }

                if ((nearStep || i == 60) && segment.Count > 2)
                {
                    S.Spawn(house, "RaizBarandilla", PlantMeshFactory.Tube($"Madriguera_Barandilla{count++}", segment, S.Taper(segment.Count, 0.045f, 0.025f), 8),
                        _inRoot, c, Quaternion.identity, 1f);
                    segment = new List<Vector3>();
                }
                else if (nearStep)
                {
                    segment.Clear();
                }
            }
        }


        // Soft light painted on a wall behind a light source: an additive quad facing into the room.
        private static void WallGlow(Transform parent, float angle, float height, float size, Material material, float radius = -1f)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "LuzPared";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent);
            quad.transform.SetPositionAndRotation(BurrowLayout.At(radius > 0f ? radius : BurrowLayout.WallSurface(angle, height) - 0.04f, angle, height), Quaternion.Euler(0f, BurrowLayout.Outward(angle), 0f));
            quad.transform.localScale = new Vector3(size, size * 0.8f, 1f);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // A lathe's first and last columns share the seam: give them one averaged normal so the banded shading shows no line.
        private static void WeldSeam(Mesh mesh, int sides)
        {
            var normals = mesh.normals;
            var ring = sides + 1;
            for (var i = 0; i + sides < normals.Length; i += ring)
            {
                var n = (normals[i] + normals[i + sides]).normalized;
                normals[i] = n;
                normals[i + sides] = n;
            }

            mesh.normals = normals;
            EditorUtility.SetDirty(mesh);
        }


        // ---------------- pieces ----------------

        private static Transform Bracket(Transform parent, Vector3 hinge, float angle, float size, Material material)
        {
            // The shared bracket lobe (S._bracketMesh, 1.3 x 0.85), flipped into a shelf, hinged at the stem/wall, sticking out along angle.
            var go = S.Spawn(parent, "Yesquero", S._bracketMesh, material, hinge, Quaternion.Euler(0f, BurrowLayout.Outward(angle), 0f), 1f);
            go.transform.localScale = new Vector3(size, -size * 1.6f, size);
            return go.transform;
        }

        private static Transform Slice(Transform parent, string name, float radius)
        {
            // A tree-ring slice: bark disc, wood face and two darker rings, all facing local +Y.
            var slice = new GameObject(name).transform;
            slice.SetParent(parent);
            var bark = S.Spawn(slice, "Corteza", PlantMeshFactory.Lathe("Madriguera_RodajaCanto", new[]
            {
                new Vector2(0.92f, -0.12f), new Vector2(1f, -0.08f), new Vector2(1f, 0.08f), new Vector2(0.92f, 0.12f),
            }, 28), _burrowBark, Vector3.zero, Quaternion.identity, radius, local: true);
            bark.transform.localScale = new Vector3(radius, radius, radius);
            S.Spawn(slice, "Madera", _burrowDisc, _burrowRings, Vector3.up * 0.115f * radius, Quaternion.identity, radius * 0.93f, local: true);
            S.Spawn(slice, "Dorso", _burrowDisc, _burrowRings, Vector3.down * 0.115f * radius, Quaternion.Euler(180f, 0f, 0f), radius * 0.93f, local: true);
            foreach (var ring in new[] { 0.62f, 0.34f })
            {
                var mesh = PlantMeshFactory.Lathe($"Madriguera_Anillo{Mathf.RoundToInt(ring * 100f)}", new[] { new Vector2(ring + 0.04f, 0f), new Vector2(ring, 0f) }, 28);
                S.Spawn(slice, "Anillo", mesh, _burrowWood, Vector3.up * 0.12f * radius, Quaternion.identity, radius * 0.93f, local: true);
            }

            return slice;
        }

        private static void Window(Transform house, float angle, float height, float radius)
        {
            var outward = Quaternion.Euler(0f, BurrowLayout.Outward(angle), 0f);
            var centre = BurrowLayout.At(3.04f * BurrowLayout.Plan, angle, height);
            // Glass: front (local +Y) faces in, so the back glows honey outside.
            S.Spawn(house, "Ventana", _burrowDisc, _burrowWindow, centre, outward * Quaternion.Euler(-90f, 0f, 0f), radius);
            var ring = new List<Vector3>();
            for (var i = 0; i <= 20; i++)
            {
                var a = i / 20f * Mathf.PI * 2f;
                ring.Add(new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }

            var frame = PlantMeshFactory.Tube($"Madriguera_Marco{Mathf.RoundToInt(radius * 100f)}", ring, S.Taper(ring.Count, 0.05f, 0.05f), 8);
            S.Spawn(house, "MarcoRaiz", frame, _burrowRoot, centre + outward * Vector3.forward * 0.06f, outward, 1f);
            // The inner frame sits proud of the wall face (rock or clay), never inside it.
            var frameRadius = Mathf.Min(3.04f * BurrowLayout.Plan - 0.06f, BurrowLayout.WallSurface(angle, height) - 0.05f);
            S.Spawn(house, "MarcoDentro", frame, _inWood, BurrowLayout.At(frameRadius, angle, height), outward, 1f);
            // Deep-set (hobbit pass): a clay collar flares from the wall to the glass, so the window sits in a thick wall.
            var collar = S.Spawn(house, "Derrame", PlantMeshFactory.Lathe($"Madriguera_Derrame{Mathf.RoundToInt(radius * 100f)}", new[]
            {
                new Vector2(radius * 2.4f, 0f), new Vector2(radius * 1.8f, 0.12f), new Vector2(radius * 1.3f, 0.2f), new Vector2(radius + 0.01f, 0.17f), new Vector2(radius + 0.01f, 0f),
            }, 28), _inClayMass, centre, outward * Quaternion.Euler(-90f, 0f, 0f), 1f);
            BakeLight(collar);
            var sill = S.Spawn(house, "Alfeizar", Board(), _inWood, centre - outward * Vector3.forward * 0.2f - Vector3.up * (radius + 0.06f), outward, 1f);
            sill.transform.localScale = new Vector3(radius + 0.18f, 0.3f, 0.12f);
        }

        private static Transform Acorn(Transform parent, Vector3 foot, float height)
        {
            var acorn = new GameObject("Bellota").transform;
            acorn.SetParent(parent);
            acorn.position = foot;
            var body = PlantMeshFactory.Lathe("Madriguera_BellotaCuerpo", new[]
            {
                new Vector2(0f, 0f), new Vector2(0.3f, 0.12f), new Vector2(0.42f, 0.4f), new Vector2(0.4f, 0.62f), new Vector2(0f, 0.64f),
            }, 16);
            var cup = PlantMeshFactory.Lathe("Madriguera_BellotaCupula", new[]
            {
                new Vector2(0f, 0.56f), new Vector2(0.45f, 0.58f), new Vector2(0.44f, 0.78f), new Vector2(0.2f, 0.9f), new Vector2(0.04f, 0.92f), new Vector2(0.03f, 1f), new Vector2(0f, 1f),
            }, 16);
            S.Spawn(acorn, "Cuerpo", body, _burrowAcorn, Vector3.zero, Quaternion.identity, height, local: true);
            S.Spawn(acorn, "Cupula", cup, _burrowRoot, Vector3.zero, Quaternion.identity, height, local: true);
            return acorn;
        }

        private static Transform Ball(Transform parent, string name, Vector3 position, float radius, Material material)
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = name;
            Object.DestroyImmediate(ball.GetComponent<Collider>());
            ball.transform.SetParent(parent);
            ball.transform.position = position;
            ball.transform.localScale = Vector3.one * radius * 2f;
            ball.GetComponent<MeshRenderer>().sharedMaterial = material;
            return ball.transform;
        }

        private static void Sign(Transform house, float angle, string word, string key)
        {
            // A wooden plank pegged to the wall at gnome eye height, the word carved in and the key painted on a cap.
            var inward = Quaternion.Euler(0f, BurrowLayout.Outward(angle) + 180f, 0f);
            var at = BurrowLayout.At(BurrowLayout.WallSurface(angle, 0.8f) - 0.04f, angle, 0.8f);
            var sign = new GameObject($"Cartel_{word}").transform;
            sign.SetParent(house);
            sign.SetPositionAndRotation(at, inward);
            var plank = PlantMeshFactory.Lathe("Madriguera_Tabla", new[]
            {
                new Vector2(0f, -0.06f), new Vector2(0.95f, -0.06f), new Vector2(1f, 0f), new Vector2(0.95f, 0.06f), new Vector2(0f, 0.06f),
            }, 18);
            var board = S.Spawn(sign, "Tabla", plank, _inPlank, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), 1f, local: true);
            board.transform.localScale = new Vector3(0.33f, 0.33f, 0.3f);
            Label(sign, word, new Vector3(0f, -0.08f, 0.04f), new Vector2(0.58f, 0.17f), "#2A2238");
            Label(sign, $"[{key}]", new Vector3(0f, 0.1f, 0.04f), new Vector2(0.45f, 0.14f), "#8E2A1E");
        }

        private static void Label(Transform parent, string text, Vector3 local, Vector2 size, string ink)
        {
            var label = new GameObject("Texto");
            label.transform.SetParent(parent, false);
            label.transform.localPosition = local;
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tmp = label.AddComponent<TMPro.TextMeshPro>();
            var font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/_Project/Fonts/LilitaOne/LilitaOne-Regular SDF.asset");
            if (font != null)
                tmp.font = font;
            tmp.text = text;
            tmp.color = S.Hex(ink);
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.1f;
            tmp.fontSizeMax = 2f;
            tmp.rectTransform.sizeDelta = size;
        }


        // ---------------- the rock face (WallStyle.RockFace): pasada 8 prototype, pasada 9 the whole room ----------------

        /// <summary>
        /// A faceted rock face all around the room (flat-shaded relief mesh, BurrowLayout.RockHeight, with its painted map; the
        /// buttresses, the chimney and the beams frame it) and outcrops of 3D rocks pushing out of it (BurrowLayout.Boulders),
        /// painted from their own atlas, which the ink outlines by itself. Roots hang in front of some outcrops, ferns and a few
        /// moss tufts grow at the foot, between the stations.
        /// </summary>
        private static void RockBay(Transform house)
        {
            var c = BurrowLayout.Centre;
            var length = BurrowLayout.RockLength;
            var top = BurrowLayout.WallTop - 0.01f;
            // Pasada 9: 5.5 cm (5 cm on the prototype bay) keeps the whole ring near 40 000 triangles.
            const float step = 0.055f;
            var columns = Mathf.CeilToInt(length / step);
            var rows = Mathf.CeilToInt(top / step);
            var points = new Vector3[(columns + 1) * (rows + 1)];
            var hidden = new bool[(columns + 1) * (rows + 1)];
            for (var j = 0; j <= rows; j++)
            for (var i = 0; i <= columns; i++)
            {
                var s = length * i / columns;
                var y = top * j / rows;
                var angle = BurrowLayout.RockAngle(s);
                var h = BurrowLayout.RockHeight(s, y, out _, out _);
                var p = BurrowLayout.At(BurrowLayout.WallRadius(y) - h, angle, y) - c;
                points[j * (columns + 1) + i] = new Vector3(p.x, y, p.z);
                // Behind a clay mass (well inside it) or in the open fire mouth, the rock is never seen.
                // The sculpted bays (AlturasBurrowRock.cs) draw their own rock.
                hidden[j * (columns + 1) + i] = BurrowLayout.InFireMouth(angle, y) || BurrowLayout.MassDepth(angle, y) > h + 0.08f || BurrowRock.Hides(s);
            }

            // Flat facets: every triangle has its own vertices, so the normals break at every fold; each faces into the room.
            var b = new MeshBuilder();
            void Facet(int ia, int im, int iz)
            {
                if (hidden[ia] && hidden[im] && hidden[iz])
                    return;
                Vector2 Uv(int index) => new(index % (columns + 1) / (float)columns, index / (columns + 1) / (float)rows);
                var a = points[ia];
                var m = points[im];
                var z = points[iz];
                var inward = -new Vector3(a.x, 0f, a.z);
                if (Vector3.Dot(Vector3.Cross(m - a, z - a), inward) < 0f)
                    (im, iz) = (iz, im);
                var k = b.Vertices.Count;
                b.Add(points[ia], Uv(ia), Color.white);
                b.Add(points[im], Uv(im), Color.white);
                b.Add(points[iz], Uv(iz), Color.white);
                b.Tri(k, k + 1, k + 2);
            }

            for (var j = 0; j < rows; j++)
            for (var i = 0; i < columns; i++)
            {
                var i00 = j * (columns + 1) + i;
                var i10 = i00 + 1;
                var i01 = i00 + columns + 1;
                var i11 = i01 + 1;
                Facet(i00, i10, i11);
                Facet(i00, i11, i01);
            }

            var mesh = b.ToMesh("Madriguera_Roca");
            mesh.RecalculateNormals();
            mesh = PlantMeshFactory.Save(mesh);
            var rock = S.Spawn(house, "ParedRoca", mesh, PaintedMat("MadrigueraRocaPintada", RockMap()), c, Quaternion.identity, 1f);
            rock.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // The facet values are painted: real shadows of the props would print black blobs on the rock.
            rock.GetComponent<MeshRenderer>().receiveShadows = false;

            // The outcrops: one painted atlas (value band x projection axis per rock), no real shadows either way.
            var boulderMat = PaintedMat("MadrigueraRocaBloquePintada", BoulderAtlas());
            for (var i = 0; i < BurrowLayout.Boulders.Length; i++)
            {
                // The sculpted bays lay their own stones up to these rocks' colliders (AlturasBurrowRock.cs).
                if (BurrowRock.Covers(BurrowLayout.RockAngle(BurrowLayout.Boulders[i].s)))
                    continue;
                var go = S.Spawn(house, "RocaBloque", BurrowLayout.BoulderMesh(i, $"Madriguera_RocaBloque{i}"), boulderMat, c, Quaternion.identity, 1f);
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            // Roots and ferns sit on the real faces: measured by a ray from the room against the rocks, the relief elsewhere.
            Physics.SyncTransforms();
            float Mount(float angle, float y)
            {
                var a = angle * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var from = BurrowLayout.At(1.5f, angle, y);
                var nearest = BurrowLayout.WallSurface(angle, y);
                foreach (var hit in Physics.RaycastAll(from, dir, 4f))
                    if (hit.collider.name == "RocaBloque")
                        nearest = Mathf.Min(nearest, 1.5f + hit.distance);
                return nearest;
            }

            // Roots hang from the vault in front of the outcrops that ask for them (three strands, one long), over the top rocks.
            var random = new System.Random(83);
            for (var g = 0; g < BurrowLayout.Outcrops.Length; g++)
            {
                if (!BurrowLayout.Outcrops[g].roots)
                    continue;
                var sMin = float.MaxValue;
                var sMax = float.MinValue;
                var lowest = top;
                for (var i = 0; i < BurrowLayout.Boulders.Length; i++)
                {
                    if (BurrowLayout.BoulderGroup(i) != g)
                        continue;
                    var boulder = BurrowLayout.Boulders[i];
                    sMin = Mathf.Min(sMin, boulder.s - boulder.halfWidth);
                    sMax = Mathf.Max(sMax, boulder.s + boulder.halfWidth);
                    lowest = Mathf.Min(lowest, boulder.y + boulder.halfHeight);
                }

                if (sMin > sMax)
                    continue;
                var s0 = Mathf.Lerp(sMin, sMax, 0.3f + 0.4f * (float)random.NextDouble());
                // Down to the top of the outcrop, a little over it, never to the floor.
                var drop = Mathf.Clamp(top - lowest + 0.25f, 0.6f, 1.5f);
                for (var strand = 0; strand < 3; strand++)
                {
                    var spine = new List<Vector3>();
                    var lean = ((float)random.NextDouble() - 0.5f) * 0.35f;
                    var reach = drop * (strand == 0 ? 1f : 0.5f + 0.3f * (float)random.NextDouble());
                    var shift = (strand - 1) * 0.12f;
                    for (var k = 0; k <= 14; k++)
                    {
                        var t = k / 14f;
                        var y = top - 0.02f - t * reach;
                        var s = Mathf.Clamp(s0 + shift + lean * t + 0.04f * Mathf.Sin(t * 9f + strand * 2f), 0.05f, length - 0.05f);
                        var angle = BurrowLayout.RockAngle(s);
                        var p = BurrowLayout.At(Mount(angle, y) - 0.035f, angle, y) - c;
                        spine.Add(new Vector3(p.x, y, p.z));
                    }

                    if (!BurrowRock.Covers(BurrowLayout.RockAngle(s0)))
                        S.Spawn(house, "RaizColgante", PlantMeshFactory.Tube($"Madriguera_RaizRoca{g}_{strand}", spine,
                        S.Taper(spine.Count, strand == 0 ? 0.018f : 0.012f, 0.004f), 6), _inRoot, c, Quaternion.identity, 1f);
                }
            }

            // Ferns (and, more rarely, a moss tuft) at the foot of the face, every few steps, away from the stations, the props,
            // the bench, the alcove floor, the hearth and the buttresses: green where the rock meets the floor, like the photos.
            var fern = S.Plant("MadrigueraHelecho", "#3E5E34", "#98B862", "#7E9E50", 0.28f, "#D2E8A0", 0.6f, wind: 0.02f, leaflets: 11f, cut: 0.36f);
            fern.SetColor("_ShadowTint", new Color(0.62f, 0.66f, 0.55f));
            var frond = PlantMeshFactory.Rosette("Madriguera_Helecho", 7, 8, 0.42f, 0.11f, 0.25f, 55f, -20f, 12);
            var moss = PlantMeshFactory.Rosette("Madriguera_Musgo", 3, 9, 0.22f, 0.09f, 0.3f, 20f, -10f, 6);
            var stations = new[]
            {
                (BurrowLayout.LogAngle, 14f), (BurrowLayout.StoolAngle, 14f), (BurrowLayout.StumpAngle, 9f), (360f + BurrowLayout.DoorAngle, BurrowLayout.DoorExit ? 16f : 9f),
                (BurrowLayout.LedgeAngle, BurrowLayout.DoorExit ? 9f : 0f),
                (BurrowLayout.ChimneyAngle, 25f), (BurrowLayout.FirewoodAngle, 4f),
            };
            var planted = 0;
            for (var angle = 0f; angle < 360f; angle += 7.5f)
            {
                var a = angle + ((float)random.NextDouble() - 0.5f) * 4f;
                var skip = random.NextDouble() < 0.3;
                foreach (var (sa, half) in stations)
                    skip |= Mathf.Abs(Mathf.DeltaAngle(a, sa)) < half;
                foreach (var (pa, _, half) in BurrowLayout.Piers)
                    skip |= Mathf.Abs(Mathf.DeltaAngle(a, pa)) * Mathf.Deg2Rad * BurrowLayout.InnerRadius < half * 1.3f;
                skip |= Mathf.DeltaAngle(BurrowLayout.BenchFrom - 3f, a) > 0f && Mathf.DeltaAngle(a, BurrowLayout.BenchTo + 3f) > 0f;
                skip |= Mathf.DeltaAngle(BurrowLayout.AlcoveFrom + 6f, a) > 0f && Mathf.DeltaAngle(a, BurrowLayout.AlcoveTo) > 0f;
                if (skip)
                    continue;
                var tuft = planted++ % 4 == 3;
                var go = S.Spawn(house, tuft ? "MusgoRoca" : "HelechoRoca", tuft ? moss : frond, tuft ? _burrowMoss : fern,
                    BurrowLayout.At(Mount(a, 0.1f) - (tuft ? 0.08f : 0.14f), a, 0f), Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f),
                    tuft ? 0.6f + (float)random.NextDouble() * 0.3f : 0.8f + (float)random.NextDouble() * 0.35f);
                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                // The sculpted bays plant their own (same random draws, so the rest of the ring keeps its plants).
                if (BurrowRock.Covers(a))
                    Object.DestroyImmediate(go);
            }

            SculptedBays(house);
        }

        /// <summary>
        /// The rock face's colour map (u: along the face from the seam, v: floor to top). Each texel reads the same relief as the
        /// mesh: three value bands from a raking light, ink on the chunk creases, dark cracks, moss on ledge tops and in some
        /// cracks (about a tenth of the face), warm rust stains, and the baked mushroom light (pasada 8 v2). Pasada 9: the relief
        /// is sampled once per texel and the slope read from the neighbours 5 cm away (the same step as before), so the whole
        /// ring bakes in about the time of the old bay.
        /// </summary>
        private static Texture2D RockMap()
        {
            const int width = 8192;
            const int height = 1024;
            var lights = BakedLights();
            var length = BurrowLayout.RockLength;
            var top = BurrowLayout.WallTop - 0.01f;
            var heights = new float[width * height];
            var edges = new float[width * height];
            var cracks = new float[width * height];
            var fines = new float[width * height];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var i = y * width + x;
                heights[i] = BurrowLayout.RockHeight((x + 0.5f) / width * length, (y + 0.5f) / height * top, out edges[i], out cracks[i], out fines[i]);
            }

            // Pasada 8 v2: warm umber earth; the lit faces lean to honey so they catch the mushroom light.
            var lit = S.Hex("#B39272");
            var mid = S.Hex("#8A7058");
            var dark = S.Hex("#5E4C3E");
            var crackColour = S.Hex("#3A2C22");
            var ink = S.Hex("#2A1E16");
            var moss = S.Hex("#6E8A3E");
            var mossShade = S.Hex("#4E6634");
            var rust = S.Hex("#94583A");
            var toLight = BurrowLayout.RockLight;
            var dx = Mathf.Max(1, Mathf.RoundToInt(0.05f / length * width));
            var dy = Mathf.Max(1, Mathf.RoundToInt(0.05f / top * height));
            return BakeTexture("MadrigueraRoca", width, height, (u, v) =>
            {
                var x = Mathf.Min((int)(u * width), width - 1);
                var y = Mathf.Min((int)(v * height), height - 1);
                var i = y * width + x;
                var s = u * length;
                var wy = v * top;
                var h = heights[i];
                var x0 = Mathf.Max(x - dx, 0);
                var x1 = Mathf.Min(x + dx, width - 1);
                var y0 = Mathf.Max(y - dy, 0);
                var y1 = Mathf.Min(y + dy, height - 1);
                var hs = (heights[y * width + x1] - heights[y * width + x0]) / ((x1 - x0) * length / width);
                var hy = (heights[y1 * width + x] - heights[y0 * width + x]) / ((y1 - y0) * top / height);
                // Local frame: x along the wall (counter-clockwise), y up, z into the room.
                var normal = new Vector3(-hs, -hy, 1f).normalized;
                var lambert = Vector3.Dot(normal, toLight);
                var colour = lambert > 0.8f ? lit : lambert > 0.55f ? mid : dark;
                // Recessed rock sits darker (the cracks and the foot of every overhang).
                colour = Shade(colour, Mathf.Lerp(0.88f, 1.04f, Mathf.InverseLerp(0.06f, BurrowLayout.RockDepth, h)));
                if (Mathf.PerlinNoise(s * 0.9f + 9f, wy * 0.9f + 2f) > 0.66f)
                    colour = Color.Lerp(colour, rust, 0.4f);
                var mossMask = Mathf.PerlinNoise(s * 1.6f + 31f, wy * 1.6f + 5f);
                if (normal.y > 0.45f && mossMask > 0.5f)
                    colour = lambert > 0.6f ? moss : mossShade;
                var crack = cracks[i];
                if (crack > 0.35f)
                    colour = crack > 0.6f && mossMask > 0.72f ? mossShade : crackColour;
                else if (edges[i] < 0.009f)
                    colour = Color.Lerp(colour, ink, 0.85f);
                else if (fines[i] < 0.005f)
                    colour = Color.Lerp(colour, ink, 0.5f);
                // Tiny pale speckles (mica) so a flat facet is never dead.
                if (Hash(Mathf.Floor(s * 120f), Mathf.Floor(wy * 120f)) > 0.985f)
                    colour = Shade(colour, 1.25f);
                var world = BurrowLayout.At(BurrowLayout.WallRadius(wy) - h, BurrowLayout.RockAngle(s), wy);
                var shade = 1f - 0.15f * Mathf.Clamp01((wy - (top - 0.25f)) / 0.25f) - 0.12f * Mathf.Clamp01((0.2f - wy) / 0.2f);
                return Shade(colour * BakedLightAt(world, lights) / AverageBakedLight, shade);
            }, TextureWrapMode.Clamp);
        }

        /// <summary>
        /// The 3D rocks' atlas (pasada 9): per rock a block of cells, one per value band (lit #B39272, light middle #9E8064,
        /// middle #8A7058, shadow #5E4C3E, the face's own palette) and per projection axis (front, sides, top, underneath).
        /// Each cell paints, in the rock's own frame, veins along the strata, two or three inked cracks with a dark lip, a cross
        /// crack, a few chipped flakes (paler, inked on their lower rim), mica, moss only on the lit cells of the upper half and
        /// in some cracks (about a tenth), and the baked mushroom light at that spot.
        /// </summary>
        private static Texture2D BoulderAtlas()
        {
            const int cell = BurrowLayout.BoulderCell;
            const int pad = BurrowLayout.BoulderPad;
            var count = BurrowLayout.Boulders.Length;
            var lights = BakedLights();
            Color[] bands = { S.Hex("#B39272"), S.Hex("#9E8064"), S.Hex("#8A7058"), S.Hex("#5E4C3E") };
            var crackColour = S.Hex("#3A2C22");
            var ink = S.Hex("#2A1E16");
            var moss = S.Hex("#6E8A3E");
            var mossShade = S.Hex("#4E6634");
            var flake = S.Hex("#C4A47E");
            var cos = Mathf.Cos(BurrowLayout.StrataTilt);
            var sin = Mathf.Sin(BurrowLayout.StrataTilt);
            // Per rock: frame, box, crack offsets (across the strata) with their extent along it, a cross crack and flakes.
            var origins = new Vector3[count];
            var alongs = new Vector3[count];
            var inwards = new Vector3[count];
            var mins = new Vector3[count];
            var maxs = new Vector3[count];
            var crackLines = new (float offset, float from, float to)[count][];
            var crossLines = new (float offset, float from, float to)[count];
            var flakes = new (Vector3 at, float radius)[count][];
            for (var i = 0; i < count; i++)
            {
                BurrowLayout.BoulderFrame(i, out origins[i], out alongs[i], out inwards[i]);
                BurrowLayout.BoulderBox(i, out mins[i], out maxs[i]);
                var (_, _, hw, hh, depth, _, seed) = BurrowLayout.Boulders[i];
                var random = new System.Random(seed * 71 + 5);
                float R() => (float)random.NextDouble();
                var lines = new (float, float, float)[2 + (hw > 0.3f ? 1 : 0)];
                for (var k = 0; k < lines.Length; k++)
                {
                    var offset = Mathf.Lerp(-hh * 0.7f, hh * 0.7f, (k + 0.2f + R() * 0.6f) / lines.Length);
                    var from = Mathf.Lerp(-hw, hw * 0.2f, R());
                    lines[k] = (offset, from, from + Mathf.Lerp(0.5f, 1.4f, R()) * hw);
                }

                crackLines[i] = lines;
                var cf = Mathf.Lerp(-hw * 0.5f, hw * 0.5f, R());
                crossLines[i] = (cf, Mathf.Lerp(-hh, 0f, R()), Mathf.Lerp(0f, hh, R()));
                var spots = new (Vector3, float)[2 + (hw > 0.3f ? 1 : 0)];
                for (var k = 0; k < spots.Length; k++)
                    spots[k] = (new Vector3(Mathf.Lerp(-hw, hw, R()) * 0.7f, Mathf.Lerp(-hh * 0.4f, hh * 0.8f, R()), depth * 0.75f), Mathf.Lerp(0.04f, 0.09f, R()) * Mathf.Clamp(hw / 0.4f, 0.6f, 1.3f));
                flakes[i] = spots;
            }

            return BakeTexture("MadrigueraRocaBloques", BurrowLayout.BoulderAtlasWidth, BurrowLayout.BoulderAtlasHeight, (u, v) =>
            {
                var px = (int)(u * BurrowLayout.BoulderAtlasWidth);
                var py = (int)(v * BurrowLayout.BoulderAtlasHeight);
                var bx = px / (cell * BurrowLayout.BoulderBands);
                var by = py / (cell * BurrowLayout.BoulderAxes);
                var index = by * BurrowLayout.BoulderBlocksPerRow + bx;
                if (bx >= BurrowLayout.BoulderBlocksPerRow || index >= count)
                    return bands[2];
                var band = px / cell % BurrowLayout.BoulderBands;
                var axis = py / cell % BurrowLayout.BoulderAxes;
                var c1 = Mathf.Clamp01((px % cell - pad + 0.5f) / (cell - 2 * pad));
                var c2 = Mathf.Clamp01((py % cell - pad + 0.5f) / (cell - 2 * pad));
                var (_, _, hw, hh, _, _, seed) = BurrowLayout.Boulders[index];
                var min = mins[index];
                var max = maxs[index];
                // The local point this texel stands for (the projected axis takes the face it mostly sees).
                var p = axis switch
                {
                    0 => new Vector3(Mathf.Lerp(min.x, max.x, c1), Mathf.Lerp(min.y, max.y, c2), max.z * 0.8f),
                    1 => new Vector3(hw * 0.85f, Mathf.Lerp(min.y, max.y, c2), Mathf.Lerp(min.z, max.z, c1)),
                    2 => new Vector3(-hw * 0.85f, Mathf.Lerp(min.y, max.y, c2), Mathf.Lerp(min.z, max.z, c1)),
                    3 => new Vector3(Mathf.Lerp(min.x, max.x, c1), hh * 0.85f, Mathf.Lerp(min.z, max.z, c2)),
                    _ => new Vector3(Mathf.Lerp(min.x, max.x, c1), -hh * 0.85f, Mathf.Lerp(min.z, max.z, c2)),
                };
                var across = -p.x * sin + p.y * cos;
                var alongStrata = p.x * cos + p.y * sin;
                var colour = bands[band];
                // Veins along the strata: thin paler and darker streaks, a value step of 6-8 %.
                var vein = Mathf.Sin(across * 26f + 3f * Mathf.PerlinNoise(alongStrata * 2.2f + seed, p.z * 2f + seed * 0.3f));
                if (vein > 0.86f)
                    colour = Shade(colour, 1.08f);
                else if (vein < -0.93f)
                    colour = Shade(colour, 0.93f);
                // Flakes: a paler chipped patch, its lower rim inked (the step down into the rock).
                foreach (var (at, radius) in flakes[index])
                {
                    var d = axis == 0 ? new Vector2(p.x - at.x, p.y - at.y) : axis <= 2 ? new Vector2(p.z - at.z, p.y - at.y) : new Vector2(p.x - at.x, p.z - at.z);
                    var wobble = 1f + 0.25f * Mathf.Sin(Mathf.Atan2(d.y, d.x) * 3f + seed);
                    var r = d.magnitude / (radius * wobble);
                    if (r < 1f && band <= 2)
                        colour = Color.Lerp(colour, flake, 0.55f);
                    else if (r < 1.1f && d.y < 0f)
                        colour = Color.Lerp(colour, ink, 0.75f);
                }

                // Cracks: inked lines along the strata with a dark lip under them, and one shorter cross crack.
                var mossMask = Mathf.PerlinNoise(p.x * 3.1f + seed * 1.7f, p.y * 3.1f + p.z * 2.3f + seed);
                var inCrack = false;
                foreach (var (offset, from, to) in crackLines[index])
                {
                    if (alongStrata < from || alongStrata > to)
                        continue;
                    var wave = 0.025f * Mathf.Sin(alongStrata * 9f + offset * 13f) + 0.012f * Mathf.Sin(alongStrata * 23f + seed);
                    var dist = across - offset - wave;
                    var taper = Mathf.Clamp01(Mathf.Min(alongStrata - from, to - alongStrata) / 0.08f);
                    if (Mathf.Abs(dist) < 0.0045f * (0.4f + taper))
                    {
                        colour = ink;
                        inCrack = true;
                    }
                    else if (dist < 0f && dist > -0.016f * taper)
                    {
                        colour = Color.Lerp(colour, crackColour, 0.6f);
                        inCrack = true;
                    }
                }

                var (crossAt, crossFrom, crossTo) = crossLines[index];
                var crossDist = p.x - crossAt - 0.3f * (p.y - crossFrom) - 0.015f * Mathf.Sin(p.y * 17f + seed);
                if (p.y > crossFrom && p.y < crossTo && Mathf.Abs(crossDist) < 0.004f)
                {
                    colour = ink;
                    inCrack = true;
                }

                // Moss, scarce: on the lit cells of the upper half (the ledges and the ridge), and deep in some cracks.
                var upper = Mathf.InverseLerp(-0.1f * hh, 0.7f * hh, p.y);
                if (band <= 1 && axis != 4 && mossMask * (0.6f + 0.5f * upper) > 0.68f)
                    colour = band == 0 ? moss : mossShade;
                else if (inCrack && p.y > 0f && mossMask > 0.6f)
                    colour = mossShade;
                // Mica, as on the face.
                if (Hash(Mathf.Floor(p.x * 140f + p.z * 70f), Mathf.Floor(p.y * 140f + seed)) > 0.988f)
                    colour = Shade(colour, 1.22f);
                var world = BurrowLayout.Centre + origins[index] + alongs[index] * p.x + Vector3.up * p.y + inwards[index] * p.z;
                // Contact shade at the floor, as on the face.
                var shade = 1f - 0.12f * Mathf.Clamp01((0.2f - world.y) / 0.2f);
                return Shade(colour * BakedLightAt(world, lights) / AverageBakedLight, shade);
            }, TextureWrapMode.Clamp);
        }

        // ---------------- interior grade ----------------

        private static void BurrowGrade(Transform dressed)
        {
            var c = BurrowLayout.Centre;
            var volume = LocalVolume(dressed, "ZonaMadriguera", c + Vector3.up * 1.6f, new Vector3(5.4f * BurrowLayout.Plan, 3.2f, 5.4f * BurrowLayout.Plan), Profile(BurrowLayout.DoorExit ? "PP_ZonaMadrigueraPuerta" : "PP_ZonaMadriguera", p =>

            {
                var adjust = p.Add<ColorAdjustments>(true);
                // Hobbit pass: earth inside. Sienna shadows (not plum), honey lights, a little less saturation than the forest;
                // the global violet lift of the shadows is cancelled here, the cool notes come only from the hatch and the window.
                // Door layout (Bryan 2026-12-01): darker, so the light sources and the paintings stand out.
                adjust.postExposure.Override(BurrowLayout.DoorExit ? -0.3f : 0.1f);
                adjust.colorFilter.Override(new Color(1f, 1f, 0.99f));
                // Carved rock pass (2026-11-30): a little more contrast and colour, so the rock's planes read as drawn.
                adjust.saturation.Override(14f);
                adjust.contrast.Override(30f);
                var split = p.Add<SplitToning>(true);
                split.shadows.Override(new Color(0.5f, 0.5f, 0.5f));
                split.highlights.Override(new Color(0.98f, 0.92f, 0.82f));
                split.balance.Override(0f);
                var smh = p.Add<ShadowsMidtonesHighlights>(true);
                smh.shadows.Override(new Vector4(1f, 0.99f, 1f, -0.1f));
                smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
                var bloom = p.Add<Bloom>(true);
                bloom.threshold.Override(BurrowLayout.DoorExit ? 0.95f : 1.15f);
                bloom.intensity.Override(BurrowLayout.DoorExit ? 0.85f : 0.5f);
                bloom.scatter.Override(0.62f);
                var vignette = p.Add<Vignette>(true);
                vignette.color.Override(new Color(0.24f, 0.14f, 0.1f));
                vignette.intensity.Override(BurrowLayout.DoorExit ? 0.55f : 0.48f);
                vignette.smoothness.Override(0.45f);
            }));
            // Short blend on purpose: climbing out of the hatch is a cut back to the violet dusk.
            volume.blendDistance = 0.6f;
            // On the Default layer: the cameras' volume mask is Default only, so a zone on Ignore Raycast never applies.
            volume.gameObject.layer = 0;
        }
    }
}
