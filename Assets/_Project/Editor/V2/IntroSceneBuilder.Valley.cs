// The landscape of the intro (pass 2 of the sets): rolling ground instead of flat boards, faceted snowy mountains with a nearer
// range of green hills (the animatic's two layers), a lake with a shore, cartoon clouds, wildflowers on the verges and round
// bushes in the meadows. The ground stays exactly flat (y = 0) wherever something is staged on it: the road and its bend, the
// straight line to the puffball, the rabbit's stretch and the lake; it rolls into hills only away from them.
using System.Collections.Generic;
using BetterTogether.Cinematics;
using UnityEditor;
using UnityEngine;
using Random = System.Random;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    public static partial class IntroSceneBuilder
    {
        private static readonly Vector3 Lake = new(-120f, 0f, 75f);
        /// <summary>The Limpiopungo of the opening shot: a lagoon in the middle ground that mirrors the volcano.</summary>
        private static readonly Vector3 Lagoon = new(-285f, 0f, 95f);
        private static readonly string[] FlowerSpecies = { "SM_Flowers_Yellow", "SM_Flowers_Purple" };

        /// <summary>X where the copied Alturas level begins (its own terrain takes over there).</summary>
        private static float CopyStart => (Landing - CamperIntroPath.Rest).x - 50f;

        /// <summary>X where the magic forest begins: well past the bend, under the flight. Before it, only the Andean valley.</summary>
        private const float MagicStart = 140f;

        // ---------- Ground ----------

        /// <summary>Height of the landscape: 0 on and around everything staged, rolling hills further away.</summary>
        private static float Hills(float x, float z)
        {
            var road = DistanceToRoute(x, z);
            var weight = Smooth((road - 12f) / 45f);
            weight *= Smooth((Vector2.Distance(new Vector2(x, z), new Vector2(Lake.x, Lake.z)) - 52f) / 30f);
            weight *= Smooth((Vector2.Distance(new Vector2(x, z), new Vector2(Lagoon.x, Lagoon.z)) - 72f) / 30f);
            weight *= Smooth((CopyStart - 8f - x) / 40f);
            var n = Mathf.PerlinNoise(x * 0.011f + 3.1f, z * 0.011f + 7.7f) * 16f + Mathf.PerlinNoise(x * 0.04f + 11f, z * 0.04f + 2f) * 3f - 4f;
            // Towards the volcano the land rises into big irregular foothills.
            var rise = 1f + Smooth((z - 260f) / 500f) * 2.2f;
            return weight * Mathf.Max(0f, n) * rise;
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Horizontal distance to the road, its bend and the straight line he drives on past it.</summary>
        private static float DistanceToRoute(float x, float z)
        {
            var straight = x < 0f ? Mathf.Abs(z) : Mathf.Sqrt(x * x + z * z);
            if (x > 0f && x < 60f)
                straight = Mathf.Min(straight, Mathf.Abs(z));
            var toCentre = new Vector2(x - BendCentre.x, z - BendCentre.z);
            var angle = Mathf.Atan2(toCentre.y, toCentre.x) * Mathf.Rad2Deg;
            var bend = angle > -95f && angle < -15f ? Mathf.Abs(toCentre.magnitude - BendRadius) : float.MaxValue;
            return Mathf.Min(straight, bend);
        }

        private static Vector3 OnHills(Vector3 p) => new(p.x, Hills(p.x, p.z), p.z);

        /// <summary>A grid of the landscape between two corners, saved with the intro's meshes.</summary>
        private static void Terrain(Transform parent, string name, Vector2 min, Vector2 max, float cell, Material material,
            System.Func<float, float, int> field = null, Material[] fields = null)
        {
            var nx = Mathf.CeilToInt((max.x - min.x) / cell);
            var nz = Mathf.CeilToInt((max.y - min.y) / cell);
            var vertices = new Vector3[(nx + 1) * (nz + 1)];
            for (var j = 0; j <= nz; j++)
            for (var i = 0; i <= nx; i++)
            {
                var x = Mathf.Lerp(min.x, max.x, i / (float)nx);
                var z = Mathf.Lerp(min.y, max.y, j / (float)nz);
                // A hair below 0 where flat, so the road and the staged props sit cleanly on top.
                vertices[j * (nx + 1) + i] = new Vector3(x, Hills(x, z) - 0.03f, z);
            }

            // One submesh per field type (a patchwork of materials), or a single one.
            var count = fields != null && field != null ? fields.Length : 1;
            var lists = new List<int>[count];
            for (var m = 0; m < count; m++)
                lists[m] = new List<int>();
            for (var j = 0; j < nz; j++)
            for (var i = 0; i < nx; i++)
            {
                var a = j * (nx + 1) + i;
                var centre = (vertices[a] + vertices[a + nx + 2]) * 0.5f;
                var list = lists[count > 1 ? Mathf.Clamp(field(centre.x, centre.z), 0, count - 1) : 0];
                list.Add(a);
                list.Add(a + nx + 1);
                list.Add(a + 1);
                list.Add(a + 1);
                list.Add(a + nx + 1);
                list.Add(a + nx + 2);
            }

            var mesh = new Mesh { name = "Intro" + name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.subMeshCount = count;
            for (var m = 0; m < count; m++)
                mesh.SetTriangles(lists[m], m);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = count > 1 ? fields : new[] { material };
        }

        // ---------- Mountains, hills, lake ----------

        /// <summary>A rounded cartoon mountain (smooth shading, undulating flanks) with a snow cap of the same shape.</summary>
        private static void Mountain(Transform parent, Vector3 foot, float radius, float height, int seed, Material rock, Material snow, float snowFrom)
        {
            var random = new Random(seed);
            const int sides = 28, rings = 12;
            var wobble = new float[sides];
            for (var i = 0; i < sides; i++)
                wobble[i] = 0.82f + (float)random.NextDouble() * 0.3f;
            // Smooth the wobble around the cone, so the flanks undulate instead of breaking into facets.
            var soft = new float[sides];
            for (var i = 0; i < sides; i++)
                soft[i] = (wobble[(i + sides - 1) % sides] + 2f * wobble[i] + wobble[(i + 1) % sides]) * 0.25f;
            wobble = soft;
            var peak = new Vector3(((float)random.NextDouble() - 0.5f) * radius * 0.25f, height, ((float)random.NextDouble() - 0.5f) * radius * 0.15f);

            Vector3 Point(int side, float t)
            {
                var a = side * Mathf.PI * 2f / sides;
                // Rounded shoulders: the profile bulges near the foot and softens near the peak (a cartoon mountain, not a cone).
                var profile = Mathf.Pow(1f - t, 0.8f) * (1f - 0.18f * Mathf.Sin(t * Mathf.PI));
                var r = radius * profile * wobble[side % sides] * (1f + 0.04f * Mathf.Sin(t * 7f + side * 0.7f));
                var centre = Vector3.Lerp(Vector3.zero, peak, t);
                return centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }

            Mesh Build(string name, float from, float grow)
            {
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                // Shared vertices: smooth normals, so the light bands follow the rounded form.
                for (var ring = 0; ring <= rings; ring++)
                for (var side = 0; side <= sides; side++)
                    vertices.Add(Point(side % sides, Mathf.Lerp(from, 1f, ring / (float)rings)) * grow);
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

            var mountain = new GameObject("Montana");
            mountain.transform.SetParent(parent, false);
            mountain.transform.position = foot;
            mountain.AddComponent<MeshFilter>().sharedMesh = Build("IntroMontana" + seed, 0f, 1f);
            mountain.AddComponent<MeshRenderer>().sharedMaterial = rock;
            if (snow == null)
                return;
            var cap = new GameObject("Nieve");
            cap.transform.SetParent(mountain.transform, false);
            cap.AddComponent<MeshFilter>().sharedMesh = Build("IntroNieve" + seed, snowFrom, 1.015f);
            cap.AddComponent<MeshRenderer>().sharedMaterial = snow;
        }

        private static void Landscape(Transform set)
        {
            var random = new Random(23);
            var far = Group("Montanas");
            far.SetParent(set, false);
            var blue = ValleyMat("MontanaLejana", "#9AA6D2");
            var green = ValleyMat("Colina", "#86BC86");
            // Far range: big blue-grey peaks with snow. Near range: low green hills (no snow), like the animatic's two layers.
            for (var i = 0; i < 11; i++)
            {
                var x = Mathf.Lerp(-560f, 330f, i / 10f) + ((float)random.NextDouble() - 0.5f) * 50f;
                var height = 40f + (float)random.NextDouble() * 50f;
                Mountain(far, new Vector3(x, -4f, 1100f + (float)random.NextDouble() * 150f), height * 2.4f, height, 100 + i, blue, null, 1f);
            }

            for (var i = 0; i < 9; i++)
            {
                var x = Mathf.Lerp(-520f, 260f, i / 8f) + ((float)random.NextDouble() - 0.5f) * 40f;
                var height = 14f + (float)random.NextDouble() * 14f;
                Mountain(far, new Vector3(x, -6f, 520f + (float)random.NextDouble() * 80f), height * 7f, height, 200 + i, green, null, 1f);
            }

            // Rumiñahui: the dark, jagged neighbour, off to the left so it frames the volcano instead of competing.
            // A massif of eroded crags: several peaks of different heights, a dusting of snow on the highest.
            var ruminahui = ValleyMat("Ruminahui", "#8F8CB8");
            foreach (var (dx, dz, r, h, seed) in new[] { (0f, 0f, 430f, 470f, 300), (210f, 60f, 300f, 400f, 301), (-190f, 40f, 280f, 360f, 302), (380f, 120f, 260f, 300f, 303), (-360f, 90f, 240f, 280f, 304) })
                Mountain(far, new Vector3(-1100f + dx, -40f, 1850f + dz), r, h, seed, ruminahui, h > 450f ? _snow : null, 0.82f);
            BuildLagoon(set);

            // The lake: a light shore ring under the water.
            Prim(set, "Orilla", PrimitiveType.Cylinder, Lake + Vector3.up * 0.005f, new Vector3(90f, 0.01f, 60f), ValleyMat("Orilla", "#D8EBC0"));
            Prim(set, "Lago", PrimitiveType.Cylinder, Lake + Vector3.up * 0.02f, new Vector3(80f, 0.02f, 50f), ValleyMat("Agua", "#5FB4E8"));
            Prim(set, "Reflejo", PrimitiveType.Cylinder, Lake + new Vector3(-8f, 0.03f, 6f), new Vector3(30f, 0.01f, 6f), Mat("Brillo", "#BFE6FA"), new Vector3(0f, 25f, 0f));
        }

        /// <summary>The Limpiopungo: golden shore, dark still water and a stylized reflection of the volcano (an inverted
        /// triangle on the water, its snow tip towards the camera), with reeds along the edge.</summary>
        private static void BuildLagoon(Transform set)
        {
            var group = Pivot(set, "Limpiopungo", Lagoon);
            Prim(group, "Orilla", PrimitiveType.Cylinder, new Vector3(0f, 0.005f, 0f), new Vector3(150f, 0.01f, 92f), ValleyMat("OrillaParamo", "#E2CC8E"));
            Prim(group, "Agua", PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), new Vector3(136f, 0.02f, 80f), ValleyMat("AguaLaguna", "#5A86C0"));
            // The reflection: the volcano's silhouette laid on the water, upside down (base at the far shore, peak towards us).
            var body = new Mesh { name = "IntroReflejo" };
            body.vertices = new[] { new Vector3(-52f, 0f, 34f), new Vector3(52f, 0f, 34f), new Vector3(0f, 0f, -30f) };
            body.triangles = new[] { 0, 1, 2 };
            body.RecalculateNormals();
            _meshes.Add(body);
            var snow = new Mesh { name = "IntroReflejoNieve" };
            snow.vertices = new[] { new Vector3(-17f, 0f, -9f), new Vector3(17f, 0f, -9f), new Vector3(0f, 0f, -30f) };
            snow.triangles = new[] { 0, 1, 2 };
            snow.RecalculateNormals();
            _meshes.Add(snow);
            S.Spawn(group, "ReflejoVolcan", body, ValleyMat("ReflejoVolcan", "#7C8CC0"), new Vector3(0f, 0.035f, 0f), Quaternion.identity, 1f, local: true);
            S.Spawn(group, "ReflejoNieve", snow, Mat("ReflejoNieve", "#DCE8F6"), new Vector3(0f, 0.04f, 0f), Quaternion.identity, 1f, local: true);
            Prim(group, "Brillo", PrimitiveType.Cube, new Vector3(-18f, 0.045f, 8f), new Vector3(26f, 0.005f, 0.5f), Mat("BrilloAgua", "#BFE0FA"));
            Prim(group, "Brillo", PrimitiveType.Cube, new Vector3(14f, 0.045f, 14f), new Vector3(18f, 0.005f, 0.4f), Mat("BrilloAgua", "#BFE0FA"));
            var random = new Random(83);
            for (var i = 0; i < 40; i++)
            {
                var a = (float)random.NextDouble() * Mathf.PI * 2f;
                var p = Lagoon + new Vector3(Mathf.Cos(a) * (68f + (float)random.NextDouble() * 5f), 0f, Mathf.Sin(a) * (40f + (float)random.NextDouble() * 4f));
                GroundPlant(group, p, random);
            }
        }

        /// <summary>
        /// The shot 2 postcard (Cotopaxi from Limpiopungo): chuquiraguas framing both lower corners close to the lens, a
        /// band of chuquiraguas, cushion plants and golden pajonal between the road and the lagoon (the páramo's gold, not lawn green), and a
        /// herd of wild horses grazing by the water for scale.
        /// </summary>
        private static void OpeningHeroes(Transform set, Vector3 camera)
        {
            var random = new Random(211);
            float R() => (float)random.NextDouble();
            // Framing (16-22 m ahead of the lens, so they fall inside the frame): chuquiraguas with their orange flowers on the
            // lower corners, cushion plants at their feet. Cotopaxi has no frailejones (direccion-de-arte.md §3.1).
            foreach (var (dx, dz, h) in new[] { (-10.5f, 16f, 1.8f), (-12.5f, 19f, 1.4f), (14f, 18f, 1.6f), (-8.5f, 15f, 0.3f), (12f, 16f, 0.25f) })
                ParamoPlant(set, OnHills(new Vector3(camera.x + dx, 0f, camera.z + dz)), h, random);
            // The páramo band between the road and the lagoon: chuquiraguas and cushion plants among golden tussock.
            var tussock = AssetDatabase.LoadAssetAtPath<Mesh>(GeneratedMeshes + "/Intro_Pajonal.asset");
            // 110, not 260: dressed for the old aerial crane; from the new low opening camera the near pajonal hides most of it
            // and it cost ~0.8 M triangles in frame.
            for (var i = 0; i < 110; i++)
            {
                var p = new Vector3(camera.x + (R() - 0.5f) * 220f, 0f, Mathf.Lerp(8f, 60f, R()));
                if (DistanceToRoute(p.x, p.z) < 6f || Vector2.Distance(new Vector2(p.x, p.z), new Vector2(Lake.x, Lake.z)) < 44f)
                    continue;
                p = OnHills(p);
                // Scattered groves among the tussock, knee-to-head high: a lining of tall plants along the road reads as a palm avenue.
                if (R() < 0.12f && DistanceToRoute(p.x, p.z) > 14f)
                {
                    var grove = 2 + random.Next(3);
                    for (var k = 0; k < grove; k++)
                        ParamoPlant(set, OnHills(p + new Vector3((R() - 0.5f) * 6f, 0f, (R() - 0.5f) * 6f)), k == 0 ? 1.2f + R() * 0.5f : 0.15f + R() * 0.3f, random);
                }
                else if (tussock != null)
                    S.Alive(S.Spawn(set, "Pajonal", tussock, _tussock, p, Quaternion.Euler(0f, R() * 360f, 0f), 1.4f + R() * 1.4f), 3f, 0.3f, 0.02f);
            }

            // Wild horses grazing by the lagoon: tiny next to the volcano, the scale that makes it immense.
            for (var i = 0; i < 6; i++)
                Horse(set, OnHills(new Vector3(Lake.x - 40f + R() * 50f, 0f, Lake.z - 42f + R() * 8f)), random);
        }

        private static Material _cushionGreen, _cushionFlower, _chuquiraguaLeaves, _chuquiraguaFlower;
        private static Mesh _cushionMesh, _chuquiraguaMesh;

        /// <summary>
        /// The páramo plants of Cotopaxi itself (no frailejones there: in Ecuador they only grow in El Ángel and the Llanganates).
        /// Tall ones (height 1.2 m or more) are a chuquiragua, the «flor del andinista»: a rounded shrub of small stiff leaves
        /// crowned with orange flower heads. Short ones are cushion plants (almohadillas, Azorella / Plantago rigida): vivid green
        /// domes that hug the ground in wet hollows, dotted with tiny white flowers. Both read as soft cartoon shapes.
        /// </summary>
        private static Transform ParamoPlant(Transform parent, Vector3 p, float height, Random random)
        {
            float R() => (float)random.NextDouble();
            if (height >= 1.2f)
            {
                _chuquiraguaLeaves ??= Recolour("M2P_ArbolPiruleta", "IntroChuquiraguaHeroe", "#3A5A30", "#9DB85E", "#B8C878", null, shadow: new Color(0.62f, 0.66f, 0.6f, 1f));
                _chuquiraguaFlower ??= ValleyMat("ChuquiraguaFlor", "#FF8A1E");
                _chuquiraguaMesh ??= PlantMeshFactory.LeafCluster("Intro_ChuquiraguaHojas", 233, 90, 0.34f, 0.12f);
                var shrub = Pivot(parent, "Chuquiragua", p, new Vector3(0f, R() * 360f, 0f));
                var width = height * 0.8f;
                // Three overlapping leaf balls: a lumpy, wind-shaped shrub, wider than tall.
                foreach (var (x, y, z, k) in new[] { (0f, 0.45f, 0f, 1f), (0.32f, 0.32f, 0.1f, 0.75f), (-0.3f, 0.3f, -0.12f, 0.7f) })
                {
                    var ball = S.Spawn(shrub, "Copa", _chuquiraguaMesh, _chuquiraguaLeaves, new Vector3(x * width, y * height, z * width), Quaternion.Euler(0f, R() * 360f, 0f), 1f, local: true);
                    ball.transform.localScale = new Vector3(width * k, height * 0.62f * k, width * k);
                }

                // Orange flower heads on top: the colour accent of the whole páramo.
                for (var i = 0; i < 9 + random.Next(6); i++)
                {
                    var a = R() * Mathf.PI * 2f;
                    var r = R() * 0.42f * width;
                    var top = new Vector3(Mathf.Cos(a) * r, height * (0.78f + 0.12f * (1f - r / (0.42f * width))), Mathf.Sin(a) * r);
                    Prim(shrub, "Flor", PrimitiveType.Sphere, top, new Vector3(0.13f, 0.1f, 0.13f) * (0.8f + height * 0.25f), _chuquiraguaFlower);
                }

                S.Alive(shrub.gameObject, 1.5f, 0.12f, 0.01f);
                return shrub;
            }

            _cushionGreen ??= Recolour("M2P_ArbolPiruleta", "IntroAlmohadilla", "#2F6A2A", "#9ED45A", "#B6E070", null, shadow: new Color(0.58f, 0.68f, 0.6f, 1f));
            _cushionFlower ??= ValleyMat("AlmohadillaFlor", "#FFFBEA");
            _cushionMesh ??= PlantMeshFactory.LeafCluster("Intro_AlmohadillaHojas", 241, 140, 0.18f, 0.08f);
            var cushion = Pivot(parent, "Almohadilla", p, new Vector3(0f, R() * 360f, 0f));
            // A cluster of 2-4 flattened domes melting into each other, like moss on a rock.
            var size = 0.8f + height * 1.6f;
            for (var i = 0; i < 2 + random.Next(3); i++)
            {
                var at = new Vector3((R() - 0.5f) * size * 0.9f, 0f, (R() - 0.5f) * size * 0.9f);
                var k = size * (0.45f + R() * 0.35f);
                var dome = S.Spawn(cushion, "Cojin", _cushionMesh, _cushionGreen, at, Quaternion.Euler(0f, R() * 360f, 0f), 1f, local: true);
                dome.transform.localScale = new Vector3(k, k * 0.38f, k);
                for (var f = 0; f < 4; f++)
                {
                    var a = R() * Mathf.PI * 2f;
                    var r = R() * 0.32f * k;
                    Prim(cushion, "Florecita", PrimitiveType.Sphere, at + new Vector3(Mathf.Cos(a) * r, k * 0.17f, Mathf.Sin(a) * r), Vector3.one * 0.05f, _cushionFlower);
                }
            }

            return cushion;
        }

        /// <summary>Golden páramo, chuquiraguas and rocks in front of the opening camera: the foreground layer of shot 2.</summary>
        private static void OpeningForeground(Transform set, Vector3 camera, Vector3 look)
        {
            var random = new Random(89);
            var group = Group("PrimerPlanoApertura");
            group.SetParent(set, false);
            var forward = new Vector3(look.x - camera.x, 0f, look.z - camera.z).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            var tussock = AssetDatabase.LoadAssetAtPath<Mesh>(GeneratedMeshes + "/Intro_Pajonal.asset");
            // The near field of view stays open: no tree wall between the lens and the lagoon and volcano.
            for (var i = _forest.Count - 1; i >= 0; i--)
            {
                var tree = _forest[i].tree;
                if (tree == null)
                    continue;
                var v = tree.position - camera;
                v.y = 0f;
                var depth = Vector3.Dot(v, forward);
                if (depth > 0f && depth < 320f && Mathf.Abs(Vector3.Dot(v, right)) < depth * 0.42f + 10f)
                {
                    Object.DestroyImmediate(tree.gameObject);
                    _forest.RemoveAt(i);
                }
            }

            // 90, not 320: this foreground was for the old aerial crane of shot 2 (2.6 M triangles in the new opening's frame).
            for (var i = 0; i < 90; i++)
            {
                var depth = 40f + (float)random.NextDouble() * 140f;
                var side = ((float)random.NextDouble() - 0.5f) * depth * 1.4f;
                var p = OnHills(camera + forward * depth + right * side);
                if (DistanceToRoute(p.x, p.z) < 8f)
                    continue;
                if (random.NextDouble() < 0.75 && tussock != null)
                {
                    var size = 1.2f + (float)random.NextDouble() * 1.4f;
                    S.Alive(S.Spawn(group, "Pajonal", tussock, _tussock, p, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), size), 3f, 0.3f, 0.02f);
                }
                else if (random.NextDouble() < 0.6)
                {
                    var size = 0.8f + (float)random.NextDouble() * 0.8f;
                    var bush = S.Spawn(group, "Chuquiragua", _roundBall, _chuquiragua, p + Vector3.up * size * 0.35f, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), size);
                    bush.transform.localScale = new Vector3(size, size * 0.75f, size);
                }
                else
                {
                    Stone(group, p, 0.6f + (float)random.NextDouble() * 1.4f, random);
                }
            }

            // A few alders just past both edges of the frame: one species, half out of shot, so they frame without cluttering
            // (the chuquiraguas of OpeningHeroes are the near frame).
            foreach (var edge in new[] { -1f, 1f })
                for (var i = 0; i < 7; i++)
                {
                    var depth = 50f + (float)random.NextDouble() * 110f;
                    var side = edge * (depth * (0.62f + (float)random.NextDouble() * 0.3f) + 8f);
                    var p = OnHills(camera + forward * depth + right * side);
                    if (DistanceToRoute(p.x, p.z) < 10f)
                        continue;
                    AndeanTree(group, p, 9f + (float)random.NextDouble() * 8f, random, Species.Aliso);
                }

            // Alder groves (no pines: they read as another game) on the rising foothills between the lagoon and the volcano.
            // Kept light: they are far, small and only read as dark masses.
            var groves = 0;
            for (var attempt = 0; attempt < 200 && groves < 8; attempt++)
            {
                var centre = new Vector3(Mathf.Lerp(-560f, 60f, (float)random.NextDouble()), 0f, Mathf.Lerp(300f, 1000f, (float)random.NextDouble()));
                if (Hills(centre.x, centre.z) < 10f)
                    continue;
                // 8-15 trees: at 300-1000 m a grove reads by its mass, and 14 groves of up to 38 trees cost 2.2 M triangles in
                // the opening's frame (each tree is a few pixels there).
                var count = 8 + random.Next(8);
                for (var i = 0; i < count; i++)
                {
                    var p = OnHills(centre + new Vector3(((float)random.NextDouble() - 0.5f) * 60f, 0f, ((float)random.NextDouble() - 0.5f) * 40f));
                    AndeanTree(group, p, 12f + (float)random.NextDouble() * 6f, random, Species.Aliso);
                }

                groves++;
            }
        }

        // ---------- Clouds ----------

        private static void Clouds(Transform set)
        {
            var white = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/IntroNube.mat");
            if (white == null)
            {
                white = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(white, Folder + "/IntroNube.mat");
            }

            white.SetColor("_BaseColor", S.Hex("#FFFFFF"));
            EditorUtility.SetDirty(white);
            var group = Group("Nubes");
            group.SetParent(set, false);
            var random = new Random(31);
            // Over the valley (seen from the crane and the road) and around the flight (the slow-motion waltz is among clouds).
            for (var i = 0; i < 26; i++)
            {
                var at = new Vector3(Mathf.Lerp(-480f, 200f, (float)random.NextDouble()), 120f + (float)random.NextDouble() * 70f,
                    Mathf.Lerp(120f, 420f, (float)random.NextDouble()));
                // C7.C: nothing hangs between the shot 2 lens and the volcano (same bearing and elevation as the cone).
                var toCloud = at - new Vector3(OpeningX, 2f, 0f);
                var bearing = Mathf.Atan2(toCloud.x, toCloud.z) * Mathf.Rad2Deg;
                var elevation = Mathf.Atan2(toCloud.y, new Vector2(toCloud.x, toCloud.z).magnitude) * Mathf.Rad2Deg;
                if (Mathf.Abs(bearing - 2.9f) < 16f && elevation > 6f && elevation < 36f)
                    continue;
                Cloud(group, at, 18f + (float)random.NextDouble() * 22f, white, random);
            }

            for (var i = 0; i < 16; i++)
                Cloud(group, new Vector3(Mathf.Lerp(40f, 260f, (float)random.NextDouble()), 45f + (float)random.NextDouble() * 50f,
                    Mathf.Lerp(25f, 200f, (float)random.NextDouble())), 8f + (float)random.NextDouble() * 12f, white, random);
        }

        private static void Cloud(Transform parent, Vector3 centre, float size, Material material, Random random) => BuildCloud(parent, centre, size, material, random);

        // ---------- Verges and meadows ----------

        private static Material _stone;

        /// <summary>A rounded river stone (smooth, squashed, half sunk), in the soft style of the game's rocks.</summary>
        private static void Stone(Transform parent, Vector3 p, float size, Random random)
        {
            _stone ??= StoneMaterial();
            var stone = Prim(parent, "Canto", PrimitiveType.Sphere, p + Vector3.up * size * 0.18f,
                new Vector3(size * (1.1f + (float)random.NextDouble() * 0.5f), size * (0.55f + (float)random.NextDouble() * 0.25f), size), _stone,
                new Vector3(((float)random.NextDouble() - 0.5f) * 14f, (float)random.NextDouble() * 360f, ((float)random.NextDouble() - 0.5f) * 14f));
            if (random.NextDouble() < 0.5)
                Prim(stone, "Canto", PrimitiveType.Sphere, new Vector3(0.45f, -0.2f, 0.3f), Vector3.one * 0.5f, _stone);
        }

        private static Material StoneMaterial()
        {
            var material = ValleyMat("Canto", "#BDB4D2");
            material.SetColor("_PatchColor", S.Hex("#9FB08A"));
            material.SetFloat("_PatchStrength", 0.45f);
            material.SetFloat("_PatchScale", 0.9f);
            material.SetFloat("_PatchCover", 0.35f);
            return material;
        }

        /// <summary>Living grass on the verges of every road shot: the same stylised blades as the gnomes' clearing.</summary>
        private static void VergeGrass(Transform set)
        {
            // The clearing's living grass, recoloured to the páramo's golden tussock (Cotopaxi's pajonal), not lawn green.
            if (AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/V2/M2P_CespedVivo.mat") == null)
                return;
            var blades = Recolour("M2P_CespedVivo", "IntroCesped", "#4E6A2A", "#E2CF6E", "#D4B85A", "#FFF6D8");
            var group = Group("CespedArcen");
            group.SetParent(set, false);
            bool Keep(Vector2 p) => Mathf.Abs(DistanceToRoute(p.x, p.y)) > RoadWidth * 0.5f + 0.25f && Hills(p.x, p.y) < 0.4f;
            var index = 0;
            for (var x = RoadStart; x < 30f; x += 40f, index++)
                foreach (var side in new[] { -1f, 1f })
                {
                    var rect = side < 0f ? new Rect(x, -16f, 40f, 12.5f) : new Rect(x, 3.5f, 40f, 12.5f);
                    foreach (var mesh in PlantMeshFactory.GrassField($"Intro_Cesped_{index}_{(side < 0f ? "S" : "N")}", 300 + index * 2 + (side < 0f ? 0 : 1), rect, 9000,
                                 new Vector2(0.25f, 0.6f), Keep))
                    {
                        var go = S.Spawn(group, mesh.name, mesh, blades, Vector3.zero, Quaternion.identity, 1f);
                        go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
        }

        private static void Meadows(Transform set)
        {
            var random = new Random(41);
            var group = Group("Praderas");
            group.SetParent(set, false);
            // Wildflowers from the Alturas garden along both verges and around the rabbit's stretch (never on the asphalt).
            var flowers = 0;
            for (var attempt = 0; attempt < 3000 && flowers < 260; attempt++)
            {
                var x = Mathf.Lerp(RoadStart, -2f, (float)random.NextDouble());
                var side = random.NextDouble() < 0.5 ? -1f : 1f;
                var z = side * (RoadWidth * 0.5f + 0.6f + (float)random.NextDouble() * 9f);
                var species = FlowerSpecies[random.Next(FlowerSpecies.Length)];
                var flower = Clone(species, group, new Vector3(x, 0f, z), 0.35f + (float)random.NextDouble() * 0.35f, (float)random.NextDouble() * 360f, random);
                if (flower != null)
                    flowers++;
            }

            // Pencos and sigse on the verges and along the fences: the foreground layer of the road shots.
            for (var i = 0; i < 160; i++)
            {
                var x = Mathf.Lerp(RoadStart, MagicStart - 10f, (float)random.NextDouble());
                var z = (random.NextDouble() < 0.5 ? -1f : 1f) * (RoadWidth * 0.5f + 2.5f + (float)random.NextDouble() * 12f);
                if (x > -100f && x < -45f && Mathf.Abs(z) < 7f)
                    continue; // the rabbit's close-ups keep a clean verge right behind him
                if (x > -6f && (Vector3.Distance(new Vector3(x, 0f, z), Puffball) < 8f || Mathf.Abs(DistanceToRoute(x, z)) < 4f))
                    continue;
                var plant = GroundPlant(group, OnHills(new Vector3(x, 0f, z)), random);
                _forest.Add((plant, 1.5f, 1f));
            }

            // Flower carpets: clumps of 8 to 14 flowers of one kind, like real wildflower patches.
            for (var clump = 0; clump < 40; clump++)
            {
                var centre = new Vector3(Mathf.Lerp(RoadStart, MagicStart - 10f, (float)random.NextDouble()), 0f,
                    (random.NextDouble() < 0.5 ? -1f : 1f) * (RoadWidth * 0.5f + 1.5f + (float)random.NextDouble() * 14f));
                if (DistanceToRoute(centre.x, centre.z) < RoadWidth * 0.5f + 1f)
                    continue;
                var species = FlowerSpecies[random.Next(FlowerSpecies.Length)];
                var count = 8 + random.Next(7);
                for (var i = 0; i < count; i++)
                {
                    var p = centre + new Vector3(((float)random.NextDouble() - 0.5f) * 2.4f, 0f, ((float)random.NextDouble() - 0.5f) * 1.6f);
                    Clone(species, group, OnHills(p), 0.3f + (float)random.NextDouble() * 0.3f, (float)random.NextDouble() * 360f, random);
                }
            }

            // Round bushes (the leafy tree's ball on the ground) scattered over the meadows.
            for (var i = 0; i < 140; i++)
            {
                var p = new Vector3(Mathf.Lerp(RoadStart, -6f, (float)random.NextDouble()), 0f, Mathf.Lerp(-110f, 160f, (float)random.NextDouble()));
                if (Mathf.Abs(p.z) < 7f || Vector2.Distance(new Vector2(p.x, p.z), new Vector2(Lake.x, Lake.z)) < 46f)
                    continue;
                p = OnHills(p);
                var size = 0.9f + (float)random.NextDouble() * 1.6f;
                var bush = S.Spawn(group, "Arbusto", _roundBall, _roundGreen, p + Vector3.up * size * 0.45f, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), size);
                bush.transform.localScale = new Vector3(size * 1.3f, size * 0.85f, size * 1.15f);
                _forest.Add((bush.transform, size, size));
            }
        }
    }
}
