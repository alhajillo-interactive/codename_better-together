// V2 editor tool: GnoMore/V2/Bots/Generar grafo de alturas (B5.1). Reads the baked Gnomo NavMesh of the open scene, groups its triangles
// into islands (as GnomeNavMeshBaker does), links every pair of islands whose edges are within 1 m horizontally, validates each link by
// sampling the path of a gnome (physics capsule casts against the Environment layer) and writes the accepted ones to
// Resources/BotHeightGraph.asset. The agent never runs it: it is a menu item for the person.
using System.Collections.Generic;
using System.IO;
using BetterTogether.Bot;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace BetterTogether.EditorTools.V2
{
    public static class HeightGraphBuilder
    {
        private const string LogPrefix = "[HeightGraphBuilder]";
        private const string AssetDir = "Assets/_Project/Resources";
        private const string AssetPath = AssetDir + "/BotHeightGraph.asset";

        // One graph per scene: AlturasRed keeps the historical name, any other scene (AlturasTutorial) gets its own asset, which
        // BotHeightGraph.Current loads by scene name.
        private static string AssetPathFor(string sceneName) =>
            sceneName == "AlturasRed" ? AssetPath : AssetDir + "/" + BotHeightGraph.ResourceNameFor(sceneName) + ".asset";

        // Pull-up zones of the open scene (the hatch of the mushroom house), read once per Generate.
        private static BetterTogether.Player.PullReachZone[] _zones = System.Array.Empty<BetterTogether.Player.PullReachZone>();

        private const float WeldSize = 0.05f;          // Same weld as GnomeNavMeshBaker.
        private const float MaxGap = 1f;               // Edges closer than this (horizontal) are linked.
        private const float SamplePitch = 0.25f;       // Spacing of the sample points along island edges.
        private const float MinSeparation = 1.5f;      // Links of one island pair are at least this far apart.
        private const int MaxLinksPerPair = 3;
        private const float JumpMax = 0.45f;
        private const float Tower2Max = 0.85f;
        private const float BoostMax = 1.2f;
        private const float WalkAcross = 0.05f;        // Smaller height difference: plain walk over a seam.
        private const float ThrowMinHeight = 0.85f;    // B6: a thrown rider climbs from this ...
        private const float ThrowMaxHeight = 2.6f;     // ... to this much.
        private const float ThrowMaxGap = 4.5f;        // B6: horizontal distance between the edges of the two islands of a throw.
        private const float ThrowOriginStep = 0.25f;   // B6: spacing of the origins tried along the line of the throw.
        private const float ThrowOriginMin = 0.75f;
        private const float ThrowOriginMax = 6f;
        private const int ThrowOriginsPerPair = 3;     // B6: destinations tried along the edge of the ledge.
        private const float ThrowInward = 0.35f;       // B6: the throw aims this far inside the ledge edge.
        private const float Tower3Min = 0.85f;         // B6: tower of three with a human.
        private const float Tower3Max = 1.45f;
        private const float PadMinRise = 0.3f;         // B6: a pad that does not lift the gnome this much is useless.
        private const float FlightDelta = 1f / 60f;    // Assumes 60 ticks/s (Fusion Shared, Tick Rate "Default"): the runner tick rate is not known in the editor. Keep equal to Runner.DeltaTime.

        private const float SupportTolerance = 0.02f;  // The gnome must end this close to the ground.
        private const float MaxSimSeconds = 3f;
        private const float SimStep = 0.02f;

        private sealed class Island
        {
            public readonly List<Vector3> Edge = new();
            public Bounds Bounds;
            public bool HasBounds;
            public Vector3 Anchor;
            public float Area;
            public float BestTriangle;
        }

        private struct Candidate
        {
            public float Distance;
            public Vector3 A;
            public Vector3 B;
        }

        [MenuItem("GnoMore/V2/Bots/Generar grafo de alturas")]
        public static void Generate()
        {
            var agentId = FindAgent();
            if (agentId == int.MinValue)
            {
                Debug.LogError($"{LogPrefix} Agent \"{GnomeNavMeshBaker.GnomeAgentName}\" not found: run Hornear NavMesh del gnomo first.");
                return;
            }

            if (!LoadBody())
                return;

            _filter = new NavMeshQueryFilter { agentTypeID = agentId, areaMask = NavMesh.AllAreas };
            _zones = Object.FindObjectsByType<BetterTogether.Player.PullReachZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var islands = ExtractIslands(agentId);
            if (islands.Count == 0)
            {
                Debug.LogError($"{LogPrefix} The Gnomo NavMesh has no triangles in the open scene (open AlturasRed and bake it).");
                return;
            }

            _islands = new HeightIsland[islands.Count];
            for (var i = 0; i < islands.Count; i++)
                _islands[i] = new HeightIsland { anchor = islands[i].Anchor, bounds = islands[i].Bounds, area = islands[i].Area };

            var links = new List<HeightLink>();
            var accepted = 0;
            var rejected = 0;
            var log = new System.Text.StringBuilder();
            var candidates = new List<Candidate>();
            for (var i = 0; i < islands.Count; i++)
            {
                for (var j = i + 1; j < islands.Count; j++)
                {
                    var near = islands[i].Bounds;
                    near.Expand(new Vector3(2f * MaxGap, 1000f, 2f * MaxGap));
                    if (!near.Intersects(islands[j].Bounds))
                        continue;

                    FindCandidates(islands[i], islands[j], candidates);
                    var picked = 0;
                    var chosen = new List<Vector3>();
                    foreach (var c in candidates)
                    {
                        if (picked >= MaxLinksPerPair)
                            break;

                        var tooClose = false;
                        foreach (var p in chosen)
                        {
                            if ((p - c.A).sqrMagnitude < MinSeparation * MinSeparation)
                            {
                                tooClose = true;
                                break;
                            }
                        }

                        if (tooClose)
                            continue;

                        chosen.Add(c.A);
                        picked++;
                        foreach (var link in LinksFor(i, j, c.A, c.B))
                        {
                            if (Validate(link, out var why))
                            {
                                links.Add(WithoutPad(link));
                                accepted++;
                                log.Append("  OK   ").Append(Describe(link)).Append('\n');
                            }
                            else
                            {
                                rejected++;
                                log.Append("  DROP ").Append(Describe(link)).Append(" -> ").Append(why).Append('\n');
                            }
                        }

                        // B6: where neither a boost nor a tower of two works, a tower of three with a human on top may.
                        if (Tower3For(i, j, c.A, c.B, out var tower3) && !HasLink(links, tower3.fromIsland, tower3.toIsland, HeightLinkKind.Boost, HeightLinkKind.Tower2))
                        {
                            if (Validate(tower3, out var why3))
                            {
                                links.Add(WithoutPad(tower3));
                                accepted++;
                                log.Append("  OK   ").Append(Describe(tower3)).Append('\n');
                            }
                            else
                            {
                                rejected++;
                                log.Append("  DROP ").Append(Describe(tower3)).Append(" -> ").Append(why3).Append('\n');
                            }
                        }
                    }
                }
            }

            // B6: throws between islands up to 2.6 m apart in height, and launch pads.
            for (var low = 0; low < islands.Count; low++)
            {
                for (var high = 0; high < islands.Count; high++)
                {
                    if (low == high || islands[high].Bounds.max.y < islands[low].Bounds.min.y + ThrowMinHeight)
                        continue;

                    if (TryThrowLink(low, high, islands[low], islands[high], out var thrown, out var thrownWhy))
                    {
                        links.Add(WithoutPad(thrown));
                        accepted++;
                        log.Append("  OK   ").Append(Describe(thrown)).Append('\n');
                    }
                    else if (thrownWhy != null)
                    {
                        rejected++;
                        log.Append("  DROP throw ").Append(low).Append("->").Append(high).Append(" -> ").Append(thrownWhy).Append('\n');
                    }
                }
            }

            AddPadLinks(islands, links, ref accepted, ref rejected, log);

            var islandData = new HeightIsland[islands.Count];
            for (var i = 0; i < islands.Count; i++)
                islandData[i] = new HeightIsland { anchor = islands[i].Anchor, bounds = islands[i].Bounds, area = islands[i].Area };

            Directory.CreateDirectory(AssetDir);
            var assetPath = AssetPathFor(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            var graph = AssetDatabase.LoadAssetAtPath<BotHeightGraph>(assetPath);
            if (graph == null)
            {
                graph = ScriptableObject.CreateInstance<BotHeightGraph>();
                AssetDatabase.CreateAsset(graph, assetPath);
            }

            graph.Configure(islandData, links.ToArray(), UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            EditorUtility.SetDirty(graph);
            AssetDatabase.SaveAssets();
            var perKind = new int[System.Enum.GetValues(typeof(HeightLinkKind)).Length];
            foreach (var l in links)
                perKind[(int)l.kind]++;

            var kinds = new System.Text.StringBuilder();
            for (var k = 0; k < perKind.Length; k++)
                kinds.Append(k > 0 ? ", " : string.Empty).Append((HeightLinkKind)k).Append(' ').Append(perKind[k]);

            Debug.Log($"{LogPrefix} {islands.Count} islands, {accepted} links accepted ({kinds}), {rejected} rejected. Written to {assetPath}.\n{log}");
            ReportUnreachable(islandData, links);
        }

        private static string Describe(HeightLink l) =>
            $"{l.fromIsland}->{l.toIsland} {l.kind} {l.height:0.00} m from ({l.origin.x:0.00}, {l.origin.y:0.00}, {l.origin.z:0.00}) to ({l.destination.x:0.00}, {l.destination.y:0.00}, {l.destination.z:0.00})";

        // Islands that no chain of links reaches from the largest one (usually the ground) are only reported.
        private static void ReportUnreachable(HeightIsland[] data, List<HeightLink> links)
        {
            var count = data.Length;
            // Root: the island of the gnome spawn (the playable ground; the largest island may be the terrain outside the arena).
            var root = 0;
            Transform spawn = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name == "GnomeSpawn1")
                    spawn = t;
            }

            if (spawn != null)
            {
                for (var i = 0; i < count; i++)
                {
                    if (OnIsland(spawn.position, i, 0.6f))
                    {
                        root = i;
                        break;
                    }
                }
            }

            Debug.Log($"{LogPrefix} Reachability root: island {root} (bounds {data[root].bounds.min:0.0} to {data[root].bounds.max:0.0}, area {data[root].area:0.0}); spawn {(spawn != null ? spawn.position.ToString("0.0") : "not found")}.");

            var seen = new bool[count];
            var stack = new Stack<int>();
            seen[root] = true;
            stack.Push(root);
            while (stack.Count > 0)
            {
                var at = stack.Pop();
                foreach (var l in links)
                {
                    if (l.fromIsland == at && !seen[l.toIsland] && l.kind != HeightLinkKind.PullUp && !l.NeedsHuman)
                    {
                        seen[l.toIsland] = true;
                        stack.Push(l.toIsland);
                    }
                }
            }

            for (var i = 0; i < count; i++)
            {
                if (!seen[i])
                    Debug.LogWarning($"{LogPrefix} Island {i} (height {data[i].bounds.max.y:0.00} m, area {data[i].area:0.00} m2, bounds {data[i].bounds.min:0.0} to {data[i].bounds.max:0.0}) is not reachable from the spawn island ({root}) over the accepted links.");
            }
        }

        // ---- Islands ----

        private static int FindAgent()
        {
            for (var i = 0; i < NavMesh.GetSettingsCount(); i++)
            {
                var id = NavMesh.GetSettingsByIndex(i).agentTypeID;
                if (NavMesh.GetSettingsNameFromID(id) == GnomeNavMeshBaker.GnomeAgentName)
                    return id;
            }

            return int.MinValue;
        }

        private static List<Island> ExtractIslands(int agentId)
        {
            var tri = NavMesh.CalculateTriangulation();
            var filter = new NavMeshQueryFilter { agentTypeID = agentId, areaMask = NavMesh.AllAreas };
            var kept = new List<int>(tri.indices.Length);
            for (var t = 0; t + 2 < tri.indices.Length; t += 3)
            {
                var c = (tri.vertices[tri.indices[t]] + tri.vertices[tri.indices[t + 1]] + tri.vertices[tri.indices[t + 2]]) / 3f;
                if (NavMesh.SamplePosition(c, out _, 0.05f, filter))
                {
                    kept.Add(tri.indices[t]);
                    kept.Add(tri.indices[t + 1]);
                    kept.Add(tri.indices[t + 2]);
                }
            }

            var triCount = kept.Count / 3;
            var weld = new Dictionary<Vector3Int, int>();
            var group = new int[tri.vertices.Length];
            for (var i = 0; i < tri.vertices.Length; i++)
            {
                var v = tri.vertices[i];
                var key = new Vector3Int(Mathf.RoundToInt(v.x / WeldSize), Mathf.RoundToInt(v.y / WeldSize), Mathf.RoundToInt(v.z / WeldSize));
                if (!weld.TryGetValue(key, out var w))
                {
                    w = weld.Count;
                    weld[key] = w;
                }

                group[i] = w;
            }

            var parent = new int[weld.Count];
            for (var i = 0; i < parent.Length; i++)
                parent[i] = i;

            for (var t = 0; t < triCount; t++)
            {
                Union(parent, group[kept[t * 3]], group[kept[t * 3 + 1]]);
                Union(parent, group[kept[t * 3]], group[kept[t * 3 + 2]]);
            }

            // Per island: area, bounds, anchor and the boundary edges (edges used by a single triangle).
            var byRoot = new Dictionary<int, Island>();
            var edgeCount = new Dictionary<(int, int), int>();
            for (var t = 0; t < triCount; t++)
            {
                for (var e = 0; e < 3; e++)
                {
                    var a = group[kept[t * 3 + e]];
                    var b = group[kept[t * 3 + (e + 1) % 3]];
                    var key = a < b ? (a, b) : (b, a);
                    edgeCount.TryGetValue(key, out var n);
                    edgeCount[key] = n + 1;
                }
            }

            var order = new List<int>();
            for (var t = 0; t < triCount; t++)
            {
                var p0 = tri.vertices[kept[t * 3]];
                var p1 = tri.vertices[kept[t * 3 + 1]];
                var p2 = tri.vertices[kept[t * 3 + 2]];
                var root = Find(parent, group[kept[t * 3]]);
                if (!byRoot.TryGetValue(root, out var island))
                {
                    island = new Island();
                    byRoot[root] = island;
                    order.Add(root);
                }

                var area = Vector3.Cross(p1 - p0, p2 - p0).magnitude * 0.5f;
                island.Area += area;
                if (area > island.BestTriangle)
                {
                    island.BestTriangle = area;
                    island.Anchor = (p0 + p1 + p2) / 3f;
                }

                Encapsulate(island, p0);
                Encapsulate(island, p1);
                Encapsulate(island, p2);
                for (var e = 0; e < 3; e++)
                {
                    var ia = kept[t * 3 + e];
                    var ib = kept[t * 3 + (e + 1) % 3];
                    var ga = group[ia];
                    var gb = group[ib];
                    if (edgeCount[ga < gb ? (ga, gb) : (gb, ga)] != 1)
                        continue;

                    var from = tri.vertices[ia];
                    var to = tri.vertices[ib];
                    var steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / SamplePitch));
                    for (var s = 0; s <= steps; s++)
                        island.Edge.Add(Vector3.Lerp(from, to, s / (float)steps));
                }
            }

            var result = new List<Island>(byRoot.Values);
            result.Sort((x, y) => y.Area.CompareTo(x.Area));
            return MergeConnected(result, filter);
        }

        // Tile seams of the NavMesh do not always share exact vertices, so the vertex union can split one walkable surface in two. Islands
        // whose anchors the NavMesh itself joins (a complete path) are one island: each island is merged into the first larger one it reaches.
        private static List<Island> MergeConnected(List<Island> sorted, NavMeshQueryFilter filter)
        {
            var path = new NavMeshPath();
            var merged = new List<Island>();
            foreach (var island in sorted)
            {
                Island into = null;
                foreach (var kept in merged)
                {
                    if (NavMesh.CalculatePath(kept.Anchor, island.Anchor, filter, path) && path.status == NavMeshPathStatus.PathComplete)
                    {
                        into = kept;
                        break;
                    }
                }

                if (into == null)
                {
                    merged.Add(island);
                    continue;
                }

                into.Edge.AddRange(island.Edge);
                into.Bounds.Encapsulate(island.Bounds);
                into.Area += island.Area;
            }

            return merged;
        }

        private static void Encapsulate(Island island, Vector3 p)
        {
            if (!island.HasBounds)
            {
                island.Bounds = new Bounds(p, Vector3.zero);
                island.HasBounds = true;
            }
            else
            {
                island.Bounds.Encapsulate(p);
            }
        }

        private static int Find(int[] parent, int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }

            return x;
        }

        private static void Union(int[] parent, int a, int b)
        {
            a = Find(parent, a);
            b = Find(parent, b);
            if (a != b)
                parent[b] = a;
        }

        // ---- Links ----

        // Pairs of edge points (one per island) within MaxGap horizontally, closest first.
        private static void FindCandidates(Island a, Island b, List<Candidate> output)
        {
            output.Clear();
            var limit = MaxGap * MaxGap;
            foreach (var pa in a.Edge)
            {
                foreach (var pb in b.Edge)
                {
                    var dx = pa.x - pb.x;
                    var dz = pa.z - pb.z;
                    var d = dx * dx + dz * dz;
                    if (d <= limit)
                        output.Add(new Candidate { Distance = d, A = pa, B = pb });
                }
            }

            output.Sort((x, y) => x.Distance.CompareTo(y.Distance));
        }

        // The directed links one pair of edge points gives: up (by height), down (a drop), and a PullUp beside a Tower2.
        private static IEnumerable<HeightLink> LinksFor(int islandA, int islandB, Vector3 pointA, Vector3 pointB)
        {
            var aLow = pointA.y <= pointB.y;
            var lowIsland = aLow ? islandA : islandB;
            var highIsland = aLow ? islandB : islandA;
            var low = aLow ? pointA : pointB;
            var high = aLow ? pointB : pointA;
            var height = high.y - low.y;

            // An edge right under an overhang (the bracket of the mushroom house under the pillar's cap) gives a pair with no horizontal
            // offset: nobody can climb up through the cap nor walk off it straight down. The low end moves out from under the ledge.
            var dropTo = low;
            if (height > JumpMax && FlatDistance(low, high) < OverhangOffset)
            {
                // Out from under the high island; for the climb, also towards the middle of the low one (a narrow step keeps the
                // helper and the climber on it).
                var highCentre = _islands[highIsland].bounds.center;
                var outward = Flat(high - highCentre);
                var inward = Flat(_islands[lowIsland].bounds.center - high);
                var climbDirection = outward + inward;
                if (climbDirection.sqrMagnitude < 0.25f || !TryOutFromUnder(high, climbDirection, low.y, out var climbFrom)
                    || FlatDistance(climbFrom, highCentre) <= FlatDistance(high, highCentre))
                {
                    if (!TryOutFromUnder(high, outward, low.y, out climbFrom) || FlatDistance(climbFrom, highCentre) <= FlatDistance(high, highCentre))
                    {
                        // Against a wall or a stalk: the first of eight directions around the edge that leads away from the ledge.
                        climbFrom = low;
                        for (var k = 0; k < 8; k++)
                        {
                            var around = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward;
                            if (TryOutFromUnder(high, around, low.y, out var aside) && FlatDistance(aside, highCentre) > FlatDistance(high, highCentre) + 0.3f)
                            {
                                climbFrom = aside;
                                break;
                            }
                        }
                    }
                }

                low = climbFrom;
                if (TryOutFromUnder(high, outward, dropTo.y, out var landing))
                    dropTo = landing;
            }

            // Down: always possible in principle (no fall damage).
            yield return new HeightLink { fromIsland = highIsland, toIsland = lowIsland, origin = high, destination = dropTo, height = height, kind = HeightLinkKind.Drop };

            if (height <= WalkAcross)
            {
                yield return new HeightLink { fromIsland = lowIsland, toIsland = highIsland, origin = low, destination = high, height = height, kind = HeightLinkKind.Jump };
                yield break;
            }

            if (height <= JumpMax)
            {
                yield return new HeightLink { fromIsland = lowIsland, toIsland = highIsland, origin = low, destination = high, height = height, kind = HeightLinkKind.Jump };
            }
            else if (height <= Tower2Max)
            {
                yield return new HeightLink { fromIsland = lowIsland, toIsland = highIsland, origin = low, destination = high, height = height, kind = HeightLinkKind.Tower2 };
                yield return new HeightLink { fromIsland = lowIsland, toIsland = highIsland, origin = low, destination = high, height = height, kind = HeightLinkKind.PullUp };
            }
            else if (height <= BoostMax)
            {
                yield return new HeightLink { fromIsland = lowIsland, toIsland = highIsland, origin = low, destination = high, height = height, kind = HeightLinkKind.Boost };
            }

            // A pull-up zone (the pillar and the hatch of the mushroom house): the gnomes up there haul up the last one, beyond 0.85 m.
            if (height > Tower2Max && PullZoneReaches(high, height))
                yield return new HeightLink { fromIsland = lowIsland, toIsland = highIsland, origin = low, destination = high, height = height, kind = HeightLinkKind.PullUp };
        }

        private const float OverhangOffset = 0.25f; // A pair of edge points closer than this (flat) stands one under the other.
        private const float Tower3UnderOpening = 0.45f; // A tower of three under an opening: its link origin this far from the middle (base and climber fit, the top one goes through).
        private const float OverhangStep = 0.95f;   // The low end moves this far out from under the high one: a boosted bot (walk 2 m/s + 1.2 m/s push, apex 1.3 m) then rises above a cap rim before it gets there.

        private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.zero;
        }

        // The point OverhangStep from the high end along a flat direction, on the NavMesh at the low height; false when there is none.
        private static bool TryOutFromUnder(Vector3 high, Vector3 direction, float lowY, out Vector3 point)
        {
            point = default;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
                return false;

            var candidate = high + direction.normalized * OverhangStep;
            candidate.y = lowY;
            if (!NavMesh.SamplePosition(candidate, out var hit, 0.1f, _filter) || Mathf.Abs(hit.position.y - lowY) > 0.1f)
                return false;

            point = hit.position;
            return true;
        }

        // Same test as GnomeStack.HasHeadroom at climb time: a gnome-sized capsule from the rider's feet up, plus 0.1 m, is free.
        private static bool TowerHeadroom(Vector3 feet)
        {
            var radius = _body.Radius * 0.9f;
            return !Physics.CheckCapsule(feet + Vector3.up * (radius + 0.05f), feet + Vector3.up * (_body.Top + _body.Radius + 0.1f - radius), radius,
                _body.Mask, QueryTriggerInteraction.Ignore);
        }

        private static bool PullZoneReaches(Vector3 top, float height)
        {
            foreach (var zone in _zones)
            {
                if (zone != null && zone.Contains(top) && height <= zone.MaxHeight)
                    return true;
            }

            return false;
        }

        private static HeightLink WithoutPad(HeightLink link)
        {
            if (link.kind != HeightLinkKind.Pad)
                link.padIndex = -1;

            return link;
        }

        private static bool HasLink(List<HeightLink> links, int from, int to, HeightLinkKind a, HeightLinkKind b)
        {
            foreach (var l in links)
            {
                if (l.fromIsland == from && l.toIsland == to && (l.kind == a || l.kind == b))
                    return true;
            }

            return false;
        }

        // B6: the tower of three with a human between the same pair of edge points (up only, 0.85 to 1.25 m).
        private static bool Tower3For(int islandA, int islandB, Vector3 pointA, Vector3 pointB, out HeightLink link)
        {
            var aLow = pointA.y <= pointB.y;
            var low = aLow ? pointA : pointB;
            var high = aLow ? pointB : pointA;
            var height = high.y - low.y;
            link = default;
            if (height < Tower3Min || height > Tower3Max)
                return false;

            // Under an overhang with an opening (the hatch over the pillar): the tower stands under the middle of the opening, so the
            // human on top comes up through it instead of into the rim.
            var lowIsland = aLow ? islandA : islandB;
            var highIsland = aLow ? islandB : islandA;
            if (FlatDistance(low, high) < OverhangOffset)
            {
                var opening = _islands[highIsland].bounds.center;
                var toEdge = Flat(high - opening);
                var under = new Vector3(opening.x, low.y, opening.z) + toEdge * Tower3UnderOpening;
                if (NavMesh.SamplePosition(under, out var hit, 0.1f, _filter) && Mathf.Abs(hit.position.y - low.y) <= 0.1f)
                    low = hit.position;
            }

            link = new HeightLink
            {
                fromIsland = lowIsland, toIsland = highIsland, origin = low, destination = high, height = height,
                kind = HeightLinkKind.Tower3Human, padIndex = -1,
            };
            return true;
        }

        // ---- B6: throws ----

        // Candidate pairs (A = point on the lower island edge, B = point on the higher one) up to ThrowMaxGap apart (flat) whose height
        // difference is in the range of a throw, closest first. Edge points far from the other island are skipped before pairing.
        private static void FindThrowCandidates(Island low, Island high, List<Candidate> output)
        {
            output.Clear();
            var nearHigh = high.Bounds;
            nearHigh.Expand(new Vector3(2f * ThrowMaxGap, 100000f, 2f * ThrowMaxGap));
            var nearLow = low.Bounds;
            nearLow.Expand(new Vector3(2f * ThrowMaxGap, 100000f, 2f * ThrowMaxGap));
            var limit = ThrowMaxGap * ThrowMaxGap;
            foreach (var pa in low.Edge)
            {
                if (!nearHigh.Contains(pa))
                    continue;

                foreach (var pb in high.Edge)
                {
                    var dy = pb.y - pa.y;
                    if (dy < ThrowMinHeight || dy > ThrowMaxHeight || !nearLow.Contains(pb))
                        continue;

                    var dx = pa.x - pb.x;
                    var dz = pa.z - pb.z;
                    var d = dx * dx + dz * dz;
                    if (d <= limit)
                        output.Add(new Candidate { Distance = d, A = pa, B = pb });
                }
            }

            output.Sort((x, y) => x.Distance.CompareTo(y.Distance));
        }

        private static readonly List<Candidate> _throwCandidates = new();

        // The throw from island low to island high: for up to ThrowOriginsPerPair places along the ledge edge, the origins at 0.75-6 m on the
        // line from the lower island are simulated with the real throw (GnomeStack _throwHeight/_throwDistance); the link that lands closest to the
        // centre of the ledge, supported, wins. why stays null when the pair has no candidate at all (nothing to report).
        private static bool TryThrowLink(int low, int high, Island lowIsland, Island highIsland, out HeightLink best, out string why)
        {
            best = default;
            why = null;
            FindThrowCandidates(lowIsland, highIsland, _throwCandidates);
            if (_throwCandidates.Count == 0)
                return false;

            var chosen = new List<Vector3>();
            var bestScore = float.MaxValue;
            var found = false;
            var lastWhy = "no origin on the lower island reaches the ledge";
            foreach (var c in _throwCandidates)
            {
                if (chosen.Count >= ThrowOriginsPerPair)
                    break;

                var tooClose = false;
                foreach (var p in chosen)
                {
                    if ((p - c.B).sqrMagnitude < MinSeparation * MinSeparation)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (tooClose)
                    continue;

                chosen.Add(c.B);
                var dest = c.B;
                var inward = Vector3.MoveTowards(c.B, new Vector3(highIsland.Anchor.x, c.B.y, highIsland.Anchor.z), ThrowInward);
                if (NavMesh.SamplePosition(inward, out var inwardHit, 0.2f, _filter) && OnIsland(inwardHit.position, high))
                    dest = inwardHit.position;

                var dir = dest - c.A;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f)
                {
                    dir = highIsland.Anchor - lowIsland.Anchor;
                    dir.y = 0f;
                }

                if (dir.sqrMagnitude < 0.0001f)
                    continue;

                dir.Normalize();
                for (var d = ThrowOriginMin; d <= ThrowOriginMax; d += ThrowOriginStep)
                {
                    var guess = dest - dir * d;
                    guess.y = c.A.y;
                    if (!NavMesh.SamplePosition(guess, out var hit, 0.3f, _filter))
                        continue;

                    var off = hit.position - guess;
                    off.y = 0f;
                    if (off.sqrMagnitude > 0.15f * 0.15f || Mathf.Abs(hit.position.y - c.A.y) > 0.5f || !OnIsland(hit.position, low))
                        continue;

                    var link = new HeightLink
                    {
                        fromIsland = low, toIsland = high, origin = hit.position, destination = dest, height = dest.y - hit.position.y,
                        kind = HeightLinkKind.Throw, padIndex = -1,
                    };
                    if (!Simulate(link, out var simWhy, out var landing))
                    {
                        lastWhy = simWhy;
                        continue;
                    }

                    var score = new Vector2(landing.x - highIsland.Anchor.x, landing.z - highIsland.Anchor.z).magnitude;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = link;
                        found = true;
                    }
                }
            }

            if (!found)
                why = lastWhy;

            return found;
        }

        // ---- B6: launch pads ----

        // The bot steers in the air with the normal air control of PlayerMovement (as a human with the stick), so for each pad the highest
        // island the flight can reach is searched: for every higher island, a few goals (its anchor and points of its edge pulled inward) are
        // flown with steering; the flight that lands supported on the highest island wins (ties: closest to the island centre).
        private static void AddPadLinks(List<Island> islands, List<HeightLink> links, ref int accepted, ref int rejected, System.Text.StringBuilder log)
        {
            var pads = SortedPads();
            for (var index = 0; index < pads.Length; index++)
            {
                var pad = pads[index];
                var top = PadTop(pad);
                var from = IslandNear(top, 0.3f);
                if (from < 0)
                    from = IslandNear(top, 1.5f);

                if (from < 0)
                {
                    rejected++;
                    log.Append("  DROP pad ").Append(index).Append(' ').Append(pad.name).Append(" -> no island of the Gnomo NavMesh within 1.5 m of the pad\n");
                    continue;
                }

                var feet = Settle(top + Vector3.up * 0.03f);
                var launch = pad.Push;
                var knockDir = new Vector3(launch.x, 0f, launch.z);
                var knock = knockDir.magnitude;
                knockDir = knock > 0.0001f ? knockDir / knock : Vector3.zero;
                var vy = LaunchSpeedForApex(pad.Height) + launch.y; // as PlayerMovement: Push + up * LaunchSpeedForApex(Height).
                var found = false;
                var bestLanding = default(Vector3);
                var bestIsland = -1;
                var bestScore = float.MinValue;
                for (var k = 0; k < islands.Count; k++)
                {
                    if (k == from || islands[k].Bounds.max.y < top.y + PadMinRise)
                        continue;

                    foreach (var goal in PadGoals(islands[k]))
                    {
                        if (!FlySteered(feet, vy, knockDir, knock, goal, out var landing, out _) || IslandNear(landing, 0.3f) != k || landing.y - top.y < PadMinRise)
                            continue;

                        var score = landing.y * 100f - new Vector2(landing.x - islands[k].Anchor.x, landing.z - islands[k].Anchor.z).magnitude;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestLanding = landing;
                            bestIsland = k;
                            found = true;
                        }
                    }
                }

                if (!found)
                {
                    rejected++;
                    log.Append("  DROP pad ").Append(index).Append(' ').Append(pad.name).Append(" -> leads to no higher island (steering in the air)\n");
                    Debug.LogWarning($"{LogPrefix} Launch pad {index} \"{pad.name}\" leads to no higher island.");
                    continue;
                }

                // Fly again steering at the chosen landing point: what the bot does, what RevalidatePad repeats.
                if (!FlySteered(feet, vy, knockDir, knock, bestLanding, out var final, out _) || IslandNear(final, 0.3f) != bestIsland)
                {
                    rejected++;
                    log.Append("  DROP pad ").Append(index).Append(' ').Append(pad.name).Append(" -> the flight towards its landing point does not land on the island\n");
                    continue;
                }

                bestLanding = final;
                var link = new HeightLink
                {
                    fromIsland = from, toIsland = bestIsland, origin = top, destination = bestLanding, height = bestLanding.y - top.y, kind = HeightLinkKind.Pad, padIndex = index,
                };
                links.Add(link);
                accepted++;
                log.Append("  OK   ").Append(Describe(link)).Append(" pad ").Append(index).Append(' ').Append(pad.name).Append('\n');
            }
        }

        // Goals of the steering of a pad flight on an island: its anchor and up to 8 points of its edge pulled 0.35 m inward.
        private static IEnumerable<Vector3> PadGoals(Island island)
        {
            yield return island.Anchor;
            var count = island.Edge.Count;
            var stride = Mathf.Max(1, count / 8);
            for (var i = 0; i < count; i += stride)
            {
                var inward = Vector3.MoveTowards(island.Edge[i], new Vector3(island.Anchor.x, island.Edge[i].y, island.Anchor.z), ThrowInward);
                yield return NavMesh.SamplePosition(inward, out var hit, 0.2f, _filter) ? hit.position : island.Edge[i];
            }
        }

        private static BetterTogether.Environment.LaunchPad[] SortedPads()
        {
            var pads = Object.FindObjectsByType<BetterTogether.Environment.LaunchPad>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            System.Array.Sort(pads, (x, y) => string.CompareOrdinal(HierarchyPath(x.transform), HierarchyPath(y.transform)));
            return pads;
        }

        // B6: the flight of a Pad link again (same steering towards the stored destination): it must still land there.
        private static bool RevalidatePad(HeightLink link, out string why)
        {
            var pads = SortedPads();
            if (link.PadIndex < 0 || link.PadIndex >= pads.Length)
            {
                why = $"the scene has no LaunchPad number {link.PadIndex} ({pads.Length} pads)";
                return false;
            }

            var pad = pads[link.PadIndex];
            var launch = pad.Push;
            var knockDir = new Vector3(launch.x, 0f, launch.z);
            var knock = knockDir.magnitude;
            knockDir = knock > 0.0001f ? knockDir / knock : Vector3.zero;
            var feet = Settle(PadTop(pad) + Vector3.up * 0.03f);
            if (!FlySteered(feet, LaunchSpeedForApex(pad.Height) + launch.y, knockDir, knock, link.destination, out var landing, out why))
                return false;

            if ((landing - link.destination).sqrMagnitude > 0.3f * 0.3f || IslandNear(landing, 0.3f) != link.toIsland)
            {
                why = $"pad {link.PadIndex} now lands at ({landing.x:0.00}, {landing.y:0.00}, {landing.z:0.00}), not on the stored destination";
                return false;
            }

            return true;
        }

        private static string HierarchyPath(Transform t)
        {
            var path = t.name + "#" + t.GetSiblingIndex();
            for (var parent = t.parent; parent != null; parent = parent.parent)
                path = parent.name + "#" + parent.GetSiblingIndex() + "/" + path;

            return path;
        }

        // Centre of the top face of the pad (a ray down onto its own collider), or the top of its bounds.
        private static Vector3 PadTop(BetterTogether.Environment.LaunchPad pad)
        {
            var collider = pad.GetComponentInChildren<Collider>();
            if (collider == null)
                return pad.transform.position;

            var b = collider.bounds;
            var origin = new Vector3(b.center.x, b.max.y + 0.5f, b.center.z);
            return collider.Raycast(new Ray(origin, Vector3.down), out var hit, b.size.y + 1f) ? hit.point : new Vector3(b.center.x, b.max.y, b.center.z);
        }

        private static int IslandNear(Vector3 point, float radius)
        {
            if (!NavMesh.SamplePosition(point, out var hit, radius, _filter))
                return -1;

            for (var i = 0; i < _islands.Length; i++)
            {
                if (OnIsland(hit.position, i, 0.15f))
                    return i;
            }

            return -1;
        }

        // The flight of a gnome launched with vertical speed vy and a horizontal knockback (decaying with the air drag). The bot steers towards
        // goal with the walking input (PlayerMovement applies it in the air too) and stops steering once over it, as Simulate does for a throw.
        // Ends on the first support below; false when it never lands in MaxSimSeconds, lands unsupported or falls away.
        private static bool FlySteered(Vector3 feet, float vy, Vector3 knockDir, float knock, Vector3 goal, out Vector3 landing, out string why)
        {
            landing = feet;
            var floor0 = feet.y;
            for (var t = 0f; t < MaxSimSeconds; t += SimStep)
            {
                var toGoal = goal - feet;
                toGoal.y = 0f;
                var goalDistance = toGoal.magnitude;
                var steer = goalDistance > 0.02f && feet.y >= floor0 + BotBalance.Current.padFlightHeight ? toGoal / goalDistance * Mathf.Min(_body.WalkSpeed * SimStep, goalDistance) : Vector3.zero;
                var move = steer + knockDir * (knock * SimStep);
                var step = move.magnitude;
                if (step > 0f && (!CapsuleHit(feet, move / step, step + 0.01f, out var wall) || wall.normal.y >= 0.7f))
                    feet += move;

                knock = Mathf.Max(0f, knock - _body.KnockAirDrag * SimStep);
                vy += _body.Gravity * SimStep;
                var dy = vy * SimStep;
                if (dy > 0f)
                {
                    if (CapsuleHit(feet, Vector3.up, dy, out _, 0.01f))
                        vy = 0f;
                    else
                        feet.y += dy;

                    continue;
                }

                if (CapsuleHit(feet, Vector3.down, -dy + 0.005f, out var ground, 0.01f) && ground.normal.y > 0.7f)
                {
                    feet.y -= Mathf.Max(0f, ground.distance - 0.005f);
                    if (Physics.Raycast(feet + Vector3.up * 0.1f, Vector3.down, out var support, 0.3f, _body.Mask, QueryTriggerInteraction.Ignore)
                        && support.distance - 0.1f < SupportTolerance)
                    {
                        landing = feet;
                        why = null;
                        return true;
                    }

                    why = $"lands on {ground.collider.name} but not supported at ({feet.x:0.00}, {feet.y:0.00}, {feet.z:0.00})";
                    return false;
                }

                feet.y += dy;
                if (feet.y < floor0 - 6f)
                {
                    why = "falls away";
                    return false;
                }
            }

            why = "does not land in time";
            return false;
        }

        // Upward speed whose apex lands at height (PlayerMovement.LaunchSpeedForApex with the Fusion tick of FlightDelta).
        private static float LaunchSpeedForApex(float height)
        {
            var g = -_body.Gravity;
            var halfStep = g * FlightDelta * 0.5f;
            return halfStep + Mathf.Sqrt(halfStep * halfStep + 2f * g * Mathf.Max(0f, height));
        }

        // Horizontal speed that covers distance in flightTime despite the air drag (PlayerMovement.KnockbackSpeedForDistance).
        private static float KnockbackSpeedForDistance(float distance, float flightTime) =>
            flightTime <= 0f ? 0f : (distance + 0.5f * _body.KnockAirDrag * flightTime * flightTime) / flightTime;

        // ---- Validation: a sampled path of a gnome ----

        private const string GnomePath = "Assets/_Project/Prefabs/Gnome.prefab";

        // Body and physics of the gnome as serialized in Gnome.prefab (CharacterController, PlayerMovement, GnomeAssist, GnomeStack).
        private struct Body
        {
            public float Bottom;        // Centre of the lower sphere above the feet.
            public float Top;           // Centre of the upper sphere above the feet.
            public float Radius;
            public float Gravity;
            public float WalkSpeed;
            public float JumpHeight;
            public float BoostHeight;
            public float BoostForward;
            public float TowerJumpHeight;
            public float DismountForward;
            public float SeatHeight;
            public float KnockAirDrag;
            public float KnockGroundDrag;
            public float PullReach;
            public float PullMinHeight;
            public float PullMaxHeight;
            public float PullClearance;
            public float PullInset;
            public float ThrowHeight;
            public float ThrowDistance;
            public int Mask;
        }

        private static Body _body;
        private static NavMeshQueryFilter _filter;
        private static HeightIsland[] _islands;
        private static readonly NavMeshPath _scratch = new NavMeshPath();

        private static bool LoadBody()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GnomePath);
            var controller = prefab != null ? prefab.GetComponent<CharacterController>() : null;
            var movement = prefab != null ? prefab.GetComponent<BetterTogether.Player.PlayerMovement>() : null;
            var assist = prefab != null ? prefab.GetComponent<BetterTogether.Player.GnomeAssist>() : null;
            var stack = prefab != null ? prefab.GetComponent<BetterTogether.Player.GnomeStack>() : null;
            if (controller == null || movement == null || assist == null || stack == null)
            {
                Debug.LogError($"{LogPrefix} {GnomePath} is missing the CharacterController, PlayerMovement, GnomeAssist or GnomeStack.");
                return false;
            }

            var scale = Mathf.Abs(prefab.transform.lossyScale.y);
            var move = new SerializedObject(movement);
            var assistObject = new SerializedObject(assist);
            var stackObject = new SerializedObject(stack);
            _body = new Body
            {
                Radius = controller.radius * scale,
                Bottom = (controller.center.y - controller.height * 0.5f) * scale + controller.radius * scale,
                Top = (controller.center.y + controller.height * 0.5f) * scale - controller.radius * scale,
                Gravity = move.FindProperty("_gravity").floatValue,
                WalkSpeed = move.FindProperty("_walkSpeed").floatValue,
                JumpHeight = move.FindProperty("_jumpHeight").floatValue,
                BoostHeight = assistObject.FindProperty("_boostHeight").floatValue,
                BoostForward = assistObject.FindProperty("_boostForward").floatValue,
                TowerJumpHeight = stackObject.FindProperty("_towerJumpHeight").floatValue,
                DismountForward = stackObject.FindProperty("_dismountForward").floatValue,
                SeatHeight = stackObject.FindProperty("_seatHeight").floatValue,
                KnockAirDrag = move.FindProperty("_knockbackAirDrag").floatValue,
                KnockGroundDrag = move.FindProperty("_knockbackGroundDrag").floatValue,
                PullReach = assistObject.FindProperty("_pullReach").floatValue,
                PullMinHeight = assistObject.FindProperty("_pullMinHeight").floatValue,
                PullMaxHeight = assistObject.FindProperty("_pullMaxHeight").floatValue,
                PullClearance = assistObject.FindProperty("_pullClearance").floatValue,
                PullInset = assistObject.FindProperty("_pullInset").floatValue,
                ThrowHeight = stackObject.FindProperty("_throwHeight").floatValue,
                ThrowDistance = stackObject.FindProperty("_throwDistance").floatValue,
                Mask = CollisionMask(prefab.layer),
            };
            return true;
        }

        // Layers the given layer collides with (the layer collision matrix).
        private static int CollisionMask(int layer)
        {
            var mask = 0;
            for (var other = 0; other < 32; other++)
            {
                if (!Physics.GetIgnoreLayerCollision(layer, other))
                    mask |= 1 << other;
            }

            return mask;
        }

        private static bool OnIsland(Vector3 point, int island, float radius = 0.1f) =>
            NavMesh.SamplePosition(point, out var hit, radius, _filter) && NavMesh.CalculatePath(hit.position, _islands[island].anchor, _filter, _scratch)
            && _scratch.status == NavMeshPathStatus.PathComplete;

        private static float Launch(float height) => Mathf.Sqrt(2f * -_body.Gravity * Mathf.Max(0f, height));

        /// <summary>
        /// Re-validates every link of <paramref name="graph"/> against the open scene (used by HeightGraphTests through reflection).
        /// Returns one line per failing link; empty when all pass.
        /// </summary>
        public static string[] RevalidateAsset(BotHeightGraph graph)
        {
            var agent = FindAgent();
            if (agent == int.MinValue || !LoadBody())
                return new[] { "Gnomo agent or Gnome prefab not available" };

            _filter = new NavMeshQueryFilter { agentTypeID = agent, areaMask = NavMesh.AllAreas };
            _islands = graph.Islands;
            var failures = new List<string>();
            for (var i = 0; i < graph.Links.Length; i++)
            {
                var link = graph.Links[i];
                var ok = link.kind == HeightLinkKind.Pad ? RevalidatePad(link, out var why) : Validate(link, out why);
                if (!ok)
                    failures.Add($"link {i} {Describe(link)}: {why}");
            }

            return failures.ToArray();
        }

        // Validates a link from the real places (the same BotLinkRecipes computes) with the real trajectory of the verb: walking off (Drop),
        // a jump (PlayerMovement), the boost launch (GnomeAssist) or the tower hop (GnomeStack). The gnome is a capsule moved with gravity
        // against the colliders its layer collides with; pressed against a wall it does not advance (it slides up it), as a
        // CharacterController does. Accepted when it ends on the destination island supported within 2 cm.
        private static bool Validate(HeightLink link, out string why) => Simulate(link, out why, out _);

        private static bool Simulate(HeightLink link, out string why, out Vector3 landing)
        {
            landing = default;
            var feet = Settle(link.origin + Vector3.up * 0.03f);
            var lastWall = "none";
            var wallY = -9f;
            var maxY = feet.y;
            var ceiling = "none";
            var goal = link.destination;
            var vy = 0f;
            switch (link.kind)
            {
                case HeightLinkKind.Drop:
                    break;
                case HeightLinkKind.Jump:
                    if (link.height > WalkAcross)
                        vy = Launch(_body.JumpHeight);
                    break;
                case HeightLinkKind.PullUp:
                    // B5.2 defines the verb (the puller stands on the upper island, the pulled gnome is placed on the edge): until then
                    // only the ends are checked.
                    if (!OnIsland(link.origin, link.fromIsland) || !OnIsland(link.destination, link.toIsland))
                    {
                        why = "an end is not on its island";
                        return false;
                    }

                    why = null;
                    return true;
                default:
                    if (!BotLinkRecipes.TryPlaces(link, _filter, out var places))
                    {
                        why = "a place of the route is off the Gnomo NavMesh";
                        return false;
                    }

                    var points = link.kind == HeightLinkKind.Boost || link.kind == HeightLinkKind.Throw || link.kind == HeightLinkKind.Tower3Human
                        ? new[] { places.helper, places.flyer }
                        : new[] { places.helper, places.flyer, places.clear };
                    foreach (var point in points)
                    {
                        if (!OnIsland(point, link.fromIsland))
                        {
                            why = $"place ({point.x:0.00}, {point.y:0.00}, {point.z:0.00}) is not on island {link.fromIsland}";
                            return false;
                        }
                    }

                    if (link.kind == HeightLinkKind.Boost)
                    {
                        feet = Settle(places.flyer + Vector3.up * 0.03f);
                        vy = Launch(_body.BoostHeight);
                    }
                    else if (link.kind == HeightLinkKind.Throw)
                    {
                        // B6: the rider leaves the seat of the thrower (feet of the thrower plus the seat height) with GnomeStack's throw.
                        feet = Settle(places.helper + Vector3.up * 0.03f) + Vector3.up * _body.SeatHeight;
                        vy = LaunchSpeedForApex(_body.ThrowHeight);
                    }
                    else if (link.kind == HeightLinkKind.Tower3Human)
                    {
                        // B6: the human on top of a tower of three starts two seat heights up and hops off like the rider of a tower of two.
                        feet = Settle(places.helper + Vector3.up * 0.03f) + Vector3.up * (2f * _body.SeatHeight);
                        if (!TowerHeadroom(feet))
                        {
                            why = "no room above the tower (the top gnome would be inside a ceiling)";
                            return false;
                        }
                        vy = Launch(_body.TowerJumpHeight);
                    }
                    else
                    {
                        feet = Settle(places.helper + Vector3.up * 0.03f) + Vector3.up * _body.SeatHeight;
                        if (!TowerHeadroom(feet))
                        {
                            why = "no room above the tower (the rider would be inside a ceiling)";
                            return false;
                        }
                        vy = Launch(_body.TowerJumpHeight);
                    }

                    break;
            }

            var fixedKnock = link.kind == HeightLinkKind.Throw;
            var knock = link.kind == HeightLinkKind.Boost ? _body.BoostForward
                : fixedKnock ? KnockbackSpeedForDistance(_body.ThrowDistance, 2f * vy / Mathf.Max(-_body.Gravity, 0.01f))
                : link.NeedsPartner || link.kind == HeightLinkKind.Tower3Human ? _body.DismountForward : 0f;
            var throwLink = link.NeedsPartner || link.kind == HeightLinkKind.Tower3Human;
            var lastDir = goal - feet;
            lastDir.y = 0f;
            lastDir = lastDir.sqrMagnitude > 0.0001f ? lastDir.normalized : link.destination - link.origin;
            var knockDir = lastDir; // A throw leaves along the direction from the thrower to the spot; the rider only steers on top of it.
            var airborne = vy > 0f || throwLink;
            var lastJump = -999f;
            for (var t = 0f; t < MaxSimSeconds; t += SimStep)
            {
                // Horizontal: the walking input (PlayerMovement applies it in the air too) plus the decaying knockback. The bot keeps its
                // heading when it passes the goal; a thrown gnome stops steering once it is over it.
                var flat = goal - feet;
                flat.y = 0f;
                var distance = flat.magnitude;
                if (distance > 0.02f)
                    lastDir = flat / distance;

                var input = throwLink ? Mathf.Min(_body.WalkSpeed * SimStep, distance) : _body.WalkSpeed * SimStep;
                var move = lastDir * input + (fixedKnock ? knockDir : lastDir) * (knock * SimStep);
                var stepLength = move.magnitude;
                if (stepLength > 0f)
                {
                    if (!CapsuleHit(feet, move / stepLength, stepLength + 0.01f, out var wall) || wall.normal.y >= 0.7f)
                        feet += move;
                    else
                        if (feet.y >= wallY)
                        {
                            wallY = feet.y;
                            lastWall = $"{wall.collider.name} (top {wall.collider.bounds.max.y:0.00}) at feet y {feet.y:0.00} normal {wall.normal.x:0.0},{wall.normal.y:0.0},{wall.normal.z:0.0}";
                        }
                }

                knock = Mathf.Max(0f, knock - (airborne ? _body.KnockAirDrag : _body.KnockGroundDrag) * SimStep);
                vy += _body.Gravity * SimStep;
                var dy = vy * SimStep;
                if (dy > 0f)
                {
                    airborne = true;
                    if (CapsuleHit(feet, Vector3.up, dy, out var roof, 0.01f))
                    {
                        vy = 0f;
                        ceiling = roof.collider.name;
                    }
                    else
                    {
                        feet.y += dy;
                        maxY = Mathf.Max(maxY, feet.y);
                    }
                    continue;
                }

                if (CapsuleHit(feet, Vector3.down, -dy + 0.005f, out var floor, 0.01f) && floor.normal.y > 0.7f)
                {
                    feet.y -= Mathf.Max(0f, floor.distance - 0.005f);
                    vy = 0f;
                    airborne = false;
                    if (Mathf.Abs(feet.y - goal.y) <= 0.1f && OnIsland(feet, link.toIsland))
                    {
                        // Standing on the lip with the centre past the edge is not support yet: the gnome keeps steering onto the ledge.
                        if (Physics.Raycast(feet + Vector3.up * 0.1f, Vector3.down, out var ground, 0.3f, _body.Mask, QueryTriggerInteraction.Ignore)
                            && ground.distance - 0.1f < SupportTolerance)
                        {
                            landing = feet;
                            why = null;
                            return true;
                        }

                        continue;
                    }

                    if (throwLink)
                    {
                        why = $"lands on {floor.collider.name} at ({feet.x:0.00}, {feet.y:0.00}, {feet.z:0.00}), not on the destination";
                        return false;
                    }

                    // A jump pressed against a ledge is tried again after the bot's jump cooldown, as the navigator does.
                    if (link.kind == HeightLinkKind.Jump && link.height > WalkAcross && t - lastJump >= BotBalance.Current.jumpCooldown)
                    {
                        vy = Launch(_body.JumpHeight);
                        lastJump = t;
                    }

                    continue;
                }

                airborne = true;
                feet.y += dy;
                maxY = Mathf.Max(maxY, feet.y);
                if (feet.y < Mathf.Min(link.origin.y, goal.y) - 1f)
                {
                    why = "falls past the destination";
                    return false;
                }
            }

            why = $"does not reach the destination in time (ends at {feet.x:0.00}, {feet.y:0.00}, {feet.z:0.00}; last wall {lastWall}; max y {maxY:0.00}; ceiling {ceiling}; jump {_body.JumpHeight:0.00} g {_body.Gravity:0.0} walk {_body.WalkSpeed:0.0})";
            return false;
        }

        // The NavMesh floats a few cm above the floor: a standing gnome rests on the collider, not on the mesh.
        private static Vector3 Settle(Vector3 feet)
        {
            if (CapsuleHit(feet, Vector3.down, 0.3f, out var floor, 0.01f) && floor.normal.y > 0.7f)
                feet.y -= Mathf.Max(0f, floor.distance - 0.005f);

            return feet;
        }

        private static bool CapsuleHit(Vector3 feet, Vector3 direction, float distance, out RaycastHit hit, float shrink = 0f)
        {
            var bottom = feet + Vector3.up * _body.Bottom;
            var top = feet + Vector3.up * _body.Top;
            return Physics.CapsuleCast(bottom, top, _body.Radius - shrink, direction, out hit, distance, _body.Mask, QueryTriggerInteraction.Ignore);
        }
    }
}
