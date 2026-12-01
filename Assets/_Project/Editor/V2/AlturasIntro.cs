// V2 editor tool: sets up the intro cinematic of the standalone Alturas scene (Docs/v2/intro-campista.md, CamperIntro): the giant
// puffball that catapults the motorhome, the provisional old-man puppet, the effects (dust, black exhaust smoke, leaves, spores),
// the sounds and the terrain profile of the drive. The network scene gets none of it.
using System.Collections.Generic;
using BetterTogether.Audio;
using BetterTogether.Cinematics;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    internal static partial class AlturasDressing
    {
        private const string SfxFolder = "Assets/_Project/Audio/SFX/";

        private static void Intro(Transform dressed)
        {
            if (_network)
                return;
            var camp = dressed.Find("Campamento");
            var van = camp != null ? camp.Find("Caravana") : null;
            if (van == null)
            {
                Debug.LogWarning("[AlturasIntro] No motorhome in the camp: the intro is not set up.");
                return;
            }

            var root = new GameObject("IntroCampista").transform;
            root.SetParent(dressed);

            // The forest's revenge: a giant puffball right where he drives, which catapults him over the canopy.
            var launch = OnGround(CamperIntroPath.Launch);
            var direction = (CamperIntroPath.Launch - CamperIntroPath.DriveStart).normalized;
            var puffball = S.Spawn(root, "BejinGigante", S._puffMesh, S._puff, launch + direction * 2.2f, Quaternion.identity, 5.5f).transform;
            var spores = S.Particles(root, "Esporas", Vector3.zero, "#B8FFF0", "#FFFFFF", new Vector2(0.15f, 0.45f), new Vector2(2f, 6f),
                new Vector2(1.2f, 2.4f), -0.05f, 0f, ParticleSystemShapeType.Sphere, 1.2f, 0f, Vector3.one, 0.8f, 200);

            var puppet = (GameObject)PrefabUtility.InstantiatePrefab(ViejitoPuppetBuilder.LoadOrBuild(), root);
            puppet.transform.position = CamperIntroPath.Rest + new Vector3(-1.3f, 0f, -4f);

            var dust = S.Particles(root, "Polvo", Vector3.zero, "#F5C9A8", "#FFE9D6", new Vector2(0.4f, 1.1f), new Vector2(1f, 4f),
                new Vector2(0.8f, 1.6f), -0.02f, 0f, ParticleSystemShapeType.Sphere, 1.2f, 0f, Vector3.one, 0.6f, 400);
            var smoke = S.Particles(root, "HumoNegro", Vector3.zero, "#2B2622", "#55575D", new Vector2(0.35f, 0.8f), new Vector2(0.3f, 1.2f),
                new Vector2(0.9f, 1.8f), -0.08f, 0f, ParticleSystemShapeType.Sphere, 0.15f, 0f, Vector3.one, 0.4f, 300);
            var leaves = S.Particles(root, "Hojas", Vector3.zero, "#FF8A3D", "#8FE08A", new Vector2(0.12f, 0.3f), new Vector2(2f, 7f),
                new Vector2(1.4f, 2.6f), 0.35f, 0f, ParticleSystemShapeType.Sphere, 1.4f, 0f, Vector3.one, 1.2f, 600);

            // Terrain profile under the drive, so the wheels stay on the ground over the hills.
            var ground = new float[33];
            for (var i = 0; i < ground.Length; i++)
                ground[i] = OnGround(Vector3.Lerp(CamperIntroPath.DriveStart, CamperIntroPath.Launch, i / (ground.Length - 1f))).y;

            // What he unpacks, in throwing order: the kit first, then the rest of his things.
            var items = new List<Transform>();
            var styles = new List<int>();
            void Add(string name, int style)
            {
                for (var c = 0; c < camp.childCount; c++)
                {
                    var child = camp.GetChild(c);
                    if (child.name != name || items.Contains(child))
                        continue;
                    items.Add(child);
                    styles.Add(style);
                }
            }

            Add("Camping_Parrilla", 0);
            Add("Camping_Mesa", 1);
            Add("Camping_Silla", 1);
            Add("SM_Cooler", 0);
            Add("Camping_Tienda", 2);
            Add("SM_Backpack", 0);
            Add("SM_Lantern", 0);
            Add("barrel", 0);

            var body = van.Find("Carroceria");
            var wheels = new List<Transform>();
            foreach (var name in new[] { "Rueda_DD", "Rueda_DI", "Rueda_TD", "Rueda_TI" })
            {
                var wheel = van.Find(name);
                if (wheel != null)
                    wheels.Add(wheel);
            }

            SoundCue Cue(string name) => AssetDatabase.LoadAssetAtPath<SoundCue>(SfxFolder + name + ".asset");
            var sounds = new[]
            {
                Cue("SFX_Horn"), Cue("SFX_BalloonPop"), Cue("SFX_StatueBoom"), Cue("SFX_LogSnap"), Cue("SFX_BushSearch"),
                Cue("SFX_LandCamper"), Cue("SFX_LogDrop"), Cue("SFX_PhotoShutter"), Cue("SFX_Win"),
            };
            var noise = AssetDatabase.LoadAssetAtPath<NoiseSettings>("Packages/com.unity.cinemachine/Presets/Noise/Handheld_normal_mild.asset");
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/LilitaOne/LilitaOne-Regular SDF.asset");
            if (noise == null)
                Debug.LogWarning("[AlturasIntro] Cinemachine handheld noise preset not found: the shots will be steady.");

            var intro = root.gameObject.AddComponent<CamperIntro>();
            intro.Configure(van, body, body != null ? body.Find("Puerta") : null, body != null ? body.Find("Parabolica") : null,
                body != null ? body.Find("ToldoElectrico") : null, van.Find("PostesToldo"), wheels.ToArray(),
                puppet.GetComponent<ViejitoPuppet>(), puffball, items.ToArray(), styles.ToArray(), ground, launch.y,
                dust, smoke, leaves, spores, noise, font, sounds);
            // Door layout: the gnomes start in their burrow and the intro plays when they squash the button that opens the door.
            intro.SetPlayOnStart(!BurrowLayout.DoorExit);
            // Opening: the road with the bend he misses, the giant map over the windshield, the meadow, and three gnomes.
            var roadGround = new float[25];
            for (var i = 0; i < roadGround.Length; i++)
                roadGround[i] = OnGround(Vector3.Lerp(CamperIntroPath.RoadStart, CamperIntroPath.Curve, i / (roadGround.Length - 1f))).y;
            Road(root);
            // The cause of the first jump: a puffball right where the road bends, straight in his path (the forest's first prank).
            var bumpAt = OnGround(CamperIntroPath.Curve + (CamperIntroPath.DriveStart - CamperIntroPath.Curve).normalized * 2.6f);
            S.Spawn(root, "BejinCurva", S._puffMesh, S._puff, bumpAt, Quaternion.identity, 2.2f);
            var map = Map(body);
            var gnomes = IntroGnomes(root);
            // Terrain heights on a 1 m grid, so every camera stands over the real ground (never inside a hill).
            var terrain = new float[81 * 81];
            for (var z = 0; z < 81; z++)
            for (var x = 0; x < 81; x++)
                terrain[z * 81 + x] = OnGround(new Vector3(x - 40f, 0f, z - 40f)).y;
            intro.ConfigureOpening(roadGround, OnGround(CamperIntroPath.DriveStart).y, map, gnomes, terrain);
            Debug.Log($"[AlturasIntro] Intro set up: {items.Count} props to unpack, {wheels.Count} wheels, {gnomes.Length} gnomes.");
        }

        private const string IntroMeshPath = "Assets/_Project/Models/V2/Caravana/Intro_Mallas.asset";

        /// <summary>An asphalt road (the city's) up the south-west, with white edge lines, a yellow dashed centre line, a bend
        /// to the left and a warning sign that he never sees.</summary>
        private static void Road(Transform root)
        {
            var centre = new List<Vector3>();
            var start = CamperIntroPath.RoadStart + (CamperIntroPath.RoadStart - CamperIntroPath.Curve).normalized * 2f;
            for (var i = 0; i <= 16; i++)
                centre.Add(Vector3.Lerp(start, CamperIntroPath.Curve, i / 16f));
            for (var i = 1; i <= 12; i++)
                centre.Add(CamperIntroPath.Turn(i / 12f));

            var k = new CaravanCartoonBuilder.Kit();
            Vector3 At(Vector3 p, Vector3 side, float offset, float lift)
            {
                var q = p + side * offset;
                return new Vector3(q.x, OnGround(q).y + lift, q.z);
            }

            for (var i = 0; i < centre.Count - 1; i++)
            {
                var a = centre[i];
                var b = centre[i + 1];
                var sideA = Vector3.Cross(Vector3.up, (b - a).normalized);
                var sideB = i + 2 < centre.Count ? Vector3.Cross(Vector3.up, (centre[i + 2] - b).normalized) : sideA;

                void Band(float from, float to, float lift, CaravanCartoonBuilder.C colour)
                {
                    k.Colour = colour;
                    var p0 = At(a, sideA, from, lift);
                    var p1 = At(a, sideA, to, lift);
                    var p2 = At(b, sideB, to, lift);
                    var p3 = At(b, sideB, from, lift);
                    k.Panel(p0, p1, p2, Vector3.up);
                    k.Panel(p0, p2, p3, Vector3.up);
                }

                Band(-2.3f, 2.3f, 0.05f, CaravanCartoonBuilder.C.Gunmetal);
                Band(-2.05f, -1.9f, 0.058f, CaravanCartoonBuilder.C.Body);
                Band(1.9f, 2.05f, 0.058f, CaravanCartoonBuilder.C.Body);
                if (i % 2 == 0)
                    Band(-0.07f, 0.07f, 0.058f, CaravanCartoonBuilder.C.Amber);
            }

            // Warning sign on the outside of the bend: a big yellow diamond with an arrow to the left, facing the oncoming road.
            var sign = CamperIntroPath.Curve + new Vector3(3.2f, 0f, 2.2f);
            sign.y = OnGround(sign).y;
            k.Colour = CaravanCartoonBuilder.C.Steel;
            k.Tube(new[] { sign, sign + Vector3.up * 2.1f }, 0.05f, 6);
            var face = Quaternion.Euler(0f, 0f, 45f);
            k.Colour = CaravanCartoonBuilder.C.Graphite;
            k.Box(sign + new Vector3(0f, 2.1f, -0.04f), new Vector3(1.2f, 1.2f, 0.04f), face);
            k.Colour = CaravanCartoonBuilder.C.Amber;
            k.Box(sign + new Vector3(0f, 2.1f, -0.07f), new Vector3(1.08f, 1.08f, 0.03f), face);
            k.Colour = CaravanCartoonBuilder.C.Tyre;
            k.Box(sign + new Vector3(-0.05f, 2.1f, -0.09f), new Vector3(0.6f, 0.1f, 0.02f), Quaternion.identity);
            k.Box(sign + new Vector3(0.18f, 2.22f, -0.09f), new Vector3(0.1f, 0.34f, 0.02f), Quaternion.identity);
            k.Box(sign + new Vector3(-0.3f, 2.1f, -0.09f), new Vector3(0.24f, 0.24f, 0.02f), Quaternion.Euler(0f, 0f, 45f));

            var mesh = k.Build("Intro_Carretera");
            SaveIntroMesh(mesh, true);
            var go = new GameObject("Carretera");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = CaravanCartoonBuilder.SharedMaterial();
        }

        /// <summary>The giant road map, unfolded and stuck over the windshield by the wind (child of the body, hidden until the intro).</summary>
        private static Transform Map(Transform body)
        {
            if (body == null)
                return null;
            var k = new CaravanCartoonBuilder.Kit();
            const float width = 2.3f, height = 1.35f;
            const int folds = 4;
            var panel = width / folds;
            for (var i = 0; i < folds; i++)
            {
                // Accordion folds: each panel tilts the other way.
                var x0 = -width / 2f + i * panel;
                var z0 = i % 2 == 0 ? 0f : 0.06f;
                var z1 = i % 2 == 0 ? 0.06f : 0f;
                k.Colour = CaravanCartoonBuilder.C.Body;
                var a = new Vector3(x0, -height / 2f, z0);
                var b = new Vector3(x0 + panel, -height / 2f, z1);
                var c = new Vector3(x0 + panel, height / 2f, z1);
                var d = new Vector3(x0, height / 2f, z0);
                k.Panel(a, b, c, Vector3.forward);
                k.Panel(a, c, d, Vector3.forward);
                k.Panel(a, c, b, Vector3.back);
                k.Panel(a, d, c, Vector3.back);
            }

            // Roads, a river, forests and a red cross: "you are here", more or less.
            void Line(Vector2 from, Vector2 to, float thickness, CaravanCartoonBuilder.C colour)
            {
                k.Colour = colour;
                var mid = (from + to) / 2f;
                var dir = to - from;
                k.Box(new Vector3(mid.x, mid.y, 0.075f), new Vector3(dir.magnitude, thickness, 0.005f), Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg));
            }

            Line(new Vector2(-1.05f, -0.5f), new Vector2(-0.2f, 0.1f), 0.05f, CaravanCartoonBuilder.C.Orange);
            Line(new Vector2(-0.2f, 0.1f), new Vector2(0.9f, 0.45f), 0.05f, CaravanCartoonBuilder.C.Orange);
            Line(new Vector2(-0.2f, 0.1f), new Vector2(0.1f, -0.6f), 0.035f, CaravanCartoonBuilder.C.Orange);
            Line(new Vector2(-1.1f, 0.4f), new Vector2(-0.4f, 0.55f), 0.03f, CaravanCartoonBuilder.C.Graphite);
            Line(new Vector2(0.3f, -0.2f), new Vector2(1.05f, -0.45f), 0.03f, CaravanCartoonBuilder.C.Graphite);
            Line(new Vector2(-0.9f, -0.1f), new Vector2(0.5f, -0.3f), 0.06f, CaravanCartoonBuilder.C.Reflection);
            k.Colour = CaravanCartoonBuilder.C.Steel;
            foreach (var p in new[] { new Vector2(0.55f, 0.15f), new Vector2(0.7f, 0.05f), new Vector2(-0.7f, 0.2f), new Vector2(0.85f, -0.05f) })
                k.Box(new Vector3(p.x, p.y, 0.074f), new Vector3(0.18f, 0.16f, 0.004f), Quaternion.Euler(0f, 0f, 20f));
            Line(new Vector2(0.48f, 0.38f), new Vector2(0.68f, 0.58f), 0.04f, CaravanCartoonBuilder.C.Tail);
            Line(new Vector2(0.48f, 0.58f), new Vector2(0.68f, 0.38f), 0.04f, CaravanCartoonBuilder.C.Tail);

            var mesh = k.Build("Intro_Mapa");
            SaveIntroMesh(mesh, false);
            var go = new GameObject("MapaGigante");
            go.transform.SetParent(body, false);
            // Over the windshield, facing out of the raked glass.
            var normal = new Vector3(1.19f, 0.34f, 0f).normalized;
            var up = new Vector3(-0.34f, 1.19f, 0f).normalized;
            go.transform.localPosition = new Vector3(2.79f, 1.74f, 0f) + normal * 0.08f;
            go.transform.localRotation = Quaternion.LookRotation(normal, up);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = CaravanCartoonBuilder.SharedMaterial();
            go.SetActive(false);
            return go.transform;
        }

        private static void SaveIntroMesh(Mesh mesh, bool first)
        {
            if (first)
            {
                if (AssetDatabase.LoadAssetAtPath<Mesh>(IntroMeshPath) != null)
                    AssetDatabase.DeleteAsset(IntroMeshPath);
                AssetDatabase.CreateAsset(mesh, IntroMeshPath);
            }
            else
            {
                AssetDatabase.AddObjectToAsset(mesh, IntroMeshPath);
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>Three gnomes in the grass south-east of the camp, facing it: they feel the crash and peek. Hidden until the intro.</summary>
        private static Transform[] IntroGnomes(Transform root)
        {
            var spots = new[] { new Vector3(4.7f, 0f, -5.3f), new Vector3(5.35f, 0f, -5.7f), new Vector3(5.95f, 0f, -5.15f) };
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Gnome.prefab");
            var source = prefab != null ? prefab.GetComponentInChildren<Animator>(true) : null;
            var gnomes = new List<Transform>();
            for (var i = 0; i < spots.Length; i++)
            {
                var toCamp = CamperIntroPath.Rest - spots[i];
                var yaw = Mathf.Atan2(toCamp.x, toCamp.z) * Mathf.Rad2Deg;
                var gnome = S.ModelConverted(root, "gnomo1", "Prefabs/Gnome", spots[i], 0.48f + i * 0.025f, yaw);
                if (gnome == null)
                    continue;
                gnome.name = "GnomoIntro" + (i + 1);
                if (source != null)
                {
                    if (!gnome.TryGetComponent<Animator>(out var animator))
                        animator = gnome.AddComponent<Animator>();
                    animator.runtimeAnimatorController = source.runtimeAnimatorController;
                    animator.avatar = source.avatar;
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }

                gnome.SetActive(false);
                gnomes.Add(gnome.transform);
            }

            return gnomes.ToArray();
        }
    }
}
