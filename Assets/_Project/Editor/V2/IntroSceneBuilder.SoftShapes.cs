// Soft stand-ins for Unity's hard primitives: every Cube and Cylinder the intro builds through Prim() gets rounded edges and
// smooth normals, so nothing on screen reads as a raw blockout primitive (direccion-de-arte.md §4.3). Same unit size and
// pivot as the built-in meshes, so every measured placement still holds.
using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    public static partial class IntroSceneBuilder
    {
        private static Mesh _softCube, _softCylinder;

        /// <summary>Unit cube (-0.5..0.5) with rounded edges: each vertex of a subdivided cube is pushed onto a rounded box of
        /// corner radius <paramref name="radius"/>, and its normal points away from the inner box.</summary>
        private static Mesh SoftCube(float radius = 0.14f, int steps = 6)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var inner = 0.5f - radius;
            var axes = new[] { Vector3.right, Vector3.up, Vector3.forward };
            foreach (var axis in axes)
            foreach (var sign in new[] { 1f, -1f })
            {
                var normal = axis * sign;
                var u = new Vector3(normal.y, normal.z, normal.x);
                var v = Vector3.Cross(normal, u);
                var start = vertices.Count;
                for (var j = 0; j <= steps; j++)
                for (var i = 0; i <= steps; i++)
                {
                    var p = normal * 0.5f + u * (i / (float)steps - 0.5f) + v * (j / (float)steps - 0.5f);
                    var core = new Vector3(Mathf.Clamp(p.x, -inner, inner), Mathf.Clamp(p.y, -inner, inner), Mathf.Clamp(p.z, -inner, inner));
                    var direction = (p - core).normalized;
                    vertices.Add(core + direction * radius);
                    normals.Add(direction);
                    uvs.Add(new Vector2(i / (float)steps, j / (float)steps));
                }

                for (var j = 0; j < steps; j++)
                for (var i = 0; i < steps; i++)
                {
                    var a = start + j * (steps + 1) + i;
                    var b = a + 1;
                    var c = a + steps + 1;
                    var d = c + 1;
                    triangles.AddRange(new[] { a, b, c, b, d, c });
                }
            }

            return Finish("Intro_CuboSuave", vertices, normals, uvs, triangles);
        }

        /// <summary>Unit cylinder like Unity's (radius 0.5, y -1..1) with rounded rims and smooth sides.</summary>
        private static Mesh SoftCylinder(float rim = 0.12f, int sides = 24, int arc = 4)
        {
            // Profile from the bottom centre round the lower rim, up the side, round the upper rim to the top centre.
            var profile = new List<(Vector2 p, Vector2 n)> { (new Vector2(0f, -1f), Vector2.down) };
            for (var k = 0; k <= arc; k++)
            {
                var a = Mathf.Lerp(-90f, 0f, k / (float)arc) * Mathf.Deg2Rad;
                var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                profile.Add((new Vector2(0.5f - rim, -1f + rim) + n * rim, n));
            }

            for (var k = 0; k <= arc; k++)
            {
                var a = Mathf.Lerp(0f, 90f, k / (float)arc) * Mathf.Deg2Rad;
                var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                profile.Add((new Vector2(0.5f - rim, 1f - rim) + n * rim, n));
            }

            profile.Add((new Vector2(0f, 1f), Vector2.up));
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (var s = 0; s <= sides; s++)
            {
                var angle = s * Mathf.PI * 2f / sides;
                var c = Mathf.Cos(angle);
                var sn = Mathf.Sin(angle);
                for (var k = 0; k < profile.Count; k++)
                {
                    var (p, n) = profile[k];
                    vertices.Add(new Vector3(p.x * c, p.y, p.x * sn));
                    normals.Add(new Vector3(n.x * c, n.y, n.x * sn).normalized);
                    uvs.Add(new Vector2(s / (float)sides, k / (float)(profile.Count - 1)));
                }
            }

            var ring = profile.Count;
            for (var s = 0; s < sides; s++)
            for (var k = 0; k < ring - 1; k++)
            {
                var a = s * ring + k;
                var b = a + ring;
                triangles.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }

            return Finish("Intro_CilindroSuave", vertices, normals, uvs, triangles);
        }

        private static Mesh Finish(string name, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return PlantMeshFactory.Save(mesh);
        }

        /// <summary>The soft mesh that replaces a hard primitive, or null to keep the built-in one (spheres, capsules, quads).</summary>
        private static Mesh SoftMeshFor(PrimitiveType type)
        {
            switch (type)
            {
                case PrimitiveType.Cube:
                    return _softCube != null ? _softCube : _softCube = SoftCube();
                case PrimitiveType.Cylinder:
                    return _softCylinder != null ? _softCylinder : _softCylinder = SoftCylinder();
                default:
                    return null;
            }
        }
    }
}
