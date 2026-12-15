using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// Review tool: renders every clip of the final camper as a strip of frames (side and three-quarter views, ground line
    /// included, so floating feet and broken poses show at a glance) into Docs/capturas/campista-animaciones/.
    /// Runs in an isolated preview scene: no open scene is touched.
    /// </summary>
    public static class CampistaPoseSheet
    {
        private const string ModelPath = "Assets/_Project/Models/V2/CampistaFinal/CampistaFinal.fbx";
        private const string MaterialPath = "Assets/_Project/Models/V2/CampistaFinal/M_CampistaFinal.mat";
        private const string Output = "Docs/capturas/campista-animaciones";
        private const int Cell = 260, Frames = 8;

        // Clip name and the normalized times to sample (null = evenly spread).
        private static readonly string[] ClipNames =
        {
            "Campista_Idle", "Campista_Caminar", "Campista_Trote", "Campista_Correr", "Campista_Arranque", "Campista_Derrape", "Campista_Impaciencia",
            "Campista_Salto", "Campista_Caida", "Campista_Aterrizaje", "Campista_Patada", "Campista_AlzarGnomo", "Campista_Cargar",
            "Campista_Interactuar", "Campista_ApuntarCamara", "Campista_SacarFoto", "Campista_Tropezon", "Campista_LevantarseEspalda",
            "Campista_LevantarseBarriga",
        };

        private const string MixamoFolder = "Assets/_Project/Models/CampistaAnimations/Mixamo";
        private const string MixamoOutput = "Docs/capturas/campista-mixamo";

        [MenuItem("GnoMore/V2/Campista/Hoja de poses del campista")]
        public static void Render()
        {
            var clips = new List<(string, AnimationClip)>();
            foreach (var name in ClipNames)
                clips.Add((name, Clip(name)));
            RenderSheets(clips, Output);
        }

        /// <summary>The raw Mixamo source clips on the camper, to choose and judge them before building anything on top.</summary>
        [MenuItem("GnoMore/V2/Campista/Hoja de clips de Mixamo del campista")]
        public static void RenderMixamo()
        {
            var clips = new List<(string, AnimationClip)>();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { MixamoFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                clips.Add((Path.GetFileNameWithoutExtension(path), AssetDatabase.LoadAssetAtPath<AnimationClip>(path)));
            }

            RenderSheets(clips, MixamoOutput);
        }

        internal static void RenderSheets(List<(string name, AnimationClip clip)> clips, string output)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null)
            {
                Debug.LogError("[CampistaPoseSheet] No model at " + ModelPath);
                return;
            }

            Directory.CreateDirectory(output);
            var scene = EditorSceneManager.NewPreviewScene();
            var rt = new RenderTexture(Cell, Cell, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var cell = new Texture2D(Cell, Cell, TextureFormat.RGB24, false);
            var strips = new List<Texture2D>();
            try
            {
                var instance = (GameObject)Object.Instantiate(model);
                SceneManager.MoveGameObjectToScene(instance, scene);
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                {
                    if (material == null)
                        break;
                    var materials = renderer.sharedMaterials;
                    for (var i = 0; i < materials.Length; i++)
                        materials[i] = material;
                    renderer.sharedMaterials = materials;
                }

                // The editor skins a SkinnedMeshRenderer once per editor frame, so several poses rendered in one call would all
                // show the first one: each pose is baked into a plain mesh instead.
                var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>();
                var baked = new List<(SkinnedMeshRenderer skin, Mesh mesh, Transform proxy)>();
                foreach (var skin in skins)
                {
                    var proxy = new GameObject(skin.name + "_Pose");
                    SceneManager.MoveGameObjectToScene(proxy, scene);
                    var mesh = new Mesh { name = skin.name + "_Pose" };
                    proxy.AddComponent<MeshFilter>().sharedMesh = mesh;
                    proxy.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                    skin.enabled = false;
                    baked.Add((skin, mesh, proxy.transform));
                }

                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                SceneManager.MoveGameObjectToScene(ground, scene);
                ground.transform.localScale = new Vector3(3f, 0.02f, 3f);
                ground.transform.position = new Vector3(0f, -0.01f, 0f);

                var lightGo = new GameObject("Sol");
                SceneManager.MoveGameObjectToScene(lightGo, scene);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.3f;
                light.shadows = LightShadows.Hard;
                lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

                var cameraGo = new GameObject("Camara");
                SceneManager.MoveGameObjectToScene(cameraGo, scene);
                var camera = cameraGo.AddComponent<Camera>();
                camera.scene = scene;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.93f, 0.9f, 0.84f);
                camera.orthographic = true;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 50f;
                camera.targetTexture = rt;

                // Frame from the idle bounds (the model's own size, whatever its import scale).
                var idle = Clip("Campista_Idle");
                if (idle != null)
                    idle.SampleAnimation(instance, 0f);
                // Height from the head bone (skinned bounds are not refreshed in edit mode); room above for jumps and arms.
                var animator = instance.GetComponent<Animator>();
                var head = animator != null ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
                var height = head != null ? head.position.y * 1.25f : Mathf.Max(0.1f, Bounds(instance).size.y);
                camera.orthographicSize = height * 0.68f;
                camera.farClipPlane = height * 20f;
                var center = new Vector3(0f, height * 0.62f, 0f);

                foreach (var (name, clip) in clips)
                {
                    if (clip == null)
                        continue;
                    var strip = new Texture2D(Cell * Frames, Cell * 2, TextureFormat.RGB24, false);
                    var squashCurve = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "Squash"));
                    for (var f = 0; f < Frames; f++)
                    {
                        var t = clip.length * f / (Frames - 1);
                        clip.SampleAnimation(instance, t);
                        // Keep the body over the origin (sampling may carry root drift); the ground stays at y = 0.
                        var p = instance.transform.position;
                        instance.transform.position = new Vector3(0f, p.y, 0f);
                        // V2 clips key their squash & stretch (applied at runtime by CampistaV2Animator): show it here too.
                        var squash = squashCurve != null ? Mathf.Clamp(squashCurve.Evaluate(t), -0.45f, 0.6f) : 0f;
                        var side = 1f / Mathf.Sqrt(1f + squash);
                        instance.transform.localScale = new Vector3(side, 1f + squash, side);
                        foreach (var (skin, mesh, proxy) in baked)
                        {
                            skin.BakeMesh(mesh, true);
                            proxy.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                        }

                        for (var view = 0; view < 2; view++)
                        {
                            var yaw = view == 0 ? 90f : 35f;
                            var direction = Quaternion.Euler(4f, yaw, 0f) * Vector3.forward;
                            camera.transform.position = center + direction * height * 6f;
                            camera.transform.LookAt(center);
                            camera.Render();
                            RenderTexture.active = rt;
                            cell.ReadPixels(new Rect(0, 0, Cell, Cell), 0, 0);
                            cell.Apply();
                            RenderTexture.active = null;
                            strip.SetPixels(f * Cell, (1 - view) * Cell, Cell, Cell, cell.GetPixels());
                        }
                    }

                    strip.Apply();
                    File.WriteAllBytes(Path.Combine(output, name + ".png"), strip.EncodeToPNG());
                    strips.Add(strip);
                }

                // Two overview sheets for a quick read: side views only, one row per clip.
                for (var from = 0; from < strips.Count; from += 8)
                    WriteSheet(strips, from, from + 8, Path.Combine(output, $"hoja-{from / 8 + 1}.png"));
                camera.targetTexture = null;
                foreach (var (_, mesh, _) in baked)
                    Object.DestroyImmediate(mesh);
                Debug.Log($"[CampistaPoseSheet] {strips.Count} clips rendered to {output}");
            }
            finally
            {
                ReleaseTarget(rt);
                Object.DestroyImmediate(cell);
                foreach (var strip in strips)
                    Object.DestroyImmediate(strip);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private const string IntroOutput = "Docs/capturas/campista-intro-poses";
        private const int IntroFrames = 6;

        /// <summary>
        /// The intro puppet (Campista_Intro prefab) in its 15 poses, placed as the director places it: seated on a seat at
        /// 0.44 m, lying face down on the ground, airborne a little over it. One strip per pose (three-quarter and side views)
        /// and two overview sheets of three-quarter views, rows in PuppetPose order.
        /// </summary>
        [MenuItem("GnoMore/V2/Campista/Hoja de poses de la intro del campista")]
        public static void RenderIntro()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CampistaFinalAnimationBuilder.IntroPuppetPath);
            if (prefab == null)
            {
                Debug.LogError("[CampistaPoseSheet] No intro puppet at " + CampistaFinalAnimationBuilder.IntroPuppetPath);
                return;
            }

            Directory.CreateDirectory(IntroOutput);
            var scene = EditorSceneManager.NewPreviewScene();
            var rt = new RenderTexture(Cell, Cell, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var cell = new Texture2D(Cell, Cell, TextureFormat.RGB24, false);
            var strips = new List<Texture2D>();
            var meshes = new List<Mesh>();
            try
            {
                var instance = (GameObject)Object.Instantiate(prefab);
                SceneManager.MoveGameObjectToScene(instance, scene);
                var puppet = instance.GetComponent<BetterTogether.Cinematics.CampistaPuppet>();
                var baked = new List<(SkinnedMeshRenderer skin, Mesh mesh, Transform proxy)>();
                foreach (var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var proxy = new GameObject(skin.name + "_Pose");
                    SceneManager.MoveGameObjectToScene(proxy, scene);
                    var mesh = new Mesh { name = skin.name + "_Pose" };
                    meshes.Add(mesh);
                    proxy.AddComponent<MeshFilter>().sharedMesh = mesh;
                    proxy.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                    skin.enabled = false;
                    baked.Add((skin, mesh, proxy.transform));
                }

                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                SceneManager.MoveGameObjectToScene(ground, scene);
                ground.transform.localScale = new Vector3(3f, 0.02f, 3f);
                ground.transform.position = new Vector3(0f, -0.01f, 0f);
                var seat = GameObject.CreatePrimitive(PrimitiveType.Cube);
                SceneManager.MoveGameObjectToScene(seat, scene);
                seat.transform.localScale = new Vector3(0.45f, 0.06f, 0.4f);
                seat.transform.position = new Vector3(0f, 0.41f, -0.05f);

                var lightGo = new GameObject("Sol");
                SceneManager.MoveGameObjectToScene(lightGo, scene);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.3f;
                light.shadows = LightShadows.Hard;
                lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

                var cameraGo = new GameObject("Camara");
                SceneManager.MoveGameObjectToScene(cameraGo, scene);
                var camera = cameraGo.AddComponent<Camera>();
                camera.scene = scene;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.93f, 0.9f, 0.84f);
                camera.orthographic = true;
                camera.nearClipPlane = 0.05f;
                camera.targetTexture = rt;

                puppet.Evaluate(BetterTogether.Cinematics.PuppetPose.Idle, 0f);
                // The hat tops out about 0.55 m over the head bone.
                var height = puppet.Head.position.y * 1.6f;
                camera.orthographicSize = height * 0.5f;
                camera.farClipPlane = height * 20f;
                var center = new Vector3(0f, height * 0.48f, 0f);

                var poses = (BetterTogether.Cinematics.PuppetPose[])System.Enum.GetValues(typeof(BetterTogether.Cinematics.PuppetPose));
                var clips = new SerializedObject(puppet).FindProperty("_poses");
                foreach (var pose in poses)
                {
                    var clip = clips.GetArrayElementAtIndex((int)pose).objectReferenceValue as AnimationClip;
                    var length = clip != null ? clip.length : 1f;
                    var seated = pose is BetterTogether.Cinematics.PuppetPose.Sit or BetterTogether.Cinematics.PuppetPose.Phone
                        or BetterTogether.Cinematics.PuppetPose.Rage or BetterTogether.Cinematics.PuppetPose.Drive
                        or BetterTogether.Cinematics.PuppetPose.ReadMap;
                    seat.SetActive(seated);
                    var strip = new Texture2D(Cell * IntroFrames, Cell * 2, TextureFormat.RGB24, false);
                    for (var f = 0; f < IntroFrames; f++)
                    {
                        var t = clip != null && clip.isLooping ? length * f / IntroFrames : length * f / (IntroFrames - 1);
                        instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        if (pose == BetterTogether.Cinematics.PuppetPose.Lying)
                            instance.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                        puppet.Evaluate(pose, t);
                        if (seated)
                            instance.transform.position = Vector3.up * (0.44f - puppet.HipHeight);
                        else if (pose is BetterTogether.Cinematics.PuppetPose.Flail or BetterTogether.Cinematics.PuppetPose.Starfish)
                            instance.transform.position = Vector3.up * 0.3f;
                        Bake(baked);
                        if (pose == BetterTogether.Cinematics.PuppetPose.Lying)
                        {
                            // Rests on the lowest point of the body, centred in the frame.
                            var low = float.MaxValue;
                            var min = Vector3.positiveInfinity;
                            var max = Vector3.negativeInfinity;
                            foreach (var (_, mesh, proxy) in baked)
                            {
                                foreach (var v in mesh.vertices)
                                {
                                    var w = proxy.TransformPoint(v);
                                    low = Mathf.Min(low, w.y);
                                    min = Vector3.Min(min, w);
                                    max = Vector3.Max(max, w);
                                }
                            }

                            var middle = (min + max) * 0.5f;
                            instance.transform.position += new Vector3(-middle.x, -low, -middle.z);
                            Bake(baked);
                        }

                        for (var view = 0; view < 2; view++)
                        {
                            var yaw = view == 0 ? 35f : 90f;
                            var direction = Quaternion.Euler(4f, yaw, 0f) * Vector3.forward;
                            camera.transform.position = center + direction * height * 6f;
                            camera.transform.LookAt(center);
                            camera.Render();
                            RenderTexture.active = rt;
                            cell.ReadPixels(new Rect(0, 0, Cell, Cell), 0, 0);
                            cell.Apply();
                            RenderTexture.active = null;
                            strip.SetPixels(f * Cell, (1 - view) * Cell, Cell, Cell, cell.GetPixels());
                        }
                    }

                    strip.Apply();
                    File.WriteAllBytes(Path.Combine(IntroOutput, $"{(int)pose:00}_{pose}.png"), strip.EncodeToPNG());
                    strips.Add(strip);
                }

                for (var from = 0; from < strips.Count; from += 8)
                    WriteIntroSheet(strips, from, from + 8, Path.Combine(IntroOutput, $"hoja-intro-{from / 8 + 1}.png"));
                camera.targetTexture = null;
                Debug.Log($"[CampistaPoseSheet] {strips.Count} intro poses rendered to {IntroOutput}");
            }
            finally
            {
                ReleaseTarget(rt);
                Object.DestroyImmediate(cell);
                foreach (var strip in strips)
                    Object.DestroyImmediate(strip);
                foreach (var mesh in meshes)
                    Object.DestroyImmediate(mesh);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void Bake(List<(SkinnedMeshRenderer skin, Mesh mesh, Transform proxy)> baked)
        {
            foreach (var (skin, mesh, proxy) in baked)
            {
                // useScale false bakes the model's scale into the vertices (measured): the proxy stays unscaled, in metres.
                skin.BakeMesh(mesh, false);
                proxy.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            }
        }

        // Both views of each pose, one row per pose.
        private static void WriteIntroSheet(List<Texture2D> strips, int from, int to, string path)
        {
            to = Mathf.Min(to, strips.Count);
            if (to <= from)
                return;
            var width = Cell * IntroFrames;
            var sheet = new Texture2D(width, Cell * (to - from), TextureFormat.RGB24, false);
            for (var i = from; i < to; i++)
                sheet.SetPixels(0, (to - 1 - i) * Cell, width, Cell, strips[i].GetPixels(0, Cell, width, Cell));
            sheet.Apply();
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
        }

        private static void ReleaseTarget(RenderTexture rt)
        {
            RenderTexture.active = null;
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        private static void WriteSheet(List<Texture2D> strips, int from, int to, string path)
        {
            to = Mathf.Min(to, strips.Count);
            if (to <= from)
                return;
            var sheet = new Texture2D(Cell * Frames, Cell * (to - from), TextureFormat.RGB24, false);
            for (var i = from; i < to; i++)
            {
                // Top half of each strip is the side view.
                var pixels = strips[i].GetPixels(0, Cell, Cell * Frames, Cell);
                sheet.SetPixels(0, (to - 1 - i) * Cell, Cell * Frames, Cell, pixels);
            }

            sheet.Apply();
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
        }

        private static AnimationClip Clip(string name) =>
            AssetDatabase.LoadAssetAtPath<AnimationClip>(CampistaFinalAnimationBuilder.OutputFolder + name + ".anim");

        private static Bounds Bounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            var bounds = new Bounds(root.transform.position, Vector3.zero);
            foreach (var renderer in renderers)
                bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
    }
}
