using System.Collections.Generic;
using System.IO;
using BetterTogether.Bot;
using BetterTogether.Diagnostics;
using BetterTogether.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>The V2 camper animations put to use: on the bot prefab, in a review demo and in a pose sheet.</summary>
    public static partial class CampistaV2AnimationBuilder
    {
        private const string BotPrefabPath = "Assets/_Project/Prefabs/CampistaBot.prefab";
        private const string MaterialPath = "Assets/_Project/Models/V2/CampistaFinal/M_CampistaFinal.mat";

        /// <summary>
        /// The bot camper plays the V2 set: its model's Animator gets the V2 controller, the root gets CampistaV2Animator (with the
        /// ground speeds just measured) and CampistaBotAnimationV2 (fed from the replicated state). CamperIK is turned off: its
        /// grip and floor IK were made for the V1 clips and would pull the cartoon poses around. The player's Camper keeps V1.
        /// </summary>
        private static void ApplyToBot(Speeds s)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            var root = PrefabUtility.LoadPrefabContents(BotPrefabPath);
            try
            {
                var bot = root.GetComponent<CampistaBot>();
                var animator = FindHumanoid(root);
                if (bot == null || animator == null)
                {
                    Debug.LogError("[CampistaV2] CampistaBot prefab without a bot or a humanoid Animator.");
                    return;
                }

                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                if (root.TryGetComponent<CamperIK>(out var ik))
                    ik.enabled = false;
                if (!root.TryGetComponent<CampistaV2Animator>(out var driver))
                    driver = root.AddComponent<CampistaV2Animator>();
                Configure(driver, animator, root.transform, s);
                if (!root.TryGetComponent<CampistaBotAnimationV2>(out var link))
                    link = root.AddComponent<CampistaBotAnimationV2>();
                var so = new SerializedObject(link);
                so.FindProperty("_bot").objectReferenceValue = bot;
                so.FindProperty("_animator").objectReferenceValue = driver;
                so.ApplyModifiedPropertiesWithoutUndo();
                // The bot carries items between the animated hands.
                var body = new SerializedObject(bot);
                body.FindProperty("_v2").objectReferenceValue = driver;
                body.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, BotPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Animator FindHumanoid(GameObject root)
        {
            foreach (var animator in root.GetComponentsInChildren<Animator>(true))
            {
                if (animator.avatar != null && animator.avatar.isHuman)
                    return animator;
            }

            return null;
        }

        private static void Configure(CampistaV2Animator driver, Animator animator, Transform body, Speeds s)
        {
            var so = new SerializedObject(driver);
            so.FindProperty("_animator").objectReferenceValue = animator;
            so.FindProperty("_body").objectReferenceValue = body;
            so.FindProperty("_walkStrideSpeeds").vector3Value = new Vector3(s.Walk, s.Angry, s.Furious);
            so.FindProperty("_runStrideSpeed").floatValue = s.Run;
            so.FindProperty("_carryStrideSpeed").floatValue = s.Carry;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- demo

        [MenuItem("GnoMore/V2/Campista/V2: Demo de la secuencia (escena temporal)")]
        public static void Demo()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                Debug.LogError("[CampistaV2] Run 'V2: Generar animaciones del campista' first.");
                return;
            }

            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Suelo";
            ground.transform.localScale = new Vector3(4f, 1f, 4f);
            Tint(ground, new Color(0.55f, 0.68f, 0.4f));

            GameObject Box(string name, PrimitiveType type, Vector3 position, Vector3 size, Color color)
            {
                var go = GameObject.CreatePrimitive(type);
                go.name = name;
                go.transform.position = position;
                go.transform.localScale = size;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                Tint(go, color);
                return go;
            }

            var engine = Box("Motor", PrimitiveType.Cube, new Vector3(-3f, 0.17f, 4f), new Vector3(0.42f, 0.34f, 0.34f), new Color(0.25f, 0.25f, 0.28f));
            var table = Box("Mesa", PrimitiveType.Cube, new Vector3(3f, 0.36f, 2f), new Vector3(1.4f, 0.72f, 0.7f), new Color(0.55f, 0.36f, 0.2f));
            var oil = Box("Aceite", PrimitiveType.Cylinder, new Vector3(6f, 0.15f, -4f), new Vector3(0.18f, 0.15f, 0.18f), new Color(0.95f, 0.78f, 0.15f));
            var tools = Box("Herramientas", PrimitiveType.Cube, new Vector3(-1f, 0.06f, -5f), new Vector3(0.36f, 0.12f, 0.16f), new Color(0.8f, 0.15f, 0.12f));
            var car = Box("Carro", PrimitiveType.Cube, new Vector3(-4f, 0.7f, -1f), new Vector3(1.8f, 1.4f, 3.4f), new Color(0.2f, 0.4f, 0.75f));
            var gnome = Box("Gnomo", PrimitiveType.Capsule, new Vector3(0f, -50f, 0f), new Vector3(0.3f, 0.3f, 0.3f), new Color(0.85f, 0.15f, 0.15f));

            var camper = new GameObject("Campista");
            camper.transform.SetPositionAndRotation(new Vector3(0f, 0f, -2f), Quaternion.Euler(0f, -40f, 0f));
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath), camper.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null)
            {
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                {
                    var materials = renderer.sharedMaterials;
                    for (var i = 0; i < materials.Length; i++)
                        materials[i] = material;
                    renderer.sharedMaterials = materials;
                }
            }

            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            var driver = camper.AddComponent<CampistaV2Animator>();
            Configure(driver, animator, camper.transform, MeasuredOrDefault());

            var demo = new GameObject("Demo").AddComponent<CampistaV2Demo>();
            var so = new SerializedObject(demo);
            so.FindProperty("_camper").objectReferenceValue = driver;
            so.FindProperty("_engine").objectReferenceValue = engine.transform;
            so.FindProperty("_table").objectReferenceValue = table.transform;
            so.FindProperty("_oil").objectReferenceValue = oil.transform;
            so.FindProperty("_tools").objectReferenceValue = tools.transform;
            so.FindProperty("_car").objectReferenceValue = car.transform;
            so.FindProperty("_gnome").objectReferenceValue = gnome.transform;
            so.FindProperty("_camera").objectReferenceValue = Camera.main;
            so.ApplyModifiedPropertiesWithoutUndo();
            Camera.main.transform.position = camper.transform.position + new Vector3(3.2f, 2.9f, -3.6f);
            Selection.activeGameObject = demo.gameObject;
            EditorApplication.EnterPlaymode();
        }

        // Speeds from the prefab the last build configured (survives domain reloads), else the driver's defaults.
        private static Speeds MeasuredOrDefault()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath);
            var source = prefab != null ? prefab.GetComponent<CampistaV2Animator>() : null;
            if (source == null)
                return new Speeds { Walk = 1.6f, Angry = 1.9f, Furious = 2.2f, Run = 3.5f, Carry = 1.1f };
            var so = new SerializedObject(source);
            var walk = so.FindProperty("_walkStrideSpeeds").vector3Value;
            return new Speeds
            {
                Walk = walk.x, Angry = walk.y, Furious = walk.z,
                Run = so.FindProperty("_runStrideSpeed").floatValue, Carry = so.FindProperty("_carryStrideSpeed").floatValue,
            };
        }

        private static void Tint(GameObject go, Color color)
        {
            var renderer = go.GetComponent<Renderer>();
            var material = new Material(renderer.sharedMaterial) { color = color };
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            renderer.sharedMaterial = material;
        }

        // ---------------------------------------------------------------- pose sheet

        public const string SheetOutput = "Docs/capturas/campista-v2";

        [MenuItem("GnoMore/V2/Campista/V2: Hoja de poses")]
        public static void Sheet()
        {
            var clips = new List<(string, AnimationClip)>();
            foreach (var spec in Specs())
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(OutputFolder + "CampistaV2_" + spec.Name + ".anim");
                if (clip != null)
                    clips.Add((spec.Name, clip));
            }

            Directory.CreateDirectory(SheetOutput);
            CampistaPoseSheet.RenderSheets(clips, SheetOutput);
        }
    }
}
