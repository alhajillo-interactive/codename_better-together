// V2 editor tool: procedural meshes for the stylised vegetation. Every mesh follows the StylizedPlant UV contract:
// uv.y runs 0 (base) -> 1 (tip / rim), |uv.x| runs 0 (midrib) -> 1 (edge); vertex colour rgb is a tint, alpha the wind phase.
// Meshes are saved as assets so scenes reference them; rebuilding overwrites them in place.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BetterTogether.EditorTools.V2
{
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> Vertices = new();
        public readonly List<Vector2> Uvs = new();
        public readonly List<Color> Colors = new();
        public readonly List<int> Triangles = new();

        public int Add(Vector3 position, Vector2 uv, Color colour)
        {
            Vertices.Add(position);
            Uvs.Add(uv);
            Colors.Add(colour);
            return Vertices.Count - 1;
        }

        public void Tri(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        public void Quad(int a, int b, int c, int d)
        {
            Tri(a, b, c);
            Tri(a, c, d);
        }

        public void Append(MeshBuilder other, Matrix4x4 transform, Color tint, float phase)
        {
            var offset = Vertices.Count;
            for (var i = 0; i < other.Vertices.Count; i++)
            {
                var c = other.Colors[i] * tint;
                c.a = phase;
                Add(transform.MultiplyPoint3x4(other.Vertices[i]), other.Uvs[i], c);
            }

            foreach (var t in other.Triangles)
                Triangles.Add(t + offset);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (Vertices.Count > 65000)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(Vertices);
            mesh.SetUVs(0, Uvs);
            mesh.SetColors(Colors);
            mesh.SetTriangles(Triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    public static class PlantMeshFactory
    {
        public const string Folder = "Assets/_Project/Models/V2/Generated";

        /// <summary>
        /// One fern frond along +Z: rises at <paramref name="startPitch"/> degrees and arches down to <paramref name="endPitch"/>,
        /// with a raised midrib (V section) and a pointed tip.
        /// </summary>
        public static MeshBuilder Frond(float length, float width, float startPitch, float endPitch, float fold, int segments = 18)
        {
            var b = new MeshBuilder();
            var p = Vector3.zero;
            var step = length / segments;
            int previousL = -1, previousC = -1, previousR = -1;
            for (var i = 0; i <= segments; i++)
            {
                var t = i / (float)segments;
                var pitch = Mathf.Lerp(startPitch, endPitch, Mathf.Pow(t, 1.3f)) * Mathf.Deg2Rad;
                var forward = new Vector3(0f, Mathf.Sin(pitch), Mathf.Cos(pitch));
                if (i > 0)
                    p += forward * step;
                var up = Vector3.Cross(forward, Vector3.right).normalized;
                var w = width * (t < 0.15f ? Mathf.Lerp(0.3f, 1f, t / 0.15f) : 1f - Mathf.Pow((t - 0.15f) / 0.85f, 1.6f));
                var l = b.Add(p - Vector3.right * w - up * fold * w, new Vector2(-1f, t), Color.white);
                var c = b.Add(p, new Vector2(0f, t), Color.white);
                var r = b.Add(p + Vector3.right * w - up * fold * w, new Vector2(1f, t), Color.white);
                if (i > 0)
                {
                    b.Quad(previousL, previousC, c, l);
                    b.Quad(previousC, previousR, r, c);
                }

                previousL = l;
                previousC = c;
                previousR = r;
            }

            return b;
        }

        /// <summary>Radial rosette of fronds: an inner, steeper ring and a wide outer ring, golden-angle spaced.</summary>
        public static Mesh Rosette(string name, int seed, int count, float length, float width, float fold)
        {
            var random = new System.Random(seed);
            var b = new MeshBuilder();
            for (var i = 0; i < count; i++)
            {
                var inner = i < count / 3;
                var scale = inner ? 0.55f + R(random) * 0.15f : 0.85f + R(random) * 0.25f;
                var start = inner ? 62f : 38f + R(random) * 10f;
                var end = inner ? 5f : -38f - R(random) * 15f;
                var frond = Frond(length * scale, width * (inner ? 0.85f : 1f), start, end, fold);
                var yaw = i * 137.5f + R(random) * 12f;
                var roll = (R(random) - 0.5f) * 30f;
                var matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, yaw, roll), Vector3.one);
                var tint = Color.Lerp(new Color(0.9f, 0.9f, 0.92f), Color.white, R(random));
                b.Append(frond, matrix, tint, R(random));
            }

            return Save(b.ToMesh(name));
        }

        /// <summary>Grass blades scattered over a rectangle, split in several meshes. <paramref name="keep"/> filters the base position.</summary>
        public static List<Mesh> GrassField(string name, int seed, Rect area, int count, Vector2 height, System.Func<Vector2, bool> keep)
        {
            var random = new System.Random(seed);
            var meshes = new List<Mesh>();
            var b = new MeshBuilder();
            const int segments = 4;
            for (var n = 0; n < count; n++)
            {
                var basePos = new Vector2(area.xMin + R(random) * area.width, area.yMin + R(random) * area.height);
                if (!keep(basePos))
                    continue;

                var h = Mathf.Lerp(height.x, height.y, R(random) * R(random) + R(random) * 0.4f);
                var w = 0.035f + R(random) * 0.03f;
                var yaw = R(random) * Mathf.PI * 2f;
                var facing = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                var side = new Vector3(-facing.z, 0f, facing.x);
                var lean = (0.15f + R(random) * 0.45f) * h;
                var tint = Color.Lerp(new Color(0.85f, 0.88f, 0.9f), new Color(1.05f, 1.05f, 1f), R(random));
                tint.a = R(random);
                var origin = new Vector3(basePos.x, 0f, basePos.y);
                int previousL = -1, previousR = -1;
                for (var i = 0; i <= segments; i++)
                {
                    var t = i / (float)segments;
                    var centre = origin + Vector3.up * (h * t) + facing * (lean * t * t);
                    if (i == segments)
                    {
                        var tip = b.Add(centre, new Vector2(0f, 1f), tint);
                        b.Tri(previousL, previousR, tip);
                        break;
                    }

                    var half = w * (1f - t * 0.8f);
                    var l = b.Add(centre - side * half, new Vector2(-1f, t), tint);
                    var r = b.Add(centre + side * half, new Vector2(1f, t), tint);
                    if (i > 0)
                        b.Quad(previousL, previousR, r, l);
                    previousL = l;
                    previousR = r;
                }

                if (b.Vertices.Count > 60000)
                {
                    meshes.Add(Save(b.ToMesh($"{name}_{meshes.Count}")));
                    b = new MeshBuilder();
                }
            }

            if (b.Vertices.Count > 0)
                meshes.Add(Save(b.ToMesh($"{name}_{meshes.Count}")));
            return meshes;
        }

        /// <summary>Surface of revolution of a (radius, height) profile. uv.y follows the profile, uv.x = 0.</summary>
        public static Mesh Lathe(string name, Vector2[] profile, int sides = 20)
        {
            var b = new MeshBuilder();
            for (var i = 0; i < profile.Length; i++)
            {
                var t = i / (float)(profile.Length - 1);
                for (var s = 0; s <= sides; s++)
                {
                    var a = s / (float)sides * Mathf.PI * 2f;
                    b.Add(new Vector3(Mathf.Cos(a) * profile[i].x, profile[i].y, Mathf.Sin(a) * profile[i].x), new Vector2(0f, t), Color.white);
                }
            }

            var ring = sides + 1;
            for (var i = 0; i < profile.Length - 1; i++)
            for (var s = 0; s < sides; s++)
                b.Quad(i * ring + s, (i + 1) * ring + s, (i + 1) * ring + s + 1, i * ring + s + 1);
            return Save(b.ToMesh(name));
        }

        /// <summary>Tube along a spine with a radius per spine point. uv.y follows the spine.</summary>
        public static Mesh Tube(string name, IReadOnlyList<Vector3> spine, IReadOnlyList<float> radii, int sides = 10)
        {
            var b = new MeshBuilder();
            var reference = Vector3.forward;
            for (var i = 0; i < spine.Count; i++)
            {
                var tangent = (spine[Mathf.Min(i + 1, spine.Count - 1)] - spine[Mathf.Max(i - 1, 0)]).normalized;
                var normal = Vector3.Cross(tangent, reference).normalized;
                if (normal.sqrMagnitude < 0.01f)
                    normal = Vector3.Cross(tangent, Vector3.right).normalized;
                reference = Vector3.Cross(normal, tangent).normalized;
                var binormal = Vector3.Cross(tangent, normal);
                var t = i / (float)(spine.Count - 1);
                for (var s = 0; s <= sides; s++)
                {
                    var a = s / (float)sides * Mathf.PI * 2f;
                    b.Add(spine[i] + (normal * Mathf.Cos(a) + binormal * Mathf.Sin(a)) * radii[i], new Vector2(0f, t), Color.white);
                }
            }

            var ring = sides + 1;
            for (var i = 0; i < spine.Count - 1; i++)
            for (var s = 0; s < sides; s++)
                b.Quad(i * ring + s, i * ring + s + 1, (i + 1) * ring + s + 1, (i + 1) * ring + s);
            return Save(b.ToMesh(name));
        }

        /// <summary>
        /// One jaw of a flytrap: a cupped half-disc hinged on the X axis, opening toward +Z. The convex outside is the front face
        /// (outside colour), the concave inside the back face (inner colour). uv.y and |uv.x| both reach 1 on the rim.
        /// </summary>
        public static Mesh Lobe(string name, float width, float depth, float cup, int rings = 8, int sectors = 18)
        {
            var b = new MeshBuilder();
            for (var r = 0; r <= rings; r++)
            {
                var rho = r / (float)rings;
                for (var s = 0; s <= sectors; s++)
                {
                    var theta = s / (float)sectors * Mathf.PI;
                    var position = new Vector3(width * 0.5f * rho * Mathf.Cos(theta), cup * rho * rho, depth * rho * Mathf.Sin(theta));
                    b.Add(position, new Vector2(rho, rho), Color.white);
                }
            }

            var row = sectors + 1;
            for (var r = 0; r < rings; r++)
            for (var s = 0; s < sectors; s++)
                b.Quad(r * row + s, r * row + s + 1, (r + 1) * row + s + 1, (r + 1) * row + s);

            var mesh = b.ToMesh(name);
            // Make sure the outside (−Y, convex) is the front face whatever winding the loops above produced.
            if (mesh.normals[row * (rings / 2) + sectors / 2].y > 0f)
            {
                var triangles = mesh.triangles;
                for (var i = 0; i < triangles.Length; i += 3)
                    (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
                mesh.triangles = triangles;
                mesh.RecalculateNormals();
            }

            return Save(mesh);
        }

        /// <summary>Teeth along the rim of a <see cref="Lobe"/> with the same size: thin spikes pointing out and up.</summary>
        public static Mesh Teeth(string name, float width, float depth, float cup, int count, float length)
        {
            var b = new MeshBuilder();
            for (var k = 0; k < count; k++)
            {
                var theta = (k + 0.5f) / count * Mathf.PI;
                var rim = new Vector3(width * 0.5f * Mathf.Cos(theta), cup, depth * Mathf.Sin(theta));
                var outward = new Vector3(rim.x, 0f, rim.z).normalized;
                var side = Vector3.Cross(Vector3.up, outward);
                var tip = rim + (outward * 0.75f + Vector3.up * 0.65f).normalized * length * (0.8f + 0.4f * Mathf.Sin(theta));
                const float baseWidth = 0.035f;
                var a = b.Add(rim - side * baseWidth, new Vector2(-1f, 0f), Color.white);
                var c = b.Add(rim + side * baseWidth, new Vector2(1f, 0f), Color.white);
                var t = b.Add(tip, new Vector2(0f, 1f), Color.white);
                b.Tri(a, c, t);
            }

            return Save(b.ToMesh(name));
        }

        /// <summary>Spine of a fiddlehead: a leaning stem that curls into a shrinking spiral at the top.</summary>
        public static List<Vector3> FiddleheadSpine(float height, float curl, int points = 40)
        {
            var spine = new List<Vector3>();
            const int stem = 12;
            for (var i = 0; i <= stem; i++)
            {
                var t = i / (float)stem;
                spine.Add(new Vector3(0f, height * t, Mathf.Sin(t * Mathf.PI * 0.5f) * -0.1f * height));
            }

            var top = spine[^1];
            var centre = top + Vector3.forward * curl;
            for (var i = 1; i <= points - stem; i++)
            {
                var phi = Mathf.PI + i * 0.32f;
                var radius = curl * Mathf.Exp(-0.12f * i * 0.32f * 3f);
                spine.Add(centre + new Vector3(0f, -Mathf.Sin(phi) * radius, Mathf.Cos(phi) * radius));
            }

            return spine;
        }

        public static Mesh Save(Mesh mesh)
        {
            var path = $"{Folder}/{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        private static float R(System.Random random) => (float)random.NextDouble();
    }
}
