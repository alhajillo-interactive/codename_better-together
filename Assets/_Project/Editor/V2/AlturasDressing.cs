// V2 editor tool: dresses the heights level (HeightsBlockoutBuilder) with the approved V2 look. The design colliders stay exactly
// where they were measured, invisible; the visuals are real models, the stylised plants of the style scene, live grass, a jungle
// border and particles. Every visual sits on the surface its collider defines, so the routes measured in the blockout still hold.
using System.Collections.Generic;
using BetterTogether.Environment;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    internal static class AlturasDressing
    {
        private const float Width = 24f;
        private const float Depth = 20f;

        private static Mesh _fernA, _fernB, _crown, _trunkMesh, _fiddle;
        private static Transform _level;
        private static bool _network;

        /// <summary>Hides the blockout renderers that real visuals replace and builds those visuals under "Vestido".</summary>
        public static void Dress(Transform level, bool network)
        {
            _level = level;
            _network = network;
            PrepareStyleAssets();
            var dressed = new GameObject("Vestido").transform;
            dressed.SetParent(level);

            HideBlockout();
            Ground(dressed);
            Camp(dressed);
            Plants(dressed);
            PrankProps(dressed);
            Border(dressed);
            Backdrop(dressed);
            Ambience(dressed);
        }

        // ---------------- setup ----------------

        private static void PrepareStyleAssets()
        {
            S.EnsureFolder(PlantMeshFactory.Folder);
            S.BuildMaterials();
            S.BuildCarnivoreMeshes();
            S.BuildMushroomMeshes();
            S.BuildMushroomVariants();
            _fernA = PlantMeshFactory.Rosette("Helecho_A", 11, 16, 1f, 0.2f, 0.22f);
            _fernB = PlantMeshFactory.Rosette("Helecho_B", 23, 13, 0.8f, 0.17f, 0.28f);
            _crown = PlantMeshFactory.Rosette("Helecho_Copa", 57, 15, 2.3f, 0.36f, 0.2f, 30f, -55f);
            var trunk = new List<Vector3>();
            for (var i = 0; i <= 12; i++)
            {
                var t = i / 12f;
                trunk.Add(new Vector3(Mathf.Sin(t * 2.2f) * 0.25f, 3.5f * t, Mathf.Sin(t * 1.4f) * 0.15f));
            }

            S._treeFernSpine = trunk;
            _trunkMesh = PlantMeshFactory.Tube("Helecho_Tronco", trunk, Taper(trunk.Count, 0.24f, 0.15f), 12);
            var fiddleSpine = PlantMeshFactory.FiddleheadSpine(1.2f, 0.32f);
            _fiddle = PlantMeshFactory.Tube("Brote", fiddleSpine, Taper(fiddleSpine.Count, 0.075f, 0.018f));
        }

        private static readonly string[] Replaced =
        {
            "Borde", "TroncoAsiento", "Hielera", "Tienda", "TroncoHelecho", "CopaHelecho", "JarraGeiser", "PieParasolGigante",
            "ParasolGigante", "Bejin", "BejinEsporas", "TalloTrampa", "CabezaTrampa", "Fogata", "PiedraBalancin", "Balancin", "Parrilla", "Jaula",
        };

        private static void HideBlockout()
        {
            foreach (var renderer in _level.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (System.Array.IndexOf(Replaced, renderer.name) >= 0 || renderer.name.StartsWith("Travesura_"))
                    renderer.enabled = false;
            }

            // The giant parasol's stem collider moves under the dressed parasol (its cap overhangs the fire the same way).
            var stem = Find("PieParasolGigante");
            if (stem != null)
                stem.position = new Vector3(-1.3f, stem.position.y, -1.2f);
        }

        // ---------------- ground ----------------

        private static void Ground(Transform parent)
        {
            // Live grass everywhere except the fire clearing, the caravan footprint, the tent and the kitchen.
            bool Keep(Vector2 p)
            {
                if (p.magnitude < 3.4f)
                    return false;
                if (Mathf.Abs(p.x) < 3.4f && p.y > 3.6f && p.y < 6.4f)
                    return false;
                if (new Vector2(p.x + 7.5f, p.y - 3.5f).magnitude < 1.4f)
                    return false;
                return Mathf.Abs(p.x) < Width / 2f + 1.5f && Mathf.Abs(p.y) < Depth / 2f + 1.5f;
            }

            var meshes = PlantMeshFactory.GrassField("CespedAlturas", 9, new Rect(-13.5f, -11.5f, 27f, 23f), 26000, new Vector2(0.14f, 0.42f), Keep);
            var grass = new GameObject("CespedVivo").transform;
            grass.SetParent(parent);
            foreach (var mesh in meshes)
                S.Spawn(grass, mesh.name, mesh, S._grassBlades, Vector3.zero, Quaternion.identity, 1f).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var floor = Find("Suelo");
            if (floor != null)
                floor.GetComponent<MeshRenderer>().sharedMaterial = S._grass;
        }

        // ---------------- camp ----------------

        private static void Camp(Transform parent)
        {
            var camp = new GameObject("Campamento").transform;
            camp.SetParent(parent);

            // Caravan details on top of the design box: stripe, windows, door, rounded roof edge, wheels, awning fringe, cab glass.
            Detail(camp, "Franja", new Vector3(0f, 1.25f, 3.84f), new Vector3(5.22f, 0.22f, 0.02f), S._coral);
            Detail(camp, "Ventana", new Vector3(-1.4f, 1.75f, 3.84f), new Vector3(1.1f, 0.6f, 0.02f), S._lilac);
            Detail(camp, "Ventana", new Vector3(1.6f, 1.75f, 3.84f), new Vector3(0.7f, 0.6f, 0.02f), S._lilac);
            Detail(camp, "Puerta", new Vector3(0.3f, 1.35f, 3.84f), new Vector3(0.7f, 1.7f, 0.02f), S._mint);
            Detail(camp, "Techo", new Vector3(0f, 2.63f, 5f), new Vector3(5.0f, 0.06f, 2.1f), S._mint);
            foreach (var x in new[] { -1.4f, 1.2f })
            foreach (var z in new[] { 3.85f, 6.15f })
            {
                var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                wheel.name = "Rueda";
                Object.DestroyImmediate(wheel.GetComponent<Collider>());
                wheel.transform.SetParent(camp);
                wheel.transform.SetPositionAndRotation(new Vector3(x, 0.32f, z), Quaternion.Euler(90f, 0f, 0f));
                wheel.transform.localScale = new Vector3(0.64f, 0.06f, 0.64f);
                wheel.GetComponent<Renderer>().sharedMaterial = S._aubergine;
            }

            for (var i = 0; i < 10; i++)
            {
                var flap = Detail(camp, "Fleco", new Vector3(-1.8f + i * 0.4f, 1.9f, 2.15f), new Vector3(0.36f, 0.16f, 0.02f), i % 2 == 0 ? S._coral : S._vanilla);
                flap.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
                flap.transform.localScale = new Vector3(0.2f, 0.2f, 0.02f);
            }

            // Kettle barbecue on the grill's design box (top at 0.85 m): legs, bowl, lid hinge and a lemon grate.
            var grill = Find("Parrilla");
            if (grill != null)
            {
                var g = grill.position;
                foreach (var (dx, dz) in new[] { (-0.25f, -0.15f), (0.25f, -0.15f), (0f, 0.2f) })
                    Detail(camp, "PataParrilla", new Vector3(g.x + dx, 0.3f, g.z + dz), new Vector3(0.04f, 0.6f, 0.04f), S._aubergine);
                var bowl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bowl.name = "Cuenco";
                Object.DestroyImmediate(bowl.GetComponent<Collider>());
                bowl.transform.SetParent(camp);
                bowl.transform.position = new Vector3(g.x, 0.72f, g.z);
                bowl.transform.localScale = new Vector3(0.72f, 0.28f, 0.52f);
                bowl.GetComponent<Renderer>().sharedMaterial = S._coral;
                for (var i = 0; i < 5; i++)
                    Detail(camp, "Rejilla", new Vector3(g.x - 0.24f + i * 0.12f, 0.855f, g.z), new Vector3(0.02f, 0.01f, 0.48f), S._lemon);
            }

            // Cage of bars on the cage's design box (standalone scene; the match has its own GnomeCage).
            var cage = Find("Jaula");
            if (cage != null && cage.GetComponent<MeshRenderer>() != null)
            {
                var c = cage.position;
                for (var i = 0; i < 12; i++)
                {
                    var side = i / 3;
                    var t = (i % 3 + 0.5f) / 3f - 0.5f;
                    var offset = side switch
                    {
                        0 => new Vector3(t * 1.2f, 0f, -0.6f),
                        1 => new Vector3(0.6f, 0f, t * 1.2f),
                        2 => new Vector3(-t * 1.2f, 0f, 0.6f),
                        _ => new Vector3(-0.6f, 0f, -t * 1.2f),
                    };
                    Detail(camp, "Barrote", new Vector3(c.x, 0.6f, c.z) + offset, new Vector3(0.05f, 1.2f, 0.05f), S._aubergine);
                }

                Detail(camp, "TapaJaula", new Vector3(c.x, 1.22f, c.z), new Vector3(1.3f, 0.06f, 1.3f), S._coral);
                Detail(camp, "BaseJaula", new Vector3(c.x, 0.03f, c.z), new Vector3(1.3f, 0.06f, 1.3f), S._coral);
            }

            Detail(camp, "Parabrisas", new Vector3(3.9f, 0.95f, 5f), new Vector3(0.02f, 0.5f, 1.5f), S._lilac);

            // Real props where the design has a box.
            Model(camp, "NewAssets/SM_Cooler", Ground("Hielera"), 0.42f, 90f, S._mint);
            Model(camp, "NewAssets/SM_Tent", new Vector3(-7.5f, 0f, 3.5f), 1.25f, 160f, S._coral);
            Model(camp, "KenneySurvivalKit/tree-log", new Vector3(-2.2f, 0f, -0.6f), 0.42f, 90f, S._lilac);
            Model(camp, "KenneySurvivalKit/tree-log", new Vector3(1.6f, 0f, -1.6f), 0.42f, 0f, S._lilac);
            // In the match the real Fireplace prefab is the fire.
            if (!_network)
                Model(camp, "NewAssets/SM_Campfire", new Vector3(0f, 0f, 0f), 0.45f, 0f, S._coral);
            Model(camp, "NewAssets/SM_FirewoodPile", new Vector3(-3.1f, 0f, 3.6f), 0.5f, 30f, S._vanilla);
            Model(camp, "NewAssets/SM_Lantern", new Vector3(2.3f, 0f, 2.3f), 0.35f, 0f, S._lemon);
            Model(camp, "KenneySurvivalKit/barrel", new Vector3(4.4f, 0f, 3.6f), 0.8f, 0f, S._coral);
            Model(camp, "NewAssets/SM_Signpost", new Vector3(-10.2f, 0f, -7.6f), 1.4f, 40f, S._vanilla);
            Model(camp, "NewAssets/SM_Backpack", new Vector3(-6.4f, 0f, 2.7f), 0.5f, 200f, S._mint);
        }

        // ---------------- plants on the design colliders ----------------

        private static void Plants(Transform parent)
        {
            var plants = new GameObject("Plantas").transform;
            plants.SetParent(parent);
            S._cameraPosition = new Vector3(0f, 1.5f, -3f);

            // Giant parasol over the fire: cap top at ~3.25 m (its disc collider).
            S.Parasol(plants, new Vector3(-1.3f, 0f, -1.2f), 3.75f);

            // Tree fern with its crown on the 3 m disc.
            S.TreeFern(plants, _trunkMesh, S._treeFernSpine[^1], _crown, S._fernTeal, new Vector3(-9f, 0f, 7f), 3.0f * 4.3f / 3.5f);

            // Flytraps whose closed heads sit on the 2.2 m discs.
            foreach (var p in new[] { new Vector3(8f, 0f, 1f), new Vector3(9f, 0f, -3f), new Vector3(7f, 0f, -6f) })
                S.Flytrap(plants, p, 2.55f);

            // Pitcher geysers (the pad's top is the mouth at 1.2 m).
            S.Pitcher(plants, new Vector3(10f, 0f, 2f), 1.25f, 200f);
            S.Pitcher(plants, new Vector3(-6.6f, 0f, 7.6f), 1.25f, 300f);

            // Puffballs on the bounce pads, the spore one a little bigger and glowing.
            Puff(plants, Find("Bejin", 0), 0.9f, 0.5f);
            Puff(plants, Find("Bejin", 1), 0.7f, 0.5f);
            Puff(plants, Find("BejinEsporas"), 0.8f, 0.4f);

            // Leaf see-saw: a frond on a coral stone.
            var leaf = Find("Balancin");
            if (leaf != null)
            {
                var frond = PlantMeshFactory.Save(PlantMeshFactory.Frond(2.6f, 0.45f, 0f, 0f, 0.1f).ToMesh("Balancin_Hoja"));
                var go = S.Spawn(plants, "HojaBalancin", frond, S._trapLeaf, leaf.position - leaf.right * 1.3f + Vector3.up * 0.05f,
                    leaf.rotation * Quaternion.Euler(0f, 90f, 0f), 1f);
                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
                S.Model(plants, "NewAssets/SM_Rock_02", new Vector3(4.5f, 0f, -4.5f), 0.3f, 20f, S._coral);
            }

            // Garden plants away from the routes: ferns, fiddleheads, anemones, lanterns, small mushrooms.
            Fern(plants, new Vector3(-10.4f, 0f, -3.2f), 1.3f, S._fernGold);
            Fern(plants, new Vector3(-10.6f, 0f, 1.4f), 1.6f, S._fernSunset);
            Fern(plants, new Vector3(-4.8f, 0f, -8.6f), 1.2f, S._fernTeal);
            Fern(plants, new Vector3(6.2f, 0f, 8.6f), 1.4f, S._fernGold);
            Fern(plants, new Vector3(10.6f, 0f, -7.8f), 1.5f, S._fernSunset);
            Fern(plants, new Vector3(5.2f, 0f, -8.8f), 1.0f, S._fernTeal);
            Fern(plants, new Vector3(-6.6f, 0f, 5.2f), 0.9f, S._fernGold);
            foreach (var (p, h) in new[] { (new Vector3(-8.4f, 0f, -5.6f), 0.9f), (new Vector3(3.6f, 0f, 8.6f), 1.1f), (new Vector3(10.4f, 0f, 7.6f), 1.3f), (new Vector3(-1.8f, 0f, -8.9f), 0.7f) })
            {
                var go = S.Spawn(plants, "Brote", _fiddle, S._fiddle, p, Quaternion.Euler(0f, p.x * 40f, 0f), h / 1.2f);
                S.Alive(go, 5f, 0.25f, 0.03f);
            }

            S.Anemone(plants, new Vector3(10.6f, 0f, -1f), 1.0f);
            S.Anemone(plants, new Vector3(6f, 0f, -3.5f), 0.8f);
            S.LanternCluster(plants, new Vector3(-10.2f, 0f, 4.6f), 5, 11);
            S.LanternCluster(plants, new Vector3(3.4f, 0f, -8.6f), 4, 23);
            S.Mushroom(plants, new Vector3(-5.4f, 0f, -5.2f), 0.9f);
            S.Mushroom(plants, new Vector3(7.8f, 0f, 5.4f), 1.6f);
            S.Puffballs(plants, new Vector3(-8.6f, 0f, -8.4f), 3, 31);
            S.Twisted(plants, new Vector3(10.8f, 0f, 4.4f), 1.6f, 200f);
        }

        private static void Fern(Transform parent, Vector3 position, float size, Material material) =>
            S.Fern(parent, position.x > 0f ? _fernA : _fernB, material, position, size);

        // Puffball visual matching a pad disc: same footprint, a dome a bit taller than the pad top.
        private static void Puff(Transform parent, Transform pad, float radius, float height)
        {
            if (pad == null)
                return;
            var ground = new Vector3(pad.position.x, 0f, pad.position.z);
            var go = S.Spawn(parent, "BejinVisual", S._puffMesh, S._puff, ground, Quaternion.Euler(0f, ground.x * 30f, 0f), 1f);
            go.transform.localScale = new Vector3(radius / 0.45f, (height + 0.08f) / 0.73f, radius / 0.45f);
            go.AddComponent<LivingPlant>();
        }

        // ---------------- prank props ----------------

        private static void PrankProps(Transform parent)
        {
            var props = new GameObject("ObjetosTravesura").transform;
            props.SetParent(parent);

            // 1 Antenna: a little flag waiting for the underpants.
            Detail(props, "BanderinAntena", new Vector3(-1.38f, 3.08f, 5.5f), new Vector3(0.2f, 0.12f, 0.01f), S._lemon);
            // 2 Water bucket on the giant parasol.
            Model(props, "KenneySurvivalKit/bucket", new Vector3(-0.6f, 3.3f, -0.6f), 0.35f, 0f, S._mint);
            // 3 Bomb fruit on the fern crown.
            var fruit = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fruit.name = "FrutaBomba";
            Object.DestroyImmediate(fruit.GetComponent<Collider>());
            fruit.transform.SetParent(props);
            fruit.transform.position = new Vector3(-8.6f, 3.2f, 7.3f);
            fruit.transform.localScale = Vector3.one * 0.3f;
            fruit.GetComponent<Renderer>().sharedMaterial = S._lemon;
            // 5 Clothes on the line: shirt, socks and the camper's hat.
            Detail(props, "Camisa", new Vector3(-4.8f, 1.55f, 6.4f), new Vector3(0.45f, 0.5f, 0.02f), S._coral);
            Detail(props, "Calcetin", new Vector3(-4.2f, 1.62f, 6.33f), new Vector3(0.1f, 0.3f, 0.02f), S._lilac);
            Detail(props, "Calcetin", new Vector3(-3.95f, 1.62f, 6.3f), new Vector3(0.1f, 0.3f, 0.02f), S._lemon);
            var hat = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hat.name = "GorroCampista";
            Object.DestroyImmediate(hat.GetComponent<Collider>());
            hat.transform.SetParent(props);
            hat.transform.position = new Vector3(-3.4f, 1.62f, 6.25f);
            hat.transform.localScale = new Vector3(0.3f, 0.07f, 0.3f);
            hat.GetComponent<Renderer>().sharedMaterial = S._mint;
            // 6 The camper's boot by the tent.
            Detail(props, "Bota", new Vector3(-6.2f, 0.12f, 2.2f), new Vector3(0.14f, 0.24f, 0.3f), S._aubergine);
            // 7 Sausage on the grill.
            var sausage = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            sausage.name = "Salchicha";
            Object.DestroyImmediate(sausage.GetComponent<Collider>());
            sausage.transform.SetParent(props);
            sausage.transform.SetPositionAndRotation(new Vector3(1.2f, 0.9f, 0f), Quaternion.Euler(0f, 0f, 90f));
            sausage.transform.localScale = new Vector3(0.06f, 0.12f, 0.06f);
            sausage.GetComponent<Renderer>().sharedMaterial = S._coral;
        }

        // ---------------- jungle border and backdrop ----------------

        private static void Border(Transform parent)
        {
            var border = new GameObject("BordeSelva").transform;
            border.SetParent(parent);
            var random = new System.Random(17);
            var halfX = Width / 2f + 1f;
            var halfZ = Depth / 2f + 1f;
            var points = new List<Vector3>();
            for (var x = -halfX; x <= halfX; x += 2.4f)
            {
                points.Add(new Vector3(x, 0f, halfZ));
                points.Add(new Vector3(x, 0f, -halfZ));
            }

            for (var z = -halfZ + 2.4f; z < halfZ; z += 2.4f)
            {
                points.Add(new Vector3(halfX, 0f, z));
                points.Add(new Vector3(-halfX, 0f, z));
            }

            var crownMaterials = new[] { S._fernTeal, S._fernSunset, S._fernGold };
            for (var i = 0; i < points.Count; i++)
            {
                var p = points[i] + new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 0.8f;
                switch (i % 4)
                {
                    case 0:
                        S.TreeFern(border, _trunkMesh, S._treeFernSpine[^1], _crown, crownMaterials[i % 3], p, 5f + (float)random.NextDouble() * 2.5f);
                        break;
                    case 1:
                        BorderFern(border, _fernA, crownMaterials[(i + 1) % 3], p, 2.6f + (float)random.NextDouble());
                        break;
                    case 2:
                        BorderParasol(border, p, 3.4f + (float)random.NextDouble() * 1.5f);
                        break;
                    default:
                        S.Model(border, "NewAssets/SM_Pine_01", p + (p - Vector3.zero).normalized * 1.2f, 6f + (float)random.NextDouble() * 3f, random.Next(360), S._teal);
                        break;
                }
            }

            // Low ferns fill the gaps at the foot of the wall.
            for (var i = 0; i < points.Count; i += 2)
                BorderFern(border, _fernB, crownMaterials[i % 3], points[i] * 0.97f + Vector3.right * 1.2f, 1.4f);
        }

        // Border plants are out of reach: they sway but carry no particles or touch reactions (keeps the scene light).
        private static void BorderFern(Transform parent, Mesh mesh, Material material, Vector3 position, float size)
        {
            var go = S.Spawn(parent, "HelechoBorde", mesh, material, position, Quaternion.Euler(0f, position.x * 53f + position.z * 31f, 0f), size);
            S.Alive(go, 1.2f, 0.3f, 0.02f).ConfigureReaction(0f, 0f, 0f, null, 0);
        }

        private static void BorderParasol(Transform parent, Vector3 position, float height)
        {
            var plant = S.Spawn(parent, "ParasolBorde", S._parasolStemMesh, S._parasolStem, position, Quaternion.Euler(0f, position.x * 37f, 0f), height / 3.75f);
            S.Spawn(plant.transform, "Sombrero", S._parasolCapMesh, S._parasolCap, new Vector3(0.1f, 3.15f, 0f), Quaternion.Euler(5f, 0f, -4f), 1f, local: true);
            S.Alive(plant, 1.2f, 0.1f, 0.02f).ConfigureReaction(0f, 0f, 0f, null, 0);
        }

        private static void Backdrop(Transform parent)
        {
            var back = new GameObject("Fondo").transform;
            back.SetParent(parent);
            var random = new System.Random(5);
            for (var i = 0; i < 18; i++)
            {
                var angle = i / 18f * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(angle) * 22f, 0f, Mathf.Sin(angle) * 19f);
                S.Model(back, "NewAssets/SM_Pine_01", p, 7f + (float)random.NextDouble() * 5f, random.Next(360), S._teal);
            }

            S.Model(back, "NewAssets/SM_Rock_Flat", new Vector3(-48f, 0f, 70f), 20f, 10f, S._coral);
            S.Model(back, "NewAssets/SM_Rock_01", new Vector3(10f, 0f, 95f), 28f, 60f, S._coral);
            S.Model(back, "NewAssets/SM_Rock_Flat", new Vector3(60f, 0f, 60f), 16f, 200f, S._vanilla);
            S.Model(back, "NewAssets/SM_Rock_03", new Vector3(-70f, 0f, -20f), 30f, 30f, S._coral);
            S.Model(back, "NewAssets/SM_Rock_01", new Vector3(55f, 0f, -60f), 22f, 140f, S._vanilla);
        }

        private static void Ambience(Transform parent)
        {
            S.Particles(parent, "Polen", new Vector3(0f, 1.6f, 0f), "#FFF39A", "#FFC2E8", new Vector2(0.04f, 0.1f), new Vector2(0.05f, 0.25f),
                new Vector2(6f, 10f), -0.01f, 25f, ParticleSystemShapeType.Box, 1f, 0f, new Vector3(24f, 3f, 20f), 0.35f, 300, up: false);
            S.Particles(parent, "Luciernagas", new Vector3(8f, 1.4f, -2f), "#FFE45C", "#7CF5FF", new Vector2(0.05f, 0.1f), new Vector2(0.05f, 0.2f),
                new Vector2(4f, 7f), 0f, 8f, ParticleSystemShapeType.Box, 1f, 0f, new Vector3(6f, 2f, 12f), 0.6f, 60, up: false, additive: true);
            if (Object.FindFirstObjectByType<PlantInteractionHub>() == null)
                new GameObject("InteraccionPlantas").AddComponent<PlantInteractionHub>();
        }

        // ---------------- helpers ----------------

        private static Transform Find(string name, int index = 0)
        {
            var seen = 0;
            foreach (var t in _level.GetComponentsInChildren<Transform>(true))
                if (t.name == name && seen++ == index)
                    return t;
            return null;
        }

        private static Vector3 Ground(string name)
        {
            var t = Find(name);
            return t != null ? new Vector3(t.position.x, 0f, t.position.z) : Vector3.zero;
        }

        private static GameObject Model(Transform parent, string model, Vector3 position, float height, float yaw, Material material) =>
            S.Model(parent, model, position, height, yaw, material);

        private static GameObject Detail(Transform parent, string name, Vector3 centre, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent);
            go.transform.position = centre;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        private static float[] Taper(int count, float from, float to)
        {
            var radii = new float[count];
            for (var i = 0; i < count; i++)
                radii[i] = Mathf.Lerp(from, to, i / (float)(count - 1));
            return radii;
        }
    }
}
