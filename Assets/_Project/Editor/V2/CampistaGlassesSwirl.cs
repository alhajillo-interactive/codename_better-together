// V2 editor tool: the "bottle bottom" swirl of the old man's glasses, rebuilt on the final camper's lenses.
// Menu: GnoMore/V2/Campista/Poner el remolino en las gafas. On each lens: a huge dark pupil swimming behind the glass, two
// concentric shiny rings over it and two white glints. It is a static mesh parented to the head bone (the lenses are weighted
// to the head), so it follows every animation. Applied to Camper, CampistaBot and the intro puppet; the coat rack builder
// reuses Build for its hanging glasses. Idempotent.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    public static class CampistaGlassesSwirl
    {
        public const string ChildName = "RemolinoGafas";
        private const string MeshFolder = "Assets/_Project/Models/V2/CampistaFinal/";

        // Sizes as fractions of each lens radius (the old man's: rings at 0.72 and 0.45, a pupil half the glass).
        private const float OuterRing = 0.72f;
        private const float InnerRing = 0.45f;
        private const float RingWidth = 0.07f;
        private const float Pupil = 0.5f;

        private static readonly string[] Prefabs =
        {
            "Assets/_Project/Prefabs/Camper.prefab",
            "Assets/_Project/Prefabs/CampistaBot.prefab",
            CampistaFinalAnimationBuilder.IntroPuppetPath,
        };

        [MenuItem("GnoMore/V2/Campista/Poner el remolino en las gafas")]
        public static void ApplyAll()
        {
            foreach (var path in Prefabs)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                    continue;

                using var scope = new PrefabUtility.EditPrefabContentsScope(path);
                Debug.Log($"[RemolinoGafas] {path}: {Attach(scope.prefabContentsRoot)}");
            }
        }

        /// <summary>Puts the swirl under the head bone of the camper model inside <paramref name="root"/>.</summary>
        public static string Attach(GameObject root)
        {
            var lenses = FindLenses(root);
            Animator animator = null;
            foreach (var candidate in root.GetComponentsInChildren<Animator>(true))
            {
                if (candidate.isHuman)
                    animator = candidate;
            }

            var head = animator != null ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (lenses == null || head == null)
                return "no lenses or head bone";

            var old = head.Find(ChildName);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);

            var swirl = new GameObject(ChildName);
            swirl.transform.SetParent(head, false);
            Build(swirl, lenses, head.worldToLocalMatrix, "RemolinoGafas");
            return "ok";
        }

        public static SkinnedMeshRenderer FindLenses(GameObject root)
        {
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.name == "lentes")
                    return renderer;
            }

            return null;
        }

        /// <summary>
        /// Adds the swirl's mesh and materials to <paramref name="target"/>. <paramref name="worldToTarget"/> maps the lenses'
        /// current world pose into the target's space.
        /// </summary>
        public static void Build(GameObject target, SkinnedMeshRenderer lenses, Matrix4x4 worldToTarget, string meshName)
        {
            var model = lenses.transform.root;
            var right = model.right;
            var up = model.up;
            var forward = model.forward;

            // The lenses in the world, split in two by the model's right axis.
            var points = WorldVertices(lenses);
            var center = Vector3.zero;
            for (var i = 0; i < points.Length; i++)
                center += points[i];

            center /= Mathf.Max(1, points.Length);

            var vertices = new List<Vector3>();
            var pupils = new List<int>();
            var rings = new List<int>();
            var glints = new List<int>();
            for (var side = -1; side <= 1; side += 2)
            {
                var min = new Vector3(float.MaxValue, float.MaxValue, float.MinValue);
                var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                var lensCenter = Vector3.zero;
                var count = 0;
                foreach (var p in points)
                {
                    var d = p - center;
                    var x = Vector3.Dot(d, right);
                    if (x * side <= 0f)
                        continue;
                    var y = Vector3.Dot(d, up);
                    var z = Vector3.Dot(d, forward);
                    min.x = Mathf.Min(min.x, x); max.x = Mathf.Max(max.x, x);
                    min.y = Mathf.Min(min.y, y); max.y = Mathf.Max(max.y, y);
                    max.z = Mathf.Max(max.z, z);
                    lensCenter += p;
                    count++;
                }

                if (count == 0)
                    continue;

                var radius = Mathf.Max(max.x - min.x, max.y - min.y) * 0.5f;
                var middle = center + right * ((min.x + max.x) * 0.5f) + up * ((min.y + max.y) * 0.5f);
                var front = center + Vector3.Dot(middle - center, right) * right + Vector3.Dot(middle - center, up) * up + forward * max.z;
                var layer = radius * 0.02f;

                // The eye swims huge behind the glass, a little towards the nose and down.
                Disc(vertices, pupils, front + forward * layer + right * (-side * radius * 0.08f) - up * (radius * 0.05f), right, up, radius * Pupil, worldToTarget);
                Annulus(vertices, rings, front + forward * (layer * 2f), right, up, radius * OuterRing, radius * RingWidth, worldToTarget);
                Annulus(vertices, rings, front + forward * (layer * 2f), right, up, radius * InnerRing, radius * RingWidth, worldToTarget);
                // A big glint on the upper left of the glass and a small one in the pupil: they sparkle from afar.
                Disc(vertices, glints, front + forward * (layer * 3f) + right * (radius * 0.42f) + up * (radius * 0.45f), right, up, radius * 0.16f, worldToTarget);
                Disc(vertices, glints, front + forward * (layer * 3f) + right * (radius * 0.12f - side * radius * 0.08f) + up * (radius * 0.14f), right, up, radius * 0.09f, worldToTarget);
            }

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(vertices);
            // The style's shader reads vertex colour and UVs: white and zero, so the material colour shows as it is.
            var colors = new Color[vertices.Count];
            for (var i = 0; i < colors.Length; i++)
                colors[i] = Color.white;
            mesh.colors = colors;
            mesh.uv = new Vector2[vertices.Count];
            mesh.subMeshCount = 3;
            mesh.SetTriangles(pupils, 0);
            mesh.SetTriangles(rings, 1);
            mesh.SetTriangles(glints, 2);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh = Save(mesh, MeshFolder + meshName + ".asset");

            if (!target.TryGetComponent<MeshFilter>(out var filter))
                filter = target.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            if (!target.TryGetComponent<MeshRenderer>(out var renderer))
                renderer = target.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[]
            {
                S.Mat("RemolinoPupila", "#1A1424", "#0B0812"),
                S.Mat("RemolinoAros", "#C9CCD8", "#7C7892"),
                S.Mat("RemolinoBrillo", "#FFFFFF", "#E6E8F5"),
            };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>
        /// The lenses' vertices in the world, skinned from the bones' current pose exactly as the renderer does (BakeMesh in the
        /// editor gave a pose a few centimetres off what the camera draws).
        /// </summary>
        public static Vector3[] WorldVertices(SkinnedMeshRenderer skin)
        {
            var mesh = skin.sharedMesh;
            var bones = skin.bones;
            var bindposes = mesh.bindposes;
            var weights = mesh.boneWeights;
            var source = mesh.vertices;
            var result = new Vector3[source.Length];
            for (var i = 0; i < source.Length; i++)
            {
                var w = weights[i];
                var p = Vector3.zero;
                p += Skin(bones, bindposes, w.boneIndex0, source[i]) * w.weight0;
                p += Skin(bones, bindposes, w.boneIndex1, source[i]) * w.weight1;
                p += Skin(bones, bindposes, w.boneIndex2, source[i]) * w.weight2;
                p += Skin(bones, bindposes, w.boneIndex3, source[i]) * w.weight3;
                var total = w.weight0 + w.weight1 + w.weight2 + w.weight3;
                result[i] = total > 0f ? p / total : skin.transform.TransformPoint(source[i]);
            }

            return result;
        }

        private static Vector3 Skin(Transform[] bones, Matrix4x4[] bindposes, int index, Vector3 vertex) =>
            index >= 0 && index < bones.Length && bones[index] != null
                ? (bones[index].localToWorldMatrix * bindposes[index]).MultiplyPoint3x4(vertex)
                : Vector3.zero;

        /// <summary>
        /// Saves <paramref name="mesh"/> at <paramref name="path"/>, refilling the asset if it exists (so references survive) and
        /// re-uploading it: CopySerialized left the GPU copy stale.
        /// </summary>
        public static Mesh Save(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            existing.SetUVs(0, mesh.uv);
            if (mesh.colors.Length == mesh.vertexCount)
                existing.SetColors(mesh.colors);
            existing.subMeshCount = mesh.subMeshCount;
            for (var i = 0; i < mesh.subMeshCount; i++)
                existing.SetTriangles(mesh.GetTriangles(i), i);
            existing.RecalculateBounds();
            existing.name = mesh.name;
            existing.UploadMeshData(false);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        private const int Segments = 28;

        private static void Disc(List<Vector3> vertices, List<int> triangles, Vector3 center, Vector3 right, Vector3 up, float radius, Matrix4x4 m)
        {
            var start = vertices.Count;
            vertices.Add(m.MultiplyPoint3x4(center));
            for (var i = 0; i < Segments; i++)
            {
                var a = i * Mathf.PI * 2f / Segments;
                vertices.Add(m.MultiplyPoint3x4(center + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius));
            }

            for (var i = 0; i < Segments; i++)
            {
                // Facing forward, out of the glass.
                triangles.Add(start);
                triangles.Add(start + 1 + i);
                triangles.Add(start + 1 + (i + 1) % Segments);
            }
        }

        private static void Annulus(List<Vector3> vertices, List<int> triangles, Vector3 center, Vector3 right, Vector3 up, float radius, float width, Matrix4x4 m)
        {
            var start = vertices.Count;
            for (var i = 0; i < Segments; i++)
            {
                var a = i * Mathf.PI * 2f / Segments;
                var dir = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                vertices.Add(m.MultiplyPoint3x4(center + dir * (radius - width * 0.5f)));
                vertices.Add(m.MultiplyPoint3x4(center + dir * (radius + width * 0.5f)));
            }

            for (var i = 0; i < Segments; i++)
            {
                var inner = start + i * 2;
                var next = start + (i + 1) % Segments * 2;
                triangles.Add(inner); triangles.Add(inner + 1); triangles.Add(next);
                triangles.Add(next); triangles.Add(inner + 1); triangles.Add(next + 1);
            }
        }
    }
}
