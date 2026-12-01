// C3.D: the rival animator's gags that add props or sounds (Docs/v2/trailer/ciclo-3-gags-rival.md): the sign bent by the slipstream (17),
// the map's shadow over the road (21), the squirrel landing on the old man's back (44), the magenta hat tip creeping through the grass
// in the camp's jump cuts (48) and pitched copies of a sound cue (rising POPs, the tent's low FUMP). Called from Shots() after every cut exists.
using System.Collections.Generic;
using System.IO;
using BetterTogether.Cinematics;
using BetterTogether.Cinematics.Intro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    public static partial class IntroSceneBuilder
    {
        private const string PitchFolder = "Assets/_Project/Audio/Intro";

        /// <summary>A copy of a sound cue's clip resampled <paramref name="semitones"/> up (or down), cached as a WAV in the project.
        /// Falls back to the original clip if its data cannot be read.</summary>
        private static AudioClip PitchedClip(string cue, int semitones)
        {
            var source = CueClip(cue);
            if (source == null || semitones == 0)
                return source;
            var path = $"{PitchFolder}/Intro_{cue}_{(semitones > 0 ? "p" : "m")}{Mathf.Abs(semitones)}.wav";
            var cached = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (cached != null)
                return cached;
            var channels = source.channels;
            var data = new float[source.samples * channels];
            if (!source.GetData(data, 0))
            {
                Debug.LogWarning($"{LogPrefix} Cannot read the samples of SFX_{cue}; the pitched copy is skipped.");
                return source;
            }

            var ratio = Mathf.Pow(2f, semitones / 12f);
            var frames = Mathf.Max(1, Mathf.FloorToInt(source.samples / ratio));
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream))
            {
                var bytes = frames * channels * 2;
                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + bytes);
                writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)channels);
                writer.Write(source.frequency);
                writer.Write(source.frequency * channels * 2);
                writer.Write((short)(channels * 2));
                writer.Write((short)16);
                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(bytes);
                for (var f = 0; f < frames; f++)
                {
                    var at = f * ratio;
                    var i0 = Mathf.Min((int)at, source.samples - 1);
                    var i1 = Mathf.Min(i0 + 1, source.samples - 1);
                    var k = at - i0;
                    for (var c = 0; c < channels; c++)
                    {
                        var v = Mathf.Lerp(data[i0 * channels + c], data[i1 * channels + c], k);
                        writer.Write((short)(Mathf.Clamp(v, -1f, 1f) * short.MaxValue));
                    }
                }
            }

            if (!AssetDatabase.IsValidFolder(PitchFolder))
                AssetDatabase.CreateFolder("Assets/_Project/Audio", "Intro");
            File.WriteAllBytes(path, stream.ToArray());
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path) ?? source;
        }

        /// <summary>Like <see cref="Sfx"/>, with the cue shifted by <paramref name="semitones"/>.</summary>
        private static void SfxPitched(Cut cut, string cue, float at, int semitones, float volume = 1f, float maxLength = 2.5f)
        {
            var clip = PitchedClip(cue, semitones);
            if (clip == null)
                return;
            var start = cut.At(at);
            var length = System.Math.Min(clip.length, maxLength);
            var track = _sfxTracks[0];
            foreach (var candidate in _sfxTracks)
                if (!_audioEnd.TryGetValue(candidate, out var end) || end <= start + 0.001)
                {
                    track = candidate;
                    break;
                }

            Place(track, clip, start, start + length, volume, false, 0.0, System.Math.Min(0.15, length * 0.3), clip.name);
        }

        /// <summary>The roadside sign "ZONA DE CONEJOS" found by its position in the valley.</summary>
        private static Transform FindRabbitSign()
        {
            var target = OnHills(new Vector3(-111f, 0f, 4.6f));
            Transform best = null;
            var bestDistance = 3f;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name != "Letrero")
                    continue;
                var d = Vector3.Distance(t.position, target);
                if (d < bestDistance)
                    (best, bestDistance) = (t, d);
            }

            return best;
        }

        /// <summary>Gag 5 (17): the slipstream bends the "ZONA DE CONEJOS" sign 35 degrees backwards (0.5-0.8, OutElastic).</summary>
        private static void GagSignBends(Cut s17)
        {
            // The valley's own sign stands 40 m behind the van, hidden by it in this frame: a twin, shown only in this cut, stands on
            // the right verge beside the van's path.
            var before = new HashSet<Transform>(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            Sign(Group("Set_C3D_Cartel"), new Vector3(-82f, 0f, 2.4f), "ZONA DE\nCONEJOS","#FFE45C", "#3B2A5C", new Vector2(2.2f, 1.4f), 1.5f, 80f);
            Transform sign = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!before.Contains(t) && t.name == "Letrero")
                    sign = t;
            if (sign == null)
                return;
            SignPictogram(sign);
            // C7.A: the valley's own sign (shots 9 and 13) loses its Spanish text too.
            var valleySign = FindRabbitSign();
            if (valleySign != null && valleySign != sign)
                SignPictogram(valleySign);
            Show(sign.gameObject, s17);

            var rest = sign.localEulerAngles;
            var bent = new Vector3(-35f, rest.y, rest.z);
            Turn(sign, s17, rest, rest, IntroEase.Linear, 0f, 0.5f);
            Turn(sign, s17, rest, bent, IntroEase.OutElastic, 0.5f, 0.8f);
            Turn(sign, s17, bent, bent, IntroEase.Linear, 0.8f, 1f);
        }

        /// <summary>C7.A: a flat triangle (apex at <paramref name="top"/>, base at <paramref name="bottom"/>) facing local -Z, saved with the intro meshes.</summary>
        private static Mesh TriangleMesh(string name, float halfBase, float top, float bottom)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(new[] { new Vector3(0f, top, 0f), new Vector3(halfBase, bottom, 0f), new Vector3(-halfBase, bottom, 0f) });
            mesh.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back });
            mesh.SetTriangles(new[] { 0, 1, 2 }, 0);
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            return mesh;
        }

        /// <summary>C7.A: replaces the Spanish text of a roadside sign by a pictogram with no words (a rabbit jumping inside a yellow
        /// warning triangle), on both faces of the board.</summary>
        private static void SignPictogram(Transform sign)
        {
            var board = sign.Find("Tabla");
            if (board == null)
                return;
            var text = sign.Find("Texto");
            if (text != null)
                Object.DestroyImmediate(text.gameObject);
            var edge = Mat("PictoBorde", "#3B2A5C");
            var amber = Mat("PictoAmbar", "#FFC21A");
            var h = Mathf.Min(board.localScale.y * 0.94f, board.localScale.x * 0.6f);
            var k = h / 1.29f;
            var halfBase = h * 0.56f;
            var top = h * 0.58f;
            var bottom = -h * 0.42f;
            var centroid = (top + 2f * bottom) / 3f;
            const float inner = 0.72f;
            var outerMesh = TriangleMesh("IntroPictoBorde", halfBase, top, bottom);
            var innerMesh = TriangleMesh("IntroPictoAmbar", halfBase * inner, centroid + (top - centroid) * inner, centroid + (bottom - centroid) * inner);
            foreach (var side in new[] { -1f, 1f })
            {
                var root = Pivot(sign, "Pictograma", board.localPosition + new Vector3(0f, 0f, side * 0.031f), new Vector3(0f, side < 0f ? 0f : 180f, 0f));
                foreach (var (mesh, material, z) in new[] { (outerMesh, edge, -0.002f), (innerMesh, amber, -0.006f) })
                {
                    var tri = new GameObject("Triangulo");
                    tri.transform.SetParent(root, false);
                    tri.transform.localPosition = new Vector3(0f, 0f, z);
                    tri.AddComponent<MeshFilter>().sharedMesh = mesh;
                    tri.AddComponent<MeshRenderer>().sharedMaterial = material;
                }

                // The rabbit, in profile, mid-leap towards the right: body, head, two ears back, hind leg stretched, front leg reaching.
                var pose = Pivot(root, "Conejo", new Vector3(0f, centroid - 0.05f * h, -0.012f));
                pose.localScale = Vector3.one * k;
                Prim(pose, "Cuerpo", PrimitiveType.Sphere, new Vector3(-0.03f, -0.1f, 0f), new Vector3(0.4f, 0.24f, 0.012f), edge, new Vector3(0f, 0f, 20f));
                Prim(pose, "Cabeza", PrimitiveType.Sphere, new Vector3(0.2f, 0.02f, 0f), new Vector3(0.2f, 0.18f, 0.012f), edge);
                Prim(pose, "OrejaA", PrimitiveType.Sphere, new Vector3(0.17f, 0.21f, 0f), new Vector3(0.06f, 0.24f, 0.012f), edge, new Vector3(0f, 0f, 20f));
                Prim(pose, "OrejaB", PrimitiveType.Sphere, new Vector3(0.26f, 0.19f, 0f), new Vector3(0.06f, 0.22f, 0.012f), edge, new Vector3(0f, 0f, 12f));
                Prim(pose, "PataTrasera", PrimitiveType.Sphere, new Vector3(-0.25f, -0.23f, 0f), new Vector3(0.3f, 0.1f, 0.012f), edge, new Vector3(0f, 0f, -25f));
                Prim(pose, "Pie", PrimitiveType.Sphere, new Vector3(-0.39f, -0.32f, 0f), new Vector3(0.14f, 0.07f, 0.012f), edge, new Vector3(0f, 0f, -25f));
                Prim(pose, "PataDelantera", PrimitiveType.Sphere, new Vector3(0.18f, -0.16f, 0f), new Vector3(0.2f, 0.07f, 0.012f), edge, new Vector3(0f, 0f, -40f));
                Prim(pose, "Cola", PrimitiveType.Sphere, new Vector3(-0.24f, -0.02f, 0f), new Vector3(0.1f, 0.1f, 0.012f), edge);
                Prim(pose, "Ojo", PrimitiveType.Sphere, new Vector3(0.25f, 0.04f, -0.01f), new Vector3(0.04f, 0.04f, 0.008f), amber);
            }
        }

        /// <summary>C7.A, shot 26a: nothing but sky. Soft clouds, the wiper as a reference against the glass, and a cartoon bird that
        /// flies across the windshield, stops, turns its head and stares inside, puzzled. Everything is shown only in this cut.</summary>
        private static void SkyForEmptyShot(Cut cut)
        {
            // The road and the map scrap of C5.A belong to the old version of this shot: they stay hidden.
            _windshieldScrap.SetActive(false);
            _fallingRoad.SetActive(false);

            var sky = Group("Set_C7A_Cielo");
            var cloud = Ink("NubeParabrisas", "#FFFFFF");
            var cloudLow = Ink("NubeParabrisasBase", "#E1D8F4");
            // Camera-relative cloud bank (the camera is fixed): soft heaps spread across and above the glass; the two big low ones hide the
            // valley that would show at the bottom corners.
            var heaps = new[] { new Vector3(48f, 9f, 20f), new Vector3(55f, 15f, -14f), new Vector3(60f, 5f, -34f), new Vector3(42f, 20f, 4f), new Vector3(70f, 11f, 40f),
                new Vector3(40f, -7f, 22f), new Vector3(44f, -9f, -18f) };
            for (var i = 0; i < heaps.Length; i++)
            {
                var heap = Pivot(sky, "Nube", _cabEyes + heaps[i]);
                var size = i >= 5 ? 11f : 7f + (i % 3) * 3f;
                Prim(heap, "Base", PrimitiveType.Sphere, new Vector3(0f, -0.1f, 0f) * size, new Vector3(2.2f, 0.6f, 1.2f) * size, cloudLow);
                Prim(heap, "Lobulo", PrimitiveType.Sphere, new Vector3(0f, 0.12f, 0f) * size, new Vector3(1.4f, 0.9f, 1f) * size, cloud);
                Prim(heap, "Lobulo", PrimitiveType.Sphere, new Vector3(-0.7f, 0.05f, 0f) * size, new Vector3(1f, 0.75f, 0.9f) * size, cloud);
                Prim(heap, "Lobulo", PrimitiveType.Sphere, new Vector3(0.72f, 0.02f, 0f) * size, new Vector3(1.1f, 0.7f, 0.9f) * size, cloud);
            }

            // The wiper, parked on the glass in front of him: a dark arm and a blade resting low on the pane.
            var dark = Mat("LimpiaOscuro", "#3D4252");
            var wiper = Pivot(sky, "Limpiaparabrisas", Cab + new Vector3(1.14f, 1.22f, -0.55f), new Vector3(0f, 0f, 12f));
            Prim(wiper, "Brazo", PrimitiveType.Cube, new Vector3(0f, 0f, 0.62f), new Vector3(0.035f, 0.035f, 1.2f), dark, new Vector3(0f, -14f, 0f));
            Prim(wiper, "Escobilla", PrimitiveType.Cube, new Vector3(0f, 0f, 1.1f), new Vector3(0.05f, 0.05f, 0.95f), dark, new Vector3(0f, -14f, 0f));
            Show(sky.gameObject, cut);

            // The bird: blue back, cream belly, orange beak, big eyes under a raised brow. Its root faces -Z (it flies to the right of the shot).
            var blue = Mat("PajaroAzul", "#3E8FD8");
            var belly = Mat("PajaroVientre", "#FFF1D6");
            var beak = Mat("PajaroPico", "#FF8A1E");
            var bird = Pivot(sky, "Pajaro", _cabEyes + new Vector3(3.3f, 0.7f, 3.4f), new Vector3(0f, 180f, 0f));
            bird.localScale = Vector3.one * 1.7f;
            Prim(bird, "Cuerpo", PrimitiveType.Sphere, new Vector3(0f, 0f, -0.05f), new Vector3(0.36f, 0.32f, 0.56f), blue);
            Prim(bird, "Vientre", PrimitiveType.Sphere, new Vector3(0f, -0.07f, 0.02f), new Vector3(0.28f, 0.22f, 0.44f), belly);
            Prim(bird, "Cola", PrimitiveType.Cube, new Vector3(0f, 0.02f, -0.36f), new Vector3(0.14f, 0.025f, 0.26f), blue, new Vector3(-12f, 0f, 0f));
            var head = Pivot(bird, "Cabeza", new Vector3(0f, 0.15f, 0.25f));
            Prim(head, "Craneo", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.34f, blue);
            Prim(head, "Pico", PrimitiveType.Sphere, new Vector3(0f, -0.03f, 0.2f), new Vector3(0.1f, 0.07f, 0.16f), beak);
            foreach (var x in new[] { -0.085f, 0.085f })
            {
                Prim(head, "Ojo", PrimitiveType.Sphere, new Vector3(x, 0.05f, 0.13f), new Vector3(0.14f, 0.17f, 0.07f), _white);
                Prim(head, "Pupila", PrimitiveType.Sphere, new Vector3(x * 0.8f, 0.045f, 0.17f), new Vector3(0.06f, 0.075f, 0.03f), _ink);
            }

            // Raised brow over the right eye (puzzled).
            Prim(head, "Ceja", PrimitiveType.Cube, new Vector3(0.085f, 0.145f, 0.14f), new Vector3(0.1f, 0.018f, 0.02f), _ink, new Vector3(0f, 0f, -18f));
            var wings = new Transform[2];
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? -1f : 1f;
                wings[i] = Pivot(bird, "Ala", new Vector3(side * 0.16f, 0.06f, -0.02f));
                Prim(wings[i], "Pluma", PrimitiveType.Sphere, new Vector3(side * 0.22f, 0f, 0f), new Vector3(0.42f, 0.04f, 0.22f), belly);
            }

            // Flight: in from the left (0-0.4), hovers (0.4-0.72) with its head swivelling to the camera, and off to the right.
            var start = _cabEyes + new Vector3(3.3f, 0.7f, 3.4f);
            var middle = _cabEyes + new Vector3(3.3f, 0.6f, 0f);
            var end = _cabEyes + new Vector3(3.3f, 1f, -3.6f);
            var faceRight = new Vector3(0f, 180f, 0f);
            Move(bird, cut, start, middle, faceRight, faceRight, IntroEase.Out, 0f, 0.4f);
            Move(bird, cut, middle, middle + new Vector3(0f, 0.08f, 0f), faceRight, faceRight, IntroEase.InOut, 0.4f, 0.72f);
            Move(bird, cut, middle + new Vector3(0f, 0.08f, 0f), end, faceRight, faceRight, IntroEase.In, 0.72f, 1f);
            Turn(head, cut, NoTurn, NoTurn, IntroEase.Linear, 0f, 0.3f);
            Turn(head, cut, NoTurn, new Vector3(0f, 90f, 0f), IntroEase.OutBack, 0.3f, 0.45f);
            Turn(head, cut, new Vector3(0f, 90f, 0f), new Vector3(0f, 90f, 12f), IntroEase.InOut, 0.45f, 0.72f);
            Turn(head, cut, new Vector3(0f, 90f, 12f), NoTurn, IntroEase.InOut, 0.72f, 0.85f);
            Turn(head, cut, NoTurn, NoTurn, IntroEase.Linear, 0.85f, 1f);
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? 1f : -1f;
                Wave(wings[i], cut, new Vector3(0f, 0f, side * 22f), new Vector3(0f, 0f, side * -24f), 10, 0f, 1f);
            }
        }

        /// <summary>C7.A, shot 11: the glasses read as glasses (thick frame, glints on the glass) against a pale lavender backdrop instead of
        /// the black cab interior. The glints and the backdrop exist only in this cut.</summary>
        private static void GlassesShine(Cut cut)
        {
            var lenses = _puppet.Head.Find("Lentes");
            if (lenses != null)
            {
                var glare = Translucent("ReflejoLente", "#FFFFFF", 0.8f);
                foreach (var x in new[] { -0.095f, 0.095f })
                {
                    var bar = Prim(lenses, "ReflejoCristal", PrimitiveType.Quad, new Vector3(x + 0.03f, 0.035f, 0.118f), new Vector3(0.016f, 0.085f, 1f), glare, new Vector3(0f, 180f, 35f));
                    var dot = Prim(lenses, "ReflejoPunto", PrimitiveType.Quad, new Vector3(x + 0.045f, -0.03f, 0.118f), new Vector3(0.018f, 0.018f, 1f), glare, new Vector3(0f, 180f, 0f));
                    Show(bar.gameObject, cut);
                    Show(dot.gameObject, cut);
                }
            }

            var wall = Prim(Group("Set_C7A_FondoGafas"), "Fondo", PrimitiveType.Quad, _cabEyes + new Vector3(-0.6f, 0f, 0f), new Vector3(3f, 2f, 1f), Ink("FondoGafas", "#C9C3E6"), new Vector3(0f, -90f, 0f));
            Show(wall.gameObject, cut);
        }

        /// <summary>Reading fix (21): the shadow of the tumbling map crosses the road behind the rabbit in 0.3-0.7.</summary>
        private static void GagMapShadow(Cut s21)
        {
            var parent = Group("Set_C3D_Sombra");
            var shade = Translucent("SombraMapa", "#3B2A5C", 0.4f);
            var shadow = Prim(parent, "SombraMapa", PrimitiveType.Cube, R(-67f, 0.03f, 2.6f), new Vector3(1.4f, 0.01f, 0.95f), shade);
            shadow.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Show(shadow.gameObject, s21, 0.3f, 0.7f);
            Move(shadow, s21, R(-67f, 0.03f, 2.6f), R(-67f, 0.03f, -2.6f), new Vector3(0f, 10f, 0f), new Vector3(0f, 370f, 0f), IntroEase.Linear, 0.3f, 0.7f);
        }

        /// <summary>Gag 3 (44): the squirrel lands on the old man's back (shadow grows 0.45-0.6, falls and lands at 0.62 with a "pip",
        /// bounces and sits 0.7-0.78, looks at us at 0.8). Placed on the back of the lying puppet's torso, measured.</summary>
        private static void GagSquirrelLands(Cut s44, Cut s23, Cut s28, Vector3 floor, Vector3 faceDown)
        {
            var t = _puppet.transform;
            var (position, rotation) = (t.position, t.rotation);
            t.SetPositionAndRotation(floor, Quaternion.Euler(faceDown));
            _puppet.Evaluate(PuppetPose.Lying, 1f);
            var torso = t.Find("Torso");
            var bounds = S.MeasureBounds(torso != null ? torso.gameObject : t.gameObject);
            t.SetPositionAndRotation(position, rotation);
            var back = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            // C8: she lands on the lower back, towards the feet (measured from the torso bounds to the feet pivot), so she does not cover his face.
            var feetward = new Vector3(floor.x - bounds.center.x, 0f, floor.z - bounds.center.z).normalized;
            back += feetward * (Mathf.Max(bounds.extents.x, bounds.extents.z) * 0.8f);
            Debug.Log($"{LogPrefix} C3.D squirrel: the old man's back lies at {back} (torso bounds {bounds.size}).");

            var scale = 1.1f;
            var camera = s44.Camera.transform.position;
            var toCamera = Facing(back, camera);
            var away = toCamera + new Vector3(0f, 150f, 0f);
            var high = back + new Vector3(0f, 7f, 0f);
            // She only exists in her own shots (23, 28) and here.
            Show(_squirrel.gameObject, s23);
            Show(_squirrel.gameObject, s28);
            Show(_squirrel.gameObject, s44, 0.45f, 1f);

            var parent = Group("Set_C3D_Ardilla");
            var shade = Translucent("SombraArdilla", "#2A1B40", 0.45f);
            var disc = Prim(parent, "SombraArdilla", PrimitiveType.Cylinder, back + new Vector3(0f, 0.02f, 0f), new Vector3(0.1f, 0.004f, 0.1f), shade);
            disc.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Show(disc.gameObject, s44, 0.45f, 0.66f);
            Squash(disc, s44, new Vector3(0.1f, 0.004f, 0.1f), new Vector3(0.7f, 0.004f, 0.7f), IntroEase.In, 0.45f, 0.62f);
            Squash(disc, s44, new Vector3(0.7f, 0.004f, 0.7f), new Vector3(0.7f, 0.004f, 0.7f), IntroEase.Linear, 0.62f, 0.66f);

            // Position and facing: the fall (In), a beat on impact, the hop, the landing, the Snap turn to the lens, the hold.
            var hop = back + new Vector3(0f, 0.16f, 0f);
            Move(_squirrel, s44, high, back, away, away, IntroEase.In, 0.45f, 0.62f);
            Hold(_squirrel, s44, back, away, 0.62f, 0.66f);
            Move(_squirrel, s44, back, hop, away, away, IntroEase.Out, 0.66f, 0.72f);
            Move(_squirrel, s44, hop, back, away, away, IntroEase.In, 0.72f, 0.78f);
            Move(_squirrel, s44, back, back, away, Unwrap(away, toCamera), IntroEase.Snap, 0.78f, 0.8f);
            Hold(_squirrel, s44, back, toCamera, 0.8f, 1f);
            var s = Vector3.one * scale;
            Squash(_squirrel, s44, Vector3.Scale(s, new Vector3(0.9f, 1.25f, 0.9f)), Vector3.Scale(s, new Vector3(0.9f, 1.25f, 0.9f)), IntroEase.Linear, 0.45f, 0.62f);
            Squash(_squirrel, s44, Vector3.Scale(s, new Vector3(1.3f, 0.7f, 1.3f)), Vector3.Scale(s, new Vector3(1.3f, 0.7f, 1.3f)), IntroEase.Linear, 0.62f, 0.66f);
            Squash(_squirrel, s44, Vector3.Scale(s, new Vector3(1.3f, 0.7f, 1.3f)), Vector3.Scale(s, new Vector3(0.92f, 1.12f, 0.92f)), IntroEase.Out, 0.66f, 0.72f);
            Squash(_squirrel, s44, Vector3.Scale(s, new Vector3(0.92f, 1.12f, 0.92f)), Vector3.Scale(s, new Vector3(1.12f, 0.86f, 1.12f)), IntroEase.In, 0.72f, 0.78f);
            Squash(_squirrel, s44, Vector3.Scale(s, new Vector3(1.12f, 0.86f, 1.12f)), s, IntroEase.OutBack, 0.78f, 0.9f);
            Squash(_squirrel, s44, s, s, IntroEase.Linear, 0.9f, 1f);
            var padding = OnScreen(s44, back + Vector3.up * 0.75f);
            Word(s44, "pip", Plain, new Vector2(Mathf.Clamp(padding.x + 0.08f, 0.15f, 0.85f), Mathf.Clamp(padding.y + 0.06f, 0.2f, 0.88f)), 0.62f, 0.9f, 0.6f, 8f);
        }

        /// <summary>Gag 4 (48): a magenta hat tip pokes out of the grass nearer the door in every jump cut (1.5, 1.1, 0.8, 0.5 m);
        /// in the tent's cut the blast bends it 40 degrees (OutElastic) and throws it out of the frame.</summary>
        private static void GagHatTips(Cut[] unpack, Vector3 door)
        {
            if (unpack == null || unpack.Length < 5 || unpack[4] == null || _campProps.Count < 5)
                return;
            var parent = Group("Set_C3D_Gorro");
            var magenta = Mat("GorroPunta", "#E0369F");
            var tuft = Mat("PastoPunta", "#5E8A3A");
            var line = new Vector3(-0.85f, 0f, -0.5f).normalized;
            var distances = new[] { 1.5f, 1.1f, 0.8f, 0.5f };
            Transform last = null;
            Vector3 lastAt = default;
            for (var i = 0; i < 4; i++)
            {
                if (unpack[i] == null)
                    continue;
                var at = new Vector3(door.x, door.y, door.z) + line * distances[i];
                var hat = Pivot(parent, "PuntaGorro" + (i + 1), at);
                ConeAt(hat, "Punta", new Vector3(0f, 0f, 0f), 0.2f, 0.85f, magenta); // C6.A: twice as big so it reads from the wide jump-cut frame
                ConeAt(hat, "Banda", new Vector3(0f, 0f, 0f), 0.21f, 0.14f, Mat("GorroBanda", "#FFE45C")); // yellow brim band: a clear hat silhouette
                foreach (var (dx, dz, h) in new[] { (-0.07f, 0.02f, 0.14f), (0.06f, -0.03f, 0.12f), (0.01f, 0.07f, 0.1f), (-0.02f, -0.07f, 0.13f) })
                    ConeAt(hat, "Hierba", new Vector3(dx * 2.6f, 0f, dz * 2.6f), 0.06f, h * 2.6f, tuft);
                Show(hat.gameObject, unpack[i]);
                // A sway, as if somebody were creeping underneath.
                Turn(hat, unpack[i], new Vector3(0f, 0f, -5f), new Vector3(0f, 0f, 5f), IntroEase.InOut, 0f, 1f);
                (last, lastAt) = (hat, at);
            }

            if (last == null)
                return;
            // The tent opens (0.35-0.5): its blast bends the tip away from it and carries it out of the frame.
            var tent = _campProps[4].position;
            var away = new Vector3(lastAt.x - tent.x, 0f, lastAt.z - tent.z).normalized;
            var cut = unpack[4];
            Show(last.gameObject, cut, 0f, 0.95f);
            var axis = Vector3.Cross(Vector3.up, away);
            var bent = Quaternion.AngleAxis(40f, axis).eulerAngles;
            Turn(last, cut, new Vector3(0f, 0f, 5f), new Vector3(0f, 0f, 5f), IntroEase.Linear, 0f, 0.35f);
            Turn(last, cut, new Vector3(0f, 0f, 5f), bent, IntroEase.OutElastic, 0.35f, 0.65f);
            Turn(last, cut, bent, bent, IntroEase.Linear, 0.65f, 1f);
            Slide(last, cut, lastAt, lastAt, IntroEase.Linear, 0f, 0.4f);
            Slide(last, cut, lastAt, lastAt + away * 9f + Vector3.up * 1.5f, IntroEase.In, 0.4f, 0.95f);
        }

        // ---------- C4.A: acts 1-2 readability ----------

        private static Transform _mapStrip, _mapStripTip;
        private static GameObject _windshieldScrap, _fallingRoad;
        private static Transform _scrapCorner;

        /// <summary>Props of the C4.A card that belong to the actors: the violet belly (20), the rear sticker (20b), the wavy map
        /// ribbon (20b) and the round pupils and thick frames of the old man's glasses (11).</summary>
        private static void BuildC4aProps(Transform cast)
        {
            // Violet underbody plate: the van's belly is never black (direccion-de-arte section 9), and the springs stand out against it.
            var shell = S.MeasureBounds(_caravan.Find("Carroceria").gameObject);
            var lo = _caravan.InverseTransformPoint(shell.min);
            var hi = _caravan.InverseTransformPoint(shell.max);
            Debug.Log($"{LogPrefix} C4.A shell bounds local {lo} .. {hi}; wheel DD {_caravan.Find("Rueda_DD").localPosition}, TD {_caravan.Find("Rueda_TD").localPosition}");
            var front = _caravan.Find("Rueda_DD").localPosition;
            var back = _caravan.Find("Rueda_TD").localPosition;
            Prim(_caravan, "PanzaVioleta", PrimitiveType.Cube, new Vector3((front.x + back.x) * 0.5f, 0.73f, 0f),
                new Vector3(Mathf.Abs(front.x - back.x) + 1.4f, 0.05f, Mathf.Abs(front.z) * 1.5f), Mat("Panza", "#5A4A80"));

            // The same "no raccoons" sticker, big, on the back of the van (20b shows it from behind).
            var side = _caravan.Find("PegatinaMapache");
            if (side != null)
            {
                var rear = Object.Instantiate(side.gameObject, _caravan).transform;
                rear.name = "PegatinaTrasera";
                rear.localPosition = new Vector3(lo.x - 0.02f, 1.45f, 0.55f);
                rear.localRotation = Quaternion.Euler(0f, 90f, 0f);
                rear.localScale = Vector3.one * 1.7f;
            }

            // C5.A: the map as a thin paper streamer (it unrolls out of the window in 20b): many overlapping slivers on a sine wave,
            // paper colour with fold creases, the map's red route, blue river and crosses, and a loose end that flutters.
            _mapStrip = Pivot(cast, "MapaCinta", Vector3.zero);
            _mapStripTip = null;
            // C9.A: the animatic draws it as ONE big thin wavy sheet of paper (not a stack of boards): a single double-sided mesh, paper
            // colour, with the route and the river inked on it, and a loose end (its own mesh on its own pivot) that flutters.
            var paperLight = Ink("PapelClaro", "#F4E8BE");
            var inkRed = Ink("TintaRoja", "#D6334A");
            var inkBlue = Ink("TintaAzul", "#4A8FD0");
            const float tipU = 0.78f;
            _mapStripTip = Pivot(_mapStrip, "PuntaCinta", SheetPoint(tipU, 0f));
            foreach (var (parent, u0, u1) in new[] { (_mapStrip, 0f, tipU), (_mapStripTip, tipU, 1f) })
            {
                var origin = parent == _mapStrip ? Vector3.zero : SheetPoint(tipU, 0f);
                foreach (var (label, x0, x1, lift, material) in new[] { ("Hoja", -0.42f, 0.42f, 0f, paperLight), ("Ruta", 0.12f, 0.16f, 0.004f, inkRed), ("Rio", -0.2f, -0.13f, 0.004f, inkBlue) })
                {
                    var piece = new GameObject(label);
                    piece.transform.SetParent(parent, false);
                    piece.AddComponent<MeshFilter>().sharedMesh = SheetMesh($"IntroHojaMapa_{label}_{(u0 == 0f ? "A" : "B")}", u0, u1, x0, x1, lift, origin);
                    var renderer = piece.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            BuildC5aProps(cast);

            OldManPupils();
        }

        // ---------- C9.A: clean backgrounds (the animatic's "one subject, one layer of set behind it") ----------

        private static readonly List<(Cut cut, float limit)> _clears = new();

        // Decor of Set_Carretera that clutters a close-up: trees, big plants, animals, poles and wires, fences, houses.
        private static readonly HashSet<string> ClearBosque = new() { "Polylepis", "Eucalipto", "Aliso", "Cipres" };
        private static readonly HashSet<string> ClearCampo = new()
        {
            "Eucalipto", "Cipres", "Casa", "Tendedero", "Espantapajaros", "Vaca", "Caballo", "Aliso", "Letrero", "Camion", "Llama", "Condor",
            "Poste", "PosteCerca", "Alambre", "Cruceta", "Aislador", "Cable", "Chuquiragua",
        };
        private static readonly HashSet<string> ClearPraderas = new() { "Penco", "Arbusto", "SM_Flowers_Purple", "Sigse" }; // C10.A: Sigse = the purple rosettes behind the rabbit (7, 12, 14)

        /// <summary>C9.A: in this cut the set objects (trees, agaves, llamas, poles...) that fall in the frame and within
        /// <paramref name="limit"/> metres of the lens are switched off, so the background is sky, mountains, meadow and a far forest.
        /// Nothing is deleted from the scene: the objects keep an activation track that is off only during the listed cuts.</summary>
        private static void ClearBehind(Cut cut, float limit = 110f) => _clears.Add((cut, limit));

        private static readonly List<Cut> _farClears = new();

        /// <summary>C10.A: in this cut the magic-forest and clearing decor on the horizon is switched off too, whatever its distance.</summary>
        private static void ClearFar(Cut cut) => _farClears.Add(cut);

        private static void ApplyClears()
        {
            var road = _root.Find("Set_Carretera");
            if (road == null || _clears.Count == 0)
            {
                _clears.Clear();
                return;
            }

            var candidates = new List<(GameObject go, Bounds bounds)>();
            void Collect(string group, HashSet<string> names)
            {
                var parent = road.Find(group);
                if (parent == null)
                    return;
                foreach (Transform child in parent)
                    if ((names == null || names.Contains(child.name)) && child != _watchLlama) // C10.A: the llama that watches the van in 3 stays
                    {
                        var measured = S.MeasureBounds(child.gameObject);
                        if (child.name == "Mariposa")
                            measured.Expand(4f); // C11: butterflies drift around their spot, so a pink one hung at the edge of the frame in 3
                        candidates.Add((child.gameObject, measured));
                    }
            }

            Collect("BosqueNormal", ClearBosque);
            Collect("Campo", ClearCampo);
            Collect("Praderas", ClearPraderas);
            Collect("Fauna", null);

            var farSets = new List<(GameObject go, Bounds bounds)>();
            foreach (var farName in new[] { "Set_BosqueMagico", "Set_Claro" })
            {
                var farRoot = _root.Find(farName);
                if (farRoot != null)
                    foreach (Transform child in farRoot)
                        farSets.Add((child.gameObject, S.MeasureBounds(child.gameObject)));
            }

            var meter = new GameObject("MedidorFondo").AddComponent<Camera>();
            meter.aspect = 16f / 9f;
            var hidden = new Dictionary<GameObject, List<Cut>>();
            foreach (var (cut, limit) in _clears)
            {
                meter.fieldOfView = Mathf.Min(120f, cut.Camera.Lens.FieldOfView + 10f); // moving cameras: a margin
                // C10.A: a moving camera is measured at its start and at its end.
                for (var pose = 0; pose < (cut.EndPose.HasValue ? 2 : 1); pose++)
                {
                    if (pose == 0)
                        meter.transform.SetPositionAndRotation(cut.Camera.transform.position, cut.Camera.transform.rotation);
                    else
                        meter.transform.SetPositionAndRotation(cut.EndPose.Value.position, Quaternion.LookRotation(cut.EndPose.Value.look - cut.EndPose.Value.position, Vector3.up));
                    var planes = GeometryUtility.CalculateFrustumPlanes(meter);
                    foreach (var (go, bounds) in candidates)
                    {
                        if (go == null || !(GeometryUtility.TestPlanesAABB(planes, bounds) || (go.name == "Mariposa" && Vector3.Distance(meter.transform.position, bounds.center) < 15f)) || Vector3.Distance(meter.transform.position, bounds.center) > limit) // C11: a butterfly within 15 m is hidden whatever the frustum says
                            continue;
                        if (!hidden.TryGetValue(go, out var cuts))
                            hidden[go] = cuts = new List<Cut>();
                        if (!cuts.Contains(cut))
                            cuts.Add(cut);
                    }
                }
            }

            foreach (var cut in _farClears)
            {
                meter.transform.SetPositionAndRotation(cut.Camera.transform.position, cut.Camera.transform.rotation);
                meter.fieldOfView = Mathf.Min(120f, cut.Camera.Lens.FieldOfView + 10f);
                meter.farClipPlane = 4500f;
                var planes = GeometryUtility.CalculateFrustumPlanes(meter);
                foreach (var (go, bounds) in farSets)
                {
                    if (go == null || !GeometryUtility.TestPlanesAABB(planes, bounds))
                        continue;
                    if (!hidden.TryGetValue(go, out var cuts))
                        hidden[go] = cuts = new List<Cut>();
                    cuts.Add(cut);
                }
            }

            _farClears.Clear();
            Object.DestroyImmediate(meter.gameObject);
            foreach (var (go, cuts) in hidden)
            {
                // Active in every stretch of the timeline except the cuts that hide it (the track is "on while a clip plays").
                cuts.Sort((a, b) => a.Start.CompareTo(b.Start));
                var track = (UnityEngine.Timeline.ActivationTrack)Track<UnityEngine.Timeline.ActivationTrack>(go, "active", go, _castGroup, false);
                var from = 0.0;
                void Gap(double to)
                {
                    if (to - from < 1.0 / 120.0)
                        return;
                    var clip = track.CreateDefaultClip();
                    clip.start = from;
                    clip.duration = to - from;
                    clip.displayName = "visible";
                }

                foreach (var cut in cuts)
                {
                    Gap(cut.Start);
                    from = System.Math.Max(from, cut.End);
                }

                Gap(_time);
            }

            Debug.Log($"{LogPrefix} C9.A background clear: {hidden.Count} set objects hidden in {_clears.Count} cuts");
            _clears.Clear();
        }

        private const float SheetLength = 2.6f, SheetWaves = 2.2f;

        /// <summary>C9.A: a point of the wavy map sheet at <paramref name="u"/> (0..1 along it) and <paramref name="x"/> across it.
        /// The waves grow towards the loose end and the sheet curls a little sideways, like paper in the wind.</summary>
        private static Vector3 SheetPoint(float u, float x)
        {
            var phase = u * Mathf.PI * 2f * SheetWaves;
            var amplitude = 0.3f + Mathf.Max(0f, u - 0.78f) * 1.6f;
            var y = Mathf.Sin(phase) * amplitude + x * x * 2.4f * Mathf.Cos(phase * 0.7f) + x * Mathf.Sin(phase * 0.5f) * 0.6f;
            return new Vector3(x, y, (u - 0.5f) * SheetLength);
        }

        /// <summary>C9.A: a double-sided strip of the map sheet between <paramref name="u0"/>..<paramref name="u1"/> along it and
        /// <paramref name="x0"/>..<paramref name="x1"/> across, relative to <paramref name="origin"/>; saved with the intro meshes.</summary>
        private static Mesh SheetMesh(string name, float u0, float u1, float x0, float x1, float lift, Vector3 origin)
        {
            const int along = 28, across = 4;
            var vertices = new Vector3[(along + 1) * (across + 1)];
            for (var i = 0; i <= along; i++)
                for (var j = 0; j <= across; j++)
                    vertices[i * (across + 1) + j] = SheetPoint(Mathf.Lerp(u0, u1, i / (float)along), Mathf.Lerp(x0, x1, j / (float)across)) + Vector3.up * lift - origin;
            var triangles = new System.Collections.Generic.List<int>();
            for (var i = 0; i < along; i++)
                for (var j = 0; j < across; j++)
                {
                    var a = i * (across + 1) + j;
                    var b = a + 1;
                    var c = a + across + 1;
                    var d = c + 1;
                    triangles.AddRange(new[] { a, c, b, b, c, d, a, b, c, b, d, c });
                }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            return mesh;
        }

        /// <summary>Flat (unlit) paper and ink: it stays bright seen from below or against the light, like a printed page.</summary>
        private static Material Ink(string name, string hex)
        {
            var path = $"{Folder}/IntroPapel_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", S.Hex(hex));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>C5.A props of the cab set for shot 26a: the torn scrap of map still stuck to the glass (with a flapping corner) and, far
        /// below, a chunk of valley with the road curving away. Both are shown only in that cut.</summary>
        private static void BuildC5aProps(Transform cast)
        {
            var inkPaper = Ink("PapelClaro", "#F4E8BE");
            var inkRed = Ink("TintaRoja", "#D6334A");
            var inkBlue = Ink("TintaAzul", "#4A8FD0");
            var inkGrey = Ink("TintaGris", "#8C8AA0");
            var inkBrown = Ink("PliegueCinta", "#BFA06A");
            var scrap = Pivot(cast, "MapaPegadoCristal", Cab + new Vector3(1.07f, 1.5f, 0.55f), new Vector3(0f, 0f, 12f));
            Prim(scrap, "Papel", PrimitiveType.Cube, Vector3.zero, new Vector3(0.012f, 0.7f, 0.95f), inkPaper);
            Prim(scrap, "Pliegue", PrimitiveType.Cube, new Vector3(-0.008f, 0f, 0.1f), new Vector3(0.004f, 0.7f, 0.01f), inkBrown);
            Prim(scrap, "PliegueH", PrimitiveType.Cube, new Vector3(-0.008f, 0.05f, 0f), new Vector3(0.004f, 0.01f, 0.95f), inkBrown);
            Prim(scrap, "Lago", PrimitiveType.Cube, new Vector3(-0.008f, 0.17f, -0.22f), new Vector3(0.004f, 0.2f, 0.3f), inkBlue);
            Prim(scrap, "Ruta", PrimitiveType.Cube, new Vector3(-0.009f, -0.05f, 0.12f), new Vector3(0.004f, 0.025f, 0.8f), inkRed, new Vector3(-22f, 0f, 0f));
            foreach (var angle in new[] { 45f, -45f })
                Prim(scrap, "Cruz", PrimitiveType.Cube, new Vector3(-0.01f, -0.2f, -0.3f), new Vector3(0.004f, 0.035f, 0.2f), inkRed, new Vector3(angle, 0f, 0f));
            for (var i = 0; i < 3; i++)
                Prim(scrap, "Carretera", PrimitiveType.Cube, new Vector3(-0.009f, 0.1f - i * 0.17f, 0.3f - i * 0.2f), new Vector3(0.004f, 0.02f, 0.45f), inkGrey, new Vector3(-30f + i * 35f, 0f, 0f));
            // The torn corner: a folded diamond that flaps in the wind.
            _scrapCorner = Pivot(scrap, "EsquinaRota", new Vector3(-0.01f, -0.35f, 0.475f));
            Prim(_scrapCorner, "Pico", PrimitiveType.Cube, new Vector3(0f, 0.09f, -0.09f), new Vector3(0.008f, 0.2f, 0.2f), inkPaper, new Vector3(45f, 0f, 0f));
            _windshieldScrap = scrap.gameObject;

            // The road falling away beneath the windshield: a floating chunk of páramo (like the forest one) with an S-bend of asphalt.
            var root = Pivot(cast, "CarreteraQueSeAleja", Cab + new Vector3(16f, -2.4f, 0f));
            Prim(root, "Suelo", PrimitiveType.Cube, new Vector3(0f, -0.25f, 0f), new Vector3(80f, 0.5f, 60f), Mat("ValleSuelo", "#A9AE55"));
            var asphalt = Mat("ValleAsfalto", "#6E6590");
            var stripe = Mat("ValleRaya", "#F6EDC0");
            const int segments = 16;
            Vector3 Curve(float u) => new Vector3(-4f + 50f * u, 0.04f, -5f + 16f * u + 3f * Mathf.Sin(u * 5f));
            for (var i = 0; i < segments; i++)
            {
                var a = Curve(i / (float)segments);
                var b = Curve((i + 1) / (float)segments);
                var mid = (a + b) * 0.5f;
                var yaw = -Mathf.Atan2(b.z - a.z, b.x - a.x) * Mathf.Rad2Deg;
                var segment = Vector3.Distance(a, b) * 1.12f;
                Prim(root, "Asfalto", PrimitiveType.Cube, mid, new Vector3(segment, 0.08f, 4.5f), asphalt, new Vector3(0f, yaw, 0f));
                if (i % 2 == 0)
                    Prim(root, "Raya", PrimitiveType.Cube, mid + Vector3.up * 0.05f, new Vector3(segment * 0.5f, 0.05f, 0.35f), stripe, new Vector3(0f, yaw, 0f));
            }

            _fallingRoad = root.gameObject;
        }

        /// <summary>Round pupils with a catchlight and a thick dark frame in front of each lens, so the old man's eyes (shot 11) are not
        /// faceted discs.</summary>
        private static void OldManPupils()
        {
            var lenses = _puppet.Head.Find("Lentes");
            if (lenses == null)
                return;
            var frame = Torus("Intro_MonturaGruesa", 0.088f, 0.02f, 26, 10);
            foreach (var x in new[] { -0.095f, 0.095f })
            {
                Prim(lenses, "PupilaRedonda", PrimitiveType.Sphere, new Vector3(x * 0.9f, -0.006f, 0.1f), new Vector3(0.066f, 0.074f, 0.014f), _ink);
                Prim(lenses, "BrilloPupila", PrimitiveType.Sphere, new Vector3(x * 0.9f + 0.015f, 0.016f, 0.108f), new Vector3(0.024f, 0.024f, 0.006f), _white);
                var rim = new GameObject("MonturaGruesa");
                rim.transform.SetParent(lenses, false);
                rim.transform.localPosition = new Vector3(x, 0f, 0.1f);
                rim.AddComponent<MeshFilter>().sharedMesh = frame;
                rim.AddComponent<MeshRenderer>().sharedMaterial = _black;
            }
        }

        /// <summary>A smooth torus in the XY plane (hole along Z), saved with the intro meshes.</summary>
        private static Mesh Torus(string name, float radius, float tube, int around, int sides)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (var i = 0; i <= around; i++)
            {
                var a = i * Mathf.PI * 2f / around;
                var centre = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
                for (var j = 0; j <= sides; j++)
                {
                    var b = j * Mathf.PI * 2f / sides;
                    var normal = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(a) * Mathf.Cos(b), Mathf.Sin(b));
                    vertices.Add(centre + normal * tube);
                    normals.Add(normal);
                }
            }

            var row = sides + 1;
            for (var i = 0; i < around; i++)
            for (var j = 0; j < sides; j++)
            {
                var v = i * row + j;
                triangles.AddRange(new[] { v, v + row, v + 1, v + 1, v + row, v + row + 1 });
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            return mesh;
        }

        /// <summary>Position of the flying van of shot 27 at a fraction of the cut (the two eased legs of its arc).</summary>
        private static Vector3 FlightAt(float f)
        {
            var up = R(12f, 3.5f);
            var apex = R(76f, 62.75f);
            var down = R(140f, 12f);
            return f <= 0.55f
                ? Vector3.Lerp(up, apex, IntroEasing.Evaluate(IntroEase.Out, f / 0.55f))
                : Vector3.Lerp(apex, down, IntroEasing.Evaluate(IntroEase.In, (f - 0.55f) / 0.45f));
        }

        /// <summary>C4.A, shot 27: a trail of puffs along the arc (each pops in when the van passes) and a long pink streak that
        /// smears the dice.</summary>
        private static void FlightTrail(Cut s27)
        {
            var parent = Group("Set_C4A_Estela");
            var white = Mat("EstelaBlanca", "#FFF7EC");
            var warm = Mat("EstelaNaranja", "#FFC27A");
            const int puffs = 22;
            for (var i = 0; i < puffs; i++)
            {
                var f = 0.03f + 0.62f * i / (puffs - 1f);
                var p = FlightAt(f) + new Vector3(-3.4f, -0.4f, 0.8f);
                var size = Mathf.Lerp(4.6f, 2f, (float)i / puffs) * (i % 2 == 0 ? 1f : 0.7f);
                var puff = Pivot(parent, "Humo", p);
                var lobe = i % 3 == 0 ? warm : white;
                Prim(puff, "Lobulo", PrimitiveType.Sphere, Vector3.zero, Vector3.one * size, lobe);
                Prim(puff, "Lobulo", PrimitiveType.Sphere, new Vector3(-0.45f, 0.2f, 0.1f) * size, Vector3.one * size * 0.7f, lobe);
                Prim(puff, "Lobulo", PrimitiveType.Sphere, new Vector3(0.4f, -0.15f, -0.1f) * size, Vector3.one * size * 0.6f, lobe);
                Show(puff.gameObject, s27, f, 1f);
                Squash(puff, s27, Vector3.zero, Vector3.one, IntroEase.OutBack, f, Mathf.Min(1f, f + 0.06f));
            }

        }

        /// <summary>The fluffy dice leave the window and trail behind the flying van (sampled along its own arc, so the follow camera
        /// keeps them in frame), with a long pink smear streak right behind them.</summary>
        private static void FlightDice(Cut s27)
        {
            Vector3 Offset(float f) => Vector3.Lerp(new Vector3(2.2f, 1.9f, -1.6f), new Vector3(-7f, 3.2f, -2.4f), Mathf.SmoothStep(0f, 1f, f / 0.45f));
            var pink = Translucent("SmearDados", "#FF6FA8", 0.75f);
            var streak = Prim(Group("Set_C4A_Estela"), "SmearDados", PrimitiveType.Sphere, Vector3.zero, new Vector3(5f, 0.7f, 0.7f), pink);
            streak.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Show(streak.gameObject, s27, 0.04f, 1f);
            const int steps = 12;
            for (var i = 0; i < steps; i++)
            {
                float f0 = i / (float)steps, f1 = (i + 1f) / steps;
                Move(_flyingDice, s27, FlightAt(f0) + Offset(f0), FlightAt(f1) + Offset(f1), new Vector3(540f, 720f, 180f) * f0, new Vector3(540f, 720f, 180f) * f1, IntroEase.Linear, f0, f1);
                var behind = new Vector3(-2.3f, 0.1f, 0f);
                var pitch = new Vector3(0f, 0f, 14f);
                Move(streak, s27, FlightAt(f0) + Offset(f0) + behind, FlightAt(f1) + Offset(f1) + behind, pitch, pitch, IntroEase.Linear, f0, f1);
            }
        }

        /// <summary>C4.A, shot 10: the rabbit's eyelids and lashes at the border of the frame (children of the camera, so the dolly
        /// zoom opens the frame onto them: the lids close in as the lens widens).</summary>
        private static void EyelidFrame(Cut cut)
        {
            var rig = Pivot(cut.Camera.transform, "Parpados", new Vector3(0f, 0f, 0.09f));
            Prim(rig, "ParpadoSup", PrimitiveType.Sphere, new Vector3(0f, 0.047f, 0f), new Vector3(0.4f, 0.06f, 0.03f), _rabbitFur);
            Prim(rig, "ParpadoInf", PrimitiveType.Sphere, new Vector3(0f, -0.049f, 0f), new Vector3(0.4f, 0.05f, 0.03f), _rabbitFur);
            for (var i = -3; i <= 3; i++)
                Prim(rig, "Pestana", PrimitiveType.Capsule, new Vector3(i * 0.032f, 0.026f, -0.004f), new Vector3(0.004f, 0.016f, 0.004f), _ink, new Vector3(0f, 0f, -i * 9f));
            Show(rig.gameObject, cut);
        }
    }
}
