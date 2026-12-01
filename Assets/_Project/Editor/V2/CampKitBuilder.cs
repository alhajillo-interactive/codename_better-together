// V2 editor tool: the camper's "city camping" kit for the heights camp: folding table, two chairs, a gas grill and a tech dome
// tent. Like the motorhome (CaravanCartoonBuilder), it is the city dropped in the forest: brushed aluminium, white laminate,
// smoked panels and LEDs in the camper's city palette (greys and safety colours), plus the gadgets nobody needs in a forest
// (laptop on the table, energy drink in the armrest, a propane grill with an ignition LED, a geodesic glamping dome with
// solar panels and a generator). Same palette material as the motorhome, one mesh per piece, visual only.
// Every piece hugs the measured design colliders of HeightsBlockoutBuilder, which stay as they are: table top 0.72 m
// (1.2 x 0.7), chair seat 0.42 m and back 0.85 m, grill grate 0.85 m (0.7 x 0.5), dome tent 1.2 m (its collider is a 1.2 m sphere).
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using C = BetterTogether.EditorTools.V2.CaravanCartoonBuilder.C;
using Kit = BetterTogether.EditorTools.V2.CaravanCartoonBuilder.Kit;

namespace BetterTogether.EditorTools.V2
{
    public static class CampKitBuilder
    {
        private const string PrefabFolder = "Assets/_Project/Prefabs/V2";
        private const string MeshPath = "Assets/_Project/Models/V2/Caravana/Camping_Mallas.asset";

        public const string TablePath = PrefabFolder + "/Camping_Mesa.prefab";
        public const string ChairPath = PrefabFolder + "/Camping_Silla.prefab";
        public const string GrillPath = PrefabFolder + "/Camping_Parrilla.prefab";
        public const string TentPath = PrefabFolder + "/Camping_Tienda.prefab";

        // Design measures (HeightsBlockoutBuilder): the colliders these meshes dress.
        private const float TableTop = 0.72f, TableHalfX = 0.6f, TableHalfZ = 0.35f;
        private const float Seat = 0.42f, BackTop = 0.86f;
        private const float GrillTop = 0.85f, GrillHalfX = 0.35f, GrillHalfZ = 0.25f;
        // The tent's design collider is a sphere collider on a non-uniformly scaled sphere, so it is really a 1.2 m sphere: the dome is round.
        private const float TentHeight = 1.2f, TentHalfX = 1.2f, TentHalfZ = 1.2f;

        [MenuItem("GnoMore/V2/Construir kit de camping")]
        public static void BuildMenu() => Build();

        /// <summary>Loads the kit prefabs, building them first if any is missing.</summary>
        public static (GameObject table, GameObject chair, GameObject grill, GameObject tent) LoadOrBuild()
        {
            var table = AssetDatabase.LoadAssetAtPath<GameObject>(TablePath);
            var chair = AssetDatabase.LoadAssetAtPath<GameObject>(ChairPath);
            var grill = AssetDatabase.LoadAssetAtPath<GameObject>(GrillPath);
            var tent = AssetDatabase.LoadAssetAtPath<GameObject>(TentPath);
            if (table == null || chair == null || grill == null || tent == null)
                return Build();
            return (table, chair, grill, tent);
        }

        public static (GameObject table, GameObject chair, GameObject grill, GameObject tent) Build()
        {
            var material = CaravanCartoonBuilder.SharedMaterial();
            var table = new Kit();
            Table(table);
            var chair = new Kit();
            Chair(chair);
            var grill = new Kit();
            Grill(grill);
            var tent = new Kit();
            Tent(tent);

            var meshes = new List<Mesh>
            {
                table.Build("Camping_Mesa"), chair.Build("Camping_Silla"), grill.Build("Camping_Parrilla"), tent.Build("Camping_Tienda"),
            };
            if (File.Exists(MeshPath))
                AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.CreateAsset(meshes[0], MeshPath);
            for (var i = 1; i < meshes.Count; i++)
                AssetDatabase.AddObjectToAsset(meshes[i], MeshPath);
            AssetDatabase.SaveAssets();

            var result = (Save(TablePath, meshes[0], material), Save(ChairPath, meshes[1], material), Save(GrillPath, meshes[2], material), Save(TentPath, meshes[3], material));
            var triangles = 0;
            foreach (var mesh in meshes)
                triangles += mesh.triangles.Length / 3;
            Debug.Log($"[CampKit] Camping kit built in {PrefabFolder}: 4 prefabs, {triangles} triangles, 1 material.");
            return result;
        }

