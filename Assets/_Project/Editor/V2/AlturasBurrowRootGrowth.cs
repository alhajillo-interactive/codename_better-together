// V2 editor tool: how the root-and-earth burrow's roots grow (Bryan, 2026-11-30, reference
// Docs/v2/escenario/referencias/madriguera-raices-ref4-maraña): a tangle, not columns. A few mother roots cross the wall in every
// direction (diagonals, near-horizontals, one rising from the floor), out of the vault, the bay's edges and the earth; each sheds
// branches of the next thickness (mother, branch, small root, rootlet), and every root that meets one already laid either
// arches over it (where the collision envelope leaves room) or dives under it into the earth, so roots stand in front of roots
// with dark gaps between. The bark's furrows, twist and burls are geometry (PaintTube), and fine rootlets hang straight down in
// front of everything. Visual only: every root's front is clamped by RootFront (collision envelope, props, masses, stations).
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    internal static partial class AlturasDressing
    {
        // ------------------------------------------------------------------ the depth field of the roots already laid

        /// <summary>Cell of the field (metres, wall frame s and y) that remembers how far into the room the roots laid so far stand.</summary>
        private const float FieldCell = 0.02f;
        private static float[] _fieldFront;
        private static int[] _fieldOwner;
        private static int _fieldCols, _fieldRows;
        private static float _fieldS0;

        private static void FieldReset(SculptGrid g)
        {
            _fieldS0 = g.S0;
            _fieldCols = Mathf.CeilToInt((g.S1 - g.S0) / FieldCell) + 1;
            _fieldRows = Mathf.CeilToInt((BurrowLayout.WallTop + 0.2f) / FieldCell) + 1;
            _fieldFront = new float[_fieldCols * _fieldRows];
            _fieldOwner = new int[_fieldCols * _fieldRows];
            for (var i = 0; i < _fieldFront.Length; i++)
            {
                _fieldFront[i] = float.MinValue;
                _fieldOwner[i] = -1;
            }
        }

        /// <summary>The frontmost root already laid within reach of (s, y), ignoring the root itself and its parent.</summary>
        private static float FieldTop(float s, float y, float reach, int self, int parent)
        {
            var best = float.MinValue;
            var i0 = Mathf.Max(0, Mathf.FloorToInt((s - reach - _fieldS0) / FieldCell));
            var i1 = Mathf.Min(_fieldCols - 1, Mathf.CeilToInt((s + reach - _fieldS0) / FieldCell));
            var j0 = Mathf.Max(0, Mathf.FloorToInt((y - reach) / FieldCell));
            var j1 = Mathf.Min(_fieldRows - 1, Mathf.CeilToInt((y + reach) / FieldCell));
            for (var j = j0; j <= j1; j++)
            for (var i = i0; i <= i1; i++)
            {
                var k = j * _fieldCols + i;
                var owner = _fieldOwner[k];
                if (owner < 0 || owner == self || owner == parent)
                    continue;
                var ds = _fieldS0 + i * FieldCell - s;
                var dy = j * FieldCell - y;
                if (ds * ds + dy * dy <= reach * reach && _fieldFront[k] > best)
                    best = _fieldFront[k];
            }

            return best;
        }

        private static void FieldStamp(float s, float y, float centre, float radius, int id)
        {
            var i0 = Mathf.Max(0, Mathf.FloorToInt((s - radius - _fieldS0) / FieldCell));
            var i1 = Mathf.Min(_fieldCols - 1, Mathf.CeilToInt((s + radius - _fieldS0) / FieldCell));
            var j0 = Mathf.Max(0, Mathf.FloorToInt((y - radius) / FieldCell));
            var j1 = Mathf.Min(_fieldRows - 1, Mathf.CeilToInt((y + radius) / FieldCell));
            for (var j = j0; j <= j1; j++)
            for (var i = i0; i <= i1; i++)
            {
                var ds = _fieldS0 + i * FieldCell - s;
                var dy = j * FieldCell - y;
                var d2 = (ds * ds + dy * dy) / (radius * radius);
                if (d2 > 1f)
                    continue;
                var k = j * _fieldCols + i;
                var front = centre + radius * Mathf.Sqrt(1f - d2);
                if (front > _fieldFront[k])
                {
                    _fieldFront[k] = front;
                    _fieldOwner[k] = id;
                }
            }
        }

        // ------------------------------------------------------------------ the design

        /// <summary>A root waiting to grow down the wall: where and how it starts, and who it leaves.</summary>
        private sealed class Sprout
        {
            public RootTube Tube;
            public int Parent = -1;
            public float S, Y, Heading, Aim, Radius, Length, StartCentre, ParentRadius;
            public int Level, Seed;
            /// <summary>Comes out of the earth (the bay's edge or the floor) instead of off a parent or over the eaves.</summary>
            public bool Emerge;
            /// <summary>A mother's guide (s, y): it steers through these points and ends at the last.</summary>
            public List<Vector2> Path;
        }

        /// <summary>The earth's front (metres from the wall's profile) at s and y, as EarthWall lays it before the roots.</summary>
        private static float EarthFront(SculptGrid g, float s, float y) => BurrowRock.Fit(g, s, y, EarthRelief(s, y, out _, out _));

        /// <summary>A guide point drawn in the scene (world): on the wall at s and y, 12 cm in front of its profile.</summary>
        internal static Vector3 GuideWorld(float s, float y) => WallPoint(s, y, 0.12f) + BurrowLayout.Centre;

        // ------------------------------------------------------------------ the old wall's modelled stones, in the earth

        /// <summary>Layer of the temporary probes the field reads the stones from (removed once the bays are built).</summary>
        private const int StoneLayer = 29;
        /// <summary>Owner id of the stones in the depth field (never a root's id).</summary>
        private const int StoneOwner = 1 << 20;
        private static readonly List<GameObject> _stoneProbes = new();

        /// <summary>
        /// The old wall's 3D rocks (BurrowLayout.Boulders, the same facets and painted atlas), brought forward out of the earth
        /// so they show in the root bays (Bryan, 2026-12-01: "que tenga estas piedras modeladas"): each as far as the collision
        /// allows (3 cm behind it under 1.4 m), a moss cushion on its top. The roots read them from the depth field and climb
        /// over them, and the earth darkens round them, so stone, earth and roots melt into one wall.
        /// </summary>
        private static void RootStones(Transform root, (Vector3 at, float radius, Color tint)[] lights)
        {
            _stoneProbes.Clear();
            var c = BurrowLayout.Centre;
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/V2/M2_MadrigueraRocaBloquePintada.mat");
            var mossMat = SculptMat("MadrigueraMusgoRaiz", "#2E5A3A", "#9BC24A");
            var moss = new MeshBuilder();
            var keep = BurrowLayout.FloorKeepClear();
            var hits = new RaycastHit[16];
            var seed = 7000;
            for (var i = 0; i < BurrowLayout.Boulders.Length; i++)
            {
                if (!BurrowRoots.Covers(BurrowLayout.RockAngle(BurrowLayout.Boulders[i].s)) || mat == null)
                    continue;
                var mesh = BurrowLayout.BoulderMesh(i, $"Madriguera_PiedraRaiz{i}");
                var vertices = mesh.vertices;
                // As far forward as the collision allows.
                var shift = 0.24f;
                for (var k = 0; k < vertices.Length; k += 2)
                {
                    var w = vertices[k] + c;
                    if (w.y > 1.4f)
                        continue;
                    var angle = Mathf.Atan2(vertices[k].z, vertices[k].x) * Mathf.Rad2Deg;
                    var wall = BurrowRock.WallColliderRadius(angle, Mathf.Max(w.y, 0.05f), hits);
                    if (wall > 99f)
                        continue;
                    shift = Mathf.Min(shift, new Vector2(vertices[k].x, vertices[k].z).magnitude - wall - 0.03f);
                }

                shift = Mathf.Max(0f, shift);
                for (var k = 0; k < vertices.Length; k++)
                {
                    var flat = new Vector3(vertices[k].x, 0f, vertices[k].z).normalized;
                    vertices[k] -= flat * shift;
                }

                mesh.vertices = vertices;
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                var go = S.Spawn(root, "PiedraRaiz", mesh, mat, c, Quaternion.identity, 1f);
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                var probe = new GameObject("SondaPiedra") { layer = StoneLayer };
                probe.transform.position = c;
                probe.AddComponent<MeshCollider>().sharedMesh = mesh;
                _stoneProbes.Add(probe);

                // Moss on its top: on the highest point of its front half, never into a station's way round.
                var top = Vector3.zero;
                var best = float.MinValue;
                foreach (var v in vertices)
                {
                    var flat = new Vector2(v.x, v.z).magnitude;
                    var score = v.y - 0.3f * flat;
                    if (score > best)
                    {
                        best = score;
                        top = v;
                    }
                }

                var topAngle = Mathf.Atan2(top.z, top.x) * Mathf.Rad2Deg;
                WallFrame(topAngle, out var along, out var inward);
                var foot = top - inward * 0.06f + Vector3.down * 0.01f;
                if (top.y + c.y > 2.3f || InKeepClear(top + c + inward * 0.05f, keep))
                    continue;
                Cushion(moss, foot, along, inward, Next(new System.Random(seed), 0.2f, 0.32f), 0.04f, 0.05f, 1.6f, seed++, BurrowLayout.RockLight, lights);
            }

            if (moss.Vertices.Count > 0)
                Painted(S.Spawn(root, "MusgoPiedras", PlantMeshFactory.Save(moss.ToMesh("Madriguera_MusgoPiedras")), mossMat, c, Quaternion.identity, 1f));
            Physics.SyncTransforms();
        }

        /// <summary>Lays the stones into the depth field of the bay being built: the roots climb over them, the earth shades round them.</summary>
        private static void StampStones()
        {
            if (_stoneProbes.Count == 0)
                return;
            for (var j = 0; j < _fieldRows; j++)
            for (var i = 0; i < _fieldCols; i++)
            {
                var s = _fieldS0 + i * FieldCell;
                var y = j * FieldCell;
                var angle = BurrowLayout.RockAngle(s);
                var a = angle * Mathf.Deg2Rad;
                var origin = BurrowLayout.At(1.5f, angle, y);
                if (!Physics.Raycast(origin, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), out var hit, 4f, 1 << StoneLayer, QueryTriggerInteraction.Ignore))
                    continue;
                var front = BurrowLayout.WallRadius(y) - (1.5f + hit.distance);
                var k = j * _fieldCols + i;
                if (front > _fieldFront[k])
                {
                    _fieldFront[k] = front;
                    _fieldOwner[k] = StoneOwner;
                }
            }
        }

        private static void RemoveStoneProbes()
        {
            foreach (var probe in _stoneProbes)
                if (probe != null)
                    Object.DestroyImmediate(probe);
            _stoneProbes.Clear();
            Physics.SyncTransforms();
        }

        // ------------------------------------------------------------------ depth: what stands in front of what

        /// <summary>The direction the raking light comes from, in the wall's frame (s, y).</summary>
        private static Vector2 LightOnWall => new Vector2(BurrowLayout.RockLight.x, BurrowLayout.RockLight.y).normalized;

        /// <summary>
        /// The shade of a point of a root (wall frame s, y and its depth d): darker where another root stands in front of it or
        /// between it and the light (a cast shadow on the root behind), and by its layer: the roots off the earth lighter, the
        /// sunk ones darker, so the tangle reads in depth. Out: 0..1 shadow and a brightness factor.
        /// </summary>
        private static float RootShade(float s, float y, float d, float layer, int self, int parent, out float bright)
        {
            bright = Mathf.Lerp(0.9f, 1.18f, Mathf.Clamp01(layer));
            if (_fieldFront == null)
                return 0f;
            var light = LightOnWall;
            var occ = Mathf.Max(FieldTop(s, y, 0.012f, self, parent), FieldTop(s + light.x * 0.06f, y + light.y * 0.06f, 0.025f, self, parent) - 0.02f);
            return Mathf.SmoothStep(0f, 1f, (occ - d - 0.006f) / 0.05f);
        }

        /// <summary>The shadow the roots cast on the earth and the rock behind them (field cells), for EarthMap.</summary>
        private static float[] _earthShade;

        private static void BakeEarthShade(SculptGrid g)
        {
            _earthShade = new float[_fieldFront.Length];
            var light = LightOnWall;
            for (var j = 0; j < _fieldRows; j++)
            for (var i = 0; i < _fieldCols; i++)
            {
                var s = _fieldS0 + i * FieldCell;
                var y = j * FieldCell;
                if (y > BurrowLayout.WallTop)
                    continue;
                var e = EarthFront(g, s, y);
                var near = FieldTop(s, y, 0.05f, -2, -2) - 0.05f;
                var cast = FieldTop(s + light.x * 0.09f, y + light.y * 0.09f, 0.045f, -2, -2) - 0.02f;
                _earthShade[j * _fieldCols + i] = Mathf.Clamp01((Mathf.Max(near, cast) - e) / 0.12f);
            }
        }

        private static float EarthShadeAt(float s, float y)
        {
            if (_earthShade == null)
                return 0f;
            var i = Mathf.Clamp(Mathf.RoundToInt((s - _fieldS0) / FieldCell), 0, _fieldCols - 1);
            var j = Mathf.Clamp(Mathf.RoundToInt(y / FieldCell), 0, _fieldRows - 1);
            return _earthShade[j * _fieldCols + i];
        }

        /// <summary>
        /// The bay's roots. Three mothers come out of the knot in the vault, run across the ceiling shedding branches, round the
        /// eaves and cross the wall in long diagonals; four more come out of the earth (the bay's edges and the floor) and cross
        /// them nearly level or rising. Each grows its whole family before the next starts, so later families lie over or
        /// weave under the earlier ones. A fan of thinner roots spreads from the knot across the vault.
        /// </summary>
        private static void DesignRoots(SculptGrid g, int bay, System.Random random, List<RootTube> roots)
        {
            _hairs.Clear();
            _births.Clear();
            _feet.Clear();
            FieldReset(g);
            StampStones();
            var (from, to) = BurrowRoots.Bays[bay];
            var length = g.S1 - g.S0;
            var knot = BurrowRoots.MidAngle(bay);

            // ---- the mothers, along Bryan's guides (BurrowRootGuides, window GnoMore/V2/Raíces de la madriguera), in their order ----
            var guides = BurrowRootGuides.Load().Guides.FindAll(x => x.Bay == bay);
            var vaultIndex = 0;
            var pending = new Queue<Sprout>();
            for (var i = 0; i < guides.Count; i++)
            {
                var guide = guides[i];
                if (guide.Points.Count < 2)
                    continue;
                var path = new List<Vector2>();
                foreach (var q in guide.Points)
                    path.Add(new Vector2(Mathf.Lerp(g.S0 + 0.06f, g.S1 - 0.06f, q.x), Mathf.Clamp(q.y, 0f, BurrowLayout.WallTop - 0.06f)));
                path = Wavy(path, random, guide.Radius);
                var run = 0f;
                for (var k = 1; k < path.Count; k++)
                    run += Vector2.Distance(path[k], path[k - 1]);
                var top = guide.Radius;
                RootTube tube = null;
                var start = path[0];
                if (guide.FromVault)
                {
                    // Across the vault from the knot to the eave above its first point, shedding branches, then down the wall.
                    var s = start.x;
                    start = new Vector2(s, BurrowLayout.WallTop - 0.06f);
                    tube = new RootTube { Tone = random.Next(WoodTones.Length), Sides = SidesFor(top) };
                    var knotAngle = knot + (vaultIndex - 1) * 5f;
                    var wallAngle = BurrowLayout.RockAngle(s);
                    var eaveFront = RootFront(g, s, BurrowLayout.WallTop - 0.04f, DesignFront(BurrowLayout.WallTop - 0.04f, top), top);
                    var eaveRadius = BurrowLayout.WallRadius(BurrowLayout.WallTop) - (eaveFront - top);
                    const int across = 24;
                    var nextBranch = random.Next(3, 7);
                    var side = random.NextDouble() < 0.5 ? -1f : 1f;
                    for (var k = 0; k <= across; k++)
                    {
                        var t = k / (float)across;
                        var r = Mathf.Lerp(BurrowRoots.KnotRadius + 0.06f * (vaultIndex % 2), eaveRadius, t);
                        var angle = Mathf.LerpAngle(knotAngle, wallAngle, Mathf.SmoothStep(0f, 1f, Mathf.Pow(t, 0.8f))) + 1.6f * Mathf.Sin(t * 7f + i * 1.7f) * Mathf.Sin(t * Mathf.PI);
                        var radius = Mathf.Lerp(Mathf.Max(top * 1.4f, 0.16f), top, t) * Knobs(t * 3.5f, i);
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

                    vaultIndex++;
                }

                var first = path.Count > 1 ? path[1] - start : Vector2.down;
                var heading = Mathf.Atan2(first.x, -first.y);
                pending.Enqueue(new Sprout
                {
                    Tube = tube, S = start.x, Y = start.y, Heading = heading, Aim = heading, Radius = top, Length = run * 1.3f + 0.3f, Level = 0, Seed = i * 31 + 7,
                    Emerge = !guide.FromVault, Path = path,
                });
                while (pending.Count > 0)
                    GrowWallRoot(g, roots, pending.Dequeue(), pending, random);
            }

            // More roots out of the knot, fanning across the vault, each with its own branches.
            var fan = 4;
            for (var k = 0; k < fan; k++)
            {
                var angle = knot + Next(random, -12f, 12f);
                var target = Mathf.Lerp(from + 4f, to - 4f, (k + Next(random, 0.2f, 0.8f)) / fan);
                var phi = Mathf.Clamp(Mathf.DeltaAngle(angle, target) * 0.05f, -0.8f, 0.8f);
                VaultBranch(roots, BurrowRoots.KnotRadius + 0.12f, angle, phi, Next(random, 0.06f, 0.095f), 1, Next(random, 1.8f, 3f), random, from, to, 900 + k);
            }
        }

        private static int SidesFor(float radius) => radius > 0.09f ? 12 : radius > 0.05f ? 9 : radius > 0.025f ? 6 : radius > 0.012f ? 5 : 4;

        /// <summary>
        /// A guide made sinuous: resampled every 8 cm and pushed sideways by two waves (its own wavelength 0.7-1.4 m and
        /// amplitude, scaled with the root's thickness, a second faster wave on top), fading at both ends so it still starts and
        /// ends where Bryan put it.
        /// </summary>
        private static List<Vector2> Wavy(List<Vector2> path, System.Random random, float radius)
        {
            var dense = new List<Vector2>();
            for (var k = 1; k < path.Count; k++)
            {
                var steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(path[k - 1], path[k]) / 0.08f));
                for (var i = 0; i < steps; i++)
                    dense.Add(Vector2.Lerp(path[k - 1], path[k], i / (float)steps));
            }

            dense.Add(path[^1]);
            var total = 0f;
            for (var k = 1; k < dense.Count; k++)
                total += Vector2.Distance(dense[k - 1], dense[k]);
            var waveLength = Next(random, 0.7f, 1.4f);
            var amplitude = Next(random, 0.07f, 0.13f) + radius * 0.5f;
            var phase = Next(random, 0f, 6.28f);
            var fast = Next(random, 0.25f, 0.45f);
            var result = new List<Vector2>(dense.Count);
            var along = 0f;
            for (var k = 0; k < dense.Count; k++)
            {
                if (k > 0)
                    along += Vector2.Distance(dense[k - 1], dense[k]);
                var tangent = (dense[Mathf.Min(k + 1, dense.Count - 1)] - dense[Mathf.Max(k - 1, 0)]).normalized;
                var normal = new Vector2(-tangent.y, tangent.x);
                var fade = Mathf.SmoothStep(0f, 1f, Mathf.Min(along, total - along) / 0.35f);
                var wave = Mathf.Sin(along / waveLength * Mathf.PI * 2f + phase) + 0.35f * Mathf.Sin(along / (waveLength * fast) * Mathf.PI * 2f + phase * 2.3f);
                var p = dense[k] + normal * (wave * amplitude * fade);
                p.y = Mathf.Clamp(p.y, 0f, BurrowLayout.WallTop - 0.06f);
                result.Add(p);
            }

            return result;
        }

        /// <summary>How far a root lifts off the earth here (metres): a slow wave of its own, bigger on the thick roots; RootFront clamps it.</summary>
        private static float DepthWave(float travelled, int seed, int level, float radius)
        {
            if (level > 1)
                return 0f;
            var length = 0.8f + 0.5f * Mathf.Repeat(seed * 0.618f, 1f);
            var wave = 0.5f + 0.5f * Mathf.Sin(travelled / length * Mathf.PI * 2f + seed * 1.37f);
            return wave * (level == 0 ? 0.6f : 0.35f) * radius + 0.02f * Mathf.PerlinNoise(travelled * 2.1f, seed * 0.17f);
        }

        /// <summary>How far a root of a level runs before it ends in a tip.</summary>
        private static float LevelLength(int level, System.Random random) =>
            level <= 1 ? Next(random, 0.8f, 1.6f) : level == 2 ? Next(random, 0.35f, 0.8f) : Next(random, 0.14f, 0.34f);

        /// <summary>
        /// Grows one root across the wall from its sprout: wandering about its course (the mothers keep theirs, the finer the
        /// more gravity bends them down), shedding children of the next level (queued, grown after it), then laid in depth:
        /// lying on the earth, arching over the roots already laid where there is room, diving under them into the earth where
        /// there is not, sinking into the earth at the bay's edges and at the end of a thick branch, a point at a thin one's tip.
        /// </summary>
        private static void GrowWallRoot(SculptGrid g, List<RootTube> roots, Sprout sp, Queue<Sprout> pending, System.Random random)
        {
            var tube = sp.Tube ?? new RootTube { Tone = random.Next(WoodTones.Length), Sides = SidesFor(sp.Radius) };
            var id = roots.Count;
            roots.Add(tube);
            tube.Id = id;
            tube.ParentId = sp.Parent;
            tube.Level = sp.Level;
            tube.WallStart = tube.Spine.Count;
            var level = sp.Level;
            var step = level == 0 ? 0.035f : level == 1 ? 0.03f : 0.022f;
            var s = sp.S;
            var y = sp.Y;
            var heading = sp.Heading;
            var r0 = sp.Radius;
            var travelled = 0f;
            var nextBranch = Next(random, 0.15f, 0.3f) * (level == 0 ? 1.3f : 1f);
            var children = 0;
            var maxChildren = level == 0 ? 3 : level == 1 ? 2 : 1;
            var side = random.NextDouble() < 0.5 ? -1f : 1f;
            var curl = random.NextDouble() < 0.5 ? -1f : 1f;
            var bornClear = 2.5f * sp.ParentRadius + 0.04f;
            var ss = new List<float>();
            var ys = new List<float>();
            var radii = new List<float>();
            var lying = new List<float>();
            var peak = new List<float>();
            var under = new List<float>();
            var births = new List<(int index, float heading, float radius, float length, int level)>();
            var exit = false;
            var pathIndex = 1;
            var byLength = false;

            for (var n = 0; n < 500; n++)
            {
                var foot = sp.Path == null && level <= 1 && y < 0.22f && Mathf.Cos(heading) > 0.3f;
                heading += (Mathf.PerlinNoise(travelled * (1.6f + level * 0.6f) + sp.Seed * 3.7f, sp.Seed * 0.31f) - 0.5f) * (0.14f + 0.09f * level);
                if (sp.Path != null)
                {
                    // A guided mother steers through its guide's points, with a little wander, and ends at the last.
                    var target = sp.Path[pathIndex];
                    if ((target - new Vector2(s, y)).magnitude < 0.06f)
                    {
                        pathIndex++;
                        if (pathIndex >= sp.Path.Count)
                        {
                            byLength = true;
                            break;
                        }

                        target = sp.Path[pathIndex];
                    }

                    var want = Mathf.Atan2(target.x - s, -(target.y - y));
                    heading += Mathf.DeltaAngle(heading * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad * 0.22f;
                }
                // The mothers keep their course in long calm lines; the finer a root, the more gravity bends it down.
                else
                    heading = level == 0 ? Mathf.Lerp(heading, sp.Aim, 0.05f) : Mathf.Lerp(heading, 0f, 0.006f * level);
                if (foot)
                    heading = Mathf.Lerp(heading, curl * 1.3f, 0.2f);
                var f = Mathf.Clamp01(travelled / sp.Length);
                float radius;
                if (level == 0)
                    radius = r0 * Mathf.Lerp(1f, 0.7f, f);
                else
                    radius = r0 * (f < 0.7f ? Mathf.Lerp(1f, 0.7f, f / 0.7f) : Mathf.Lerp(0.7f, 0.2f, (f - 0.7f) / 0.3f));
                radius *= Knobs(travelled * 2.2f, sp.Seed);
                if (r0 > 0.03f)
                    radius *= 1f - 0.16f * Mathf.Pow(Mathf.Sin(travelled / 0.32f * Mathf.PI), 2f);
                // A branch flares where it leaves its parent, so the joint reads as one piece of wood.
                if (sp.Parent >= 0)
                    radius *= 1f + 0.35f * Mathf.Exp(-travelled / (0.04f + 0.6f * r0));
                if (foot)
                    radius *= Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(y / 0.22f));

                // ---- its depth here: lying on the earth, over the roots already laid, or under them ----
                var depthY = Mathf.Max(y, 0f);
                var earth = EarthFront(g, s, depthY);
                var exposed = level == 0 ? 0.62f : level == 1 ? 0.72f : 0.82f;
                var lie = earth + radius * (2f * exposed - 1f);
                // In depth too: it lifts off the earth and sinks back into it in a slow wave of its own (Bryan: curves in X, Y and Z).
                lie += DepthWave(travelled, sp.Seed, level, radius);
                var over = travelled > bornClear ? FieldTop(s, depthY, radius * 1.05f + 0.012f, id, sp.Parent) : float.MinValue;
                var up = lie;
                var down = float.MaxValue;
                if (over > earth + 0.01f)
                {
                    var above = over + radius * 0.92f;
                    var room = g.EnvelopeAt(s, depthY) - 0.02f - radius;
                    if (above <= room + 0.02f)
                        up = Mathf.Max(lie, above);
                    else
                        down = earth - radius * 0.6f;
                }

                ss.Add(s);
                ys.Add(foot ? Mathf.Max(y, -radius * 0.6f) : y);
                radii.Add(radius);
                lying.Add(lie);
                peak.Add(up);
                under.Add(down);

                // Children: one long that keeps near its course, one short that leaves wider, never two births within 30 cm.
                if (level < FinestLevel && children < maxChildren && travelled >= nextBranch && y > 0.12f && y < BurrowLayout.WallTop - 0.12f && f < 0.85f)
                {
                    side = random.NextDouble() < 0.7 ? -side : side;
                    var longOne = children % 2 == 0;
                    var child = radius * (longOne ? Next(random, 0.5f, 0.66f) : Next(random, 0.36f, 0.48f));
                    var zone = BurrowRoots.Zone(s);
                    var spaced = true;
                    foreach (var b in _births)
                        spaced &= (b - new Vector2(s, y)).sqrMagnitude > 0.3f * 0.3f;
                    if (spaced && child >= 0.01f && level + 1 <= (zone == 2 ? 3 : 2))
                    {
                        var angle = longOne ? Next(random, 0.35f, 0.6f) : Next(random, 0.7f, 1.15f);
                        var run = LevelLength(level + 1, random) * (longOne ? Next(random, 1.0f, 1.4f) : Next(random, 0.5f, 0.75f));
                        _births.Add(new Vector2(s, y));
                        births.Add((ss.Count - 1, heading + side * angle, child, run, level + 1));
                        children++;
                        // Leonardo's rule: the parent keeps the rest of its section.
                        r0 *= Mathf.Sqrt(1f - 0.35f * (child / radius) * (child / radius));
                    }

                    nextBranch = travelled + Next(random, 0.16f, 0.34f) * (level == 0 ? 1.4f : level == 1 ? 1f : 0.7f);
                }

                s += Mathf.Sin(heading) * step;
                y -= (foot ? Mathf.Max(Mathf.Cos(heading), 0.4f) : Mathf.Cos(heading)) * step;
                travelled += step;
                if (travelled >= sp.Length)
                {
                    byLength = true;
                    break;
                }

                if (s < g.S0 + 0.05f || s > g.S1 - 0.05f || y > BurrowLayout.WallTop - 0.05f)
                {
                    exit = true;
                    break;
                }

                if (y < -radius * 0.6f)
                    break;
            }

            var count = ss.Count;
            if (count < 2)
            {
                roots.RemoveAt(roots.Count - 1);
                return;
            }

            // ---- shaping the depth: arches ramp up before what they cross, dives ramp down, then a soft relaxation ----
            var centres = new float[count];
            for (var i = 0; i < count; i++)
                centres[i] = peak[i];
            var rise = 0.5f * step;
            for (var i = 1; i < count; i++)
                centres[i] = Mathf.Max(centres[i], centres[i - 1] - rise);
            for (var i = count - 2; i >= 0; i--)
                centres[i] = Mathf.Max(centres[i], centres[i + 1] - rise);
            for (var i = 0; i < count; i++)
                centres[i] = Mathf.Max(lying[i], Mathf.Min(centres[i], under[i]));
            var sink = 1.1f * step;
            for (var i = 1; i < count; i++)
                centres[i] = Mathf.Min(centres[i], centres[i - 1] + sink);
            for (var i = count - 2; i >= 0; i--)
                centres[i] = Mathf.Min(centres[i], centres[i + 1] + sink);
            // Where it comes out of the earth, off its parent, and where it goes back in.
            var startLength = sp.Emerge ? 0.3f : sp.Parent >= 0 ? bornClear : 0f;
            var endLength = exit || (byLength && r0 > 0.015f) ? 0.12f + 2f * r0 : 0f;
            for (var i = 0; i < count; i++)
            {
                var along = i * step;
                var fromEnd = (count - 1 - i) * step;
                var earthBack = EarthFront(g, ss[i], Mathf.Max(ys[i], 0f)) - radii[i] * 1.05f;
                if (along < startLength)
                {
                    var start = sp.Emerge ? earthBack : sp.StartCentre;
                    centres[i] = Mathf.Lerp(start, centres[i], Mathf.SmoothStep(0f, 1f, along / startLength));
                }

                if (fromEnd < endLength)
                    centres[i] = Mathf.Lerp(earthBack, centres[i], Mathf.SmoothStep(0f, 1f, fromEnd / endLength));
            }

            for (var pass = 0; pass < 2; pass++)
            for (var i = 1; i < count - 1; i++)
                centres[i] = 0.25f * centres[i - 1] + 0.5f * centres[i] + 0.25f * centres[i + 1];

            // The thin tip: a point.
            if (byLength && r0 <= 0.015f)
            {
                var span = Mathf.Min(5, count - 1);
                for (var k = 0; k < span; k++)
                    radii[count - 1 - k] = Mathf.Lerp(0.004f, radii[count - 1 - k], k / (float)span);
                if (level >= 2 && BurrowRoots.Zone(ss[count - 1]) >= 1)
                    Hairs(ss[count - 1], ys[count - 1], heading, Next(random, 0.06f, 0.12f), BurrowRoots.Zone(ss[count - 1]) == 2 ? 2 : 1, random);
            }

            // ---- laid: never past the collision envelope, the props' patches, the masses or a station's way round ----
            for (var i = 0; i < count; i++)
            {
                var depthY = Mathf.Max(ys[i], 0f);
                // 1.2 cm of margin under 1.45 m: the straight segments between the rings drawn must not cut a bend's corner past it.
                var centre = RootFront(g, ss[i], depthY, centres[i] + radii[i], radii[i]) - radii[i] - (depthY < 1.45f ? 0.012f : 0f);
                centres[i] = centre;
                FieldStamp(ss[i], depthY, centre, radii[i], id);
                // Performance (build 2026-12-01: the roots cost 2-5 ms GPU): every other ring is drawn, the field keeps them all.
                if (i % 2 == 1 && i != count - 1)
                    continue;
                var p = WallPoint(ss[i], Mathf.Max(ys[i], -0.1f), centre);
                p.y = ys[i];
                tube.Spine.Add(p);
                tube.Radii.Add(radii[i]);
                tube.Wall.Add(new Vector4(ss[i], ys[i], centre, radii[i]));
            }

            if (level == 0 && ys[count - 1] < 0.1f)
                _feet.Add(ss[count - 1]);
            Smooth(tube, level == 0 ? 2 : 1);

            foreach (var (index, childHeading, childRadius, run, childLevel) in births)
                pending.Enqueue(new Sprout
                {
                    S = ss[index], Y = ys[index], Heading = childHeading, Aim = childHeading, Radius = childRadius, Length = run, Level = childLevel, Parent = id,
                    StartCentre = centres[index], ParentRadius = radii[index], Seed = sp.Seed * 7 + index,
                });
        }

        // ------------------------------------------------------------------ rootlets hanging off the wall roots

        /// <summary>
        /// Bundles of hair-fine rootlets hanging nearly straight from the bellies of the mothers and branches where they run
        /// level or diagonal, in front of everything below them (they hang off the front of the field), never under 0.3 m.
        /// </summary>
        private static void WallRootlets(MeshBuilder into, SculptGrid g, List<RootTube> roots, System.Random random, (Vector3 at, float radius, Color tint)[] lights)
        {
            var hair = new RootTube { Tone = 1, Sides = 4 };
            var spots = 0;
            foreach (var tube in roots)
            {
                if (tube.Level > 1 || tube.Wall.Count < 12)
                    continue;
                var next = Next(random, 0.2f, 0.6f);
                var travelled = 0f;
                for (var k = 1; k < tube.Wall.Count && spots < 10; k++)
                {
                    var w = tube.Wall[k];
                    var d = new Vector2(w.x - tube.Wall[k - 1].x, w.y - tube.Wall[k - 1].y);
                    travelled += d.magnitude;
                    if (travelled < next)
                        continue;
                    next = travelled + Next(random, 0.35f, 0.8f);
                    // Only under a root that runs level or diagonal, high enough to hang a while, never off the flat patch of a prop.
                    if (Mathf.Abs(d.normalized.x) < 0.45f || w.y < 0.7f || BurrowRock.KeepFade(BurrowLayout.RockAngle(w.x), w.y) < 0.95f)
                        continue;
                    spots++;
                    var strands = random.Next(1, 3);
                    for (var n = 0; n < strands; n++)
                    {
                        var s = w.x + Next(random, -0.05f, 0.05f);
                        var top = w.y - w.w * 0.7f;
                        var length = Mathf.Min(Next(random, 0.15f, 0.55f), top - 0.3f);
                        if (length < 0.08f)
                            continue;
                        hair.Spine.Clear();
                        hair.Radii.Clear();
                        var sway = Next(random, -0.03f, 0.03f);
                        const int rings = 6;
                        for (var i = 0; i <= rings; i++)
                        {
                            var t = i / (float)rings;
                            var hs = s + sway * t * t + 0.006f * Mathf.Sin(t * 9f + n);
                            var hy = top - length * t;
                            var radiusAt = Mathf.Lerp(0.0055f, 0.0018f, t);
                            // In front of whatever is below, and never past the envelope.
                            var front = Mathf.Max(w.z, FieldTop(hs, hy, 0.01f, -2, -2)) + radiusAt + 0.004f;
                            front = Mathf.Min(front, g.EnvelopeAt(hs, hy) - 0.02f - radiusAt);
                            front = RootFront(g, hs, hy, front + radiusAt, radiusAt) - radiusAt;
                            hair.Spine.Add(WallPoint(hs, hy, front));
                            hair.Radii.Add(radiusAt);
                        }

                        PaintTube(into, hair, lights);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ the bark's relief

        /// <summary>
        /// How far a vertex of a thick root's ring stands from its axis, as a fraction of the radius: longitudinal furrows that
        /// twist along the root, fade in and out and split (Perlin), and a few burls. Out: 0 in a furrow's bottom, 1 on a ridge.
        /// </summary>
        private static float BarkRelief(float radius, int sides, int k, float along, int seed, out float ridge)
        {
            ridge = 1f;
            if (radius < 0.02f)
                return 1f;
            var ridges = Mathf.Max(3, sides / 3);
            var phi = k / (float)sides * Mathf.PI * 2f + along * (seed % 2 == 0 ? 0.9f : -0.9f) + (Mathf.PerlinNoise(along * 2.2f + seed, k * 0.37f) - 0.5f) * 1.1f;
            ridge = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(ridges * phi), 0.55f);
            var strength = Mathf.Lerp(0.45f, 1f, Mathf.PerlinNoise(along * 1.7f + seed * 0.13f, k * 0.11f + seed * 0.5f));
            var depth = (radius > 0.06f ? 0.16f : 0.11f) * strength;
            var burl = 0f;
            // Burls: one every ~0.55 m, on a side of the root (never its very front, which hugs the envelope).
            var cell = Mathf.Floor(along / 0.55f);
            var hash = Mathf.Repeat(Mathf.Sin((cell + seed * 0.731f) * 12.9898f) * 43758.5453f, 1f);
            if (hash < 0.55f && radius > 0.04f)
            {
                var at = (cell + 0.25f + 0.5f * hash) * 0.55f;
                var around = hash * 13f;
                var a = Mathf.DeltaAngle(k / (float)sides * 360f, around * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                burl = 0.24f * Mathf.Exp(-Mathf.Pow((along - at) / (1.3f * radius), 2f) - a * a / 0.5f);
            }

            return 1f - depth * (1f - ridge) + burl;
        }
    }
}
