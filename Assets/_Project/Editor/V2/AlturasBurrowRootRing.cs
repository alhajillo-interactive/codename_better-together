// V2 editor tool: what lies round the key trunk in the middle of the burrow (Bryan 2026-12-02: the braided rug "no va con el estilo";
// replace it with something better). In the roots-and-earth burrow the trunk's own roots spread over the floor into a carpet of moss,
// with flat river stones set in it like stepping stones: nature, wood and earth, no fabric. Visual only (no colliders: everything is
// a few centimetres high, under the character controllers' step).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    internal static partial class AlturasDressing
    {
        private static Material _floorMoss, _ringStone;

        /// <summary>The moss ring, the trunk's surface roots and the stepping stones (replaces the braided rug).</summary>
        private static void RootRing(Transform house)
        {
            var c = BurrowLayout.Centre;
            // 2026-12-02 sheet: a flat bright green stood out of the ochre mud; darker, olive and well mottled now so it melts into it.
            _floorMoss = WarmMat("MadrigueraMusgoSuelo", "#6A7A3C", "#3A3A26");
            _floorMoss.SetFloat("_MottleStrength", 0.5f);
            // The roots are the trunk's own: the same golden, toasted bark (the room's root material shades purple).
            _barkTrunk ??= EarthPlant("MadrigueraTroncoCorteza", "#6A4028", "#A2683E");
            // Stones in earth tones, not the bright cream of the pantry pebbles (they read as white spots from afar).
            _ringStone = WarmMat("MadrigueraCantoMusgo", "#A8916E", "#5E4A40");
            _ringStone.SetFloat("_MottleStrength", 0.3f);

            var ring = new GameObject("AnilloRaices").transform;
            ring.SetParent(house);
            ring.position = c;

            // Moss: an uneven, slightly domed disc under the trunk's foot, its edge in soft lobes.
            var moss = S.Spawn(ring, "Musgo", MossPatch("Madriguera_AnilloMusgo", BurrowLayout.TrunkFootRadius * 0.85f, 1.5f, 7), _floorMoss,
                Vector3.up * 0.03f, Quaternion.identity, 1f, local: true);
            moss.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Surface roots: out of the trunk's foot, winding over the moss and sinking into the mud past its edge.
            var random = new System.Random(4242);
            const int roots = 7;
            for (var i = 0; i < roots; i++)
            {
                var angle = i * 360f / roots + 18f + (float)random.NextDouble() * 16f;
                // Keep the key's cushion clear.
                if (Mathf.Abs(Mathf.DeltaAngle(angle, BurrowLayout.KeyAngle)) < 16f)
                    angle += 24f;
                var length = 1.25f + (float)random.NextDouble() * 0.55f;
                var (spine, radii) = SurfaceRoot(angle, length, random);
                var root = S.Spawn(ring, "RaizSuelo", PlantMeshFactory.Tube($"Madriguera_RaizSuelo{i}", spine, radii, 8), _barkTrunk,
                    Vector3.zero, Quaternion.identity, 1f, local: true);
                root.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                BakeLight(root);   // the bark material multiplies the baked vertex light, like the trunk's
            }

            // Stepping stones: flat river stones set in the moss between the roots, off the key's cushion.
            const int stones = 9;
            for (var i = 0; i < stones; i++)
            {
                var angle = i * 360f / stones + 4f + (float)random.NextDouble() * 10f;
                if (Mathf.Abs(Mathf.DeltaAngle(angle, BurrowLayout.KeyAngle)) < 18f)
                    continue;
                var radius = 1.12f + (float)random.NextDouble() * 0.18f;
                var rad = angle * Mathf.Deg2Rad;
                var at = new Vector3(Mathf.Cos(rad) * radius, 0.02f, Mathf.Sin(rad) * radius);
                var stone = S.Spawn(ring, "Piedra", _burrowPebble, _ringStone, at, Quaternion.Euler(0f, (float)random.NextDouble() * 180f, 0f), 1f, local: true);
                var size = 0.16f + (float)random.NextDouble() * 0.07f;
                stone.transform.localScale = new Vector3(size * 1.2f, 0.05f, size);
            }
        }

        // A root lying on the floor: from inside the trunk's foot outwards, wavering sideways, thick at the trunk and tapering,
        // rising a little over the moss and sinking into the floor at its tip. Local to the ring (the trunk's centre).
        private static (List<Vector3> spine, List<float> radii) SurfaceRoot(float angle, float length, System.Random random)
        {
            var rad = angle * Mathf.Deg2Rad;
            var outward = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
            var side = new Vector3(-outward.z, 0f, outward.x);
            var start = BurrowLayout.TrunkFootRadius - 0.12f;
            var wave = 0.06f + (float)random.NextDouble() * 0.08f;
            var phase = (float)random.NextDouble() * Mathf.PI * 2f;
            var bend = ((float)random.NextDouble() - 0.5f) * 0.35f;
            var spine = new List<Vector3>();
            var radii = new List<float>();
            const int steps = 9;
            for (var s = 0; s <= steps; s++)
            {
                var t = s / (float)steps;
                var along = start + t * length;
                var lateral = Mathf.Sin(t * Mathf.PI * 2.2f + phase) * wave * t + bend * t * t;
                var thick = Mathf.Lerp(0.085f, 0.012f, Mathf.Pow(t, 0.8f));
                // Half buried: the centre sits a bit under the top of the root, and the tip dives into the mud.
                var y = Mathf.Lerp(0.05f, -0.015f, t * t) + 0.01f * Mathf.Sin(t * 9f + phase);
                spine.Add(outward * along + side * lateral + Vector3.up * y);
                radii.Add(thick);
            }

            return (spine, radii);
        }

        // An uneven ring of moss facing up: inner radius under the trunk's foot, the outer edge in soft lobes, slightly domed.
        private static Mesh MossPatch(string name, float inner, float outer, int lobes)
        {
            const int sides = 96;
            const int rows = 6;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (var i = 0; i <= sides; i++)
            {
                var a = i / (float)sides * Mathf.PI * 2f;
                var edge = outer * (1f + 0.08f * Mathf.Sin(a * lobes + 0.7f) + 0.05f * Mathf.Sin(a * (lobes * 2 + 3) + 1.9f));
                for (var r = 0; r <= rows; r++)
                {
                    var t = r / (float)rows;
                    var radius = Mathf.Lerp(inner, edge, t);
                    // A soft dome: 1.5 cm at the trunk, flat at the edge.
                    var y = 0.015f * (1f - t * t);
                    var p = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
                    vertices.Add(p);
                    uvs.Add(new Vector2(p.x, p.z) * 0.5f);
                }
            }

            for (var i = 0; i < sides; i++)
            {
                for (var r = 0; r < rows; r++)
                {
                    var a = i * (rows + 1) + r;
                    var b = (i + 1) * (rows + 1) + r;
                    // Wound so the front face is the top.
                    triangles.Add(a);
                    triangles.Add(a + 1);
                    triangles.Add(b);
                    triangles.Add(b);
                    triangles.Add(a + 1);
                    triangles.Add(b + 1);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (mesh.normals.Length > 0 && mesh.normals[0].y < 0f)
            {
                // Wrong winding for this handedness: flip so the top faces up.
                triangles.Reverse();
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
            }

            return PlantMeshFactory.Save(mesh);
        }
    }
}
