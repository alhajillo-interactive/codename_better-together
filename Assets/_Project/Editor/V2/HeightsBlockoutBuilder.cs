// V2 editor tool: GnoMore/V2/Construir blockout de Alturas. Builds Scenes/V2/Alturas.unity from Docs/v2/nivel-D-alturas.md and
// mapa-D-alturas.svg: a 24 x 20 m camp where every surface sits at one of the design floors (0.45 / 0.9-1.4 / 1.9-2.4 / 3-3.5 m),
// the world helpers (parasol staircase, puffballs, leaf see-saw, pitcher geysers, closed flytrap heads), the 8 prank spots, and
// a test walker that can be the gnome or the camper. World coordinates are the ones in the design doc. Idempotent.
using BetterTogether.Diagnostics;
using BetterTogether.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BetterTogether.EditorTools.V2
{
    public static class HeightsBlockoutBuilder
    {
        private const string LogPrefix = "[HeightsBlockoutBuilder]";
        private const string ScenePath = "Assets/_Project/Scenes/V2/Alturas.unity";
        private const float Width = 24f;
        private const float Depth = 20f;

        private static Material _ground, _border, _caravan, _awning, _cab, _wood, _table, _cooler, _fire, _stem, _cap, _capBig, _bounce,
            _leaf, _trap, _pitcher, _fern, _trunk, _prank, _ink, _sand;

        [MenuItem("GnoMore/V2/Construir blockout de Alturas")]
        public static void Build()
        {
            if (SceneManager.GetActiveScene().isDirty)
            {
                Debug.LogError($"{LogPrefix} Save or discard the open scene first.");
                return;
            }

            LoadMaterials();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            StyleTestBuilder.SetupLightingAndSky();
            RenderSettings.fogStartDistance = 22f;
            RenderSettings.fogEndDistance = 150f;

            var root = new GameObject("Alturas").transform;
            Floor(root);
            Camp(root);
            West(root);
            South(root);
            East(root);
            Pranks(root);
            Player(root);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"{LogPrefix} {ScenePath} built.");
        }

        private static void LoadMaterials()
        {
            _ground = M("M2_Cesped"); _border = M("M2_PinoTurquesa"); _caravan = M("M2_Vainilla"); _awning = M("M2_Menta");
            _cab = M("M2_Coral"); _wood = M("M2_Lila"); _table = M("M2_Vainilla"); _cooler = M("M2_Menta"); _fire = M("M2_Coral");
            _stem = M("M2P_ParasolPie"); _cap = M("M2P_ParasolSombrero"); _capBig = M("M2P_FarolilloSombrero"); _bounce = M("M2P_Bejin");
            _leaf = M("M2P_TrampaHoja"); _trap = M("M2P_TrampaPiel"); _pitcher = M("M2P_Jarra"); _fern = M("M2P_HelechoTurquesa");
            _trunk = M("M2P_TroncoHelecho"); _prank = M("M2_Limon"); _ink = M("M2_Berenjena"); _sand = M("M2_Tierra");
        }

        private static Material M(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/V2/{name}.mat");
            if (material == null)
                Debug.LogWarning($"{LogPrefix} Missing {name}: build the style scene first.");
            return material;
        }

        // ---------- Areas ----------

        private static void Floor(Transform root)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Suelo";
            floor.transform.SetParent(root);
            floor.transform.localScale = new Vector3(10f, 1f, 10f);
            floor.GetComponent<Renderer>().sharedMaterial = _ground;
            Disc(root, "ClaroFogata", new Vector3(0f, 0.005f, 0f), 3.2f, 0.01f, _sand, false);

            const float t = 2f;
            const float h = 4f;
            Box(root, "Borde", new Vector3(0f, h / 2f, Depth / 2f + t / 2f), new Vector3(Width + 2 * t, h, t), _border);
            Box(root, "Borde", new Vector3(0f, h / 2f, -Depth / 2f - t / 2f), new Vector3(Width + 2 * t, h, t), _border);
            Box(root, "Borde", new Vector3(Width / 2f + t / 2f, h / 2f, 0f), new Vector3(t, h, Depth), _border);
            Box(root, "Borde", new Vector3(-Width / 2f - t / 2f, h / 2f, 0f), new Vector3(t, h, Depth), _border);
        }

        private static void Camp(Transform root)
        {
            var camp = Group(root, "Campamento");

            // Caravan: roof at 2.4 m, awning at 1.9 m facing the fire, cab at 1.0 m, antenna to 2.9 m.
            Box(camp, "Caravana", new Vector3(0f, 1.2f, 5f), new Vector3(5.2f, 2.4f, 2.3f), _caravan);
            Box(camp, "Toldo", new Vector3(0f, 1.9f, 3.1f), new Vector3(4f, 0.08f, 1.5f), _awning);
            foreach (var x in new[] { -1.9f, 1.9f })
                Cylinder(camp, "PosteToldo", new Vector3(x, 0.95f, 2.4f), new Vector3(0.08f, 0.95f, 0.08f), _ink, false);
            Box(camp, "Cabina", new Vector3(3.15f, 0.5f, 5f), new Vector3(1.1f, 1.0f, 1.8f), _cab);
            Cylinder(camp, "Antena", new Vector3(-1.5f, 2.65f, 5.5f), new Vector3(0.06f, 0.25f, 0.06f), _ink, false);

            // Camper ladder on the back: 4 steps of 0.6 m (one camper jump each, too tall for a gnome alone).
            for (var i = 0; i < 4; i++)
                Box(camp, "EscalonCampista", new Vector3(1.2f, 0.3f * (i + 1), 6.4f + (3 - i) * 0.5f), new Vector3(1.2f, 0.6f * (i + 1), 0.5f), _wood);

            // Vine on the west wall: marked only (climbing comes with the real gnome).
            Box(camp, "Enredadera", new Vector3(-2.62f, 1.2f, 5f), new Vector3(0.05f, 2.4f, 0.8f), _leaf, false);

            // Fire, grill, seat logs.
            Disc(camp, "Fogata", new Vector3(0f, 0.15f, 0f), 0.6f, 0.3f, _fire);
            Box(camp, "Parrilla", new Vector3(1.2f, 0.45f, 0f), new Vector3(0.8f, 0.9f, 0.6f), _ink);
            Box(camp, "TroncoAsiento", new Vector3(-1.5f, 0.225f, 1.5f), new Vector3(1.4f, 0.45f, 0.45f), _wood);
            Box(camp, "TroncoAsiento", new Vector3(1.5f, 0.225f, -1.5f), new Vector3(1.4f, 0.45f, 0.45f), _wood);

            // Table 0.75 m with chairs 0.45 m, cooler 0.45 m.
            Box(camp, "Mesa", new Vector3(-4f, 0.375f, -1f), new Vector3(1.6f, 0.75f, 0.9f), _table);
            Box(camp, "Silla", new Vector3(-4f, 0.225f, -2f), new Vector3(0.5f, 0.45f, 0.5f), _wood);
            Box(camp, "Silla", new Vector3(-4f, 0.225f, 0f), new Vector3(0.5f, 0.45f, 0.5f), _wood);
            Box(camp, "Hielera", new Vector3(-3f, 0.225f, 1.5f), new Vector3(0.8f, 0.45f, 0.5f), _cooler);
        }

        private static void West(Transform root)
        {
            var west = Group(root, "SetasYHelecho");

            // Parasol staircase, measured in the blockout: the first step needs a tower of 2 (1.3 m); after that each cap is 0.4 m
            // higher (one solo gnome jump) with a 0.6 m gap so you arc over the next rim instead of hitting it with your head.
            Parasol(west, new Vector3(-9f, 0f, -2f), 1.3f, 1.0f, _cap);
            Parasol(west, new Vector3(-10.4f, 0f, 0.2f), 1.7f, 1.0f, _cap);
            Parasol(west, new Vector3(-9.8f, 0f, 2.7f), 2.1f, 1.0f, _cap);
            Parasol(west, new Vector3(-7.6f, 0f, 4.4f), 2.5f, 0.9f, _cap);

            // Giant parasol over the fire: cap at 3.5 m, stem off to the side so the cap overhangs the fire.
            Cylinder(west, "PieParasolGigante", new Vector3(-2.2f, 1.75f, -2f), new Vector3(0.35f, 1.75f, 0.35f), _stem);
            Disc(west, "ParasolGigante", new Vector3(-1f, 3.5f, -1f), 2.2f, 0.15f, _capBig);

            // Tree fern: crown platform at 3 m; clothesline 2 m from the caravan corner to the fern.
            // Tree fern crown at 2.9 m: the top of the staircase.
            Cylinder(west, "TroncoHelecho", new Vector3(-9f, 1.45f, 7.5f), new Vector3(0.5f, 1.45f, 0.5f), _trunk);
            Disc(west, "CopaHelecho", new Vector3(-9f, 2.9f, 7.5f), 1.8f, 0.12f, _fern);
            Cylinder(west, "PosteTendedero", new Vector3(-3f, 1f, 6.5f), new Vector3(0.1f, 1f, 0.1f), _ink);
            var from = new Vector3(-3f, 2f, 6.5f);
            var to = new Vector3(-8.6f, 2f, 7.3f);
            var rope = Box(west, "CuerdaTendedero", (from + to) / 2f, new Vector3(0.08f, 0.06f, Vector3.Distance(from, to)), _ink);
            rope.transform.rotation = Quaternion.LookRotation(to - from);
        }

        private static void South(Transform root)
        {
            var south = Group(root, "Rebotes");

            // Puffballs: +2.5 m. The big one by the table is the spore prank (lower bounce).
            Pad(south, "Bejin", new Vector3(-3f, 0.3f, -6f), 1.2f, 0.6f, _bounce, 2.5f, Vector3.zero);
            Pad(south, "Bejin", new Vector3(2f, 0.3f, -6.5f), 0.8f, 0.6f, _bounce, 2.5f, Vector3.zero);
            Pad(south, "BejinEsporas", new Vector3(-6f, 0.225f, -3f), 0.9f, 0.45f, _bounce, 1.5f, Vector3.zero);

            // Leaf see-saw: lands you 3 m up toward the giant parasol.
            var leaf = Box(south, "Balancin", new Vector3(4.5f, 0.35f, -4.5f), new Vector3(3.2f, 0.12f, 0.9f), _leaf);
            leaf.transform.rotation = Quaternion.Euler(0f, -18f, 8f);
            Disc(south, "PiedraBalancin", new Vector3(4.5f, 0.15f, -4.5f), 0.4f, 0.3f, _cab);
            var toParasol = new Vector3(-1f, 0f, -1f) - new Vector3(4.5f, 0f, -4.5f);
            leaf.AddComponent<LaunchPad>().Configure(3.8f, toParasol.normalized * 5.5f);
        }

        private static void East(Transform root)
        {
            var east = Group(root, "Carnivoras");

            // Closed flytrap heads: platforms at 2.2 m.
            foreach (var p in new[] { new Vector3(8f, 0f, 1f), new Vector3(9f, 0f, -3f), new Vector3(7f, 0f, -6f) })
            {
                Cylinder(east, "TalloTrampa", p + Vector3.up * 1.1f, new Vector3(0.25f, 1.1f, 0.25f), _leaf);
                Disc(east, "CabezaTrampa", p + Vector3.up * 2.2f, 0.85f, 0.25f, _trap);
            }

            // Pitcher geysers: +3 m.
            Pad(east, "JarraGeiser", new Vector3(10f, 0.6f, 2f), 0.55f, 1.2f, _pitcher, 3f, Vector3.zero);
            Pad(east, "JarraGeiser", new Vector3(6f, 0.6f, 3f), 0.55f, 1.2f, _pitcher, 3f, Vector3.zero);

            Box(east, "Jaula", new Vector3(9f, 0.6f, 7f), new Vector3(1.2f, 1.2f, 1.2f), _ink);
            Disc(east, "EntradaGnoma", new Vector3(-11f, 0.01f, -9f), 0.6f, 0.02f, _ink, false);
        }

        private static void Pranks(Transform root)
        {
            var pranks = Group(root, "Travesuras");
            // Small yellow markers at each prank spot and height (numbers as in the design doc).
            Marker(pranks, 1, new Vector3(-1.5f, 2.95f, 5.5f));
            Marker(pranks, 2, new Vector3(-0.6f, 3.65f, -0.6f));
            Marker(pranks, 3, new Vector3(-9f, 3.05f, 7.5f));
            Marker(pranks, 4, new Vector3(3.15f, 1.05f, 5f));
            Marker(pranks, 5, new Vector3(-5.8f, 1.7f, 6.9f));
            Marker(pranks, 6, new Vector3(8f, 2.4f, 1f));
            Marker(pranks, 7, new Vector3(1.2f, 0.95f, 0f));
            Marker(pranks, 8, new Vector3(-6f, 0.5f, -3f));
        }

        private static void Player(Transform root)
        {
            var player = new GameObject("Jugador");
            player.transform.SetParent(root);
            player.transform.position = new Vector3(-10.5f, 0.05f, -8.5f);
            player.AddComponent<CharacterController>();
            player.AddComponent<PlantToucher>();
            var gnome = StyleTestBuilder.ModelConverted(player.transform, "gnomo1", "Prefabs/Gnome", player.transform.position, 0.9f, 0f);
            var camper = StyleTestBuilder.ModelConverted(player.transform, "campista", "Prefabs/Camper", player.transform.position, 1.75f, 0f);
            player.AddComponent<HeightTestWalker>().Configure(gnome, camper);
            new GameObject("InteraccionPlantas").AddComponent<PlantInteractionHub>();

            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = new Vector3(-7f, 6f, -14f);
                camera.transform.LookAt(new Vector3(0f, 1.5f, 0f));
            }
        }

        // ---------- Helpers ----------

        private static void Parasol(Transform parent, Vector3 basePosition, float height, float radius, Material cap)
        {
            Cylinder(parent, "PieParasol", basePosition + Vector3.up * (height / 2f), new Vector3(0.22f, height / 2f, 0.22f), _stem);
            Disc(parent, $"Parasol_{height:0.0}", basePosition + Vector3.up * height, radius, 0.12f, cap);
        }

        private static void Pad(Transform parent, string name, Vector3 centre, float radius, float height, Material material, float launch, Vector3 push)
        {
            var pad = Disc(parent, name, centre, radius, height, material);
            pad.AddComponent<LaunchPad>().Configure(launch, push);
        }

        private static void Marker(Transform parent, int number, Vector3 position)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = $"Travesura_{number}";
            Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.transform.SetParent(parent);
            marker.transform.position = position;
            marker.transform.localScale = Vector3.one * 0.3f;
            marker.GetComponent<Renderer>().sharedMaterial = _prank;
        }

        private static Transform Group(Transform root, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(root);
            return group;
        }

        private static GameObject Box(Transform parent, string name, Vector3 centre, Vector3 size, Material material, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = centre;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject Cylinder(Transform parent, string name, Vector3 centre, Vector3 halfScale, Material material, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = centre;
            go.transform.localScale = new Vector3(halfScale.x * 2f, halfScale.y, halfScale.z * 2f);
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            else
                ReplaceWithMeshCollider(go);
            return go;
        }

        /// <summary>A flat cylinder whose top face is at <paramref name="centre"/>.y + thickness / 2.</summary>
        private static GameObject Disc(Transform parent, string name, Vector3 centre, float radius, float thickness, Material material, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = centre;
            go.transform.localScale = new Vector3(radius * 2f, thickness / 2f, radius * 2f);
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            else
                ReplaceWithMeshCollider(go);
            return go;
        }

        // The primitive cylinder's capsule collider rounds the top; a convex mesh collider keeps the platform flat.
        private static void ReplaceWithMeshCollider(GameObject go)
        {
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var mesh = go.AddComponent<MeshCollider>();
            mesh.convex = true;
        }
    }
}
