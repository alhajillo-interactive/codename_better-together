// V2 editor tool: GnoMore > V2 > Lanzables > Repartir objetos lanzables en AlturasRed.
// Bryan (2026-12-16): "pon objetos que pueda lanzar no muy grandes y repartidos por el escenario". Adds small throwable items
// (stones, apples, pine cones, bananas) around the camp of Scenes/V2/AlturasRed.unity without touching the map prefab. Each one is a
// scene Carryable made from Prefabs/Items/Matches (like the repair items): one gnome carries it, and its right click throws it
// (Carryable.CanThrow / Carryable.Throw.cs: it knocks down a gnome it hits and angers the camper bot).
// Bryan (later that day): "agrega un poco mas de objetos que sean un poco mas grande todos": about half as big again, two more kinds
// (coconut, corn cob) and 20 spots.
// It also adds the game feel of throwing (ThrowJuice: trail, hit star, dust, words, hit stop, view kicks, sounds), wired to the
// gnome's cartoon effect materials (GnoMore > V2 > Efectos cartoon del gnomo) and existing sounds, and the aim arc (ThrowAim: the
// curve and the landing ring drawn while a gnome holds the right click to aim).
// Idempotent: the previous "Lanzables" root is removed and made again. Works with the scene open or closed (it opens it additively
// and saves it). The spots are a first proposal on the current Alturas layout (constants below): move them here and run it again.
using BetterTogether.Interaction;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BetterTogether.EditorTools.V2
{
    public static class ThrowablesBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/V2/AlturasRed.unity";
        private const string SourcePath = "Assets/_Project/Prefabs/Items/Matches.prefab";
        private const string MaterialFolder = "Assets/_Project/Prefabs/Items/Lanzables";
        private const string RootName = "Lanzables";
        private const string LogPrefix = "[ThrowablesBuilder]";

        private enum Kind { Stone, Apple, Cone, Banana, Coconut, Corn }

        // Where each item rests (world, metres; snapped to the NavMesh). Away from the car (0, 0, 5), the work bench (-1, 0, -7.5),
        // the oil (9, 0, 8), the camper's chair by the bench and the giant pine cone (-8, 0, -9), spread over both sides of the camp.
        private static readonly (Kind kind, Vector3 at)[] Spots =
        {
            (Kind.Stone, new Vector3(4f, 0f, -3f)),
            (Kind.Apple, new Vector3(-4f, 0f, -2f)),
            (Kind.Cone, new Vector3(8f, 0f, -2f)),
            (Kind.Banana, new Vector3(-3f, 0f, -11f)),
            (Kind.Stone, new Vector3(11f, 0f, 2f)),
            (Kind.Cone, new Vector3(-10f, 0f, 6f)),
            (Kind.Apple, new Vector3(3f, 0f, 12f)),
            (Kind.Stone, new Vector3(-5f, 0f, 12f)),
            (Kind.Banana, new Vector3(12f, 0f, -10f)),
            (Kind.Apple, new Vector3(-14f, 0f, -5f)),
            (Kind.Cone, new Vector3(7f, 0f, 14f)),
            (Kind.Banana, new Vector3(-15f, 0f, 10f)),
            (Kind.Coconut, new Vector3(-6f, 0f, 3f)),
            (Kind.Corn, new Vector3(3f, 0f, -12f)),
            (Kind.Coconut, new Vector3(14f, 0f, 6f)),
            (Kind.Corn, new Vector3(-11f, 0f, -1f)),
            (Kind.Stone, new Vector3(1f, 0f, -4f)),
            (Kind.Coconut, new Vector3(-1f, 0f, 14f)),
            (Kind.Corn, new Vector3(10f, 0f, 11f)),
            (Kind.Apple, new Vector3(-12f, 0f, -12f)),
        };

        [MenuItem("GnoMore/V2/Lanzables/Repartir objetos lanzables en AlturasRed")]
        public static void Build()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var openedHere = false;
            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                openedHere = true;
            }

            try
            {
                if (BuildIn(scene))
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    Debug.Log($"{LogPrefix} {Spots.Length} throwable items placed in {ScenePath}.");
                }
            }
            finally
            {
                if (openedHere)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static bool BuildIn(Scene scene)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath) == null)
            {
                Debug.LogError($"{LogPrefix} No {SourcePath}; nothing placed.");
                return false;
            }

            foreach (var sceneRoot in scene.GetRootGameObjects())
                if (sceneRoot.name == RootName)
                    Object.DestroyImmediate(sceneRoot);

            var rootGo = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            var root = rootGo.transform;
            AddJuice(root);
            var counts = new int[System.Enum.GetValues(typeof(Kind)).Length];
            foreach (var (kind, at) in Spots)
            {
                counts[(int)kind]++;
                var item = Item(root, kind, counts[(int)kind]);
                item.transform.SetPositionAndRotation(OnNavMesh(at) + Vector3.up * 0.02f, Quaternion.Euler(0f, (at.x * 37f + at.z * 53f) % 360f, 0f));
            }

            return true;
        }

        private static GameObject Item(Transform parent, Kind kind, int number)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.transform.SetParent(parent, false);
            var matches = go.GetComponent<BetterTogether.Fireplace.Matches>();
            if (matches != null)
                Object.DestroyImmediate(matches);
            for (var i = go.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(go.transform.GetChild(i).gameObject);

            var (name, displayName, box, shape, color) = Look(kind);
            go.name = $"{name}{number}";
            var carryable = new SerializedObject(go.GetComponent<Carryable>());
            carryable.FindProperty("_displayName").stringValue = displayName;
            carryable.FindProperty("_gnomesRequired").intValue = 1;
            carryable.FindProperty("_throwable").boolValue = true;
            carryable.ApplyModifiedPropertiesWithoutUndo();

            var collider = go.GetComponent<BoxCollider>();
            if (collider == null)
                collider = go.AddComponent<BoxCollider>();
            collider.size = box;
            collider.center = new Vector3(0f, box.y * 0.5f, 0f);

            // The look: a built-in shape sized to the box, with no collider of its own (the item's box is its only collider).
            var visual = GameObject.CreatePrimitive(shape);
            visual.name = "Modelo";
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(go.transform, false);
            visual.layer = go.layer;
            if (kind == Kind.Banana || kind == Kind.Corn)
            {
                // A capsule lying along x: the built-in capsule is 1 m across and 2 m tall along y.
                visual.transform.SetLocalPositionAndRotation(new Vector3(0f, box.y * 0.5f, 0f), Quaternion.Euler(0f, 0f, 90f));
                visual.transform.localScale = new Vector3(box.y, box.x * 0.5f, box.z);
            }
            else
            {
                visual.transform.SetLocalPositionAndRotation(new Vector3(0f, box.y * 0.5f, 0f), Quaternion.identity);
                visual.transform.localScale = kind == Kind.Cone ? new Vector3(box.x, box.y * 0.5f, box.z) : box;
            }

            visual.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(kind, color);
            SetMasterClient(go.GetComponent<NetworkObject>());
            return go;
        }

        private const string FxFolder = "Assets/_Project/Materials/V2";

        private static void AddJuice(Transform root)
        {
            var go = new GameObject("JuiceLanzables");
            go.transform.SetParent(root, false);
            var juice = new SerializedObject(go.AddComponent<ThrowJuice>());
            Assign(juice, "_puffMaterial", $"{FxFolder}/M2_FxPolvo.mat");
            Assign(juice, "_impactMaterial", $"{FxFolder}/M2_FxImpacto.mat");
            Assign(juice, "_trailMaterial", $"{FxFolder}/M2_FxEstela.mat");
            Assign(juice, "_sparkMaterial", $"{FxFolder}/M2_FxRaya.mat");
            Assign(juice, "_font", "Assets/_Project/Fonts/LilitaOne/LilitaOne-Regular SDF.asset");
            Assign(juice, "_fontMaterial", "Assets/_Project/Fonts/LilitaOne/LilitaOne-Regular SDF Outline.mat");
            Assign(juice, "_throwSound", "Assets/_Project/Audio/SFX/SFX_KickSwing.asset");
            Assign(juice, "_hitSound", "Assets/_Project/Audio/SFX/SFX_KickHit.asset");
            Assign(juice, "_confirmSound", "Assets/_Project/Audio/SFX/SFX_PhotoHit.asset");
            juice.ApplyModifiedPropertiesWithoutUndo();

            // The aim arc and landing ring shown while a gnome holds the right click (ThrowAim, shaders GnoMore/ThrowArc and
            // GnoMore/ThrowTarget). Their materials live next to the items' and are kept if they exist (tweak them there).
            var aim = new SerializedObject(go.AddComponent<ThrowAim>());
            aim.FindProperty("_arcMaterial").objectReferenceValue = ShaderMaterial("GnoMore/ThrowArc", "Mat_ArcoLanzamiento");
            aim.FindProperty("_targetMaterial").objectReferenceValue = ShaderMaterial("GnoMore/ThrowTarget", "Mat_DianaLanzamiento");
            aim.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material ShaderMaterial(string shaderName, string materialName)
        {
            var path = $"{MaterialFolder}/{materialName}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;

            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning($"{LogPrefix} Shader {shaderName} not found: {materialName} not made (no aim arc).");
                return null;
            }

            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/_Project/Prefabs/Items", "Lanzables");
            material = new Material(shader) { name = materialName };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void Assign(SerializedObject target, string property, string assetPath)
        {
            var asset = AssetDatabase.LoadAssetAtPath<Object>(assetPath);
            if (asset == null)
                Debug.LogWarning($"{LogPrefix} Missing {assetPath}: {property} stays empty (that part of the feel is skipped).");
            target.FindProperty(property).objectReferenceValue = asset;
        }

        // Name in the hierarchy, name shown to the players, collider box (m), shape and colour of each kind (about 1.5 times the first
        // sizes, Bryan wanted them all a bit bigger).
        private static (string name, string displayName, Vector3 box, PrimitiveType shape, Color color) Look(Kind kind) => kind switch
        {
            Kind.Stone => ("Piedra", "piedra", new Vector3(0.24f, 0.17f, 0.21f), PrimitiveType.Sphere, new Color(0.52f, 0.5f, 0.47f)),
            Kind.Apple => ("Manzana", "manzana", new Vector3(0.18f, 0.18f, 0.18f), PrimitiveType.Sphere, new Color(0.78f, 0.12f, 0.1f)),
            Kind.Cone => ("Pina", "piña", new Vector3(0.17f, 0.24f, 0.17f), PrimitiveType.Capsule, new Color(0.45f, 0.29f, 0.14f)),
            Kind.Coconut => ("Coco", "coco", new Vector3(0.26f, 0.24f, 0.26f), PrimitiveType.Sphere, new Color(0.36f, 0.22f, 0.12f)),
            Kind.Corn => ("Mazorca", "mazorca", new Vector3(0.3f, 0.1f, 0.1f), PrimitiveType.Capsule, new Color(0.98f, 0.75f, 0.15f)),
            _ => ("Platano", "plátano", new Vector3(0.32f, 0.09f, 0.09f), PrimitiveType.Capsule, new Color(0.95f, 0.82f, 0.2f)),
        };

        private static Material MaterialFor(Kind kind, Color color)
        {
            var path = $"{MaterialFolder}/Mat_Lanzable{kind}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;

            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/_Project/Prefabs/Items", "Lanzables");
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { name = $"Mat_Lanzable{kind}" };
            material.SetColor("_BaseColor", color);
            material.color = color;
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", kind == Kind.Apple ? 0.6f : 0.15f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // On the gnomes' NavMesh (the floor they walk; nothing starts where a gnome cannot get it): a spot that is off it moves onto
        // the nearest gnome ground within 10 m. A downward ray on the Environment layer only where no NavMesh is baked yet.
        private static Vector3 OnNavMesh(Vector3 at)
        {
            if (GnomeArea.Nearest(at + Vector3.up * 0.5f, 2f, out var near) || GnomeArea.Nearest(at, 10f, out near))
            {
                if ((near - at).sqrMagnitude > 1f)
                    Debug.LogWarning($"{LogPrefix} {at} is outside the gnomes' area: placed at {near} instead.");
                return near;
            }

            Debug.LogWarning($"{LogPrefix} No NavMesh near {at}: placed with a ray instead.");
            var mask = LayerMask.GetMask("Environment");
            return Physics.Raycast(new Vector3(at.x, at.y + 20f, at.z), Vector3.down, out var ground, 60f, mask) ? ground.point : at;
        }

        // Same flags as the other scene items: the master client owns it and a new master takes it over.
        private static void SetMasterClient(NetworkObject networkObject)
        {
            if (networkObject == null)
                return;
            var flags = new SerializedObject(networkObject).FindProperty("Flags");
            if (flags == null)
                return;
            flags.intValue |= (int)NetworkObjectFlags.MasterClientObject;
            flags.intValue &= ~(int)NetworkObjectFlags.AllowStateAuthorityOverride;
            flags.intValue &= ~(int)NetworkObjectFlags.DestroyWhenStateAuthorityLeaves;
            flags.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
