// B3.4 test. Opens AlturasRed additively and checks that every prank of its TravesuraLayout has its points (one per PointCount, with
// the prompt filled), that a CoopRecipe plays it (CoopRecipe.Travesura = the entry index) and that the recipe is sound: every UsePoint
// step names a CoopSpot of kind Point that sits next to a TravesuraPoint of that prank, both slots use a different point, and every
// spot a bot has to stand on is reachable (over the Gnomo NavMesh from a gnome spawn, or, for a spot on a ledge, next to the Landing
// spot of the same recipe). While the tool has not been run yet the test is Inconclusive, never red: run
// GnoMore/V2/Bots/Colocar travesuras en Alturas. The test assembly cannot see the game scripts, so everything is read through
// SerializedObject (enum indexes follow the declaration order of CoopVerb / CoopSpotKind).
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace BetterTogether.Tests
{
    public class TravesurasAlturasTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/V2/AlturasRed.unity";
        private const string RecipesFolder = "Assets/_Project/Settings/V2/Bots";
        private const string SpawnName = "GnomeSpawn1";
        private const string GnomeAgent = "Gnomo";
        private const int KindsPointsEnum = 0;       // TravesuraLayout.Kind.Points
        private const int VerbUsePoint = 7;          // CoopVerb: GoTo, Face, WaitPartner, Boost, Climb, DismountJump, Throw, UsePoint, Hold
        private const int VerbGoTo = 0;
        private const int SpotLanding = 3;           // CoopSpotKind: Approach, Base, Flyer, Landing, Point, CarryEnd
        private const int SpotPoint = 4;
        private const float SpotToPoint = 2f;        // A bot stands at its spot: the point must be this close (m).
        private const float LedgeSpotToLanding = 1.5f;
        private const float LedgeSpotHeight = 0.3f;

        private struct SpotInfo
        {
            public Vector3 Position;
            public int Kind;
        }

        private struct PointInfo
        {
            public int Prank;
            public int Index;
            public Vector3 Position;
            public string Prompt;
        }

        [Test]
        public void EveryPrankHasItsPointsAndItsRecipe_AndPointSpotsAreReachable()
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
                SerializedObject layout = null;
                var points = new List<PointInfo>();
                var spots = new Dictionary<string, SpotInfo>();
                var spawn = Vector3.zero;
                var hasSpawn = false;
                foreach (var go in scene.GetRootGameObjects())
                {
                    foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (behaviour == null)
                            continue;

                        switch (behaviour.GetType().Name)
                        {
                            case "TravesuraLayout":
                                layout = new SerializedObject(behaviour);
                                break;
                            case "TravesuraPoint":
                                var pso = new SerializedObject(behaviour);
                                points.Add(new PointInfo
                                {
                                    Prank = pso.FindProperty("_travesura").intValue,
                                    Index = pso.FindProperty("_point").intValue,
                                    Position = behaviour.transform.position,
                                    Prompt = pso.FindProperty("_prompt").stringValue,
                                });
                                break;
                            case "CoopSpot":
                                var sso = new SerializedObject(behaviour);
                                var id = sso.FindProperty("_id").stringValue;
                                if (!string.IsNullOrEmpty(id))
                                    spots[id] = new SpotInfo { Position = behaviour.transform.position, Kind = sso.FindProperty("_kind").enumValueIndex };
                                break;
                        }
                    }

                    foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == SpawnName)
                        {
                            spawn = t.position;
                            hasSpawn = true;
                        }
                    }
                }

                if (layout == null)
                    Assert.Inconclusive("AlturasRed has no TravesuraLayout yet: run GnoMore/V2/Bots/Colocar travesuras en Alturas and save the scene.");

                var recipes = LoadRecipes();
                if (recipes.Count == 0)
                    Assert.Inconclusive($"No CoopRecipe assets in {RecipesFolder} yet: run GnoMore/V2/Bots/Colocar travesuras en Alturas.");

                var entries = layout.FindProperty("_entries");
                var problems = new List<string>();
                Assert.Greater(entries.arraySize, 0, "The TravesuraLayout has no entries.");
                Assert.AreEqual(entries.arraySize, layout.FindProperty("_needed").intValue, "_needed should equal the number of entries (B3.4).");

                var filter = default(NavMeshQueryFilter);
                var canNavigate = TryGetGnomeAgent(out var agentId) && hasSpawn;
                NavMeshHit start = default;
                if (canNavigate)
                {
                    filter = new NavMeshQueryFilter { agentTypeID = agentId, areaMask = NavMesh.AllAreas };
                    canNavigate = NavMesh.SamplePosition(spawn, out start, 2f, filter);
                }

                var path = new NavMeshPath();
                for (var prank = 0; prank < entries.arraySize; prank++)
                {
                    var entry = entries.GetArrayElementAtIndex(prank);
                    var label = entry.FindPropertyRelative("Label").stringValue;
                    if (entry.FindPropertyRelative("Kind").enumValueIndex != KindsPointsEnum)
                        continue; // Only the "Points" pranks have points and a recipe of ours.

                    var count = entry.FindPropertyRelative("PointCount").intValue;
                    for (var index = 0; index < count; index++)
                    {
                        if (!points.Exists(p => p.Prank == prank && p.Index == index))
                            problems.Add($"prank {prank} ({label}): point {index} is not in the scene");
                        else if (string.IsNullOrWhiteSpace(points.Find(p => p.Prank == prank && p.Index == index).Prompt))
                            problems.Add($"prank {prank} ({label}): point {index} has no prompt");
                    }

                    var recipe = recipes.Find(r => r.FindProperty("_travesura").intValue == prank);
                    if (recipe == null)
                    {
                        problems.Add($"prank {prank} ({label}): no CoopRecipe with _travesura = {prank}");
                        continue;
                    }

                    var recipeId = recipe.FindProperty("_id").stringValue;
                    var steps = recipe.FindProperty("_steps");
                    var usedPoints = new HashSet<int>();
                    var usesBySlot = new int[2];
                    for (var i = 0; i < steps.arraySize; i++)
                    {
                        var step = steps.GetArrayElementAtIndex(i);
                        var verb = step.FindPropertyRelative("verb").enumValueIndex;
                        var spotId = step.FindPropertyRelative("spotId").stringValue;
                        if (!string.IsNullOrEmpty(spotId) && !spots.ContainsKey(spotId))
                        {
                            problems.Add($"{recipeId} step {i}: spot {spotId} is not in the scene");
                            continue;
                        }

                        if (verb == VerbUsePoint)
                        {
                            var slot = step.FindPropertyRelative("slot").enumValueIndex;
                            usesBySlot[slot & 1]++;
                            var spot = spots[spotId];
                            if (spot.Kind != SpotPoint)
                                problems.Add($"{recipeId} step {i}: UsePoint spot {spotId} should be of kind Point");

                            var near = NearestPoint(points, prank, spot.Position, out var pointIndex);
                            if (near > SpotToPoint)
                                problems.Add($"{recipeId} step {i}: spot {spotId} is {near:0.00} m from the nearest point of prank {prank} (max {SpotToPoint} m)");
                            else if (!usedPoints.Add(pointIndex))
                                problems.Add($"{recipeId}: two UsePoint steps use point {pointIndex}");
                        }
                    }

                    if (usesBySlot[0] != 1 || usesBySlot[1] != 1)
                        problems.Add($"{recipeId}: each slot must have exactly one UsePoint step (A {usesBySlot[0]}, B {usesBySlot[1]})");

                    if (usedPoints.Count != count)
                        problems.Add($"{recipeId}: its UsePoint steps cover {usedPoints.Count} of the {count} points of the prank");

                    if (!canNavigate)
                        continue;

                    // Every Point spot of the recipe: reachable on foot, or on a ledge next to the Landing spot of the same recipe.
                    for (var i = 0; i < steps.arraySize; i++)
                    {
                        var spotId = steps.GetArrayElementAtIndex(i).FindPropertyRelative("spotId").stringValue;
                        if (string.IsNullOrEmpty(spotId) || !spots.TryGetValue(spotId, out var spot) || spot.Kind != SpotPoint)
                            continue;

                        var onFoot = NavMesh.SamplePosition(spot.Position, out var end, 1f, filter)
                                     && NavMesh.CalculatePath(start.position, end.position, filter, path)
                                     && path.status == NavMeshPathStatus.PathComplete;
                        if (!onFoot && !NextToLanding(steps, spots, spot.Position))
                            problems.Add($"{recipeId}: spot {spotId} is neither reachable over the Gnomo NavMesh nor next to a Landing spot of the recipe");
                    }
                }

                Assert.IsEmpty(problems, "Problems with the pranks of AlturasRed:\n" + string.Join("\n", problems));
                if (!canNavigate)
                    Assert.Inconclusive("Pranks, points and recipes check out, but the Gnomo NavMesh (agent type or baked mesh near the gnome spawn) is missing: reachability was not checked.");
            }
            finally
            {
                if (opened)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static float NearestPoint(List<PointInfo> points, int prank, Vector3 position, out int index)
        {
            var best = float.MaxValue;
            index = -1;
            foreach (var p in points)
            {
                if (p.Prank != prank)
                    continue;

                var distance = Vector3.Distance(p.Position, position);
                if (distance < best)
                {
                    best = distance;
                    index = p.Index;
                }
            }

            return best;
        }

        private static bool NextToLanding(SerializedProperty steps, Dictionary<string, SpotInfo> spots, Vector3 position)
        {
            for (var i = 0; i < steps.arraySize; i++)
            {
                var step = steps.GetArrayElementAtIndex(i);
                if (step.FindPropertyRelative("verb").enumValueIndex != VerbGoTo)
                    continue;

                if (!spots.TryGetValue(step.FindPropertyRelative("spotId").stringValue, out var landing) || landing.Kind != SpotLanding)
                    continue;

                var flat = landing.Position - position;
                var height = Mathf.Abs(flat.y);
                flat.y = 0f;
                if (flat.magnitude <= LedgeSpotToLanding && height <= LedgeSpotHeight)
                    return true;
            }

            return false;
        }

        private static List<SerializedObject> LoadRecipes()
        {
            var list = new List<SerializedObject>();
            if (!AssetDatabase.IsValidFolder(RecipesFolder))
                return list;

            foreach (var guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { RecipesFolder }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null && asset.GetType().Name == "CoopRecipe")
                    list.Add(new SerializedObject(asset));
            }

            return list;
        }

        private static bool TryGetGnomeAgent(out int agentId)
        {
            var count = NavMesh.GetSettingsCount();
            for (var i = 0; i < count; i++)
            {
                var id = NavMesh.GetSettingsByIndex(i).agentTypeID;
                if (NavMesh.GetSettingsNameFromID(id) == GnomeAgent)
                {
                    agentId = id;
                    return true;
                }
            }

            agentId = 0;
            return false;
        }
    }
}
