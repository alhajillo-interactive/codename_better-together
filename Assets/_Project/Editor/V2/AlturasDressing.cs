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
    internal static partial class AlturasDressing
    {
        private const float Width = 24f;
        private const float Depth = 20f;

        private static Mesh _fernA, _fernB, _fernALow, _fernBLow, _crown, _trunkMesh, _fiddle;

        private static Mesh FernMesh(Vector3 p) => EdgeDistance(new Vector2(p.x, p.z)) > 4f ? (R() < 0.5f ? _fernALow : _fernBLow) : (R() < 0.5f ? _fernA : _fernB);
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

            _variants.Clear();
            PrepareGuidanceAssets();
            HideBlockout();
            Terrain(dressed);
            NaturalGround(dressed);
            Camp(dressed);
            Plants(dressed);
            Garden(dressed);
            PrankProps(dressed);
            Forest(dressed);
            FloorDetails(dressed);
            Vary(dressed.Find("Bosque"), dressed.Find("Jardin"));
            SolidStems(dressed);
            // Optimisation: unreachable decoration becomes a few merged meshes per material.
            const string prefix = "Alturas"; // both scenes are built from the same seeds, so they share the merged meshes
            MergeStatic(dressed, prefix + "Bosque", 2.5f, dressed.Find("Bosque"));
            MergeStatic(dressed, prefix + "Detalles", -999f, dressed.Find("DetallesSuelo"), dressed.Find("Suelo"));
            Ambience(dressed);
            SmallPlantsWithoutShadows(dressed);
            Guidance(dressed);
            Lighting(dressed);
            PostProcess(dressed);
        }

        // ---------------- setup ----------------

        // Shadows from knee-high plants are invisible in the grass but cost a full shadow-map pass: only tall things cast.
        private static void SmallPlantsWithoutShadows(Transform dressed)
        {
            foreach (var group in new[] { "Bosque", "Jardin", "DetallesSuelo", "ObjetosTravesura" })
            {
                var root = dressed.Find(group);
                if (root == null)
                    continue;
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                    if (renderer.bounds.size.y < 1.6f)
                        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // Big plants within reach are solid: a capsule around the stem (the root mesh), so nobody walks through a parasol,
        // a mushroom or a tree fern. Caps and crowns stay soft. Colliders also keep these plants out of the merged decoration.
        private static readonly string[] Stems = { "Parasol", "Seta", "Retorcido", "HelechoArboreo", "PalmaBotella", "PinoCaramelo", "ArbolPiruleta" };

        private static void SolidStems(Transform dressed)
        {
            foreach (var group in new[] { "Plantas", "Jardin", "Bosque" })
            {
                var root = dressed.Find(group);
                if (root == null)
                    continue;
                for (var c = 0; c < root.childCount; c++)
                {
                    var plant = root.GetChild(c);
                    if (System.Array.IndexOf(Stems, plant.name) < 0 || EdgeDistance(new Vector2(plant.position.x, plant.position.z)) > 2.5f)
                        continue;
                    var filter = plant.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null || plant.GetComponent<Collider>() != null)
                        continue;

                    var bounds = filter.sharedMesh.bounds;
                    var capsule = plant.gameObject.AddComponent<CapsuleCollider>();
                    capsule.direction = 1;
                    capsule.center = new Vector3(bounds.center.x, bounds.size.y * 0.5f + bounds.min.y, bounds.center.z);
                    capsule.height = bounds.size.y;
                    capsule.radius = Mathf.Clamp(Mathf.Min(bounds.size.x, bounds.size.z) * 0.5f, 0.12f, 0.35f);
                }
            }
        }

        private static void PrepareStyleAssets()
        {
            S.EnsureFolder(PlantMeshFactory.Folder);
            S.BuildMaterials();
            S.BuildCarnivoreMeshes();
            S.BuildMushroomMeshes();
            S.BuildMushroomVariants();
            // Ferns are the most repeated mesh: 12 segments per frond near the players, 6 deep in the forest.
            _fernA = PlantMeshFactory.Rosette("Helecho_A12", 11, 16, 1f, 0.2f, 0.22f, 38f, -38f, 12);
            _fernB = PlantMeshFactory.Rosette("Helecho_B12", 23, 13, 0.8f, 0.17f, 0.28f, 38f, -38f, 12);
            _fernALow = PlantMeshFactory.Rosette("Helecho_A6", 11, 12, 1f, 0.2f, 0.22f, 38f, -38f, 6);
            _fernBLow = PlantMeshFactory.Rosette("Helecho_B6", 23, 10, 0.8f, 0.17f, 0.28f, 38f, -38f, 6);
            _crown = PlantMeshFactory.Rosette("Helecho_Copa", 57, 15, 2.3f, 0.36f, 0.2f, 30f, -55f);
            var trunk = new List<Vector3>();
            for (var i = 0; i <= 12; i++)
            {
                var t = i / 12f;
                trunk.Add(new Vector3(Mathf.Sin(t * 2.2f) * 0.25f, 3.5f * t, Mathf.Sin(t * 1.4f) * 0.15f));
            }

            S._treeFernSpine = trunk;
            S._bracketMesh = PlantMeshFactory.Lobe("Repisa", 1.3f, 0.85f, 0.16f);
            PrepareTrees();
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
