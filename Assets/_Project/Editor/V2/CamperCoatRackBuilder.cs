// V2 editor tool: the camper's coat rack for the burrow lobby (CamperCoatRack) and the glasses a volunteer wears.
// Menu: GnoMore/V2/Construir perchero del campista. Writes two prefabs in Resources (placed at run time, no scene edits):
// - GafasCampista: the final camper's own huge glasses (the model's "lentes", baked static from the intro puppet);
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
        private const string GlassesPath = Folder + "/GafasCampista.prefab";
        private const string GlassesMeshPath = "Assets/_Project/Models/V2/CampistaFinal/GafasPerchero.asset";
        private const string RackPath = Folder + "/PercheroCampista.prefab";
        private const int ItemLayer = 10;

        // Sizes (m): the rack is the camper's, human sized; the glasses hang low enough for a gnome to see them.
        private const float PoleHeight = 1.5f;
        private const float GlassesHeight = 0.95f;

        [MenuItem("GnoMore/V2/Construir perchero del campista")]
        public static void BuildMenu() => Debug.Log($"[Perchero] {Build()}");

        public static string Build()
        {
            var puppetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CampistaFinalAnimationBuilder.IntroPuppetPath);
            if (puppetPrefab == null)
                return "The camper's intro puppet (Campista_Intro) was not found.";

            // The glasses: the model's skinned "lentes" baked in its rest pose (with the camper's scale), centred on their bounds.
            var puppet = Object.Instantiate(puppetPrefab);
            var glasses = new GameObject("GafasCampista");
            try
            {
                SkinnedMeshRenderer lenses = null;
                foreach (var renderer in puppet.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (renderer.name == "lentes")
                        lenses = renderer;
                }

                if (lenses == null)
                    return "The camper model has no 'lentes' renderer.";

                // In world size (the puppet stands at the origin), centred on the lenses.
                var baked = Object.Instantiate(lenses.sharedMesh);
                baked.name = "GafasPerchero";
                var points = CampistaGlassesSwirl.WorldVertices(lenses);
                var center = Vector3.zero;
                for (var i = 0; i < points.Length; i++)
                    center += points[i];

                center /= Mathf.Max(1, points.Length);
                for (var i = 0; i < points.Length; i++)
                    points[i] -= center;
                baked.vertices = points;
                baked.boneWeights = null;
                baked.bindposes = new Matrix4x4[0];
                baked.RecalculateNormals();
                baked.RecalculateBounds();
                var mesh = CampistaGlassesSwirl.Save(baked, GlassesMeshPath);

                var copy = new GameObject("Lentes");
                copy.transform.SetParent(glasses.transform, false);
                copy.AddComponent<MeshFilter>().sharedMesh = mesh;
                var meshRenderer = copy.AddComponent<MeshRenderer>();
                meshRenderer.sharedMaterials = lenses.sharedMaterials;
                meshRenderer.shadowCastingMode = ShadowCastingMode.On;

                // The bottle-bottom swirl of the camper's own glasses.
                var swirl = new GameObject(CampistaGlassesSwirl.ChildName);
                swirl.transform.SetParent(glasses.transform, false);
                CampistaGlassesSwirl.Build(swirl, lenses, Matrix4x4.Translate(-center), "RemolinoPerchero");

                // The frame lives in the body mesh, so it is rebuilt: a dark, slightly bigger copy of the lenses just behind them
                // (the rim), a bridge and two temples.
                var size = mesh.bounds.size;
                var frameMaterial = S.Mat("MonturaGafas", "#221C2A", "#0E0A14");
                var rim = new GameObject("Montura");
                rim.transform.SetParent(glasses.transform, false);
                rim.AddComponent<MeshFilter>().sharedMesh = mesh;
                rim.AddComponent<MeshRenderer>().sharedMaterial = frameMaterial;
                rim.transform.localScale = new Vector3(1.12f, 1.35f, 1f);
                rim.transform.localPosition = Vector3.Scale(mesh.bounds.center, Vector3.one - rim.transform.localScale) + new Vector3(0f, 0f, -0.004f);
                Part(glasses.transform, PrimitiveType.Cube, "Puente", new Vector3(0f, size.y * 0.15f, 0f), new Vector3(size.x * 0.12f, size.y * 0.12f, size.x * 0.04f), frameMaterial);
                for (var side = -1; side <= 1; side += 2)
                    Part(glasses.transform, PrimitiveType.Cube, side < 0 ? "PatillaI" : "PatillaD", new Vector3(side * size.x * 0.53f, size.y * 0.2f, -size.x * 0.3f),
                        new Vector3(size.x * 0.04f, size.y * 0.1f, size.x * 0.6f), frameMaterial);
                PrefabUtility.SaveAsPrefabAsset(glasses, GlassesPath);
            }
            finally
            {
                Object.DestroyImmediate(glasses);
                Object.DestroyImmediate(puppet);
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
