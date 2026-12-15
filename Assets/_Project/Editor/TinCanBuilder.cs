// Editor-only tool (Bryan: "las latas por ahora con modelos simples de prueba").
// Menu GnoMore/Pruebas/Crear lata de prueba: builds Prefabs/Items/Lata.prefab from the matches item (same NetworkObject, Rigidbody and
// Carryable setup), swaps its look for a red cylinder, drops the Matches behaviour and adds TinCan. Run it again to rebuild the prefab.
// Menu GnoMore/Pruebas/Colocar 3 latas: puts three cans in the open scene, around the selected object or the scene view centre (undoable).
using BetterTogether.Fireplace;
using BetterTogether.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BetterTogether.EditorTools
{
    public static class TinCanBuilder
    {
        private const string SourcePath = "Assets/_Project/Prefabs/Items/Matches.prefab";
        private const string PrefabPath = "Assets/_Project/Prefabs/Items/Lata.prefab";
        private const string MaterialPath = "Assets/_Project/Prefabs/Items/Mat_LataPrueba.mat";
        private const string LogPrefix = "[TinCanBuilder]";

        // A soda can: 6.6 cm across, 12 cm tall (the built-in cylinder is 1 m across and 2 m tall).
        private static readonly Vector3 CanSize = new(0.066f, 0.12f, 0.066f);
        private static readonly Color CanColor = new(0.85f, 0.12f, 0.1f);

        [MenuItem("GnoMore/Pruebas/Crear lata de prueba")]
        public static void Build()
        {
            var root = PrefabUtility.LoadPrefabContents(SourcePath);
            try
            {
                root.name = "Lata";
                var matches = root.GetComponent<Matches>();
                if (matches != null)
                    Object.DestroyImmediate(matches);

                var carryable = root.GetComponent<Carryable>();
                if (carryable == null)
                {
                    Debug.LogError($"{LogPrefix} {SourcePath} has no Carryable; nothing built.");
                    return;
                }

                var serialized = new SerializedObject(carryable);
                var displayName = serialized.FindProperty("_displayName");
                if (displayName != null)
                    displayName.stringValue = "lata";
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var renderer = root.GetComponentInChildren<MeshRenderer>();
                if (renderer == null || renderer.transform == root.transform)
                {
                    Debug.LogError($"{LogPrefix} The matches item has no child mesh to reshape; nothing built.");
                    return;
                }

                // The look: the built-in cylinder, sized like a can, standing on the item's origin.
                var visual = renderer.transform;
                var filter = visual.GetComponent<MeshFilter>();
                if (filter != null)
                    filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
                visual.SetLocalPositionAndRotation(new Vector3(0f, CanSize.y * 0.5f, 0f), Quaternion.identity);
                visual.localScale = new Vector3(CanSize.x, CanSize.y * 0.5f, CanSize.z);
                renderer.sharedMaterial = CanMaterial();

                if (root.TryGetComponent<BoxCollider>(out var box))
                {
                    box.center = new Vector3(0f, CanSize.y * 0.5f, 0f);
                    box.size = CanSize;
                }

                if (root.GetComponent<TinCan>() == null)
                    root.AddComponent<TinCan>();

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log($"{LogPrefix} Built {PrefabPath}. Place cans with GnoMore/Pruebas/Colocar 3 latas.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [MenuItem("GnoMore/Pruebas/Colocar 3 latas")]
        public static void PlaceThree()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                Build();
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (prefab == null)
                    return;
            }

            var center = Selection.activeTransform != null ? Selection.activeTransform.position
                : SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
            for (var i = 0; i < 3; i++)
            {
                var can = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                Undo.RegisterCreatedObjectUndo(can, "Colocar latas");
                var offset = Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward * 0.6f;
                can.transform.position = center + offset + Vector3.up * 0.05f;
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"{LogPrefix} Placed 3 cans around {center}.");
        }

        private static Material CanMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null)
                return material;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { name = "Mat_LataPrueba" };
            material.SetColor("_BaseColor", CanColor);
            material.color = CanColor;
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", 0.6f);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", 0.7f);
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }
    }
}
