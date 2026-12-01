// The opening shot (plano 1, Bryan 2026-11-29): a low framing on the verge with Cotopaxi towering over the road, a condor
// gliding across it, and the motorhome bursting past the lens honking at full speed, zigzagging, showing how careless its
// owner is (fuel door open with the cap dangling, a bent TV aerial).
using BetterTogether.Cinematics.Intro;
using UnityEngine;
using UnityEngine.Rendering;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    public static partial class IntroSceneBuilder
    {
        // Low on the south verge, so the van passes close enough to read its details.
        private static readonly Vector3 OpeningCamera = new(-258f, 0.95f, -4.6f);

        private static Transform _condorEyes;
        private static Transform _condorCrest;
        private static Transform _condorJaw;
        private static Transform _condorRuff;
        private static Transform[] _condorLids = System.Array.Empty<Transform>();
        private static Transform[] _condorLostFingers = System.Array.Empty<Transform>();
        private static Material _condorPlumage;
        private static Mesh _condorFeather;

        /// <summary>A LigneClaire material with an explicit coloured shadow (the sketches give both tones).</summary>
        private static Material Paint(string name, string light, string shadow) => S.Mat("Intro" + name, light, shadow);

        /// <summary>
        /// The hero condor, approved sketch v1 (Docs/v2/trailer/bocetos/condor.svg): «the king of the páramo», arrogant and bored.
        /// Soft teardrop body, a cloud ruff twice the real size, a small bald head with a bumpy comb and a hooked ivory beak,
        /// nose up and heavy lids. Broad soft wings with the white band on top, a rhythm of rounded secondaries on the trailing
        /// edge and six thick, separate «fingers» curling up at each tip (the silhouette at 14 m). Modelled at a 3.4 m span
        /// and scaled to <paramref name="span"/>. Faces +X; wings along ±Z. Returns (root, left wing, right wing).
        /// Named pivots for the gag: Cuerpo, Gorguera, Cabeza, Cresta, Mandibula, Ojos, Parpado_I/D, AlaI/AlaD, Mano, Cola.
        /// </summary>
        private static (Transform root, Transform left, Transform right) HeroCondor(Transform parent, Vector3 at, float span)
        {
            var plumage = Paint("CondorPluma", "#3A3350", "#2A2238");
            var white = Paint("CondorBlanco", "#F4EFE4", "#B8AED6");
            var skin = Paint("CondorPiel", "#C98A8E", "#8E4E72");
            var comb = Paint("CondorCresta", "#9C5468", "#6A2F55");
            var beak = Paint("CondorPico", "#EEE2C0", "#A890A0");
            var cere = Paint("CondorCera", "#6E5A6E", "#4A3A56");
            var eyeWhite = Paint("CondorOjo", "#FFF9EE", "#C9C0E0");
            var pupil = Paint("CondorPupila", "#2A2238", "#2A2238");
            var legs = Paint("CondorPata", "#8C8498", "#5E5672");
            _condorPlumage = plumage;

            var root = Pivot(parent, "CondorHeroe", at);
            var body = Pivot(root, "Cuerpo", Vector3.zero);
            body.localScale = Vector3.one * (span / 3.4f);
            var alongX = Quaternion.Euler(0f, 0f, -90f); // lathe axis +Y -> +X, lathe X -> vertical

            // One feather shape for the whole bird (tail, secondaries and the two that fall): a soft drop with a rounded tip.
            _condorFeather = PlantMeshFactory.Lathe("Intro_CondorPluma", new[]
            {
                new Vector2(0.005f, 0f), new Vector2(0.05f, 0.16f), new Vector2(0.062f, 0.5f), new Vector2(0.05f, 0.82f), new Vector2(0.025f, 0.95f),
                new Vector2(0.004f, 1f),
            }, 14);

            // Body: a soft teardrop, fuller at the chest, a little flattened.
            S.Spawn(body, "Torso", PlantMeshFactory.Lathe("Intro_CondorCuerpo", new[]
            {
                new Vector2(0.03f, 0f), new Vector2(0.12f, 0.08f), new Vector2(0.175f, 0.26f), new Vector2(0.19f, 0.46f), new Vector2(0.17f, 0.62f),
                new Vector2(0.11f, 0.73f), new Vector2(0.03f, 0.78f),
            }, 24), plumage, new Vector3(-0.4f, 0f, 0f), alongX, 1f, local: true).transform.localScale = new Vector3(0.85f, 1f, 1f);

            // The ruff, the trait the sketch doubles: a lumpy cloud collar round the neck (frilled lathe), its own pivot to puff up.
            _condorRuff = Pivot(body, "Gorguera", new Vector3(0.36f, 0.02f, 0f));
            S.Spawn(_condorRuff, "Nube", PlantMeshFactory.Lathe("Intro_CondorGorguera", new[]
            {
                new Vector2(0.1f, 0f), new Vector2(0.2f, 0.03f), new Vector2(0.25f, 0.09f), new Vector2(0.24f, 0.16f), new Vector2(0.17f, 0.21f),
                new Vector2(0.09f, 0.23f),
            }, 36, 0.22f, 9), white, new Vector3(-0.1f, 0f, 0f), alongX, 1f, local: true);

            // Short bare neck and the head, nose up (the arrogance lives in the head angle and the lids).
            S.Spawn(body, "Cuello", PlantMeshFactory.Tube("Intro_CondorCuello", new[] { new Vector3(0.38f, 0.02f, 0f), new Vector3(0.53f, 0.09f, 0f) },
                new[] { 0.075f, 0.065f }, 14), skin, Vector3.zero, Quaternion.identity, 1f, local: true);
            var head = Pivot(body, "Cabeza", new Vector3(0.57f, 0.1f, 0f), new Vector3(0f, 0f, 18f));
            S.Spawn(head, "Craneo", PlantMeshFactory.Lathe("Intro_CondorCabeza", new[]
            {
                new Vector2(0.02f, 0f), new Vector2(0.075f, 0.03f), new Vector2(0.1f, 0.09f), new Vector2(0.095f, 0.15f), new Vector2(0.065f, 0.19f),
                new Vector2(0.015f, 0.21f),
            }, 20), skin, new Vector3(-0.1f, 0f, 0f), alongX, 1f, local: true).transform.localScale = new Vector3(0.88f, 1f, 1f);
            // Bumpy comb from the crown to the cere (stands up in the take).
            _condorCrest = Pivot(head, "Cresta", new Vector3(-0.02f, 0.075f, 0f));
            S.Spawn(_condorCrest, "Carnosidad", PlantMeshFactory.Tube("Intro_CondorCresta", new[]
            {
                new Vector3(-0.06f, -0.005f, 0f), new Vector3(-0.03f, 0.016f, 0f), new Vector3(0f, 0.026f, 0f), new Vector3(0.035f, 0.02f, 0f),
                new Vector3(0.07f, 0.004f, 0f), new Vector3(0.1f, -0.025f, 0f),
            }, new[] { 0.02f, 0.034f, 0.024f, 0.036f, 0.026f, 0.012f }, 12), comb, Vector3.zero, Quaternion.identity, 1f, local: true);
            // Cere, hooked upper beak and the lower mandible on its own hinge (it drops in the take).
            S.Spawn(head, "Cera", PlantMeshFactory.Tube("Intro_CondorCera", new[] { new Vector3(0.08f, 0f, 0f), new Vector3(0.12f, -0.002f, 0f) },
                new[] { 0.044f, 0.041f }, 14), cere, Vector3.zero, Quaternion.identity, 1f, local: true);
            S.Spawn(head, "Pico", PlantMeshFactory.Tube("Intro_CondorPico", new[]
            {
                new Vector3(0.11f, 0.006f, 0f), new Vector3(0.16f, 0.012f, 0f), new Vector3(0.2f, -0.004f, 0f), new Vector3(0.215f, -0.035f, 0f),
                new Vector3(0.205f, -0.06f, 0f), new Vector3(0.198f, -0.066f, 0f),
            }, new[] { 0.04f, 0.033f, 0.024f, 0.014f, 0.006f, 0.002f }, 14), beak, Vector3.zero, Quaternion.identity, 1f, local: true);
            _condorJaw = Pivot(head, "Mandibula", new Vector3(0.11f, -0.022f, 0f));
            S.Spawn(_condorJaw, "Inferior", PlantMeshFactory.Tube("Intro_CondorMandibula", new[]
            {
                new Vector3(0f, 0f, 0f), new Vector3(0.05f, -0.005f, 0f), new Vector3(0.075f, -0.01f, 0f), new Vector3(0.085f, -0.012f, 0f),
            }, new[] { 0.028f, 0.02f, 0.01f, 0.002f }, 12), beak, Vector3.zero, Quaternion.identity, 1f, local: true);
            // Big eyes (spheres are allowed for eyes) under heavy lids: domes over the top half, tilted down at the front.
            _condorEyes = Pivot(head, "Ojos", new Vector3(0.03f, 0.025f, 0f));
            var lidMesh = PlantMeshFactory.Lathe("Intro_CondorParpado", new[]
            {
                new Vector2(0.035f, 0f), new Vector2(0.033f, 0.012f), new Vector2(0.025f, 0.025f), new Vector2(0.013f, 0.033f), new Vector2(0.001f, 0.035f),
            }, 18);
            _condorLids = new Transform[2];
            for (var e = 0; e < 2; e++)
            {
                var side = e == 0 ? -1f : 1f;
                Prim(_condorEyes, "Ojo", PrimitiveType.Sphere, new Vector3(0f, 0f, side * 0.08f), new Vector3(0.056f, 0.062f, 0.035f), eyeWhite);
                Prim(_condorEyes, "Pupila", PrimitiveType.Sphere, new Vector3(0.017f, -0.012f, side * 0.094f), new Vector3(0.022f, 0.026f, 0.014f), pupil);
                var lid = Pivot(_condorEyes, side < 0f ? "Parpado_I" : "Parpado_D", new Vector3(0f, 0f, side * 0.081f), CondorLidRest);
                S.Spawn(lid, "Piel", lidMesh, skin, Vector3.zero, Quaternion.identity, 1f, local: true).transform.localScale = new Vector3(1f, 1f, 0.62f);
                _condorLids[e] = lid;
            }

            // Short fan tail: five feathers.
            var tail = Pivot(body, "Cola", new Vector3(-0.34f, 0f, 0f));
            for (var t = -2; t <= 2; t++)
                S.Spawn(tail, "Pluma", _condorFeather, plumage, Vector3.zero, Quaternion.Euler(0f, t * 12f, 0f) * Quaternion.Euler(0f, 0f, 90f), 1f, local: true)
                    .transform.localScale = new Vector3(0.3f, 0.36f, 1.6f);

            // Wings: a broad soft arm, the white band on top, rounded secondaries along the trailing edge and six thick fingers.
            var arm = PlantMeshFactory.Lathe("Intro_CondorAla", new[]
            {
                new Vector2(0.11f, 0f), new Vector2(0.165f, 0.1f), new Vector2(0.175f, 0.45f), new Vector2(0.165f, 0.85f), new Vector2(0.14f, 1.08f),
                new Vector2(0.09f, 1.2f), new Vector2(0.03f, 1.24f),
            }, 24);
            float[] fingerLength = { 0.36f, 0.42f, 0.46f, 0.46f, 0.42f, 0.34f };
            var wings = new Transform[2];
            var lost = new System.Collections.Generic.List<Transform>();
            for (var w = 0; w < 2; w++)
            {
                var side = w == 0 ? -1f : 1f;
                var wing = Pivot(body, side < 0f ? "AlaI" : "AlaD", new Vector3(0.04f, 0.08f, side * 0.15f));
                var outward = Quaternion.Euler(side * 90f, 0f, 0f); // lathe axis +Y -> ±Z, lathe Z -> vertical
                S.Spawn(wing, "Brazo", arm, plumage, Vector3.zero, outward, 1f, local: true).transform.localScale = new Vector3(1f, 1f, 0.2f);
                S.Spawn(wing, "Banda", arm, white, new Vector3(-0.055f, 0.022f, side * 0.06f), outward, 1f, local: true).transform.localScale = new Vector3(0.5f, 0.88f, 0.2f);
                for (var k = 0; k < 7; k++)
                    S.Spawn(wing, "Secundaria", _condorFeather, plumage, new Vector3(-0.13f, -0.004f, side * (0.18f + k * 0.14f)),
                        Quaternion.Euler(0f, -side * k * 2f, 0f) * Quaternion.Euler(0f, 0f, 90f), 1f, local: true).transform.localScale = new Vector3(0.25f, 0.14f, 1.5f);

                var hand = Pivot(wing, "Mano", new Vector3(0f, 0f, side * 1.12f));
                for (var f = 0; f < 6; f++)
                {
                    var yaw = Mathf.Lerp(-24f, 36f, f / 5f) * Mathf.Deg2Rad;
                    var dir = new Vector3(-Mathf.Sin(yaw), 0f, side * Mathf.Cos(yaw));
                    var start = new Vector3(Mathf.Lerp(0.09f, -0.11f, f / 5f), 0f, -side * 0.05f);
                    var spine = new System.Collections.Generic.List<Vector3>();
                    foreach (var u in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f, 1.04f })
                        spine.Add(start + dir * (fingerLength[f] * u) + Vector3.up * (0.12f * u * u));
                    var finger = S.Spawn(hand, "Dedo", PlantMeshFactory.Tube($"Intro_CondorDedo{f}_{w}", spine,
                        new[] { 0.03f, 0.036f, 0.036f, 0.03f, 0.016f, 0.003f }, 12), plumage, Vector3.zero, Quaternion.identity, 1f, local: true).transform;
                    finger.localScale = new Vector3(1f, 0.7f, 1f);
                    // The honk costs the right wing two fingers (they become the two feathers that fall).
                    if (side > 0f && (f == 2 || f == 3))
                        lost.Add(finger);
                }

                wings[w] = wing;
            }

            _condorLostFingers = lost.ToArray();

            // Feet tucked under the tail, with three short toes.
            foreach (var side in new[] { -1f, 1f })
            {
                var ankle = new Vector3(-0.24f, -0.15f, side * 0.07f);
                S.Spawn(body, "Pata", PlantMeshFactory.Tube("Intro_CondorPata", new[] { new Vector3(-0.06f, -0.13f, side * 0.07f), ankle },
                    new[] { 0.035f, 0.03f }, 10), legs, Vector3.zero, Quaternion.identity, 1f, local: true);
                for (var t = -1; t <= 1; t++)
                    S.Spawn(body, "Dedo", PlantMeshFactory.Tube("Intro_CondorDedoPata", new[] { Vector3.zero, new Vector3(-0.06f, -0.01f, t * 0.03f) },
                        new[] { 0.016f, 0.006f }, 8), legs, ankle, Quaternion.identity, 1f, local: true);
            }

            return (root, wings[0], wings[1]);
        }

        // Lid poses: half-closed and drooping at the front (bored), and flipped back over the head (the take).
        private static readonly Vector3 CondorLidRest = new(0f, 0f, -20f);
        private static readonly Vector3 CondorLidOpen = new(0f, 0f, 75f);

        /// <summary>A soft rounded-square plate (squircle section with a bevelled face) facing +Z, <paramref name="thickness"/> deep
        /// towards −Z: fuel door and its recess, city language (panel, bevelled corner).</summary>
        private static Mesh RoundedPlate(string name, float halfWidth, float halfHeight, float thickness)
        {
            var kit = new CaravanCartoonBuilder.Kit();
            var face = CaravanCartoonBuilder.SuperRing(32, halfWidth * 0.9f, halfHeight * 0.9f, 4f);
            var full = CaravanCartoonBuilder.SuperRing(32, halfWidth, halfHeight, 4f);
            kit.Sweep(new[] { Vector3.zero, new Vector3(0f, 0f, -thickness * 0.4f), new Vector3(0f, 0f, -thickness) }, Vector3.right, Vector3.up,
                new[] { face, full, full }, false, true, true);
            return PlantMeshFactory.Save(kit.Build(name));
        }

        /// <summary>Caravan-local extreme of the shell's vertices near a point: the side surface (min Z near x, y) or the roof
        /// (max Y near x, z). Measured, so the details sit on the body and not on the bounds of the wheel flares.</summary>
        private static float ShellExtreme(Transform shell, Vector3 near, bool roof, float radius, float fallback)
        {
            var filter = shell != null ? shell.GetComponent<MeshFilter>() : null;
            if (filter == null || filter.sharedMesh == null)
                return fallback;
            var best = roof ? float.MinValue : float.MaxValue;
            foreach (var v in filter.sharedMesh.vertices)
            {
                var p = _caravan.InverseTransformPoint(shell.TransformPoint(v));
                var d = roof ? new Vector2(p.x - near.x, p.z - near.z) : new Vector2(p.x - near.x, p.y - near.y);
                if (d.magnitude > radius)
                    continue;
                best = roof ? Mathf.Max(best, p.y) : Mathf.Min(best, p.z);
            }

            return best == float.MinValue || best == float.MaxValue ? fallback : best;
        }

        /// <summary>
        /// The owner's carelessness, approved sketch v3 (Docs/v2/trailer/bocetos/caravana-descuidos-v3.svg): only two, in the
        /// caravan's city language and measured on its shell. A fuel door flipped open beside its dark recess with the fat
        /// orange cap bouncing on a coiled cord (seen close, when it grazes the lens), and a TV aerial with its mast creased
        /// like a wilted stem, the boom drooping, one element hanging by its wire and an orange pennant (seen far, against the
        /// sky). Cartoon scale. Returns the swinging cap, the wobbling mast and the group (shown only in the road shots).
        /// </summary>
        private static (Transform fuelCap, Transform aerial, Transform group) CarelessDetails()
        {
            var shell = _caravan.Find("Carroceria");
            var shellRenderer = shell != null ? shell.GetComponent<MeshRenderer>() : null;
            var bounds = shellRenderer != null ? shellRenderer.bounds : new Bounds(_caravan.position, Vector3.one * 3f);
            var min = _caravan.InverseTransformPoint(bounds.min);
            var max = _caravan.InverseTransformPoint(bounds.max);
            var lo = Vector3.Min(min, max);
            var hi = Vector3.Max(min, max);
            var size = hi - lo;
            var group = Pivot(_caravan, "Descuidos", Vector3.zero);
            var bodyWhite = Paint("PortezuelaBlanca", "#ECE9E3", "#A9AEC0");
            var chrome = Paint("CromoBoca", "#DADCDF", "#9DA3B8");
            var trim = Paint("RemateGris", "#9A9DA3", "#6C7186");
            var dark = Paint("HuecoOscuro", "#3A3446", "#2A2238");
            var signal = Paint("NaranjaSenal", "#FF7A1A", "#C2452E");

            // 1. Fuel door, above the rear arch and below the stripes, on the camera side (−Z) of the shell.
            var fillAt = new Vector3(lo.x + size.x * 0.36f, lo.y + size.y * 0.52f, 0f);
            fillAt.z = ShellExtreme(shell, fillAt, false, 0.25f, lo.z);
            var fuel = Pivot(group, "Deposito", fillAt);
            const float door = 0.18f; // half size: 0.36 m, twice a real one so it reads at 6-10 m
            S.Spawn(fuel, "Hueco", RoundedPlate("Intro_HuecoDeposito", door, door, 0.02f), dark, new Vector3(0f, 0f, -0.004f), Quaternion.Euler(0f, 180f, 0f), 1f, local: true);
            var towardsSide = Quaternion.Euler(-90f, 0f, 0f); // lathe axis +Y -> −Z
            S.Spawn(fuel, "Boca", PlantMeshFactory.Lathe("Intro_BocaDeposito", new[]
            {
                new Vector2(0.075f, 0f), new Vector2(0.09f, 0.012f), new Vector2(0.088f, 0.035f), new Vector2(0.066f, 0.04f),
            }, 24), chrome, new Vector3(0f, 0f, -0.004f), towardsSide, 1f, local: true);
            S.Spawn(fuel, "Fondo", PlantMeshFactory.Lathe("Intro_FondoDeposito", new[] { new Vector2(0.068f, 0f), new Vector2(0.03f, 0.004f), new Vector2(0f, 0.006f) }, 20),
                dark, new Vector3(0f, 0f, -0.012f), towardsSide, 1f, local: true);
            // The door, hinged on the rear edge, flipped open almost flat towards the back and slightly off the body.
            var hinge = Pivot(fuel, "Portezuela", new Vector3(-door, 0f, -0.012f), new Vector3(0f, 160f, 0f));
            S.Spawn(hinge, "Tapa", RoundedPlate("Intro_PortezuelaDeposito", door, door, 0.02f), bodyWhite, new Vector3(door, 0f, 0f), Quaternion.Euler(0f, 180f, 0f), 1f, local: true);
            S.Spawn(hinge, "Bisagra", PlantMeshFactory.Tube("Intro_BisagraDeposito", new[] { new Vector3(0f, -0.14f, 0f), new Vector3(0f, 0.14f, 0f) },
                new[] { 0.016f, 0.016f }, 10), trim, Vector3.zero, Quaternion.identity, 1f, local: true);
            // The cap: hangs from the bottom of the neck on a coiled cord and bounces like a yo-yo (the Wave in OpeningShot).
            var fuelCap = Pivot(fuel, "TapaGasolina", new Vector3(0f, -0.07f, -0.09f));
            var coil = new System.Collections.Generic.List<Vector3>();
            var coilRadii = new System.Collections.Generic.List<float>();
            for (var i = 0; i <= 18; i++)
            {
                var a = i * 0.95f;
                coil.Add(new Vector3(Mathf.Sin(a) * 0.026f, -i * 0.0125f, (1f - Mathf.Cos(a)) * 0.026f - 0.026f));
                coilRadii.Add(0.009f);
            }

            S.Spawn(fuelCap, "Cordon", PlantMeshFactory.Tube("Intro_CordonTapa", coil, coilRadii, 8), trim, Vector3.zero, Quaternion.identity, 1f, local: true);
            var capTop = coil[^1].y;
            S.Spawn(fuelCap, "Tapon", PlantMeshFactory.Lathe("Intro_TaponGasolina", new[]
            {
                new Vector2(0.004f, 0f), new Vector2(0.07f, 0.004f), new Vector2(0.078f, 0.02f), new Vector2(0.078f, 0.06f), new Vector2(0.07f, 0.075f),
                new Vector2(0.04f, 0.082f), new Vector2(0.004f, 0.085f),
            }, 28, 0.06f, 14), signal, new Vector3(0f, capTop - 0.085f, 0f), Quaternion.Euler(0f, 0f, 15f), 1f, local: true);

            // 2. TV aerial on the roof near the front, on the camera half: a base dome and the creased mast on its own pivot.
            var aerialAt = new Vector3(hi.x - size.x * 0.14f, 0f, lo.z + size.z * 0.3f);
            aerialAt.y = ShellExtreme(shell, aerialAt, true, 0.3f, hi.y);
            var aerialBase = Pivot(group, "Antena", aerialAt, new Vector3(0f, 25f, 0f));
            S.Spawn(aerialBase, "Base", PlantMeshFactory.Lathe("Intro_BaseAntena", new[]
            {
                new Vector2(0.1f, 0f), new Vector2(0.095f, 0.03f), new Vector2(0.06f, 0.065f), new Vector2(0.02f, 0.075f),
            }, 22), trim, Vector3.zero, Quaternion.identity, 1f, local: true);
            var mast = Pivot(aerialBase, "Mastil", new Vector3(0f, 0.06f, 0f));
            var boomFrom = new Vector3(-0.03f, 0.52f, 0f);
            var boomTo = new Vector3(-0.55f, 0.56f, 0f);
            S.Spawn(mast, "Varilla", PlantMeshFactory.Tube("Intro_MastilAntena", new[]
            {
                Vector3.zero, new Vector3(0f, 0.25f, 0f), new Vector3(0f, 0.46f, 0f), boomFrom, new Vector3(-0.22f, 0.66f, 0f), new Vector3(-0.42f, 0.64f, 0f),
                boomTo, boomTo + new Vector3(-0.012f, -0.008f, 0f),
            }, new[] { 0.028f, 0.026f, 0.024f, 0.024f, 0.022f, 0.02f, 0.018f, 0.004f }, 10), trim, Vector3.zero, Quaternion.identity, 1f, local: true);
            // Fishbone elements across the drooping boom, turned 35° towards the side so they read in profile and in 3/4.
            var boomDir = (boomTo - boomFrom).normalized;
            var across = (Quaternion.AngleAxis(35f, boomDir) * Vector3.Cross(Vector3.back, boomDir)).normalized;
            var elements = new[] { (0.3f, 0.62f), (0.55f, 0.52f), (0.8f, 0.42f) };
            for (var i = 0; i < elements.Length; i++)
            {
                var (u, length) = elements[i];
                var centre = Vector3.Lerp(new Vector3(-0.22f, 0.66f, 0f), boomTo, u);
                var h = across * (length * 0.5f);
                S.Spawn(mast, "Elemento", PlantMeshFactory.Tube($"Intro_ElementoAntena{i}", new[] { centre - h, centre - h * 0.95f, centre + h * 0.95f, centre + h },
                    new[] { 0.004f, 0.02f, 0.02f, 0.004f }, 8), trim, Vector3.zero, Quaternion.identity, 1f, local: true);
            }

            // One element came loose and hangs from the boom tip by its wire.
            var hangAt = boomTo + new Vector3(0.02f, -0.26f, 0f);
            S.Spawn(mast, "Cable", PlantMeshFactory.Tube("Intro_CableAntena", new[] { boomTo, boomTo + new Vector3(0.01f, -0.13f, 0.01f), hangAt },
                new[] { 0.008f, 0.008f, 0.008f }, 6), trim, Vector3.zero, Quaternion.identity, 1f, local: true);
            var loose = new Vector3(0.9f, -0.3f, 0.3f).normalized * 0.2f;
            S.Spawn(mast, "ElementoSuelto", PlantMeshFactory.Tube("Intro_ElementoSuelto", new[] { hangAt - loose, hangAt - loose * 0.95f, hangAt + loose * 0.95f, hangAt + loose },
                new[] { 0.004f, 0.02f, 0.02f, 0.004f }, 8), trim, Vector3.zero, Quaternion.identity, 1f, local: true);
            // Orange safety pennant at the tip: a cone flattened into a triangle.
            var pennant = Pivot(mast, "Banderin", boomTo);
            pennant.localScale = new Vector3(1f, 1f, 0.15f);
            S.Spawn(pennant, "Tela", PlantMeshFactory.Tube("Intro_BanderinAntena", new[] { Vector3.zero, new Vector3(-0.12f, -0.03f, 0f), new Vector3(-0.26f, -0.07f, 0f) },
                new[] { 0.1f, 0.06f, 0.005f }, 12), signal, Vector3.zero, Quaternion.identity, 1f, local: true);

            return (fuelCap, mast, group);
        }

        /// <summary>
        /// Plano 1, the opening (v2, Bryan 2026-11-29): one low framing on the verge. Cotopaxi towers in the left third, the
        /// road is a leading diagonal to the right, the condor glides across the volcano... and the motorhome bursts in from
        /// behind the camera, honking, at full speed, zigzagging, grazes the lens and shoots off down the road.
        /// </summary>
        private static Cut OpeningShot()
        {
            var set = Group("Set_PlanoInicial");
            var ground = Hills(OpeningCamera.x, OpeningCamera.z);
            var cam = OpeningCamera + Vector3.up * ground;
            // Diagonal look: 20° east of north and a little up, so the summit fits and the road runs off to the right.
            var look = cam + new Vector3(Mathf.Sin(20f * Mathf.Deg2Rad), 0.17f, Mathf.Cos(20f * Mathf.Deg2Rad)) * 100f;
            var s1 = Shot("1", 8f, "PC a ras de cuneta: el Cotopaxi imponente y la carretera en diagonal",
                "Calma: el volcán, el páramo dorado, el cóndor planeando. De pronto la caravana irrumpe por detrás de la cámara pitando, a toda velocidad y zigzagueando, pasa rozando el objetivo (tapa de gasolina abierta con el tapón colgando, antena de TV doblada) y se aleja por la carretera. El cóndor se asusta y pierde dos plumas.",
                "Viento y música solemne; ¡HONK! y el motor que pasa rozando (Doppler); un petardeo al alejarse.",
                cam, look, 58f);
            // Only the páramo, the road and the volcano: the farmhouse, its cypresses and the trees near the road go for this cut.
            ClearBehind(s1, 400f);
            ClearFar(s1);
            Overlay(s1, IntroScreenKind.Fade, 0f, 0.057f, 1f, 0f, IntroEase.Out);
            // The wind of the van passing a metre away shakes the camera.
            CameraMove(s1, cam, look + new Vector3(3f, 0.8f, 0f), 58f, IntroEase.Out, 0.594f, 0.708f, 0.25f);
            // Then it drifts a little after the van as it shoots off down the road.
            CameraPan(s1, cam, look + new Vector3(3f, 0.8f, 0f), look + new Vector3(12f, 0.4f, -2f), cam, 58f, 0.708f, 1f);

            // The condor: glides majestically across the volcano; the honk makes it flinch, lose two feathers and flap off.
            Vector3 Bearing(float degrees, float distance, float height) =>
                cam + new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad)) * distance + Vector3.up * height;
            var (condor, wingL, wingR) = HeroCondor(set, Vector3.zero, 3.4f);
            Show(condor.gameObject, s1, 0.03f, 0.797f);
            // Starts already inside the left of the frame (the lens covers about ±46° around 20°): seen gliding for ~3.8 s.
            var glideFrom = Bearing(-14f, 14f, 4.4f);
            var glideTo = Bearing(16f, 14f, 5.4f);
            var heading = new Vector3(0f, -Mathf.Atan2(glideTo.z - glideFrom.z, glideTo.x - glideFrom.x) * Mathf.Rad2Deg, 0f);
            Move(condor, s1, glideFrom, glideTo, heading + new Vector3(0f, 0f, -4f), heading + new Vector3(0f, 0f, 3f), IntroEase.Linear, 0.03f, 0.545f);
            Turn(wingL, s1, new Vector3(-4f, 0f, 0f), new Vector3(2f, 0f, 0f), IntroEase.InOut, 0.03f, 0.545f);
            Turn(wingR, s1, new Vector3(4f, 0f, 0f), new Vector3(-2f, 0f, 0f), IntroEase.InOut, 0.03f, 0.545f);
            var jolt = glideTo + new Vector3(0f, 1.4f, 0f);
            Move(condor, s1, glideTo, jolt, heading + new Vector3(0f, 0f, 3f), heading + new Vector3(0f, 0f, 30f), IntroEase.OutBack, 0.545f, 0.594f);
            // Each take is snap-then-settle: a short first clip from rest, so the hold before the honk stays at rest.
            var stretch = new Vector3(0.8f, 1.35f, 1.2f);
            Squash(condor, s1, Vector3.one, stretch, IntroEase.Out, 0.545f, 0.552f);
            Squash(condor, s1, stretch, Vector3.one, IntroEase.OutBack, 0.552f, 0.61f);
            // The take (sketch v1, pose b): eyes pop to twice their size, lids flip back, comb stands up, beak drops open,
            // ruff puffs out.
            Squash(_condorEyes, s1, Vector3.one, Vector3.one * 1.9f, IntroEase.OutBack, 0.545f, 0.56f);
            Squash(_condorEyes, s1, Vector3.one * 1.9f, Vector3.one * 1.3f, IntroEase.InOut, 0.56f, 0.64f);
            foreach (var lid in _condorLids)
            {
                Turn(lid, s1, CondorLidRest, CondorLidOpen, IntroEase.OutBack, 0.545f, 0.56f);
                Turn(lid, s1, CondorLidOpen, CondorLidOpen, IntroEase.Linear, 0.56f, 0.797f);
            }

            var combUp = new Vector3(0.9f, 1.9f, 0.9f);
            Squash(_condorCrest, s1, Vector3.one, combUp, IntroEase.OutBack, 0.545f, 0.56f);
            Squash(_condorCrest, s1, combUp, new Vector3(1f, 1.5f, 1f), IntroEase.InOut, 0.56f, 0.797f);
            Turn(_condorJaw, s1, Vector3.zero, new Vector3(0f, 0f, -30f), IntroEase.OutBack, 0.545f, 0.56f);
            Turn(_condorJaw, s1, new Vector3(0f, 0f, -30f), new Vector3(0f, 0f, -20f), IntroEase.InOut, 0.56f, 0.797f);
            Squash(_condorRuff, s1, Vector3.one, Vector3.one * 1.3f, IntroEase.OutBack, 0.545f, 0.56f);
            Squash(_condorRuff, s1, Vector3.one * 1.3f, Vector3.one * 1.12f, IntroEase.InOut, 0.56f, 0.797f);
            // Two fingers of the right wing pop off with the honk: the gap shows in the clumsy flight.
            foreach (var finger in _condorLostFingers)
                Show(finger.gameObject, s1, 0f, 0.545f);
            Move(condor, s1, jolt, Bearing(30f, 20f, 13f), heading + new Vector3(0f, 0f, 30f), heading + new Vector3(0f, -25f, 8f), IntroEase.In, 0.594f, 0.797f, 0f, 0.5f);
            Wave(wingL, s1, new Vector3(-40f, 0f, 0f), new Vector3(30f, 0f, 0f), 9, 0.578f, 0.797f);
            Wave(wingR, s1, new Vector3(40f, 0f, 0f), new Vector3(-30f, 0f, 0f), 9, 0.578f, 0.797f);
            // The ending (Bryan): in the same wide shot, the two feathers drift down like falling leaves (side-to-side swings,
            // rocking as they go, slowing as they near the ground) and land on the asphalt close to the lens.
            var right = Vector3.Cross(Vector3.up, (look - cam).normalized).normalized;
            var quill = Paint("CondorPata", "#8C8498", "#5E5672");
            for (var f = 0; f < 2; f++)
            {
                var feather = Pivot(set, "PlumaCaida", Vector3.zero);
                // The condor's own feather shape (lathe drop along Z, flat in Y) with its quill on top.
                S.Spawn(feather, "Pluma", _condorFeather, _condorPlumage, new Vector3(0f, 0f, -0.42f), Quaternion.Euler(90f, 0f, 0f), 1f, local: true)
                    .transform.localScale = new Vector3(1.6f, 0.85f, 0.22f);
                S.Spawn(feather, "Raquis", PlantMeshFactory.Tube("Intro_CondorRaquis", new[] { new Vector3(0f, 0.012f, -0.42f), new Vector3(0f, 0.012f, 0.4f) },
                    new[] { 0.008f, 0.004f }, 6), quill, Vector3.zero, Quaternion.identity, 1f, local: true);
                var release = 0.545f + f * 0.015f;
                var landAt = 0.93f + f * 0.04f;
                Show(feather.gameObject, s1, release, 1f);
                var from = jolt + right * (f * 0.4f - 0.2f);
                var land = OnHills(Bearing(4f + f * 13f, 2.8f + f * 0.7f, 0f)) + Vector3.up * 0.02f;
                const int swings = 7;
                for (var k = 0; k < swings; k++)
                {
                    float U(int n) => n / (float)swings;
                    // Height falls a little faster at first, then floats; the sway shrinks near the ground.
                    Vector3 At(int n) => n == swings ? land : Vector3.Lerp(from, land, 1f - Mathf.Pow(1f - U(n), 1.3f)) +
                                                              right * ((n % 2 == 0 ? -1f : 1f) * 1.1f * (1f - U(n) * 0.6f));
                    var rockA = (k % 2 == 0 ? -38f : 38f) * (1f - U(k) * 0.5f);
                    var rockB = (k % 2 == 0 ? 38f : -38f) * (1f - U(k + 1) * 0.5f);
                    var yaw = 40f + f * 70f;
                    var lastRock = k == swings - 1 ? 0f : rockB;
                    var tiltB = k == swings - 1 ? 0f : -62f; // face to the lens while falling (edge-on it vanished), flat once on the asphalt
                    Move(feather, s1, At(k), At(k + 1), new Vector3(-62f, yaw + k * 9f, rockA), new Vector3(tiltB, yaw + (k + 1) * 9f, lastRock), IntroEase.InOut,
                        Mathf.Lerp(release, landAt, U(k)), Mathf.Lerp(release, landAt, U(k + 1)));
                }

                // Lands and settles flat with a tiny bounce.
                Squash(feather, s1, new Vector3(1.1f, 0.6f, 1.05f), Vector3.one, IntroEase.OutBack, landAt, Mathf.Min(1f, landAt + 0.03f));
            }

            // The motorhome: out of sight behind the camera, then bursts past it at full speed, zigzagging, and shoots off.
            var path = new (float t, float x, float z)[] { (0.545f, -284f, -0.6f), (0.594f, -266f, -2.2f), (0.691f, -252f, -2.0f), (0.756f, -232f, 0.6f), (0.87f, -205f, -1.2f), (1f, -172f, 0.8f) };
            Hold(_caravan, s1, R(path[0].x, 0f, path[0].z), NoTurn, 0f, path[0].t);
            for (var i = 0; i < path.Length - 1; i++)
            {
                var a = path[i];
                var b = path[i + 1];
                var yawA = i == 0 ? 0f : Mathf.Atan2(-(a.z - path[i - 1].z), a.x - path[i - 1].x) * Mathf.Rad2Deg * 0.7f;
                var yawB = Mathf.Atan2(-(b.z - a.z), b.x - a.x) * Mathf.Rad2Deg * 0.7f;
                // Linear: full speed, except the cartoon slow-in right at the lens (the 2nd segment covers 14 m, the others 18-33 m).
                Move(_caravan, s1, R(a.x, 0f, a.z), R(b.x, 0f, b.z), new Vector3(0f, yawA, 0f), new Vector3(0f, yawB, 0f), IntroEase.Linear, a.t, b.t);
            }

            Spin(s1, 14f);
            Word(s1, "HONK!", "#FF7A1A", new Vector2(0.2f, 0.32f), 0.529f, 0.626f, 1.15f, -10f);

            // The careless details, all swinging and flapping in the wind of its speed.
            var (fuelCap, aerial, details) = CarelessDetails();
            Wave(fuelCap, s1, new Vector3(0f, 0f, -55f), new Vector3(0f, 0f, -15f), 10, 0.529f, 1f);
            // The mast's parent already carries the 25° yaw; the wobble is only the tilt.
            Wave(aerial, s1, new Vector3(0f, 0f, -6f), new Vector3(0f, 0f, 8f), 10, 0.529f, 1f);

            // A backfire puff as it shoots off, stuck to the exhaust.
            var smoke = Mat("HumoEscape", "#E4E1EA");
            var puff = Pivot(_caravan, "PetardeoFinal", new Vector3(-3.3f, 0.45f, -0.7f));
            foreach (var (x, y, r) in new[] { (0f, 0f, 0.32f), (-0.28f, 0.12f, 0.24f), (-0.12f, 0.26f, 0.18f) })
                Prim(puff, "Bocanada", PrimitiveType.Sphere, new Vector3(x, y, 0f), Vector3.one * r, smoke);
            Show(puff.gameObject, s1, 0.838f, 0.959f);
            Squash(puff, s1, Vector3.one * 0.2f, Vector3.one * 1.6f, IntroEase.OutBack, 0.838f, 0.959f);
            Word(s1, "pof", "#5A5468", new Vector2(0.7f, 0.5f), 0.838f, 0.959f, 0.7f, 6f);

            _carelessDetails = new[] { details.gameObject };
            return s1;
        }

        private static GameObject[] _carelessDetails = System.Array.Empty<GameObject>();

        /// <summary>A second camera move inside a cut that starts from an explicit pose (CameraMove always starts from the
        /// cut's opening pose).</summary>
        private static void CameraPan(Cut cut, Vector3 position, Vector3 fromLook, Vector3 toLook, Vector3 toPosition, float fov, float from, float to)
        {
            var t = cut.Camera.transform;
            var fromEuler = Quaternion.LookRotation(fromLook - position, Vector3.up).eulerAngles;
            var toEuler = Unwrap(fromEuler, Quaternion.LookRotation(toLook - toPosition, Vector3.up).eulerAngles);
            var clip = MoveClip(t, "pose", cut, from, to, position, fromEuler);
            clip.FromPosition = position;
            clip.ToPosition = toPosition;
            clip.FromEuler = fromEuler;
            clip.ToEuler = toEuler;
            clip.Ease = IntroEase.InOut;
            clip.Lens = true;
            clip.FromFov = fov;
            clip.ToFov = fov;
            clip.FromDutch = clip.ToDutch = cut.Camera.Lens.Dutch;
            cut.EndPose = (toPosition, toLook);
        }
    }
}
