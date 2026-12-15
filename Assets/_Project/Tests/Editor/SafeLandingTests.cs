// B3.2 test: every SafeLanding CoopSpot of AlturasRed lies on the Gnomo NavMesh, far from the cage and from the edge of the map.
// Inconclusive (never red) while the spots or the baked NavMesh do not exist: run GnoMore/V2/Bots/Colocar CoopSpots en Alturas first.
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace BetterTogether.Tests
{
    public class SafeLandingTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/V2/AlturasRed.unity";
        private const string RootName = "BotCoopSpots";
        private const string CageName = "Jaula";
        private const string GnomeAgent = "Gnomo";
        private const int KindSafeLanding = 6;          // CoopSpotKind.SafeLanding (the assembly cannot see the enum).
        private const float MinCageDistance = 8f;
        private const float MinEdge = 3f;
        private const float HalfWidth = 12f;            // The map is 24 x 20 centred on the origin (HeightsBlockoutBuilder).
        private const float HalfDepth = 10f;

        [Test]
        public void SafeLandings_AreOnNavMesh_FarFromCageAndEdge()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var opened = false;
            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                opened = true;
            }

            try
            {
                var landings = new List<(string id, Vector3 pos)>();
                var cage = Vector3.zero;
                var hasCage = false;
                foreach (var go in scene.GetRootGameObjects())
                {
                    if (go.name == RootName)
                    {
                        foreach (var b in go.GetComponentsInChildren<MonoBehaviour>(true))
                        {
                            if (b == null || b.GetType().Name != "CoopSpot")
                                continue;

                            var so = new SerializedObject(b);
                            if (so.FindProperty("_kind").enumValueIndex == KindSafeLanding)
                                landings.Add((so.FindProperty("_id").stringValue, b.transform.position));
                        }
                    }

                    foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == CageName || t.name == "GnomeCage")
                        {
                            cage = t.position;
                            hasCage = true;
                        }
                    }
                }

                if (landings.Count == 0)
                    Assert.Inconclusive("No SafeLanding spots in the scene yet: run GnoMore/V2/Bots/Colocar CoopSpots en Alturas and save the scene.");

                if (!hasCage)
                    Assert.Inconclusive("No cage (Jaula/GnomeCage) found in the scene to measure the distance from.");

                Assert.That(landings.Count, Is.InRange(10, 12), "The design asks for 10-12 safe landings.");

                var agentId = -1;
                for (var i = 0; i < NavMesh.GetSettingsCount(); i++)
                {
                    var id = NavMesh.GetSettingsByIndex(i).agentTypeID;
                    if (NavMesh.GetSettingsNameFromID(id) == GnomeAgent)
                        agentId = id;
                }

                if (agentId < 0)
                    Assert.Inconclusive("The Gnomo NavMesh agent type does not exist: run GnoMore/V2/Bots/Hornear NavMesh del gnomo.");

                var filter = new NavMeshQueryFilter { agentTypeID = agentId, areaMask = NavMesh.AllAreas };
                var problems = new List<string>();
                var anyMesh = false;
                foreach (var (id, pos) in landings)
                {
                    if (NavMesh.SamplePosition(pos, out var hit, 0.3f, filter))
                        anyMesh = true;
                    else
                        problems.Add($"{id}: not on the Gnomo NavMesh");

                    if (hasCage && Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(cage.x, cage.z)) <= MinCageDistance)
                        problems.Add($"{id}: within {MinCageDistance} m of the cage");

                    if (Mathf.Abs(pos.x) > HalfWidth - MinEdge || Mathf.Abs(pos.z) > HalfDepth - MinEdge)
                        problems.Add($"{id}: within {MinEdge} m of the map edge");
                }

                if (!anyMesh && problems.Count == landings.Count)
                    Assert.Inconclusive("The Gnomo NavMesh is not baked in the scene.");

                Assert.IsEmpty(problems, string.Join("\n", problems));
            }
            finally
            {
                if (opened)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
