#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BetterTogether.Diagnostics.AnimQa
{
    /// <summary>
    /// The test ground, built at runtime in a scene created with SceneManager.CreateScene (nothing is saved): a large flat
    /// floor and a terrain course of parallel lanes (ramps of 15° and 30°, a 0.2 m step, a 1 m ledge and irregular ground).
    /// Everything is on the Environment layer, the layer the game's movement, camera, bots and CamperIK stand on.
    /// Deterministic (fixed seeds).
    /// </summary>
    public static class AnimQaArena
    {
        public const float LaneWidth = 4f;
        public const float CourseLength = 32f;
        public const float CourseX = -200f;    // the terrain course lives away from the flat floor's rigs
        public const float StepHeight = 0.2f;
        public const float LedgeHeight = 1f;

        public enum Lane { Flat, Ramp15, Ramp30, Step, Ledge, Irregular }

        public static Scene Scene { get; private set; }
        private static int _layer;

        public static Scene Create()
        {
            _layer = LayerMask.NameToLayer("Environment");
            Scene = SceneManager.CreateScene("AnimQA_" + System.DateTime.Now.Ticks);
            SceneManager.SetActiveScene(Scene);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "QA_Floor";
            floor.layer = _layer;
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(300f, 1f, 600f);

            var light = new GameObject("QA_Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            foreach (Lane lane in System.Enum.GetValues(typeof(Lane)))
                BuildLane(lane);
            Physics.SyncTransforms();
            return Scene;
        }

        /// <summary>Start of a terrain lane (on its surface, facing +Z).</summary>
        public static Vector3 LaneStart(Lane lane) => new Vector3(LaneX(lane), lane == Lane.Ledge ? LedgeHeight : Height(lane, LaneX(lane), 1f), 1f);

        public static float LaneX(Lane lane) => CourseX + (int)lane * (LaneWidth + 2f);

        // Profile along Z of each lane (height at z), raised off the floor so the floor never shows through.
        private static float Height(Lane lane, float x, float z)
        {
            const float lift = 0.002f;
            switch (lane)
            {
                case Lane.Ramp15:
                case Lane.Ramp30:
                {
                    var tan = Mathf.Tan((lane == Lane.Ramp15 ? 15f : 30f) * Mathf.Deg2Rad);
                    const float up = 6f, run = 4f, top = 3f;
                    var h = run * tan;
                    if (z < up) return lift;
                    if (z < up + run) return lift + (z - up) * tan;
                    if (z < up + run + top) return lift + h;
                    if (z < up + 2f * run + top) return lift + h - (z - up - run - top) * tan;
                    return lift;
                }
                case Lane.Irregular:
                    return lift + 0.02f + 0.08f * (Mathf.PerlinNoise(x * 0.9f + 17.3f, z * 0.9f + 4.1f) - 0.5f) * 2f
                        + 0.03f * (Mathf.PerlinNoise(x * 2.7f + 91.7f, z * 2.7f + 33.3f) - 0.5f) * 2f + 0.08f;
                default:
                    return lift;
            }
        }

        private static void BuildLane(Lane lane)
        {
            var x = LaneX(lane);
            switch (lane)
            {
                case Lane.Step:
                    Profile("QA_Lane_Step", x, new[] { new Vector2(0f, 0.002f), new Vector2(8f, 0.002f), new Vector2(8f, StepHeight), new Vector2(14f, StepHeight), new Vector2(14f, 0.002f), new Vector2(CourseLength, 0.002f) });
                    break;
                case Lane.Ledge:
                    Profile("QA_Lane_Ledge", x, new[] { new Vector2(0f, LedgeHeight), new Vector2(8f, LedgeHeight), new Vector2(8f, 0.002f), new Vector2(CourseLength, 0.002f) });
                    break;
                default:
                    Grid("QA_Lane_" + lane, lane, x, lane == Lane.Irregular ? 0.2f : 0.25f);
                    break;
            }
        }

        // A lane surface from a polyline profile (z, y), extruded across the lane: exact vertical faces for steps and ledges.
        private static void Profile(string name, float x, Vector2[] profile)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (var i = 0; i < profile.Length - 1; i++)
            {
                var a = profile[i];
                var b = profile[i + 1];
                var start = vertices.Count;
                vertices.Add(new Vector3(x - LaneWidth * 0.5f, a.y, a.x));
                vertices.Add(new Vector3(x + LaneWidth * 0.5f, a.y, a.x));
                vertices.Add(new Vector3(x - LaneWidth * 0.5f, b.y, b.x));
                vertices.Add(new Vector3(x + LaneWidth * 0.5f, b.y, b.x));
                // Wound so flat parts face up and vertical faces face out (towards the lower side).
                triangles.AddRange(new[] { start, start + 2, start + 1, start + 1, start + 2, start + 3 });
            }

            Make(name, vertices, triangles);
        }

        private static void Grid(string name, Lane lane, float x, float cell)
        {
            var nx = Mathf.CeilToInt(LaneWidth / cell);
            var nz = Mathf.CeilToInt(CourseLength / cell);
            var vertices = new List<Vector3>((nx + 1) * (nz + 1));
            var triangles = new List<int>(nx * nz * 6);
            for (var j = 0; j <= nz; j++)
            {
                for (var i = 0; i <= nx; i++)
                {
                    var vx = x - LaneWidth * 0.5f + i * LaneWidth / nx;
                    var vz = j * CourseLength / nz;
                    vertices.Add(new Vector3(vx, Height(lane, vx, vz), vz));
                }
            }

            for (var j = 0; j < nz; j++)
            {
                for (var i = 0; i < nx; i++)
                {
                    var a = j * (nx + 1) + i;
                    var b = a + nx + 1;
                    triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }

            Make(name, vertices, triangles);
        }

        private static void Make(string name, List<Vector3> vertices, List<int> triangles)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name) { layer = _layer };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader != null)
                renderer.sharedMaterial = new Material(shader) { color = new Color(0.55f, 0.6f, 0.5f) };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        public static void Destroy()
        {
            if (Scene.IsValid() && Scene.isLoaded)
                SceneManager.UnloadSceneAsync(Scene);
        }
    }
}
#endif
