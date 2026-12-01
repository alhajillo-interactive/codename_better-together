// V2 editor tool: builds the IntroCampista scene, the animatic of the intro «El campista ha llegado» (Docs/v2/intro-guion-v5.md,
// 56 shots, about 77 s). The intro is its own scene played with Timeline: every shot is a CinemachineCamera cut on a Cinemachine
// track, actors and props move on IntroMoveTracks, the old man poses on an IntroPoseTrack, and the slate, comic words, glasses
// view, iris and title are IntroScreen layers. Sets are cinema "cheats": each one exists only for the cameras that look at it
// (the road valley, the curve, the sky over the magic forest, the gnomes' clearing, the cab interior and the phone insert),
// far apart in one scene. Blockout pass: primitives and the existing caravan, puppet, gnome and camping kit, to validate the
// rhythm before the final art. Idempotent: the scene and the Timeline asset are remade every time.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BetterTogether.Cinematics;
using BetterTogether.Audio;
using BetterTogether.Cinematics.Intro;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = System.Random;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    public static partial class IntroSceneBuilder
    {
        private const string LogPrefix = "[IntroCampista]";
        private const string ScenePath = "Assets/_Project/Scenes/V2/IntroCampista.unity";
        private const string Folder = "Assets/_Project/Cinematics/Intro";
        private const string TimelinePath = Folder + "/IntroCampista.playable";
        private const string MeshPath = Folder + "/IntroMallas.asset";
        private const string ProfilePath = Folder + "/IntroPostproceso.asset";
        private const string BlurPath = Folder + "/IntroGafasDesenfoque.asset";
        private const string WordMaterialPath = Folder + "/IntroPalabras.mat";
        private const string FontPath = "Assets/_Project/Fonts/LilitaOne/LilitaOne-Regular SDF.asset";

        // ---------- Set locations (far apart: each set is only seen by its own cameras) ----------

        /// <summary>The road: straight along +X at z = 0 from x = -300 to the bend at the origin (screen direction left to right).</summary>
        private const float RoadStart = -300f, RoadWidth = 7f;
        /// <summary>Road x of the opening postcard camera (shot 2); the set keeps that view clear of poles and tree walls.</summary>
        private const float OpeningX = -262f;
        /// <summary>Ink line thickness multiplier of the trailer (the animatic's bold contour).</summary>
        internal const float TrailerInkThickness = 1.8f;
        /// <summary>Centre and radius of the bend to the left (towards +Z) that he never takes.</summary>
        private static readonly Vector3 BendCentre = new(0f, 0f, 45f);
        private const float BendRadius = 45f;
        /// <summary>Where the rabbit sits on the road.</summary>
        private static readonly Vector3 Rabbit = new(-70f, 0f, 0f);
        /// <summary>The small puffball on the straight line past the bend.</summary>
        private static readonly Vector3 Puffball = new(11f, 0f, -1.1f);
        /// <summary>Centre of the gnomes' clearing in the magic forest.</summary>
        private static readonly Vector3 Clearing = new(400f, 0f, 0f);
        /// <summary>Where the motorhome lands (nose +X, door side facing the gnomes at -Z).</summary>
        private static readonly Vector3 Landing = Clearing + new Vector3(0.8f, 0f, 1.9f);
        /// <summary>Cab interior set, high in the sky so only sky shows through its windows.</summary>
        private static readonly Vector3 Cab = new(-900f, 320f, -900f);
        /// <summary>Phone screen insert set.</summary>
        private static readonly Vector3 PhoneSet = new(-900f, 320f, -500f);

        // ---------- Build state ----------

        private static Material _grass, _road, _line, _pine, _rock, _snow, _lake, _magicGround, _ink, _white, _brown, _cream, _pink, _rabbitFur,
            _squirrelFur, _red, _green, _yellow, _grey, _orange, _steel, _paper, _black, _glow, _screenBlue, _lilac, _coral, _mint, _lemon, _teal;
        private static readonly List<Mesh> _meshes = new();
        /// <summary>Background trees (root, height, crown radius), so the ones that block a shot can be cleared.</summary>
        private static readonly List<(Transform tree, float height, float radius)> _forest = new();
        /// <summary>Every camera's line of sight to its subject, from the shot list.</summary>
        private static readonly List<(Vector3 from, Vector3 to, float fov)> _sightLines = new();
        private static Mesh _cone;
        private static Transform _root;

        [MenuItem("GnoMore/V2/Construir intro del campista (animática)")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError($"{LogPrefix} Leave Play Mode first.");
                return;
            }

            if (SceneManager.GetActiveScene().isDirty)
            {
                Debug.LogError($"{LogPrefix} Save or discard the open scene first.");
                return;
            }

            S.EnsureFolder(Folder);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _meshes.Clear();
            _forest.Clear();
            _sightLines.Clear();
            // Static state survives between builds in the same editor session: anything holding scene objects must start empty,
            // or a second build reaches the previous scene's destroyed props.
            _campProps.Clear();
            _flatColours.Clear();
            Materials();
            _cone = Cone(12);
            _root = new GameObject("Intro").transform;

            var (camera, sun) = LightAndCamera();
            AlturasClearing(Group("Set_Claro"));
            PrepareNormalTrees();
            Road(Group("Set_Carretera"));
            MagicForest(Group("Set_BosqueMagico"));
            CabSet(Group("Set_Cabina"));
            PhoneInsert(Group("Set_InsertoMovil"));
            Actors(Group("Actores"));
            var screen = Screen(camera);

            SaveMeshes();
            AssembleTimeline(camera, sun, screen);
            TrailerLook(camera, sun);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"{LogPrefix} {ScenePath} built: {_cuts.Count} cuts, {_time:0.0} s.");
            // Trailer optimization (Docs/v2/trailer/optimizacion-1.md): reopens the saved scene, so it goes last.
            OptimizeSavedScene();
        }

        /// <summary>Trailer finishing hooks (Docs/v2/trailer): each lives in its own partial file, so several people can work at
        /// once. Unimplemented partial methods compile away.</summary>
        static partial void TrailerLook(Camera camera, Light sun);
        static partial void RestyleMaterials();

        private static Transform Group(string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(_root, false);
            return group;
        }

        // ---------- Materials, meshes ----------

        private static void Materials()
        {
            _grass = Mat("Hierba", "#98A94C"); // páramo olive-gold, not lawn lime
            _road = Mat("Asfalto", "#5C5E66");
            _line = Mat("LineaCarretera", "#F2F0E6");
            _pine = Mat("Pino", "#2F6B3A");
            _rock = Mat("Montana", "#7D8494");
            _snow = Mat("Nieve", "#F4F7FF");
            _lake = Mat("Lago", "#4A8FD0");
            _magicGround = Mat("SueloMagico", "#8FE3B0");
            _ink = Mat("Tinta", "#2B2622");
            _white = Mat("Blanco", "#F7F4EE");
            _brown = Mat("Marron", "#7A4E2D");
            _cream = Mat("Crema", "#F3E6C4");
            _pink = Mat("Rosa", "#FF8FC8");
            _rabbitFur = S.Mat("IntroConejo", "#B4875E", "#86685F"); // warm brown-violet shadow, not the reddish derived one
            _squirrelFur = Mat("Ardilla", "#D06A2A");
            _red = Mat("Rojo", "#E3121E");
            _green = Mat("Verde", "#4CA84A");
            _yellow = Mat("Amarillo", "#FFC400");
            _grey = Mat("Gris", "#9A9EA6");
            _orange = Mat("Naranja", "#FF7A1A");
            _steel = Mat("Acero", "#C9CED6");
            _paper = Mat("Papel", "#EFE2B8");
            _black = Mat("Negro", "#2A2238"); // C4.A: dark violet, never pure black
            _screenBlue = Mat("Pantalla", "#9ED8FF");
            _lilac = Mat("Lila", "#B58CFF");
            _coral = Mat("Coral", "#FF6F61");
            _mint = Mat("Menta", "#5FE0B8");
            _lemon = Mat("Limon", "#FFE45C");
            _teal = Mat("Turquesa", "#2EC4D6");

            _glow = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/IntroLed.mat");
            if (_glow == null)
            {
                _glow = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(_glow, Folder + "/IntroLed.mat");
            }

            _glow.SetColor("_BaseColor", new Color(2.4f, 2.1f, 1.2f, 1f));
            EditorUtility.SetDirty(_glow);
            RestyleMaterials();
        }

        private static Material Mat(string name, string hex)
        {
            var shadow = "#" + ColorUtility.ToHtmlStringRGB(S.ShadowOf(S.Hex(hex)));
            return S.Mat("Intro" + name, hex, shadow);
        }

        /// <summary>Unit cone (radius 0.5, height 1, base at y = 0), flat shaded.</summary>
        private static Mesh Cone(int sides)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (var i = 0; i < sides; i++)
            {
                var a0 = i * Mathf.PI * 2f / sides;
                var a1 = (i + 1) * Mathf.PI * 2f / sides;
                var p0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f);
                var p1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);
                var b = vertices.Count;
                vertices.Add(p0);
                vertices.Add(Vector3.up);
                vertices.Add(p1);
                triangles.Add(b);
                triangles.Add(b + 1);
                triangles.Add(b + 2);
            }

            var mesh = new Mesh { name = "IntroCono" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            return mesh;
        }

        private static void SaveMeshes()
        {
            if (File.Exists(MeshPath))
                AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.CreateAsset(_meshes[0], MeshPath);
            for (var i = 1; i < _meshes.Count; i++)
                AssetDatabase.AddObjectToAsset(_meshes[i], MeshPath);
            AssetDatabase.SaveAssets();
        }

        // ---------- Primitive helpers ----------

        private static Transform Pivot(Transform parent, string name, Vector3 localPosition, Vector3 localEuler = default)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPosition;
            pivot.localRotation = Quaternion.Euler(localEuler);
            return pivot;
        }

        private static Transform Prim(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Material material,
            Vector3 localEuler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            // No raw blockout primitives on screen: cubes and cylinders get rounded edges (IntroSceneBuilder.SoftShapes.cs).
            var soft = SoftMeshFor(type);
            if (soft != null)
                go.GetComponent<MeshFilter>().sharedMesh = soft;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        private static Transform ConeAt(Transform parent, string name, Vector3 localPosition, float radius, float height, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = new Vector3(radius * 2f, height, radius * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = _cone;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        // ---------- Light and camera ----------

        private static (Camera camera, Light sun) LightAndCamera()
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/V2/M2_Cielo.mat");
            if (sky != null)
                RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = S.Hex("#E4E2F0");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = S.Hex("#CFE6F5");
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 700f;

            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.transform.SetParent(_root, false);
            sun.type = LightType.Directional;
            sun.color = S.Hex("#FFE9C8");
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(36f, -38f, 0f);
            var sunData = sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            sunData.usePipelineSettings = false;
            sun.shadowBias = 0.6f;
            sun.shadowNormalBias = 0.8f;
            RenderSettings.sun = sun;

            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 4500f;
            camera.clearFlags = CameraClearFlags.Skybox;
            go.AddComponent<AudioListener>();
            var brain = go.AddComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            // Day grade of the intro: its own profile, nothing shared with the level scenes.
            var profile = FreshAsset<VolumeProfile>(ProfilePath);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.15f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.12f);
            var grade = profile.Add<ColorAdjustments>(true);
            grade.saturation.Override(10f);
            grade.contrast.Override(6f);
            SaveProfile(profile);
            var volume = new GameObject("Postproceso").AddComponent<Volume>();
            volume.transform.SetParent(_root, false);
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            return (camera, sun);
        }

        private static T FreshAsset<T>(string path) where T : ScriptableObject
        {
            if (AssetDatabase.LoadAssetAtPath<T>(path) != null)
                AssetDatabase.DeleteAsset(path);
            var asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void SaveProfile(VolumeProfile profile)
        {
            foreach (var component in profile.components)
                AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        // ---------- Set: the road valley (normal nature) ----------

        private static void Road(Transform set)
        {
            PrepareFields();
            PrepareFlora();
            Terrain(set, "Prado", new Vector2(-560f, -300f), new Vector2(MagicStart, 1150f), 6f, _grass, FieldAt, _fields);
            Landscape(set);
            Clouds(set);
            VolcanoAndSky(set);
            Countryside(set);
            Animals(set);
            var straight = (0f - RoadStart);
            Prim(set, "Recta", PrimitiveType.Cube, new Vector3(RoadStart + straight * 0.5f, 0.01f, 0f), new Vector3(straight, 0.04f, RoadWidth), _road);
            for (var x = RoadStart + 2f; x < -1f; x += 6f)
                Prim(set, "Raya", PrimitiveType.Cube, new Vector3(x, 0.035f, 0f), new Vector3(3f, 0.01f, 0.18f), _line);
            // The bend to the left he never takes.
            const int segments = 14;
            for (var i = 0; i < segments; i++)
            {
                var a = Mathf.Lerp(-90f, -20f, (i + 0.5f) / segments) * Mathf.Deg2Rad;
                var point = BendCentre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * BendRadius;
                var yaw = Mathf.Atan2(-Mathf.Cos(a), -Mathf.Sin(a)) * Mathf.Rad2Deg;
                Prim(set, "Curva", PrimitiveType.Cube, point + Vector3.up * 0.01f, new Vector3(BendRadius * 70f / segments * Mathf.Deg2Rad + 0.4f, 0.04f, RoadWidth),
                    _road, new Vector3(0f, yaw, 0f));
            }

            // Warning sign on the outside of the bend, facing the oncoming driver and the cameras.
            var sign = Pivot(set, "SenalCurva", new Vector3(3f, 0f, -6.5f), new Vector3(0f, -40f, 0f));
            Prim(sign, "Poste", PrimitiveType.Cylinder, new Vector3(0f, 1.1f, 0f), new Vector3(0.1f, 1.1f, 0.1f), _steel);
            Prim(sign, "Placa", PrimitiveType.Cube, new Vector3(0f, 2.4f, -0.06f), new Vector3(1.1f, 1.1f, 0.05f), _yellow, new Vector3(0f, 0f, 45f));
            Prim(sign, "Flecha", PrimitiveType.Cube, new Vector3(0f, 2.45f, -0.1f), new Vector3(0.6f, 0.14f, 0.02f), _ink, new Vector3(0f, 0f, 20f));
            Prim(sign, "Punta", PrimitiveType.Cube, new Vector3(-0.28f, 2.42f, -0.1f), new Vector3(0.24f, 0.24f, 0.02f), _ink, new Vector3(0f, 0f, 45f));

            // Small puffball in the verge, on the straight line past the bend: the forest's trampoline.
            // A puffball fungus (cream ball, warty brown speckles, a short foot) growing out of a tongue of verge grass that has
            // crept over the asphalt edge: the forest's trampoline. The grass tuft is the pad it stands on, not part of the squash.
            var verge = Pivot(set, "CespedBejin", Puffball);
            Prim(verge, "Cesped", PrimitiveType.Cylinder, new Vector3(0f, 0.035f, 0f), new Vector3(2.6f, 0.03f, 2.2f), _grass);
            var random = new Random(19);
            for (var i = 0; i < 14; i++)
            {
                var a = (float)random.NextDouble() * Mathf.PI * 2f;
                var r = 0.6f + (float)random.NextDouble() * 0.6f;
                ConeAt(verge, "Mata", new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r * 0.85f), 0.07f, 0.25f + (float)random.NextDouble() * 0.2f, _green);
            }

            // C4.A: reads as a mushroom (domed cap with cream spots on a visible stem), not a potato. Its crown stays at about 0.86 m.
            var puff = Pivot(set, "Bejin", Puffball + new Vector3(0f, 0.05f, 0f));
            _puffball = puff;
            var puffSkin = Mat("Bejin", "#F1E6CC");
            var capSkin = Mat("BejinSombrero", "#E8683F");
            Prim(puff, "Pie", PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(0.46f, 0.24f, 0.46f), puffSkin);
            Prim(puff, "Sombrero", PrimitiveType.Sphere, new Vector3(0f, 0.62f, 0f), new Vector3(1.4f, 0.5f, 1.4f), capSkin);
            Prim(puff, "Falda", PrimitiveType.Cylinder, new Vector3(0f, 0.42f, 0f), new Vector3(0.95f, 0.03f, 0.95f), puffSkin);
            for (var i = 0; i < 12; i++)
            {
                var a = (float)random.NextDouble() * 360f;
                var up = 0.35f + (float)random.NextDouble() * 0.6f;
                var dir = Quaternion.Euler(0f, a, 0f) * new Vector3(Mathf.Sqrt(1f - up * up), up, 0f);
                var spot = Prim(puff, "Mota", PrimitiveType.Sphere, new Vector3(0f, 0.62f, 0f) + Vector3.Scale(dir, new Vector3(0.7f, 0.25f, 0.7f)),
                    Vector3.one * (0.13f + (float)random.NextDouble() * 0.07f), puffSkin);
                spot.rotation = Quaternion.FromToRotation(Vector3.up, dir);
                spot.localScale = new Vector3(spot.localScale.x, spot.localScale.x * 0.45f, spot.localScale.z);
            }

            // Normal forest: pines and round trees along the road, a lake and snowy mountains on the horizon.
            random = new Random(7);
            var lake = Lake;
            var trees = Group("BosqueNormal");
            trees.SetParent(set, false);
            var placed = 0;
            for (var attempt = 0; attempt < 4000 && placed < 320; attempt++)
            {
                var p = new Vector3(Mathf.Lerp(RoadStart, MagicStart - 6f, (float)random.NextDouble()), 0f, Mathf.Lerp(-90f, 150f, (float)random.NextDouble()));
                if (p.x > -4f && (DistanceToRoute(p.x, p.z) < 16f || Vector3.Distance(p, Puffball) < 14f))
                    continue;
                // Shots 6 and 13 look down the road: the south side is open farmland (no twin walls of trees).
                if (p.x > -210f && p.x < -30f && p.z < 0f && p.z > -60f)
                    continue;
                // The south verge (where the travelling camera runs) stays open meadow: crowns are wide.
                if (p.z > -24f && p.z < 9f || Vector3.Distance(p, lake) < 48f || Vector3.Distance(p, Rabbit) < 14f)
                    continue;
                var height = 6f + (float)random.NextDouble() * 9f;
                var tree = AndeanTree(trees, OnHills(p), height, random);
                placed++;
                _forest.Add((tree, height, height * 0.3f));
            }

            Meadows(set);
            VergeGrass(set);
        }

        // ---------- Set: the magic forest past the bend and over the flight ----------

        private static Transform MagicTree(Transform parent, Vector3 position, float height, Material crown, bool mushroom)
        {
            var tree = Pivot(parent, mushroom ? "Seta" : "Arbol", position);
            if (mushroom)
            {
                Prim(tree, "Pie", PrimitiveType.Cylinder, new Vector3(0f, height * 0.4f, 0f), new Vector3(height * 0.16f, height * 0.4f, height * 0.16f), _cream);
                Prim(tree, "Sombrero", PrimitiveType.Sphere, new Vector3(0f, height * 0.85f, 0f), new Vector3(height * 0.95f, height * 0.35f, height * 0.95f), crown);
            }
            else
            {
                Prim(tree, "Tronco", PrimitiveType.Cylinder, new Vector3(0f, height * 0.35f, 0f), new Vector3(height * 0.07f, height * 0.35f, height * 0.07f), _brown);
                Prim(tree, "Copa", PrimitiveType.Sphere, new Vector3(0f, height * 0.78f, 0f), Vector3.one * height * 0.55f, crown);
            }

            return tree;
        }

        // ---------- Set: the gnomes' clearing ----------

        // ---------- Set: the cab interior ----------

        private static void CabSet(Transform set)
        {
            // The city in a cab: grey plastic, orange trim, gadgets, fluffy dice and a pine air freshener (the only "forest" he likes).
            var cab = Pivot(set, "Cabina", Cab);
            // C7.A: cold blue-grey cab (never near-black): the dark parts lifted from #2E3138 and the plastic cooled.
            var plastic = Mat("CabinaPlastico", "#6B778F");
            var dark = Mat("CabinaOscuro", "#4A566B");
            var trim = Mat("CabinaNaranja", "#FF7A1A");
            var screen = Mat("CabinaPantalla", "#7CF5FF");
            var seat = Mat("CabinaAsiento", "#C9CED6");
            Prim(cab, "Suelo", PrimitiveType.Cube, new Vector3(0f, -0.05f, 0f), new Vector3(2.4f, 0.1f, 2.2f), dark);
            // Seat: cushion, backrest with an orange stripe, headrest.
            Prim(cab, "Asiento", PrimitiveType.Cube, new Vector3(-0.2f, 0.45f, 0f), new Vector3(0.6f, 0.16f, 0.62f), seat);
            Prim(cab, "Base", PrimitiveType.Cube, new Vector3(-0.2f, 0.2f, 0f), new Vector3(0.45f, 0.36f, 0.5f), dark);
            Prim(cab, "Respaldo", PrimitiveType.Cube, new Vector3(-0.52f, 0.98f, 0f), new Vector3(0.14f, 0.9f, 0.6f), seat, new Vector3(0f, 0f, -8f));
            Prim(cab, "Franja", PrimitiveType.Cube, new Vector3(-0.44f, 0.98f, 0f), new Vector3(0.02f, 0.85f, 0.14f), trim, new Vector3(0f, 0f, -8f));
            Prim(cab, "Reposacabezas", PrimitiveType.Cube, new Vector3(-0.6f, 1.6f, 0f), new Vector3(0.12f, 0.2f, 0.36f), seat);
            // Dashboard: a rounded slab with gauges, a big touch screen and vents.
            Prim(cab, "Salpicadero", PrimitiveType.Capsule, new Vector3(0.95f, 0.88f, 0f), new Vector3(0.45f, 1.05f, 0.42f), plastic, new Vector3(90f, 0f, 0f));
            Prim(cab, "Tablero", PrimitiveType.Cube, new Vector3(0.8f, 1.05f, -0.42f), new Vector3(0.04f, 0.18f, 0.5f), dark);
            foreach (var z in new[] { -0.55f, -0.3f })
            {
                Prim(cab, "Reloj", PrimitiveType.Cylinder, new Vector3(0.775f, 1.05f, z), new Vector3(0.14f, 0.01f, 0.14f), seat, new Vector3(0f, 0f, 90f));
                Prim(cab, "Aguja", PrimitiveType.Cube, new Vector3(0.768f, 1.07f, z), new Vector3(0.005f, 0.05f, 0.006f), trim, new Vector3(35f, 0f, 0f));
            }

            Prim(cab, "PantallaTactil", PrimitiveType.Cube, new Vector3(0.78f, 1.08f, 0.25f), new Vector3(0.03f, 0.2f, 0.32f), screen, new Vector3(0f, 0f, 10f));
            Prim(cab, "Rejilla", PrimitiveType.Cube, new Vector3(0.78f, 0.9f, 0.25f), new Vector3(0.03f, 0.06f, 0.26f), dark);
            // Steering wheel: a rim of segments and three spokes, tilted towards him.
            var wheel = Pivot(cab, "Volante", new Vector3(0.6f, 1.12f, -0.42f), new Vector3(0f, 0f, 62f));
            for (var i = 0; i < 16; i++)
            {
                var a = i * 22.5f;
                Prim(wheel, "Aro", PrimitiveType.Cylinder, Quaternion.Euler(0f, a, 0f) * new Vector3(0.2f, 0f, 0f), new Vector3(0.035f, 0.042f, 0.035f), dark,
                    new Vector3(90f, a, 0f));
            }

            for (var i = 0; i < 3; i++)
                Prim(wheel, "Radio", PrimitiveType.Cube, Quaternion.Euler(0f, 90f + i * 120f, 0f) * new Vector3(0.1f, 0f, 0f), new Vector3(0.2f, 0.02f, 0.03f), plastic,
                    new Vector3(0f, 90f + i * 120f, 0f));
            Prim(wheel, "Bocina", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.1f, 0.03f, 0.1f), trim);
            Prim(cab, "Columna", PrimitiveType.Cylinder, new Vector3(0.78f, 1.02f, -0.42f), new Vector3(0.06f, 0.15f, 0.06f), dark, new Vector3(0f, 0f, 62f));

            // Frame: roof, windshield posts, the driver's door with its open window, back and far walls.
            Prim(cab, "Techo", PrimitiveType.Cube, new Vector3(0f, 2.05f, 0f), new Vector3(2.4f, 0.1f, 2.2f), plastic);
            Prim(cab, "ParabrisasArriba", PrimitiveType.Cube, new Vector3(1.18f, 1.95f, 0f), new Vector3(0.08f, 0.14f, 2.2f), plastic);
            Prim(cab, "ParabrisasPosteI", PrimitiveType.Cube, new Vector3(1.12f, 1.45f, 1.05f), new Vector3(0.1f, 1.2f, 0.1f), plastic, new Vector3(0f, 0f, 12f));
            Prim(cab, "ParabrisasPosteD", PrimitiveType.Cube, new Vector3(1.12f, 1.45f, -1.05f), new Vector3(0.1f, 1.2f, 0.1f), plastic, new Vector3(0f, 0f, 12f));
            Prim(cab, "PuertaBaja", PrimitiveType.Cube, new Vector3(0f, 0.5f, -1.08f), new Vector3(2.4f, 1.0f, 0.06f), plastic);
            Prim(cab, "PuertaFranja", PrimitiveType.Cube, new Vector3(0f, 0.95f, -1.04f), new Vector3(2.3f, 0.05f, 0.02f), trim);
            Prim(cab, "PuertaPosteT", PrimitiveType.Cube, new Vector3(-1.15f, 1.5f, -1.08f), new Vector3(0.1f, 1.1f, 0.06f), plastic);
            Prim(cab, "ParedTrasera", PrimitiveType.Cube, new Vector3(-1.18f, 1.0f, 0f), new Vector3(0.06f, 2.0f, 2.2f), dark);
            Prim(cab, "ParedLejana", PrimitiveType.Cube, new Vector3(0f, 1.0f, 1.08f), new Vector3(2.4f, 2.0f, 0.06f), dark);
            // Rear-view mirror with fluffy dice and a pine air freshener swinging from it.
            // The mirror hangs off-centre (towards the passenger side), so in the dolly zoom of shot 26 the dice and the air
            // freshener stay at the edge of the frame instead of looming bigger than his head.
            Prim(cab, "Retrovisor", PrimitiveType.Cube, new Vector3(1.0f, 1.86f, 0.62f), new Vector3(0.04f, 0.08f, 0.28f), dark);
            var dice = Pivot(cab, "Dados", new Vector3(0.98f, 1.8f, 0.72f), new Vector3(0f, 0f, 8f));
            Prim(dice, "Cordel", PrimitiveType.Cube, new Vector3(0f, -0.08f, 0f), new Vector3(0.004f, 0.16f, 0.004f), dark);
            Prim(dice, "DadoA", PrimitiveType.Cube, new Vector3(0f, -0.19f, -0.03f), Vector3.one * 0.07f, Mat("Dado", "#FF3D8A"), new Vector3(20f, 30f, 10f));
            Prim(dice, "DadoB", PrimitiveType.Cube, new Vector3(0f, -0.22f, 0.04f), Vector3.one * 0.07f, Mat("Dado", "#FF3D8A"), new Vector3(-15f, 60f, 25f));
            var freshener = Pivot(cab, "Ambientador", new Vector3(0.98f, 1.8f, 0.58f));
            Prim(freshener, "Cordel", PrimitiveType.Cube, new Vector3(0f, -0.07f, 0f), new Vector3(0.004f, 0.14f, 0.004f), dark);
            ConeAt(freshener, "Pinito", new Vector3(0f, -0.24f, 0f), 0.035f, 0.12f, Mat("Ambientador", "#4CC25A"));
            // A cloud or two outside, so the windows are not an empty sky.
            var white = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/IntroNube.mat");
            if (white != null)
            {
                var random = new Random(5);
                Cloud(set, Cab + new Vector3(30f, 3f, 6f), 9f, white, random);
                Cloud(set, Cab + new Vector3(26f, -4f, -14f), 7f, white, random);
                Cloud(set, Cab + new Vector3(4f, 1f, -28f), 10f, white, random);
            }
        }

        // ---------- Set: the phone screen insert ----------

        private static Transform _photoGnome, _photoRaccoon;

        private static void PhoneInsert(Transform set)
        {
            var phone = Pivot(set, "Movil", PhoneSet);
            Prim(phone, "Carcasa", PrimitiveType.Cube, new Vector3(0f, 0f, 0.06f), new Vector3(1.0f, 1.9f, 0.08f), _black);
            Prim(phone, "Pantalla", PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.9f, 1.75f, 0.02f), _screenBlue);
            // The photo: him smiling in front, the gnome behind his shoulder.
            var abuelo = Pivot(phone, "FotoAbuelo", new Vector3(-0.12f, -0.55f, -0.08f));
            // C2.C: no stand-in drawing: the photo is a flattened copy of his own puppet (same head, glasses, visor and hunch),
            // like the doorway silhouette, standing on the photo's floor and facing the screen's camera (-Z).
            var photoPuppet = (GameObject)PrefabUtility.InstantiatePrefab(ViejitoPuppetBuilder.LoadOrBuild(), abuelo);
            photoPuppet.name = "Viejito";
            UnityEngine.Object.DestroyImmediate(photoPuppet.GetComponent<ViejitoPuppet>());
            photoPuppet.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            photoPuppet.transform.localScale = new Vector3(0.55f, 0.55f, 0.05f);
            _photoGnome = Pivot(phone, "FotoGnomo", new Vector3(0.22f, -0.15f, -0.06f));
            Prim(_photoGnome, "Cara", PrimitiveType.Sphere, new Vector3(0f, 0.05f, 0f), new Vector3(0.22f, 0.22f, 0.05f), _cream);
            Prim(_photoGnome, "Gafas", PrimitiveType.Cube, new Vector3(0f, 0.08f, -0.03f), new Vector3(0.2f, 0.06f, 0.01f), _teal);
            // Gnome canon: no painted eyes, ever (direccion-de-arte.md §6). Looking into the lens reads as a glint on each lens.
            foreach (var side in new[] { -1f, 1f })
                Prim(_photoGnome, "Brillo", PrimitiveType.Sphere, new Vector3(side * 0.045f + 0.012f, 0.09f, -0.037f), new Vector3(0.022f, 0.016f, 0.005f), _white);
            Prim(_photoGnome, "Barba", PrimitiveType.Sphere, new Vector3(0f, -0.05f, -0.01f), new Vector3(0.2f, 0.14f, 0.04f), _white);
            // Same magenta hat as the 3D gnome (its own hat material), not the generic red.
            var hatMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/V2/M2A_Body_Rose.mat") ?? FindMaterial("M2A_Body_Rose") ?? _pink;
            var hat = ConeAt(_photoGnome, "Gorro", new Vector3(0f, 0.12f, 0f), 0.13f, 0.32f, hatMaterial);
            hat.localScale = new Vector3(0.26f, 0.32f, 0.05f);
            PhotoBackground(phone);
            _photoRaccoon = Pivot(phone, "FotoMapache", new Vector3(0.22f, -0.15f, -0.06f));
            Prim(_photoRaccoon, "Cara", PrimitiveType.Sphere, new Vector3(0f, 0.05f, 0f), new Vector3(0.26f, 0.22f, 0.05f), _grey);
            Prim(_photoRaccoon, "Antifaz", PrimitiveType.Cube, new Vector3(0f, 0.08f, -0.03f), new Vector3(0.26f, 0.07f, 0.01f), _black);
            Prim(_photoRaccoon, "OrejaI", PrimitiveType.Sphere, new Vector3(-0.09f, 0.17f, 0f), new Vector3(0.08f, 0.08f, 0.04f), _grey);
            Prim(_photoRaccoon, "OrejaD", PrimitiveType.Sphere, new Vector3(0.09f, 0.17f, 0f), new Vector3(0.08f, 0.08f, 0.04f), _grey);
        }

        // ---------- Cast and props ----------

        private static Transform _caravan, _door, _dish, _wheelFront, _windshieldMap, _leds;
        private static ViejitoPuppet _puppet, _windowPuppet;
        private static Transform _map;
        private static GameObject _mapHands;
        private static Transform _rabbit, _rabbitEarL, _rabbitEarR, _rabbitJaw, _rabbitLegs, _rabbitReflection, _rabbitEyes, _rabbitMouth;
        private static GameObject _rabbitPupils, _rabbitCaravanPupils, _rabbitRose, _holyLight, _rabbitFlower, _rabbitPaws, _rabbitBlur, _rabbitDust, _holyBeam;
        private static Transform _squirrel, _squirrelArm;
        private static readonly Transform[] _gnomes = new Transform[3];
        private static Transform _doorway, _awningPart, _awningPoles, _stairs;
        private static Transform _puffball, _crownTree, _giantMushroom, _dandelionPuff, _doorLight;
        private static Transform _stones, _sleepMushroom, _smellFlower, _twig, _acorn, _guardFlower, _guardHead, _flowerHelmet, _flowerSpear, _sparks, _dandelion, _hubcap, _silhouette, _flock;
        private static GameObject _smoke, _dust;
        private static readonly List<Transform> _campProps = new();

        private static void Actors(Transform cast)
        {
            var caravanPrefab = CaravanCartoonBuilder.LoadOrBuild();
            _caravan = ((GameObject)PrefabUtility.InstantiatePrefab(caravanPrefab, cast)).transform;
            _caravan.name = "Caravana";
            foreach (var collider in _caravan.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            var shell = _caravan.Find("Carroceria");
            _door = shell.Find("Puerta");
            _dish = shell.Find("Parabolica");
            // Nobody drives with the awning out: it and its poles only appear when he unpacks (shot 48).
            _awningPart = shell.Find("ToldoElectrico");
            _awningPoles = _caravan.Find("PostesToldo");
            _stairs = shell.Find("EscaleraYCable");
            _wheelFront = _caravan.Find("Rueda_DD");
            // Every wheel turns (shot 15 shows two of them crossing the frame), not only the front one.
            _wheels = new[] { "Rueda_DD", "Rueda_DI", "Rueda_TD", "Rueda_TI" }.Select(n => _caravan.Find(n)).Where(t => t != null).ToArray();
            // The giant road map pressed against the inside of the windshield while he drives.
            _windshieldMap = Prim(_caravan, "MapaParabrisas", PrimitiveType.Cube, new Vector3(2.83f, 1.77f, 0f), new Vector3(0.02f, 0.95f, 1.7f), _paper, new Vector3(0f, 0f, 16f));
            // City LEDs in party colours, big enough to bloom when they switch on (shot 49).
            _leds = Pivot(_caravan, "LucesLed", Vector3.zero);
            var ledColours = new[] { LedMaterial("Rosa", new Color(3f, 0.9f, 2f)), LedMaterial("Cian", new Color(0.8f, 2.6f, 3f)), LedMaterial("Ambar", new Color(3f, 2.2f, 0.7f)) };
            for (var i = 0; i < 13; i++)
                Prim(_leds, "Led", PrimitiveType.Sphere, new Vector3(Mathf.Lerp(-2.2f, 2.2f, i / 12f), 2.35f - Mathf.Sin(i / 12f * Mathf.PI) * 0.12f, -1.36f), Vector3.one * 0.17f,
                    ledColours[i % ledColours.Length]);
            Suspension();
            RaccoonSticker();

            var puppetPrefab = ViejitoPuppetBuilder.LoadOrBuild();
            _puppet = ((GameObject)PrefabUtility.InstantiatePrefab(puppetPrefab, cast)).GetComponent<ViejitoPuppet>();
            _puppet.name = "Viejito";
            OldManFace();
            // A second puppet that lives in the driver's window, for the slow-motion flight (it spins with the van). Its feet
            // stay inside the cab and it leans forward out of the side (-Z), so only the head, shoulders and arms come out of
            // the window, never the torso through the bodywork.
            _windowPuppet = ((GameObject)PrefabUtility.InstantiatePrefab(puppetPrefab, _caravan)).GetComponent<ViejitoPuppet>();
            _windowPuppet.name = "ViejitoVentanilla";
            _windowPuppet.transform.localPosition = new Vector3(2.25f, 0.9f, -0.4f);
            _windowPuppet.transform.localRotation = Quaternion.Euler(24f, 180f, 0f);
            MonsterSilhouette(cast, puppetPrefab);

            _map = Pivot(cast, "Mapa", Vector3.zero);
            Prim(_map, "Papel", PrimitiveType.Cube, Vector3.zero, new Vector3(1.0f, 0.7f, 0.01f), _paper);
            Prim(_map, "Ruta", PrimitiveType.Cube, new Vector3(0.05f, 0.02f, -0.006f), new Vector3(0.7f, 0.03f, 0.002f), _red, new Vector3(0f, 0f, 25f));
            Prim(_map, "Lago", PrimitiveType.Cube, new Vector3(-0.28f, 0.15f, -0.006f), new Vector3(0.2f, 0.14f, 0.002f), _lake);
            for (var i = -1; i <= 1; i++)
                Prim(_map, "Pliegue", PrimitiveType.Cube, new Vector3(i * 0.25f, 0f, -0.006f), new Vector3(0.004f, 0.7f, 0.002f), _brown);
            Prim(_map, "PliegueH", PrimitiveType.Cube, new Vector3(0f, 0f, -0.006f), new Vector3(1f, 0.004f, 0.002f), _brown);
            foreach (var (x, y, w, a) in new[] { (-0.2f, -0.2f, 0.55f, -10f), (0.25f, 0.2f, 0.45f, 60f), (0.3f, -0.18f, 0.4f, -35f) })
                Prim(_map, "Carretera", PrimitiveType.Cube, new Vector3(x, y, -0.006f), new Vector3(w, 0.015f, 0.002f), _grey, new Vector3(0f, 0f, a));
            Prim(_map, "Rio", PrimitiveType.Cube, new Vector3(-0.1f, 0.25f, -0.006f), new Vector3(0.6f, 0.02f, 0.002f), _lake, new Vector3(0f, 0f, -18f));
            foreach (var (x, y) in new[] { (0.32f, 0.02f), (0.38f, 0.12f), (-0.38f, -0.18f), (0.12f, -0.25f) })
                Prim(_map, "Bosque", PrimitiveType.Sphere, new Vector3(x, y, -0.006f), new Vector3(0.09f, 0.09f, 0.002f), _green);
            Prim(_map, "CruzA", PrimitiveType.Cube, new Vector3(0.36f, 0.24f, -0.007f), new Vector3(0.1f, 0.025f, 0.002f), _red, new Vector3(0f, 0f, 45f));
            Prim(_map, "CruzB", PrimitiveType.Cube, new Vector3(0.36f, 0.24f, -0.007f), new Vector3(0.1f, 0.025f, 0.002f), _red, new Vector3(0f, 0f, -45f));
            // His hands holding the map (shown in the close shots of the map).
            _mapHands = Pivot(_map, "Manos", Vector3.zero).gameObject;
            foreach (var side in new[] { -1f, 1f })
            foreach (var face in new[] { -0.03f, 0.03f })
            {
                // C2.C: his own puppet hand (palm over the map's edge, fat fingers curling in), not a skin-coloured ball.
                var hand = ViejitoPuppetBuilder.HandProp(_mapHands.transform, "Mano", side);
                hand.transform.localPosition = new Vector3(side * 0.46f, -0.2f, face * 1.6f);
                hand.transform.localRotation = Quaternion.Euler(0f, 0f, -side * 90f);
                hand.transform.localScale = Vector3.one * 0.9f;
            }

            BuildRabbit(cast);
            WrappedMap(cast);
            FlyingDice(cast);
            BuildSquirrel(cast);
            BuildC4aProps(cast);
            BuildGnomes(cast);
            for (var i = 0; i < _gnomes.Length; i++)
                GnomeFace(i);
            GnomeGags();
            BuildClearingProps(cast);
            BuildCamp(cast);
        }

        private static Transform[] _wheels = Array.Empty<Transform>();

        /// <summary>Unlit HDR colour for a LED bulb (bright enough to cross the bloom threshold).</summary>
        private static Material LedMaterial(string name, Color hdr)
        {
            var path = $"{Folder}/IntroLed{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", hdr);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Unlit see-through colour (light beams, motion blur).</summary>
        private static Material Translucent(string name, string hex, float alpha)
        {
            var path = $"{Folder}/IntroTranslucido_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }

            var colour = S.Hex(hex);
            colour.a = alpha;
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void BuildGnomes(Transform cast)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Gnome.prefab");
            var source = prefab != null ? prefab.GetComponentInChildren<Animator>(true) : null;
            for (var i = 0; i < 3; i++)
            {
                var gnome = S.ModelConverted(cast, "gnomo1", "Prefabs/Gnome", Clearing, 0.55f, 0f);
                if (gnome == null)
                {
                    gnome = new GameObject("Gnomo");
                    gnome.transform.SetParent(cast, false);
                    Prim(gnome.transform, "Bloque", PrimitiveType.Capsule, new Vector3(0f, 0.28f, 0f), new Vector3(0.3f, 0.28f, 0.3f), _red);
                }

                gnome.name = "Gnomo" + (i + 1);
                if (source != null)
                {
                    if (!gnome.TryGetComponent<Animator>(out var animator))
                        animator = gnome.AddComponent<Animator>();
                    animator.runtimeAnimatorController = source.runtimeAnimatorController;
                    animator.avatar = source.avatar;
                    animator.applyRootMotion = false;
                }

                // Models stand on y = 0 under a scaled root: wrap each in a clean pivot so moves are in plain metres.
                var pivot = Pivot(cast, gnome.name, gnome.transform.position);
                gnome.transform.SetParent(pivot, true);
                gnome.name = "Modelo";
                _gnomes[i] = pivot;
            }
        }

        private static void BuildClearingProps(Transform cast)
        {
            _stones = Pivot(cast, "TorrePiedras", Clearing + new Vector3(-1.2f, 0f, -1.0f));
            for (var i = 0; i < 4; i++)
                Prim(_stones, "Piedra", PrimitiveType.Sphere, new Vector3(0f, 0.05f + i * 0.08f, 0f), new Vector3(0.14f - i * 0.02f, 0.08f, 0.12f - i * 0.02f), _grey);
            _sleepMushroom = Pivot(cast, "SetaCama", Clearing + new Vector3(0.2f, 0f, -0.4f));
            Prim(_sleepMushroom, "Pie", PrimitiveType.Cylinder, new Vector3(0f, 0.1f, 0f), new Vector3(0.12f, 0.1f, 0.12f), _cream);
            Prim(_sleepMushroom, "Sombrero", PrimitiveType.Sphere, new Vector3(0f, 0.22f, 0f), new Vector3(0.6f, 0.15f, 0.45f), _pink);
            _smellFlower = Pivot(cast, "FlorOler", Clearing + new Vector3(1.9f, 0f, -1.0f));
            Prim(_smellFlower, "Tallo", PrimitiveType.Cylinder, new Vector3(0f, 0.15f, 0f), new Vector3(0.02f, 0.15f, 0.02f), _green);
            Prim(_smellFlower, "Petalos", PrimitiveType.Sphere, new Vector3(0f, 0.32f, 0f), new Vector3(0.16f, 0.08f, 0.16f), _lemon);
            // The flower the third gnome arms as a soldier (shot 34c): a face, a mini acorn helmet and a mini spear. From then on it
            // stands with the gang (and wilts with fear in shot 50).
            _guardFlower = Pivot(cast, "FlorSoldado", Clearing + new Vector3(1.3f, 0f, -1.2f));
            Prim(_guardFlower, "Tallo", PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), new Vector3(0.025f, 0.2f, 0.025f), _green);
            Prim(_guardFlower, "HojaI", PrimitiveType.Sphere, new Vector3(-0.07f, 0.16f, 0f), new Vector3(0.12f, 0.03f, 0.05f), _green, new Vector3(0f, 0f, 25f));
            Prim(_guardFlower, "HojaD", PrimitiveType.Sphere, new Vector3(0.07f, 0.2f, 0f), new Vector3(0.12f, 0.03f, 0.05f), _green, new Vector3(0f, 0f, -25f));
            _guardHead = Pivot(_guardFlower, "Cabeza", new Vector3(0f, 0.42f, 0f));
            for (var i = 0; i < 7; i++)
                Prim(_guardHead, "Petalo", PrimitiveType.Sphere, Quaternion.Euler(0f, 0f, i * 51.4f) * new Vector3(0.1f, 0f, 0f), new Vector3(0.09f, 0.06f, 0.03f), _pink,
                    new Vector3(0f, 0f, i * 51.4f));
            Prim(_guardHead, "Cara", PrimitiveType.Sphere, new Vector3(0f, 0f, -0.01f), new Vector3(0.12f, 0.12f, 0.05f), _yellow);
            Prim(_guardHead, "OjoI", PrimitiveType.Sphere, new Vector3(-0.025f, 0.015f, -0.035f), Vector3.one * 0.022f, _ink);
            Prim(_guardHead, "OjoD", PrimitiveType.Sphere, new Vector3(0.025f, 0.015f, -0.035f), Vector3.one * 0.022f, _ink);
            _flowerHelmet = Pivot(_guardHead, "CascoFlor", new Vector3(0f, 0.08f, 0f));
            Prim(_flowerHelmet, "Cupula", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.14f, 0.09f, 0.14f), _brown);
            Prim(_flowerHelmet, "Rabito", PrimitiveType.Cylinder, new Vector3(0f, 0.05f, 0f), new Vector3(0.012f, 0.025f, 0.012f), _brown);
            _flowerSpear = Pivot(_guardFlower, "LanzaFlor", new Vector3(0.12f, 0.22f, -0.03f), new Vector3(0f, 0f, -12f));
            Prim(_flowerSpear, "Palo", PrimitiveType.Cylinder, new Vector3(0f, 0.15f, 0f), new Vector3(0.012f, 0.15f, 0.012f), _brown);
            ConeAt(_flowerSpear, "Punta", new Vector3(0f, 0.3f, 0f), 0.015f, 0.05f, _cream);
            // The twig and the acorn helmet ride on their gnomes (children), so they never float when the gnome moves.
            _twig = Pivot(_gnomes[0], "Ramita", new Vector3(0.17f, 0.25f, 0.08f), new Vector3(-20f, 0f, -30f));
            Prim(_twig, "Palo", PrimitiveType.Cylinder, new Vector3(0f, 0.16f, 0f), new Vector3(0.025f, 0.2f, 0.025f), _brown);
            ConeAt(_twig, "Punta", new Vector3(0f, 0.36f, 0f), 0.02f, 0.08f, _cream);
            _sparks = Pivot(_twig, "Chispas", new Vector3(0f, 0.4f, 0f));
            for (var i = 0; i < 6; i++)
                Prim(_sparks, "Chispa", PrimitiveType.Sphere, Quaternion.Euler(0f, i * 60f, 20f + i * 17f) * new Vector3(0.07f, 0f, 0f), Vector3.one * 0.018f, _glow);
            // The acorn helmet sits on the measured tip of the hat (it floated over it at a guessed height). The gnome who puts
            // it on is the flower smeller (gnome 3): the sleeper sleeps through the preparations (QA G1).
            _acorn = Pivot(_gnomes[2], "CascoBellota", _hatTip + new Vector3(0f, -0.035f, 0f));
            Prim(_acorn, "Cupula", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.2f, 0.12f, 0.2f), _brown);
            Prim(_acorn, "Rabito", PrimitiveType.Cylinder, new Vector3(0f, 0.07f, 0f), new Vector3(0.02f, 0.035f, 0.02f), _brown);
            // A dandelion clock: white seeds fanning out radially in the plane facing the lens, with tufted tips, so its spin
            // rhymes with the spinning wheel of shot 30 (match cut): a circle with white rivets round its rim.
            _dandelion = Pivot(cast, "DienteDeLeon", Clearing + new Vector3(-0.4f, 0f, -3.2f));
            Prim(_dandelion, "Tallo", PrimitiveType.Cylinder, new Vector3(0f, 0.15f, 0f), new Vector3(0.012f, 0.15f, 0.012f), _green);
            var puff = Pivot(_dandelion, "Vilano", new Vector3(0f, 0.32f, 0f));
            _dandelionPuff = puff;
            for (var i = 0; i < 16; i++)
            {
                var a = i * 22.5f;
                var dir = Quaternion.Euler(0f, 0f, a);
                Prim(puff, "Semilla", PrimitiveType.Cylinder, dir * new Vector3(0f, 0.04f, 0f), new Vector3(0.005f, 0.04f, 0.005f), _white, new Vector3(0f, 0f, a));
                Prim(puff, "Penacho", PrimitiveType.Sphere, dir * new Vector3(0f, 0.085f, 0f), Vector3.one * 0.022f, _white);
            }

            Prim(puff, "Centro", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.035f, _cream);
            _hubcap = Hubcap(cast);
            // The doorway lit from inside (only visible once the door swings out), sized from the door itself, and the old man's
            // own silhouette standing in it (shot 41).
            Doorway(cast);
            _doorLight = new GameObject("ContraluzPuerta").transform;
            _doorLight.SetParent(cast, false);
            _doorLight.position = Landing + new Vector3(0.3f, 1.5f, -1.0f);
            var backlight = _doorLight.gameObject.AddComponent<Light>();
            backlight.type = LightType.Point;
            backlight.range = 5f;
            backlight.intensity = 30f;
            backlight.color = S.Hex("#FFE2B0");
            _smoke = S.Particles(cast, "HumoPuerta", Landing + new Vector3(0.32f, 0.9f, -1.6f), "#B9B4C4", "#E8E4EE", new Vector2(0.6f, 1.4f),
                new Vector2(0.2f, 0.6f), new Vector2(1.5f, 2.5f), -0.02f, 40f, ParticleSystemShapeType.Sphere, 0.6f, 0f, Vector3.one, 0.3f, 200).gameObject;
            _dust = S.Particles(cast, "PolvoAterrizaje", Landing, "#D9C7A8", "#F1E7D2", new Vector2(0.8f, 2.2f), new Vector2(2f, 6f),
                new Vector2(0.8f, 1.6f), 0.1f, 160f, ParticleSystemShapeType.Circle, 3f, 0f, Vector3.one, 0.5f, 300).gameObject;
            _flock = Pivot(cast, "Bandada", new Vector3(170f, 11f, -2f));
            var random = new Random(3);
            for (var i = 0; i < 9; i++)
            {
                // A cartoon bird of the magic forest: a coloured body, wings in a V and a yellow beak (black ones read as bats).
                var bird = Pivot(_flock, "Pajaro", new Vector3((float)random.NextDouble() * 3f - 1.5f, (float)random.NextDouble() * 1.5f - 0.75f, (float)random.NextDouble() * 2f - 1f));
                var feathers = new[] { _pink, _teal, _lemon, _coral, _lilac }[i % 5];
                Prim(bird, "Cuerpo", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.2f, 0.16f, 0.3f), feathers);
                Prim(bird, "AlaI", PrimitiveType.Cube, new Vector3(-0.2f, 0.08f, 0f), new Vector3(0.35f, 0.03f, 0.14f), feathers, new Vector3(0f, 0f, -30f));
                Prim(bird, "AlaD", PrimitiveType.Cube, new Vector3(0.2f, 0.08f, 0f), new Vector3(0.35f, 0.03f, 0.14f), feathers, new Vector3(0f, 0f, 30f));
                Prim(bird, "Pico", PrimitiveType.Cube, new Vector3(0f, 0f, 0.17f), new Vector3(0.05f, 0.04f, 0.08f), _yellow);
            }
        }

        private static void BuildCamp(Transform cast)
        {
            var (table, chair, grill, tent) = CampKitBuilder.LoadOrBuild();
            var spots = new (GameObject prefab, string model, Vector3 offset, float yaw)[]
            {
                (grill, null, new Vector3(-4.4f, 0f, 1.4f), 0f),
                (table, null, new Vector3(-2.8f, 0f, 0.4f), 0f),
                (chair, null, new Vector3(-2.0f, 0f, -0.4f), 200f),
                (null, "NewAssets/SM_Cooler", new Vector3(-1.4f, 0f, 1.0f), 10f),
                (tent, null, new Vector3(-6.6f, 0f, 2.8f), 160f),
            };
            foreach (var (prefab, model, offset, yaw) in spots)
            {
                GameObject instance;
                if (prefab != null)
                {
                    instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cast);
                    instance.transform.SetPositionAndRotation(Clearing + offset, Quaternion.Euler(0f, yaw, 0f));
                }
                else
                {
                    instance = S.ModelConverted(cast, model, "Prefabs/__ninguno", Clearing + offset, 0.6f, yaw);
                }

                if (instance == null)
                    continue;
                foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
                    collider.enabled = false;
                _campProps.Add(instance.transform);
            }
        }

        // ---------- Screen (UI) ----------

        private static IntroScreen Screen(Camera camera)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            var canvasGo = new GameObject("PantallaIntro", typeof(RectTransform));
            canvasGo.transform.SetParent(_root, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var screen = canvasGo.AddComponent<IntroScreen>();
            var rect = (RectTransform)canvasGo.transform;

            var glasses = Full<RawImage>(rect, "Gafas");
            var tint = Full<Image>(rect, "Tinte");
            var words = new TMP_Text[4];
            var bursts = new RawImage[4];
            var shadows = new RawImage[4];
            var wordMaterial = WordMaterial(font);
            for (var i = 0; i < words.Length; i++)
            {
                shadows[i] = Panel(rect, "SombraEstallido" + (i + 1));
                bursts[i] = Panel(rect, "Estallido" + (i + 1));
                var word = Text(rect, "Palabra" + (i + 1), font, 140f, Color.white);
                word.fontSharedMaterial = wordMaterial;
                word.rectTransform.sizeDelta = new Vector2(1400f, 300f);
                words[i] = word;
            }

            var title = Text(rect, "Titulo", font, 190f, S.Hex("#FF6A13"));
            title.text = "GnoMore Campers";
            title.fontSharedMaterial = wordMaterial;
            title.rectTransform.sizeDelta = new Vector2(1800f, 320f);
            var flash = Full<Image>(rect, "Flash");
            var iris = Full<RawImage>(rect, "Iris");
            var fade = Full<Image>(rect, "Fundido");
            fade.color = Color.black;

            // Letterbox: cinema bars, always on. The animatic slate lives inside them (shot on top, sound below).
            var top = Bar(rect, "BandaSuperior", 1f);
            var bottom = Bar(rect, "BandaInferior", 0f);
            var slateTop = Text(top, "Plano", font, 30f, S.Hex("#CFD1D6"));
            slateTop.alignment = TextAlignmentOptions.Left;
            Stretch(slateTop.rectTransform, 32f);
            var slateBottom = Text(bottom, "Sonido", font, 26f, S.Hex("#9A9CA4"));
            slateBottom.fontStyle = FontStyles.Italic;
            Stretch(slateBottom.rectTransform, 32f);

            screen.Configure(slateTop, slateBottom, words, bursts, shadows, glasses, BlurVolume(), iris, tint, fade, flash, title);
            SkipIndicator(rect, font);
            return screen;
        }

        private static Image _skipFill;
        private static GameObject _skipHint;

        /// <summary>Hold-to-skip indicator in the bottom-right corner, above the letterbox: a ring that fills while the button is
        /// held and the hint next to it (player-facing text, in Spanish).</summary>
        private static void SkipIndicator(RectTransform canvas, TMP_FontAsset font)
        {
            var corner = new GameObject("Saltar", typeof(RectTransform)).GetComponent<RectTransform>();
            corner.SetParent(canvas, false);
            corner.anchorMin = corner.anchorMax = corner.pivot = new Vector2(1f, 0f);
            corner.anchoredPosition = new Vector2(-48f, LetterboxHeight + 28f);
            corner.sizeDelta = new Vector2(72f, 72f);
            var ring = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var back = corner.gameObject.AddComponent<Image>();
            back.sprite = ring;
            back.color = new Color(0f, 0f, 0f, 0.45f);
            back.raycastTarget = false;
            var fill = new GameObject("Relleno", typeof(RectTransform)).GetComponent<RectTransform>();
            fill.SetParent(corner, false);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            _skipFill = fill.gameObject.AddComponent<Image>();
            _skipFill.sprite = ring;
            _skipFill.type = Image.Type.Filled;
            _skipFill.fillMethod = Image.FillMethod.Radial360;
            _skipFill.fillOrigin = (int)Image.Origin360.Top;
            _skipFill.color = S.Hex("#FF6A13");
            _skipFill.raycastTarget = false;
            var hint = Text(corner, "Pista", font, 34f, Color.white);
            hint.text = "Mantén para saltar";
            hint.alignment = TextAlignmentOptions.Right;
            var hintRect = hint.rectTransform;
            hintRect.anchorMin = hintRect.anchorMax = new Vector2(0f, 0.5f);
            hintRect.pivot = new Vector2(1f, 0.5f);
            hintRect.anchoredPosition = new Vector2(-18f, 0f);
            hintRect.sizeDelta = new Vector2(520f, 60f);
            // The fill shows and hides the whole corner (the ring's back is its parent): hide it until something is held.
            _skipHint = corner.gameObject;
            corner.gameObject.SetActive(false);
        }

        private const float LetterboxHeight = 86f;

        private static RectTransform Bar(RectTransform parent, string name, float y)
        {
            var bar = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            bar.SetParent(parent, false);
            bar.anchorMin = new Vector2(0f, y);
            bar.anchorMax = new Vector2(1f, y);
            bar.pivot = new Vector2(0.5f, y);
            bar.sizeDelta = new Vector2(0f, LetterboxHeight);
            var image = bar.gameObject.AddComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;
            return bar;
        }

        private static void Stretch(RectTransform rect, float margin)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(margin, 0f);
            rect.offsetMax = new Vector2(-margin, 0f);
        }

        private static RawImage Panel(RectTransform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.GetComponent<RectTransform>().SetParent(parent, false);
            var image = go.AddComponent<RawImage>();
            image.raycastTarget = false;
            go.SetActive(false);
            return image;
        }

        private static T Full<T>(RectTransform parent, string name) where T : Graphic
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var graphic = go.AddComponent<T>();
            graphic.raycastTarget = false;
            go.SetActive(false);
            return graphic;
        }

        private static TextMeshProUGUI Text(RectTransform parent, string name, TMP_FontAsset font, float size, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.GetComponent<RectTransform>().SetParent(parent, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            if (font != null)
                text.font = font;
            text.fontSize = size;
            text.color = colour;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Comic lettering: thick ink outline and a hard offset shadow.</summary>
        private static Material WordMaterial(TMP_FontAsset font)
        {
            if (font == null)
                return null;
            var material = AssetDatabase.LoadAssetAtPath<Material>(WordMaterialPath);
            if (material == null)
            {
                material = new Material(font.material);
                AssetDatabase.CreateAsset(material, WordMaterialPath);
            }

            material.shader = font.material.shader;
            material.CopyPropertiesFromMaterial(font.material);
            material.SetFloat("_OutlineWidth", 0.24f);
            material.SetColor("_OutlineColor", S.Hex("#2B2622"));
            material.EnableKeyword("OUTLINE_ON");
            material.SetColor("_UnderlayColor", new Color(0.17f, 0.15f, 0.13f, 1f));
            material.SetFloat("_UnderlayOffsetX", 0.6f);
            material.SetFloat("_UnderlayOffsetY", -0.6f);
            material.SetFloat("_UnderlaySoftness", 0f);
            material.EnableKeyword("UNDERLAY_ON");
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Blur of the view through his glasses: anything past arm's length is a smear of colour.</summary>
        private static Volume BlurVolume()
        {
            var profile = FreshAsset<VolumeProfile>(BlurPath);
            var dof = profile.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(0.9f);
            dof.gaussianEnd.Override(2.6f);
            dof.gaussianMaxRadius.Override(1.5f);
            dof.highQualitySampling.Override(true);
            SaveProfile(profile);
            var volume = new GameObject("DesenfoqueGafas").AddComponent<Volume>();
            volume.transform.SetParent(_root, false);
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.weight = 0f;
            volume.sharedProfile = profile;
            return volume;
        }

        // ---------- Timeline assembly ----------

        private sealed class Cut
        {
            public string Id;
            public double Start, Duration;
            public CinemachineCamera Camera;
            public (Vector3 position, Vector3 look)? EndPose; // C10.A: where a moving camera ends, so background clears cover the whole move
            public double End => Start + Duration;
            public double At(float fraction) => Start + Duration * fraction;
        }

        private static TimelineAsset _timeline;
        private static PlayableDirector _director;
        private static CinemachineTrack _cinemachine;
        private static IntroScreenTrack _slateTrack, _wordTrack, _overlayTrack;
        private static GroupTrack _cameraGroup, _castGroup;
        private static Transform _cameras;
        private static NoiseSettings _handheld;
        private static readonly Dictionary<(Object, string), TrackAsset> _tracks = new();
        private static readonly Dictionary<TrackAsset, double> _trackEnd = new();
        private static readonly List<Cut> _cuts = new();
        private static double _time;
        private static Light _sun;
        private static IntroScreen _screen;

        private static void AssembleTimeline(Camera camera, Light sun, IntroScreen screen)
        {
            _tracks.Clear();
            _trackEnd.Clear();
            _cuts.Clear();
            _time = 0.0;
            _sun = sun;
            _screen = screen;
            _handheld = AssetDatabase.LoadAssetAtPath<NoiseSettings>("Packages/com.unity.cinemachine/Presets/Noise/Handheld_normal_mild.asset");

            if (AssetDatabase.LoadAssetAtPath<TimelineAsset>(TimelinePath) != null)
                AssetDatabase.DeleteAsset(TimelinePath);
            _timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(_timeline, TimelinePath);
            _timeline.editorSettings.frameRate = 30.0;

            var directorGo = new GameObject("DirectorIntro");
            directorGo.transform.SetParent(_root, false);
            _director = directorGo.AddComponent<PlayableDirector>();
            _director.playableAsset = _timeline;
            _director.playOnAwake = true;
            _director.extrapolationMode = DirectorWrapMode.Hold;
            // The audio clock drives the Timeline so music and the synced hits never drift from the picture (QA T6).
            _director.timeUpdateMode = DirectorUpdateMode.DSPClock;
            var intro = directorGo.AddComponent<IntroDirector>();
            // The game's illustrated look: ink lines and paper grain (no canopy dapple: most of the intro is open sky).
            var look = directorGo.AddComponent<BetterTogether.Environment.PostProcessLook>();
            var lookSettings = new SerializedObject(look);
            lookSettings.FindProperty("_inkStrength").floatValue = 1f;
            // Bold contour like the animatic (direccion-de-arte.md §3.4); only the trailer, Alturas keeps 1.
            lookSettings.FindProperty("_inkThickness").floatValue = TrailerInkThickness;
            lookSettings.FindProperty("_dappleStrength").floatValue = 0f;
            lookSettings.ApplyModifiedPropertiesWithoutUndo();

            _slateTrack = _timeline.CreateTrack<IntroScreenTrack>(null, "Claqueta");
            _slateTrack.Channel = IntroScreenChannel.Slate;
            _overlayTrack = _timeline.CreateTrack<IntroScreenTrack>(null, "Pantalla");
            _overlayTrack.Channel = IntroScreenChannel.Overlay;
            _wordTrack = _timeline.CreateTrack<IntroScreenTrack>(null, "Onomatopeyas");
            _wordTrack.Channel = IntroScreenChannel.Words;
            foreach (var track in new[] { _slateTrack, _overlayTrack, _wordTrack })
                _director.SetGenericBinding(track, screen);
            _cinemachine = _timeline.CreateTrack<CinemachineTrack>(null, "Planos");
            _director.SetGenericBinding(_cinemachine, camera.GetComponent<CinemachineBrain>());
            _cameraGroup = _timeline.CreateTrack<GroupTrack>(null, "Movimientos de camara");
            _castGroup = _timeline.CreateTrack<GroupTrack>(null, "Actores y atrezo");
            _cameras = Group("Camaras");
            AudioTracks(directorGo.transform);

            CabEyes();
            Shots();
            ClearSightLines();
            ApplyClears();

            var starts = new float[_cuts.Count];
            for (var i = 0; i < starts.Length; i++)
                starts[i] = (float)_cuts[i].Start;
            intro.Configure(screen, starts, _skipFill, _skipHint);
            EditorUtility.SetDirty(_timeline);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Cinema rule "nothing covers the subject": background trees whose trunk or crown comes within reach of a camera's
        /// line of sight to its subject are removed (the forest stays dense everywhere no camera looks through).
        /// </summary>
        private static void ClearSightLines()
        {
            var removed = 0;
            for (var i = _forest.Count - 1; i >= 0; i--)
            {
                var (tree, height, radius) = _forest[i];
                if (tree == null)
                {
                    _forest.RemoveAt(i);
                    continue;
                }

                // Measured trunk (imported models do not keep their pivot on the trunk).
                var bounds = S.MeasureBounds(tree.gameObject);
                var basePoint = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                radius = Mathf.Max(radius, Mathf.Max(bounds.extents.x, bounds.extents.z));
                if (height <= 0f)
                    height = bounds.size.y;
                foreach (var (from, to, fov) in _sightLines)
                {
                    // Anything of the tree (trunk or crown) inside the central part of the frame and in front of the subject.
                    var forward = (to - from).normalized;
                    var subject = Vector3.Distance(from, to);
                    var halfHeight = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
                    // The lens inside the tree's volume (a low crown wrapping the camera) always blocks.
                    var blocks = bounds.SqrDistance(from) < 1f;
                    for (var k = 1; k <= 5 && !blocks; k++)
                    {
                        var point = basePoint + Vector3.up * (height * k / 5.5f);
                        var reach = k >= 4 ? radius : height * 0.06f;
                        var v = point - from;
                        var depth = Vector3.Dot(v, forward);
                        // Also catches a crown that spreads in front of the lens from a trunk beside it.
                        if (depth < -reach || depth > subject + 0.5f)
                            continue;
                        var lateral = (v - forward * depth).magnitude;
                        // The lens inside (or brushing) a crown blocks too.
                        blocks = v.magnitude < reach + 0.8f || lateral - reach < Mathf.Max(depth, 0.5f) * halfHeight * 0.55f;
                    }

                    if (!blocks)
                        continue;
                    Object.DestroyImmediate(tree.gameObject);
                    _forest.RemoveAt(i);
                    removed++;
                    break;
                }
            }

            Debug.Log($"{LogPrefix} {removed} trees cleared from the cameras' lines of sight.");
        }

        private static Vector3 _cabEyes;

        /// <summary>Where his eyes are when he sits in the cab (measured on the puppet, not guessed), for the cab cameras.</summary>
        private static void CabEyes()
        {
            var t = _puppet.transform;
            var (position, rotation) = (t.position, t.rotation);
            t.SetPositionAndRotation(Cab + new Vector3(-0.2f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
            _puppet.Evaluate(PuppetPose.Idle, 0f);
            _cabEyes = _puppet.Head.TransformPoint(new Vector3(0f, 0.17f, 0.13f));
            t.SetPositionAndRotation(position, rotation);
        }

        // ---------- Sound (provisional pass with the project's own cues; the slate says what each shot should really sound like) ----------

        private const string SfxFolder = "Assets/_Project/Audio/SFX";
        private static AudioTrack _musicTrack, _ambienceTrack;
        private static readonly List<AudioTrack> _sfxTracks = new();
        private static readonly Dictionary<AudioTrack, double> _audioEnd = new();

        /// <summary>Music, ambience and effects tracks, each through its own source on the game's mixer groups (so the
        /// player's volume settings apply). Effects get several tracks so close sounds can overlap.</summary>
        private static void AudioTracks(Transform director)
        {
            _sfxTracks.Clear();
            _audioEnd.Clear();
            var group = _timeline.CreateTrack<GroupTrack>(null, "Sonido");
            _musicTrack = AudioTrackOn(group, "Musica", director, AudioManager.MusicGroup);
            _ambienceTrack = AudioTrackOn(group, "Ambiente", director, AudioManager.SfxGroup);
            for (var i = 0; i < 3; i++)
                _sfxTracks.Add(AudioTrackOn(group, "Efectos " + (i + 1), director, AudioManager.SfxGroup));
        }

        private static AudioTrack AudioTrackOn(GroupTrack group, string name, Transform director, UnityEngine.Audio.AudioMixerGroup mixer)
        {
            var track = _timeline.CreateTrack<AudioTrack>(group, name);
            var go = new GameObject("Audio" + name.Replace(" ", string.Empty));
            go.transform.SetParent(director, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.outputAudioMixerGroup = mixer;
            _director.SetGenericBinding(track, source);
            return track;
        }

        private static AudioClip CueClip(string cue)
        {
            var asset = AssetDatabase.LoadAssetAtPath<SoundCue>($"{SfxFolder}/SFX_{cue}.asset");
            if (asset == null)
            {
                Debug.LogWarning($"{LogPrefix} Missing sound cue SFX_{cue}.");
                return null;
            }

            if (asset.Variations != null)
                foreach (var clip in asset.Variations)
                    if (clip != null)
                        return clip;
            return asset.Sound as AudioClip;
        }

        private static AudioClip TrackClip(string path)
        {
            var track = AssetDatabase.LoadAssetAtPath<MusicTrack>(path);
            if (track == null || track.Clip == null)
                Debug.LogWarning($"{LogPrefix} Missing music track {path}.");
            return track != null ? track.Clip : null;
        }

        /// <summary>A sound effect at a point of a cut, on the first effects track that is free at that moment.</summary>
        private static void Sfx(Cut cut, string cue, float at, float volume = 1f, float maxLength = 2.5f)
        {
            var clip = CueClip(cue);
            if (clip == null)
                return;
            var start = cut.At(at);
            var length = Math.Min(clip.length, maxLength);
            var track = _sfxTracks[0];
            foreach (var candidate in _sfxTracks)
                if (!_audioEnd.TryGetValue(candidate, out var end) || end <= start + 0.001)
                {
                    track = candidate;
                    break;
                }

            Place(track, clip, start, start + length, volume, false, 0.0, Math.Min(0.15, length * 0.3), cue);
        }

        /// <summary>A music or ambience bed from a point of one cut to a point of another, looped and faded at both ends.</summary>
        private static void Bed(AudioTrack track, string path, Cut fromCut, float from, Cut toCut, float to, float volume, double fadeIn, double fadeOut)
        {
            var clip = TrackClip(path);
            if (clip == null)
                return;
            Place(track, clip, fromCut.At(from), toCut.At(to), volume, true, fadeIn, fadeOut, System.IO.Path.GetFileNameWithoutExtension(path));
        }

        private static void Place(AudioTrack track, AudioClip clip, double start, double end, float volume, bool loop, double fadeIn, double fadeOut, string name)
        {
            var timelineClip = track.CreateClip(clip);
            timelineClip.start = start;
            timelineClip.duration = Math.Max(0.05, end - start);
            timelineClip.displayName = name;
            timelineClip.easeInDuration = Math.Min(fadeIn, timelineClip.duration * 0.5);
            timelineClip.easeOutDuration = Math.Min(fadeOut, timelineClip.duration * 0.5);
            var asset = (AudioPlayableAsset)timelineClip.asset;
            asset.loop = loop;
            // Timeline 1.8 keeps the clip volume in a serialized field with no public setter.
            var so = new SerializedObject(asset);
            var property = so.FindProperty("m_ClipProperties.volume");
            if (property != null)
            {
                property.floatValue = volume;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            _audioEnd[track] = Math.Max(_audioEnd.TryGetValue(track, out var e) ? e : 0.0, end);
        }

        // ---------- Shot-list vocabulary ----------

        /// <summary>
        /// A cut: a fixed CinemachineCamera at <paramref name="position"/> looking at <paramref name="look"/>, held for
        /// <paramref name="duration"/> seconds, with its slate. Shots run back to back in the order they are declared.
        /// </summary>
        private static Cut Shot(string id, float duration, string framing, string action, string sound, Vector3 position, Vector3 look, float fov,
            float dutch = 0f, float handheld = 0f)
        {
            var go = new GameObject($"P{id}");
            go.transform.SetParent(_cameras, false);
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(look - position, Vector3.up));
            var camera = go.AddComponent<CinemachineCamera>();
            var lens = LensSettings.Default;
            lens.FieldOfView = fov;
            lens.Dutch = dutch;
            lens.NearClipPlane = 0.03f;
            lens.FarClipPlane = 4500f;
            camera.Lens = lens;
            if (handheld > 0f && _handheld != null)
            {
                var noise = go.AddComponent<CinemachineBasicMultiChannelPerlin>();
                noise.NoiseProfile = _handheld;
                noise.AmplitudeGain = handheld;
                noise.FrequencyGain = 1.2f;
            }

            _sightLines.Add((position, look, fov));
            var cut = new Cut { Id = id, Start = _time, Duration = duration, Camera = camera };
            var clip = _cinemachine.CreateClip<CinemachineShot>();
            clip.start = cut.Start;
            clip.duration = duration;
            clip.displayName = $"{id} {framing}";
            var shot = (CinemachineShot)clip.asset;
            shot.VirtualCamera.exposedName = GUID.Generate().ToString();
            _director.SetReferenceValue(shot.VirtualCamera.exposedName, camera);

            var slate = Screen(_slateTrack, cut, 0f, 1f, $"{id}");
            slate.Kind = IntroScreenKind.Slate;
            slate.Text = $"<b>{id}</b>  ·  {framing}  ·  {duration:0.0} s  —  <color=#8A8C94>{action}</color>|♪ {sound}";

            _cuts.Add(cut);
            _time += duration;
            return cut;
        }

        /// <summary>
        /// Camera position that frames a subject so it fills <paramref name="fill"/> of the frame height, seen from
        /// <paramref name="direction"/> (from the subject towards the camera). The animatic's rule: in close shots the subject
        /// owns the frame.
        /// </summary>
        private static Vector3 Framing(Vector3 subject, float height, float fill, float fov, Vector3 direction)
        {
            var distance = height / fill * 0.5f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            return subject + direction.normalized * distance;
        }

        private static readonly Dictionary<string, Material> _flatColours = new();

        /// <summary>
        /// Flat colour card behind the subject of a close shot (the animatic's bg(colour)): a quad on the shot's camera,
        /// <paramref name="distance"/> metres away, covering the frame. Shown only during that cut.
        /// </summary>
        private static void Backdrop(Cut cut, string hex, float distance)
        {
            if (!_flatColours.TryGetValue(hex, out var material) || material == null)
            {
                var path = $"{Folder}/IntroFondo_{hex.TrimStart('#')}.mat";
                material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                    AssetDatabase.CreateAsset(material, path);
                }

                material.SetColor("_BaseColor", S.Hex(hex));
                EditorUtility.SetDirty(material);
                _flatColours[hex] = material;
            }

            var lens = cut.Camera.Lens;
            var fov = Mathf.Max(lens.FieldOfView, 60f);
            var height = 2.4f * distance * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            var card = Prim(cut.Camera.transform, "Fondo", PrimitiveType.Quad, new Vector3(0f, 0f, distance), new Vector3(height * 1.9f, height, 1f), material,
                new Vector3(0f, 0f, -lens.Dutch));
            card.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Show(card.gameObject, cut);
        }

        /// <summary>Coloured tint over the picture for part of a cut.</summary>
        private static void Tint(Cut cut, string hex, float fromAlpha, float toAlpha, float from = 0f, float to = 1f, IntroEase ease = IntroEase.InOut)
        {
            var clip = Overlay(cut, IntroScreenKind.Tint, from, to, fromAlpha, toAlpha, ease);
            clip.Colour = S.Hex(hex);
        }

        /// <summary>Where a world point lands on screen (0..1) from a cut's camera at its start.</summary>
        private static Vector2 OnScreen(Cut cut, Vector3 point)
        {
            var go = new GameObject("Medidor");
            var camera = go.AddComponent<Camera>();
            camera.aspect = 16f / 9f;
            camera.fieldOfView = cut.Camera.Lens.FieldOfView;
            go.transform.SetPositionAndRotation(cut.Camera.transform.position, cut.Camera.transform.rotation);
            var viewport = camera.WorldToViewportPoint(point);
            Object.DestroyImmediate(go);
            return new Vector2(viewport.x, viewport.y);
        }

        /// <summary>Moves the cut's camera during the shot (travelling, crane, dolly zoom). Lens values default to the shot's.</summary>
        private static void CameraMove(Cut cut, Vector3 toPosition, Vector3 toLook, float toFov = -1f, IntroEase ease = IntroEase.InOut, float from = 0f,
            float to = 1f, float shake = 0f, float toDutch = float.NaN)
        {
            var t = cut.Camera.transform;
            cut.EndPose = (toPosition, toLook);
            // The whole path of a moving camera must stay clear, not only where it ends.
            var startLook = t.position + t.forward * 10f;
            for (var k = 1; k <= 4; k++)
            {
                var f = k / 4f;
                _sightLines.Add((Vector3.Lerp(t.position, toPosition, f), Vector3.Lerp(startLook, toLook, f), toFov > 0f ? toFov : cut.Camera.Lens.FieldOfView));
            }
            var fromEuler = t.eulerAngles;
            var toEuler = Unwrap(fromEuler, Quaternion.LookRotation(toLook - toPosition, Vector3.up).eulerAngles);
            var lens = cut.Camera.Lens;
            var clip = MoveClip(t, "pose", cut, from, to, t.position, fromEuler);
            clip.FromPosition = t.position;
            clip.ToPosition = toPosition;
            clip.FromEuler = fromEuler;
            clip.ToEuler = toEuler;
            clip.Ease = ease;
            clip.Shake = shake;
            clip.Lens = true;
            clip.FromFov = lens.FieldOfView;
            clip.ToFov = toFov > 0f ? toFov : lens.FieldOfView;
            clip.FromDutch = lens.Dutch;
            clip.ToDutch = float.IsNaN(toDutch) ? lens.Dutch : toDutch;
        }

        /// <summary>Holds an actor still for a part of a cut (world position and Euler angles of its root).</summary>
        private static void Hold(Transform target, Cut cut, Vector3 position, Vector3 euler, float from = 0f, float to = 1f) =>
            Move(target, cut, position, position, euler, euler, IntroEase.Linear, from, to);

        private static IntroMoveClip Move(Transform target, Cut cut, Vector3 fromPosition, Vector3 toPosition, Vector3 fromEuler, Vector3 toEuler,
            IntroEase ease = IntroEase.InOut, float from = 0f, float to = 1f, float arc = 0f, float shake = 0f)
        {
            var clip = MoveClip(target, "pose", cut, from, to, fromPosition, fromEuler);
            clip.FromPosition = fromPosition;
            clip.ToPosition = toPosition;
            clip.FromEuler = fromEuler;
            clip.ToEuler = toEuler;
            clip.Ease = ease;
            clip.Arc = arc;
            clip.Shake = shake;
            return clip;
        }

        /// <summary>Local rotation of a part (ears, jaw, legs, door, wheels, the dish).</summary>
        private static void Turn(Transform part, Cut cut, Vector3 fromEuler, Vector3 toEuler, IntroEase ease = IntroEase.InOut, float from = 0f, float to = 1f)
        {
            var clip = MoveClip(part, "rotation", cut, from, to, part.localPosition, fromEuler);
            clip.Position = false;
            clip.FromEuler = fromEuler;
            clip.ToEuler = toEuler;
            clip.Ease = ease;
        }

        /// <summary>Local position of a part (the rabbit's jaw dropping to the floor, the photo's gnome).</summary>
        private static void Slide(Transform part, Cut cut, Vector3 fromPosition, Vector3 toPosition, IntroEase ease = IntroEase.InOut, float from = 0f, float to = 1f,
            float shake = 0f)
        {
            var clip = MoveClip(part, "position", cut, from, to, fromPosition, Vector3.zero);
            clip.Rotation = false;
            clip.FromPosition = fromPosition;
            clip.ToPosition = toPosition;
            clip.Ease = ease;
            clip.Shake = shake;
        }

        /// <summary>Squash and stretch on its own track, so it layers over the actor's moves.</summary>
        private static void Squash(Transform target, Cut cut, Vector3 fromScale, Vector3 toScale, IntroEase ease = IntroEase.OutElastic, float from = 0f, float to = 1f)
        {
            var clip = MoveClip(target, "scale", cut, from, to, Vector3.zero, Vector3.zero, fromScale);
            clip.Position = false;
            clip.Rotation = false;
            clip.Scale = true;
            clip.FromScale = fromScale;
            clip.ToScale = toScale;
            clip.Ease = ease;
        }

        /// <summary>
        /// Adds a move clip to the target's track for a channel. If the actor was last posed before this cut and the clip
        /// starts after the cut does, the gap is filled with a hold of the clip's first pose (so a pose from another set never
        /// shows); a clip that overlaps the previous one is a mistake in the shot list and is reported.
        /// </summary>
        private static IntroMoveClip MoveClip(Transform target, string channel, Cut cut, float from, float to, Vector3 holdPosition, Vector3 holdEuler,
            Vector3 holdScale = default)
        {
            var track = Track<IntroMoveTrack>(target, channel, target, _castGroup, cut.Camera != null && target == cut.Camera.transform);
            var start = cut.At(from);
            var end = cut.At(to);
            var previous = _trackEnd.TryGetValue(track, out var e) ? e : -1.0;
            if (start < previous - 0.0005)
                Debug.LogError($"{LogPrefix} Overlapping moves on {target.name} ({channel}) at shot {cut.Id}.");
            if (start > cut.Start + 0.0005 && previous < start - 0.0005)
            {
                var hold = AddClip<IntroMoveClip>(track, Math.Max(previous, cut.Start), start, $"{cut.Id} espera");
                hold.Position = channel != "rotation" && channel != "scale";
                hold.Rotation = channel != "position" && channel != "scale";
                hold.Scale = channel == "scale";
                hold.FromPosition = hold.ToPosition = holdPosition;
                hold.FromEuler = hold.ToEuler = holdEuler;
                hold.FromScale = hold.ToScale = holdScale;
                hold.Ease = IntroEase.Linear;
            }

            var clip = AddClip<IntroMoveClip>(track, start, end, cut.Id);
            _trackEnd[track] = end;
            return clip;
        }

        /// <summary>Old-man pose for a part of a cut.</summary>
        private static IntroPoseClip Pose(ViejitoPuppet puppet, Cut cut, PuppetPose pose, bool legs = true, float crooked = 0f, float speed = 1f, float from = 0f, float to = 1f)
        {
            var track = Track<IntroPoseTrack>(puppet, "pose", puppet, _castGroup, false);
            var clip = AddClip<IntroPoseClip>(track, cut.At(from), cut.At(to), $"{cut.Id} {pose}");
            clip.Pose = pose;
            clip.Legs = legs;
            clip.Crooked = crooked;
            clip.Speed = speed;
            return clip;
        }

        /// <summary>Shows a prop (or a gag swap) for a part of a cut; outside its clips it is hidden.</summary>
        private static void Show(GameObject go, Cut cut, float from = 0f, float to = 1f)
        {
            var track = (ActivationTrack)Track<ActivationTrack>(go, "active", go, _castGroup, false);
            var clip = track.CreateDefaultClip();
            clip.start = cut.At(from);
            clip.duration = Math.Max(1.0 / 60.0, cut.At(to) - cut.At(from));
            clip.displayName = cut.Id;
        }

        /// <summary>Shows a prop from a point of a cut to the end of the intro.</summary>
        private static void ShowFrom(GameObject go, Cut cut, float from, double until)
        {
            var track = (ActivationTrack)Track<ActivationTrack>(go, "active", go, _castGroup, false);
            var clip = track.CreateDefaultClip();
            clip.start = cut.At(from);
            clip.duration = Math.Max(1.0 / 60.0, until - clip.start);
            clip.displayName = cut.Id;
        }

        private static void Word(Cut cut, string text, string colour, Vector2 position, float from = 0f, float to = 1f, float size = 1f, float tilt = -8f)
        {
            var clip = Screen(_wordTrack, cut, from, to, text);
            clip.Kind = IntroScreenKind.Word;
            clip.Text = text;
            // Loud sounds in capitals get a comic burst; small marks and whispers stay bare.
            clip.Burst = text.Length > 2 && char.IsLetter(text[0]) && text == text.ToUpperInvariant();
            clip.Colour = S.Hex(colour);
            clip.Position = position;
            clip.Size = size;
            clip.Tilt = tilt;
        }

        private static IntroScreenClip Overlay(Cut cut, IntroScreenKind kind, float from = 0f, float to = 1f, float start = 1f, float end = 0f,
            IntroEase ease = IntroEase.InOut, Vector2 position = default)
        {
            var clip = Screen(_overlayTrack, cut, from, to, kind.ToString());
            clip.Kind = kind;
            clip.From = start;
            clip.To = end;
            clip.Ease = ease;
            clip.Position = position == default ? new Vector2(0.5f, 0.5f) : position;
            return clip;
        }

        private static IntroScreenClip Screen(IntroScreenTrack track, Cut cut, float from, float to, string name) =>
            AddClip<IntroScreenClip>(track, cut.At(from), cut.At(to), name);

        private static T AddClip<T>(TrackAsset track, double start, double end, string name) where T : PlayableAsset
        {
            var clip = track.CreateClip<T>();
            clip.start = start;
            clip.duration = Math.Max(1.0 / 60.0, end - start);
            clip.displayName = name;
            return (T)clip.asset;
        }

        private static TrackAsset Track<T>(Object key, string channel, Object binding, GroupTrack group, bool camera) where T : TrackAsset, new()
        {
            if (_tracks.TryGetValue((key, channel), out var existing))
                return existing;
            var name = channel == "pose" || channel == "active" ? key.name : $"{key.name} ({channel})";
            var track = _timeline.CreateTrack<T>(camera ? _cameraGroup : group, name);
            _director.SetGenericBinding(track, binding);
            _tracks[(key, channel)] = track;
            return track;
        }

        /// <summary>Euler angles of <paramref name="to"/> moved by whole turns to be the shortest way from <paramref name="from"/>.</summary>
        private static Vector3 Unwrap(Vector3 from, Vector3 to) =>
            new(from.x + Mathf.DeltaAngle(from.x, to.x), from.y + Mathf.DeltaAngle(from.y, to.y), from.z + Mathf.DeltaAngle(from.z, to.z));

        /// <summary>Euler angles that make an actor (forward +Z) face a point on the ground plane.</summary>
        private static Vector3 Facing(Vector3 from, Vector3 to)
        {
            var d = to - from;
            return new Vector3(0f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f);
        }
    }
}
