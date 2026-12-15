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
        /// with a raised midrib (V section), a pointed tip and an optional twist along its length (degrees at the tip).
        /// </summary>
        public static MeshBuilder Frond(float length, float width, float startPitch, float endPitch, float fold, float twist = 0f, int segments = 24)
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
                var roll = Quaternion.AngleAxis(twist * t, forward);
                var side = roll * Vector3.right;
                var up = roll * Vector3.Cross(forward, Vector3.right).normalized;
                // Broad through the middle, a narrow stalk at the base and a long pointed tip, like a fern pinna.
                var w = width * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f))), 0.75f) * Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(t * 6f));
                var l = b.Add(p - side * w - up * fold * w, new Vector2(-1f, t), Color.white);
                var c = b.Add(p, new Vector2(0f, t), Color.white);
                var r = b.Add(p + side * w - up * fold * w, new Vector2(1f, t), Color.white);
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
        public static Mesh Rosette(string name, int seed, int count, float length, float width, float fold, float startPitch = 38f, float endPitch = -38f, int segments = 24)
        {
            var random = new System.Random(seed);
            var b = new MeshBuilder();
            for (var i = 0; i < count; i++)
            {
                var inner = i < count / 3;
                var scale = inner ? 0.55f + R(random) * 0.15f : 0.85f + R(random) * 0.25f;
                var start = inner ? startPitch + 24f : startPitch + R(random) * 10f;
                var end = inner ? endPitch * 0.15f : endPitch - R(random) * 15f;
                var frond = Frond(length * scale, width * (inner ? 0.85f : 1f), start, end, fold, (R(random) - 0.5f) * 70f, segments);
                var yaw = i * 137.5f + R(random) * 12f;
                var roll = (R(random) - 0.5f) * 30f;
                var matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, yaw, roll), Vector3.one);
                var tint = Color.Lerp(new Color(0.9f, 0.9f, 0.92f), Color.white, R(random));
                b.Append(frond, matrix, tint, R(random));
            }

            return Save(b.ToMesh(name));
        }

        /// <summary>
        /// A stylised leafy crown of unit radius: broad leaves laid over a sphere, each pointing out and drooping a little, around a
        /// small dark core. Every leaf follows the plant UV contract (dark at the base, bright at the tip, warm edges), so the crown
        /// reads as foliage in the forest's language instead of a smooth ball. Normals are spherical (the soft cloud shading of
        /// stylised trees); the leaves still break the silhouette.
        /// </summary>
        public static Mesh LeafCluster(string name, int seed, int leaves, float leafLength, float leafWidth, int segments = 5)
        {
            var random = new System.Random(seed);
            var b = new MeshBuilder();
            // Core: a coarse sphere at the very root of the gradient (uv.y 0), the shadow between the leaves.
            const int ring = 8, around = 10;
            var core = new int[(ring + 1) * (around + 1)];
            for (var i = 0; i <= ring; i++)
            for (var j = 0; j <= around; j++)
            {
                var v = Mathf.PI * i / ring;
                var u = Mathf.PI * 2f * j / around;
                var p = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u)) * 0.62f;
                core[i * (around + 1) + j] = b.Add(p, new Vector2(0f, 0.02f), new Color(0.8f, 0.8f, 0.85f, 0f));
            }

            for (var i = 0; i < ring; i++)
            for (var j = 0; j < around; j++)
            {
                var a = i * (around + 1) + j;
                b.Quad(core[a], core[a + 1], core[a + around + 2], core[a + around + 1]);
            }

            for (var n = 0; n < leaves; n++)
            {
                // Fibonacci sphere, a little jittered, fewer leaves underneath (light comes from above).
                var k = (n + 0.5f) / leaves;
                var y = 1f - 1.75f * k;
                var r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                var phi = n * 2.39996f + R(random) * 0.4f;
                var normal = new Vector3(Mathf.Cos(phi) * r, y, Mathf.Sin(phi) * r).normalized;
                var down = Vector3.ProjectOnPlane(Vector3.down, normal);
                if (down.sqrMagnitude < 1e-4f)
                    down = Vector3.ProjectOnPlane(Vector3.forward, normal);
                down.Normalize();
                // Out from the core and bent down along the surface: shingled like scales.
                var direction = Vector3.Slerp(normal, down, 0.45f + R(random) * 0.25f);
                var spin = Quaternion.AngleAxis((R(random) - 0.5f) * 70f, normal);
                direction = spin * direction;
                var scale = 0.8f + R(random) * 0.45f;
                var leaf = Frond(leafLength * scale, leafWidth * scale, 8f, -22f, 0.18f, (R(random) - 0.5f) * 40f, segments);
                var origin = normal * (0.5f + R(random) * 0.12f);
                var matrix = Matrix4x4.TRS(origin, Quaternion.LookRotation(direction, normal), Vector3.one);
                var tint = Color.Lerp(new Color(0.86f, 0.88f, 0.9f), new Color(1.06f, 1.06f, 1f), R(random));
                b.Append(leaf, matrix, tint, R(random));
            }

            var mesh = b.ToMesh(name);
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            for (var i = 0; i < vertices.Length; i++)
                normals[i] = Vector3.Lerp(normals[i], vertices[i].normalized, 0.75f).normalized;
            mesh.normals = normals;
            return Save(mesh);
        }

        /// <summary>Grass blades scattered over a rectangle, split in several meshes. <paramref name="keep"/> filters the base position.</summary>
        public static List<Mesh> GrassField(string name, int seed, Rect area, int count, Vector2 height, System.Func<Vector2, bool> keep)
        {
            var random = new System.Random(seed);
            var meshes = new List<Mesh>();
            var b = new MeshBuilder();
            const int segments = 4;
            // Blades grow in clumps (a centre, a clump height, a clump colour), not uniformly: reads as living grass, not carpet.
            var clumpCentre = Vector2.zero;
            var clumpHeight = 1f;
            var clumpTint = Color.white;
            for (var n = 0; n < count; n++)
            {
                if (n % 14 == 0)
                {
                    clumpCentre = new Vector2(area.xMin + R(random) * area.width, area.yMin + R(random) * area.height);
                    clumpHeight = 0.6f + R(random) * 0.7f;
                    var pick = R(random);
                    clumpTint = pick < 0.12f ? new Color(1.12f, 1.08f, 0.75f) : pick < 0.24f ? new Color(0.82f, 0.98f, 1.12f) : pick < 0.3f ? new Color(1.1f, 0.9f, 1.05f) : Color.white;
                }

                var angle = R(random) * Mathf.PI * 2f;
                var reach = Mathf.Sqrt(R(random)) * 0.45f;
                var basePos = clumpCentre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach;
                if (!keep(basePos))
                    continue;

                var h = Mathf.Lerp(height.x, height.y, R(random) * 0.6f + 0.2f) * clumpHeight * (1f - reach * 0.6f);
                // Stylised blades: ribbons wide at the base that curl outward from the clump centre, like a hand-drawn tuft.
                var w = 0.018f + R(random) * 0.016f;
                var outward = reach > 0.02f ? Mathf.Atan2(basePos.y - clumpCentre.y, basePos.x - clumpCentre.x) : angle;
                var yaw = outward + (R(random) - 0.5f) * 0.9f;
                var facing = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                // Blades lie flat to the view of their own curl: the side axis is across the curl, tipped a little so they twist.
                var side = Quaternion.AngleAxis((R(random) - 0.5f) * 50f, facing) * new Vector3(-facing.z, 0f, facing.x);
                var lean = (0.25f + R(random) * 0.5f) * h * (0.5f + reach * 1.6f);
                var tint = Color.Lerp(new Color(0.85f, 0.88f, 0.9f), new Color(1.05f, 1.05f, 1f), R(random)) * clumpTint;
                tint.a = R(random);
                var origin = new Vector3(basePos.x, 0f, basePos.y);
                int previousL = -1, previousR = -1;
                for (var i = 0; i <= segments; i++)
                {
                    var t = i / (float)segments;
                    // Height eases off toward the tip while the curl keeps growing: an arc, not a straight spike.
                    var centre = origin + Vector3.up * (h * Mathf.Sin(t * Mathf.PI * 0.5f)) + facing * (lean * t * t);
                    if (i == segments)
                    {
                        var tip = b.Add(centre, new Vector2(0f, 1f), tint);
                        b.Tri(previousL, previousR, tip);
                        break;
                    }

                    // Leaf outline: full at the base, a gentle belly, then a rounded taper into the tip.
                    var half = w * (t < 0.3f ? 1f + t : Mathf.Cos((t - 0.3f) / 0.7f * Mathf.PI * 0.5f) * 1.3f);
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

        /// <summary>
        /// Pitcher body: a surface of revolution whose axis curves forward (+Z) with height and whose mouth tilts to face forward.
        /// <paramref name="rim"/> receives the rim ring, closed, for the lip.
        /// </summary>
        public static Mesh Pitcher(string name, Vector2[] profile, float bend, float tilt, List<Vector3> rim, int sides = 26)
        {
            var b = new MeshBuilder();
            var top = profile[^1].y;
            rim.Clear();
            for (var i = 0; i < profile.Length; i++)
            {
                var t = i / (float)(profile.Length - 1);
                var h = profile[i].y / top;
                var centre = new Vector3(0f, profile[i].y, bend * h * h);
                var mouth = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, h));
                for (var s = 0; s <= sides; s++)
                {
                    var a = s / (float)sides * Mathf.PI * 2f;
                    var ring = new Vector3(Mathf.Cos(a) * profile[i].x, 0f, Mathf.Sin(a) * profile[i].x);
                    ring.y = ring.z * tilt * mouth;
                    var position = centre + ring;
                    b.Add(position, new Vector2(0f, t), Color.white);
                    if (i == profile.Length - 1)
                        rim.Add(position);
                }
            }

            var row = sides + 1;
            for (var i = 0; i < profile.Length - 1; i++)
            for (var s = 0; s < sides; s++)
                b.Quad(i * row + s, (i + 1) * row + s, (i + 1) * row + s + 1, i * row + s + 1);
            return Save(b.ToMesh(name));
        }

        /// <summary>
        /// Surface of revolution of a (radius, height) profile. uv.y follows the profile, uv.x = 0. <paramref name="frill"/> makes
        /// the first rings wavy (<paramref name="lobes"/> waves around), fading along the profile: frilly cap edges, skirts.
        /// </summary>
        public static Mesh Lathe(string name, Vector2[] profile, int sides = 20, float frill = 0f, int lobes = 8)
        {
            var b = new MeshBuilder();
            for (var i = 0; i < profile.Length; i++)
            {
                var t = i / (float)(profile.Length - 1);
                var wave = frill * Mathf.Pow(1f - t, 2f);
                for (var s = 0; s <= sides; s++)
                {
                    var a = s / (float)sides * Mathf.PI * 2f;
                    var radius = profile[i].x * (1f + wave * Mathf.Sin(a * lobes));
                    var y = profile[i].y + wave * 0.35f * profile[i].x * Mathf.Cos(a * lobes);
                    b.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius), new Vector2(0f, t), Color.white);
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
            => Save(TubeBuilder(spine, radii, sides).ToMesh(name));

        /// <summary>Tube geometry without saving, to merge many tubes in one mesh.</summary>
        public static MeshBuilder TubeBuilder(IReadOnlyList<Vector3> spine, IReadOnlyList<float> radii, int sides = 10)
        {
            var b = new MeshBuilder();
            var reference = Vector3.forward;
            for (var i = 0; i < spine.Count; i++)
            {
                var tangent = (spine[Mathf.Min(i + 1, spine.Count - 1)] - spine[Mathf.Max(i - 1, 0)]).normalized;
                if (Mathf.Abs(Vector3.Dot(tangent, reference)) > 0.95f)
                    reference = Vector3.right;
                var normal = Vector3.Cross(tangent, reference).normalized;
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
            return b;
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

        /// <summary>
        /// Teeth for a <see cref="Lobe"/> of the same size: long curved cilia along the rim that bow toward the closing side, so
        /// two jaws interlock like fingers, plus a few short trigger hairs standing inside the cup.
        /// </summary>
        public static Mesh Teeth(string name, float width, float depth, float cup, int count, float length, int triggerHairs = 3)
        {
            var b = new MeshBuilder();
            for (var k = 0; k < count; k++)
            {
                var theta = (k + 0.5f) / count * Mathf.PI;
                var rim = new Vector3(width * 0.5f * Mathf.Cos(theta), cup, depth * Mathf.Sin(theta));
                var outward = new Vector3(rim.x, 0f, rim.z).normalized;
                var size = length * (0.75f + 0.45f * Mathf.Sin(theta));
                Spike(b, rim, outward, Vector3.up, size, 0.03f);
            }

            for (var k = 0; k < triggerHairs; k++)
            {
                var theta = (k + 1f) / (triggerHairs + 1f) * Mathf.PI;
                var basePoint = new Vector3(width * 0.22f * Mathf.Cos(theta), cup * 0.2f, depth * 0.45f * Mathf.Sin(theta));
                Spike(b, basePoint, Vector3.up, Vector3.forward, length * 0.45f, 0.015f);
            }

            return Save(b.ToMesh(name));
        }

        // A tapered spike in 3 segments that starts along `direction` and curls toward `curl`; uv.y base -> tip.
        private static void Spike(MeshBuilder b, Vector3 start, Vector3 direction, Vector3 curl, float length, float width)
        {
            var side = Vector3.Cross(direction, curl).normalized;
            if (side.sqrMagnitude < 0.01f)
                side = Vector3.right;
            int previousL = -1, previousR = -1;
            var p = start;
            const int segments = 3;
            for (var i = 0; i <= segments; i++)
            {
                var t = i / (float)segments;
                var heading = Vector3.Slerp(direction, curl, t * 0.75f);
                if (i > 0)
                    p += heading * (length / segments);
                if (i == segments)
                {
                    var tip = b.Add(p, new Vector2(0f, 1f), Color.white);
                    b.Tri(previousL, previousR, tip);
                    break;
                }

                var half = width * (1f - t);
                var l = b.Add(p - side * half, new Vector2(-1f, t), Color.white);
                var r = b.Add(p + side * half, new Vector2(1f, t), Color.white);
                if (i > 0)
                    b.Quad(previousL, previousR, r, l);
                previousL = l;
                previousR = r;
            }
        }

        // ---------- Flytrap pod jaws ----------
        // A jaw is half of a bean pod: an elliptical bowl whose back point is the hinge (origin) and whose tip points to +Z.
        // Two of them, one mirrored, close into a pod and open into a pointed mouth with no corners sticking out.

        /// <summary>Jaw bowl: <paramref name="width"/> across X, <paramref name="length"/> along +Z, sunk <paramref name="cup"/> at the centre.
        /// Convex outside (−Y) is the front face; uv.y and |uv.x| reach 1 on the rim.</summary>
        public static Mesh PodJaw(string name, float width, float length, float cup, int rings = 10, int sectors = 36)
        {
            var b = new MeshBuilder();
            for (var r = 0; r <= rings; r++)
            {
                var rho = r / (float)rings;
                for (var s = 0; s <= sectors; s++)
                {
                    var phi = s / (float)sectors * Mathf.PI * 2f;
                    b.Add(PodPoint(width, length, cup, rho, phi), new Vector2(rho, rho), Color.white);
                }
            }

            var row = sectors + 1;
            for (var r = 0; r < rings; r++)
            for (var s = 0; s < sectors; s++)
                b.Quad(r * row + s, r * row + s + 1, (r + 1) * row + s + 1, (r + 1) * row + s);

            var mesh = b.ToMesh(name);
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

        /// <summary>Point on the jaw bowl: rho 0 centre .. 1 rim, phi 0 at the hinge (back), PI at the tip.</summary>
        public static Vector3 PodPoint(float width, float length, float cup, float rho, float phi)
            => new(width * 0.5f * rho * Mathf.Sin(phi), -cup * (1f - rho * rho), length * 0.5f * (1f - rho * Mathf.Cos(phi)));

        /// <summary>Rim of the jaw from just past the hinge round the tip and back, for a thick lip tube.</summary>
        public static List<Vector3> PodRim(float width, float length, float cup, int points = 40)
        {
            var rim = new List<Vector3>();
            for (var k = 0; k <= points; k++)
                rim.Add(PodPoint(width, length, cup, 1f, Mathf.Lerp(0.1f, 1.9f, k / (float)points) * Mathf.PI));
            return rim;
        }

        /// <summary>Curved cilia along the jaw rim (longest at the tip, none at the hinge) and trigger hairs inside the bowl.</summary>
        public static Mesh PodTeeth(string name, float width, float length, float cup, int count, float size, int triggerHairs = 3)
        {
            var b = new MeshBuilder();
            for (var k = 0; k < count; k++)
            {
                var phi = Mathf.Lerp(0.16f, 1.84f, (k + 0.5f) / count) * Mathf.PI;
                var rim = PodPoint(width, length, cup, 1f, phi);
                var outward = new Vector3(Mathf.Sin(phi) / (width * 0.5f), 0f, -Mathf.Cos(phi) / (length * 0.5f)).normalized;
                var toTip = 0.5f * (1f - Mathf.Cos(phi));
                Spike(b, rim, (outward + Vector3.up * 0.25f).normalized, Vector3.up, size * Mathf.Lerp(0.55f, 1.15f, toTip), 0.03f);
            }

            for (var k = 0; k < triggerHairs; k++)
            {
                var phi = Mathf.PI + (k - (triggerHairs - 1) * 0.5f) * 0.55f;
                var basePoint = PodPoint(width, length, cup, 0.45f, phi);
                Spike(b, basePoint, Vector3.up, Vector3.forward, size * 0.4f, 0.015f);
            }

            return Save(b.ToMesh(name));
        }

        /// <summary>Rim curve of a <see cref="Lobe"/> (half ellipse at full radius), for a thick lip tube.</summary>
        public static List<Vector3> LobeRim(float width, float depth, float cup, int points = 24)
        {
            var rim = new List<Vector3>();
            for (var k = 0; k <= points; k++)
            {
                var theta = k / (float)points * Mathf.PI;
                rim.Add(new Vector3(width * 0.5f * Mathf.Cos(theta), cup, depth * Mathf.Sin(theta)));
            }

            return rim;
        }

        /// <summary>
        /// Anemone sundew: a bundle of thin stalks fanning up and out from one base, each ending in a dew drop.
        /// Returns the stalks mesh; <paramref name="drops"/> receives a mesh with one sphere per stalk tip.
        /// </summary>
        public static Mesh Anemone(string name, int seed, int count, float height, out Mesh drops)
        {
            var random = new System.Random(seed);
            var stalks = new MeshBuilder();
            var dew = new MeshBuilder();
            // Low-poly drop (40 triangles instead of the built-in sphere's 768): a few centimetres across, it reads the same,
            // and 34 drops per anemone made each one ~26 000 triangles.
            LowSphere(8, 4, out var sphereVertices, out var sphereTriangles);
            for (var n = 0; n < count; n++)
            {
                var yaw = n * 137.5f * Mathf.Deg2Rad + R(random) * 0.3f;
                var spread = Mathf.Lerp(0.15f, 1f, R(random));
                var length = height * Mathf.Lerp(0.55f, 1.05f, R(random));
                var outward = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                var spine = new List<Vector3>();
                const int points = 9;
                for (var i = 0; i < points; i++)
                {
                    var t = i / (float)(points - 1);
                    // Rise, fan out, then nod the tip back in a little: a hand opening.
                    var out1 = Mathf.Sin(t * Mathf.PI * 0.6f) * spread * length * 0.55f;
                    spine.Add(outward * out1 + Vector3.up * (length * t) - outward * (t * t * t * 0.12f * length));
                }

                var radii = new float[points];
                for (var i = 0; i < points; i++)
                    radii[i] = Mathf.Lerp(0.035f, 0.012f, i / (float)(points - 1)) * Mathf.Max(height, 0.5f);
                var phase = R(random);
                stalks.Append(TubeBuilder(spine, radii, 6), Matrix4x4.identity, Color.white, phase);

                var drop = 0.05f + R(random) * 0.04f;
                var tip = spine[^1];
                var offset = dew.Vertices.Count;
                for (var v = 0; v < sphereVertices.Length; v++)
                    dew.Add(tip + sphereVertices[v] * drop * 2f, new Vector2(0f, 1f), new Color(1f, 1f, 1f, phase));
                foreach (var t in sphereTriangles)
                    dew.Triangles.Add(t + offset);
            }

            drops = Save(dew.ToMesh(name + "_Rocio"));
            return Save(stalks.ToMesh(name));
        }

        /// <summary>UV sphere of radius 0.5 (like the built-in one) with few faces: poles plus <paramref name="rings"/> - 1 rings.</summary>
        private static void LowSphere(int segments, int rings, out Vector3[] vertices, out int[] triangles)
        {
            var verts = new List<Vector3> { Vector3.up * 0.5f };
            for (var r = 1; r < rings; r++)
            {
                var polar = Mathf.PI * r / rings;
                for (var s = 0; s < segments; s++)
                {
                    var azimuth = 2f * Mathf.PI * s / segments;
                    verts.Add(new Vector3(Mathf.Sin(polar) * Mathf.Cos(azimuth), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(azimuth)) * 0.5f);
                }
            }

            verts.Add(Vector3.down * 0.5f);
            var bottom = verts.Count - 1;
            var tris = new List<int>();
            for (var s = 0; s < segments; s++)
            {
                var next = (s + 1) % segments;
                tris.AddRange(new[] { 0, 1 + next, 1 + s });
                for (var r = 0; r < rings - 2; r++)
                {
                    var a = 1 + r * segments + s;
                    var b = 1 + r * segments + next;
                    var c = a + segments;
                    var d = b + segments;
                    tris.AddRange(new[] { a, b, c, b, d, c });
                }

                var last = 1 + (rings - 2) * segments;
                tris.AddRange(new[] { bottom, last + s, last + next });
            }

            vertices = verts.ToArray();
            triangles = tris.ToArray();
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

            // Copy through the Mesh API (not CopySerialized) so the GPU buffers and the file are both refreshed.
            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            existing.SetUVs(0, mesh.uv);
            existing.SetColors(mesh.colors);
            existing.SetTriangles(mesh.triangles, 0);
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssetIfDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        private static float R(System.Random random) => (float)random.NextDouble();
    }
}