        private static GameObject Save(string path, Mesh mesh, Material material)
        {
            var go = new GameObject(Path.GetFileNameWithoutExtension(path));
            try
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                return PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ---------------- table ----------------

        private static void Table(Kit k)
        {
            // Roll-top aluminium table: white laminate top with a brushed steel rim and an orange edge band, X legs.
            k.Colour = C.Body;
            k.Box(new Vector3(0f, TableTop - 0.02f, 0f), new Vector3(TableHalfX * 2f - 0.04f, 0.04f, TableHalfZ * 2f - 0.04f), Quaternion.identity);
            k.Colour = C.Steel;
            foreach (var z in new[] { -TableHalfZ + 0.015f, TableHalfZ - 0.015f })
                k.Box(new Vector3(0f, TableTop - 0.025f, z), new Vector3(TableHalfX * 2f, 0.05f, 0.03f), Quaternion.identity);
            foreach (var x in new[] { -TableHalfX + 0.015f, TableHalfX - 0.015f })
                k.Box(new Vector3(x, TableTop - 0.025f, 0f), new Vector3(0.03f, 0.05f, TableHalfZ * 2f), Quaternion.identity);
            k.Colour = C.Orange;
            k.Box(new Vector3(0f, TableTop - 0.03f, -TableHalfZ - 0.001f), new Vector3(TableHalfX * 2f - 0.06f, 0.012f, 0.004f), Quaternion.identity);
            // Slat lines of the roll-top.
            k.Colour = C.Graphite;
            for (var i = 1; i < 8; i++)
                k.Box(new Vector3(-TableHalfX + i * 0.15f, TableTop + 0.0005f, 0f), new Vector3(0.006f, 0.002f, TableHalfZ * 2f - 0.08f), Quaternion.identity);

            k.Colour = C.Steel;
            foreach (var x in new[] { -TableHalfX + 0.08f, TableHalfX - 0.08f })
            {
                var top = TableTop - 0.05f;
                k.Tube(new[] { new Vector3(x, 0.02f, -0.3f), new Vector3(x, top, 0.28f) }, 0.02f, 6);
                k.Tube(new[] { new Vector3(x, 0.02f, 0.3f), new Vector3(x, top, -0.28f) }, 0.02f, 6);
                k.Colour = C.Chrome;
                k.SphereCap(new Vector3(x - 0.025f, top * 0.5f, 0f), Vector3.left, 0.03f, 70f, 8, 1);
                k.Colour = C.Rubber;
                foreach (var z in new[] { -0.3f, 0.3f })
                    k.Box(new Vector3(x, 0.015f, z), new Vector3(0.06f, 0.03f, 0.08f), Quaternion.identity);
                k.Colour = C.Steel;
            }

            k.Capsule(new Vector3(-TableHalfX + 0.08f, 0.14f, 0f), new Vector3(TableHalfX - 0.08f, 0.14f, 0f), 0.016f, 6);

            // City gadgets, flat and in the corners (gnomes stand on the table): an open laptop with a cyan screen,
            // a phone and a takeaway coffee with an orange sleeve.
            var laptop = new Vector3(-0.36f, TableTop, -0.14f);
            k.Colour = C.Graphite;
            k.Box(laptop + new Vector3(0f, 0.008f, 0f), new Vector3(0.3f, 0.016f, 0.2f), Quaternion.identity);
            var hinge = laptop + new Vector3(0f, 0.016f, 0.1f);
            var screenTilt = Quaternion.Euler(-12f, 0f, 0f);
            k.Box(hinge + screenTilt * new Vector3(0f, 0.1f, 0.005f), new Vector3(0.3f, 0.2f, 0.012f), screenTilt);
            k.Colour = C.Led;
            k.Box(hinge + screenTilt * new Vector3(0f, 0.1f, -0.002f), new Vector3(0.27f, 0.17f, 0.004f), screenTilt);
            k.Colour = C.Tint;
            k.Box(laptop + new Vector3(0f, 0.017f, -0.02f), new Vector3(0.24f, 0.002f, 0.09f), Quaternion.identity);
            k.Box(new Vector3(0.05f, TableTop + 0.005f, -0.22f), new Vector3(0.08f, 0.01f, 0.15f), Quaternion.Euler(0f, 20f, 0f));
            var cup = new Vector3(-0.5f, TableTop, 0.22f);
            k.Colour = C.Body;
            k.Capsule(cup + Vector3.up * 0.02f, cup + Vector3.up * 0.13f, 0.04f, 10);
            k.Colour = C.Orange;
            k.Capsule(cup + Vector3.up * 0.06f, cup + Vector3.up * 0.09f, 0.043f, 10);
        }

        // ---------------- chair ----------------

        private static void Chair(Kit k)
        {
            // Aluminium director's chair (sitter faces +Z): X legs, orange mesh seat, gunmetal back with an orange stripe, padded
            // armrests with a cup holder and an energy drink.
            const float halfX = 0.25f;
            k.Colour = C.Steel;
            foreach (var x in new[] { -halfX, halfX })
            {
                k.Tube(new[] { new Vector3(x, 0.02f, -0.2f), new Vector3(x, Seat - 0.03f, 0.2f) }, 0.016f, 6);
                k.Tube(new[] { new Vector3(x, 0.02f, 0.2f), new Vector3(x, Seat - 0.03f, -0.2f) }, 0.016f, 6);
                k.Capsule(new Vector3(x, Seat - 0.02f, -0.22f), new Vector3(x, Seat - 0.02f, 0.22f), 0.018f, 6);
                k.Tube(new[] { new Vector3(x, Seat - 0.02f, -0.21f), new Vector3(x, BackTop, -0.25f) }, 0.016f, 6);
                k.Tube(new[] { new Vector3(x, Seat - 0.02f, 0.2f), new Vector3(x, Seat + 0.2f, 0.18f) }, 0.014f, 6);
                k.Colour = C.Rubber;
                foreach (var z in new[] { -0.2f, 0.2f })
                    k.Box(new Vector3(x, 0.012f, z), new Vector3(0.045f, 0.025f, 0.06f), Quaternion.identity);
                k.Colour = C.Graphite;
                k.Box(new Vector3(x + 0.03f * Mathf.Sign(x), Seat + 0.21f, -0.01f), new Vector3(0.09f, 0.035f, 0.42f), Quaternion.identity);
                k.Colour = C.Steel;
            }

            k.Colour = C.Orange;
            k.Box(new Vector3(0f, Seat - 0.015f, 0f), new Vector3(halfX * 2f - 0.02f, 0.03f, 0.44f), Quaternion.Euler(-4f, 0f, 0f));
            var backTilt = Quaternion.Euler(-8f, 0f, 0f);
            var backCentre = new Vector3(0f, (Seat + BackTop) / 2f + 0.05f, -0.235f);
            k.Colour = C.Gunmetal;
            k.Box(backCentre, new Vector3(halfX * 2f - 0.02f, 0.3f, 0.025f), backTilt);
            k.Colour = C.Orange;
            k.Box(backCentre + backTilt * new Vector3(0f, 0.08f, 0.014f), new Vector3(halfX * 2f - 0.04f, 0.035f, 0.004f), backTilt);

            // Cup holder in the right armrest with a can (the camper's energy drink).
            var holder = new Vector3(halfX + 0.04f, Seat + 0.23f, 0.12f);
            k.Colour = C.Gunmetal;
            k.Ring(holder, Vector3.up, 0.04f, 0.008f, 12, 4);
            k.Colour = C.Led;
            k.Capsule(holder + Vector3.down * 0.04f, holder + Vector3.up * 0.07f, 0.032f, 10);
            k.Colour = C.Orange;
            k.Capsule(holder + Vector3.up * 0.01f, holder + Vector3.up * 0.035f, 0.034f, 10);
        }

        // ---------------- grill ----------------

        private static void Grill(Kit k)
        {
            // Stainless gas grill on a cart: firebox with the grate at the design height, lid open behind (hinged at +Z), control
            // panel with three knobs and an ignition LED, a fold-out side shelf and a propane tank underneath.
            const float boxBottom = 0.5f;
            k.Colour = C.Steel;
            k.Box(new Vector3(0f, (boxBottom + GrillTop - 0.03f) / 2f, 0f), new Vector3(0.62f, GrillTop - 0.03f - boxBottom, 0.46f), Quaternion.identity);
            k.Colour = C.Gunmetal;
            k.Box(new Vector3(0f, GrillTop - 0.02f, 0f), new Vector3(0.64f, 0.02f, 0.48f), Quaternion.identity);
            k.Colour = C.Graphite;
            for (var i = 0; i < 8; i++)
            {
                var x = -0.27f + i * 0.077f;
                k.Capsule(new Vector3(x, GrillTop - 0.006f, -0.21f), new Vector3(x, GrillTop - 0.006f, 0.21f), 0.008f, 5);
            }

            // Open lid, hinged at the back edge, leaning back a little; chrome handle and an orange thermometer.
            var lidTilt = Quaternion.Euler(-12f, 0f, 0f);
            var hinge = new Vector3(0f, GrillTop - 0.01f, 0.24f);
            k.Colour = C.Chrome;
            k.Box(hinge + lidTilt * new Vector3(0f, 0.2f, 0.02f), new Vector3(0.64f, 0.4f, 0.04f), lidTilt);
            k.Colour = C.Gunmetal;
            k.Box(hinge + lidTilt * new Vector3(0f, 0.2f, -0.002f), new Vector3(0.58f, 0.34f, 0.01f), lidTilt);
            k.Colour = C.Chrome;
            k.Capsule(hinge + lidTilt * new Vector3(-0.2f, 0.42f, 0.06f), hinge + lidTilt * new Vector3(0.2f, 0.42f, 0.06f), 0.015f, 6);
            k.Colour = C.Orange;
            k.Ring(hinge + lidTilt * new Vector3(0f, 0.3f, 0.045f), lidTilt * Vector3.forward, 0.035f, 0.008f, 12, 4);

            // Control panel and knobs facing the fire (-Z).
            k.Colour = C.Gunmetal;
            k.Box(new Vector3(0f, boxBottom + 0.07f, -0.245f), new Vector3(0.62f, 0.12f, 0.03f), Quaternion.Euler(12f, 0f, 0f));
            foreach (var x in new[] { -0.18f, 0f, 0.18f })
            {
                k.Colour = C.Chrome;
                k.SphereCap(new Vector3(x, boxBottom + 0.07f, -0.27f), Vector3.back, 0.03f, 80f, 8, 2);
                k.Colour = C.Orange;
                k.Box(new Vector3(x, boxBottom + 0.09f, -0.29f), new Vector3(0.008f, 0.025f, 0.008f), Quaternion.identity);
            }

            k.Colour = C.Led;
            k.SphereCap(new Vector3(0.27f, boxBottom + 0.1f, -0.265f), Vector3.back, 0.012f, 80f, 6, 1);

            // Side shelf (only a little past the design box) and its brace.
            k.Colour = C.Graphite;
            k.Box(new Vector3(0.38f, GrillTop - 0.05f, 0f), new Vector3(0.12f, 0.02f, 0.4f), Quaternion.identity);
            k.Colour = C.Steel;
            k.Tube(new[] { new Vector3(0.31f, GrillTop - 0.2f, 0f), new Vector3(0.43f, GrillTop - 0.06f, 0f) }, 0.01f, 5);

            // Cart: four legs, a bottom shelf and the propane tank on it.
            foreach (var x in new[] { -0.28f, 0.28f })
            foreach (var z in new[] { -0.2f, 0.2f })
            {
                k.Colour = C.Steel;
                k.Tube(new[] { new Vector3(x, 0.03f, z), new Vector3(x, boxBottom, z) }, 0.018f, 6);
                k.Colour = C.Rubber;
                k.Box(new Vector3(x, 0.015f, z), new Vector3(0.05f, 0.03f, 0.05f), Quaternion.identity);
            }

            k.Colour = C.Gunmetal;
            k.Box(new Vector3(0f, 0.12f, 0f), new Vector3(0.6f, 0.02f, 0.44f), Quaternion.identity);
            k.Colour = C.Body;
            k.Capsule(new Vector3(-0.1f, 0.15f, 0f), new Vector3(-0.1f, 0.42f, 0f), 0.11f, 12);
            k.Colour = C.Orange;
            k.Capsule(new Vector3(-0.1f, 0.33f, 0f), new Vector3(-0.1f, 0.36f, 0f), 0.113f, 12);
            k.Colour = C.Chrome;
            k.Capsule(new Vector3(-0.1f, 0.43f, 0f), new Vector3(-0.1f, 0.47f, 0f), 0.025f, 6);
        }

        // ---------------- tent ----------------

        // Point on the tent in its local frame (door towards +Z): azimuth in degrees from +Z, height and radius.
        private static Vector3 P(float azimuth, float y, float r) => new(Mathf.Sin(azimuth * Mathf.Deg2Rad) * r, y, Mathf.Cos(azimuth * Mathf.Deg2Rad) * r);

        private static void Tent(Kit k)
        {
            // Glamping geodesic dome: the forest is all soft curves, the camper's tent is all straight lines. Flat triangular
            // panels (plastic white, smoked windows, solar cells) on an aluminium frame with chrome hubs, a hazard-striped
            // plinth, a safety-orange canopy over the door and a hazard-yellow generator wired into it (he cannot camp without
            // a socket). Inside the design collider, a 1.2 m sphere: the flat steel top is the 1.2 m landing.
            // Built with the door at +Z, then turned to face the fire (from (-7.5, 3.5) towards (0, 0)).
            k.M = Matrix4x4.Rotate(Quaternion.Euler(0f, 115f, 0f));
            const int n = 8;
            var r0 = new Vector3[n];
            var r1 = new Vector3[n];
            var r2 = new Vector3[n];
            for (var i = 0; i < n; i++)
            {
                r0[i] = P(22.5f + 45f * i, 0.1f, 1.0f);
                r1[i] = P(45f * i, 0.7f, 0.9f);
                r2[i] = P(22.5f + 45f * i, TentHeight, 0.42f);
            }

            Vector3 Prev(Vector3[] ring, int i) => ring[(i + n - 1) % n];
            Vector3 Next(Vector3[] ring, int i) => ring[(i + 1) % n];

            // Lower band: an upward triangle under each r1 node (j = 0 is the door), a downward one between them.
            for (var j = 0; j < n; j++)
            {
                if (j != 0)
                    Facet(k, Prev(r0, j), r0[j], r1[j], j == 2 || j == 6 ? C.Tint : C.Body);
                Facet(k, r1[j], Next(r1, j), r0[j], j == 5 ? C.Steel : C.Body);
            }

            // Upper band: a skylight over the door, three solar panels on the sunny side.
            for (var j = 0; j < n; j++)
            {
                Facet(k, r1[j], Next(r1, j), r2[j], j == 0 ? C.Tint : j == 3 ? C.Solar : C.Body);
                Facet(k, Prev(r2, j), r2[j], r1[j], j == 1 || j == 6 ? C.Solar : C.Body);
            }

            // Flat steel top (walkable) with a red standby LED in the middle.
            k.Colour = C.Steel;
            var top = new Vector3(0f, TentHeight + 0.005f, 0f);
            for (var i = 0; i < n; i++)
                k.Panel(top, r2[i] + Vector3.up * 0.005f, Next(r2, i) + Vector3.up * 0.005f, Vector3.up);
            k.Colour = C.Tail;
            k.SphereCap(top, Vector3.up, 0.03f, 80f, 8, 2);

            // Frame: every edge is an aluminium strut, every node a chrome hub.
            k.Colour = C.Gunmetal;
            for (var i = 0; i < n; i++)
            {
                Strut(k, r0[i], Next(r0, i));
                Strut(k, r1[i], Next(r1, i));
                Strut(k, r2[i], Next(r2, i));
                Strut(k, Prev(r0, i), r1[i]);
                Strut(k, r0[i], r1[i]);
                Strut(k, r1[i], r2[i]);
                Strut(k, Next(r1, i), r2[i]);
            }

            k.Colour = C.Chrome;
            foreach (var ring in new[] { r0, r1, r2 })
            foreach (var v in ring)
                k.SphereCap(v, v - new Vector3(0f, 0.4f, 0f), 0.04f, 90f, 6, 2);

            // Hazard-striped plinth: 16 segments of yellow and graphite around the octagon.
            for (var i = 0; i < n * 2; i++)
            {
                var a = P(22.5f + 22.5f * i, 0f, 1.03f);
                var b = P(22.5f + 22.5f * (i + 1), 0f, 1.03f);
                var outward = (a + b) * 0.5f;
                k.Colour = i % 2 == 0 ? C.Amber : C.Graphite;
                k.Panel(a, b, b + Vector3.up * 0.12f, outward);
                k.Panel(a, b + Vector3.up * 0.12f, a + Vector3.up * 0.12f, outward);
            }

            // Door: smoked panel with an orange zip, under a safety-orange canopy on two steel poles, and a doormat.
            var doorLeft = Prev(r0, 0);
            var doorRight = r0[0];
            var apex = r1[0];
            var inward = new Vector3(0f, 0f, -0.02f);
            k.Colour = C.Tint;
            k.Panel(doorLeft + inward, doorRight + inward, apex + inward, Vector3.forward);
            k.Colour = C.Orange;
            var doorBase = (doorLeft + doorRight) * 0.5f;
            k.Tube(new[] { doorBase + Vector3.forward * 0.005f, Vector3.Lerp(doorBase, apex, 0.85f) + Vector3.forward * 0.005f }, 0.012f, 5);
            var canopyLeft = P(-32f, 0.6f, 1.04f);
            var canopyRight = P(32f, 0.6f, 1.04f);
            var canopyTop = apex + new Vector3(0f, 0.06f, 0.03f);
            k.Panel(canopyTop, canopyLeft, canopyRight, Vector3.up);
            k.Panel(canopyTop, canopyRight, canopyLeft, Vector3.down);
            k.Colour = C.Steel;
            foreach (var corner in new[] { canopyLeft, canopyRight })
                k.Tube(new[] { corner, new Vector3(corner.x, 0.01f, corner.z) }, 0.014f, 5);
            k.Colour = C.Led;
            k.Tube(new[] { canopyLeft + Vector3.down * 0.015f, canopyRight + Vector3.down * 0.015f }, 0.01f, 4);
            k.Colour = C.Rubber;
            k.Box(P(0f, 0.01f, 1.22f), new Vector3(0.6f, 0.02f, 0.36f), Quaternion.identity);

            // Generator beside the door: hazard yellow on a graphite base, exhaust with soot, an orange cable into the tent.
            var generator = P(68f, 0f, 0.98f);
            var turn = Quaternion.Euler(0f, 68f, 0f);
            k.Colour = C.Graphite;
            k.Box(generator + Vector3.up * 0.03f, new Vector3(0.36f, 0.06f, 0.26f), turn);
            k.Colour = C.Amber;
            k.Box(generator + Vector3.up * 0.19f, new Vector3(0.32f, 0.26f, 0.22f), turn);
            k.Colour = C.Graphite;
            k.Box(generator + Vector3.up * 0.2f + turn * new Vector3(0f, 0f, 0.112f), new Vector3(0.2f, 0.12f, 0.005f), turn);
            k.Colour = C.Chrome;
            var exhaust = generator + turn * new Vector3(0.17f, 0.12f, 0f);
            k.Tube(new[] { exhaust, exhaust + turn * new Vector3(0.07f, 0f, 0f) }, 0.018f, 6);
            k.Colour = C.Soot;
            k.Decal(null, generator + turn * new Vector3(0.3f, 0f, 0f), turn * Vector3.forward, turn * Vector3.right, Vector3.up, 0.32f, 0.26f, 2.2f, 0.004f);
            k.Colour = C.Orange;
            var plug = generator + turn * new Vector3(-0.17f, 0.15f, 0f);
            k.Tube(new[] { plug, plug + turn * new Vector3(-0.04f, -0.12f, 0f), P(55f, 0.02f, 0.96f), P(42f, 0.06f, 1.0f), P(40f, 0.2f, 0.98f) }, 0.012f, 5);
            k.M = Matrix4x4.identity;
        }

        /// <summary>A panel inset towards its centre and sunk a little, so the struts stand proud of the seams.</summary>
        private static void Facet(Kit k, Vector3 a, Vector3 b, Vector3 c, C colour)
        {
            var centre = (a + b + c) / 3f;
            var outward = centre - new Vector3(0f, 0.35f, 0f);
            var sink = outward.normalized * -0.012f;
            k.Colour = colour;
            k.Panel(Vector3.Lerp(centre, a, 0.96f) + sink, Vector3.Lerp(centre, b, 0.96f) + sink, Vector3.Lerp(centre, c, 0.96f) + sink, outward);
        }

        private static void Strut(Kit k, Vector3 a, Vector3 b) => k.Tube(new[] { a, b }, 0.02f, 6);
    }
}
