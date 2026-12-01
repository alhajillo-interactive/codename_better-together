// V2 editor tool: optimisation pass of the dressed heights level. Decoration nobody can reach is static: it is merged, per
// material, into a few large meshes saved as assets, and its thousands of GameObjects (and their LivingPlant scripts) go.
// The stylised plant shader still bends the merged fronds in the wind (wind is computed per vertex in world space, the phase
// rides in the vertex alpha), so the far forest keeps moving. Kept as separate objects: everything within reach of players
// (it reacts to touch), gameplay plants, particles and anything with a script other than LivingPlant.
using System.Collections.Generic;
using BetterTogether.Environment;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BetterTogether.EditorTools.V2
{
    internal static partial class AlturasDressing
    {
        private const int MaxVerticesPerMesh = 250000;
        private const float ChunkMetres = 20f;
        // Thinning of the merged decoration (the forest was ~9 M triangles in view): everything up to ThinStart m outside the
        // play area stays; from there the share kept falls linearly to ThinKeepFar at ThinEnd m and beyond.
        private const float ThinStart = 5f;
        private const float ThinEnd = 18f;
        private const float ThinKeepFar = 0.4f;

        // Stable per position (same result every build), so both scenes built from the same seeds thin the same plants.
        private static bool Thinned(Vector2 flat)
        {
            var edge = EdgeDistance(flat);
            if (edge <= ThinStart)
                return false;
            var keep = Mathf.Lerp(1f, ThinKeepFar, Mathf.InverseLerp(ThinStart, ThinEnd, edge));
            var hash = Mathf.Abs(Mathf.Sin(flat.x * 12.9898f + flat.y * 78.233f) * 43758.5453f) % 1f;
            return hash > keep;
        }

        /// <summary>Merges static decoration under <paramref name="roots"/>, keeping plants closer than <paramref name="keepEdge"/> m to the play area.</summary>
        private static void MergeStatic(Transform parent, string prefix, float keepEdge, params Transform[] roots)
        {
            var groups = new Dictionary<(Material, bool, Vector2Int), List<(Mesh mesh, int sub, Matrix4x4 matrix, Color tint)>>();
            var doomed = new List<GameObject>();
            foreach (var root in roots)
            {
                if (root == null)
                    continue;

                for (var c = 0; c < root.childCount; c++)
                {
                    var item = root.GetChild(c);
                    var flat = new Vector2(item.position.x, item.position.z);
                    // The intro's route stays unmerged: CamperIntro knocks those plants one by one.
                    // Around the giant puffball too: its camera stands 12 m off the route, and what blocks it must be hideable.
                    var launch = BetterTogether.Cinematics.CamperIntroPath.Launch;
                    var onIntroRoute = BetterTogether.Cinematics.CamperIntroPath.Distance(flat) < BetterTogether.Cinematics.CamperIntroPath.Corridor ||
                                       Vector2.Distance(flat, new Vector2(launch.x, launch.z)) < 16f;
                    if (EdgeDistance(flat) < keepEdge || onIntroRoute || !Mergeable(item))
                        continue;

                    // Deep in the forest, behind the first rows and in the fog, density does not read: thin it out.
                    // Never the ground pieces (paths, patches): a missing one would be a hole, not a sparser forest.
                    if (root.name != "Suelo" && Thinned(flat))
                    {
                        doomed.Add(item.gameObject);
                        continue;
                    }

                    foreach (var filter in item.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var renderer = filter.GetComponent<MeshRenderer>();
                        if (renderer == null || !renderer.enabled || filter.sharedMesh == null)
                            continue;

                        var mesh = filter.sharedMesh;
                        var materials = renderer.sharedMaterials;
                        for (var sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
                        {
                            // Grouped by material and by 10 m cell, so each merged mesh is local and can be frustum-culled.
                            var position = filter.transform.position;
                            var cell = new Vector2Int(Mathf.FloorToInt(position.x / ChunkMetres), Mathf.FloorToInt(position.z / ChunkMetres));
                            // Plant colour variants fold back into their source material and travel as a vertex tint
                            // (StylizedPlant multiplies by vertex colour), so one material per species and cell remains.
                            var (material, tint) = Untint(materials[sub]);
                            var key = (Calm(Far(material)), renderer.shadowCastingMode != ShadowCastingMode.Off, cell);
                            if (!groups.TryGetValue(key, out var list))
                                groups[key] = list = new List<(Mesh, int, Matrix4x4, Color)>();
                            list.Add((mesh, sub, filter.transform.localToWorldMatrix, tint));
                        }
                    }

                    doomed.Add(item.gameObject);
                }
            }

            // Hundreds of mesh assets: import them in one batch instead of one refresh each (that made rebuilds take minutes).
            AssetDatabase.StartAssetEditing();
            try
            {
                EmitAll(parent, prefix, groups);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            foreach (var go in doomed)
                Object.DestroyImmediate(go);
        }

        private static void EmitAll(Transform parent, string prefix, Dictionary<(Material, bool, Vector2Int), List<(Mesh mesh, int sub, Matrix4x4 matrix, Color tint)>> groups)
        {
            var merged = new GameObject("DecoradoFusionado").transform;
            merged.SetParent(parent);
            var index = 0;
            foreach (var pair in groups)
            {
                var batch = new List<(Mesh mesh, int sub, Matrix4x4 matrix, Color tint)>();
                var vertices = 0;
                foreach (var instance in pair.Value)
                {
                    var count = instance.mesh.vertexCount;
                    if (vertices + count > MaxVerticesPerMesh && batch.Count > 0)
                    {
                        Emit(merged, $"{prefix}_{index++}", batch, pair.Key.Item1, pair.Key.Item2);
                        batch.Clear();
                        vertices = 0;
                    }

                    batch.Add(instance);
                    vertices += count;
                }

                if (batch.Count > 0)
                    Emit(merged, $"{prefix}_{index++}", batch, pair.Key.Item1, pair.Key.Item2);
            }

            // Leftovers of earlier builds with more pieces.
            for (var stale = index; ; stale++)
            {
                var path = $"{PlantMeshFactory.Folder}/{prefix}_{stale}.asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(path) == null && !System.IO.File.Exists(path))
                    break;
                AssetDatabase.DeleteAsset(path);
            }
        }

        // Only plain visuals: meshes, and at most the LivingPlant sway that merging replaces with the shader's own wind.
        private static bool Mergeable(Transform item)
        {
            if (item.GetComponentInChildren<ParticleSystem>(true) != null)
                return false;
            foreach (var behaviour in item.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour != null && behaviour is not LivingPlant)
                    return false;
            return item.GetComponentInChildren<Collider>(true) == null;
        }

        private static readonly Dictionary<Material, Material> _far = new();

        // A plant colour variant (V_<source>_<n>) back to its source material plus the tint that reproduces it.
        private static (Material, Color) Untint(Material material)
        {
            if (material == null || !material.name.StartsWith("V_") || !material.HasProperty("_TipColor"))
                return (material, Color.white);
            foreach (var pair in _variants)
            {
                if (System.Array.IndexOf(pair.Value, material) < 0)
                    continue;
                var source = pair.Key;
                var a = source.GetColor("_TipColor");
                var b = material.GetColor("_TipColor");
                var c = source.GetColor("_RootColor");
                var d = material.GetColor("_RootColor");
                var tint = new Color(Safe(b.r + d.r, a.r + c.r), Safe(b.g + d.g, a.g + c.g), Safe(b.b + d.b, a.b + c.b), 1f);
                return (source, tint);
            }

            return (material, Color.white);
        }

        private static float Safe(float value, float reference) => reference > 0.02f ? Mathf.Clamp(value / reference, 0.5f, 1.8f) : 1f;

        // Far version of a cut-out plant material: solid fronds (no clip), so the fogged background gets early depth rejection.
        private static Material Far(Material source)
        {
            if (source == null || !source.IsKeywordEnabled("_LEAFLETS"))
                return source;
            if (_far.TryGetValue(source, out var far) && far != null)
                return far;

            var path = $"{VariantFolder}/Far_{source.name}.mat";
            far = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (far == null)
            {
                far = new Material(source);
                AssetDatabase.CreateAsset(far, path);
            }

            far.CopyPropertiesFromMaterial(source);
            far.DisableKeyword("_LEAFLETS");
            EditorUtility.SetDirty(far);
            _far[source] = far;
            return far;
        }

        private static void Emit(Transform parent, string name, List<(Mesh mesh, int sub, Matrix4x4 matrix, Color tint)> batch, Material material, bool shadows)
        {
            var b = new MeshBuilder();
            foreach (var (source, sub, matrix, tint) in batch)
            {
                var positions = source.vertices;
                var uvs = source.uv;
                var colours = source.colors;
                var triangles = source.GetTriangles(sub);
                var offset = b.Vertices.Count;
                for (var v = 0; v < positions.Length; v++)
                {
                    var colour = colours.Length == positions.Length ? colours[v] : Color.white;
                    var tinted = colour * tint;
                    tinted.a = colour.a;
                    b.Add(matrix.MultiplyPoint3x4(positions[v]), uvs.Length == positions.Length ? uvs[v] : Vector2.zero, tinted);
                }

                // A mirrored transform (negative scale) flips the winding.
                var flip = matrix.determinant < 0f;
                for (var t = 0; t < triangles.Length; t += 3)
                {
                    if (flip)
                        b.Tri(triangles[t] + offset, triangles[t + 2] + offset, triangles[t + 1] + offset);
                    else
                        b.Tri(triangles[t] + offset, triangles[t + 1] + offset, triangles[t + 2] + offset);
                }
            }

            var mesh = PlantMeshFactory.Save(b.ToMesh(name));
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            // Merged decoration is far away and fogged: its shadows cost a full extra pass for nothing visible.
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            go.isStatic = true;
        }
    }
}
