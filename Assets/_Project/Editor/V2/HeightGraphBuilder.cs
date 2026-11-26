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

        private const float WeldSize = 0.05f;          // Same weld as GnomeNavMeshBaker.
        private const float MaxGap = 1f;               // Edges closer than this (horizontal) are linked.
        private const float SamplePitch = 0.25f;       // Spacing of the sample points along island edges.
        private const float MinSeparation = 1.5f;      // Links of one island pair are at least this far apart.
        private const int MaxLinksPerPair = 3;
        private const float JumpMax = 0.45f;
        private const float Tower2Max = 0.85f;
        private const float BoostMax = 1.2f;
        private const float WalkAcross = 0.05f;        // Smaller height difference: plain walk over a seam.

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
                                links.Add(link);
                                accepted++;
                                log.Append("  OK   ").Append(Describe(link)).Append('\n');
                            }
                            else
                            {
                                rejected++;
                                log.Append("  DROP ").Append(Describe(link)).Append(" -> ").Append(why).Append('\n');
                            }
                        }
                    }
                }
            }

            var islandData = new HeightIsland[islands.Count];
            for (var i = 0; i < islands.Count; i++)
                islandData[i] = new HeightIsland { anchor = islands[i].Anchor, bounds = islands[i].Bounds, area = islands[i].Area };

            Directory.CreateDirectory(AssetDir);
            var graph = AssetDatabase.LoadAssetAtPath<BotHeightGraph>(AssetPath);
            if (graph == null)
            {
                graph = ScriptableObject.CreateInstance<BotHeightGraph>();
                AssetDatabase.CreateAsset(graph, AssetPath);
            }

            graph.Configure(islandData, links.ToArray(), UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            EditorUtility.SetDirty(graph);
            AssetDatabase.SaveAssets();
            Debug.Log($"{LogPrefix} {islands.Count} islands, {accepted} links accepted, {rejected} rejected. Written to {AssetPath}.\n{log}");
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
                    if (l.fromIsland == at && !seen[l.toIsland] && l.kind != HeightLinkKind.PullUp)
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

            // Down: always possible in principle (no fall damage).
            yield return new HeightLink { fromIsland = highIsland, toIsland = lowIsland, origin = high, destination = low, height = height, kind = HeightLinkKind.Drop };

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
        }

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
                if (!Validate(graph.Links[i], out var why))
                    failures.Add($"link {i} {Describe(graph.Links[i])}: {why}");
            }

            return failures.ToArray();
        }

        // Validates a link from the real places (the same BotLinkRecipes computes) with the real trajectory of the verb: walking off (Drop),
        // a jump (PlayerMovement), the boost launch (GnomeAssist) or the tower hop (GnomeStack). The gnome is a capsule moved with gravity
        // against the colliders its layer collides with; pressed against a wall it does not advance (it slides up it), as a
        // CharacterController does. Accepted when it ends on the destination island supported within 2 cm.
        private static bool Validate(HeightLink link, out string why)
        {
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

                    var points = link.kind == HeightLinkKind.Boost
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
                    else
                    {
                        feet = Settle(places.helper + Vector3.up * 0.03f) + Vector3.up * _body.SeatHeight;
                        vy = Launch(_body.TowerJumpHeight);
                    }

                    break;
            }

            var knock =link.kind == HeightLinkKind.Boost ? _body.BoostForward
                : link.NeedsPartner ? _body.DismountForward : 0f;
            var throwLink = link.NeedsPartner;
            var lastDir = goal - feet;
            lastDir.y = 0f;
            lastDir = lastDir.sqrMagnitude > 0.0001f ? lastDir.normalized : link.destination - link.origin;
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
                var stepLength = input + knock * SimStep;
                if (stepLength > 0f)
                {
                    if (!CapsuleHit(feet, lastDir, stepLength + 0.01f, out var wall) || wall.normal.y >= 0.7f)
                        feet += lastDir * stepLength;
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
