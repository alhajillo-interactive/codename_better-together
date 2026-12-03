// Editor helpers shared by the V2 level builders (kept from the V1 AbrazoLevelBuilder when V1 was removed):
// SetGameplayScene makes MainMenu's ConnectionManager load a scene as the match (and adds it to the build), and
// AddTravesuraPoint creates one TravesuraPoint with its marker sphere.
using System.Collections.Generic;
using BetterTogether.Match;
using BetterTogether.Networking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BetterTogether.EditorTools.V2
{
    public static class GameplaySceneSetup
    {
        private const string LogPrefix = "[GameplaySceneSetup]";
        private const string MainMenuPath = "Assets/_Project/Scenes/MainMenu.unity";
        private const float MarkerSize = 0.3f;
        private const float MarkerColliderRadius = 0.5f;

        /// <summary>Sets <paramref name="scenePath"/> as MainMenu's gameplay scene and makes sure it is in the build.</summary>
        internal static void SetGameplayScene(string scenePath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning($"{LogPrefix} Leave Play Mode first.");
                return;
            }

            var asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
            if (asset == null)
            {
                Debug.LogWarning($"{LogPrefix} {scenePath} does not exist; build it first.");
                return;
            }

            AddToBuildSettings(scenePath);
            if (HasForeignDirtyScene(MainMenuPath))
                return;

            var menu = EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Single);
            var manager = Object.FindFirstObjectByType<ConnectionManager>(FindObjectsInactive.Include);
            if (manager == null)
            {
                Debug.LogWarning($"{LogPrefix} No ConnectionManager in {MainMenuPath}.");
                return;
            }

            var serialized = new SerializedObject(manager);
            var property = serialized.FindProperty("_gameplayScene");
            var assetField = property?.FindPropertyRelative("asset");
            var guidField = property?.FindPropertyRelative("guid");
            if (assetField == null || guidField == null)
            {
                Debug.LogError($"{LogPrefix} ConnectionManager._gameplayScene has an unexpected layout.");
                return;
            }

            assetField.objectReferenceValue = asset;
            guidField.stringValue = AssetDatabase.AssetPathToGUID(scenePath);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(menu);
            EditorSceneManager.SaveScene(menu);
            Debug.Log($"{LogPrefix} MainMenu now loads {scenePath} as the gameplay scene.");
        }

        /// <summary>Creates the TravesuraPoint <paramref name="index"/> of prank <paramref name="travesura"/> with its marker.</summary>
        internal static void AddTravesuraPoint(Transform parent, int travesura, int index, Vector3 position, string prompt,
            string itemTag, Material material)
        {
            var go = new GameObject($"Punto_{travesura}_{index}") { layer = LayerMask.NameToLayer("NoCollision") };
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.AddComponent<SphereCollider>().radius = MarkerColliderRadius;

            var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.name = "Marca";
            visual.transform.SetParent(go.transform, false);
            visual.transform.localScale = Vector3.one * MarkerSize;
            visual.GetComponent<Renderer>().sharedMaterial = material;

            var point = go.AddComponent<TravesuraPoint>();
            var so = new SerializedObject(point);
            so.FindProperty("_travesura").intValue = travesura;
            so.FindProperty("_point").intValue = index;
            so.FindProperty("_prompt").stringValue = prompt;
            so.FindProperty("_requiredItemTag").stringValue = itemTag ?? "";
            so.FindProperty("_marker").objectReferenceValue = visual;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var scene in scenes)
            {
                if (scene.path != path)
                    continue;

                if (!scene.enabled)
                {
                    scene.enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                }

                return;
            }

            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static bool HasForeignDirtyScene(string allowedPath)
        {
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isDirty && scene.path != allowedPath)
                {
                    Debug.LogWarning($"{LogPrefix} {scene.path} has unsaved changes; save it and run again.");
                    return true;
                }
            }

            return false;
        }
    }
}
