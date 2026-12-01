// Card C2.D: the valley's soft cartoon shapes. Trees get curved, flared, tapering trunks and "cloud" crowns made of a few
// overlapping round lobes (each lobe shades from a dark belly to a bright top, so a crown reads as two or three tones),
// the same idiom as the ferns and the Abeto Gorro of Alturas. The same lobes build the poster clouds (white top, lavender base).
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Random = System.Random;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    public static partial class IntroSceneBuilder
    {
        /// <summary>A tree silhouette: trunk mesh, crown mesh and where the crown sits on the trunk.</summary>
        private sealed class TreeShape
        {
            public Mesh Trunk, Crown;
            public Vector3 CrownAt;
        }

        private struct Lobe
        {
            public Vector3 Centre, Radii;
            public float Flat; // How much of the lower half is kept (1 = full ball, 0.25 = nearly flat belly).
        }

        private static TreeShape[] _alisoShapes, _molleShapes, _polylepisShapes, _cypressShapes, _eucalyptusShapes;
        private static Mesh[] _cloudBodies, _cloudBases;
        private static Material _cloudBase;

        private static void PrepareValleyShapes()
        {
            // Alder: tall and slim, stout and round, crooked.
            _alisoShapes = new[]
            {
                Tree("Aliso_Esbelto", 91, 3.6f, t => new Vector3(Mathf.Sin(t * 2.4f) * 0.12f, 0f, 0f), 0.2f, 0.1f, 0.9f,
                    Cluster(new Random(1), 5, 0.55f, 2.0f, 0.95f, 0.5f, Vector3.zero, 1.15f), 0.3f, new[] { (0.72f, 20f, 40f, 0.9f, 0.07f) }),
                Tree("Aliso_Rechoncho", 92, 2.3f, t => new Vector3(Mathf.Sin(t * 3f) * 0.08f, 0f, 0f), 0.3f, 0.17f, 0.9f,
                    Cluster(new Random(2), 6, 1.25f, 0.5f, 1.2f, 0.35f, Vector3.zero, 0.85f), 0.35f, new[] { (0.7f, 200f, 35f, 1.0f, 0.1f), (0.8f, 330f, 45f, 0.9f, 0.08f) }),
                Tree("Aliso_Torcido", 93, 3.2f, t => new Vector3(t * t * 0.9f + Mathf.Sin(t * 6f) * 0.12f, 0f, Mathf.Sin(t * 3.2f) * 0.2f), 0.22f, 0.11f, 0.8f,
                    Cluster(new Random(3), 5, 0.9f, 1.0f, 1.0f, 0.4f, new Vector3(0.22f, 0f, 0.08f), 1f), 0.3f, new[] { (0.6f, 150f, 45f, 0.9f, 0.08f) }),
            };
            // Molle: short crooked trunk, broad drooping umbrella.
            _molleShapes = new[]
            {
                Tree("Molle_Ancho", 94, 2.0f, t => new Vector3(Mathf.Sin(t * 3.4f) * 0.25f, 0f, Mathf.Sin(t * 2f) * 0.1f), 0.26f, 0.14f, 1f,
                    Cluster(new Random(4), 6, 1.7f, 0.3f, 1.0f, 0.4f, Vector3.zero, 0.6f), 0.15f, new[] { (0.6f, 20f, 40f, 1.2f, 0.09f), (0.7f, 140f, 35f, 1.2f, 0.08f), (0.65f, 260f, 38f, 1.1f, 0.08f) }),
                Tree("Molle_Torcido", 95, 2.2f, t => new Vector3(t * t * 0.7f, 0f, Mathf.Sin(t * 4f) * 0.2f), 0.24f, 0.13f, 1f,
                    Cluster(new Random(5), 5, 1.4f, 0.4f, 1.05f, 0.35f, new Vector3(0.3f, 0f, 0f), 0.65f), 0.15f, new[] { (0.55f, 100f, 40f, 1.1f, 0.08f), (0.7f, 300f, 40f, 1.1f, 0.08f) }),
            };
            // Polylepis: twisted, leaning trunk with a few small tufted crowns.
            _polylepisShapes = new[]
            {
                Tree("Polylepis_Torcido", 96, 3.2f, t => new Vector3(Mathf.Sin(t * 5.5f) * 0.3f + t * 0.4f, 0f, Mathf.Cos(t * 4f) * 0.18f - 0.18f), 0.2f, 0.09f, 0.8f,
                    Cluster(new Random(6), 3, 0.8f, 0.9f, 0.62f, 0.5f, Vector3.zero, 0.8f), 0.1f, new[] { (0.55f, 60f, 40f, 0.9f, 0.06f), (0.75f, 250f, 40f, 0.9f, 0.06f) }),
                Tree("Polylepis_Esbelto", 97, 3.6f, t => new Vector3(Mathf.Sin(t * 3.6f) * 0.3f, 0f, t * 0.35f), 0.17f, 0.08f, 0.8f,
                    Cluster(new Random(7), 4, 0.75f, 1.1f, 0.58f, 0.5f, new Vector3(0.1f, 0f, 0.1f), 0.8f), 0.1f, new[] { (0.6f, 120f, 40f, 0.9f, 0.06f), (0.8f, 300f, 40f, 0.8f, 0.05f) }),
            };
            // Cypress: a dark flame of stacked lobes on a short trunk.
            _cypressShapes = new[]
            {
                Tree("Cipres_Llama", 98, 0.9f, t => new Vector3(Mathf.Sin(t * 2f) * 0.04f, 0f, 0f), 0.2f, 0.12f, 0.6f, Flame(new Random(8), 6, 0.66f, 0.62f), 0.3f, null),
                Tree("Cipres_Gordo", 99, 0.8f, t => new Vector3(Mathf.Sin(t * 2f) * 0.04f, 0f, 0f), 0.2f, 0.12f, 0.6f, Flame(new Random(9), 5, 0.85f, 0.7f), 0.3f, null),
            };
            // Eucalyptus: tall, narrow crown of stacked round lobes (no flat bellies: those are the magic forest's umbrellas) on a pale, slender trunk.
            _eucalyptusShapes = new[]
            {
                Tree("Eucalipto_A", 100, 5.6f, t => new Vector3(Mathf.Sin(t * 3.1f) * 0.25f, 0f, t * t * 0.3f), 0.2f, 0.09f, 0.8f,
                    Cluster(new Random(10), 6, 0.5f, 3.4f, 0.8f, 1f, new Vector3(0.05f, 0f, 0f), 1.5f), 0.3f, new[] { (0.62f, 30f, 45f, 1.0f, 0.06f), (0.78f, 210f, 45f, 1.0f, 0.06f) }),
                Tree("Eucalipto_B", 101, 6.0f, t => new Vector3(t * t * 0.5f, 0f, Mathf.Sin(t * 3.6f) * 0.2f), 0.19f, 0.09f, 0.8f,
                    Cluster(new Random(11), 5, 0.45f, 2.8f, 0.78f, 1f, new Vector3(0.1f, 0f, 0f), 1.55f), 0.3f, new[] { (0.7f, 100f, 45f, 0.9f, 0.06f) }),
            };

            // Poster clouds: a row of 4 to 6 lobes (white) over a lavender base of squashed lobes, flat bottom like a cartoon cloud.
            _cloudBodies = new Mesh[4];
            _cloudBases = new Mesh[4];
            for (var v = 0; v < 4; v++)
            {
                var random = new Random(500 + v);
                var puffs = 4 + v % 3;
                var body = new List<Lobe>();
                var under = new List<Lobe>();
                for (var i = 0; i < puffs; i++)
                {
                    var x = (i - (puffs - 1) * 0.5f) * 0.45f;
                    var edge = i == 0 || i == puffs - 1;
                    var r = (0.42f + (float)random.NextDouble() * 0.3f + (edge ? 0f : 0.1f)) * (edge ? 0.75f : 1f);
                    body.Add(new Lobe { Centre = new Vector3(x, 0.08f + r * 0.28f, ((float)random.NextDouble() - 0.5f) * 0.18f), Radii = new Vector3(r * 1.25f, r, r), Flat = 0.5f });
                    under.Add(new Lobe { Centre = new Vector3(x, 0.05f, 0f), Radii = new Vector3(r * 1.22f, r * 0.42f, r * 1.0f), Flat = 0.5f });
                }

                _cloudBodies[v] = MeshFromLobes("Valle_NubeCuerpo" + v, body, random, 0.03f, 7, 12, saveAsset: false);
                _cloudBases[v] = MeshFromLobes("Valle_NubeBase" + v, under, random, 0.02f, 6, 12, saveAsset: false);
            }
        }

        // ---------- Tree builders ----------

        private static TreeShape Tree(string name, int seed, float height, System.Func<float, Vector3> bend, float baseR, float topR, float flare,
            List<Lobe> crown, float sink, (float t, float yaw, float pitch, float length, float radius)[] branches)
        {
            var random = new Random(seed);
            // Trunk: starts under the ground with a root flare, bends, tapers; a few branches reach for the crown.
            var spine = new List<Vector3> { new Vector3(0f, -0.25f, 0f) };
            var radii = new List<float> { baseR * (1f + flare) };
            const int steps = 9;
            for (var k = 0; k <= steps; k++)
            {
                var t = k / (float)steps;
                var p = bend(t);
                spine.Add(new Vector3(p.x, height * t, p.z));
                radii.Add(Mathf.Lerp(baseR, topR, Mathf.Pow(t, 0.8f)) * (1f + flare * Mathf.Exp(-t * 9f)));
            }

            var trunk = PlantMeshFactory.TubeBuilder(spine, radii, 9);
            if (branches != null)
                foreach (var (t, yaw, pitch, length, radius) in branches)
                {
                    var from = bend(t);
                    from.y = height * t;
                    var a = yaw * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Cos(a) * Mathf.Cos(pitch * Mathf.Deg2Rad), Mathf.Sin(pitch * Mathf.Deg2Rad), Mathf.Sin(a) * Mathf.Cos(pitch * Mathf.Deg2Rad));
                    var branchSpine = new List<Vector3>();
                    var branchRadii = new List<float>();
                    for (var k = 0; k <= 3; k++)
                    {
                        // Curves upwards as it grows, like a real limb.
                        branchSpine.Add(from + dir * (length * k / 3f) + Vector3.up * (length * 0.22f * k * k / 9f) - dir * 0.05f);
                        branchRadii.Add(radius * (1f - 0.75f * k / 3f));
                    }

                    trunk.Append(PlantMeshFactory.TubeBuilder(branchSpine, branchRadii, 6), Matrix4x4.identity, Color.white, 1f);
                }

            var top = bend(1f);
            return new TreeShape
            {
                Trunk = PlantMeshFactory.Save(trunk.ToMesh("Valle_" + name + "_Tronco")),
                Crown = MeshFromLobes("Valle_" + name + "_Copa", crown, random, 0.05f, 7, 12, saveAsset: true),
                CrownAt = new Vector3(top.x, height - sink, top.z),
            };
        }

        /// <summary>A cloud-like cluster: a big lobe in the middle, the rest orbiting it a little higher and smaller.</summary>
        private static List<Lobe> Cluster(Random random, int count, float spread, float rise, float radius, float flat, Vector3 lean, float squashY)
        {
            float R() => (float)random.NextDouble();
            var lobes = new List<Lobe>();
            for (var i = 0; i < count; i++)
            {
                var t = count == 1 ? 0f : i / (count - 1f);
                var a = i * 2.4f + R() * 0.6f;
                var orbit = i == 0 ? 0f : spread * (0.65f + 0.35f * R());
                var y = i == 0 ? radius * 0.75f : radius * 0.55f + rise * t * (0.7f + 0.3f * R());
                var r = radius * (i == 0 ? 1f : 0.85f - 0.3f * t + 0.2f * R());
                lobes.Add(new Lobe
                {
                    Centre = new Vector3(Mathf.Cos(a) * orbit, y, Mathf.Sin(a) * orbit) + lean * y,
                    Radii = new Vector3(r * 1.1f, r * squashY, r * 1.1f),
                    Flat = flat,
                });
            }

            return lobes;
        }

        /// <summary>A flame of stacked lobes that narrow towards the top (the cypress).</summary>
        private static List<Lobe> Flame(Random random, int count, float radius, float step)
        {
            var lobes = new List<Lobe>();
            for (var i = 0; i < count; i++)
            {
                var t = i / (count - 1f);
                var r = radius * Mathf.Lerp(1f, 0.38f, Mathf.Pow(t, 0.9f));
                lobes.Add(new Lobe
                {
                    Centre = new Vector3(((float)random.NextDouble() - 0.5f) * 0.18f, 0.55f + i * step * (1f - 0.18f * t), ((float)random.NextDouble() - 0.5f) * 0.18f),
                    Radii = new Vector3(r, r * 1.45f, r),
                    Flat = 0.85f,
                });
            }

            return lobes;
        }

        // ---------- Lobe mesh ----------

        /// <summary>Round lobes merged in a mesh: gentle bumps, radial normals blended with the crown's own (so the light bands
        /// wrap the whole cloud), uv.y from a dark belly to a bright top (the plant shader's gradient) and a wind phase per lobe.</summary>
        private static Mesh MeshFromLobes(string name, List<Lobe> lobes, Random random, float bump, int rings, int around, bool saveAsset)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            var centre = Vector3.zero;
            foreach (var lobe in lobes)
                centre += lobe.Centre / lobes.Count;
            foreach (var lobe in lobes)
            {
                var first = vertices.Count;
                var seed = (float)random.NextDouble() * 50f;
                var phase = (float)random.NextDouble();
                var tint = Color.Lerp(new Color(0.9f, 0.9f, 0.95f), new Color(1.05f, 1.05f, 1f), (float)random.NextDouble());
                for (var i = 0; i <= rings; i++)
                for (var j = 0; j <= around; j++)
                {
                    var v = Mathf.PI * i / rings;
                    var u = Mathf.PI * 2f * j / around;
                    var d = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                    var squash = d.y < 0f ? lobe.Flat : 1f;
                    d.y *= squash;
                    var wobble = 1f + bump * (Mathf.PerlinNoise(seed + d.x * 1.6f + d.z * 0.9f, seed + d.y * 1.4f + d.z * 1.3f) - 0.5f) * 2f;
                    var p = lobe.Centre + Vector3.Scale(d, lobe.Radii) * wobble;
                    var own = new Vector3(d.x / lobe.Radii.x, d.y / (lobe.Radii.y * squash * squash), d.z / lobe.Radii.z).normalized;
                    vertices.Add(p);
                    normals.Add(Vector3.Lerp(own, (p - centre).normalized, 0.3f).normalized);
                    uvs.Add(new Vector2(0.2f, Mathf.Clamp01(0.04f + (d.y + 1f) * 0.5f * 0.96f)));
                    colors.Add(new Color(tint.r, tint.g, tint.b, phase));
                }

                for (var i = 0; i < rings; i++)
                for (var j = 0; j < around; j++)
                {
                    var a = first + i * (around + 1) + j;
                    var b = a + around + 1;
                    // The poles collapse one triangle of each quad.
                    if (i != 0)
                    {
                        triangles.Add(a);
                        triangles.Add(a + 1);
                        triangles.Add(b);
                    }

                    if (i != rings - 1)
                    {
                        triangles.Add(a + 1);
                        triangles.Add(b + 1);
                        triangles.Add(b);
                    }
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            if (saveAsset)
                return PlantMeshFactory.Save(mesh);
            _meshes.Add(mesh);
            return mesh;
        }

        // ---------- Clouds ----------

        private static Material CloudBaseMaterial()
        {
            if (_cloudBase != null)
                return _cloudBase;
            var path = Folder + "/IntroNubeBase.mat";
            _cloudBase = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (_cloudBase == null)
            {
                _cloudBase = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(_cloudBase, path);
            }

            _cloudBase.SetColor("_BaseColor", S.Hex("#C3CEDD"));
            EditorUtility.SetDirty(_cloudBase);
            return _cloudBase;
        }

        /// <summary>A poster cloud: white lobes on a grey-blue base (C11: no lilac), one of four shared silhouettes, flipped and scaled per instance.</summary>
        private static void BuildCloud(Transform parent, Vector3 centre, float size, Material white, Random random)
        {
            var cloud = Pivot(parent, "Nube", centre);
            var variant = random.Next(_cloudBodies.Length);
            var flip = random.NextDouble() < 0.5 ? -1f : 1f;
            var scale = new Vector3(size * flip, size * (0.9f + (float)random.NextDouble() * 0.3f), size);
            foreach (var (mesh, material, label) in new[] { (_cloudBases[variant], CloudBaseMaterial(), "Base"), (_cloudBodies[variant], white, "Cuerpo") })
            {
                var part = new GameObject(label);
                part.transform.SetParent(cloud, false);
                part.transform.localScale = scale;
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
