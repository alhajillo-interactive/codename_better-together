// V2 editor tool: the burrow's props, second pass (Bryan 2026-12-01, "mejorar los elementos que componen la sala"): the hearth's
// arch of carved stones and its mantel beam, a kit of hand-made vessels (jars, corked bottles, gourds, glowing spore jars), hewn
// shelves on root brackets, a tree-ring table with its teapot, and dressed hammocks. Door layout only (BurrowLayout.DoorExit):
// the tutorial scene keeps the first props. Visual only: every collider stays as it was.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    internal static partial class AlturasDressing
    {
        private static bool PropsV2 => BurrowLayout.DoorExit;
        private static Material _ceramicTerracotta, _ceramicOchre, _ceramicSage, _ceramicCream, _cork, _stoneArch, _stoneArchB, _stoneKey, _glassBottle, _blanket,
            _blanketB, _barkWarm;

        private static void PropMaterials()
        {
            _ceramicTerracotta ??= WarmMat("MadrigueraCeramicaTerracota", "#D2703F", "#7E3626");
            _ceramicOchre ??= WarmMat("MadrigueraCeramicaOcre", "#EDB24E", "#94562A");
            _ceramicSage ??= WarmMat("MadrigueraCeramicaSalvia", "#A8BA7E", "#5A6E42");
            _ceramicCream ??= WarmMat("MadrigueraCeramicaCrema", "#F6E6C4", "#A88C6A");
            _cork ??= WarmMat("MadrigueraCorcho", "#E0B07A", "#8E5E3A");
            // Light golden sandstone in two tones (grey read flat, dark brown merged with the clay), the keystone lightest.
            _stoneArch ??= WarmMat("MadrigueraDovela", "#FBE2AE", "#B67E52");
            _stoneArchB ??= WarmMat("MadrigueraDovelaB", "#F2CF92", "#A87046");
            _stoneKey ??= WarmMat("MadrigueraClave", "#FFF2CC", "#C49060");
            _glassBottle ??= GlowPlant("MadrigueraBotella", "#3E7A5A", "#9ADFA8", new Color(0.12f, 0.35f, 0.2f), 0.2f, 0.25f, 0.1f);
            _blanket ??= WarmMat("MadrigueraManta", "#E46A52", "#8E3A3A");
            _blanketB ??= WarmMat("MadrigueraMantaRaya", "#F4D79A", "#A2704A");
            _barkWarm ??= WarmMat("MadrigueraCortezaMesa", "#9A5E36", "#5A3222");
        }

        // ---------------- the hearth ----------------

        /// <summary>
        /// A low segmental arch of carved voussoirs over the fire mouth (its inner curve through the mouth's corners and 0.85 m at the
        /// crown, so it sits under the mantel), the keystone a little proud, and a thick hewn mantel beam on two root brackets.
        /// </summary>
        private static void HearthV2(Transform house, float a, float front)
        {
            PropMaterials();
            var frame = new GameObject("ArcoHogar").transform;
            frame.SetParent(house);
            frame.SetPositionAndRotation(BurrowLayout.At(front - 0.01f, a, 0f), Quaternion.Euler(0f, BurrowLayout.Outward(a) + 180f, 0f));
            // Circle through (+-half, mouth top) and (0, 0.85): centre below the floor, large radius, a flat arch.
            var half = BurrowLayout.FireMouthHalfWidth + 0.05f;
            const float crown = 0.85f;
            var cy = (crown * crown - half * half - BurrowLayout.FireMouthTop * BurrowLayout.FireMouthTop) / (2f * (crown - BurrowLayout.FireMouthTop));
            var radius = crown - cy;
            var spread = Mathf.Atan2(half, BurrowLayout.FireMouthTop - cy);
            const int stones = 9;
            for (var i = 0; i < stones; i++)
            {
                var t0 = -spread + 2f * spread * i / stones + 0.011f;
                var t1 = -spread + 2f * spread * (i + 1) / stones - 0.011f;
                var key = i == stones / 2;
                var thick = key ? 0.2f : 0.15f + 0.015f * Mathf.Sin(i * 2.3f);
                var outline = new List<Vector2>
                {
                    new(Mathf.Sin(t0) * radius, cy + Mathf.Cos(t0) * radius), new(Mathf.Sin(t1) * radius, cy + Mathf.Cos(t1) * radius),
                    new(Mathf.Sin(t1) * (radius + thick), cy + Mathf.Cos(t1) * (radius + thick)), new(Mathf.Sin(t0) * (radius + thick), cy + Mathf.Cos(t0) * (radius + thick)),
                };
                var stone = S.Spawn(frame, key ? "Clave" : "Dovela", Prism($"Madriguera_Dovela{i}", outline, key ? 0.17f : 0.13f + 0.02f * Mathf.Abs(Mathf.Sin(i * 1.7f)), 0.032f),
                    key ? _stoneKey : i % 2 == 0 ? _stoneArch : _stoneArchB, new Vector3(0f, 0f, key ? 0.02f : 0f), Quaternion.identity, 1f, local: true);
                BakeLight(stone);
            }

            // Two springer stones at the mouth's corners.
            foreach (var side in new[] { -1f, 1f })
            {
                var x = side * (half + 0.06f);
                var outline = new List<Vector2> { new(x - 0.09f, BurrowLayout.FireMouthTop - 0.2f), new(x + 0.09f, BurrowLayout.FireMouthTop - 0.2f), new(x + 0.1f, BurrowLayout.FireMouthTop + 0.04f), new(x - 0.1f, BurrowLayout.FireMouthTop + 0.04f) };
                BakeLight(S.Spawn(frame, "Salmer", Prism($"Madriguera_Salmer{(side < 0 ? "I" : "D")}", outline, 0.15f, 0.032f), _stoneArchB, Vector3.zero, Quaternion.identity, 1f, local: true));
            }

            // The mantel: a hewn beam (rounded, uneven) on two root brackets curling out of the clay.
            var length = BurrowLayout.ChimneyHalfWidth * 1.9f;
            var beam = S.Spawn(frame, "Repisa", Plaque("Madriguera_RepisaViga", length, 0.28f, 0.14f, 0.05f, 13), _inWood, new Vector3(0f, 1.04f, 0.11f),
                Quaternion.Euler(90f, 0f, 0f), 1f, local: true);
            BakeLight(beam);
            foreach (var side in new[] { -1f, 1f })
            {
                var x = side * length * 0.36f;
                S.Spawn(frame, "Mensula", PlantMeshFactory.Tube($"Madriguera_RepisaMensula{(side < 0 ? "I" : "D")}",
                    new[] { new Vector3(x, 0.72f, -0.01f), new Vector3(x, 0.86f, 0.06f), new Vector3(x + side * 0.02f, 0.98f, 0.14f), new Vector3(x, 1.02f, 0.2f) },
                    new[] { 0.045f, 0.04f, 0.035f, 0.03f }, 8), _inRoot, Vector3.zero, Quaternion.identity, 1f, local: true);
            }

            // Vessels on the mantel, from tall to squat (left to right), and a little candle mushroom.
            var kinds = new[] { Vessel.Bottle, Vessel.Jar, Vessel.Gourd, Vessel.Crock, Vessel.Bottle, Vessel.GlowJar };
            var mats = new[] { _glassBottle, _ceramicOchre, _ceramicSage, _ceramicTerracotta, _ceramicCream, _inJar };
            for (var k = 0; k < kinds.Length; k++)
            {
                var x = (k - (kinds.Length - 1) * 0.5f) * length * 0.155f;
                VesselAt(frame, kinds[k], frame.TransformPoint(new Vector3(x, 1.11f, 0.1f + (k % 2) * 0.03f)), 0.16f + 0.03f * Mathf.Sin(k * 1.9f), mats[k], k);
            }
        }

        // ---------------- vessels ----------------

        internal enum Vessel { Jar, Bottle, Gourd, Crock, GlowJar }

        /// <summary>A hand-made vessel standing at <paramref name="foot"/>, <paramref name="height"/> tall: wobbly lathe, cork or lid, twine.</summary>
        private static void VesselAt(Transform parent, Vessel kind, Vector3 foot, float height, Material body, int seed)
        {
            PropMaterials();
            var v = new GameObject($"Vasija{kind}").transform;
            v.SetParent(parent);
            v.SetPositionAndRotation(foot, Quaternion.Euler(Mathf.Sin(seed * 3.1f) * 3f, seed * 47f, Mathf.Cos(seed * 2.3f) * 3f));
            Vector2[] profile = kind switch
            {
                Vessel.Bottle => new Vector2[]
                {
                    new(0f, 0f), new(0.26f, 0.01f), new(0.3f, 0.08f), new(0.3f, 0.5f), new(0.24f, 0.6f), new(0.11f, 0.68f), new(0.09f, 0.86f), new(0.12f, 0.9f), new(0f, 0.9f),
                },
                Vessel.Gourd => new Vector2[]
                {
                    new(0f, 0f), new(0.24f, 0.02f), new(0.36f, 0.18f), new(0.32f, 0.38f), new(0.16f, 0.5f), new(0.22f, 0.64f), new(0.18f, 0.8f), new(0.07f, 0.88f), new(0f, 0.9f),
                },
                Vessel.Crock => new Vector2[]
                {
                    new(0f, 0f), new(0.36f, 0.01f), new(0.44f, 0.12f), new(0.46f, 0.42f), new(0.38f, 0.62f), new(0.4f, 0.68f), new(0.34f, 0.72f), new(0f, 0.72f),
                },
                Vessel.GlowJar => new Vector2[]
                {
                    new(0f, 0f), new(0.32f, 0.02f), new(0.36f, 0.4f), new(0.3f, 0.62f), new(0.32f, 0.7f), new(0f, 0.72f),
                },
                _ => new Vector2[]
                {
                    new(0f, 0f), new(0.32f, 0.02f), new(0.38f, 0.22f), new(0.36f, 0.52f), new(0.26f, 0.66f), new(0.3f, 0.72f), new(0.27f, 0.76f), new(0f, 0.76f),
                },
            };
            var top = profile[^1].y;
            var scale = height / top;
            S.Spawn(v, "Cuerpo", PlantMeshFactory.Lathe($"Madriguera_Vasija{kind}", profile, 18, 0.035f, 5), body, Vector3.zero, Quaternion.identity, scale, local: true);
            switch (kind)
            {
                case Vessel.Bottle:
                    // Cork and a twine collar.
                    S.Spawn(v, "Corcho", PlantMeshFactory.Lathe("Madriguera_Corcho", new[] { new Vector2(0f, 0f), new Vector2(0.075f, 0f), new Vector2(0.085f, 0.12f), new Vector2(0f, 0.13f) }, 10),
                        _cork, Vector3.up * top * scale * 0.95f, Quaternion.identity, scale, local: true);
                    S.Spawn(v, "Cordel", PlantMeshFactory.Lathe("Madriguera_Cordel", new[] { new Vector2(0.115f, 0f), new Vector2(0.12f, 0.02f), new Vector2(0.115f, 0.04f) }, 12),
                        _cork, Vector3.up * top * scale * 0.74f, Quaternion.identity, scale, local: true);
                    break;
                case Vessel.Jar:
                case Vessel.Crock:
                    // A lid with a knob.
                    var lidR = profile[^2].x;
                    S.Spawn(v, "Tapa", PlantMeshFactory.Lathe("Madriguera_TapaTarro", new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.9f, 0.18f), new Vector2(0.3f, 0.26f),
                        new Vector2(0.28f, 0.42f), new Vector2(0f, 0.46f) }, 14), kind == Vessel.Jar ? _cork : _ceramicCream, Vector3.up * top * scale, Quaternion.identity, lidR * scale * 1.05f, local: true);
                    break;
                case Vessel.Gourd:
                    S.Spawn(v, "Rabito", PlantMeshFactory.Tube("Madriguera_RabitoCalabaza", new[] { Vector3.zero, new Vector3(0.01f, 0.05f, 0f), new Vector3(0.035f, 0.08f, 0f) },
                        new[] { 0.012f, 0.009f, 0.006f }, 6), _inRoot, Vector3.up * top * scale * 0.97f, Quaternion.identity, 1f, local: true);
                    break;
                case Vessel.GlowJar:
                    // A cork, and spores glowing through the glass.
                    S.Spawn(v, "Corcho", PlantMeshFactory.Lathe("Madriguera_CorchoAncho", new[] { new Vector2(0f, 0f), new Vector2(0.3f, 0f), new Vector2(0.32f, 0.1f), new Vector2(0f, 0.11f) }, 12),
                        _cork, Vector3.up * top * scale * 0.97f, Quaternion.identity, scale, local: true);
                    break;
            }
        }

        // ---------------- shelves ----------------

        /// <summary>A hewn shelf on two root brackets, with vessels (or leaf books).</summary>
        private static void ShelfV2(Transform house, float angle, float height, bool books, int seed)
        {
            PropMaterials();
            var face = BurrowLayout.WallSurface(angle, height);
            var shelf = new GameObject("EstanteTallado").transform;
            shelf.SetParent(house);
            // Local +Z into the room, X along the wall, origin on the wall face at the shelf's top.
            shelf.SetPositionAndRotation(BurrowLayout.At(face + 0.02f, angle, height), Quaternion.Euler(0f, BurrowLayout.Outward(angle) + 180f, 0f));
            const float length = 0.62f;
            const float depth = 0.22f;
            BakeLight(S.Spawn(shelf, "Tabla", Plaque($"Madriguera_EstanteTabla{seed % 3}", length, depth, 0.045f, 0.035f, seed), _inWood, new Vector3(0f, -0.022f, depth * 0.5f),
                Quaternion.Euler(90f, 0f, 0f), 1f, local: true));
            foreach (var side in new[] { -1f, 1f })
            {
                var x = side * length * 0.33f;
                S.Spawn(shelf, "Mensula", PlantMeshFactory.Tube($"Madriguera_EstanteMensula{(side < 0 ? "I" : "D")}",
                    new[] { new Vector3(x, -0.24f, 0f), new Vector3(x, -0.15f, 0.05f), new Vector3(x + side * 0.015f, -0.07f, 0.12f), new Vector3(x, -0.045f, 0.17f) },
                    new[] { 0.03f, 0.028f, 0.024f, 0.02f }, 7), _inRoot, Vector3.zero, Quaternion.identity, 1f, local: true);
            }

            if (books)
            {
                for (var k = 0; k < 5; k++)
                {
                    var book = S.Spawn(shelf, "LibroHoja", _burrowPebble, new[] { _inBookGreen, _inBookCoral, _ceramicOchre, _inBookLilac, _inBookCoral }[k],
                        new Vector3(-0.2f + k * 0.075f, 0.08f, 0.11f), Quaternion.Euler(0f, 90f, (k - 2) * 5f + (k == 4 ? 20f : 0f)), 1f, local: true);
                    book.transform.localScale = new Vector3(0.05f, 0.3f - (k % 2) * 0.05f, 0.22f);
                }

                return;
            }

            var kinds = new[] { Vessel.Jar, Vessel.Bottle, Vessel.GlowJar, Vessel.Gourd };
            var mats = new[] { _ceramicTerracotta, _glassBottle, _inJar, _ceramicSage };
            for (var k = 0; k < 4; k++)
            {
                var i = (k + seed) % 4;
                VesselAt(shelf, kinds[i], shelf.TransformPoint(new Vector3(-0.22f + k * 0.145f, 0f, 0.11f + (k % 2) * 0.02f)), kinds[i] == Vessel.Bottle ? 0.2f : 0.13f + (k % 2) * 0.02f,
                    mats[i], seed * 5 + k);
            }
        }

        // ---------------- table ----------------

        /// <summary>A tree-ring table on a twisted root leg with three feet; acorn cups, a teapot and a candle mushroom.</summary>
        private static void TableV2(Transform house, Vector3 table, Mesh cup)
        {
            PropMaterials();
            var top = BurrowLayout.TableTop;
            var leg = new List<Vector3>();
            for (var i = 0; i <= 6; i++)
            {
                var t = i / 6f;
                leg.Add(new Vector3(Mathf.Sin(t * 5f) * 0.025f, t * (top - 0.04f), Mathf.Cos(t * 4f) * 0.02f));
            }

            S.Spawn(house, "MesaPie", PlantMeshFactory.Tube("Madriguera_MesaRaiz", leg, new[] { 0.11f, 0.08f, 0.07f, 0.065f, 0.07f, 0.09f, 0.12f }, 10), _inRoot, table, Quaternion.identity, 1f);
            for (var k = 0; k < 3; k++)
            {
                var a = k * 2.094f + 0.3f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                S.Spawn(house, "MesaRaizPie", PlantMeshFactory.Tube("Madriguera_MesaRaizPie", new[] { new Vector3(0f, 0.09f, 0f), new Vector3(0.09f, 0.04f, 0f), new Vector3(0.18f, 0.005f, 0f) },
                    new[] { 0.05f, 0.035f, 0.02f }, 7), _inRoot, table, Quaternion.LookRotation(Vector3.Cross(d, Vector3.up)) * Quaternion.Euler(0f, 90f, 0f), 1f);
            }

            var slice = Slice(house, "MesaTablero", 0.34f);
            slice.position = table + Vector3.up * (top - 0.035f);
            // The tree-ring slices elsewhere wear the cool bark of the doors; the table takes the room's warm root bark.
            var bark = slice.Find("Corteza");
            if (bark != null)
                bark.GetComponent<MeshRenderer>().sharedMaterial = _barkWarm;
            var c = table + Vector3.up * top;
            for (var i = 0; i < 3; i++)
            {
                var a = i * 2.1f + 0.4f;
                S.Spawn(house, "TazaBellota", cup, _inCup, c + new Vector3(Mathf.Cos(a) * 0.2f, 0f, Mathf.Sin(a) * 0.2f), Quaternion.identity, 0.07f);
            }

            // Teapot: a round crock with a spout and a looped root handle.
            var pot = new GameObject("Tetera").transform;
            pot.SetParent(house);
            pot.position = c + new Vector3(-0.03f, 0f, 0.02f);
            VesselAt(pot, Vessel.Crock, pot.position, 0.13f, _ceramicTerracotta, 3);
            S.Spawn(pot, "Pico", PlantMeshFactory.Tube("Madriguera_TeteraPico", new[] { new Vector3(0.05f, 0.05f, 0f), new Vector3(0.1f, 0.08f, 0f), new Vector3(0.13f, 0.12f, 0f) },
                new[] { 0.02f, 0.014f, 0.01f }, 7), _ceramicTerracotta, pot.position, Quaternion.identity, 1f);
            S.Spawn(pot, "Asa", PlantMeshFactory.Tube("Madriguera_TeteraAsa", new[] { new Vector3(-0.05f, 0.1f, 0f), new Vector3(-0.1f, 0.13f, 0f), new Vector3(-0.09f, 0.05f, 0f), new Vector3(-0.05f, 0.04f, 0f) },
                new[] { 0.01f, 0.01f, 0.01f, 0.01f }, 6), _inRoot, pot.position, Quaternion.identity, 1f);
            // A candle mushroom (warm, emissive) beside it.
            var candle = S.Spawn(house, "SetaVela", S._mushroomStem, S._capStem, c + new Vector3(0.12f, 0f, -0.1f), Quaternion.identity, 0.045f);
            S.Spawn(candle.transform, "Sombrero", S._mushroomCap, _burrowEmber, new Vector3(0f, 2.02f, 0f), Quaternion.identity, 1.1f, local: true);
        }

        // ---------------- hammocks ----------------

        /// <summary>Twisted rope ends from the pegs to the leaf, and a striped blanket hanging over the edge of the middle hammock.</summary>
        private static void HammockDressing(Transform house, Vector3 a, Vector3 b, Vector3 outward, int k)
        {
            PropMaterials();
            var along = (b - a).normalized;
            foreach (var (peg, dir) in new[] { (a, along), (b, -along) })
            {
                var spine = new List<Vector3>();
                for (var i = 0; i <= 6; i++)
                {
                    var t = i / 6f;
                    spine.Add(peg + dir * t * 0.16f - Vector3.up * t * 0.05f - outward * t * 0.04f + Vector3.Cross(dir, Vector3.up) * Mathf.Sin(t * 12f) * 0.006f);
                }

                S.Spawn(house, "Cuerda", PlantMeshFactory.Tube($"Madriguera_HamacaCuerda{k}{(dir == along ? "A" : "B")}",
                    spine.ConvertAll(p => p - BurrowLayout.Centre), S.Taper(spine.Count, 0.016f, 0.012f), 6), _cork, BurrowLayout.Centre, Quaternion.identity, 1f);
            }

            if (k != 1)
                return;
            // The blanket: woven cloth draped from the hollow over the front edge, with folds across it, two faces 1.5 cm apart
            // (it has a thickness and reads from both sides), stripes and a fringe at the hanging end.
            var hollow = Vector3.Lerp(a, b, 0.55f) - Vector3.up * 0.3f - outward * 0.3f;
            const int rows = 12;
            const int cols = 7;
            Vector3 Cloth(float u, float t)
            {
                var drop = Mathf.Max(0f, t - 0.5f) * 0.55f;
                var p = hollow - outward * (t * 0.3f) + Vector3.up * (Mathf.Sin(t * Mathf.PI * 0.75f) * 0.08f - drop);
                // Folds: waves across the cloth that deepen where it hangs.
                var fold = Mathf.Sin(u * Mathf.PI * 3f + t * 2f) * (0.008f + drop * 0.06f);
                return p + along * ((u - 0.5f) * 0.3f) + outward * fold;
            }

            foreach (var (stripe, material) in new[] { (0, _blanket), (1, _blanketB) })
            foreach (var side in new[] { 1f, -1f })
            {
                var cloth = new MeshBuilder();
                for (var i = 0; i <= rows; i++)
                for (var j = 0; j <= cols; j++)
                {
                    var t = i / (float)rows;
                    var u = j / (float)cols;
                    var p = Cloth(u, t) + Vector3.up * side * 0.0075f;
                    cloth.Add(p - BurrowLayout.Centre, new Vector2(u, t), Color.white);
                }

                for (var i = 0; i < rows; i++)
                {
                    // Bands of three rows: red, cream, red...
                    if ((i / 3) % 2 != stripe)
                        continue;
                    for (var j = 0; j < cols; j++)
                    {
                        var v0 = i * (cols + 1) + j;
                        if (side > 0f)
                            cloth.Quad(v0, v0 + 1, v0 + cols + 2, v0 + cols + 1);
                        else
                            cloth.Quad(v0, v0 + cols + 1, v0 + cols + 2, v0 + 1);
                    }
                }

                S.Spawn(house, "Manta", PlantMeshFactory.Save(cloth.ToMesh($"Madriguera_HamacaManta{stripe}{(side > 0f ? "A" : "B")}")), material, BurrowLayout.Centre,
                    Quaternion.identity, 1f).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // The fringe: short twisted threads along the hanging edge.
            for (var j = 0; j <= 8; j++)
            {
                var u = j / 8f;
                var p0 = Cloth(u, 1f);
                S.Spawn(house, "Fleco", PlantMeshFactory.Tube("Madriguera_MantaFleco", new[] { Vector3.zero, new Vector3(0.004f, -0.03f, 0f), new Vector3(0f, -0.055f, 0.004f) },
                    new[] { 0.006f, 0.005f, 0.004f }, 5), j % 2 == 0 ? _blanketB : _blanket, p0, Quaternion.Euler(0f, j * 40f, 0f), 1f);
            }
        }

        // ---------------- stations: bark trunks ----------------

        private static Material _barkTrunk;

        /// <summary>Bark furrow depth (0 on the plates, 1 at the bottom of a furrow) at (u around, v along): narrow wavy grooves.</summary>
        private static float BarkGroove(float u, float v)
        {
            // Vertical furrows that wander, broken into plates by short cross cracks.
            // Every term is periodic in u, so the pattern closes around the trunk without a seam.
            var turn = u * Mathf.PI * 2f;
            var wave = Mathf.Sin(turn * 9f + 1.6f * Mathf.Sin(v * 7f + 2.7f * Mathf.Sin(turn)));
            var furrow = Mathf.SmoothStep(0.45f, 1f, Mathf.Abs(wave));
            var plate = Mathf.Repeat(Mathf.Floor(u * 9f + 0.5f + 0.3f * Mathf.Sin(v * 7f)), 9f);
            var crack = Mathf.SmoothStep(0.82f, 1f, Mathf.Abs(Mathf.Sin(v * Mathf.PI * (5f + plate % 3f) + plate * 1.7f)));
            return Mathf.Max(furrow, crack * 0.7f);
        }

        /// <summary>Darker in the furrows, lighter on the plates (BakeLight motif on the trunk UVs).</summary>
        private static float BarkShade(Vector2 uv, int index, Vector3 world) => 1.18f - 0.62f * BarkGroove(uv.x, uv.y);

        /// <summary>
        /// A tree trunk along +Y (0..height): furrowed bark as real geometry, root buttresses at the foot (flare), a knot, and a cut
        /// top at <paramref name="height"/>. UV: u around, v along.
        /// </summary>
        private static Mesh BarkTrunk(string name, float radius, float height, float flare, int seed)
        {
            const int sides = 72;
            const int rows = 30;
            var builder = new MeshBuilder();
            for (var j = 0; j <= rows; j++)
            {
                var v = j / (float)rows;
                var y = v * height;
                for (var i = 0; i <= sides; i++)
                {
                    var u = i / (float)sides;
                    var a = u * Mathf.PI * 2f;
                    var r = radius * (1f - 0.11f * BarkGroove(u, v));
                    // Root buttresses: lobes that swell towards the floor.
                    var foot = Mathf.Clamp01(1f - y / Mathf.Max(0.01f, height * 0.35f));
                    r *= 1f + flare * foot * foot * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a * 5f + seed)), 2f) + flare * 0.25f * foot * foot;
                    // A knot.
                    var knot = new Vector2(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 40f + seed * 50f) / 40f, (v - 0.55f) * 5f);
                    r *= 1f + 0.08f * Mathf.Exp(-knot.sqrMagnitude * 3f);
                    // The cut top: a slightly rounded lip.
                    if (j == rows)
                        r *= 0.97f;
                    builder.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), new Vector2(u, v), Color.white);
                }
            }

            for (var j = 0; j < rows; j++)
            for (var i = 0; i < sides; i++)
            {
                var v0 = j * (sides + 1) + i;
                builder.Quad(v0, v0 + sides + 1, v0 + sides + 2, v0 + 1);
            }

            var mesh = builder.ToMesh(name);
            // Faces must point out of the trunk.
            var normals = mesh.normals;
            var probe = mesh.vertices[sides + 2];
            if (Vector3.Dot(normals[sides + 2], new Vector3(probe.x, 0f, probe.z)) < 0f)
            {
                var tris = mesh.triangles;
                for (var i = 0; i < tris.Length; i += 3)
                    (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
                mesh.triangles = tris;
                mesh.RecalculateNormals();
            }

            // Weld the seam's normals (u = 0 and u = 1 are the same column).
            var welded = mesh.normals;
            for (var j = 0; j <= rows; j++)
            {
                var first = j * (sides + 1);
                var n = (welded[first] + welded[first + sides]).normalized;
                welded[first] = welded[first + sides] = n;
            }

            mesh.normals = welded;
            return PlantMeshFactory.Save(mesh);
        }

        /// <summary>The cut face of a trunk: a ring disc and two growth rings, facing local +Y.</summary>
        private static void CutFace(Transform parent, Vector3 localCentre, Quaternion localRotation, float radius)
        {
            var face = new GameObject("Corte").transform;
            face.SetParent(parent, false);
            face.localPosition = localCentre;
            face.localRotation = localRotation;
            S.Spawn(face, "Madera", _burrowDisc, _burrowRings, Vector3.up * 0.002f, Quaternion.identity, radius, local: true);
            foreach (var ring in new[] { 0.7f, 0.45f, 0.22f })
            {
                var mesh = PlantMeshFactory.Lathe($"Madriguera_Anillo{Mathf.RoundToInt(ring * 100f)}", new[] { new Vector2(ring + 0.04f, 0f), new Vector2(ring, 0f) }, 28);
                S.Spawn(face, "Anillo", mesh, _burrowWood, Vector3.up * 0.004f, Quaternion.identity, radius, local: true);
            }
        }

        /// <summary>The practice stations dressed as real trunks: the log, the stool (0.85 m) and the stump (1.2 m).</summary>
        private static void StationsV2(Transform house)
        {
            PropMaterials();
            _barkTrunk ??= EarthPlant("MadrigueraTroncoCorteza", "#6A4028", "#A2683E");
            // Log 0.45 m (jump alone): a bark trunk lying along the wall, its two cut ends showing the rings.
            var r = BurrowLayout.Jump / 2f;
            var log = new GameObject("Tronco").transform;
            log.SetParent(house);
            log.SetPositionAndRotation(BurrowLayout.At(BurrowLayout.LogRadius, BurrowLayout.LogAngle, r),
                Quaternion.Euler(0f, BurrowLayout.Outward(BurrowLayout.LogAngle) + 90f, 0f) * Quaternion.Euler(90f, 0f, 0f));
            BakeLight(S.Spawn(log, "Corteza", BarkTrunk("Madriguera_TroncoCorteza", r - 0.005f, 1.3f, 0f, 2), _barkTrunk, new Vector3(0f, -0.65f, 0f),
                Quaternion.identity, 1f, local: true), BarkShade);
            CutFace(log, new Vector3(0f, 0.652f, 0f), Quaternion.identity, r - 0.02f);
            CutFace(log, new Vector3(0f, -0.652f, 0f), Quaternion.Euler(180f, 0f, 0f), r - 0.02f);

            // Stool 0.85 m (tower of two) and stump 1.2 m (boost): upright trunks, flared roots, cut tops.
            foreach (var (name, radius, height, angle, distance, seed) in new[]
                     {
                         ("Taburete", 0.45f, BurrowLayout.TowerOfTwo, BurrowLayout.StoolAngle, BurrowLayout.StoolRadius, 5),
                         ("Tocon", 0.42f, BurrowLayout.ShelfTop, BurrowLayout.StumpAngle, BurrowLayout.StumpRadius, 9),
                     })
            {
                var trunk = new GameObject(name).transform;
                trunk.SetParent(house);
                trunk.SetPositionAndRotation(BurrowLayout.At(distance, angle, 0f), Quaternion.Euler(0f, seed * 23f, 0f));
                BakeLight(S.Spawn(trunk, "Corteza", BarkTrunk($"Madriguera_{name}Corteza", radius, height, 0.5f, seed), _barkTrunk, Vector3.zero, Quaternion.identity, 1f,
                    local: true), BarkShade);
                CutFace(trunk, new Vector3(0f, height, 0f), Quaternion.identity, radius * 0.95f);
            }
        }

        // ---------------- meshes ----------------

        /// <summary>A convex outline (local XY) extruded along +Z from 0 to depth, its front face shrunk a little (a chamfered, carved edge).</summary>
        private static Mesh Prism(string name, List<Vector2> outline, float depth, float bevel)
        {
            var centre = Vector2.zero;
            foreach (var p in outline)
                centre += p;
            centre /= outline.Count;
            var vertices = new List<Vector3>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            var n = outline.Count;
            // Rings: back, front-before-bevel, front cap (shrunk).
            for (var ring = 0; ring < 3; ring++)
            {
                foreach (var p in outline)
                {
                    var q = ring == 2 ? Vector2.MoveTowards(p, centre, bevel) : p;
                    var z = ring == 0 ? 0f : ring == 1 ? depth - bevel : depth;
                    vertices.Add(new Vector3(q.x, q.y, z));
                    colours.Add(ring == 0 ? new Color(0.7f, 0.6f, 0.55f) : Color.white);
                }
            }

            for (var ring = 0; ring < 2; ring++)
            for (var i = 0; i < n; i++)
            {
                var a = ring * n + i;
                var b = ring * n + (i + 1) % n;
                triangles.AddRange(new[] { a, b, b + n, a, b + n, a + n });
            }

            var front = vertices.Count;
            vertices.Add(new Vector3(centre.x, centre.y, depth));
            colours.Add(Color.white);
            for (var i = 0; i < n; i++)
                triangles.AddRange(new[] { front, 2 * n + i, 2 * n + (i + 1) % n });
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            // Faces must point out: the front cap's normal along +Z.
            if (mesh.normals[front].z < 0f)
            {
                for (var i = 0; i < triangles.Count; i += 3)
                    (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
            }

            mesh.RecalculateBounds();
            return PlantMeshFactory.Save(mesh);
        }
    }
}
