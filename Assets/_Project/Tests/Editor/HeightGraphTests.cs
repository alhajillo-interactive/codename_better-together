// B5.1 height graph test. Opens AlturasRed additively and checks every link of Resources/BotHeightGraph: both ends are on the Gnomo
// NavMesh, the origin is reachable on foot from the anchor of its island, the destination is reachable from the anchor of its own island,
// and both stand on the ground (support within 5 cm). The physical validation itself ran when the tool generated the graph, so every
// stored link already passed it. Inconclusive (never red) while the graph or the NavMesh do not exist: run GnoMore/V2/Bots/Generar grafo
// de alturas first. The test assembly cannot see the game scripts, so the asset is read through SerializedObject.
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace BetterTogether.Tests
{
    public class HeightGraphTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/V2/AlturasRed.unity";
        private const string GraphPath = "Assets/_Project/Resources/BotHeightGraph.asset";
        private const string GnomeAgent = "Gnomo";

        [Test]
        public void EveryLinkIsReachableAndSupported()
        {
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(GraphPath);
            if (asset == null)
                Assert.Inconclusive("No height graph yet: run GnoMore/V2/Bots/Generar grafo de alturas.");

            var graph = new SerializedObject(asset);
            var islands = graph.FindProperty("_islands");
            var links = graph.FindProperty("_links");
            if (links.arraySize == 0)
                Assert.Inconclusive("The height graph has no links.");

            var scene = SceneManager.GetSceneByPath(ScenePath);
            var opened = false;
            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                opened = true;
            }

            try
            {
                var agentId = int.MinValue;
                for (var i = 0; i < NavMesh.GetSettingsCount(); i++)
                {
                    var id = NavMesh.GetSettingsByIndex(i).agentTypeID;
                    if (NavMesh.GetSettingsNameFromID(id) == GnomeAgent)
                        agentId = id;
                }

                if (agentId == int.MinValue)
                    Assert.Inconclusive("The Gnomo NavMesh agent type does not exist.");

                var filter = new NavMeshQueryFilter { agentTypeID = agentId, areaMask = NavMesh.AllAreas };
                var path = new NavMeshPath();
                var failures = new System.Collections.Generic.List<string>();
                var mask = LayerMask.GetMask("Environment");
                // An additively opened scene has not pushed its colliders to PhysX yet in Edit Mode.
                Physics.SyncTransforms();
                for (var i = 0; i < links.arraySize; i++)
                {
                    var link = links.GetArrayElementAtIndex(i);
                    var from = islands.GetArrayElementAtIndex(link.FindPropertyRelative("fromIsland").intValue).FindPropertyRelative("anchor").vector3Value;
                    var to = islands.GetArrayElementAtIndex(link.FindPropertyRelative("toIsland").intValue).FindPropertyRelative("anchor").vector3Value;
                    var origin = link.FindPropertyRelative("origin").vector3Value;
                    var destination = link.FindPropertyRelative("destination").vector3Value;
                    var kindName = link.FindPropertyRelative("kind").enumNames[link.FindPropertyRelative("kind").enumValueIndex];
                    var label = $"link {i} ({kindName})";
                    if (kindName == "Pad")
                    {
                        // B6: a pad link starts on top of a LaunchPad (no NavMesh there); only the landing is checked here, the flight is
                        // re-simulated by RevalidateAsset below.
                        if (!NavMesh.SamplePosition(destination, out var padEnd, 0.5f, filter) || !Supported(destination, mask))
                            failures.Add(label + ": the landing is off the NavMesh or not on the ground");

                        continue;
                    }

                    if (!NavMesh.SamplePosition(origin, out var o, 0.5f, filter) || !NavMesh.SamplePosition(destination, out var d, 0.5f, filter))
                    {
                        failures.Add(label + ": an end is off the NavMesh");
                        continue;
                    }

                    if (!NavMesh.SamplePosition(from, out var fromHit, 0.5f, filter) || !NavMesh.CalculatePath(fromHit.position, o.position, filter, path) || path.status != NavMeshPathStatus.PathComplete)
                        failures.Add(label + ": origin not reachable from its island");

                    if (!NavMesh.SamplePosition(to, out var toHit, 0.5f, filter) || !NavMesh.CalculatePath(toHit.position, d.position, filter, path) || path.status != NavMeshPathStatus.PathComplete)
                        failures.Add(label + ": destination not reachable from its island");

                    if (!Supported(origin, mask) || !Supported(destination, mask))
                        failures.Add(label + ": an end does not stand on the ground");
                }

                // The real validation of the generator (places of the route, trajectory of the verb, island of the landing).
                var builder = System.Type.GetType("BetterTogether.EditorTools.V2.HeightGraphBuilder, Assembly-CSharp-Editor");
                var method = builder?.GetMethod("RevalidateAsset", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                Assert.IsNotNull(method, "HeightGraphBuilder.RevalidateAsset not found");
                failures.AddRange((string[])method.Invoke(null, new object[] { asset }));

                Assert.IsEmpty(failures, string.Join("\n", failures));
            }
            finally
            {
                if (opened)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        // ---- B6 ----

        private const string GraphType = "BetterTogether.Bot.BotHeightGraph, Assembly-CSharp";
        private const string LinkType = "BetterTogether.Bot.HeightLink, Assembly-CSharp";
        private const string KindType = "BetterTogether.Bot.HeightLinkKind, Assembly-CSharp";

        [Test]
        public void NewLinkKindsSerializeAndOldValuesKeepTheirNumber()
        {
            var linkType = System.Type.GetType(LinkType);
            var kindType = System.Type.GetType(KindType);
            Assert.IsNotNull(linkType);
            Assert.IsNotNull(kindType);

            // The asset serialized before B6 stores these numbers: new kinds go at the end.
            Assert.AreEqual(4, System.Convert.ToInt32(System.Enum.Parse(kindType, "PullUp")));
            Assert.AreEqual(5, System.Convert.ToInt32(System.Enum.Parse(kindType, "Throw")));
            Assert.AreEqual(6, System.Convert.ToInt32(System.Enum.Parse(kindType, "Pad")));
            Assert.AreEqual(7, System.Convert.ToInt32(System.Enum.Parse(kindType, "Tower3Human")));

            // An old link (no padIndex in the data) loads with padIndex 0: that only counts as a pad number when the kind is Pad.
            var old = JsonUtility.FromJson("{\"fromIsland\":1,\"toIsland\":2,\"kind\":5}", linkType);
            var padIndexField = linkType.GetField("padIndex");
            Assert.IsNotNull(padIndexField, "HeightLink.padIndex missing");
            Assert.AreEqual(0, (int)padIndexField.GetValue(old));
            var padIndexProperty = linkType.GetProperty("PadIndex");
            Assert.AreEqual(-1, (int)padIndexProperty.GetValue(old), "a Throw link has no pad");

            var pad = JsonUtility.FromJson("{\"kind\":6}", linkType);
            Assert.AreEqual(0, (int)padIndexProperty.GetValue(pad), "0 is a valid pad number when the kind is Pad");
            padIndexField.SetValue(pad, 3);
            Assert.AreEqual(3, (int)padIndexProperty.GetValue(pad));

            var tower = JsonUtility.FromJson("{\"kind\":7}", linkType);
            Assert.IsTrue((bool)linkType.GetProperty("NeedsHuman").GetValue(tower));
            Assert.IsFalse((bool)linkType.GetProperty("NeedsHuman").GetValue(old));
            Assert.IsTrue((bool)linkType.GetProperty("NeedsPartner").GetValue(old), "Throw needs a partner");
            Assert.IsFalse((bool)linkType.GetProperty("NeedsPartner").GetValue(pad), "Pad is a solo link");
        }

        [Test]
        public void RouteWithoutAllowHumanNeverStartsWithTower3Human()
        {
            WithGraphAndScene((asset, filter, anchors) =>
            {
                var tryRoute = asset.GetType().GetMethod("TryRoute");
                var kindProperty = asset.GetType().GetProperty("Links").PropertyType.GetElementType().GetField("kind");
                var links = (System.Array)asset.GetType().GetProperty("Links").GetValue(asset);
                for (var a = 0; a < anchors.Length; a++)
                {
                    for (var b = 0; b < anchors.Length; b++)
                    {
                        if (a == b)
                            continue;

                        var args = new object[] { anchors[a], anchors[b], filter, -1, false, null, 0f };
                        if (!(bool)tryRoute.Invoke(asset, args))
                            continue;

                        var first = links.GetValue((int)args[3]);
                        Assert.AreNotEqual("Tower3Human", kindProperty.GetValue(first).ToString(), $"route {a}->{b} starts with a tower of three for a human");
                    }
                }
            });
        }

        [Test]
        public void ToldoIsReachableFromTheGroundWhenThereAreThrowLinks()
        {
            WithGraphAndScene((asset, filter, anchors) =>
            {
                var links = (System.Array)asset.GetType().GetProperty("Links").GetValue(asset);
                var kindField = links.GetType().GetElementType().GetField("kind");
                var throws = 0;
                foreach (var link in links)
                {
                    if (kindField.GetValue(link).ToString() == "Throw")
                        throws++;
                }

                if (throws == 0)
                    Assert.Inconclusive("The graph has no Throw links: regenerate it (GnoMore/V2/Bots/Generar grafo de alturas).");

                var toldo = GameObject.Find("Toldo");
                var spawn = GameObject.Find("GnomeSpawn1");
                if (toldo == null || spawn == null)
                    Assert.Inconclusive("AlturasRed has no Toldo or GnomeSpawn1.");

                var bounds = new Bounds(toldo.transform.position, Vector3.zero);
                foreach (var r in toldo.GetComponentsInChildren<Renderer>())
                    bounds.Encapsulate(r.bounds);

                var top = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                var hasUp = NavMesh.SamplePosition(top, out var up, 1.5f, filter);
                var hasGround = NavMesh.SamplePosition(spawn.transform.position, out var ground, 1.5f, filter);
                if (!hasUp || !hasGround)
                    Assert.Inconclusive("No Gnomo NavMesh under the Toldo or the spawn.");

                var args = new object[] { ground.position, up.position, filter, -1, false, null, 0f };
                Assert.IsTrue((bool)asset.GetType().GetMethod("TryRoute").Invoke(asset, args), "no chain of links from the ground to the Toldo");
            });
        }

        // Opens AlturasRed additively with the graph asset and the island anchors; Inconclusive while any of them is missing.
        private static void WithGraphAndScene(System.Action<ScriptableObject, NavMeshQueryFilter, Vector3[]> body)
        {
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(GraphPath);
            if (asset == null || asset.GetType() != System.Type.GetType(GraphType))
                Assert.Inconclusive("No height graph yet: run GnoMore/V2/Bots/Generar grafo de alturas.");

            var islands = (System.Array)asset.GetType().GetProperty("Islands").GetValue(asset);
            if (islands.Length == 0)
                Assert.Inconclusive("The height graph has no islands.");

            var scene = SceneManager.GetSceneByPath(ScenePath);
            var opened = false;
            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                opened = true;
            }

            try
            {
                var agentId = int.MinValue;
                for (var i = 0; i < NavMesh.GetSettingsCount(); i++)
                {
                    var id = NavMesh.GetSettingsByIndex(i).agentTypeID;
                    if (NavMesh.GetSettingsNameFromID(id) == GnomeAgent)
                        agentId = id;
                }

                if (agentId == int.MinValue)
                    Assert.Inconclusive("The Gnomo NavMesh agent type does not exist.");

                var filter = new NavMeshQueryFilter { agentTypeID = agentId, areaMask = NavMesh.AllAreas };
                var anchorField = islands.GetType().GetElementType().GetField("anchor");
                var anchors = new Vector3[islands.Length];
                for (var i = 0; i < anchors.Length; i++)
                    anchors[i] = (Vector3)anchorField.GetValue(islands.GetValue(i));

                Physics.SyncTransforms();
                body(asset, filter, anchors);
            }
            finally
            {
                if (opened)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        // Link ends are NavMesh points, which sit up to a voxel height (~4 cm for the Gnomo agent) above the collider they stand on.
        private const float NavMeshSurfaceOffset = 0.06f;

        private static bool Supported(Vector3 point, int mask) =>
            Physics.Raycast(point + Vector3.up * 0.1f, Vector3.down, out var hit, 0.4f, mask, QueryTriggerInteraction.Ignore) && hit.distance - 0.1f < NavMeshSurfaceOffset;
    }
}
