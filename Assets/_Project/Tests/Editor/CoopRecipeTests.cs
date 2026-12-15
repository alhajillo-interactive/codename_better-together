// B2.2 recipe test. Opens AlturasRed additively and checks that every step of every CoopRecipe finds its CoopSpot, and that every
// Approach / Base / Flyer spot can be reached over the Gnomo NavMesh from a gnome spawn. While the spots (or recipes, or the baked
// NavMesh) do not exist yet the test is Inconclusive, never red: run GnoMore/V2/Bots/Colocar CoopSpots en Alturas first.
// The test assembly cannot see the game scripts (they live in Assembly-CSharp), so spots and recipes are read through SerializedObject.
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace BetterTogether.Tests
{
    public class CoopRecipeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/V2/AlturasRed.unity";
        private const string RecipesFolder = "Assets/_Project/Settings/V2/Bots";
        private const string RootName = "BotCoopSpots";
        private const string SpawnName = "GnomeSpawn1";
        private const string GnomeAgent = "Gnomo";
        private const int KindApproach = 0;
        private const int KindBase = 1;
        private const int KindFlyer = 2;

        private struct SpotInfo
        {
            public Vector3 Position;
            public int Kind;
        }

        [Test]
        public void EveryStepFindsItsSpot_AndPlacesAreReachable()
        {
            var recipes = LoadRecipes();
            if (recipes.Count == 0)
                Assert.Inconclusive($"No CoopRecipe assets in {RecipesFolder} yet: run GnoMore/V2/Bots/Colocar CoopSpots en Alturas.");

            var scene = SceneManager.GetSceneByPath(ScenePath);
            var opened = false;
            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                opened = true;
            }

            try
            {
                var spots = new Dictionary<string, SpotInfo>();
                var spawn = Vector3.zero;
                var hasSpawn = false;
                foreach (var go in scene.GetRootGameObjects())
                {
                    if (go.name == RootName)
                        CollectSpots(go, spots);

                    foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == SpawnName)
                        {
                            spawn = t.position;
                            hasSpawn = true;
                        }
                    }
                }

                if (spots.Count == 0)
                    Assert.Inconclusive($"The scene has no CoopSpots under {RootName} yet: run GnoMore/V2/Bots/Colocar CoopSpots en Alturas and save the scene.");

                var missing = new List<string>();
                foreach (var recipe in recipes)
                {
                    var steps = recipe.FindProperty("_steps");
                    var recipeId = recipe.FindProperty("_id").stringValue;
                    for (var i = 0; i < steps.arraySize; i++)
                    {
                        var spotId = steps.GetArrayElementAtIndex(i).FindPropertyRelative("spotId").stringValue;
                        if (!string.IsNullOrEmpty(spotId) && !spots.ContainsKey(spotId))
                            missing.Add($"{recipeId} step {i}: {spotId}");
                    }
                }

                Assert.IsEmpty(missing, "Steps whose CoopSpot is not in the scene:\n" + string.Join("\n", missing));

                if (!TryGetGnomeAgent(out var agentId))
                    Assert.Inconclusive("The Gnomo NavMesh agent type does not exist: run GnoMore/V2/Bots/Hornear NavMesh del gnomo.");

                if (!hasSpawn)
                    Assert.Inconclusive($"No {SpawnName} in the scene to start the reachability check from.");

                var filter = new NavMeshQueryFilter { agentTypeID = agentId, areaMask = NavMesh.AllAreas };
                if (!NavMesh.SamplePosition(spawn, out var start, 2f, filter))
                    Assert.Inconclusive("The Gnomo NavMesh is not baked in the scene (no mesh near the gnome spawn).");

                var unreachable = new List<string>();
                var path = new NavMeshPath();
                foreach (var pair in spots)
                {
                    var kind = pair.Value.Kind;
                    if (kind != KindApproach && kind != KindBase && kind != KindFlyer)
                        continue;

                    if (!NavMesh.SamplePosition(pair.Value.Position, out var end, 1f, filter)
                        || !NavMesh.CalculatePath(start.position, end.position, filter, path)
                        || path.status != NavMeshPathStatus.PathComplete)
                        unreachable.Add(pair.Key);
                }

                Assert.IsEmpty(unreachable, "Spots not reachable over the Gnomo NavMesh from the gnome spawn:\n" + string.Join("\n", unreachable));
            }
            finally
            {
                if (opened)
                    EditorSceneManager.CloseScene(scene, true);
            }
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

        private static void CollectSpots(GameObject root, Dictionary<string, SpotInfo> spots)
        {
            foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null || behaviour.GetType().Name != "CoopSpot")
                    continue;

                var so = new SerializedObject(behaviour);
                var id = so.FindProperty("_id").stringValue;
                if (!string.IsNullOrEmpty(id))
                    spots[id] = new SpotInfo { Position = behaviour.transform.position, Kind = so.FindProperty("_kind").enumValueIndex };
            }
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
