// Life and personality for the intro's sets (pass 3): an Andean valley worth stopping the car for (if he could see it).
// - A snow-capped volcano inspired by Cotopaxi on the horizon: a near-perfect cone with a flat crater top, glacier tongues
//   running down its flanks and a band of cloud around its waist.
// - The páramo and the farmland: a patchwork of fields (chakras) on the hills, golden tussock grass, chuquiragua bushes with
//   orange flowers, rows of eucalyptus, a whitewashed house with a red tile roof and a smoking chimney, a corral, a stream.
// - Animals: grazing llamas and sheep, a condor circling high, flocks of birds, butterflies along the verges.
// - Roadside: wooden poles with wires, the "city" creeping into the countryside.
// - The magic forest and the clearing get glowing spores, colourful birds and butterflies; the phone photo gets a background.
// Everything here is decoration: no colliders, motion by IntroAmbientMotion (presentation only).
using System.Collections.Generic;
using BetterTogether.Cinematics.Intro;
using UnityEditor;
using UnityEngine;
using Random = System.Random;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    public static partial class IntroSceneBuilder
    {
        private static readonly Vector3 Volcano = new(-150f, -40f, 2200f);
        private static readonly Vector3 Farm = new(-208f, 0f, 40f);

        private static Material _field(string name, string hex) => ValleyMat("Campo" + name, hex);

        // ---------- Field patchwork for the valley ground ----------

        private static Material[] _fields;

        /// <summary>Ground material per cell: meadow along the route, a patchwork of chakras and páramo further out.</summary>
        private static int FieldAt(float x, float z)
        {
            if (DistanceToRoute(x, z) < 34f || Vector2.Distance(new Vector2(x, z), new Vector2(Lake.x, Lake.z)) < 60f)
                return 0;
            if (x < -270f || x > -40f || z < 15f || z > 240f || Vector2.Distance(new Vector2(x, z), new Vector2(Lagoon.x, Lagoon.z)) < 70f)
            {
                // Open páramo: golden grass and greens in soft patches, no field grid.
                var n = Mathf.PerlinNoise(x * 0.012f + 5f, z * 0.012f + 1f);
                return n > 0.55f ? 4 : n > 0.4f ? 1 : 0;
            }
            // A grid turned 22 degrees, so the fields do not line up with the road.
            var u = x * 0.927f + z * 0.375f;
            var v = -x * 0.375f + z * 0.927f;
            var cell = Mathf.FloorToInt(u / 34f) * 92821 ^ Mathf.FloorToInt(v / 24f) * 68917;
            var pick = Mathf.Abs(cell) % 9;
            // High up it is páramo (golden), lower down farmland.
            if (Hills(x, z) > 9f && pick < 6)
                return 4;
            return pick switch { 0 or 1 => 0, 2 or 3 => 1, 4 => 2, 5 => 3, 6 => 4, 7 => 5, _ => 1 };
        }

        private static void PrepareFields()
        {
            _fields = new[]
            {
                _grass,
                _field("VerdeClaro", "#B0BE5E"),
                _field("Ocre", "#D8B45A"),
                _field("Arado", "#A9805A"),
                _field("Paramo", "#C9BE6A"),
                _field("Papa", "#B9A6D8"),
            };
            // Painted ground like the gnomes' clearing: two-tone patches and soft stains, never one flat colour.
            for (var i = 0; i < _fields.Length; i++)
            {
                var light = _fields[i].GetColor("_BaseColor");
                Color.RGBToHSV(light, out var h, out var sat, out var v);
                _fields[i].SetColor("_PatchColor", Color.HSVToRGB(Mathf.Repeat(h + 0.03f, 1f), Mathf.Clamp01(sat * 1.15f), v * 0.82f));
                _fields[i].SetFloat("_PatchStrength", 0.55f);
                _fields[i].SetFloat("_PatchScale", 0.12f);
                _fields[i].SetFloat("_PatchCover", 0.45f);
                _fields[i].SetFloat("_MottleStrength", 0.2f);
                _fields[i].SetFloat("_MottleScale", 0.25f);
                _fields[i].SetFloat("_GroundGradient", 0f);
                EditorUtility.SetDirty(_fields[i]);
            }
        }

        // ---------- The volcano ----------

        private static void VolcanoAndSky(Transform set)
        {
            var group = Group("Volcan");
            group.SetParent(set, false);
            var random = new Random(77);
            const int sides = 120;
            const float baseRadius = 1450f, topRadius = 95f, height = 1000f;
            var wobble = new float[sides];
            var glacier = new float[sides];
            for (var i = 0; i < sides; i++)
            {
                wobble[i] = 0.98f + (float)random.NextDouble() * 0.04f;
                // Snow line: high, dipping smoothly into tongues down the ravines (below).
                glacier[i] = 0.44f;
            }

            Vector3 Flank(int side, float t)
            {
                var a = side * Mathf.PI * 2f / sides;
                // Concave flanks, like a stratovolcano: steep near the top, spreading at the foot.
                var r = Mathf.Lerp(baseRadius, topRadius, 1f - Mathf.Pow(1f - t, 1.45f)) * wobble[side % sides];
                // Ravines and ridges running down the flanks (a hand-drawn volcano, not a smooth cone): the smooth normals turn them
                // into light and shadow stripes. They fade out at the very top and at the foot.
                var gullies = Mathf.PerlinNoise(a * 2.2f + 3f, t * 1.6f) * 2f;
                var ridge = 1f - Mathf.Abs(Mathf.Sin(a * 9f + gullies + t * 1.5f));
                var depth = 0.065f * Mathf.Sin(Mathf.Clamp01(t * 1.15f) * Mathf.PI) * Mathf.Pow(ridge, 3f);
                r *= 1f - depth;
                return new Vector3(Mathf.Cos(a) * r, t * height, Mathf.Sin(a) * r);
            }

            Mesh Shell(string name, System.Func<int, float> from, float lift)
            {
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                const int rings = 26;
                // Shared vertices, so the cone shades smooth (soft bands) instead of in flat facets.
                for (var ring = 0; ring <= rings; ring++)
                for (var side = 0; side <= sides; side++)
                    vertices.Add(Flank(side, Mathf.Lerp(from(side % sides), 1f, ring / (float)rings)) * lift);
                for (var ring = 0; ring < rings; ring++)
                for (var side = 0; side < sides; side++)
                {
                    var a = ring * (sides + 1) + side;
                    var d = a + sides + 1;
                    triangles.AddRange(new[] { a, d, d + 1, a, d + 1, a + 1 });
                }

                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                _meshes.Add(mesh);
                return mesh;
            }

            var volcano = Pivot(group, "Cotopaxi", Volcano);
            var flank = ValleyMat("Volcan", "#8E94C6");
            flank.SetColor("_PatchColor", S.Hex("#6E6F9A"));
            flank.SetFloat("_PatchStrength", 0.5f);
            flank.SetFloat("_PatchScale", 0.004f);
            flank.SetFloat("_PatchCover", 0.45f);
            flank.SetFloat("_MottleStrength", 0.12f);
            flank.SetFloat("_MottleScale", 0.02f);
            EditorUtility.SetDirty(flank);
            S.Spawn(volcano, "Ladera", Shell("IntroVolcan", _ => 0f, 1f), flank, Vector3.zero, Quaternion.identity, 1f, local: true);
            // The arenal: Cotopaxi's dark band of ash and sand between the páramo and the glacier, ragged where lahar valleys cut it.
            S.Spawn(volcano, "Arenal", Shell("IntroArenal", s => 0.26f + 0.05f * Mathf.PerlinNoise(s * 0.21f, 4.2f) - 0.06f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(s * Mathf.PI * 2f / sides * 7f)), 8f), 1.003f),
                ValleyMat("Arenal", "#4E4660"), Vector3.zero, Quaternion.identity, 1f, local: true);
            S.Spawn(volcano, "Glaciar", Shell("IntroGlaciar", s => glacier[s] - 0.16f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(s * Mathf.PI * 2f / sides * 5f + 1.3f)), 6f) + 0.018f * Mathf.Sin(s * Mathf.PI * 2f / sides * 17f), 1.006f), GlacierMat(), Vector3.zero, Quaternion.identity, 1f, local: true);
            // The crater rim: a dark ring just inside the top.
            Prim(volcano, "Crater", PrimitiveType.Cylinder, new Vector3(0f, height - 2f, 0f), new Vector3(topRadius * 1.6f, 1f, topRadius * 1.6f), ValleyMat("Crater", "#7A7AA6"));
            // A band of cloud around its waist, and a few lenticular puffs near the top.
            var white = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/IntroNube.mat");
            if (white != null)
                for (var i = 0; i < 6; i++)
                {
                    // C7.C: only the two outer puffs on each side; the middle ones hid the cone.
                    if (i == 2 || i == 3)
                        continue;
                    // A thin, broken collar low on the flank: it gives scale without hiding the cone.
                    var a = Mathf.Lerp(-150f, -30f, i / 5f) * Mathf.Deg2Rad;
                    // Outside the flank at that height (radius ~600 m at 450 m up), or the band hides inside the mountain.
                    Cloud(group, Volcano + new Vector3(Mathf.Cos(a) * 980f, 300f + (float)random.NextDouble() * 90f, Mathf.Sin(a) * 900f + (i % 2 == 0 ? 0f : 120f)),
                        55f + (float)random.NextDouble() * 35f, white, random);
                }

            // The lenticular cap Cotopaxi often wears: a smooth lens of cloud hovering over the summit (C11: raised so the snowy tip shows below it).
            if (white != null)
                foreach (var (y, w) in new[] { (1150f, 330f), (1196f, 220f) })
                    Prim(group, "Lenticular", PrimitiveType.Sphere, Volcano + new Vector3(30f, y, -40f), new Vector3(w, 34f, w * 0.7f), white)
                        .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Atmosphere: the volcano sits in the haze (fog tints it blue) but still reads.
            RenderSettings.fogStartDistance = 300f;
            RenderSettings.fogEndDistance = 7500f;
            RenderSettings.fogColor = S.Hex("#E4E6FA");
        }

        // ---------- Farmland and páramo ----------

        /// <summary>C7.C: the volcano's own snow, whiter than the shared one so the cone has contrast against the dark arenal.</summary>
        private static Material GlacierMat() => S.Mat("IntroNieveVolcan", "#FFFFFF", "#D4D0F0");

        private static Material _eucalyptus, _chuquiragua, _tussock, _wall, _roof, _wood;

        private static void Countryside(Transform set)
        {
            _eucalyptus = Recolour("M2P_ArbolPiruleta", "IntroEucalipto", "#6E9A5E", "#B9D98E", "#B9D98E", null, new Color(0.95f, 1f, 0.85f, 0.3f), new Color(0.78f, 0.9f, 0.78f, 1f));
            _chuquiragua = Recolour("M2P_ArbolPiruleta", "IntroChuquiragua", "#3D5E2E", "#7FA04E", "#7FA04E", null, new Color(1f, 0.45f, 0.08f, 1f));
            // Páramo tussock grass in the game's plant language: a rosette of upright golden blades with the plant shader.
            // Warm shadow of its own: the fern source carries a violet shadow tint that turned the tussock mauve.
            _tussock = Recolour("M2P_HelechoDorado", "IntroPajonal", "#7A6A2A", "#F2DC8A", "#C9A848", "#FFF6D0", shadow: new Color(0.74f, 0.64f, 0.5f, 1f));
            var tussockMesh = PlantMeshFactory.Rosette("Intro_Pajonal", 89, 22, 1f, 0.07f, 0.12f, 78f, 25f, 8);
            _wall = ValleyMat("Adobe", "#F8EEDC");
            _roof = ValleyMat("Teja", "#E0603E");
            _wood = ValleyMat("Madera", "#8A5E40");
            var random = new Random(53);
            var group = Group("Campo");
            group.SetParent(set, false);

            // Eucalyptus windbreaks: rows along field edges and behind the verges (never across the rabbit's stretch).
            // C10.C: no windbreak trees near the road (open páramo); the rows are gone.
            foreach (var (from, to, z) in System.Array.Empty<(float, float, float)>())
                for (var x = from; x < to; x += 7f + (float)random.NextDouble() * 4f)
                {
                    var p = OnHills(new Vector3(x, 0f, z + ((float)random.NextDouble() - 0.5f) * 3f));
                    _forest.Add((Eucalyptus(group, p, 14f + (float)random.NextDouble() * 8f, random), 18f, 3f));
                }

            // Páramo: golden tussocks and chuquiragua bushes on the hills.
            for (var i = 0; i < 900; i++)
            {
                var p = new Vector3(Mathf.Lerp(-540f, MagicStart - 4f, (float)random.NextDouble()), 0f, Mathf.Lerp(-280f, 420f, (float)random.NextDouble()));
                if (DistanceToRoute(p.x, p.z) < 10f || Vector2.Distance(new Vector2(p.x, p.z), new Vector2(Lake.x, Lake.z)) < 45f)
                    continue;
                p = OnHills(p);
                if (random.NextDouble() < 0.78)
                {
                    var size = 0.6f + (float)random.NextDouble() * 0.9f;
                    var tuft = S.Spawn(group, "Pajonal", tussockMesh, _tussock, p, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), size);
                    S.Alive(tuft, 3f, 0.3f, 0.02f);
                    _forest.Add((tuft.transform, size, size * 0.5f));
                }
                else
                {
                    var size = 0.7f + (float)random.NextDouble() * 0.8f;
                    var bush = S.Spawn(group, "Chuquiragua", _roundBall, _chuquiragua, p + Vector3.up * size * 0.35f, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), size);
                    bush.transform.localScale = new Vector3(size, size * 0.75f, size);
                    _forest.Add((bush.transform, size, size));
                }
            }

            Hedgerows(group, random);
            Farmhouse(group, random);
            Traces(group, random);
            Details(group, random);
            Stream(group);
            Poles(group);
        }

        private static Transform Eucalyptus(Transform parent, Vector3 p, float height, Random random)
        {
            var shape = _eucalyptusShapes[random.Next(_eucalyptusShapes.Length)];
            var bark = ValleyMat("CortezaEucalipto", "#E4D4C8");
            var dead = random.NextDouble() < 0.15; // a dead eucalyptus: the bare pale trunk
            var root = S.Spawn(parent, "Eucalipto", shape.Trunk, bark, p, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), 1f);
            if (!dead)
            {
                var crown = S.Spawn(root.transform, "Copa", shape.Crown, _eucalyptus, shape.CrownAt, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), 1f, local: true);
                var k = 0.9f + (float)random.NextDouble() * 0.25f;
                crown.transform.localScale = new Vector3(k, 0.95f + (float)random.NextDouble() * 0.2f, k);
            }

            // Same overall height as the old ragged eucalyptus (trunk 3.5 m x scale, crown on top).
            var bounds = S.MeasureBounds(root);
            var scale = bounds.size.y > 0.01f ? height * 1.05f / bounds.size.y : 1f;
            root.transform.localScale = new Vector3(scale * (0.9f + (float)random.NextDouble() * 0.3f), scale, scale * (0.9f + (float)random.NextDouble() * 0.3f));
            if (random.NextDouble() < 0.35)
                root.transform.rotation = Quaternion.Euler(((float)random.NextDouble() - 0.5f) * 20f, (float)random.NextDouble() * 360f, ((float)random.NextDouble() - 0.5f) * 20f);
            if (dead)
                return root.transform;
            S.Alive(root, 1.5f, 0.12f, 0.01f);
            return root.transform;
        }

        private static void Farmhouse(Transform parent, Random random)
        {
            var at = OnHills(Farm);
            var house = Pivot(parent, "Casa", at, new Vector3(0f, -15f, 0f));
            Prim(house, "Muros", PrimitiveType.Cube, new Vector3(0f, 1.6f, 0f), new Vector3(9f, 3.6f, 6f), _wall);
            Prim(house, "Zocalo", PrimitiveType.Cube, new Vector3(0f, 0.25f, 0f), new Vector3(9.1f, 0.5f, 6.1f), Mat("Zocalo", "#3B6FB6"));
            Prim(house, "TejadoA", PrimitiveType.Cube, new Vector3(0f, 4.15f, -1.6f), new Vector3(10f, 0.25f, 3.9f), _roof, new Vector3(-32f, 0f, 0f));
            Prim(house, "TejadoB", PrimitiveType.Cube, new Vector3(0f, 4.15f, 1.6f), new Vector3(10f, 0.25f, 3.9f), _roof, new Vector3(32f, 0f, 0f));
            Prim(house, "Puerta", PrimitiveType.Cube, new Vector3(0.8f, 1.1f, -3.02f), new Vector3(1.2f, 2.2f, 0.06f), Mat("PuertaAzul", "#2F6BFF"));
            foreach (var x in new[] { -2.8f, 3.2f })
            {
                Prim(house, "Ventana", PrimitiveType.Cube, new Vector3(x, 2f, -3.02f), new Vector3(1.1f, 1f, 0.06f), Mat("Ventana", "#2B2F3A"));
                Prim(house, "Maceta", PrimitiveType.Cube, new Vector3(x, 1.45f, -3.15f), new Vector3(1.2f, 0.25f, 0.25f), _roof);
                for (var f = 0; f < 4; f++)
                    Prim(house, "Geranio", PrimitiveType.Sphere, new Vector3(x - 0.45f + f * 0.3f, 1.65f, -3.2f), Vector3.one * 0.22f, f % 2 == 0 ? _red : _pink);
            }

            Prim(house, "Chimenea", PrimitiveType.Cube, new Vector3(-3f, 5.2f, 1f), new Vector3(0.8f, 1.8f, 0.8f), _wall);
            S.Particles(house, "Humo", new Vector3(-3f, 6.2f, 1f), "#E8E8EC", "#FFFFFF", new Vector2(0.8f, 1.8f), new Vector2(0.6f, 1.2f), new Vector2(3f, 5f), -0.05f,
                6f, ParticleSystemShapeType.Sphere, 0.2f, 0f, Vector3.one, 0.4f, 60);
            // Corral with sheep, a eucalyptus by the house.
            var corral = Pivot(house, "Corral", new Vector3(9f, 0f, -2f));
            for (var i = 0; i < 12; i++)
            {
                var a = i * 30f * Mathf.Deg2Rad;
                Prim(corral, "Poste", PrimitiveType.Cylinder, new Vector3(Mathf.Cos(a) * 5f, 0.6f, Mathf.Sin(a) * 4f), new Vector3(0.12f, 0.6f, 0.12f), _wood);
            }

            Prim(corral, "Valla", PrimitiveType.Cylinder, new Vector3(0f, 0.9f, 0f), new Vector3(10f, 0.02f, 8f), _wood);
            for (var i = 0; i < 6; i++)
                Sheep(corral, new Vector3(((float)random.NextDouble() - 0.5f) * 6f, 0f, ((float)random.NextDouble() - 0.5f) * 4.5f), random);
            Eucalyptus(house, at + new Vector3(-7f, 0f, 4f), 18f, random);
        }

        /// <summary>Living fences of cypress along the field edges (straight rows on the turned field grid): what says "chakras".</summary>
        private static void Hedgerows(Transform parent, Random random)
        {
            var along = new Vector3(0.927f, 0f, 0.375f);
            var across = new Vector3(-0.375f, 0f, 0.927f);
            var made = 0;
            for (var attempt = 0; attempt < 200 && made < 14; attempt++)
            {
                // Start on a field corner of the turned grid, 30 to 160 m from the road, run along one edge.
                var u = Mathf.Round(Mathf.Lerp(-420f, 60f, (float)random.NextDouble()) / 34f) * 34f;
                var v = Mathf.Round(Mathf.Lerp(-200f, 300f, (float)random.NextDouble()) / 24f) * 24f;
                var start = along * u + across * v;
                var dir = random.NextDouble() < 0.5 ? along : across;
                var count = 6 + random.Next(5);
                var end = start + dir * (count * 3.5f);
                if (start.x > MagicStart - 10f || end.x > MagicStart - 10f || DistanceToRoute(start.x, start.z) < 30f || DistanceToRoute(end.x, end.z) < 30f)
                    continue;
                for (var i = 0; i < count; i++)
                {
                    var p = start + dir * (i * 3.5f) + across * (((float)random.NextDouble() - 0.5f) * 0.8f);
                    var tree = AndeanTree(parent, OnHills(p), 9f + (float)random.NextDouble() * 4f, random, Species.Cypress);
                    _forest.Add((tree, 11f, 1.5f));
                }

                made++;
            }
        }

        /// <summary>People-free traces of people: a scarecrow in a field, washing on a line, a cow and two tethered horses.</summary>
        private static void Traces(Transform parent, Random random)
        {
            var at = OnHills(Farm);
            // Clothesline by the house: two posts, a line and bright clothes that sway.
            var line = Pivot(parent, "Tendedero", at + new Vector3(-9f, 0f, -7f), new Vector3(0f, 20f, 0f));
            foreach (var x in new[] { -3f, 3f })
                Prim(line, "Poste", PrimitiveType.Cylinder, new Vector3(x, 1f, 0f), new Vector3(0.08f, 1f, 0.08f), _wood);
            Prim(line, "Cuerda", PrimitiveType.Cube, new Vector3(0f, 1.9f, 0f), new Vector3(6f, 0.02f, 0.02f), _ink);
            var clothes = new[] { _red, _yellow, Mat("Ropa", "#2F6BFF"), _pink, _white };
            for (var i = 0; i < 6; i++)
            {
                var cloth = Pivot(line, "Ropa", new Vector3(-2.4f + i * 0.95f, 1.9f, 0f));
                Prim(cloth, "Tela", PrimitiveType.Cube, new Vector3(0f, -0.35f, 0f), new Vector3(0.6f, 0.7f, 0.03f), clothes[i % clothes.Length]);
                cloth.gameObject.AddComponent<BetterTogether.Cinematics.Intro.IntroAmbientMotion>()
                    .Configure(BetterTogether.Cinematics.Intro.IntroAmbientMotion.Kind.Bob, 18f, 0.4f, (float)random.NextDouble());
            }

            // A scarecrow in the potato field, arms out, an old hat.
            var crow = Pivot(parent, "Espantapajaros", OnHills(new Vector3(-150f, 0f, 58f)));
            Prim(crow, "Palo", PrimitiveType.Cylinder, new Vector3(0f, 1.1f, 0f), new Vector3(0.08f, 1.1f, 0.08f), _wood);
            Prim(crow, "Brazos", PrimitiveType.Cylinder, new Vector3(0f, 1.6f, 0f), new Vector3(0.06f, 0.8f, 0.06f), _wood, new Vector3(0f, 0f, 90f));
            Prim(crow, "Poncho", PrimitiveType.Cube, new Vector3(0f, 1.45f, 0f), new Vector3(1.1f, 0.7f, 0.25f), _red);
            Prim(crow, "Cabeza", PrimitiveType.Sphere, new Vector3(0f, 2.05f, 0f), Vector3.one * 0.35f, _paper);
            Prim(crow, "Sombrero", PrimitiveType.Cylinder, new Vector3(0f, 2.25f, 0f), new Vector3(0.6f, 0.03f, 0.6f), _ink);
            Prim(crow, "Copa", PrimitiveType.Cylinder, new Vector3(0f, 2.38f, 0f), new Vector3(0.3f, 0.13f, 0.3f), _ink);
            // A spotted cow and two tethered horses near the house.
            Cow(parent, OnHills(at + new Vector3(14f, 0f, 6f)), random);
            foreach (var dx in new[] { -16f, -18.5f })
                Horse(parent, OnHills(at + new Vector3(dx, 0f, -2f)), random);
        }

        private static void Cow(Transform parent, Vector3 p, Random random)
        {
            var cow = Pivot(parent, "Vaca", p, new Vector3(0f, (float)random.NextDouble() * 360f, 0f));
            Prim(cow, "Cuerpo", PrimitiveType.Capsule, new Vector3(0f, 1.05f, 0f), new Vector3(0.75f, 0.8f, 0.75f), _white, new Vector3(90f, 0f, 0f));
            Prim(cow, "Mancha", PrimitiveType.Sphere, new Vector3(0.3f, 1.2f, 0.2f), new Vector3(0.3f, 0.4f, 0.5f), _ink);
            Prim(cow, "Mancha", PrimitiveType.Sphere, new Vector3(-0.32f, 1.0f, -0.3f), new Vector3(0.25f, 0.35f, 0.4f), _ink);
            foreach (var x in new[] { -0.22f, 0.22f })
            foreach (var z in new[] { -0.5f, 0.5f })
                Prim(cow, "Pata", PrimitiveType.Cylinder, new Vector3(x, 0.35f, z), new Vector3(0.14f, 0.35f, 0.14f), _white);
            var head = Pivot(cow, "Cabeza", new Vector3(0f, 1.2f, 0.85f));
            Prim(head, "Malla", PrimitiveType.Cube, new Vector3(0f, -0.1f, 0.15f), new Vector3(0.36f, 0.4f, 0.45f), _white);
            Prim(head, "Hocico", PrimitiveType.Cube, new Vector3(0f, -0.22f, 0.4f), new Vector3(0.34f, 0.2f, 0.12f), _pink);
            foreach (var x in new[] { -0.16f, 0.16f })
                ConeAt(head, "Cuerno", new Vector3(x, 0.1f, 0.1f), 0.04f, 0.16f, _cream);
            head.gameObject.AddComponent<BetterTogether.Cinematics.Intro.IntroAmbientMotion>()
                .Configure(BetterTogether.Cinematics.Intro.IntroAmbientMotion.Kind.Bob, 45f, 0.1f, (float)random.NextDouble());
        }

        private static void Horse(Transform parent, Vector3 p, Random random)
        {
            var coat = random.NextDouble() < 0.5 ? ValleyMat("Caballo1", "#9A5E3A") : ValleyMat("Caballo2", "#5A4468");
            var horse = Pivot(parent, "Caballo", p, new Vector3(0f, 160f + (float)random.NextDouble() * 40f, 0f));
            Prim(horse, "Cuerpo", PrimitiveType.Capsule, new Vector3(0f, 1.35f, 0f), new Vector3(0.6f, 0.8f, 0.6f), coat, new Vector3(90f, 0f, 0f));
            foreach (var x in new[] { -0.18f, 0.18f })
            foreach (var z in new[] { -0.5f, 0.5f })
                Prim(horse, "Pata", PrimitiveType.Cylinder, new Vector3(x, 0.55f, z), new Vector3(0.12f, 0.55f, 0.12f), coat);
            var neck = Pivot(horse, "Cuello", new Vector3(0f, 1.55f, 0.6f), new Vector3(-30f, 0f, 0f));
            Prim(neck, "Malla", PrimitiveType.Capsule, new Vector3(0f, 0.35f, 0f), new Vector3(0.25f, 0.4f, 0.3f), coat);
            Prim(neck, "Cabeza", PrimitiveType.Capsule, new Vector3(0f, 0.75f, 0.2f), new Vector3(0.2f, 0.25f, 0.2f), coat, new Vector3(70f, 0f, 0f));
            Prim(neck, "Crin", PrimitiveType.Cube, new Vector3(0f, 0.45f, -0.12f), new Vector3(0.05f, 0.6f, 0.08f), _ink);
            neck.gameObject.AddComponent<BetterTogether.Cinematics.Intro.IntroAmbientMotion>()
                .Configure(BetterTogether.Cinematics.Intro.IntroAmbientMotion.Kind.Bob, 25f, 0.15f, (float)random.NextDouble());
            Prim(horse, "Cola", PrimitiveType.Capsule, new Vector3(0f, 1.2f, -0.75f), new Vector3(0.1f, 0.35f, 0.1f), _ink, new Vector3(20f, 0f, 0f));
        }

        /// <summary>The rest of the art review: fence, signs, a truck, cloud shadows, páramo cushions, a grove behind the rabbit.</summary>
        private static void Details(Transform parent, Random random)
        {
            float R() => (float)random.NextDouble();
            // A wire fence along the open south side of the rabbit's stretch (asymmetry for shots 6 and 13).
            for (var x = -182f; x < -32f; x += 3.2f)
            {
                if (x > -76f && x < -64f)
                    continue;
                var post = new Vector3(x, 0f, -6.2f);
                Prim(parent, "PosteCerca", PrimitiveType.Cylinder, post + Vector3.up * 0.6f, new Vector3(0.09f, 0.6f, 0.09f), _wood,
                    new Vector3((R() - 0.5f) * 8f, 0f, (R() - 0.5f) * 8f));
                foreach (var h in new[] { 0.55f, 0.95f })
                    Prim(parent, "Alambre", PrimitiveType.Cube, post + new Vector3(1.6f, h, 0f), new Vector3(3.2f, 0.015f, 0.015f), _ink);
            }

            // A lone molle in the open field: one strong shape instead of a wall.
            AndeanTree(parent, OnHills(new Vector3(-118f, 0f, -24f)), 7f, random, Species.Aliso);

            // A eucalyptus grove and páramo behind the rabbit (the background of the eye close-up, shot 10).
            // C10.C: the eucalyptus grove is gone (open páramo within 60 m of the road): only tussocks and chuquiraguas back there.
            for (var i = 0; i < 14; i++)
                ParamoPlant(parent, OnHills(new Vector3(-74f + (R() - 0.5f) * 40f, 0f, 14f + R() * 18f)), R() < 0.4f ? 1.3f + R() * 0.5f : 0.5f + R() * 0.4f, random);

            // Road signs: the national park and a hand-painted cheese board by the farm.
            Sign(parent, new Vector3(-176f, 0f, 6.8f), "Parque Nacional\nCOTOPAXI", "#1F6E3A", "#FFFFFF", new Vector2(3.2f, 1.4f), 2.4f);
            Sign(parent, new Vector3(-214f, 0f, 8.5f), "SE VENDE\nQUESO", "#F2E6C8", "#C8452D", new Vector2(1.4f, 0.9f), 1.2f);

            // An old truck parked by the farm, loaded with potato sacks.
            var truck = Pivot(parent, "Camion", OnHills(Farm + new Vector3(8f, 0f, -9f)), new Vector3(0f, 75f, 0f));
            Prim(truck, "Cabina", PrimitiveType.Cube, new Vector3(1.8f, 1.3f, 0f), new Vector3(1.6f, 1.5f, 2f), Mat("CamionAzul", "#2F6BFF"));
            Prim(truck, "Caja", PrimitiveType.Cube, new Vector3(-1f, 1.1f, 0f), new Vector3(3.6f, 0.9f, 2.1f), _wood);
            for (var i = 0; i < 5; i++)
                Prim(truck, "Saco", PrimitiveType.Sphere, new Vector3(-2.2f + i * 0.6f, 1.75f, (R() - 0.5f) * 1f), new Vector3(0.55f, 0.45f, 0.5f), Mat("Saco", "#C9B48A"));
            foreach (var x in new[] { 1.8f, -1.8f })
            foreach (var z in new[] { -1f, 1f })
                Prim(truck, "Rueda", PrimitiveType.Cylinder, new Vector3(x, 0.45f, z), new Vector3(0.9f, 0.12f, 0.9f), _ink, new Vector3(90f, 0f, 0f));

            // "Zona de conejos": the deadpan roadside sign that the rabbit then ignores (gag for shot 6).
            // Moved in front of the shot-12 camera (behind the van, looking down the road): it faces the lens, on the right verge.
            Sign(parent, new Vector3(-111f, 0f, 4.6f), "ZONA DE\nCONEJOS", "#FFE45C", "#3B2A5C", new Vector2(2.2f, 1.4f), 1.5f, 75f);
            // Right of the van in shot 2 (open verge, no trunks in front), a head taller than life so it reads at 22 m.
            // C3.C5: moved so it crosses the right half of the travelling shot 3 (the camera rides at x = van + 3) instead of hiding behind C12.A: x -209 -> -192 so its cap no longer sits behind the roof of the van like a driver head at 0.8 of shot 3.
            // the van at the end, with a llama beside it whose head follows the van (see Shots, s3) and two more watching the rabbit in shot 6.
            Scarecrow(parent, OnHills(new Vector3(-192f, 0f, 6.3f)));
            _watchLlama = Llama(parent, OnHills(new Vector3(-205.5f, 0f, 5.6f)), new Random(5), 180f);
            Llama(parent, OnHills(new Vector3(-61f, 0f, 8.5f)), new Random(7), 200f);
            Llama(parent, OnHills(new Vector3(-66f, 0f, 11f)), new Random(9), 165f);

            // A condor close to the opening crane, so it reads.
            Bird(parent, new Vector3(-262f, 62f, -60f), 6f, ValleyMat("Condor", "#3B2A5C"), true, 26f, 0.03f, random);

            // Cloud shadows: soft dark ovals drifting slowly over the flat meadows by the road.
            var shade = Translucent("SombraNube", "#3B2A5C", 0.22f);
            for (var i = 0; i < 6; i++)
            {
                var centre = new Vector3(Mathf.Lerp(-280f, -20f, i / 5f) + (R() - 0.5f) * 30f, 0.12f, (R() - 0.5f) * 40f);
                var shadow = Prim(parent, "SombraNube", PrimitiveType.Cylinder, centre, new Vector3(28f + R() * 20f, 0.01f, 16f + R() * 12f), shade,
                    new Vector3(0f, R() * 180f, 0f));
                shadow.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shadow.gameObject.AddComponent<BetterTogether.Cinematics.Intro.IntroAmbientMotion>()
                    .Configure(BetterTogether.Cinematics.Intro.IntroAmbientMotion.Kind.Drift, 25f, 0.012f, R());
            }

            // Cushion plants and chuquiraguas up on the páramo (Cotopaxi has no frailejones), in groups in the hollows.
            var groups = 0;
            for (var attempt = 0; attempt < 400 && groups < 22; attempt++)
            {
                var centre = new Vector3(Mathf.Lerp(-520f, MagicStart - 20f, R()), 0f, Mathf.Lerp(-260f, 400f, R()));
                if (Hills(centre.x, centre.z) < 8f)
                    continue;
                for (var i = 0; i < 3 + random.Next(4); i++)
                    ParamoPlant(parent, OnHills(centre + new Vector3((R() - 0.5f) * 6f, 0f, (R() - 0.5f) * 6f)), i == 0 ? 1.2f + R() * 0.4f : 0.15f + R() * 0.3f, random);

                groups++;
            }
        }

        private static void Sign(Transform parent, Vector3 at, string text, string board, string ink, Vector2 size, float height, float yaw = 180f)
        {
            var sign = Pivot(parent, "Letrero", OnHills(at), new Vector3(0f, yaw, 0f));
            foreach (var x in new[] { -size.x * 0.4f, size.x * 0.4f })
                Prim(sign, "Pata", PrimitiveType.Cylinder, new Vector3(x, height * 0.5f, 0.05f), new Vector3(0.08f, height * 0.5f, 0.08f), _wood);
            Prim(sign, "Tabla", PrimitiveType.Cube, new Vector3(0f, height + size.y * 0.5f, 0f), new Vector3(size.x, size.y, 0.06f), Mat("Letrero" + board.TrimStart('#'), board));
            var label = new GameObject("Texto");
            label.transform.SetParent(sign, false);
            label.transform.localPosition = new Vector3(0f, height + size.y * 0.5f, 0.04f);
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tmp = label.AddComponent<TMPro.TextMeshPro>();
            var font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(FontPath);
            if (font != null)
                tmp.font = font;
            tmp.text = text.Replace("\\n", "\n");
            tmp.color = S.Hex(ink);
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.5f;
            tmp.fontSizeMax = 8f;
            tmp.rectTransform.sizeDelta = new Vector2(size.x * 0.9f, size.y * 0.85f);
        }

        /// <summary>Gag: a scarecrow in sunglasses and a cap, arms wide, unimpressed by the caravan.</summary>
        private static void Scarecrow(Transform parent, Vector3 p)
        {
            var crow = Pivot(parent, "Espantapajaros", p, new Vector3(0f, 200f, 0f));
            crow.localScale = Vector3.one * 1.9f;
            Prim(crow, "Palo", PrimitiveType.Cylinder, new Vector3(0f, 1.1f, 0f), new Vector3(0.07f, 1.1f, 0.07f), _wood);
            Prim(crow, "Brazos", PrimitiveType.Cylinder, new Vector3(0f, 1.6f, 0f), new Vector3(0.06f, 0.8f, 0.06f), _wood, new Vector3(0f, 0f, 90f));
            Prim(crow, "Camisa", PrimitiveType.Sphere, new Vector3(0f, 1.35f, 0f), new Vector3(0.55f, 0.7f, 0.4f), ValleyMat("EspantaCamisa", "#E0603E"));
            var head = Prim(crow, "Cabeza", PrimitiveType.Sphere, new Vector3(0f, 2.05f, 0f), Vector3.one * 0.46f, ValleyMat("Paja", "#F2D98A"));
            Prim(head, "Gafas", PrimitiveType.Cube, new Vector3(0f, 0.08f, -0.42f), new Vector3(0.95f, 0.26f, 0.12f), _lilac);
            Prim(crow, "Gorra", PrimitiveType.Cylinder, new Vector3(0f, 2.3f, 0f), new Vector3(0.4f, 0.07f, 0.4f), _pink);
            Prim(crow, "Visera", PrimitiveType.Cube, new Vector3(0f, 2.27f, -0.3f), new Vector3(0.36f, 0.03f, 0.3f), _pink);
            Prim(crow, "Paja", PrimitiveType.Cube, new Vector3(0.62f, 1.5f, 0f), new Vector3(0.3f, 0.08f, 0.08f), ValleyMat("Paja", "#F2D98A"), new Vector3(0f, 0f, 20f));
            crow.gameObject.AddComponent<IntroAmbientMotion>().Configure(IntroAmbientMotion.Kind.Flap, 4f, 0.5f, 0.3f);
        }

        private static void Stream(Transform parent)
        {
            // From the lake, winding away north-east between the fields.
            var water = ValleyMat("Arroyo", "#6FC0EA");
            var previous = Lake + new Vector3(30f, 0f, 22f);
            for (var i = 1; i <= 26; i++)
            {
                var t = i / 26f;
                var next = Lake + new Vector3(30f + t * 160f + Mathf.Sin(t * 9f) * 18f, 0f, 22f + t * 170f);
                next.y = Hills(next.x, next.z) + 0.05f;
                var mid = (previous + next) * 0.5f;
                var direction = next - previous;
                Prim(parent, "Arroyo", PrimitiveType.Cube, mid, new Vector3(2.4f - t, 0.04f, direction.magnitude + 0.6f), water,
                    Quaternion.LookRotation(direction).eulerAngles);
                previous = next;
            }
        }

        private static void Poles(Transform parent)
        {
            // Wooden utility poles on the north verge, every 32 m, with sagging wires: the city creeping into the valley.
            Vector3? last = null;
            // C10.C: only the one pole that shot 20b frames (far ahead of the van, past the rabbit); all others are gone.
            for (var x = -26f; x < -14f; x += 32f)
            {
                // The rabbit's stretch and the opening postcard (a pole would split shot 2 in half) stay clean.
                if (x > -100f && x < -45f || Mathf.Abs(x - OpeningX) < 40f)
                {
                    last = null;
                    continue;
                }

                var foot = new Vector3(x, 0f, 6.8f);
                Prim(parent, "Poste", PrimitiveType.Cylinder, foot + Vector3.up * 4.5f, new Vector3(0.22f, 4.5f, 0.22f), _wood);
                // The crossarm caps the pole (a T with insulators), so nothing sticks up past it: a bar below the top read as a
                // graveyard cross right when the rabbit "comes back to life" (QA G15).
                Prim(parent, "Cruceta", PrimitiveType.Cube, foot + Vector3.up * 8.95f, new Vector3(0.15f, 0.15f, 1.8f), _wood);
                foreach (var dz in new[] { -0.75f, -0.25f, 0.25f, 0.75f })
                    Prim(parent, "Aislador", PrimitiveType.Cylinder, foot + new Vector3(0f, 9.1f, dz), new Vector3(0.09f, 0.07f, 0.09f), _white);
                if (last.HasValue)
                    foreach (var dz in new[] { -0.75f, 0.75f })
                    {
                        var a = last.Value + new Vector3(0f, 9.15f, dz);
                        var b = foot + new Vector3(0f, 9.15f, dz);
                        var sag = (a + b) * 0.5f + Vector3.down * 0.6f;
                        foreach (var (p, q) in new[] { (a, sag), (sag, b) })
                            Prim(parent, "Cable", PrimitiveType.Cube, (p + q) * 0.5f, new Vector3(0.03f, 0.03f, Vector3.Distance(p, q)), _ink,
                                Quaternion.LookRotation(q - p).eulerAngles);
                    }

                last = foot;
            }
        }

        // ---------- Animals ----------

        private static void Animals(Transform set)
        {
            var random = new Random(61);
            var group = Group("Fauna");
            group.SetParent(set, false);
            // Llama herds where the cameras look: behind the van on the travelling shot, along the road the rabbit watches.
            foreach (var (centre, count) in new[] { (new Vector3(-222f, 0f, 26f), 5), (new Vector3(-128f, 0f, -26f), 4), (new Vector3(-40f, 0f, 24f), 4), (new Vector3(-160f, 0f, 30f), 3) })
                for (var i = 0; i < count; i++)
                    Llama(group, OnHills(centre + new Vector3(((float)random.NextDouble() - 0.5f) * 12f, 0f, ((float)random.NextDouble() - 0.5f) * 8f)), random);
            for (var i = 0; i < 7; i++)
                Sheep(group, OnHills(new Vector3(-175f + ((float)random.NextDouble() - 0.5f) * 14f, 0f, -34f + ((float)random.NextDouble() - 0.5f) * 8f)), random);

            // Two condors circling high over the valley, flocks of small birds lower down.
            for (var i = 0; i < 2; i++)
                Bird(group, new Vector3(-140f + i * 60f, 95f + i * 20f, 120f + i * 40f), 7f, ValleyMat("Condor", "#3B2A5C"), true, 70f + i * 25f, 0.02f, random);
            for (var flock = 0; flock < 5; flock++)
            {
                var centre = new Vector3(Mathf.Lerp(-260f, -20f, flock / 4f), 22f + (float)random.NextDouble() * 18f, 30f + (float)random.NextDouble() * 60f);
                for (var i = 0; i < 6; i++)
                    Bird(group, centre + new Vector3(((float)random.NextDouble() - 0.5f) * 8f, ((float)random.NextDouble() - 0.5f) * 3f, ((float)random.NextDouble() - 0.5f) * 8f),
                        0.7f, _ink, false, 12f + (float)random.NextDouble() * 6f, 0.05f, random);
            }

            // Butterflies along the verges.
            var wings = new[] { _yellow, _orange, Mat("Mariposa", "#7CC6FF"), _pink };
            for (var i = 0; i < 40; i++)
            {
                var x = Mathf.Lerp(RoadStart, -4f, (float)random.NextDouble());
                var z = (random.NextDouble() < 0.5 ? -1f : 1f) * (4.5f + (float)random.NextDouble() * 6f);
                Butterfly(group, new Vector3(x, 0.6f + (float)random.NextDouble() * 1.2f, z), wings[random.Next(wings.Length)], random);
            }
        }

        private static Transform _watchLlama;

        private static Transform Llama(Transform parent, Vector3 p, Random random, float? yaw = null)
        {
            var coats = new[] { "#F4EEE2", "#8A5A3A", "#5A4468", "#E4C48E" };
            var pick = random.Next(coats.Length);
            var coat = ValleyMat("Llama" + pick, coats[pick]);
            // Gag: the llamas stand staring at the road (the van and the rabbit), each with a slightly different tilt of the head.
            var faceRoad = (p.z > 0f ? 180f : 0f) + ((float)random.NextDouble() - 0.5f) * 70f;
            var llama = Pivot(parent, "Llama", p, new Vector3(0f, yaw ?? faceRoad, 0f));
            llama.localScale = Vector3.one * (0.9f + (float)random.NextDouble() * 0.25f);
            Prim(llama, "Cuerpo", PrimitiveType.Capsule, new Vector3(0f, 1.05f, 0f), new Vector3(0.55f, 0.55f, 0.55f), coat, new Vector3(90f, 0f, 0f));
            foreach (var x in new[] { -0.16f, 0.16f })
            foreach (var z in new[] { -0.35f, 0.35f })
                Prim(llama, "Pata", PrimitiveType.Cylinder, new Vector3(x, 0.42f, z), new Vector3(0.1f, 0.42f, 0.1f), coat);
            Prim(llama, "Cola", PrimitiveType.Sphere, new Vector3(0f, 1.15f, -0.6f), new Vector3(0.14f, 0.2f, 0.12f), coat);
            // Neck and head on one pivot at the shoulders, so it can graze.
            var neck = Pivot(llama, "Cuello", new Vector3(0f, 1.2f, 0.42f));
            Prim(neck, "Malla", PrimitiveType.Capsule, new Vector3(0f, 0.38f, 0.05f), new Vector3(0.2f, 0.42f, 0.2f), coat);
            Prim(neck, "Cabeza", PrimitiveType.Capsule, new Vector3(0f, 0.82f, 0.15f), new Vector3(0.16f, 0.17f, 0.3f), coat, new Vector3(90f, 0f, 0f));
            Prim(neck, "OrejaI", PrimitiveType.Capsule, new Vector3(-0.06f, 0.98f, 0.06f), new Vector3(0.04f, 0.08f, 0.03f), coat);
            Prim(neck, "OrejaD", PrimitiveType.Capsule, new Vector3(0.06f, 0.98f, 0.06f), new Vector3(0.04f, 0.08f, 0.03f), coat);
            // Cartoon eyes (white with a pupil looking at the road), big enough to read from the camera.
            foreach (var x in new[] { -0.075f, 0.075f })
            {
                Prim(neck, "OjoBlanco", PrimitiveType.Sphere, new Vector3(x, 0.88f, 0.21f), Vector3.one * 0.075f, _white);
                Prim(neck, "Pupila", PrimitiveType.Sphere, new Vector3(x * 0.9f, 0.885f, 0.255f), Vector3.one * 0.038f, _ink);
            }
            // A bright Andean tassel on one ear (personality).
            Prim(neck, "Borla", PrimitiveType.Sphere, new Vector3(0.07f, 1.06f, 0.06f), Vector3.one * 0.06f, random.NextDouble() < 0.5 ? _pink : _orange);
            neck.gameObject.AddComponent<IntroAmbientMotion>().Configure(IntroAmbientMotion.Kind.Bob, 70f, 0.12f + (float)random.NextDouble() * 0.1f, (float)random.NextDouble());
            return neck;
        }

        private static void Sheep(Transform parent, Vector3 p, Random random)
        {
            var sheep = Pivot(parent, "Oveja", p, new Vector3(0f, (float)random.NextDouble() * 360f, 0f));
            for (var i = 0; i < 5; i++)
                Prim(sheep, "Lana", PrimitiveType.Sphere, new Vector3(((float)random.NextDouble() - 0.5f) * 0.4f, 0.55f + (float)random.NextDouble() * 0.15f,
                    ((float)random.NextDouble() - 0.5f) * 0.5f), Vector3.one * 0.42f, _white);
            foreach (var x in new[] { -0.12f, 0.12f })
            foreach (var z in new[] { -0.2f, 0.2f })
                Prim(sheep, "Pata", PrimitiveType.Cylinder, new Vector3(x, 0.18f, z), new Vector3(0.06f, 0.18f, 0.06f), _ink);
            var head = Pivot(sheep, "Cabeza", new Vector3(0f, 0.6f, 0.36f));
            Prim(head, "Malla", PrimitiveType.Sphere, new Vector3(0f, -0.05f, 0.1f), new Vector3(0.18f, 0.2f, 0.26f), _ink);
            head.gameObject.AddComponent<IntroAmbientMotion>().Configure(IntroAmbientMotion.Kind.Bob, 45f, 0.15f + (float)random.NextDouble() * 0.1f, (float)random.NextDouble());
        }

        /// <summary>A bird that circles: body and two flapping wings (condors glide with slow, shallow beats).</summary>
        private static void Bird(Transform parent, Vector3 centre, float span, Material colour, bool condor, float radius, float laps, Random random)
        {
            var bird = Pivot(parent, condor ? "Condor" : "Pajaro", centre);
            var body = Pivot(bird, "Cuerpo", Vector3.zero);
            Prim(body, "Torso", PrimitiveType.Capsule, Vector3.zero, new Vector3(span * 0.12f, span * 0.2f, span * 0.12f), colour, new Vector3(90f, 0f, 0f));
            if (condor)
                Prim(body, "Collar", PrimitiveType.Sphere, new Vector3(0f, 0f, span * 0.17f), Vector3.one * span * 0.09f, _white);
            foreach (var side in new[] { -1f, 1f })
            {
                var wing = Pivot(body, side < 0f ? "AlaI" : "AlaD", new Vector3(side * span * 0.05f, 0f, 0f));
                Prim(wing, "Pluma", PrimitiveType.Cube, new Vector3(side * span * 0.25f, 0f, 0f), new Vector3(span * 0.5f, span * 0.015f, span * 0.16f), colour);
                wing.gameObject.AddComponent<IntroAmbientMotion>().Configure(IntroAmbientMotion.Kind.Flap, side * (condor ? 8f : 35f), condor ? 0.4f : 3.5f,
                    (float)random.NextDouble());
            }

            bird.gameObject.AddComponent<IntroAmbientMotion>().Configure(IntroAmbientMotion.Kind.Orbit, radius, laps, (float)random.NextDouble(), condor ? 3f : 1f);
        }

        private static void Butterfly(Transform parent, Vector3 p, Material colour, Random random)
        {
            var butterfly = Pivot(parent, "Mariposa", p, new Vector3(0f, (float)random.NextDouble() * 360f, 0f));
            foreach (var side in new[] { -1f, 1f })
            {
                var wing = Pivot(butterfly, "Ala", Vector3.zero);
                Prim(wing, "Malla", PrimitiveType.Sphere, new Vector3(side * 0.06f, 0f, 0f), new Vector3(0.11f, 0.01f, 0.09f), colour);
                wing.gameObject.AddComponent<IntroAmbientMotion>().Configure(IntroAmbientMotion.Kind.Flap, side * 50f, 6f + (float)random.NextDouble() * 3f, (float)random.NextDouble());
            }

            butterfly.gameObject.AddComponent<IntroAmbientMotion>().Configure(IntroAmbientMotion.Kind.Drift, 0.8f + (float)random.NextDouble(), 0.15f, (float)random.NextDouble(), 0.25f);
        }

        // ---------- The magic forest and the clearing ----------

        private static void MagicLife(Transform magic)
        {
            var random = new Random(67);
            // Glowing spores drifting over the canopy along the flight, thicker where the camera flies through.
            foreach (var (centre, size) in new[] { (new Vector3(195f, 40f, 10f), new Vector3(100f, 60f, 120f)), (new Vector3(170f, 12f, 0f), new Vector3(70f, 18f, 40f)),
                         (new Vector3(260f, 15f, 20f), new Vector3(150f, 25f, 160f)) })
            {
                var spores = S.Particles(magic, "Esporas", centre, "#FFF3A8", "#B8FFF0", new Vector2(0.25f, 0.6f), new Vector2(0.1f, 0.4f), new Vector2(4f, 7f), -0.01f,
                    90f, ParticleSystemShapeType.Box, 1f, 0f, size, 0.8f, 600, false, true, 2.5f);
                var shape = spores.shape;
                shape.scale = size;
            }

            // Colourful birds circling over the canopy.
            var colours = new[] { _pink, _teal, _lemon, _lilac };
            for (var flock = 0; flock < 6; flock++)
            {
                var centre = new Vector3(Mathf.Lerp(MagicStart + 20f, 320f, flock / 5f), 18f + (float)random.NextDouble() * 20f, Mathf.Lerp(-40f, 80f, (float)random.NextDouble()));
                for (var i = 0; i < 5; i++)
                    Bird(magic, centre + new Vector3(((float)random.NextDouble() - 0.5f) * 6f, ((float)random.NextDouble() - 0.5f) * 3f, ((float)random.NextDouble() - 0.5f) * 6f),
                        0.9f, colours[random.Next(colours.Length)], false, 10f + (float)random.NextDouble() * 8f, 0.06f, random);
            }
        }

        private static void ClearingLife(Transform clearing)
        {
            var random = new Random(71);
            var wings = new[] { _pink, _teal, _lemon, _lilac, _coral };
            // Butterflies around the clearing's edge (away from the gnomes' close-ups in the middle).
            for (var i = 0; i < 26; i++)
            {
                var a = (float)random.NextDouble() * Mathf.PI * 2f;
                var r = 4.5f + (float)random.NextDouble() * 6f;
                var p = Clearing + new Vector3(Mathf.Cos(a) * r, 0.5f + (float)random.NextDouble() * 1.6f, Mathf.Sin(a) * r);
                Butterfly(clearing, p, wings[random.Next(wings.Length)], random);
            }
        }

        // ---------- The phone photo ----------

        private static void PhotoBackground(Transform phone)
        {
            // What the selfie caught behind him: sky, the magic forest and the motorhome's roof, flat like a photo.
            Prim(phone, "FotoCielo", PrimitiveType.Cube, new Vector3(0f, 0.35f, -0.012f), new Vector3(0.88f, 1.05f, 0.002f), Mat("FotoCielo", "#BFE6FF"));
            Prim(phone, "FotoSuelo", PrimitiveType.Cube, new Vector3(0f, -0.55f, -0.012f), new Vector3(0.88f, 0.64f, 0.002f), Mat("FotoSuelo", "#8FE3B0"));
            var crowns = new[] { _lilac, _coral, _mint, _pink, _teal };
            for (var i = 0; i < 7; i++)
                Prim(phone, "FotoArbol", PrimitiveType.Sphere, new Vector3(-0.38f + i * 0.13f, -0.12f + (i % 2) * 0.06f, -0.016f), new Vector3(0.16f, 0.16f, 0.002f), crowns[i % crowns.Length]);
            Prim(phone, "FotoCaravana", PrimitiveType.Cube, new Vector3(-0.3f, -0.28f, -0.02f), new Vector3(0.3f, 0.14f, 0.002f), _white);
            // His thumbs holding the phone.
            var skin = Mat("Piel", "#F3C9A8");
            Prim(phone, "PulgarI", PrimitiveType.Capsule, new Vector3(-0.52f, -0.5f, -0.04f), new Vector3(0.12f, 0.16f, 0.1f), skin, new Vector3(0f, 0f, -30f));
            Prim(phone, "PulgarD", PrimitiveType.Capsule, new Vector3(0.52f, -0.62f, -0.04f), new Vector3(0.12f, 0.16f, 0.1f), skin, new Vector3(0f, 0f, 30f));
        }
    }
}
