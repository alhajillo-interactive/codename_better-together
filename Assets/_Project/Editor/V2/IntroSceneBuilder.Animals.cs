// The two roadside animals of the intro, drawn as golden-age cartoon characters (Docs/v2/trailer/ciclo-1.md, C1.C): soft lathe and
// tube meshes (pear head, leaf ears in three segments, fat-fingered hands, pompom tail, S-shaped squirrel tail) instead of spheres
// and capsules. Every pivot that IntroSceneBuilder.Shots.cs drives is kept (see the field list in IntroSceneBuilder.cs).
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    public static partial class IntroSceneBuilder
    {
        private static Mesh _rabbitTuft;

        /// <summary>Unit soft blob (radius 1, height 1, base on y = 0), scaled per use: ear segments, fingers, toes, teeth.</summary>
        private static Mesh _softBlob;

        private static Mesh SoftBlob() => _softBlob != null ? _softBlob : _softBlob = PlantMeshFactory.Lathe("Intro_BlandoUnidad", new[]
        {
            new Vector2(0.01f, 0f), new Vector2(0.55f, 0.04f), new Vector2(0.9f, 0.22f), new Vector2(1f, 0.45f), new Vector2(0.9f, 0.75f),
            new Vector2(0.55f, 0.95f), new Vector2(0.01f, 1f),
        }, 14);

        /// <summary>A soft blob of the given radii (x, z) and height (y), base at <paramref name="position"/>.</summary>
        private static Transform Soft(Transform parent, string name, Material material, Vector3 position, Vector3 size, Vector3 euler = default)
        {
            var go = S.Spawn(parent, name, SoftBlob(), material, position, Quaternion.Euler(euler), 1f, local: true);
            go.transform.localScale = size;
            return go.transform;
        }

        /// <summary>A fat-fingered hand: a palm and sausage fingers fanning along +Y. Returns the hand root.</summary>
        private static Transform Hand(Transform parent, string name, Material fur, Vector3 position, float size, int fingers, float spread, Vector3 euler = default)
        {
            var root = Pivot(parent, name, position, euler);
            Soft(root, "Palma", fur, new Vector3(0f, -0.35f * size, 0f), new Vector3(0.55f, 0.9f, 0.4f) * size);
            for (var i = 0; i < fingers; i++)
            {
                var t = fingers == 1 ? 0f : i / (fingers - 1f) - 0.5f;
                Soft(root, "Dedo", fur, new Vector3(t * 0.7f * size, 0.38f * size, 0f),
                    new Vector3(0.2f, 0.75f - Mathf.Abs(t) * 0.25f, 0.2f) * size, new Vector3(0f, 0f, -t * spread));
            }

            return root;
        }

        private static void BuildRabbit(Transform cast)
        {
            // Few broad, curling locks (soft cartoon fur), not many narrow blades (which read as spikes).
            _rabbitTuft = PlantMeshFactory.Rosette("Intro_ConejoMechon", 151, 5, 1f, 0.26f, 0.1f, 70f, -15f, 8);
            // Character design (Docs/v2/intro-guion-v5.md, «el conejo»): a páramo rabbit, warm earth brown with violet shadows and a
            // cream bib. A pear that sits upright on huge hind feet, a big pear-shaped head with chubby cheeks, enormous glossy eyes,
            // buck teeth, very long ears in three segments (the right one flops over: his personality) and a pompom tail.
            _rabbit = Pivot(cast, "Conejo", Rabbit);
            _rabbit.localScale = Vector3.one * 1.4f;
            var fur = Recolour("M2P_AbetoMenta", "IntroConejoPelo", "#8A5E3E", "#F4E2C6", "#E9CDA6", "#FFF4E2", shadow: new Color(0.62f, 0.5f, 0.6f, 1f));
            var earSkin = Recolour("M2P_AbetoMenta", "IntroConejoOreja", "#8E6648", "#C9A07A", "#5E4232", "#F6A9BC", shadow: new Color(0.62f, 0.5f, 0.6f, 1f));
            var bodyMesh = PlantMeshFactory.Lathe("Intro_ConejoCuerpo", new[]
            {
                new Vector2(0.01f, 0f), new Vector2(0.15f, 0.015f), new Vector2(0.2f, 0.07f), new Vector2(0.215f, 0.15f), new Vector2(0.2f, 0.24f),
                new Vector2(0.16f, 0.32f), new Vector2(0.11f, 0.38f), new Vector2(0.07f, 0.42f),
            }, 24);
            S.Spawn(_rabbit, "Cuerpo", bodyMesh, _rabbitFur, Vector3.zero, Quaternion.identity, 1f, local: true).transform.localScale = new Vector3(1f, 1f, 1.1f);
            // Cream belly and bib standing proud of the body (front of the body is at z ~0.236), so the pear reads two-tone.
            Prim(_rabbit, "Panza", PrimitiveType.Sphere, new Vector3(0f, 0.17f, 0.15f), new Vector3(0.28f, 0.28f, 0.2f), _cream);
            Prim(_rabbit, "Pechera", PrimitiveType.Sphere, new Vector3(0f, 0.31f, 0.12f), new Vector3(0.19f, 0.13f, 0.12f), _cream);
            // Pompom tail: a fat white ball wrapped in its own tuft.
            Prim(_rabbit, "Cola", PrimitiveType.Sphere, new Vector3(0f, 0.14f, -0.26f), Vector3.one * 0.17f, _white);
            S.Spawn(_rabbit, "ColaMechon", PlantMeshFactory.Rosette("Intro_ConejoCola", 157, 12, 1f, 0.12f, 0.2f, 40f, -10f, 6), fur,
                new Vector3(0f, 0.14f, -0.29f), Quaternion.Euler(-80f, 0f, 0f), 0.1f, local: true);
            // Big hind feet with three fat toes: the comic base of his silhouette.
            foreach (var x in new[] { -0.115f, 0.115f })
            {
                var foot = Pivot(_rabbit, "Pie", new Vector3(x, 0f, 0.1f), new Vector3(0f, x * 110f, 0f));
                Soft(foot, "Planta", _rabbitFur, new Vector3(0f, 0.045f, -0.06f), new Vector3(0.075f, 0.1f, 0.12f), new Vector3(90f, 0f, 0f));
                for (var t = -1; t <= 1; t++)
                    Soft(foot, "Dedo", _rabbitFur, new Vector3(t * 0.05f, 0.03f, 0.1f), new Vector3(0.032f, 0.07f, 0.032f), new Vector3(90f, 0f, 0f));
            }

            var head = Pivot(_rabbit, "Cabeza", new Vector3(0f, 0.5f, 0.1f));
            _rabbitHead = head;
            // Pear head: narrow at the crown, wide at the jowls.
            var skull = PlantMeshFactory.Lathe("Intro_ConejoCraneo", new[]
            {
                new Vector2(0.01f, -0.15f), new Vector2(0.1f, -0.14f), new Vector2(0.165f, -0.09f), new Vector2(0.18f, -0.03f), new Vector2(0.16f, 0.04f),
                new Vector2(0.12f, 0.1f), new Vector2(0.07f, 0.14f), new Vector2(0.01f, 0.16f),
            }, 24);
            S.Spawn(head, "Craneo", skull, _rabbitFur, Vector3.zero, Quaternion.identity, 1f, local: true).transform.localScale = new Vector3(1f, 1f, 0.95f);
            // Chubby cheeks, wider at the bottom: the cartoon "jowls" that make his face read from far away.
            foreach (var x in new[] { -0.095f, 0.095f })
            {
                Prim(head, "Mejilla", PrimitiveType.Sphere, new Vector3(x, -0.075f, 0.06f), new Vector3(0.19f, 0.16f, 0.17f), _rabbitFur);
                S.Spawn(head, "MechonMejilla", _rabbitTuft, fur,
                    new Vector3(x * 1.9f, -0.08f, 0.03f), Quaternion.Euler(0f, 0f, x > 0f ? -95f : 95f), 0.07f, local: true);
            }

            Prim(head, "Hocico", PrimitiveType.Sphere, new Vector3(0f, -0.07f, 0.125f), new Vector3(0.16f, 0.11f, 0.1f), _cream);
            Prim(head, "Nariz", PrimitiveType.Sphere, new Vector3(0f, -0.02f, 0.175f), new Vector3(0.05f, 0.036f, 0.032f), _pink);
            S.Spawn(head, "Copete", _rabbitTuft, fur,
                new Vector3(0f, 0.14f, 0.04f), Quaternion.Euler(-15f, 0f, 0f), 0.08f, local: true);
            // Whiskers.
            foreach (var side in new[] { -1f, 1f })
            for (var w = 0; w < 3; w++)
                Prim(head, "Bigote", PrimitiveType.Cylinder, new Vector3(side * 0.12f, -0.05f + w * 0.016f, 0.14f), new Vector3(0.004f, 0.08f, 0.004f), _ink,
                    new Vector3(0f, 0f, side * (80f + (w - 1) * 12f)));

            // Eyes in one pivot so they can pop wide (the cartoon take). Bigger and a touch higher than before: the whole face is eyes.
            _rabbitEyes = Pivot(head, "Ojos", new Vector3(0f, 0.055f, 0.1f));
            // C7.A: the eye whites have their own material with a soft lilac shadow: with the shared white, the shadow band of an eye
            // turned away from the light read as an olive-green ring round the iris (shots 16, 21, 22).
            var eyeWhite = S.Mat("IntroOjoConejo", "#F7F4EE", "#CDBFDC");
            Prim(_rabbitEyes, "OjoI", PrimitiveType.Sphere, new Vector3(-0.075f, 0f, 0f), new Vector3(0.135f, 0.155f, 0.1f), eyeWhite);
            var eyeR = Prim(_rabbitEyes, "OjoD", PrimitiveType.Sphere, new Vector3(0.075f, 0f, 0f), new Vector3(0.135f, 0.155f, 0.1f), eyeWhite);
            _rabbitPupils = Pivot(_rabbitEyes, "Pupilas", Vector3.zero).gameObject;
            // C7.A: the iris has its own warm plum shadow: with the shared brown its shadow band graded to olive green (the "green ring").
            var irisBrown = S.Mat("IntroIrisConejo", "#8A6040", "#6B3F4A");
            Transform pupilPairR = null;
            var pupilDxR = 0f;
            foreach (var x in new[] { -0.075f, 0.075f })
            {
                // One pivot per eye (PupilasI / PupilasD) so each eye can open on its own (shot 21).
                var pair = Pivot(_rabbitPupils.transform, x < 0f ? "PupilasI" : "PupilasD", new Vector3(x, 0f, 0f));
                var dx = x * -0.1f; // the pupil sits a little towards the nose: x * 0.9 in the eye pivot's frame
                if (x > 0f)
                    (pupilPairR, pupilDxR) = (pair, dx);
                // Big dark iris with two catchlights: glossy, cartoon-alive eyes.
                // C4.A: a warm brown iris round the pupil (the eye reads as an eye in the extreme close-up of shot 10).
                Prim(pair, "Iris", PrimitiveType.Sphere, new Vector3(dx, -0.008f, 0.04f), new Vector3(0.112f, 0.126f, 0.03f), irisBrown);
                Prim(pair, "Pupila", PrimitiveType.Sphere, new Vector3(dx, -0.01f, 0.043f), new Vector3(0.078f, 0.09f, 0.034f), _ink);
                Prim(pair, "Brillo", PrimitiveType.Sphere, new Vector3(dx + 0.014f, 0.016f, 0.06f), Vector3.one * 0.022f, _white);
                Prim(pair, "BrilloChico", PrimitiveType.Sphere, new Vector3(dx - 0.012f, -0.024f, 0.06f), Vector3.one * 0.01f, _white);
            }

            _rabbitCaravanPupils = Pivot(_rabbitEyes, "PupilasCaravana", Vector3.zero).gameObject;
            foreach (var x in new[] { -0.075f, 0.075f })
            {
                // Each pupil IS a little motorhome, filling the eye: an orange box with a cab nose, blue windows and two black
                // wheels. Dark-on-white blobs read as plain pupils, so the van is drawn in the van's own colours.
                var van = Pivot(_rabbitCaravanPupils.transform, "Caravanita", new Vector3(x, 0f, 0.055f));
                Prim(van, "Caja", PrimitiveType.Cube, new Vector3(-0.008f, 0.004f, 0f), new Vector3(0.07f, 0.05f, 0.01f), _orange);
                Prim(van, "Morro", PrimitiveType.Cube, new Vector3(0.036f, -0.006f, 0f), new Vector3(0.024f, 0.03f, 0.01f), _orange);
                Prim(van, "Ventanas", PrimitiveType.Cube, new Vector3(-0.01f, 0.014f, 0.006f), new Vector3(0.05f, 0.014f, 0.004f), _screenBlue);
                Prim(van, "Parabrisas", PrimitiveType.Cube, new Vector3(0.038f, 0.004f, 0.006f), new Vector3(0.016f, 0.014f, 0.004f), _screenBlue);
                Prim(van, "Franja", PrimitiveType.Cube, new Vector3(0f, -0.008f, 0.006f), new Vector3(0.08f, 0.005f, 0.004f), _white);
                Prim(van, "RuedaI", PrimitiveType.Sphere, new Vector3(-0.026f, -0.024f, 0.004f), Vector3.one * 0.02f, _ink);
                Prim(van, "RuedaD", PrimitiveType.Sphere, new Vector3(0.026f, -0.024f, 0.004f), Vector3.one * 0.02f, _ink);
            }

            // C7.A: the van-pupils exist only in shot 12 (its activation clip turns them on): off by default so no green ring is left
            // round the brown eyes of 16, 21 and 22.
            _rabbitCaravanPupils.SetActive(false);

            // The motorhome reflected in his pupil, growing as it comes (shot 10): in front of the pupil, not behind it. A van
            // seen head-on (box, windshield, orange grille, two wheels), not a white square.
            // C7.A: it lives INSIDE the dark pupil of the right eye (a child of the pupil pair, not of the white), small enough to fit in it
            // and just in front of the catchlight's plane; the shot grows it with the Pivot's own scale.
            _rabbitReflection = Pivot(pupilPairR, "Reflejo", new Vector3(pupilDxR - 0.004f, -0.012f, 0.061f));
            var reflection = Pivot(_rabbitReflection, "Ajuste", Vector3.zero);
            reflection.localScale = new Vector3(0.135f, 0.135f, 0.5f);
            // C4.A: read through its grille (violet frame with chrome slats), two lemon headlights and the orange stripe.
            Prim(reflection, "Caja", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0f), new Vector3(0.48f, 0.3f, 0.02f), _white);
            Prim(reflection, "Techo", PrimitiveType.Cube, new Vector3(0f, 0.19f, 0f), new Vector3(0.38f, 0.07f, 0.02f), _white);
            Prim(reflection, "Parabrisas", PrimitiveType.Cube, new Vector3(0f, 0.095f, 0.012f), new Vector3(0.42f, 0.13f, 0.01f), _screenBlue);
            Prim(reflection, "Franja", PrimitiveType.Cube, new Vector3(0f, 0.005f, 0.014f), new Vector3(0.48f, 0.03f, 0.01f), _orange);
            Prim(reflection, "Parrilla", PrimitiveType.Cube, new Vector3(0f, -0.08f, 0.012f), new Vector3(0.28f, 0.11f, 0.01f), _black);
            for (var k = 0; k < 4; k++)
                Prim(reflection, "Lama", PrimitiveType.Cube, new Vector3(0f, -0.045f - k * 0.025f, 0.018f), new Vector3(0.25f, 0.012f, 0.008f), _steel);
            foreach (var side in new[] { -1f, 1f })
            {
                Prim(reflection, "Faro", PrimitiveType.Sphere, new Vector3(side * 0.19f, -0.075f, 0.014f), new Vector3(0.07f, 0.07f, 0.01f), _lemon);
                Prim(reflection, "Rueda", PrimitiveType.Cube, new Vector3(side * 0.17f, -0.17f, 0f), new Vector3(0.08f, 0.07f, 0.02f), _black);
            }

            // Very long ears in three segments (base, middle, tip), each a flat soft blob with a pink inside. The left one stands
            // with a gentle S; the right one flops forward at the middle joint (his personality). Shots turn the base pivots.
            _rabbitEarL = RabbitEar(head, "OrejaI", new Vector3(-0.075f, 0.12f, -0.02f), new Vector3(-20f, 0f, -14f), earSkin, new Vector3(8f, 0f, 6f), new Vector3(-14f, 0f, -6f));
            _rabbitEarR = RabbitEar(head, "OrejaD", new Vector3(0.075f, 0.12f, -0.02f), new Vector3(-20f, 0f, 14f), earSkin, new Vector3(20f, 0f, 10f), new Vector3(14f, 0f, 12f));

            // Jaw that drops to the floor, and the open mouth that stretches with it (scaled from 0).
            _rabbitJaw = Pivot(head, "Mandibula", new Vector3(0f, -0.1f, 0.095f));
            Prim(_rabbitJaw, "Malla", PrimitiveType.Sphere, new Vector3(0f, -0.012f, 0.03f), new Vector3(0.12f, 0.055f, 0.085f), _cream);
            // Buck teeth: two big rounded incisors with a hairline gap.
            foreach (var x in new[] { -0.017f, 0.017f })
                Soft(_rabbitJaw, "Diente", _white, new Vector3(x, -0.03f, 0.07f), new Vector3(0.022f, 0.062f, 0.012f));
            // The open mouth stretched down to the dropped jaw: a dark throat with a pink tongue at the bottom.
            _rabbitMouth = Pivot(head, "BocaAbierta", new Vector3(0f, -0.09f, 0.12f));
            var throat = Mat("Garganta", "#3A1218");
            Prim(_rabbitMouth, "Garganta", PrimitiveType.Cube, new Vector3(0f, -0.5f, 0f), new Vector3(0.13f, 1f, 0.02f), throat);
            Prim(_rabbitMouth, "Lengua", PrimitiveType.Sphere, new Vector3(0f, -0.9f, 0.006f), new Vector3(0.095f, 0.16f, 0.015f), _pink);
            _rabbitMouth.localScale = new Vector3(1f, 0.001f, 1f);

            _rabbitRose = Pivot(head, "Rosa", new Vector3(0f, -0.09f, 0.155f)).gameObject;
            Prim(_rabbitRose.transform, "Tallo", PrimitiveType.Cylinder, new Vector3(0.07f, 0f, 0f), new Vector3(0.012f, 0.09f, 0.012f), _green, new Vector3(0f, 0f, 90f));
            Prim(_rabbitRose.transform, "Flor", PrimitiveType.Sphere, new Vector3(0.17f, 0.01f, 0f), Vector3.one * 0.06f, _red);
            // The flower he is munching on the road (shots 6-7).
            _rabbitFlower = Pivot(head, "FlorComida", new Vector3(0.02f, -0.1f, 0.155f), new Vector3(0f, 0f, -35f)).gameObject;
            Prim(_rabbitFlower.transform, "Tallo", PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(0.01f, 0.08f, 0.01f), _green);
            for (var i = 0; i < 5; i++)
                Prim(_rabbitFlower.transform, "Petalo", PrimitiveType.Sphere, new Vector3(0f, 0.17f, 0f) + Quaternion.Euler(0f, 0f, i * 72f) * new Vector3(0.03f, 0f, 0f),
                    Vector3.one * 0.035f, _pink);
            Prim(_rabbitFlower.transform, "Centro", PrimitiveType.Sphere, new Vector3(0f, 0.17f, 0.005f), Vector3.one * 0.03f, _yellow);

            // Paws joined in prayer (shot 14): two fat-fingered hands (four sausage fingers each) pressed palm to palm.
            _rabbitPaws = Pivot(_rabbit, "PatasRezo", new Vector3(0f, 0.3f, 0.2f)).gameObject;
            Hand(_rabbitPaws.transform, "PataI", _rabbitFur, new Vector3(-0.03f, -0.02f, 0f), 0.1f, 4, 8f, new Vector3(0f, 0f, 4f));
            Hand(_rabbitPaws.transform, "PataD", _rabbitFur, new Vector3(0.03f, -0.02f, 0f), 0.1f, 4, 8f, new Vector3(0f, 0f, -4f));

            _rabbitLegs = Pivot(_rabbit, "Patas", new Vector3(0f, 0.08f, 0f));
            // Haunches (they spin into the blur when he runs on the spot).
            foreach (var x in new[] { -0.15f, 0.15f })
                Prim(_rabbitLegs, "Anca", PrimitiveType.Sphere, new Vector3(x, 0.05f, -0.04f), new Vector3(0.11f, 0.17f, 0.21f), _rabbitFur);
            // Running on the spot (shot 16): the legs become a blurred wheel, dust behind, speed lines in front.
            _rabbitBlur = Pivot(_rabbit, "Molinillo", new Vector3(0f, 0.09f, 0f)).gameObject;
            foreach (var r in new[] { 0.13f, 0.18f, 0.23f })
                Prim(_rabbitBlur.transform, "Estela", PrimitiveType.Cylinder, Vector3.zero, new Vector3(r * 2f, 0.004f, r * 2f), Translucent("Estela", "#FFFFFF", 0.45f),
                    new Vector3(0f, 0f, 90f));
            for (var i = 0; i < 3; i++)
                Prim(_rabbitBlur.transform, "LineaVelocidad", PrimitiveType.Cube, new Vector3(0f, 0.12f + i * 0.1f, 0.45f + i * 0.05f), new Vector3(0.012f, 0.012f, 0.3f), _ink);
            _rabbitDust = S.Particles(_rabbit, "PolvoCorrer", new Vector3(0f, 0.05f, -0.25f), "#E8DCC2", "#FFFFFF", new Vector2(0.15f, 0.35f), new Vector2(0.4f, 1.2f),
                new Vector2(0.3f, 0.6f), -0.05f, 60f, ParticleSystemShapeType.Sphere, 0.08f, 0f, Vector3.one, 0.2f, 80).gameObject;

            // Heavenly light for the prayer (shot 14): a visible beam and a real spot.
            _holyBeam = ConeAt(cast, "RayoCelestial", Rabbit, 0.38f, 6f, Translucent("Rayo", "#FFF0B8", 0.035f)).gameObject;
            var light = new GameObject("LuzCelestial").AddComponent<Light>();
            light.transform.SetParent(_holyBeam.transform, false);
            light.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            light.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            light.type = LightType.Spot;
            light.spotAngle = 26f; // C4.A: narrower, softer cone so the fur keeps the saturation of shot 7
            light.range = 6f;
            light.intensity = 6f; // C5.A: softer so the fur keeps shot 7's saturation
            light.color = S.Hex("#FFE3A4");
            _holyLight = _holyBeam;
        }

        /// <summary>
        /// A three-segment ear. The base pivot is the one the shots turn; the middle and tip pivots carry a fixed bend (euler angles,
        /// +X folds forward) so the ear has a shape (S curve, or a flop). Soft leaf blobs, pink inside.
        /// </summary>
        private static Transform RabbitEar(Transform head, string name, Vector3 position, Vector3 euler, Material skin, Vector3 middleBend, Vector3 tipBend)
        {
            var root = Pivot(head, name, position, euler);
            var segment = root;
            // (length, half-width, half-thickness) per segment: long and leaf-like, widest at the middle.
            var sizes = new[] { new Vector3(0.2f, 0.052f, 0.022f), new Vector3(0.19f, 0.058f, 0.024f), new Vector3(0.15f, 0.05f, 0.022f) };
            for (var i = 0; i < sizes.Length; i++)
            {
                var size = sizes[i];
                Soft(segment, "Hoja", skin, Vector3.zero, new Vector3(size.y, size.x, size.z));
                // Pink inside, facing front.
                Soft(segment, "Interior", _pink, new Vector3(0f, size.x * 0.06f, size.z * 0.55f), new Vector3(size.y * 0.55f, size.x * 0.85f, size.z * 0.7f));
                if (i < sizes.Length - 1)
                    segment = Pivot(segment, i == 0 ? "Medio" : "Punta", new Vector3(0f, size.x * 0.92f, 0f), i == 0 ? middleBend : tipBend);
            }

            return root;
        }

        private static void BuildSquirrel(Transform cast)
        {
            // A sly red squirrel: warm earth orange with violet shadows, a cream belly, a huge S-shaped tail that is bigger than he
            // is, round cheeks, heavy half-lidded eyes and a smirk with two front teeth. Faces +Z, waves with the right arm.
            var coat = S.Mat("IntroArdilla", "#C9702F", "#80506A");
            var tailTip = S.Mat("IntroArdillaPunta", "#F1D6A8", "#B79A9A");
            _squirrel = Pivot(cast, "Ardilla", Puffball + new Vector3(-2f, 0f, -0.5f));
            var bodyMesh = PlantMeshFactory.Lathe("Intro_ArdillaCuerpo", new[]
            {
                new Vector2(0.01f, 0.02f), new Vector2(0.075f, 0.03f), new Vector2(0.1f, 0.08f), new Vector2(0.105f, 0.14f), new Vector2(0.09f, 0.2f),
                new Vector2(0.06f, 0.245f), new Vector2(0.01f, 0.26f),
            }, 20);
            S.Spawn(_squirrel, "Cuerpo", bodyMesh, coat, Vector3.zero, Quaternion.Euler(8f, 0f, 0f), 1f, local: true);
            Prim(_squirrel, "Panza", PrimitiveType.Sphere, new Vector3(0f, 0.13f, 0.065f), new Vector3(0.11f, 0.15f, 0.08f), _cream);
            // Big hind feet.
            foreach (var x in new[] { -0.06f, 0.06f })
                Soft(_squirrel, "Pie", coat, new Vector3(x, 0.025f, 0.07f), new Vector3(0.035f, 0.09f, 0.025f), new Vector3(90f, x * 200f, 0f));

            // Head: a pear with fat cheeks, a pointed snout, a cream muzzle.
            var head = Pivot(_squirrel, "CabezaArdilla", new Vector3(0f, 0.31f, 0.06f));
            var skull = PlantMeshFactory.Lathe("Intro_ArdillaCraneo", new[]
            {
                new Vector2(0.01f, -0.075f), new Vector2(0.06f, -0.07f), new Vector2(0.09f, -0.04f), new Vector2(0.092f, 0f), new Vector2(0.075f, 0.045f),
                new Vector2(0.04f, 0.075f), new Vector2(0.01f, 0.085f),
            }, 20);
            S.Spawn(head, "Craneo", skull, coat, Vector3.zero, Quaternion.identity, 1f, local: true);
            foreach (var x in new[] { -0.06f, 0.06f })
                Prim(head, "Mejilla", PrimitiveType.Sphere, new Vector3(x, -0.035f, 0.04f), new Vector3(0.09f, 0.08f, 0.08f), _cream);
            Prim(head, "Hocico", PrimitiveType.Sphere, new Vector3(0f, -0.03f, 0.085f), new Vector3(0.07f, 0.055f, 0.06f), _cream);
            Prim(head, "Nariz", PrimitiveType.Sphere, new Vector3(0f, -0.012f, 0.118f), new Vector3(0.03f, 0.024f, 0.022f), _ink);
            // A one-sided smirk with two big front teeth.
            Prim(head, "Sonrisa", PrimitiveType.Cube, new Vector3(0.012f, -0.055f, 0.112f), new Vector3(0.06f, 0.008f, 0.01f), _ink, new Vector3(0f, 0f, 10f));
            foreach (var x in new[] { -0.01f, 0.01f })
                Soft(head, "Diente", _white, new Vector3(x, -0.086f, 0.112f), new Vector3(0.011f, 0.032f, 0.008f));
            // Eyes: big white ovals with the pupils glancing sideways (scheming) and heavy lids slanted into a sly look.
            foreach (var side in new[] { -1f, 1f })
            {
                var x = side * 0.04f;
                Prim(head, "Ojo", PrimitiveType.Sphere, new Vector3(x, 0.02f, 0.078f), new Vector3(0.058f, 0.066f, 0.04f), _white);
                Prim(head, "Pupila", PrimitiveType.Sphere, new Vector3(x + 0.01f, 0.013f, 0.098f), new Vector3(0.026f, 0.034f, 0.016f), _ink);
                Prim(head, "Brillo", PrimitiveType.Sphere, new Vector3(x + 0.015f, 0.022f, 0.106f), Vector3.one * 0.008f, _white);
                // The lid covers the upper third of the eye and slants down toward the nose.
                Soft(head, "Parpado", coat, new Vector3(x, 0.03f, 0.082f), new Vector3(0.036f, 0.035f, 0.028f), new Vector3(-80f, 0f, side * -18f));
            }

            // Pointed ears with a fur tuft.
            foreach (var side in new[] { -1f, 1f })
            {
                Soft(head, "Oreja", coat, new Vector3(side * 0.052f, 0.065f, -0.01f), new Vector3(0.026f, 0.075f, 0.016f), new Vector3(0f, 0f, side * -16f));
                Soft(head, "OrejaInterior", _pink, new Vector3(side * 0.052f, 0.07f, 0.002f), new Vector3(0.013f, 0.05f, 0.01f), new Vector3(0f, 0f, side * -16f));
                Soft(head, "OrejaPenacho", _brown, new Vector3(side * 0.07f, 0.133f, -0.01f), new Vector3(0.007f, 0.035f, 0.007f), new Vector3(0f, 0f, side * -22f));
            }

            // The huge S-shaped tail: a tube rising from the rump, swinging across in an S (visible from the front) and curling at the tip, with a pale tip band.
            var spine = new List<Vector3>
            {
                new(0.02f, 0.06f, -0.08f), new(0.07f, 0.08f, -0.15f), new(0.15f, 0.15f, -0.2f), new(0.18f, 0.25f, -0.2f), new(0.12f, 0.35f, -0.15f),
                new(0.0f, 0.44f, -0.12f), new(-0.1f, 0.52f, -0.15f), new(-0.13f, 0.6f, -0.1f), new(-0.08f, 0.66f, -0.05f),
            };
            var radii = new List<float> { 0.025f, 0.05f, 0.075f, 0.1f, 0.115f, 0.115f, 0.105f, 0.08f, 0.04f };
            S.Spawn(_squirrel, "Cola", PlantMeshFactory.Tube("Intro_ArdillaCola", spine, radii, 14), coat, Vector3.zero, Quaternion.identity, 1f, local: true);
            // A pale tip: the last segments re-drawn a bit fatter in the tip colour.
            S.Spawn(_squirrel, "ColaPunta", PlantMeshFactory.Tube("Intro_ArdillaColaPunta", spine.GetRange(6, 3), new List<float> { 0.108f, 0.085f, 0.045f }, 14), tailTip,
                Vector3.zero, Quaternion.identity, 1f, local: true);

            // The waving arm, pivoted at the shoulder: a thin arm and a four-fingered hand.
            _squirrelArm = Pivot(_squirrel, "Brazo", new Vector3(0.07f, 0.2f, 0.06f), new Vector3(0f, 0f, -40f));
            Soft(_squirrelArm, "Malla", coat, Vector3.zero, new Vector3(0.026f, 0.1f, 0.026f));
            Hand(_squirrelArm, "Mano", coat, new Vector3(0f, 0.12f, 0f), 0.075f, 4, 14f);
            // The other arm, hugging the belly.
            var armL = Pivot(_squirrel, "BrazoQuieto", new Vector3(-0.07f, 0.19f, 0.06f), new Vector3(-60f, 0f, 30f));
            Soft(armL, "Malla", coat, Vector3.zero, new Vector3(0.026f, 0.09f, 0.026f));
        }
    }
}
