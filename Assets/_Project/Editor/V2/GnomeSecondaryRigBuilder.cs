using System.Collections.Generic;
using System.Linq;
using BetterTogether.Player;
using UnityEditor;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// Gives the gnome's hat, beard and nose bones of their own without touching the FBX or Blender. Everything is computed
    /// in the head bone's bind space, so it doesn't depend on the pose the model happens to be in:
    /// - each part's vertices are ordered along its own axis (hat: up and curling back; beard: down from the chin; nose: out);
    /// - a short chain of bones is placed on the centroids of the vertices along that axis;
    /// - weights move progressively from the original bones to the chain (the hat's brim and the beard's top stay put);
    /// - the re-skinned meshes and the bone data go into a GnomeRigData asset, applied at runtime by GnomeSecondaryRig.
    /// Idempotent; the original model is never modified.
    /// </summary>
    public static class GnomeSecondaryRigBuilder
    {
        private const string ModelPath = "Assets/_Project/Models/gnomo1.fbx";
        private const string Folder = "Assets/_Project/Models/GnomoAnimation/V2/Rig";
        private const string DataPath = Folder + "/GnomoHuesosSecundarios.asset";
        private const string GnomePrefabPath = "Assets/_Project/Prefabs/Gnome.prefab";
        private const string HeadBone = "mixamorig:Head";

        private struct Spec
        {
            public string Renderer, Prefix;
            public float[] Knots;       // where the bones sit along the part (0 = attached end, 1 = free end)
            public float RigidUntil;    // below this the part keeps its original weights
            public float FreeFrom;      // from here on it follows the chain completely
            public Vector3 Stiffness;   // per bone, first to last (x, y, z)
            public Vector3 Damping;
            public Vector3 MaxAngle;
            public Vector3 Gravity;
        }

        [MenuItem("GnoMore/V2/Huesos de gorro, barba y nariz")]
        public static void Build()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(r => r.name);
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/_Project/Models/GnomoAnimation/V2", "Rig");

            // "Up" in head space: from the head bone towards the middle of the hat.
            var hat = renderers["Cone.006"];
            var up = (HeadSpace(hat).Aggregate(Vector3.zero, (sum, v) => sum + v) / hat.sharedMesh.vertexCount).normalized;

            var parts = new List<GnomeRigData.Part>
            {
                Rig(hat, up, new Spec
                {
                    // Brim and lower third stay on the head (it bends, it doesn't melt); a solid base, a whip at the tip.
                    Renderer = "Cone.006", Prefix = "Gorro", Knots = new[] { 0.35f, 0.6f, 0.85f }, RigidUntil = 0.25f, FreeFrom = 0.4f,
                    Stiffness = new Vector3(170f, 110f, 60f), Damping = new Vector3(13f, 10f, 7f), MaxAngle = new Vector3(12f, 26f, 40f),
                    Gravity = new Vector3(0.3f, 0.8f, 1.8f),
                }),
                Rig(renderers["Cube.010"], -up, new Spec
                {
                    Renderer = "Cube.010", Prefix = "Barba", Knots = new[] { 0.45f, 0.78f }, RigidUntil = 0.25f, FreeFrom = 0.6f,
                    // Heavier and slower than the hat: the beard is the main mass of the silhouette.
                    Stiffness = new Vector3(100f, 65f, 0f), Damping = new Vector3(10.5f, 8.5f, 0f), MaxAngle = new Vector3(14f, 24f, 0f),
                    Gravity = new Vector3(1.2f, 2f, 0f),
                }),
                Rig(renderers["Cube.009"], Vector3.zero, new Spec
                {
                    Renderer = "Cube.009", Prefix = "Nariz", Knots = new[] { 0.2f }, RigidUntil = 0.05f, FreeFrom = 0.3f,
                    // A quick toy-spring quiver, kept small so it never pokes through the glasses.
                    Stiffness = new Vector3(260f, 0f, 0f), Damping = new Vector3(16f, 0f, 0f), MaxAngle = new Vector3(10f, 0f, 0f),
                    Gravity = Vector3.zero,
                }),
            };

            var data = AssetDatabase.LoadAssetAtPath<GnomeRigData>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<GnomeRigData>();
                AssetDatabase.CreateAsset(data, DataPath);
            }

            data.HeadBone = HeadBone;
            data.Parts = parts.ToArray();
            EditorUtility.SetDirty(data);

            var root = PrefabUtility.LoadPrefabContents(GnomePrefabPath);
            try
            {
                if (!root.TryGetComponent<GnomeSecondaryRig>(out var rig))
                    rig = root.AddComponent<GnomeSecondaryRig>();
                var serialized = new SerializedObject(rig);
                serialized.FindProperty("_data").objectReferenceValue = data;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, GnomePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[GnomeSecondaryRigBuilder] {parts.Count} parts, {parts.Sum(p => p.Bones.Length)} bones.");
        }

        private static Vector3[] HeadSpace(SkinnedMeshRenderer renderer)
        {
            var mesh = renderer.sharedMesh;
            var bind = mesh.bindposes[HeadIndex(renderer)];
            return mesh.vertices.Select(v => bind.MultiplyPoint3x4(v)).ToArray();
        }

        private static int HeadIndex(SkinnedMeshRenderer renderer)
        {
            var bones = renderer.bones;
            for (var i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null && bones[i].name == HeadBone)
                    return i;
            }

            throw new System.InvalidOperationException($"{renderer.name} has no {HeadBone}.");
        }

        // axis = zero: the part sticks out from the head (the nose), so its axis runs from the head bone to its centroid.
        private static GnomeRigData.Part Rig(SkinnedMeshRenderer renderer, Vector3 axis, Spec spec)
        {
            var source = renderer.sharedMesh;
            var points = HeadSpace(renderer);
            var centroid = points.Aggregate(Vector3.zero, (sum, v) => sum + v) / points.Length;
            if (axis == Vector3.zero)
                axis = centroid.normalized;
            axis.Normalize();

            // Position of every vertex along the part, 0 at the attached end, 1 at the free end.
            var along = points.Select(p => Vector3.Dot(p, axis)).ToArray();
            var min = along.Min();
            var max = along.Max();
            var t = along.Select(a => Mathf.InverseLerp(min, max, a)).ToArray();

            // The chain follows the part's shape: each knot is the centroid of a thin band of vertices.
            Vector3 Band(float at)
            {
                var sum = Vector3.zero;
                var count = 0;
                for (var width = 0.06f; count == 0 && width < 0.5f; width *= 1.5f)
                {
                    for (var i = 0; i < points.Length; i++)
                    {
                        if (Mathf.Abs(t[i] - at) < width)
                        {
                            sum += points[i];
                            count++;
                        }
                    }
                }

                return sum / Mathf.Max(count, 1);
            }

            var knots = spec.Knots.Select(Band).ToList();
            knots.Add(Band(0.97f)); // the free end, where the last bone points
            var bones = new GnomeRigData.Bone[spec.Knots.Length];
            var headSpace = new Matrix4x4[spec.Knots.Length];
            for (var i = 0; i < bones.Length; i++)
            {
                var direction = knots[i + 1] - knots[i];
                var rotation = Quaternion.FromToRotation(Vector3.up, direction.sqrMagnitude > 1e-10f ? direction : axis);
                headSpace[i] = Matrix4x4.TRS(knots[i], rotation, Vector3.one);
                var local = i == 0 ? headSpace[i] : headSpace[i - 1].inverse * headSpace[i];
                bones[i] = new GnomeRigData.Bone
                {
                    Name = $"{spec.Prefix}_{i}", Parent = i - 1, Position = local.GetColumn(3), Rotation = local.rotation,
                    Length = direction.magnitude, Stiffness = spec.Stiffness[i], Damping = spec.Damping[i], MaxAngle = spec.MaxAngle[i],
                    Gravity = spec.Gravity[i],
                };
            }

            // Bind poses of the new bones: (bone in head space)⁻¹ × (head's bind pose).
            var headIndex = HeadIndex(renderer);
            var headBind = source.bindposes[headIndex];
            var bindposes = source.bindposes.ToList();
            bindposes.AddRange(headSpace.Select(m => m.inverse * headBind));

            // Weights: original ones until RigidUntil, the chain alone from FreeFrom, a blend in between. Along the chain each
            // vertex is shared by the two bones around it.
            var first = source.bindposes.Length;
            var weights = source.boneWeights;
            for (var v = 0; v < weights.Length; v++)
            {
                var follow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(spec.RigidUntil, spec.FreeFrom, t[v]));
                if (follow <= 0f)
                    continue;

                var influences = new Dictionary<int, float>();
                void Add(int bone, float w)
                {
                    if (w > 0f)
                        influences[bone] = influences.TryGetValue(bone, out var old) ? old + w : w;
                }

                Add(weights[v].boneIndex0, weights[v].weight0 * (1f - follow));
                Add(weights[v].boneIndex1, weights[v].weight1 * (1f - follow));
                Add(weights[v].boneIndex2, weights[v].weight2 * (1f - follow));
                Add(weights[v].boneIndex3, weights[v].weight3 * (1f - follow));

                var segment = 0;
                while (segment < spec.Knots.Length - 1 && t[v] > spec.Knots[segment + 1])
                    segment++;
                var next = Mathf.Min(segment + 1, spec.Knots.Length - 1);
                var blend = next == segment ? 0f : Mathf.InverseLerp(spec.Knots[segment], spec.Knots[next], t[v]);
                Add(first + segment, follow * (1f - blend));
                Add(first + next, follow * blend);

                var top = influences.OrderByDescending(pair => pair.Value).Take(4).ToArray();
                var total = top.Sum(pair => pair.Value);
                var w4 = new BoneWeight();
                for (var k = 0; k < top.Length; k++)
                {
                    var value = top[k].Value / total;
                    switch (k)
                    {
                        case 0: w4.boneIndex0 = top[k].Key; w4.weight0 = value; break;
                        case 1: w4.boneIndex1 = top[k].Key; w4.weight1 = value; break;
                        case 2: w4.boneIndex2 = top[k].Key; w4.weight2 = value; break;
                        default: w4.boneIndex3 = top[k].Key; w4.weight3 = value; break;
                    }
                }

                weights[v] = w4;
            }

            var mesh = Object.Instantiate(source);
            mesh.name = source.name + "_Rig";
            mesh.boneWeights = weights;
            mesh.bindposes = bindposes.ToArray();
            // Copying serialized data over an existing mesh asset doesn't refresh it; replace the asset instead (the data asset,
            // rebuilt in the same pass, is the only thing that references it).
            var path = $"{Folder}/{spec.Prefix}_{source.name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);

            return new GnomeRigData.Part { Renderer = renderer.name, SourceMesh = source.name, Mesh = mesh, Bones = bones };
        }
    }
}
