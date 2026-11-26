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
                    var label = $"link {i} ({link.FindPropertyRelative("kind").enumNames[link.FindPropertyRelative("kind").enumValueIndex]})";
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

        // Link ends are NavMesh points, which sit up to a voxel height (~4 cm for the Gnomo agent) above the collider they stand on.
        private const float NavMeshSurfaceOffset = 0.06f;

        private static bool Supported(Vector3 point, int mask) =>
            Physics.Raycast(point + Vector3.up * 0.1f, Vector3.down, out var hit, 0.4f, mask, QueryTriggerInteraction.Ignore) && hit.distance - 0.1f < NavMeshSurfaceOffset;
    }
}
