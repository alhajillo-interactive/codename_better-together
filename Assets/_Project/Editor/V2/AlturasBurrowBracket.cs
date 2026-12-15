// V2 editor tool, part of the mushroom house (AlturasBurrow): the first step of the way out, the bracket fungus on the pillar's stalk.
// One mesh is both its look and its collider (convex MeshCollider), so nothing floats over or sinks into it: a slab with a flat top at
// BracketTop and a rounded-rectangle outline (superellipse), hinged at the stalk and sticking out along BracketAngle.
using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    internal static partial class BurrowLayout
    {
        private const float BracketThickness = 0.12f;   // same as the old box collider
        private const float BracketSquareness = 5f;     // superellipse exponent: 2 = ellipse, higher = squarer corners
        private const int BracketSectors = 28;
        private const int BracketRings = 6;

        /// <summary>
        /// The bracket in its local space: hinge line (x across, at z = 0) against the stalk, sticking out along +z by BracketDepth, top at
        /// y = 0 and BracketThickness thick. Placed at <c>At(BracketInner, BracketAngle, BracketTop)</c> facing <c>Outward(BracketAngle)</c>.
        /// UV.x/UV.y run from the hinge (0) to the rim (1), like the lobes, for StylizedPlant's root-to-tip gradient.
        /// </summary>
        internal static Mesh BracketMesh()
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var halfWidth = BracketWidth * 0.5f;

            Vector3 Outline(float rho, float theta)
            {
                var c = Mathf.Cos(theta);
                var s = Mathf.Sin(theta);
                var e = 2f / BracketSquareness;
                return new Vector3(halfWidth * rho * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e), 0f, BracketDepth * rho * Mathf.Pow(Mathf.Abs(s), e));
            }

            // Top (+Y) and bottom (-Y) faces: a polar grid over the half outline.
            foreach (var y in new[] { 0f, -BracketThickness })
            {
                var start = vertices.Count;
                for (var r = 0; r <= BracketRings; r++)
                {
                    var rho = r / (float)BracketRings;
                    for (var s = 0; s <= BracketSectors; s++)
                    {
                        var p = Outline(rho, s / (float)BracketSectors * Mathf.PI);
                        p.y = y;
                        vertices.Add(p);
                        uvs.Add(new Vector2(rho, rho));
                    }
                }

                var row = BracketSectors + 1;
                var up = y == 0f;
                for (var r = 0; r < BracketRings; r++)
                for (var s = 0; s < BracketSectors; s++)
                {
                    var a = start + r * row + s;
                    var b = a + 1;
                    var c = a + row + 1;
                    var d = a + row;
                    // theta grows from +x to -x through +z: (a, d, c) winds clockwise seen from above, i.e. faces +Y in Unity.
                    if (up)
                        triangles.AddRange(new[] { a, d, c, a, c, b });
                    else
                        triangles.AddRange(new[] { a, c, d, a, b, c });
                }
            }

            // Rim band: around the outline (rho = 1) and along the hinge line (theta = 0 and pi), from the top to the bottom.
            void Band(IReadOnlyList<Vector3> edge, float uv)
            {
                for (var i = 0; i < edge.Count - 1; i++)
                {
                    var start = vertices.Count;
                    var p0 = edge[i];
                    var p1 = edge[i + 1];
                    vertices.Add(p0);
                    vertices.Add(p1);
                    vertices.Add(p1 + Vector3.down * BracketThickness);
                    vertices.Add(p0 + Vector3.down * BracketThickness);
                    for (var k = 0; k < 4; k++)
                        uvs.Add(new Vector2(uv, uv));

                    triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                }
            }

            var rim = new List<Vector3>();
            for (var s = 0; s <= BracketSectors; s++)
                rim.Add(Outline(1f, s / (float)BracketSectors * Mathf.PI));
            Band(rim, 1f);
            Band(new[] { Outline(1f, Mathf.PI), Outline(0f, 0f), Outline(1f, 0f) }, 0f);

            var mesh = new Mesh { name = "Madriguera_RepisaSeta" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            var colours = new Color[vertices.Count];
            for (var i = 0; i < colours.Length; i++)
                colours[i] = Color.white;
            mesh.colors = colours;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            // The bands were wound one way for the whole outline: point every face away from the slab's middle, whatever the order.
            var centre = new Vector3(0f, -BracketThickness * 0.5f, BracketDepth * 0.4f);
            var tris = mesh.triangles;
            for (var i = 0; i < tris.Length; i += 3)
            {
                var v0 = vertices[tris[i]];
                var v1 = vertices[tris[i + 1]];
                var v2 = vertices[tris[i + 2]];
                var faceNormal = Vector3.Cross(v1 - v0, v2 - v0);
                var mid = (v0 + v1 + v2) / 3f;
                if (Vector3.Dot(faceNormal, mid - centre) < 0f)
                    (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
            }

            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return PlantMeshFactory.Save(mesh);
        }

        /// <summary>The bracket's pose: hinge at the stalk, top at BracketTop.</summary>
        internal static Vector3 BracketHinge => At(BracketInner, BracketAngle, BracketTop);

        internal static Quaternion BracketRotation => Quaternion.Euler(0f, Outward(BracketAngle), 0f);
    }
}
