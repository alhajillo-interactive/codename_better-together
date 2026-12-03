// V2 editor tool: the old man's coat rack for the burrow lobby (CamperCoatRack) and the glasses a volunteer wears.
// Menu: GnoMore/V2/Construir perchero del campista. Writes two prefabs in Resources (placed at run time, no scene edits):
// - GafasViejito: the old man's own huge glasses (the puppet's "Lentes" part, ViejitoPuppetBuilder);
// - PercheroCampista: a wooden stand with a pair of those glasses hanging from a hook, one collider on the Item layer (the
//   interaction mask), and the CamperCoatRack component. Nothing is modelled: primitives with the style's material and the
//   puppet's mesh. Idempotent.
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    public static class CamperCoatRackBuilder
    {
        private const string Folder = "Assets/_Project/Resources";
        private const string GlassesPath = Folder + "/GafasViejito.prefab";
        private const string RackPath = Folder + "/PercheroCampista.prefab";
        private const int ItemLayer = 10;

        // Sizes (m): the rack is the old man's, human sized; the glasses hang low enough for a gnome to see them.
        private const float PoleHeight = 1.5f;
        private const float GlassesHeight = 0.95f;

        [MenuItem("GnoMore/V2/Construir perchero del campista")]
        public static void BuildMenu() => Debug.Log($"[Perchero] {Build()}");

        public static string Build()
        {
            var puppet = AssetDatabase.LoadAssetAtPath<GameObject>(ViejitoPuppetBuilder.PrefabPath);
            var lenses = puppet != null ? FindChild(puppet.transform, "Lentes") : null;
            if (lenses == null)
                return "The old man's puppet (Lentes) was not found.";

            // The glasses, centred on their own bounds so they sit where they are placed.
            var glasses = new GameObject("GafasViejito");
            try
            {
                var copy = Object.Instantiate(lenses.gameObject, glasses.transform, false);
                copy.name = "Lentes";
                copy.transform.localPosition = Vector3.zero;
                copy.transform.localRotation = Quaternion.identity;
                copy.transform.localScale = Vector3.one;
                var bounds = copy.GetComponent<MeshFilter>().sharedMesh.bounds;
                copy.transform.localPosition = -bounds.center;
                PrefabUtility.SaveAsPrefabAsset(glasses, GlassesPath);
            }
            finally
            {
                Object.DestroyImmediate(glasses);
            }

            var glassesPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GlassesPath);
            var wood = S.Mat("Perchero", "#B06A3C", "#5E3B5A");
            var rack = new GameObject("PercheroCampista");
            try
            {
                Part(rack.transform, PrimitiveType.Cylinder, "Base", new Vector3(0f, 0.03f, 0f), new Vector3(0.5f, 0.03f, 0.5f), wood);
                Part(rack.transform, PrimitiveType.Cylinder, "Palo", new Vector3(0f, PoleHeight * 0.5f, 0f), new Vector3(0.07f, PoleHeight * 0.5f, 0.07f), wood);
                Part(rack.transform, PrimitiveType.Sphere, "Pomo", new Vector3(0f, PoleHeight + 0.03f, 0f), Vector3.one * 0.12f, wood);
                var hook = Part(rack.transform, PrimitiveType.Cylinder, "Gancho", new Vector3(0f, GlassesHeight + 0.14f, 0.12f), new Vector3(0.03f, 0.12f, 0.03f), wood);
                hook.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                // The glasses hang from the hook, facing out (towards the gnomes), a little tilted.
                var hanging = (GameObject)PrefabUtility.InstantiatePrefab(glassesPrefab, rack.transform);
                hanging.name = "GafasColgadas";
                hanging.transform.localPosition = new Vector3(0f, GlassesHeight, 0.2f);
                hanging.transform.localRotation = Quaternion.Euler(0f, 0f, 8f);

                var collider = rack.AddComponent<BoxCollider>();
                collider.center = new Vector3(0f, PoleHeight * 0.5f, 0.1f);
                collider.size = new Vector3(0.7f, PoleHeight, 0.6f);
                SetLayer(rack.transform, ItemLayer);

                var component = rack.AddComponent<BetterTogether.Match.CamperCoatRack>();
                var so = new SerializedObject(component);
                so.FindProperty("_glassesPrefab").objectReferenceValue = glassesPrefab;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(rack, RackPath);
            }
            finally
            {
                Object.DestroyImmediate(rack);
            }

            return "Coat rack and glasses built in Resources.";
        }

        private static GameObject Part(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return go;
        }

        private static void SetLayer(Transform root, int layer)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = layer;
        }

        private static Transform FindChild(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name)
                    return t;
            return null;
        }
    }
}
