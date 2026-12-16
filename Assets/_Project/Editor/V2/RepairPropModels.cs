// V2 editor tool: the final look of the car repair props (approved sketches in Docs/capturas/modelos-reparacion/, 2026-12-15).
// Visual only: every model is a collider-free "Modelo" child (Carryable takes it as the strain visual); the builder keeps the
// gameplay colliders exactly as they were. City props (engine, horn, oil can, tool box, bench, bins, crates) are bevelled panels
// built with CaravanCartoonBuilder.Kit; the gnomes' props (honeycomb, skep hive, pine cone, honey) are curves built with
// PlantMeshFactory.Lathe/Tube. Every material is LigneClaire with its own coloured shadow (StyleTestBuilder.Mat).
// Each model is baked into one mesh with one submesh per material; the named children are the pivots its gags animate.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = BetterTogether.EditorTools.V2.CaravanCartoonBuilder.Kit;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    internal static class RepairPropModels
    {
        private const string MeshFolder = "Assets/_Project/Models/V2/Reparacion";

        // name -> (light, shadow, grounded). Grounded materials keep the shader's ground gradient (they stand on the floor).
        private static readonly Dictionary<string, (string light, string shadow, bool grounded)> Colours = new()
        {
            // City (the camper's things): plastic white, signal orange, bluish steel, chrome, hazard yellow, pilot red.
            { "Blanco", ("#ECE9E3", "#A49DC6", false) },
            { "Naranja", ("#FF7A1A", "#C8452F", false) },
            { "Acero", ("#A9B2CC", "#6E6AA6", false) },
            { "Carter", ("#8C93B8", "#55508A", false) },
            { "Cromo", ("#D7DEEE", "#8A86B8", false) },
            { "CromoClaro", ("#F3F6FB", "#9C98C8", false) },
            { "Cobre", ("#E39A6E", "#A8475A", false) },
            { "Amarillo", ("#FFD23F", "#D9832E", false) },
            { "Tinta", ("#3B2A5C", "#2A2238", false) },
            { "Rojo", ("#E8463A", "#8E2A5A", false) },
            { "RojoOscuro", ("#B8324A", "#6A1F4A", false) },
            { "Peligro", ("#FFC21F", "#C8642E", false) },
            { "AceroSuelo", ("#A9B2CC", "#6E6AA6", true) },
            { "Contrachapado", ("#E2B884", "#9A6A8A", true) },
            { "Plastico", ("#B9B4D6", "#6E6AA6", true) },
            { "NaranjaSuelo", ("#FF7A1A", "#C8452F", true) },
            { "TintaSuelo", ("#3B2A5C", "#2A2238", true) },
            // Forest (the gnomes' things): honey, wax, straw, the cone's caramel scales, violet twig, mint needles.
            { "Miel", ("#FFB81F", "#E0642A", false) },
            { "Cera", ("#FFC94A", "#D98E48", false) },
            { "Operculo", ("#FFF0B8", "#D9A86A", false) },
            { "Paja", ("#F2B65E", "#B35E6E", true) },
            { "Escama", ("#E58A4E", "#8A3460", false) },
            { "EscamaBorde", ("#FFD29A", "#C0607A", false) },
            { "PinaCorazon", ("#7A3B52", "#4A2350", false) },
            { "Ramita", ("#7A5BB8", "#43307A", false) },
            { "Menta", ("#8FE08A", "#3E9A8C", false) },
            { "Abeja", ("#FFE45C", "#D9A62E", false) },
            { "Ala", ("#F4F0FF", "#A8A0D8", false) },
        };

        private static readonly Dictionary<string, Material> MaterialCache = new();

        private static Material Mt(string key)
        {
            if (MaterialCache.TryGetValue(key, out var cached) && cached != null)
                return cached;
            var (light, shadow, grounded) = Colours[key];
            var material = S.Mat("Rep_" + key, light, shadow);
            material.SetFloat("_GroundGradient", grounded ? 0.35f : 0f);
            EditorUtility.SetDirty(material);
            MaterialCache[key] = material;
            return material;
        }

        // ===================================================== City ======================================================

        /// <summary>The car engine (0.9 x 0.68 x 0.62 m collider): steel block, white "eco-turbo" cover with the camper's orange
        /// stripe, oversized air filter with a wing nut. Pivots: Modelo (base, squash), Polea, TapaFiltro/Mariposa, Tapon, Escape.</summary>
        public static Transform Engine(Transform item)
        {
            var root = Pivot(item, "Modelo", Vector3.zero);
            var body = new Model();

            SoftBox(body.K(Mt("Carter")), new Vector3(0f, 0.065f, 0f), new Vector3(0.8f, 0.13f, 0.54f), 0.03f);
            SoftBox(body.K(Mt("Acero")), new Vector3(0f, 0.28f, 0f), new Vector3(0.9f, 0.34f, 0.62f), 0.05f);
            foreach (var side in new[] { -1f, 1f })
            foreach (var y in new[] { 0.18f, 0.24f, 0.30f, 0.36f })
                SoftBox(body.K(Mt("Carter")), new Vector3(-0.08f, y, 0.312f * side), new Vector3(0.56f, 0.028f, 0.03f), 0.01f, Quaternion.identity, 8, 1);

            // Exhaust manifold: three fat copper pipes into a collector and one outlet sticking out (where the cough comes out).
            var copper = body.K(Mt("Cobre"));
            var collector = new Vector3(-0.12f, 0.16f, -0.37f);
            foreach (var x in new[] { -0.25f, -0.12f, 0.01f })
                copper.Tube(new[] { new Vector3(x, 0.40f, -0.29f), new Vector3(x, 0.40f, -0.36f), new Vector3((x + collector.x) * 0.5f, 0.27f, -0.385f), collector }, 0.032f, 10);
            copper.Tube(new[] { collector, new Vector3(-0.3f, 0.14f, -0.38f), new Vector3(-0.5f, 0.12f, -0.36f) }, 0.034f, 10);
            var flange = body.K(Mt("Cobre"));
            flange.Ring(new Vector3(-0.5f, 0.12f, -0.36f), Vector3.right, 0.036f, 0.016f, 14, 6);
            body.Add(Mt("Cobre"), Lathe("BolaColector", Ball(0.048f)), Matrix4x4.Translate(collector + Vector3.down * 0.048f));

            // Belt round the crank pulley (its own pivot) and the small one at the +x end.
            const float beltX = 0.475f;
            var crank = new Vector3(beltX, 0.27f, 0f);
            var small = new Vector3(beltX, 0.52f, 0f);
            var belt = new List<Vector3>();
            for (var i = 0; i <= 12; i++)
            {
                var a = Mathf.PI + i / 12f * Mathf.PI;
                belt.Add(crank + new Vector3(0f, Mathf.Sin(a) * 0.15f, Mathf.Cos(a) * 0.15f));
            }

            for (var i = 0; i <= 8; i++)
            {
                var a = i / 8f * Mathf.PI;
                belt.Add(small + new Vector3(0f, Mathf.Sin(a) * 0.075f, Mathf.Cos(a) * 0.075f));
            }

            belt.Add(belt[0]);
            body.K(Mt("Tinta")).Tube(belt, 0.018f, 6);
            var disc = Lathe("PoleaChica", Disc(0.065f, 0.04f));
            body.Add(Mt("Cromo"), disc, Matrix4x4.TRS(small + Vector3.left * 0.02f, Quaternion.Euler(0f, 0f, -90f), Vector3.one));
            body.Add(Mt("Naranja"), Lathe("BujeChico", Disc(0.022f, 0.06f)), Matrix4x4.TRS(small + Vector3.left * 0.03f, Quaternion.Euler(0f, 0f, -90f), Vector3.one));

            // White plastic cover with the camper's orange stripe and the lightning badge (the "eco-turbo" parody).
            SoftBox(body.K(Mt("Blanco")), new Vector3(0f, 0.53f, 0f), new Vector3(0.83f, 0.15f, 0.55f), 0.06f);
            SoftBox(body.K(Mt("Naranja")), new Vector3(0f, 0.525f, 0f), new Vector3(0.842f, 0.04f, 0.562f), 0.015f);
            var bolt = body.K(Mt("Amarillo"));
            SoftBox(bolt, new Vector3(0.1f, 0.585f, -0.282f), new Vector3(0.045f, 0.1f, 0.018f), 0.008f, Quaternion.Euler(0f, 0f, -22f), 8, 1);
            SoftBox(bolt, new Vector3(0.085f, 0.545f, -0.284f), new Vector3(0.09f, 0.026f, 0.018f), 0.007f, Quaternion.identity, 8, 1);
            SoftBox(bolt, new Vector3(0.07f, 0.5f, -0.282f), new Vector3(0.045f, 0.1f, 0.018f), 0.008f, Quaternion.Euler(0f, 0f, -22f), 8, 1);
            var boltHead = Lathe("Perno", Disc(0.024f, 0.022f));
            foreach (var (x, z) in new[] { (-0.36f, -0.2f), (0.36f, -0.2f), (-0.36f, 0.2f), (0.36f, 0.2f) })
                body.Add(Mt("Cromo"), boltHead, Matrix4x4.Translate(new Vector3(x, 0.6f, z)));

            // Yellow filler cap (the honey goes in here) and the winch's lifting eye.
            var capAt = new Vector3(-0.3f, 0.6f, -0.14f);
            body.Add(Mt("Amarillo"), Lathe("Tapon", Disc(0.055f, 0.055f)), Matrix4x4.Translate(capAt));
            body.Add(Mt("Amarillo"), Lathe("TaponAsa", Disc(0.02f, 0.085f)), Matrix4x4.Translate(capAt));
            SoftBox(body.K(Mt("Cromo")), new Vector3(0.28f, 0.62f, 0.13f), new Vector3(0.05f, 0.04f, 0.04f), 0.01f, Quaternion.identity, 8, 1);
            body.K(Mt("Cromo")).Ring(new Vector3(0.28f, 0.68f, 0.13f), Vector3.forward, 0.045f, 0.014f, 18, 6);

            // Air filter drum (the lid is its own pivot).
            body.Add(Mt("Cromo"), Lathe("Filtro", Disc(0.27f, 0.1f)), Matrix4x4.Translate(new Vector3(0f, 0.58f, 0f)));
            body.Bake(root, "Motor_Cuerpo", Vector3.zero);

            var pulley = new Model();
            pulley.Add(Mt("Cromo"), Lathe("PoleaGrande", Disc(0.14f, 0.04f)), Matrix4x4.TRS(Vector3.left * 0.02f, Quaternion.Euler(0f, 0f, -90f), Vector3.one));
            pulley.Add(Mt("Naranja"), Lathe("BujeGrande", Disc(0.045f, 0.06f)), Matrix4x4.TRS(Vector3.left * 0.03f, Quaternion.Euler(0f, 0f, -90f), Vector3.one));
            SoftBox(pulley.K(Mt("Tinta")), new Vector3(0.024f, 0f, 0f), new Vector3(0.012f, 0.24f, 0.03f), 0.005f, Quaternion.identity, 8, 1);
            SoftBox(pulley.K(Mt("Tinta")), new Vector3(0.024f, 0f, 0f), new Vector3(0.012f, 0.03f, 0.24f), 0.005f, Quaternion.identity, 8, 1);
            pulley.Bake(root, "Polea", crank);

            var lidPivot = new Vector3(0f, 0.68f, 0f);
            var lid = new Model();
            lid.Add(Mt("CromoClaro"), Lathe("TapaFiltro", new[]
            {
                new Vector2(0f, 0f), new Vector2(0.3f, 0f), new Vector2(0.305f, 0.012f), new Vector2(0.29f, 0.022f), new Vector2(0.2f, 0.04f), new Vector2(0f, 0.048f),
            }), Matrix4x4.identity);
            var lidT = lid.Bake(root, "TapaFiltro", lidPivot);
            var nut = new Model();
            nut.Add(Mt("Cromo"), Lathe("MariposaPoste", Disc(0.018f, 0.06f)), Matrix4x4.identity);
            foreach (var side in new[] { -1f, 1f })
                SoftBox(nut.K(Mt("Cromo")), new Vector3(0.045f * side, 0.045f, 0f), new Vector3(0.07f, 0.045f, 0.014f), 0.012f, Quaternion.Euler(0f, 0f, 22f * side), 12, 2);
            nut.Bake(lidT, "Mariposa", new Vector3(0f, 0.04f, 0f));

            Pivot(root, "Tapon", capAt + Vector3.up * 0.06f);
            Pivot(root, "Escape", new Vector3(-0.52f, 0.12f, -0.36f));
            return root;
        }

        /// <summary>The open hood on the car (look only, no colliders): a shallow engine bay on the flat hood (dark floor, white
        /// side and front walls with a rubber seal; the windshield closes it at the back), the lid hinged at the nose and
        /// swung up past upright (front-hinged, so it never meets the windshield or the engine) with the camper's orange
        /// stripes, and the chrome check rod. Car-local measures: the hood spans x back..front at height top.
        /// Pivots: CapoAbierto/Tapa (rotate about z: 0 = closed).</summary>
        public static Transform OpenHood(Transform car, float back, float front, float top, float halfWidth, float openDegrees)
        {
            const float wall = 0.12f, sink = 0.05f, skin = 0.04f, inset = 0.06f;
            var root = new GameObject("CapoAbierto").transform;
            root.SetParent(car, false);
            root.gameObject.layer = car.gameObject.layer;
            var bayFront = front - inset;
            var length = bayFront - back;
            var mid = (back + bayFront) * 0.5f;
            var wallY = top + (wall - sink) * 0.5f;

            var bay = new Model();
            SoftBox(bay.K(Mt("Tinta")), new Vector3(mid, top + 0.006f, 0f), new Vector3(length, 0.012f, halfWidth * 2f), 0.004f, Quaternion.identity, 12, 1);
            foreach (var side in new[] { -1f, 1f })
            {
                SoftBox(bay.K(Mt("Blanco")), new Vector3(mid, wallY, side * halfWidth), new Vector3(length, wall + sink, skin), 0.012f, Quaternion.identity, 12, 1);
                SoftBox(bay.K(Mt("Tinta")), new Vector3(mid, top + wall + 0.006f, side * halfWidth), new Vector3(length, 0.014f, skin + 0.012f), 0.005f, Quaternion.identity, 8, 1);
            }

            SoftBox(bay.K(Mt("Blanco")), new Vector3(bayFront, wallY, 0f), new Vector3(skin, wall + sink, halfWidth * 2f + skin), 0.012f, Quaternion.identity, 12, 1);
            SoftBox(bay.K(Mt("Tinta")), new Vector3(bayFront, top + wall + 0.006f, 0f), new Vector3(skin + 0.012f, 0.014f, halfWidth * 2f + skin), 0.005f, Quaternion.identity, 8, 1);
            bay.Bake(root, "Hueco", Vector3.zero);

            // The lid, built closed along -x from its hinge at the nose, then swung up (negative z turns its back edge up).
            var lidLength = front - back;
            var lidWidth = halfWidth * 2f + 0.1f;
            var lid = new Model();
            SoftBox(lid.K(Mt("Blanco")), new Vector3(-lidLength * 0.5f, skin * 0.5f, 0f), new Vector3(lidLength, skin, lidWidth), 0.018f);
            SoftBox(lid.K(Mt("Carter")), new Vector3(-lidLength * 0.5f, -0.002f, 0f), new Vector3(lidLength - 0.12f, 0.008f, lidWidth - 0.12f), 0.003f, Quaternion.identity, 12, 1);
            foreach (var z in new[] { -0.26f, 0.26f })
                SoftBox(lid.K(Mt("Naranja")), new Vector3(-lidLength * 0.5f, skin + 0.002f, z), new Vector3(lidLength - 0.04f, 0.008f, 0.09f), 0.003f, Quaternion.identity, 8, 1);
            var hinge = new Vector3(bayFront, top + wall, 0f);
            var turn = Quaternion.Euler(0f, 0f, -openDegrees);
            var lidT = lid.Bake(root, "Tapa", hinge);
            lidT.localRotation = turn;

            // Check rod from the bay's side rim, behind the hinge, to the lid's underside a third of the way up.
            var rodZ = halfWidth - 0.06f;
            var rodFoot = new Vector3(bayFront - length * 0.35f, top + wall, rodZ);
            var lidPoint = hinge + turn * new Vector3(-lidLength * 0.35f, -0.01f, 0f) + Vector3.forward * rodZ;
            var rod = new Model();
            rod.K(Mt("Cromo")).Tube(new[] { rodFoot, lidPoint }, 0.012f, 6);
            rod.Bake(root, "Varilla", Vector3.zero);
            return root;
        }

        /// <summary>The visible horn on the car: two truck trumpets on the roof (trumpets along the car's +x) and, beside the door,
        /// a pull cord from a wall eyelet down to an orange knob. Pivots: Trompeta1, Trompeta2 (stretch along x), Cordon (at the
        /// eyelet: scale y to stretch it), Cordon/Pomo (the knob a gnome hangs from).</summary>
        public static Transform Horn(Transform car, Vector3 roofLocal, Vector3 eyeletLocal, float knobHeight)
        {
            var root = new GameObject("Claxon").transform;
            root.SetParent(car, false);
            root.gameObject.layer = car.gameObject.layer;

            var mount = new Model();
            SoftBox(mount.K(Mt("Acero")), new Vector3(0f, 0.05f, 0f), new Vector3(0.2f, 0.1f, 0.16f), 0.02f);
            SoftBox(mount.K(Mt("Acero")), new Vector3(0.03f, 0.17f, 0f), new Vector3(0.28f, 0.15f, 0.36f), 0.035f);
            mount.Bake(root, "SoporteClaxon", roofLocal);

            var trumpet = Lathe("Trompeta", new[]
            {
                new Vector2(0f, -0.02f), new Vector2(0.035f, -0.02f), new Vector2(0.035f, 0.04f), new Vector2(0.03f, 0.08f), new Vector2(0.032f, 0.28f),
                new Vector2(0.045f, 0.38f), new Vector2(0.075f, 0.45f), new Vector2(0.115f, 0.49f), new Vector2(0.125f, 0.5f), new Vector2(0.12f, 0.505f),
            });
            // Decreasing radius: the cone faces the mouth.
            var bell = Lathe("TrompetaBoca", new[] { new Vector2(0.118f, 0.503f), new Vector2(0.06f, 0.485f), new Vector2(0f, 0.47f) });
            var along = Quaternion.Euler(0f, 0f, -90f);
            foreach (var (name, at, size) in new[] { ("Trompeta1", new Vector3(0.0f, 0.3f, 0.09f), 1.7f), ("Trompeta2", new Vector3(0.03f, 0.17f, -0.11f), 1.25f) })
            {
                var t = new Model();
                t.Add(Mt("Cromo"), trumpet, Matrix4x4.TRS(Vector3.zero, along, Vector3.one * size));
                t.Add(Mt("Naranja"), bell, Matrix4x4.TRS(Vector3.zero, along, Vector3.one * size));
                t.Bake(root, name, roofLocal + at);
            }

            // The pull cord hangs on the car's side (-z) beside the door; its tube runs down the cord pivot's -y.
            var length = Mathf.Max(0.3f, eyeletLocal.y - knobHeight);
            var eyelet = new Model();
            SoftBox(eyelet.K(Mt("Acero")), new Vector3(0f, 0f, 0.015f), new Vector3(0.08f, 0.08f, 0.03f), 0.01f, Quaternion.identity, 12, 1);
            eyelet.K(Mt("Cromo")).Ring(new Vector3(0f, -0.03f, -0.02f), Vector3.right, 0.025f, 0.008f, 12, 5);
            eyelet.Bake(root, "Argolla", eyeletLocal);
            var cord = new Model();
            cord.K(Mt("Tinta")).Tube(new[] { new Vector3(0f, -0.03f, -0.04f), new Vector3(0f, -length * 0.5f, -0.045f), new Vector3(0f, -length, -0.045f) }, 0.011f, 6);
            var cordT = cord.Bake(root, "Cordon", eyeletLocal);
            var knob = new Model();
            knob.Add(Mt("Naranja"), Lathe("Pomo", Ball(0.055f)), Matrix4x4.Translate(new Vector3(0f, -0.11f, 0f)));
            knob.Bake(cordT, "Pomo", new Vector3(0f, -length, -0.045f));
            return root;
        }

        /// <summary>Red pilot jerrycan (0.36 x 0.48 m collider): embossed X, carry handle, yellow cap and flexible spout, oil drop.</summary>
        public static Transform OilCan(Transform item)
        {
            var root = Pivot(item, "Modelo", Vector3.zero);
            var m = new Model();
            SoftBox(m.K(Mt("Rojo")), new Vector3(0f, 0.2f, 0f), new Vector3(0.32f, 0.4f, 0.18f), 0.035f);
            foreach (var side in new[] { -1f, 1f })
            foreach (var angle in new[] { 50f, -50f })
                SoftBox(m.K(Mt("RojoOscuro")), new Vector3(0f, 0.2f, 0.088f * side), new Vector3(0.36f, 0.03f, 0.016f), 0.007f, Quaternion.Euler(0f, 0f, angle), 8, 1);
            m.K(Mt("Rojo")).Tube(new[] { new Vector3(-0.13f, 0.39f, 0f), new Vector3(-0.12f, 0.455f, 0f), new Vector3(0.0f, 0.455f, 0f), new Vector3(0.02f, 0.39f, 0f) }, 0.02f, 8);
            m.Add(Mt("Amarillo"), Lathe("BidonTapon", Disc(0.04f, 0.04f)), Matrix4x4.Translate(new Vector3(0.11f, 0.39f, 0f)));
            m.K(Mt("Amarillo")).Tube(new[] { new Vector3(0.11f, 0.42f, 0f), new Vector3(0.115f, 0.46f, 0f), new Vector3(0.15f, 0.49f, 0f), new Vector3(0.19f, 0.49f, 0f) }, 0.014f, 8);
            var drop = Lathe("GotaAceite", new[]
            {
                new Vector2(0f, 0f), new Vector2(0.032f, 0.012f), new Vector2(0.038f, 0.035f), new Vector2(0.026f, 0.058f), new Vector2(0.01f, 0.074f), new Vector2(0f, 0.082f),
            });
            foreach (var side in new[] { -1f, 1f })
                m.Add(Mt("Amarillo"), drop, Matrix4x4.TRS(new Vector3(0f, 0.16f, 0.093f * side), Quaternion.identity, new Vector3(1f, 1f, 0.22f)));
            m.Bake(root, "Bidon", Vector3.zero);
            return root;
        }

        /// <summary>Hazard-yellow tool box (0.56 x 0.4 x 0.3 m collider) with aubergine stripes, chrome handle and latches, and an
        /// oversized wrench sticking out (the icon you look for).</summary>
        public static Transform ToolBox(Transform item)
        {
            var root = Pivot(item, "Modelo", Vector3.zero);
            var m = new Model();
            SoftBox(m.K(Mt("Peligro")), new Vector3(0f, 0.12f, 0f), new Vector3(0.54f, 0.24f, 0.28f), 0.03f);
            SoftBox(m.K(Mt("Tinta")), new Vector3(0f, 0.243f, 0f), new Vector3(0.53f, 0.014f, 0.27f), 0.004f, Quaternion.identity, 12, 1);
            SoftBox(m.K(Mt("Peligro")), new Vector3(0f, 0.275f, 0f), new Vector3(0.52f, 0.065f, 0.26f), 0.028f);
            foreach (var side in new[] { -1f, 1f })
            {
                for (var i = 0; i < 5; i++)
                    SoftBox(m.K(Mt("Tinta")), new Vector3(-0.18f + i * 0.09f, 0.11f, 0.141f * side), new Vector3(0.028f, 0.13f, 0.012f), 0.005f, Quaternion.Euler(0f, 0f, 30f), 8, 1);
                SoftBox(m.K(Mt("Cromo")), new Vector3(0.18f * side, 0.245f, -0.145f), new Vector3(0.05f, 0.05f, 0.016f), 0.006f, Quaternion.identity, 8, 1);
            }

            m.K(Mt("Cromo")).Tube(new[] { new Vector3(-0.12f, 0.3f, 0f), new Vector3(-0.12f, 0.36f, 0f), new Vector3(0.12f, 0.36f, 0f), new Vector3(0.12f, 0.3f, 0f) }, 0.016f, 8);
            // The wrench leans out of the lid: shaft along its local y, open jaw at the top.
            var tilt = Quaternion.Euler(0f, 0f, -30f);
            var shaftCentre = new Vector3(0.15f, 0.33f, 0.07f);
            SoftBox(m.K(Mt("Cromo")), shaftCentre, new Vector3(0.036f, 0.2f, 0.016f), 0.008f, tilt, 8, 1);
            var head = shaftCentre + tilt * new Vector3(0f, 0.13f, 0f);
            m.K(Mt("Cromo"), Matrix4x4.TRS(head, tilt, Vector3.one)).Arch(Vector3.zero, 0.035f, 0.014f, 0.009f, 135f, 405f, 12);
            m.Bake(root, "Caja", Vector3.zero);
            return root;
        }

        /// <summary>City folding work bench over the existing colliders (top 1.9 x 0.9 m at 0.86 m): plywood top, steel X legs
        /// at each end, an orange vise on the far edge.</summary>
        public static Transform Bench(Transform bench)
        {
            var root = Pivot(bench, "Modelo", Vector3.zero);
            var m = new Model();
            SoftBox(m.K(Mt("Contrachapado")), new Vector3(0f, 0.86f, 0f), new Vector3(1.9f, 0.08f, 0.9f), 0.025f);
            var steel = m.K(Mt("AceroSuelo"));
            foreach (var x in new[] { -0.85f, 0.85f })
            {
                steel.Tube(new[] { new Vector3(x, 0.03f, -0.38f), new Vector3(x, 0.82f, 0.38f) }, 0.025f, 8);
                steel.Tube(new[] { new Vector3(x, 0.03f, 0.38f), new Vector3(x, 0.82f, -0.38f) }, 0.025f, 8);
                foreach (var z in new[] { -0.38f, 0.38f })
                    SoftBox(m.K(Mt("TintaSuelo")), new Vector3(x, 0.015f, z), new Vector3(0.1f, 0.03f, 0.08f), 0.008f, Quaternion.identity, 8, 1);
            }

            m.K(Mt("AceroSuelo")).Tube(new[] { new Vector3(-0.85f, 0.425f, 0f), new Vector3(0.85f, 0.425f, 0f) }, 0.02f, 8);
            // Vise on the far edge (the camper works from +z).
            SoftBox(m.K(Mt("NaranjaSuelo")), new Vector3(0.72f, 0.95f, -0.38f), new Vector3(0.18f, 0.1f, 0.1f), 0.02f);
            SoftBox(m.K(Mt("NaranjaSuelo")), new Vector3(0.72f, 0.95f, -0.5f), new Vector3(0.18f, 0.1f, 0.05f), 0.015f);
            m.K(Mt("AceroSuelo")).Tube(new[] { new Vector3(0.72f, 0.94f, -0.45f), new Vector3(0.72f, 0.94f, -0.6f) }, 0.012f, 6);
            m.K(Mt("AceroSuelo")).Tube(new[] { new Vector3(0.64f, 0.94f, -0.6f), new Vector3(0.8f, 0.94f, -0.6f) }, 0.01f, 6);
            m.Bake(root, "Banco", Vector3.zero);
            return root;
        }

        /// <summary>A tipped-over plastic storage bin (open towards -x, like the old crate) with its orange lid on the ground.</summary>
        public static Transform HidingBin(Transform at)
        {
            var root = Pivot(at, "Modelo", Vector3.zero);
            var m = new Model();
            var plastic = m.K(Mt("Plastico"));
            SoftBox(plastic, new Vector3(0f, 0.015f, 0f), new Vector3(0.62f, 0.03f, 0.46f), 0.012f, Quaternion.identity, 12, 1);
            SoftBox(plastic, new Vector3(0f, 0.385f, 0f), new Vector3(0.62f, 0.03f, 0.46f), 0.012f, Quaternion.identity, 12, 1);
            foreach (var z in new[] { -0.215f, 0.215f })
                SoftBox(plastic, new Vector3(0f, 0.2f, z), new Vector3(0.62f, 0.4f, 0.03f), 0.012f, Quaternion.identity, 12, 1);
            SoftBox(plastic, new Vector3(0.295f, 0.2f, 0f), new Vector3(0.03f, 0.4f, 0.46f), 0.012f, Quaternion.identity, 12, 1);
            // Dark inside, so the open mouth reads as a hole.
            SoftBox(m.K(Mt("TintaSuelo")), new Vector3(0.275f, 0.2f, 0f), new Vector3(0.012f, 0.34f, 0.4f), 0.004f, Quaternion.identity, 8, 1);
            SoftBox(m.K(Mt("TintaSuelo")), new Vector3(0f, 0.034f, 0f), new Vector3(0.56f, 0.008f, 0.4f), 0.003f, Quaternion.identity, 8, 1);
            // Lip round the open mouth.
            SoftBox(plastic, new Vector3(-0.3f, 0.015f, 0f), new Vector3(0.05f, 0.04f, 0.5f), 0.012f, Quaternion.identity, 8, 1);
            SoftBox(plastic, new Vector3(-0.3f, 0.39f, 0f), new Vector3(0.05f, 0.04f, 0.5f), 0.012f, Quaternion.identity, 8, 1);
            foreach (var z in new[] { -0.235f, 0.235f })
                SoftBox(plastic, new Vector3(-0.3f, 0.2f, z), new Vector3(0.05f, 0.4f, 0.04f), 0.012f, Quaternion.identity, 8, 1);
            SoftBox(m.K(Mt("NaranjaSuelo")), new Vector3(0.05f, 0.018f, 0.5f), new Vector3(0.44f, 0.035f, 0.52f), 0.015f, Quaternion.Euler(0f, 18f, 0f), 12, 1);
            m.Bake(root, "Cubo", Vector3.zero);
            return root;
        }

        /// <summary>The exhaust step (collider 1.2 x 0.3 x 1.2 m): four orange plastic drink crates with see-through bar sides.</summary>
        public static Transform CrateStep(Transform step, Vector3 size)
        {
            var root = Pivot(step, "Modelo", Vector3.zero);
            var m = new Model();
            var k = m.K(Mt("NaranjaSuelo"));
            var half = new Vector2(size.x * 0.25f, size.z * 0.25f);
            var crate = new Vector3(size.x * 0.5f - 0.02f, size.y, size.z * 0.5f - 0.02f);
            var seed = 0;
            foreach (var cx in new[] { -half.x, half.x })
            foreach (var cz in new[] { -half.y, half.y })
            {
                var turn = Quaternion.Euler(0f, (seed++ % 2 == 0 ? 2f : -2.5f), 0f);
                var c = new Vector3(cx, 0f, cz);
                SoftBox(k, c + Vector3.up * 0.015f, new Vector3(crate.x - 0.02f, 0.03f, crate.z - 0.02f), 0.01f, turn, 8, 1);
                foreach (var face in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                {
                    var outward = turn * face;
                    var along = turn * Vector3.Cross(Vector3.up, face);
                    var halfDepth = Mathf.Abs(face.x) > 0.5f ? crate.x * 0.5f : crate.z * 0.5f;
                    var halfWidth = Mathf.Abs(face.x) > 0.5f ? crate.z * 0.5f : crate.x * 0.5f;
                    var faceCentre = c + outward * (halfDepth - 0.02f);
                    var rot = Quaternion.LookRotation(outward, Vector3.up);
                    SoftBox(k, faceCentre + Vector3.up * (crate.y - 0.025f), new Vector3(halfWidth * 2f, 0.05f, 0.04f), 0.012f, rot, 8, 1);
                    SoftBox(k, faceCentre + Vector3.up * 0.05f, new Vector3(halfWidth * 2f, 0.06f, 0.04f), 0.012f, rot, 8, 1);
                    for (var i = 0; i < 5; i++)
                    {
                        var u = -halfWidth + 0.02f + i * (halfWidth * 2f - 0.04f) / 4f;
                        SoftBox(k, faceCentre + along * u + Vector3.up * (crate.y * 0.5f + 0.02f), new Vector3(0.035f, crate.y - 0.08f, 0.035f), 0.01f, rot, 8, 1);
                    }
                }
            }

            m.Bake(root, "Cajas", Vector3.zero);
            return root;
        }

        // ==================================================== Forest =====================================================

        /// <summary>A real honeycomb chunk (0.3 x 0.34 x 0.3 m collider): a wax slab of hexagonal cells full of golden honey on
        /// both faces, a few capped cells, drips. Pivots: Modelo (base), Gotas (the drips, to stretch).</summary>
        public static Transform Honeycomb(Transform item)
        {
            var root = Pivot(item, "Modelo", Vector3.zero);
            var m = new Model();
            var centre = new Vector3(0f, 0.185f, 0f);
            const float rx = 0.12f, ry = 0.13f, thick = 0.032f;
            var outline = CombOutline(rx, ry, 30);

            // Honey core (the cell bottoms) and a rounded wax rim round its edge.
            m.K(Mt("Miel")).Sweep(new[] { centre + Vector3.back * thick, centre + Vector3.forward * thick }, Vector3.right, Vector3.up,
                new[] { outline, outline }, false, true, true);
            var rim = new List<Vector3>();
            foreach (var p in outline)
                rim.Add(centre + new Vector3(p.x, p.y, 0f));
            rim.Add(rim[0]);
            m.K(Mt("Cera")).Tube(rim, thick + 0.004f, 8);

            // Hexagonal cell walls (flat-topped hexagons: the ring's first vertex is on x), raised on both faces.
            const float r = 0.024f;
            var seed = 11;
            for (var col = -6; col <= 6; col++)
            for (var row = -6; row <= 6; row++)
            {
                var x = col * 1.5f * r;
                var y = (row + (Mathf.Abs(col) % 2 == 1 ? 0.5f : 0f)) * Mathf.Sqrt(3f) * r;
                if (!InsideOutline(outline, x, y, 0.8f))
                    continue;
                foreach (var side in new[] { -1f, 1f })
                {
                    var face = centre + new Vector3(x, y, side * (thick + 0.006f));
                    m.K(Mt("Cera")).Ring(face, Vector3.forward * side, r * 0.95f, 0.0055f, 6, 4);
                    seed = (seed * 1103515245 + 12345) & 0x7fffffff;
                    if (seed % 100 < 28)
                        m.K(Mt("Operculo")).SphereCap(face - Vector3.forward * side * 0.012f, Vector3.forward * side, 0.024f, 55f, 6, 2);
                }
            }

            m.Bake(root, "Panal", Vector3.zero);

            // Drips running down both faces (their own pivot, to stretch them).
            var drips = new Model();
            foreach (var (x, z, length) in new[] { (-0.05f, -1f, 0.09f), (0.06f, -1f, 0.06f), (0.01f, 1f, 0.08f) })
            {
                var top = new Vector3(x, 0.12f, z * (thick + 0.008f));
                drips.Add(Mt("Miel"), Drip("GotaPanal" + (int)(length * 100), length, 0.012f), Matrix4x4.Translate(top));
            }

            drips.Bake(root, "Gotas", Vector3.zero);
            return root;
        }

        /// <summary>The honey stand (over the existing post and shelf colliders): a straw skep of 8 coils with a flattened wax
        /// top at 1.0 m where the comb waits, an entrance arch and two bees. Pivots: Abeja1, Abeja2.</summary>
        public static Transform Hive(Transform hive, float height)
        {
            var root = Pivot(hive, "Modelo", Vector3.zero);
            var m = new Model();
            var radii = new[] { 0.29f, 0.315f, 0.325f, 0.325f, 0.315f, 0.295f, 0.265f, 0.225f };
            var coil = (height - 0.07f) / radii.Length;
            var straw = m.K(Mt("Paja"));
            for (var i = 0; i < radii.Length; i++)
                straw.Ring(new Vector3(0f, coil * (i + 0.5f), 0f), Vector3.up, radii[i] - coil * 0.45f, coil * 0.55f, 30, 8);
            m.Add(Mt("Paja"), Lathe("ColmenaNucleo", new[]
            {
                new Vector2(0f, 0f), new Vector2(0.27f, 0f), new Vector2(0.29f, height * 0.45f), new Vector2(0.21f, height * 0.92f), new Vector2(0f, height * 0.94f),
            }), Matrix4x4.identity);

            // Flattened top: a wax plate with honeycomb rims, its top at the shelf (height + 0.03).
            var plateTop = height + 0.03f;
            m.Add(Mt("Cera"), Lathe("ColmenaTapa", new[]
            {
                new Vector2(0f, plateTop - 0.08f), new Vector2(0.24f, plateTop - 0.08f), new Vector2(0.27f, plateTop - 0.04f), new Vector2(0.26f, plateTop - 0.005f), new Vector2(0.2f, plateTop), new Vector2(0f, plateTop),
            }), Matrix4x4.identity);
            const float cell = 0.035f;
            for (var col = -5; col <= 5; col++)
            for (var row = -5; row <= 5; row++)
            {
                var x = col * 1.5f * cell;
                var z = (row + (Mathf.Abs(col) % 2 == 1 ? 0.5f : 0f)) * Mathf.Sqrt(3f) * cell;
                // A ring about +y has its first vertex on z: the grid runs along z.
                if (x * x + z * z < 0.21f * 0.21f)
                    m.K(Mt("Cera")).Ring(new Vector3(z, plateTop, x), Vector3.up, cell * 0.95f, 0.005f, 6, 4);
            }

            // Honey running down from the top over the coils.
            foreach (var (angle, length) in new[] { (200f, 0.22f), (320f, 0.14f), (75f, 0.18f) })
            {
                var dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                var spine = new List<Vector3>();
                var rad = new List<float>();
                for (var i = 0; i <= 6; i++)
                {
                    var t = i / 6f;
                    var y = plateTop - 0.03f - t * length;
                    var surface = Mathf.Lerp(0.27f, 0.25f + (height - y) * 0.12f, t) + 0.025f;
                    spine.Add(dir * surface + Vector3.up * y);
                    rad.Add(Mathf.Lerp(0.02f, 0.03f, t * t) * (i == 6 ? 0.2f : 1f));
                }

                m.Add(Mt("Miel"), PlantMeshFactory.TubeBuilder(spine, rad, 8).ToMesh("ColmenaMiel"), Matrix4x4.identity);
            }

            // Entrance: a dark half-disc in the bottom coil, facing -z.
            m.Add(Mt("TintaSuelo"), Lathe("ColmenaEntrada", Disc(0.09f, 0.03f)), Matrix4x4.TRS(new Vector3(0f, 0f, -0.33f), Quaternion.Euler(90f, 0f, 0f), Vector3.one));
            m.Bake(root, "Colmena", Vector3.zero);

            Bee(root, "Abeja1", new Vector3(-0.18f, 0.18f, -0.42f), 30f);
            Bee(root, "Abeja2", new Vector3(0.2f, 0.32f, -0.4f), -40f);
            return root;
        }

        /// <summary>The honey clue on the engine: honey oozing out of the yellow filler cap over the white cover, with drips down
        /// the front and two bees. Built in the engine's space (see Engine).</summary>
        public static Transform HoneyOnEngine(Transform clue)
        {
            var m = new Model();
            var blob = Lathe("MielMotor", new[]
            {
                new Vector2(0f, 0f), new Vector2(0.17f, 0f), new Vector2(0.175f, 0.012f), new Vector2(0.14f, 0.03f), new Vector2(0.06f, 0.045f), new Vector2(0f, 0.05f),
            }, 0.12f, 7);
            m.Add(Mt("Miel"), blob, Matrix4x4.TRS(new Vector3(-0.24f, 0.6f, -0.13f), Quaternion.identity, new Vector3(1.15f, 1f, 1f)));
            foreach (var (x, length) in new[] { (-0.36f, 0.16f), (-0.24f, 0.28f), (-0.1f, 0.12f) })
                m.Add(Mt("Miel"), Drip("GotaMotor" + (int)(length * 100), length, 0.02f), Matrix4x4.Translate(new Vector3(x, 0.6f, -0.285f)));
            var root = m.Bake(clue, "Miel", Vector3.zero);
            Bee(clue, "Abeja1", new Vector3(-0.1f, 0.78f, -0.2f), 20f);
            Bee(clue, "Abeja2", new Vector3(-0.38f, 0.72f, 0.05f), -60f);
            return root;
        }

        /// <summary>The giant pine cone (0.6 x 0.8 m collider): an egg of big caramel scales in a golden-angle spiral, with the tip
        /// bent like the gnome's hat. <paramref name="flared"/> opens the scales (the cone jammed in the exhaust). Pivots: Modelo
        /// (base, squash), Escamas (scale them: closed / flared), Punta (sways).</summary>
        public static Transform PineCone(Transform parent, bool flared)
        {
            var root = Pivot(parent, "Modelo", Vector3.zero);
            const float y0 = 0.05f, height = 0.66f, maxR = 0.27f;
            // Max(0): sin(pi) is a hair below zero and Pow of a negative is NaN.
            float RadiusAt(float t) => maxR * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Clamp01(t))), 0.7f) * (1.06f - 0.22f * t);

            var core = new Model();
            var profile = new Vector2[15];
            for (var i = 0; i < profile.Length; i++)
            {
                var t = i / (float)(profile.Length - 1);
                profile[i] = new Vector2(RadiusAt(t) * 0.82f, y0 + height * t);
            }

            core.Add(Mt("PinaCorazon"), Lathe("PinaNucleo", profile), Matrix4x4.identity);
            // Stem and a tuft of mint needles.
            core.Add(Mt("Ramita"), PlantMeshFactory.TubeBuilder(new[] { new Vector3(0f, 0.0f, 0f), new Vector3(0f, 0.04f, 0f), new Vector3(0f, 0.09f, 0f) },
                new[] { 0.02f, 0.035f, 0.03f }, 8).ToMesh("PinaTallo"), Matrix4x4.identity);
            foreach (var angle in new[] { 20f, 110f, 200f, 290f })
            {
                var dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                core.Add(Mt("Menta"), PlantMeshFactory.TubeBuilder(new[] { dir * 0.02f + Vector3.up * 0.04f, dir * 0.09f + Vector3.up * 0.03f, dir * 0.15f + Vector3.up * 0.012f },
                    new[] { 0.014f, 0.01f, 0.002f }, 6).ToMesh("PinaAguja"), Matrix4x4.identity);
            }

            var prefix = flared ? "PinaAbierta_" : "Pina_";
            core.Bake(root, "Nucleo", Vector3.zero, prefix);

            var scales = new Model();
            const int count = 120;
            var golden = 137.508f;
            for (var i = 0; i < count; i++)
            {
                var t = 0.07f + 0.86f * (i / (float)(count - 1));
                var r = RadiusAt(t) * 0.86f;
                var y = y0 + height * t;
                var dir = Quaternion.Euler(0f, i * golden, 0f) * Vector3.forward;
                var slope = (RadiusAt(t + 0.02f) - RadiusAt(t - 0.02f)) / (height * 0.04f);
                var normal = (dir - Vector3.up * slope).normalized;
                var tiltDown = flared ? 25f : -30f; // positive turns the scale up (open), negative down (shingled)
                var axis = Quaternion.AngleAxis(tiltDown, Vector3.Cross(normal, Vector3.up).normalized) * normal;
                var rot = Quaternion.LookRotation(axis, Vector3.up);
                var s = (0.05f + 0.045f * (RadiusAt(t) / maxR)) * (flared ? 1.1f : 1f);
                var at = dir * r + Vector3.up * y;
                scales.K(Mt("Escama"), Matrix4x4.TRS(at, rot, new Vector3(s, s * 0.78f, s * 0.6f))).SphereCap(Vector3.zero, Vector3.forward, 1f, 72f, 8, 3);
                scales.K(Mt("EscamaBorde"), Matrix4x4.TRS(at, rot, new Vector3(s, s * 0.78f, s * 0.6f)) * Matrix4x4.TRS(new Vector3(0f, -0.58f, 0.32f), Quaternion.identity, new Vector3(0.72f, 0.34f, 0.7f)))
                    .SphereCap(Vector3.zero, Vector3.forward, 1f, 70f, 8, 2);
            }

            scales.Bake(root, "Escamas", Vector3.zero, prefix);

            // The bent tip (gnome hat), its own pivot at the top of the egg.
            var tipBase = new Vector3(0f, y0 + height - 0.05f, 0f);
            var tipSpine = new[]
            {
                new Vector3(0f, 0f, 0f), new Vector3(0f, 0.05f, 0f), new Vector3(0.015f, 0.1f, 0f), new Vector3(0.055f, 0.13f, 0f), new Vector3(0.095f, 0.125f, 0f),
                new Vector3(0.115f, 0.095f, 0f), new Vector3(0.118f, 0.07f, 0f),
            };
            var tip = new Model();
            tip.Add(Mt("Escama"), PlantMeshFactory.TubeBuilder(tipSpine, new[] { 0.075f, 0.06f, 0.045f, 0.032f, 0.022f, 0.012f, 0.002f }, 12).ToMesh("PinaPunta"), Matrix4x4.identity);
            for (var i = 1; i < 5; i++)
                tip.K(Mt("EscamaBorde")).Ring(tipSpine[i], (tipSpine[i + 1] - tipSpine[i - 1]).normalized, new[] { 0f, 0.058f, 0.044f, 0.031f, 0.021f }[i], 0.007f, 12, 4);
            tip.Bake(root, "Punta", tipBase, prefix);
            return root;
        }

        // ==================================================== Helpers ====================================================

        private static void Bee(Transform parent, string name, Vector3 at, float yaw)
        {
            var m = new Model();
            m.Add(Mt("Abeja"), Lathe("AbejaCuerpo", Ball(0.022f)), Matrix4x4.TRS(new Vector3(0.033f, 0.022f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(1f, 1.5f, 1f)));
            foreach (var x in new[] { -0.008f, 0.012f })
                m.K(Mt("Tinta")).Ring(new Vector3(x, 0.022f, 0f), Vector3.right, 0.021f, 0.004f, 10, 4);
            foreach (var side in new[] { -1f, 1f })
                m.Add(Mt("Ala"), Lathe("AbejaAla", Ball(0.016f)), Matrix4x4.TRS(new Vector3(0f, 0.045f, 0.018f * side), Quaternion.Euler(30f * side, 0f, 0f), new Vector3(1f, 0.35f, 1.4f)));
            var bee = m.Bake(parent, name, at);
            bee.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>Honey drip hanging from (0,0,0) down: thin neck, fat bulb, closed at both ends.</summary>
        private static Mesh Drip(string name, float length, float radius)
        {
            var spine = new List<Vector3>();
            var radii = new List<float>();
            for (var i = 0; i <= 8; i++)
            {
                var t = i / 8f;
                spine.Add(new Vector3(0f, -length * t, -radius * 0.2f * t));
                var bulb = Mathf.Exp(-Mathf.Pow((t - 0.86f) / 0.1f, 2f));
                radii.Add(i == 0 || i == 8 ? radius * 0.15f : radius * (0.75f + 0.65f * bulb));
            }

            return PlantMeshFactory.TubeBuilder(spine, radii, 8).ToMesh(name);
        }

        private static Vector2[] CombOutline(float rx, float ry, int count)
        {
            var ring = new Vector2[count];
            for (var i = 0; i < count; i++)
            {
                var a = (i + 0.5f) * Mathf.PI * 2f / count;
                var wobble = 1f + 0.07f * Mathf.Sin(3f * a + 0.5f) + 0.04f * Mathf.Sin(5f * a + 1.3f);
                ring[i] = new Vector2(Mathf.Cos(a) * rx * wobble, Mathf.Sin(a) * ry * wobble);
            }

            return ring;
        }

        private static bool InsideOutline(Vector2[] outline, float x, float y, float shrink)
        {
            var a = Mathf.Atan2(y, x);
            if (a < 0f)
                a += Mathf.PI * 2f;
            var i = Mathf.Clamp(Mathf.FloorToInt(a / (Mathf.PI * 2f) * outline.Length), 0, outline.Length - 1);
            return new Vector2(x, y).magnitude < outline[i].magnitude * shrink;
        }

        // Closed cylinder (axis y, from 0 up) with crisp rims: the doubled points split the normals at the edges.
        private static Vector2[] Disc(float radius, float height) => new[]
        {
            new Vector2(0f, 0f), new Vector2(radius, 0f), new Vector2(radius, 0f), new Vector2(radius, height), new Vector2(radius, height), new Vector2(0f, height),
        };

        // Sphere of revolution sitting on y = 0 (for balls only: knob, bee, collector).
        private static Vector2[] Ball(float radius)
        {
            var profile = new Vector2[9];
            for (var i = 0; i < profile.Length; i++)
            {
                var a = -Mathf.PI / 2f + i / (float)(profile.Length - 1) * Mathf.PI;
                profile[i] = new Vector2(Mathf.Cos(a) * radius, radius + Mathf.Sin(a) * radius);
            }

            profile[0].x = 0f;
            profile[^1].x = 0f;
            return profile;
        }

        private static Mesh Lathe(string name, Vector2[] profile, float frill = 0f, int lobes = 8) =>
            PlantMeshFactory.Lathe("Rep_" + name, profile, 20, frill, lobes);

        /// <summary>City panel: a box with rounded vertical corners (superellipse) and chamfered/rounded top and bottom edges.</summary>
        private static void SoftBox(Kit k, Vector3 centre, Vector3 size, float bevel) => SoftBox(k, centre, size, bevel, Quaternion.identity, 20, 2);

        private static void SoftBox(Kit k, Vector3 centre, Vector3 size, float bevel, Quaternion rotation, int points, int steps)
        {
            var h = size * 0.5f;
            bevel = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.9f);
            var centres = new List<Vector3>();
            var rings = new List<Vector2[]>();
            var rights = new List<Vector3>();
            var ups = new List<Vector3>();
            void Ring(float y, float shrink)
            {
                centres.Add(centre + rotation * new Vector3(0f, y, 0f));
                rings.Add(CaravanCartoonBuilder.SuperRing(points, h.x - shrink, h.z - shrink, 4f));
                rights.Add(rotation * Vector3.right);
                ups.Add(rotation * Vector3.forward);
            }

            for (var i = 0; i <= steps; i++)
            {
                var phi = i / (float)steps * Mathf.PI / 2f;
                Ring(-h.y + bevel * (1f - Mathf.Sin(phi)), bevel * (1f - Mathf.Cos(phi)));
            }

            for (var i = steps; i >= 0; i--)
            {
                var phi = i / (float)steps * Mathf.PI / 2f;
                Ring(h.y - bevel * (1f - Mathf.Sin(phi)), bevel * (1f - Mathf.Cos(phi)));
            }

            k.Sweep(centres, rights, ups, rings, false, true, true);
        }

        private static Transform Pivot(Transform parent, string name, Vector3 localPosition)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            t.gameObject.layer = parent.gameObject.layer;
            return t;
        }

        private static Mesh SaveMesh(Mesh mesh)
        {
            if (!AssetDatabase.IsValidFolder(MeshFolder))
                AssetDatabase.CreateFolder("Assets/_Project/Models/V2", "Reparacion");
            var path = $"{MeshFolder}/{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            if (mesh.uv.Length == mesh.vertexCount)
                existing.SetUVs(0, mesh.uv);
            existing.subMeshCount = mesh.subMeshCount;
            for (var i = 0; i < mesh.subMeshCount; i++)
                existing.SetTriangles(mesh.GetTriangles(i), i);
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        /// <summary>Geometry gathered per material (Kit panels and ready meshes), baked into one mesh with a submesh each.</summary>
        private sealed class Model
        {
            private readonly List<Material> _order = new();
            private readonly Dictionary<Material, Kit> _kits = new();
            private readonly Dictionary<Material, List<CombineInstance>> _meshes = new();

            public Kit K(Material material) => K(material, Matrix4x4.identity);

            public Kit K(Material material, Matrix4x4 at)
            {
                Track(material);
                if (!_kits.TryGetValue(material, out var kit))
                    _kits[material] = kit = new Kit();
                kit.M = at;
                return kit;
            }

            public void Add(Material material, Mesh mesh, Matrix4x4 at)
            {
                Track(material);
                if (!_meshes.TryGetValue(material, out var list))
                    _meshes[material] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mesh, transform = at });
            }

            private void Track(Material material)
            {
                if (!_order.Contains(material))
                    _order.Add(material);
            }

            /// <summary>Bakes the geometry (in the pivot's space) as a renderer child at localPosition of parent.</summary>
            public Transform Bake(Transform parent, string name, Vector3 localPosition, string assetPrefix = "")
            {
                var parts = new List<CombineInstance>();
                var materials = new List<Material>();
                var temporary = new List<Mesh>();
                foreach (var material in _order)
                {
                    var pieces = new List<CombineInstance>();
                    if (_kits.TryGetValue(material, out var kit) && kit.Triangles.Count > 0)
                    {
                        var kitMesh = kit.Build(name + "_kit");
                        temporary.Add(kitMesh);
                        pieces.Add(new CombineInstance { mesh = kitMesh, transform = Matrix4x4.identity });
                    }

                    if (_meshes.TryGetValue(material, out var list))
                        pieces.AddRange(list);
                    if (pieces.Count == 0)
                        continue;
                    var merged = new Mesh { indexFormat = IndexFormat.UInt32 };
                    merged.CombineMeshes(pieces.ToArray(), true, true);
                    temporary.Add(merged);
                    parts.Add(new CombineInstance { mesh = merged, transform = Matrix4x4.identity });
                    materials.Add(material);
                }

                var mesh = new Mesh { name = "Rep_" + assetPrefix + name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(parts.ToArray(), false, true);
                mesh.RecalculateBounds();
                // Unsaved tube meshes were only inputs.
                foreach (var list in _meshes.Values)
                foreach (var piece in list)
                    if (piece.mesh != null && !EditorUtility.IsPersistent(piece.mesh) && !temporary.Contains(piece.mesh))
                        temporary.Add(piece.mesh);
                foreach (var t in temporary)
                    Object.DestroyImmediate(t);
                mesh = SaveMesh(mesh);

                var go = new GameObject(name);
                go.layer = parent.gameObject.layer;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localPosition;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = materials.ToArray();
                return go.transform;
            }
        }
    }
}
