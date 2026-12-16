// V2 editor tool: builds the camper's motorhome for the heights camp as a final, animation-ready model. The camper is a parody
// of a city person who would never camp, so his vehicle is the city dropped in the forest: a cold, boxy luxury motorhome
// loaded with tech (satellite dish, solar panels, roof AC, LED bar, bull bar, keypad door, electric awning) and pollution (twin
// exhausts, soot, a power cable on the grass). It is the visual opposite of the gnomes' candy nature: steel, gunmetal and
// tinted glass, with the camper's orange as the only warm accent. Still a cartoon in its exaggeration (scowling headlights,
// oversized grille), never cute. It is built like a lifted military-luxury SUV blown up to motorhome size: the body rides
// high on its suspension (orange coilovers, axles and frame visible underneath), off-road tyres with chunky lugs, slab
// fender flares that stick out like shoulders, a flat wide hood, slit windows, a snorkel, rock sliders, a winch and a
// fold-out staircase to climb into it. It is invasive by presence: wider and taller-looking than anything in the clearing.
// One LigneClaire material with a 16x16 palette texture, a few thousand triangles, pivots placed for animation.
// It hugs the measured design colliders (roof 2.6 m, hood 1.1 m, awning 2.0 m); the lift is drawn inside that envelope
// (the "Bajos" box stays solid, the dark chassis fills it) and roof gear stays low.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BetterTogether.EditorTools.V2
{
    public static class CaravanCartoonBuilder
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/V2/Caravana.prefab";
        private const string Folder = "Assets/_Project/Models/V2/Caravana";
        private const string MeshPath = Folder + "/Caravana_Mallas.asset";
        private const string PalettePath = Folder + "/Caravana_Paleta.asset";
        private const string MaterialPath = "Assets/_Project/Materials/V2/M2_Caravana.mat";

        // Palette cells of the 4x4 swatch texture: the camper's "city" palette (Docs/v2/estilo-visual.md, section 6). It is the
        // one place that breaks the forest's rules on purpose: neutral greys and asphalt with no hue (the forest has no grey),
        // plastic white, smoked glass, white LEDs, and the loud safety colours of signage (safety orange, hazard yellow, red)
        // as the only accents. Nothing candy, nothing violet or teal: what the camper brings looks like it was pasted in.
        internal enum C { Body, Gunmetal, Steel, Chrome, Tint, Reflection, Tyre, Orange, Led, Soot, Amber, Tail, Graphite, Solar, SolarLine, Rubber }

        private static readonly string[] Swatches =
        {
            "#EDEDE8", "#3A3C41", "#9A9DA3", "#DADCDF", "#22262B", "#C3C9CF", "#2A2238", "#FF5F00",
            "#F2FBFF", "#2B2622", "#FFC400", "#E3121E", "#55575D", "#1F2833", "#7B8088", "#2C2C30",
        };

        // Layout in the prefab's space: pivot on the ground under the body centre, +X is the nose, -Z the side facing the fire.
        private const float FrontWheelX = 3.0f, RearWheelX = -1.55f, WheelZ = 1.1f;
        // Off-road wheels, same size front and back (one mesh). Radius of the unscaled tyre, lugs included, is 0.415 m.
        private const float WheelScale = 1.34f, WheelRadius = 0.415f;
        private static float WheelY => WheelRadius * WheelScale;
        // Lift: the painted body starts this high; below it there is only dark chassis, axles and springs.
        private const float BodyBottom = 0.8f;
        private static readonly Vector3 DoorHinge = new(-0.06f, 0.8f, -1.17f);
        private static readonly Vector3 AwningPivot = new(0f, 2.06f, -1.17f);
        private static readonly Vector3 DishPivot = new(-1.5f, 2.6f, 0.5f);
        private const float FaceX = 3.95f;

        [MenuItem("GnoMore/V2/Construir caravana del campista")]
        public static void BuildMenu()
        {
            Build();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }

        /// <summary>The camper's shared "city" material (palette texture), built with the caravan if it does not exist yet.
        /// The camping kit (CampKitBuilder) uses it too, so everything the camper brings shares one palette.</summary>
        internal static Material SharedMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            return material != null ? material : BuildMaterial();
        }

        /// <summary>The caravan prefab, built first if it does not exist yet.</summary>
        public static GameObject LoadOrBuild()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            return prefab != null ? prefab : Build();
        }

        /// <summary>Geometry that only belongs to the parked van (hook-up cable, fold-out staircase), built into its own part.</summary>
        private static Kit _parked;

        public static GameObject Build()
        {
            EnsureFolder(Folder);
            EnsureFolder("Assets/_Project/Prefabs/V2");
            var material = BuildMaterial();

            // Body first: it is the surface every decal (windows, stripes, door) is projected onto.
            var body = new Kit();
            BodyShell(body);
            var surface = new Surface(body);
            _parked = new Kit();
            BodyDetails(body, surface);
            var door = new Kit { M = Matrix4x4.Translate(-DoorHinge) };
            Door(door, surface);
            var wheel = new Kit();
            Wheel(wheel);
            var dish = new Kit { M = Matrix4x4.Translate(-DishPivot) };
            Dish(dish);
            var awning = new Kit { M = Matrix4x4.Translate(-AwningPivot) };
            Awning(awning);
            var poles = new Kit();
            AwningPoles(poles);

            var meshes = new List<Mesh>
            {
                body.Build("Caravana_Carroceria"), door.Build("Caravana_Puerta"), wheel.Build("Caravana_Rueda"),
                dish.Build("Caravana_Parabolica"), awning.Build("Caravana_Toldo"), poles.Build("Caravana_PostesToldo"), _parked.Build("Caravana_EscaleraYCable"),
            };
            SaveMeshes(meshes);

            // Hierarchy: wheels stay outside the body so the body can sway on its suspension while they spin.
            var root = new GameObject("Caravana");
            try
            {
                var shell = Part(root.transform, "Carroceria", Vector3.zero, meshes[0], material);
                Part(shell, "Puerta", DoorHinge, meshes[1], material);
                Part(shell, "Parabolica", DishPivot, meshes[3], material);
                Part(shell, "ToldoElectrico", AwningPivot, meshes[4], material);
                Part(root.transform, "PostesToldo", Vector3.zero, meshes[5], material);
                Part(shell, "EscaleraYCable", Vector3.zero, meshes[6], material);
                foreach (var (name, x, z) in new[] { ("Rueda_DD", FrontWheelX, -WheelZ), ("Rueda_DI", FrontWheelX, WheelZ), ("Rueda_TD", RearWheelX, -WheelZ), ("Rueda_TI", RearWheelX, WheelZ) })
                {
                    var w = Part(root.transform, name, new Vector3(x, WheelY, z), meshes[2], material);
                    w.localScale = Vector3.one * WheelScale;
                    // The wheel mesh faces +Z; the fire-side ones turn round. They all spin about their local Z.
                    if (z < 0f)
                        w.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }

                Colliders(root.transform);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                var triangles = 0;
                foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>())
                    triangles += filter.sharedMesh.triangles.Length / 3;
                Debug.Log($"[Caravana] Prefab built at {PrefabPath}: {triangles} triangles, 1 material.");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ---------------- colliders ----------------

        /// <summary>Top of the nose block (bumper and bull bar): flush with the cab hood, so the hood simply reaches the bull bar.</summary>
        public const float NoseTop = HeightsBlockoutBuilder.CabHood;
        /// <summary>Front face of the nose block in prefab space (the bull bar). The hood boost route starts here.</summary>
        public static float NoseFrontX => FaceX + 0.42f;

        /// <summary>The flat hood in prefab space, from the body sections that stay low (no higher than the cab hood
        /// design box): back = foot of the windshield, front = the face, top = the hood surface past the windshield foot.</summary>
        public static (float back, float front, float top) Hood
        {
            get
            {
                float back = float.PositiveInfinity, front = float.NegativeInfinity, top = float.NegativeInfinity;
                foreach (var s in BodySections)
                {
                    if (s.top > HeightsBlockoutBuilder.CabHood + 0.1f)
                        continue;
                    if (s.x < back)
                        back = s.x;
                    front = Mathf.Max(front, s.x);
                }

                foreach (var s in BodySections)
                    if (s.x > back && s.top <= HeightsBlockoutBuilder.CabHood + 0.1f)
                        top = Mathf.Max(top, s.top);
                return (back, front, top);
            }
        }

        /// <summary>Static boxes for the parts that stick out of the measured design colliders (which stay as they are): the
        /// off-road wheels and their flares, the bumpers, the spare wheel and the fold-out staircase. They live on a child that
        /// does not move (the wheels spin) and on the Environment layer, so players collide with them and the gnome NavMesh
        /// is baked around them. The front flares stop at the hood height so the hood stays reachable at 1.1 m.</summary>
        private static void Colliders(Transform root)
        {
            var group = new GameObject("Colisiones").transform;
            group.SetParent(root, false);
            var environment = LayerMask.NameToLayer("Environment");
            if (environment >= 0)
                group.gameObject.layer = environment;

            void Block(string name, float x0, float x1, float y0, float y1, float z0, float z1)
            {
                var go = new GameObject(name);
                go.transform.SetParent(group, false);
                go.layer = group.gameObject.layer;
                var box = go.AddComponent<BoxCollider>();
                box.center = new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f);
                box.size = new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0));
            }

            // Measured design boxes this has to meet: body side at |z| 1.15 (from 0.35 m up), cab side at |z| 0.95, hood 1.1.
            const float bodySide = 1.15f, cabSide = 0.95f, outer = 1.36f;
            var flare = WheelY + 0.18f;
            foreach (var side in new[] { -1f, 1f })
            {
                var tag = side < 0f ? "Fogata" : "Bosque";
                Block("RuedaDelantera_" + tag, FrontWheelX - flare, FaceX - 0.05f, 0f, HeightsBlockoutBuilder.CabHood, cabSide * side, outer * side);
                Block("RuedaTrasera_" + tag, RearWheelX - flare, RearWheelX + flare, 0f, WheelY + flare, bodySide * side, outer * side);
            }

            Block("Parachoques", FaceX - 0.05f, FaceX + 0.23f, 0f, 0.74f, -1.22f, 1.22f);
            Block("Defensa", FaceX - 0.05f, NoseFrontX, 0f, NoseTop, -0.6f, 0.6f);
            Block("ParachoquesTrasero", -2.82f, -2.6f, 0f, 0.86f, -bodySide, bodySide);
            Block("RuedaRepuesto", -2.82f, -2.6f, 0.86f, 1.78f, -0.46f, 0.46f);

            // Staircase: a solid block per tread down to the ground, so it climbs like stairs and nothing walks through it.
            for (var i = 0; i < 3; i++)
            {
                var top = BodyBottom - 0.1f - i * 0.22f + 0.0225f;
                Block("Peldano" + (i + 1), -0.02f, 0.62f, 0f, top, -bodySide, -1.24f - i * 0.12f - 0.08f);
            }
        }

        // ---------------- assets ----------------

        private static Material BuildMaterial()
        {
            var palette = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Caravana_Paleta" };
            for (var i = 0; i < 16; i++)
            {
                ColorUtility.TryParseHtmlString(Swatches[i], out var colour);
                for (var y = 0; y < 4; y++)
                for (var x = 0; x < 4; x++)
                    palette.SetPixel(i % 4 * 4 + x, i / 4 * 4 + y, colour);
            }

            palette.Apply(false, false);
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath) != null)
                AssetDatabase.DeleteAsset(PalettePath);
            AssetDatabase.CreateAsset(palette, PalettePath);

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("GnoMore/LigneClaire"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.shader = Shader.Find("GnoMore/LigneClaire");
            material.SetTexture("_BaseMap", palette);
            material.SetColor("_BaseColor", Color.white);
            // Neutral grey shadow (the forest's shadows are coloured: magenta, teal, lavender), and almost no ground gradient:
            // the forest's plants grow out of the ground, the camper's things are just set down on it.
            material.SetColor("_ShadowColor", new Color(0.6f, 0.6f, 0.62f));
            material.SetFloat("_GroundGradient", 0.08f);
            // Machined surfaces: almost no painted stains (they are projected in world space and would swim when animated).
            material.SetFloat("_MottleStrength", 0.025f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SaveMeshes(List<Mesh> meshes)
        {
            if (File.Exists(MeshPath))
                AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.CreateAsset(meshes[0], MeshPath);
            for (var i = 1; i < meshes.Count; i++)
                AssetDatabase.AddObjectToAsset(meshes[i], MeshPath);
            AssetDatabase.SaveAssets();
        }

        private static Transform Part(Transform parent, string name, Vector3 pivot, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pivot - ParentPivot(parent);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return go.transform;
        }

        // Pivots are given in prefab space; children are placed relative to their parent's own pivot.
        private static Vector3 ParentPivot(Transform parent)
        {
            var p = Vector3.zero;
            for (var t = parent; t != null && t.parent != null; t = t.parent)
                p += t.localPosition;
            return p;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ---------------- body ----------------

        // Cross sections along X: (x, bottom, top, half width, squareness). A slab: hard corners, body lifted to BodyBottom,
        // an upright windshield, then a flat, wide hood (top 1.1, as wide as the body) with a square nose.
        private static readonly (float x, float bottom, float top, float half, float n)[] BodySections =
        {
            (-2.64f, BodyBottom + 0.06f, 2.38f, 1.08f, 9f), (-2.61f, BodyBottom + 0.01f, 2.44f, 1.14f, 11f), (-2.52f, BodyBottom, 2.46f, 1.16f, 12f),
            (2.36f, BodyBottom, 2.46f, 1.16f, 12f), (2.48f, BodyBottom - 0.01f, 2.44f, 1.14f, 11f), (2.58f, BodyBottom - 0.02f, 2.38f, 1.12f, 10f),
            (2.76f, BodyBottom - 0.04f, 1.74f, 1.1f, 10f), (2.92f, BodyBottom - 0.04f, 1.16f, 1.1f, 12f), (3.02f, BodyBottom - 0.04f, 1.12f, 1.1f, 12f),
            (3.72f, BodyBottom - 0.04f, 1.11f, 1.1f, 12f), (3.88f, BodyBottom - 0.04f, 1.1f, 1.08f, 12f), (FaceX, BodyBottom - 0.02f, 1.07f, 1.04f, 10f),
        };

        // Gunmetal roof cap (two-tone luxury coach) ending in an aero visor over the cab. Its top is the 2.6 m roof.
        private static readonly (float x, float bottom, float top, float half, float n)[] RoofSections =
        {
            (-2.68f, 2.40f, 2.54f, 1.1f, 10f), (-2.64f, 2.36f, 2.60f, 1.19f, 12f), (2.42f, 2.36f, 2.60f, 1.2f, 12f),
            (2.66f, 2.34f, 2.58f, 1.16f, 12f), (2.86f, 2.33f, 2.5f, 1.1f, 10f), (2.96f, 2.35f, 2.45f, 1.0f, 10f),
        };

        private static void BodyShell(Kit k)
        {
            k.Colour = C.Body;
            Loft(k, BodySections, 24);
            k.Colour = C.Gunmetal;
            Loft(k, RoofSections, 24);
        }

        private static void Loft(Kit k, (float x, float bottom, float top, float half, float n)[] sections, int ring)
        {
            var centres = new List<Vector3>();
            var rings = new List<Vector2[]>();
            foreach (var s in sections)
            {
                var hh = (s.top - s.bottom) / 2f;
                centres.Add(new Vector3(s.x, s.bottom + hh, 0f));
                rings.Add(SuperRing(ring, s.half, hh, s.n));
            }

            k.Sweep(centres, Vector3.forward, Vector3.up, rings, false, true, true);
        }

        private static void BodyDetails(Kit k, Surface surface)
        {
            Undercarriage(k);
            Windshield(k, surface);
            Face(k);
            Mirrors(k);
            foreach (var side in new[] { -1f, 1f })
                Side(k, surface, side);
            Rear(k, surface);
            Fenders(k);
            Snorkel(k);
            Roof(k);
        }

        private static void Undercarriage(Kit k)
        {
            // The lift on show: a dark frame inset under the body, solid axles with fat differentials, a driveshaft and
            // orange coilovers between axle and body. Inset to the width of the solid "Bajos" design box.
            k.Colour = C.Tyre;
            foreach (var z in new[] { -0.45f, 0.45f })
                k.Box(new Vector3(0.65f, BodyBottom - 0.09f, z), new Vector3(5.9f, 0.18f, 0.16f), Quaternion.identity);
            foreach (var x in new[] { -2.3f, 0.7f, 2.3f })
                k.Box(new Vector3(x, BodyBottom - 0.09f, 0f), new Vector3(0.14f, 0.12f, 0.9f), Quaternion.identity);
            k.Colour = C.Rubber;
            k.Box(new Vector3(0.55f, BodyBottom - 0.3f, 0f), new Vector3(4.4f, 0.14f, 1.1f), Quaternion.identity);
            foreach (var x in new[] { FrontWheelX, RearWheelX })
            {
                k.Colour = C.Gunmetal;
                k.Capsule(new Vector3(x, WheelY, -WheelZ + 0.15f), new Vector3(x, WheelY, WheelZ - 0.15f), 0.065f, 8);
                k.SphereCap(new Vector3(x, WheelY, 0.18f), Vector3.forward, 0.17f, 175f, 10, 4);
                foreach (var z in new[] { -0.74f, 0.74f })
                {
                    k.Colour = C.Orange;
                    k.Coil(new Vector3(x, WheelY + 0.04f, z), BodyBottom - WheelY - 0.06f, 0.1f, 3f, 0.024f);
                    k.Colour = C.Chrome;
                    k.Capsule(new Vector3(x, WheelY + 0.02f, z), new Vector3(x, BodyBottom - 0.01f, z), 0.04f, 6);
                }
            }

            k.Colour = C.Steel;
            k.Capsule(new Vector3(RearWheelX + 0.15f, WheelY + 0.03f, 0.18f), new Vector3(FrontWheelX - 0.15f, WheelY + 0.08f, 0.18f), 0.045f, 6);
        }

        private static void Snorkel(Kit k)
        {
            // Raised air intake up the fire-side A-pillar: it is built to ford rivers and has never seen one.
            const float z = -1.2f;
            k.Colour = C.Graphite;
            k.Tube(new[] { new Vector3(3.25f, 1.2f, z + 0.04f), new Vector3(3.0f, 1.34f, z), new Vector3(2.86f, 1.66f, z), new Vector3(2.7f, 2.24f, z), new Vector3(2.72f, 2.36f, z) }, 0.06f, 8);
            k.Box(new Vector3(2.8f, 2.38f, z), new Vector3(0.24f, 0.14f, 0.16f), Quaternion.Euler(0f, 0f, -6f));
            k.Colour = C.Gunmetal;
            k.Box(new Vector3(2.925f, 2.385f, z), new Vector3(0.012f, 0.1f, 0.13f), Quaternion.Euler(0f, 0f, -6f));
        }

        private static void Windshield(Kit k, Surface surface)
        {
            var normal = new Vector3(1.19f, 0.34f, 0f).normalized;
            var up = new Vector3(-0.34f, 1.19f, 0f).normalized;
            var centre = new Vector3(2.76f, 1.76f, 0f);
            k.Colour = C.Gunmetal;
            k.Decal(surface, centre, Vector3.forward, up, normal, 1.86f, 1.12f, 8f, 0.012f);
            k.Colour = C.Tint;
            k.Decal(surface, centre, Vector3.forward, up, normal, 1.72f, 1.0f, 8f, 0.02f);
            // Hard, straight reflections: glass that keeps you out.
            k.Colour = C.Reflection;
            k.Decal(surface, centre + Vector3.forward * -0.45f, Rotate(Vector3.forward, normal, 35f), Rotate(up, normal, 35f), normal, 0.14f, 0.9f, 10f, 0.026f);
            k.Decal(surface, centre + Vector3.forward * -0.22f, Rotate(Vector3.forward, normal, 35f), Rotate(up, normal, 35f), normal, 0.05f, 0.7f, 10f, 0.026f);
            // Split windshield: a thick centre pillar, like an armoured truck.
            k.Colour = C.Gunmetal;
            k.Decal(surface, centre, Vector3.forward, up, normal, 0.09f, 1.1f, 10f, 0.03f);
            foreach (var z in new[] { -0.45f, 0.35f })
            {
                var a = surface.Project(new Vector3(2.9f, 1.3f, z), normal, 0.04f);
                var b = surface.Project(new Vector3(2.76f, 1.78f, z + 0.18f), normal, 0.04f);
                k.Tube(new[] { a, b }, 0.016f, 5);
            }
        }

        private static void Face(Kit k)
        {
            var forward = Vector3.right;
            const float grilleY = 0.92f;
            // Wide, short grille of thick vertical slots (an armoured face), a chrome badge with an orange core on top.
            k.Colour = C.Chrome;
            k.Decal(null, new Vector3(FaceX, grilleY, 0f), Vector3.forward, Vector3.up, forward, 1.2f, 0.3f, 10f, 0.02f);
            k.Colour = C.Gunmetal;
            k.Decal(null, new Vector3(FaceX, grilleY, 0f), Vector3.forward, Vector3.up, forward, 1.1f, 0.22f, 10f, 0.03f);
            k.Colour = C.Chrome;
            for (var i = 0; i < 9; i++)
            {
                var z = -0.48f + i * 0.12f;
                k.Capsule(new Vector3(FaceX + 0.05f, grilleY - 0.09f, z), new Vector3(FaceX + 0.05f, grilleY + 0.09f, z), 0.024f, 5);
            }

            k.Decal(null, new Vector3(FaceX + 0.04f, 1.0f, 0f), Rotate(Vector3.forward, forward, 45f), Rotate(Vector3.up, forward, 45f), forward, 0.11f, 0.11f, 10f, 0.03f);
            k.Colour = C.Orange;
            k.Decal(null, new Vector3(FaceX + 0.045f, 1.0f, 0f), Rotate(Vector3.forward, forward, 45f), Rotate(Vector3.up, forward, 45f), forward, 0.05f, 0.05f, 10f, 0.032f);

            // Headlights: narrow LED slits at the grille ends, angled down toward it, a permanent scowl.
            foreach (var side in new[] { -1f, 1f })
            {
                var centre = new Vector3(FaceX, grilleY + 0.02f, 0.8f * side);
                var angle = -14f * side;
                var r = Rotate(Vector3.forward, forward, angle);
                var u = Rotate(Vector3.up, forward, angle);
                k.Colour = C.Gunmetal;
                k.Decal(null, centre, r, u, forward, 0.4f, 0.15f, 8f, 0.025f);
                k.Colour = C.Reflection;
                k.Decal(null, centre - u * 0.015f, r, u, forward, 0.33f, 0.08f, 8f, 0.035f);
                k.Colour = C.Led;
                k.Decal(null, centre + u * 0.045f, r, u, forward, 0.35f, 0.025f, 10f, 0.04f);
                k.Colour = C.Amber;
                k.Decal(null, centre + r * (0.22f * side) - u * 0.01f, r, u, forward, 0.07f, 0.06f, 6f, 0.03f);
            }

            // Steel bumper wider than the body, a winch, orange tow hooks and a chrome bull bar nobody needs in a forest.
            const float bumperY = 0.6f;
            k.Colour = C.Gunmetal;
            k.Box(new Vector3(FaceX + 0.1f, bumperY, 0f), new Vector3(0.26f, 0.28f, 2.44f), Quaternion.identity);
            k.Colour = C.Graphite;
            k.Box(new Vector3(FaceX + 0.1f, bumperY - 0.17f, 0f), new Vector3(0.2f, 0.06f, 1.6f), Quaternion.identity);
            var front = FaceX + 0.23f;
            k.Colour = C.Steel;
            k.Box(new Vector3(front + 0.05f, bumperY + 0.07f, 0f), new Vector3(0.12f, 0.14f, 0.7f), Quaternion.identity);
            k.Colour = C.Graphite;
            k.Capsule(new Vector3(front + 0.12f, bumperY + 0.07f, -0.28f), new Vector3(front + 0.12f, bumperY + 0.07f, 0.28f), 0.055f, 8);
            k.Colour = C.Chrome;
            k.Tube(new[] { new Vector3(front + 0.16f, bumperY + 0.04f, 0f), new Vector3(front + 0.2f, bumperY - 0.06f, 0f), new Vector3(front + 0.17f, bumperY - 0.12f, 0f) }, 0.018f, 5);
            k.Colour = C.Orange;
            foreach (var z in new[] { -0.82f, 0.82f })
                k.Tube(new[] { new Vector3(front - 0.02f, bumperY + 0.02f, z), new Vector3(front + 0.1f, bumperY + 0.02f, z), new Vector3(front + 0.15f, bumperY - 0.05f, z), new Vector3(front + 0.1f, bumperY - 0.12f, z), new Vector3(front - 0.02f, bumperY - 0.12f, z) }, 0.03f, 6);
            // Plate under the winch, fog lamps at the bumper ends.
            k.Colour = C.Body;
            k.Decal(null, new Vector3(front, bumperY - 0.08f, 0f), Vector3.forward, Vector3.up, forward, 0.34f, 0.1f, 8f, 0.005f);
            k.Colour = C.Amber;
            foreach (var z in new[] { -1.08f, 1.08f })
                k.SphereCap(new Vector3(front - 0.02f, bumperY, z), Vector3.right, 0.08f, 70f, 8, 2);

            k.Colour = C.Chrome;
            var bx = FaceX + 0.36f;
            foreach (var z in new[] { -0.56f, 0.56f })
                k.Tube(new[] { new Vector3(bx - 0.14f, bumperY + 0.12f, z), new Vector3(bx, bumperY + 0.16f, z), new Vector3(bx, 1.02f, z), new Vector3(bx - 0.08f, 1.1f, z * 0.85f) }, 0.04f, 6);
            k.Capsule(new Vector3(bx - 0.08f, 1.1f, -0.48f), new Vector3(bx - 0.08f, 1.1f, 0.48f), 0.04f, 6);
            k.Capsule(new Vector3(bx, 0.9f, -0.56f), new Vector3(bx, 0.9f, 0.56f), 0.032f, 6);
        }

        private static void Mirrors(Kit k)
        {
            foreach (var side in new[] { -1f, 1f })
            {
                var root = new Vector3(2.66f, 1.5f, 1.06f * side);
                var tip = new Vector3(2.74f, 1.52f, 1.34f * side);
                k.Colour = C.Gunmetal;
                k.Tube(new[] { root, tip }, 0.025f, 5);
                // Square tech mirrors with an orange indicator strip.
                k.Box(tip + new Vector3(0f, 0.08f, 0.08f * side), new Vector3(0.1f, 0.26f, 0.24f), Quaternion.identity);
                k.Colour = C.Orange;
                k.Box(tip + new Vector3(0.052f, 0.03f, 0.08f * side), new Vector3(0.01f, 0.03f, 0.2f), Quaternion.identity);
                k.Colour = C.Reflection;
                k.Decal(null, tip + new Vector3(-0.05f, 0.08f, 0.08f * side), Vector3.forward, Vector3.up, Vector3.left, 0.2f, 0.22f, 8f, 0.006f);
            }
        }

        private static float GraphicY(float x) => 1.36f - 0.1f * Mathf.InverseLerp(-2.5f, 2.5f, x);

        private const float SkirtY = BodyBottom + 0.12f, WindowY = 1.88f, WindowH = 0.34f, HatchY = 1.12f;

        private static void Side(Kit k, Surface surface, float side)
        {
            var normal = new Vector3(0f, 0f, side);
            var z = 1.2f * side;
            var right = new Vector3(-side, 0f, 0f);
            // Two-tone: gunmetal skirt, a raked gunmetal band with the camper's orange pinstripe (speed and money).
            k.Colour = C.Gunmetal;
            k.Strip(surface, normal, -2.56f, 2.5f, _ => SkirtY, _ => 0.2f, z, 10, 0.008f);
            k.Strip(surface, normal, -2.56f, 2.5f, GraphicY, _ => 0.1f, z, 10, 0.008f);
            k.Colour = C.Orange;
            k.Strip(surface, normal, -2.56f, 2.5f, x => GraphicY(x) + 0.09f, _ => 0.03f, z, 10, 0.008f);

            // Driver's window in the cab, open (a dark hole): the old man leans out of it.
            k.Colour = C.Gunmetal;
            k.Decal(surface, new Vector3(2.25f, 1.78f, z), right, Vector3.up, normal, 0.6f, 0.52f, 8f, 0.012f);
            k.Colour = C.Tyre;
            k.Decal(surface, new Vector3(2.25f, 1.78f, z), right, Vector3.up, normal, 0.52f, 0.44f, 8f, 0.02f);

            // Tubular rock slider between the wheels, on the line of the design collider's side.
            k.Colour = C.Gunmetal;
            var slider = new Vector3(0f, BodyBottom - 0.2f, 1.13f * side);
            k.Capsule(slider + Vector3.right * -0.92f, slider + Vector3.right * 2.36f, 0.055f, 8);
            foreach (var x in new[] { -0.7f, 0.95f, 2.15f })
                k.Box(new Vector3(x, BodyBottom - 0.16f, 0.95f * side), new Vector3(0.08f, 0.07f, 0.36f), Quaternion.identity);

            if (side < 0f)
            {
                // Fire side: slit window band split by the door, utility hatches, hook-up cable, electric staircase.
                Glass(k, surface, new Vector3(-1.3f, WindowY, z), right, normal, 2.0f, WindowH);
                Glass(k, surface, new Vector3(1.5f, WindowY, z), right, normal, 1.36f, WindowH);
                Hatch(k, surface, new Vector3(1.75f, HatchY, z), right, normal, 0.8f, 0.3f);
                // Hook-up panel: socket and an orange cable trailing over the grass (power for the camper's gadgets).
                k.Colour = C.Graphite;
                k.Decal(surface, new Vector3(-0.6f, HatchY, z), right, Vector3.up, normal, 0.22f, 0.22f, 8f, 0.015f);
                // The cable and the staircase are their own part ("EscaleraYCable"): deployed when parked, stowed when driving.
                var parked = k;
                k = _parked;
                k.Colour = C.Orange;
                var plug = surface.Project(new Vector3(-0.6f, HatchY, z), normal, 0.05f);
                k.Tube(new[] { plug, plug + new Vector3(0.02f, -0.3f, -0.1f), new Vector3(-0.54f, 0.45f, -1.42f), new Vector3(-0.62f, 0.03f, -1.56f), new Vector3(-0.3f, 0.03f, -1.98f), new Vector3(0.5f, 0.03f, -2.25f) }, 0.02f, 5);
                // The van is so high it needs a fold-out staircase: three gunmetal treads with LED nosing on steel stringers.
                for (var i = 0; i < 3; i++)
                {
                    var tread = new Vector3(0.3f, BodyBottom - 0.1f - i * 0.22f, -1.24f - i * 0.12f);
                    k.Colour = C.Gunmetal;
                    k.Box(tread, new Vector3(0.62f, 0.045f, 0.16f), Quaternion.identity);
                    k.Colour = C.Led;
                    k.Box(tread + new Vector3(0f, 0f, -0.085f), new Vector3(0.56f, 0.018f, 0.01f), Quaternion.identity);
                }

                k.Colour = C.Steel;
                foreach (var x in new[] { -0.02f, 0.62f })
                    k.Tube(new[] { new Vector3(x, BodyBottom - 0.04f, -1.16f), new Vector3(x, BodyBottom - 0.6f, -1.52f) }, 0.018f, 5);
                k = parked;
            }
            else
            {
                Glass(k, surface, new Vector3(-0.05f, WindowY, z), right, normal, 4.3f, WindowH);
                // Pillars dividing the band like a coach.
                k.Colour = C.Gunmetal;
                foreach (var x in new[] { -0.95f, 0.85f })
                    k.Decal(surface, new Vector3(x, WindowY, z), right, Vector3.up, normal, 0.08f, WindowH + 0.02f, 10f, 0.028f);
                Hatch(k, surface, new Vector3(-0.3f, HatchY, z), right, normal, 0.9f, 0.3f);
                Hatch(k, surface, new Vector3(1.2f, HatchY, z), right, normal, 0.6f, 0.3f);
            }
        }

        private static void Glass(Kit k, Surface surface, Vector3 centre, Vector3 right, Vector3 normal, float w, float h)
        {
            k.Colour = C.Gunmetal;
            k.Decal(surface, centre, right, Vector3.up, normal, w + 0.1f, h + 0.1f, 10f, 0.012f);
            k.Colour = C.Tint;
            k.Decal(surface, centre, right, Vector3.up, normal, w, h, 10f, 0.02f);
            k.Colour = C.Reflection;
            var r = Rotate(right, normal, 35f);
            var u = Rotate(Vector3.up, normal, 35f);
            k.Decal(surface, centre - right * (w * 0.25f), r, u, normal, 0.09f, h * 0.9f, 10f, 0.026f);
            k.Decal(surface, centre - right * (w * 0.25f - 0.13f), r, u, normal, 0.035f, h * 0.7f, 10f, 0.026f);
        }

        private static void Hatch(Kit k, Surface surface, Vector3 centre, Vector3 right, Vector3 normal, float w, float h)
        {
            k.Colour = C.Steel;
            k.Decal(surface, centre, right, Vector3.up, normal, w, h, 10f, 0.012f);
            k.Colour = C.Body;
            k.Decal(surface, centre, right, Vector3.up, normal, w - 0.04f, h - 0.04f, 10f, 0.016f);
            k.Colour = C.Graphite;
            k.Decal(surface, centre + Vector3.up * (h * 0.25f), right, Vector3.up, normal, 0.14f, 0.035f, 10f, 0.024f);
        }

        private static void Rear(Kit k, Surface surface)
        {
            var normal = Vector3.left;
            var right = Vector3.back;
            k.Colour = C.Gunmetal;
            k.Decal(surface, new Vector3(-2.6f, 1.98f, 0f), right, Vector3.up, normal, 1.6f, 0.44f, 10f, 0.012f);
            k.Colour = C.Tint;
            k.Decal(surface, new Vector3(-2.6f, 1.98f, 0f), right, Vector3.up, normal, 1.5f, 0.34f, 10f, 0.02f);
            // Vertical LED tail lights.
            k.Colour = C.Tail;
            foreach (var z in new[] { -0.92f, 0.92f })
                k.Decal(surface, new Vector3(-2.6f, 1.36f, z), right, Vector3.up, normal, 0.1f, 0.5f, 10f, 0.02f);
            // Hard spare-wheel cover as big as the off-road wheels, with an orange ring.
            const float spareY = 1.32f;
            k.Colour = C.Gunmetal;
            k.Decal(surface, new Vector3(-2.6f, spareY, 0f), right, Vector3.up, normal, 0.88f, 0.88f, 2f, 0.18f);
            k.Colour = C.Orange;
            k.Ring(surface.Project(new Vector3(-2.6f, spareY, 0f), normal, 0.19f), normal, 0.34f, 0.02f, 16, 4);
            k.Colour = C.Chrome;
            k.Decal(surface, new Vector3(-2.6f, spareY, 0f), right, Vector3.up, normal, 0.18f, 0.18f, 2f, 0.2f);
            // Heavy bumper with a tow hitch, twin big-bore chrome exhausts and the soot they leave: the van pollutes the clearing.
            const float bumperY = 0.72f;
            k.Colour = C.Gunmetal;
            k.Box(new Vector3(-2.7f, bumperY, 0f), new Vector3(0.2f, 0.24f, 2.3f), Quaternion.identity);
            k.Box(new Vector3(-2.88f, bumperY - 0.08f, 0f), new Vector3(0.24f, 0.1f, 0.1f), Quaternion.identity);
            k.Colour = C.Chrome;
            k.SphereCap(new Vector3(-2.98f, bumperY - 0.01f, 0f), Vector3.up, 0.05f, 175f, 8, 3);
            k.Colour = C.Soot;
            k.Decal(surface, new Vector3(-2.6f, 0.98f, 0.62f), right, Vector3.up, normal, 0.6f, 0.26f, 2.2f, 0.01f);
            k.Decal(surface, new Vector3(-2.6f, 1.14f, 0.74f), right, Vector3.up, normal, 0.28f, 0.18f, 2.2f, 0.012f);
            foreach (var z in new[] { 0.5f, 0.74f })
            {
                k.Colour = C.Chrome;
                k.Tube(new[] { new Vector3(-2.2f, 0.52f, z), new Vector3(-2.94f, 0.52f, z) }, 0.065f, 8);
                k.Colour = C.Soot;
                k.Decal(null, new Vector3(-2.94f, 0.52f, z), Vector3.back, Vector3.up, Vector3.left, 0.1f, 0.1f, 2f, 0.002f);
            }
        }

        private static void Fenders(Kit k)
        {
            // Slab fender flares that stick out past the body like shoulders, a dark well behind the tyre (the arch cut-out)
            // and rubber mud flaps behind the rear wheels.
            foreach (var side in new[] { -1f, 1f })
            {
                foreach (var (x, bodyHalf) in new[] { (FrontWheelX, 1.1f), (RearWheelX, 1.16f) })
                {
                    k.Colour = C.Tyre;
                    k.Arch(new Vector3(x, WheelY, (bodyHalf + 0.005f) * side), WheelY + 0.05f, 0.05f, 0.03f, 14f, 166f, 10);
                    k.Colour = C.Graphite;
                    k.Arch(new Vector3(x, WheelY, 1.13f * side), WheelY + 0.11f, 0.07f, 0.2f, 0f, 180f, 12);
                }

                k.Colour = C.Rubber;
                k.Box(new Vector3(RearWheelX - WheelY - 0.1f, 0.46f, 1.12f * side), new Vector3(0.03f, 0.5f, 0.38f), Quaternion.identity);
            }
        }

        private static void Roof(Kit k)
        {
            // Low-profile roof gear (it must not trip the players who walk up here): solar panels and an AC unit.
            const float top = 2.6f;
            foreach (var x in new[] { -0.55f, 0.85f })
            {
                k.Colour = C.Steel;
                k.Box(new Vector3(x, top + 0.02f, -0.2f), new Vector3(1.3f, 0.04f, 1.55f), Quaternion.identity);
                k.Colour = C.Solar;
                k.Box(new Vector3(x, top + 0.03f, -0.2f), new Vector3(1.22f, 0.04f, 1.47f), Quaternion.identity);
                k.Colour = C.SolarLine;
                for (var i = 1; i < 4; i++)
                    k.Box(new Vector3(x - 0.61f + i * 0.305f, top + 0.052f, -0.2f), new Vector3(0.012f, 0.005f, 1.45f), Quaternion.identity);
                k.Box(new Vector3(x, top + 0.052f, -0.2f), new Vector3(1.2f, 0.005f, 0.012f), Quaternion.identity);
            }

            k.Colour = C.Body;
            k.Box(new Vector3(2.0f, top + 0.07f, 0.35f), new Vector3(0.62f, 0.14f, 0.7f), Quaternion.identity);
            k.Colour = C.Graphite;
            for (var i = 0; i < 5; i++)
                k.Box(new Vector3(1.78f + i * 0.11f, top + 0.142f, 0.35f), new Vector3(0.05f, 0.006f, 0.56f), Quaternion.identity);
            // LED light bar on the visor.
            k.Colour = C.Gunmetal;
            k.Box(new Vector3(2.8f, top - 0.02f, 0f), new Vector3(0.1f, 0.1f, 1.3f), Quaternion.Euler(0f, 0f, -8f));
            k.Colour = C.Led;
            k.Box(new Vector3(2.856f, top - 0.025f, 0f), new Vector3(0.01f, 0.05f, 1.2f), Quaternion.Euler(0f, 0f, -8f));
            // Row of amber cab marker lights under the visor, like a big truck that wants everyone to know it is there.
            k.Colour = C.Amber;
            for (var i = 0; i < 5; i++)
                k.SphereCap(new Vector3(2.96f, 2.37f, -0.44f + i * 0.22f), Vector3.right, 0.035f, 70f, 6, 1);
        }

        // ---------------- moving parts ----------------

        private static void Door(Kit k, Surface surface)
        {
            // Short and high, like a truck door: it starts above the staircase and stops under the awning cassette.
            var normal = Vector3.back;
            var right = Vector3.right;
            var z = -1.2f;
            const float centreY = 1.43f, height = 1.04f;
            k.Colour = C.Steel;
            k.Decal(surface, new Vector3(0.3f, centreY, z), right, Vector3.up, normal, 0.76f, height + 0.06f, 10f, 0.03f);
            k.Colour = C.Body;
            k.Decal(surface, new Vector3(0.3f, centreY, z), right, Vector3.up, normal, 0.7f, height, 10f, 0.036f);
            k.Colour = C.Gunmetal;
            k.Strip(surface, normal, -0.03f, 0.63f, _ => SkirtY, _ => 0.2f, z, 2, 0.04f);
            k.Strip(surface, normal, -0.03f, 0.63f, GraphicY, _ => 0.1f, z, 2, 0.04f);
            k.Colour = C.Orange;
            k.Strip(surface, normal, -0.03f, 0.63f, x => GraphicY(x) + 0.09f, _ => 0.03f, z, 2, 0.04f);
            k.Colour = C.Tint;
            k.Decal(surface, new Vector3(0.3f, WindowY - 0.1f, z), right, Vector3.up, normal, 0.46f, WindowH - 0.04f, 10f, 0.044f);
            // Chrome handle and a keypad with a cyan LED: you need a code to get into your forest house.
            k.Colour = C.Chrome;
            k.Box(surface.Project(new Vector3(0.57f, 1.2f, z), normal, 0.06f), new Vector3(0.04f, 0.2f, 0.04f), Quaternion.identity);
            k.Colour = C.Graphite;
            k.Decal(surface, new Vector3(0.57f, 1.52f, z), right, Vector3.up, normal, 0.09f, 0.13f, 10f, 0.045f);
            k.Colour = C.Led;
            k.Decal(surface, new Vector3(0.57f, 1.56f, z), right, Vector3.up, normal, 0.03f, 0.02f, 10f, 0.05f);
        }

        private static void Wheel(Kit k)
        {
            // Balloon off-road tyre with chunky alternating lugs, a deep steel dish behind a gunmetal beadlock ring with
            // chrome bolts, five gunmetal nuts (they show the spin) and a chrome hub.
            k.Colour = C.Tyre;
            const int around = 28;
            var centres = new List<Vector3>();
            var rights = new List<Vector3>();
            var ring = SuperRing(12, 0.1f, 0.16f, 4f);
            var rings = new List<Vector2[]>();
            for (var i = 0; i < around; i++)
            {
                var a = i * Mathf.PI * 2f / around;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                centres.Add(dir * 0.3f);
                rights.Add(dir);
                rings.Add(ring);
            }

            k.Sweep(centres, rights, Vector3.forward, rings, true, false, false);
            const int lugs = 18;
            for (var i = 0; i < lugs; i++)
            {
                var a = (i + 0.5f) * Mathf.PI * 2f / lugs;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var z = i % 2 == 0 ? 0.06f : -0.06f;
                k.Box(dir * 0.39f + new Vector3(0f, 0f, z), new Vector3(0.08f, 0.05f, 0.15f), Quaternion.LookRotation(Vector3.forward, dir));
                // Shoulder block running down the sidewall on the lug's side.
                k.Box(dir * 0.36f + new Vector3(0f, 0f, z * 2.45f), new Vector3(0.07f, 0.08f, 0.04f), Quaternion.LookRotation(Vector3.forward, dir));
            }

            k.Colour = C.Steel;
            k.SphereCap(new Vector3(0f, 0f, -0.2f), Vector3.forward, 0.31f, 40f, 20, 4);
            k.Colour = C.Gunmetal;
            k.Ring(new Vector3(0f, 0f, 0.13f), Vector3.forward, 0.215f, 0.025f, 16, 4);
            for (var i = 0; i < 5; i++)
            {
                var a = i * Mathf.PI * 2f / 5f + 0.3f;
                k.SphereCap(new Vector3(Mathf.Cos(a) * 0.1f, Mathf.Sin(a) * 0.1f, 0.08f), Vector3.forward, 0.035f, 75f, 12, 3);
            }

            k.Colour = C.Chrome;
            for (var i = 0; i < 10; i++)
            {
                var a = i * Mathf.PI * 2f / 10f;
                k.SphereCap(new Vector3(Mathf.Cos(a) * 0.215f, Mathf.Sin(a) * 0.215f, 0.15f), Vector3.forward, 0.018f, 75f, 12, 3);
            }

            k.SphereCap(new Vector3(0f, 0f, 0.09f), Vector3.forward, 0.05f, 75f, 14, 4);
        }

        private static void Dish(Kit k)
        {
            // Satellite dish on a mast: the city's signal in the middle of the forest. Pivot at the base, so it can turn
            // around searching for coverage.
            var b = DishPivot;
            k.Colour = C.Gunmetal;
            k.Box(b + new Vector3(0f, 0.03f, 0f), new Vector3(0.2f, 0.06f, 0.2f), Quaternion.identity);
            k.Tube(new[] { b + Vector3.up * 0.05f, b + Vector3.up * 0.34f }, 0.025f, 6);
            var facing = new Vector3(0.55f, 0.75f, -0.35f).normalized;
            var centre = b + Vector3.up * 0.38f;
            // Concave white face and a graphite back, as two caps of nearly the same sphere.
            k.Colour = C.Body;
            k.SphereCap(centre - facing * 0.32f, facing, 0.32f, 38f, 14, 2, true);
            k.Colour = C.Graphite;
            k.SphereCap(centre - facing * 0.325f, facing, 0.325f, 38f, 14, 2);
            // Feed arm and LNB.
            k.Colour = C.Gunmetal;
            var lnb = centre + facing * 0.26f;
            k.Tube(new[] { centre - facing * 0.12f, lnb }, 0.012f, 5);
            k.Colour = C.Orange;
            k.Box(lnb, new Vector3(0.05f, 0.05f, 0.05f), Quaternion.LookRotation(facing));
        }

        private static void Awning(Kit k)
        {
            // Electric cassette awning: flat steel fabric with an orange piping, gunmetal cassette and front bar, LED strip
            // underneath. Its top is the walkable 2.0 m awning.
            const float depth = 1.68f;
            var tilt = Quaternion.Euler(-1.7f, 0f, 0f);
            k.Colour = C.Steel;
            k.Box(new Vector3(0f, 2.0f, -1.17f - depth / 2f), new Vector3(4.0f, 0.035f, depth), tilt);
            k.Colour = C.Orange;
            k.Box(new Vector3(0f, 1.985f, -1.17f - depth + 0.08f), new Vector3(4.01f, 0.03f, 0.04f), tilt);
            k.Colour = C.Gunmetal;
            k.Capsule(new Vector3(-2.08f, 2.07f, -1.25f), new Vector3(2.08f, 2.07f, -1.25f), 0.08f, 8);
            k.Box(new Vector3(0f, 1.95f, -1.17f - depth), new Vector3(4.08f, 0.09f, 0.06f), Quaternion.identity);
            k.Colour = C.Led;
            k.Box(new Vector3(0f, 1.9f, -1.17f - depth + 0.01f), new Vector3(3.9f, 0.012f, 0.025f), Quaternion.identity);
        }

        private static void AwningPoles(Kit k)
        {
            foreach (var x in new[] { -1.9f, 1.9f })
            {
                k.Colour = C.Steel;
                k.Tube(new[] { new Vector3(x, 0.02f, -2.8f), new Vector3(x, 1.92f, -2.8f) }, 0.022f, 6);
                k.Colour = C.Gunmetal;
                k.Box(new Vector3(x, 0.015f, -2.8f), new Vector3(0.16f, 0.03f, 0.16f), Quaternion.identity);
            }
        }

        // ---------------- helpers ----------------

        private static float Se(float c, float n) => Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / n);

        internal static Vector2[] SuperRing(int count, float halfWidth, float halfHeight, float n)
        {
            var ring = new Vector2[count];
            for (var i = 0; i < count; i++)
            {
                var a = (i + 0.5f) * Mathf.PI * 2f / count;
                ring[i] = new Vector2(Se(Mathf.Cos(a), n) * halfWidth, Se(Mathf.Sin(a), n) * halfHeight);
            }

            return ring;
        }

        /// <summary>Rotates a panel axis in the plane whose normal is given (the second axis turns with the first).</summary>
        internal static Vector3 Rotate(Vector3 axis, Vector3 normal, float degrees) => Quaternion.AngleAxis(degrees, normal) * axis;

        // ---------------- surface projection ----------------

        /// <summary>Triangles of the body shell, so decals can be laid on its curved skin.</summary>
        internal sealed class Surface
        {
            private readonly Vector3[] _v;
            private readonly int[] _t;

            public Surface(Kit body)
            {
                _v = body.Positions.ToArray();
                _t = body.Triangles.ToArray();
            }

            /// <summary>The point moved along -normal onto the shell, then lifted by offset. Unchanged if nothing is hit.</summary>
            public Vector3 Project(Vector3 p, Vector3 normal, float offset)
            {
                var origin = p + normal * 0.6f;
                var dir = -normal;
                var best = float.MaxValue;
                for (var i = 0; i < _t.Length; i += 3)
                {
                    if (Ray(origin, dir, _v[_t[i]], _v[_t[i + 1]], _v[_t[i + 2]], out var t) && t < best)
                        best = t;
                }

                return best < float.MaxValue && best < 1.4f ? origin + dir * best + normal * offset : p + normal * offset;
            }

            private static bool Ray(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
            {
                t = 0f;
                var e1 = b - a;
                var e2 = c - a;
                var p = Vector3.Cross(d, e2);
                var det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-7f)
                    return false;
                var inv = 1f / det;
                var s = o - a;
                var u = Vector3.Dot(s, p) * inv;
                if (u < 0f || u > 1f)
                    return false;
                var q = Vector3.Cross(s, e1);
                var v = Vector3.Dot(d, q) * inv;
                if (v < 0f || u + v > 1f)
                    return false;
                t = Vector3.Dot(e2, q) * inv;
                return t > 0f;
            }
        }

        // ---------------- mesh kit ----------------

        /// <summary>Accumulates palette-coloured geometry. Every face is wound from an outward hint, so no winding bookkeeping.</summary>
        internal sealed class Kit
        {
            public readonly List<Vector3> Positions = new();
            public readonly List<int> Triangles = new();
            private readonly List<Vector2> _uv = new();
            public Matrix4x4 M = Matrix4x4.identity;
            public C Colour;

            private int Vert(Vector3 local)
            {
                Positions.Add(M.MultiplyPoint3x4(local));
                var i = (int)Colour;
                _uv.Add(new Vector2((i % 4 + 0.5f) / 4f, (i / 4 + 0.5f) / 4f));
                return Positions.Count - 1;
            }

            /// <summary>One flat triangle panel (faceted on purpose: vertices are not shared, so it shades flat).</summary>
            public void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 outward) => Tri(Vert(a), Vert(b), Vert(c), outward);

            private void Tri(int a, int b, int c, Vector3 hint)
            {
                var n = Vector3.Cross(Positions[b] - Positions[a], Positions[c] - Positions[a]);
                if (Vector3.Dot(n, M.MultiplyVector(hint)) < 0f)
                    (b, c) = (c, b);
                Triangles.Add(a);
                Triangles.Add(b);
                Triangles.Add(c);
            }

            private void Quad(int a, int b, int c, int d, Vector3 hint)
            {
                Tri(a, b, c, hint);
                Tri(a, c, d, hint);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(Positions);
                mesh.SetUVs(0, _uv);
                mesh.SetTriangles(Triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                mesh.Optimize();
                mesh.UploadMeshData(false);
                return mesh;
            }

            /// <summary>Rings swept along a path. Ring x goes along "right", y along "up".</summary>
            public void Sweep(IList<Vector3> centres, Vector3 right, Vector3 up, IList<Vector2[]> rings, bool closed, bool capStart, bool capEnd)
            {
                var rights = new List<Vector3>();
                for (var i = 0; i < centres.Count; i++)
                    rights.Add(right);
                Sweep(centres, rights, up, rings, closed, capStart, capEnd);
            }

            public void Sweep(IList<Vector3> centres, IList<Vector3> rights, Vector3 up, IList<Vector2[]> rings, bool closed, bool capStart, bool capEnd)
            {
                var ups = new List<Vector3>();
                for (var i = 0; i < centres.Count; i++)
                    ups.Add(up);
                Sweep(centres, rights, ups, rings, closed, capStart, capEnd);
            }

            public void Sweep(IList<Vector3> centres, IList<Vector3> rights, IList<Vector3> ups, IList<Vector2[]> rings, bool closed, bool capStart, bool capEnd)
            {
                var count = centres.Count;
                var n = rings[0].Length;
                var index = new int[count, n];
                var local = new Vector3[count, n];
                for (var i = 0; i < count; i++)
                for (var j = 0; j < n; j++)
                {
                    local[i, j] = centres[i] + rights[i] * rings[i][j].x + ups[i] * rings[i][j].y;
                    index[i, j] = Vert(local[i, j]);
                }

                var segments = closed ? count : count - 1;
                for (var i = 0; i < segments; i++)
                {
                    var i2 = (i + 1) % count;
                    for (var j = 0; j < n; j++)
                    {
                        var j2 = (j + 1) % n;
                        var hint = (local[i, j] + local[i2, j2]) * 0.5f - (centres[i] + centres[i2]) * 0.5f;
                        Quad(index[i, j], index[i2, j], index[i2, j2], index[i, j2], hint);
                    }
                }

                if (capStart)
                    Cap(centres[0], rings[0], rights[0], ups[0], centres[0] - centres[1]);
                if (capEnd)
                    Cap(centres[count - 1], rings[count - 1], rights[count - 1], ups[count - 1], centres[count - 1] - centres[count - 2]);
            }

            private void Cap(Vector3 centre, Vector2[] ring, Vector3 right, Vector3 up, Vector3 outward)
            {
                var c = Vert(centre);
                var first = Positions.Count;
                foreach (var p in ring)
                    Vert(centre + right * p.x + up * p.y);
                for (var j = 0; j < ring.Length; j++)
                    Tri(c, first + j, first + (j + 1) % ring.Length, outward);
            }

            public void Tube(IList<Vector3> path, float radius, int sides)
            {
                var rights = new List<Vector3>();
                var ups = new List<Vector3>();
                var rings = new List<Vector2[]>();
                var ring = SuperRing(sides, radius, radius, 2f);
                for (var i = 0; i < path.Count; i++)
                {
                    var tangent = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                    var r = Vector3.Cross(tangent, Mathf.Abs(tangent.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                    rights.Add(r);
                    ups.Add(Vector3.Cross(r, tangent));
                    rings.Add(ring);
                }

                Sweep(path, rights, ups, rings, false, true, true);
            }

            /// <summary>Vertical helical spring rising from base (suspension coilovers).</summary>
            public void Coil(Vector3 basePoint, float height, float radius, float turns, float wire)
            {
                var steps = Mathf.CeilToInt(turns * 8f);
                var path = new List<Vector3>(steps + 1);
                for (var i = 0; i <= steps; i++)
                {
                    var t = i / (float)steps;
                    var a = t * turns * Mathf.PI * 2f;
                    path.Add(basePoint + new Vector3(Mathf.Cos(a) * radius, t * height, Mathf.Sin(a) * radius));
                }

                Tube(path, wire, 5);
            }

            public void Capsule(Vector3 a, Vector3 b, float radius, int sides)
            {
                // A tube whose end rings shrink along a quarter circle: rounded ends with tiny caps.
                var axis = (b - a).normalized;
                var path = new List<Vector3>();
                var radii = new List<float>();
                for (var i = 1; i <= 4; i++)
                {
                    var phi = i / 4f * Mathf.PI / 2f;
                    path.Add(a + axis * (radius * (1f - Mathf.Cos(phi))));
                    radii.Add(radius * Mathf.Sin(phi));
                }

                for (var i = 4; i >= 1; i--)
                {
                    var phi = i / 4f * Mathf.PI / 2f;
                    path.Add(b - axis * (radius * (1f - Mathf.Cos(phi))));
                    radii.Add(radius * Mathf.Sin(phi));
                }

                var r = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                var u = Vector3.Cross(r, axis);
                var rings = new List<Vector2[]>();
                var rights = new List<Vector3>();
                var ups = new List<Vector3>();
                foreach (var radiusAt in radii)
                {
                    rings.Add(SuperRing(sides, radiusAt, radiusAt, 2f));
                    rights.Add(r);
                    ups.Add(u);
                }

                Sweep(path, rights, ups, rings, false, true, true);
            }

            /// <summary>A torus-like ring lying on a face (headlight bezels, exhaust lip).</summary>
            public void Ring(Vector3 centre, Vector3 normal, float radius, float thickness, int around, int sides)
            {
                var a = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                var b = Vector3.Cross(normal, a);
                var centres = new List<Vector3>();
                var rights = new List<Vector3>();
                var ups = new List<Vector3>();
                var rings = new List<Vector2[]>();
                var ring = SuperRing(sides, thickness, thickness, 2f);
                for (var i = 0; i < around; i++)
                {
                    var t = i * Mathf.PI * 2f / around;
                    var dir = a * Mathf.Cos(t) + b * Mathf.Sin(t);
                    centres.Add(centre + dir * radius);
                    rights.Add(dir);
                    ups.Add(normal);
                    rings.Add(ring);
                }

                Sweep(centres, rights, ups, rings, true, false, false);
            }

            /// <summary>Fender arch over a wheel: a rectangular section swept along an arc around the axle (Z).</summary>
            public void Arch(Vector3 centre, float radius, float thickness, float halfWidth, float fromDeg, float toDeg, int segments)
            {
                var centres = new List<Vector3>();
                var rights = new List<Vector3>();
                var rings = new List<Vector2[]>();
                var ring = SuperRing(6, thickness, halfWidth, 6f);
                for (var i = 0; i <= segments; i++)
                {
                    var t = Mathf.Lerp(fromDeg, toDeg, i / (float)segments) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0f);
                    centres.Add(centre + dir * radius);
                    rights.Add(dir);
                    rings.Add(ring);
                }

                Sweep(centres, rights, Vector3.forward, rings, false, true, true);
            }

            public void Box(Vector3 centre, Vector3 size, Quaternion rotation)
            {
                var h = size * 0.5f;
                foreach (var axis in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                {
                    var n = rotation * axis;
                    var u = rotation * (Mathf.Abs(axis.y) > 0.5f ? Vector3.right : Vector3.up);
                    var v = Vector3.Cross(n, u);
                    var hn = Mathf.Abs(Vector3.Dot(axis, h));
                    var hu = Mathf.Abs(Vector3.Dot(Quaternion.Inverse(rotation) * u, h));
                    var hv = Mathf.Abs(Vector3.Dot(Quaternion.Inverse(rotation) * v, h));
                    var c = centre + n * hn;
                    var a = Vert(c - u * hu - v * hv);
                    var b = Vert(c + u * hu - v * hv);
                    var d = Vert(c + u * hu + v * hv);
                    var e = Vert(c - u * hu + v * hv);
                    Quad(a, b, d, e, n);
                }
            }

            /// <summary>Spherical cap: the part of a sphere (centre, radius) within angle of the axis.</summary>
            public void SphereCap(Vector3 centre, Vector3 axis, float radius, float angleDeg, int around, int rings, bool inward = false)
            {
                axis = axis.normalized;
                var a = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                var b = Vector3.Cross(axis, a);
                var apex = Vert(centre + axis * radius);
                var previous = new int[around];
                for (var r = 1; r <= rings; r++)
                {
                    var theta = angleDeg * Mathf.Deg2Rad * r / rings;
                    var current = new int[around];
                    for (var i = 0; i < around; i++)
                    {
                        var t = i * Mathf.PI * 2f / around;
                        var dir = axis * Mathf.Cos(theta) + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * Mathf.Sin(theta);
                        current[i] = Vert(centre + dir * radius);
                    }

                    for (var i = 0; i < around; i++)
                    {
                        var i2 = (i + 1) % around;
                        var hint = Positions[current[i]] - M.MultiplyPoint3x4(centre);
                        hint = Matrix4x4.Inverse(M).MultiplyVector(hint);
                        if (inward)
                            hint = -hint;
                        if (r == 1)
                            Tri(apex, current[i], current[i2], hint);
                        else
                            Quad(previous[i], current[i], current[i2], previous[i2], hint);
                    }

                    previous = current;
                }
            }

            /// <summary>Superellipse panel laid on the surface (or flat when surface is null): concentric rings so it follows
            /// curvature, lifted by thickness, with a rim sinking into the body.</summary>
            public void Decal(Surface surface, Vector3 centre, Vector3 right, Vector3 up, Vector3 normal, float width, float height, float n, float thickness)
            {
                // Resolution follows size: a stitch needs 6 points, a window on the curved shell a few rings.
                var size = Mathf.Max(width, height);
                var around = size < 0.12f ? 6 : size < 0.45f ? 12 : 16;
                var rings = surface == null || size < 0.8f ? 1 : 2;
                var rim = size >= 0.3f;
                var outline = SuperRing(around, width / 2f, height / 2f, n);
                Vector3 Place(Vector3 p) => surface != null ? surface.Project(p, normal, thickness) : p + normal * thickness;

                var c = Vert(Place(centre));
                var previous = new int[around];
                var outer = new Vector3[around];
                for (var r = 1; r <= rings; r++)
                {
                    var s = r / (float)rings;
                    var current = new int[around];
                    for (var j = 0; j < around; j++)
                    {
                        var p = centre + right * (outline[j].x * s) + up * (outline[j].y * s);
                        var placed = Place(p);
                        current[j] = Vert(placed);
                        if (r == rings)
                            outer[j] = placed;
                    }

                    for (var j = 0; j < around; j++)
                    {
                        var j2 = (j + 1) % around;
                        if (r == 1)
                            Tri(c, current[j], current[j2], normal);
                        else
                            Quad(previous[j], current[j], current[j2], previous[j2], normal);
                    }

                    previous = current;
                }

                // Rim down to the body so the panel reads as a raised plate, not a sticker.
                if (!rim)
                    return;
                var top = new int[around];
                var bottom = new int[around];
                for (var j = 0; j < around; j++)
                {
                    top[j] = Vert(outer[j]);
                    bottom[j] = Vert(outer[j] - normal * (thickness + 0.02f));
                }

                for (var j = 0; j < around; j++)
                {
                    var j2 = (j + 1) % around;
                    var hint = right * outline[j].x + up * outline[j].y;
                    Quad(top[j], top[j2], bottom[j2], bottom[j], hint);
                }
            }

            /// <summary>Band laid along X on a side of the body: centre height and height are functions of X.</summary>
            public void Strip(Surface surface, Vector3 normal, float x0, float x1, System.Func<float, float> centreY, System.Func<float, float> height, float z, int columns, float offset)
            {
                var grid = new int[columns + 1, 3];
                for (var i = 0; i <= columns; i++)
                {
                    var x = Mathf.Lerp(x0, x1, i / (float)columns);
                    for (var r = 0; r < 3; r++)
                    {
                        var y = centreY(x) + (r - 1) * height(x) / 2f;
                        grid[i, r] = Vert(surface.Project(new Vector3(x, y, z), normal, offset));
                    }
                }

                for (var i = 0; i < columns; i++)
                for (var r = 0; r < 2; r++)
                    Quad(grid[i, r], grid[i + 1, r], grid[i + 1, r + 1], grid[i, r + 1], normal);
            }
        }

        // ---------------- preview ----------------

        [MenuItem("GnoMore/V2/Construir caravana y capturas")]
        public static void BuildAndPreviewMenu()
        {
            Build();
            RenderPreview("Docs/v2/capturas/caravana");
            Debug.Log("[Caravana] Captures saved to Docs/v2/capturas/caravana.");
        }

        /// <summary>Batch entry point (Unity -batchmode -executeMethod ...CaravanCartoonBuilder.BuildAndPreviewBatch): rebuilds
        /// the prefab and renders the preview shots to the folder in the GNOMORE_SHOTS environment variable.</summary>
        public static void BuildAndPreviewBatch()
        {
            Build();
            var folder = System.Environment.GetEnvironmentVariable("GNOMORE_SHOTS");
            if (!string.IsNullOrEmpty(folder))
                RenderPreview(folder);
        }

        /// <summary>Renders the prefab in an isolated preview scene to PNGs (no open scene is touched).</summary>
        public static void RenderPreview(string folder)
        {
            Directory.CreateDirectory(folder);
            var prefab = LoadOrBuild();
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var van = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(ground, scene);
                ground.transform.localScale = Vector3.one * 3f;
                var grass = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/V2/M2_Cesped.mat");
                if (grass != null)
                    ground.GetComponent<Renderer>().sharedMaterial = grass;

                var lightGo = new GameObject("Sol");
                SceneManager.MoveGameObjectToScene(lightGo, scene);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.2f;
                light.color = new Color(1f, 0.96f, 0.9f);
                light.shadows = LightShadows.Hard;
                lightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

                var cameraGo = new GameObject("Camara");
                SceneManager.MoveGameObjectToScene(cameraGo, scene);
                var camera = cameraGo.AddComponent<Camera>();
                camera.scene = scene;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(1f, 0.91f, 0.84f);
                camera.fieldOfView = 32f;
                camera.nearClipPlane = 0.05f;

                Shot(camera, folder, "caravana_frente34", new Vector3(8.5f, 2.6f, -6.5f), new Vector3(0.6f, 1.2f, 0f));
                Shot(camera, folder, "caravana_cara", new Vector3(7.2f, 1.1f, -0.8f), new Vector3(3.9f, 0.7f, 0f));
                Shot(camera, folder, "caravana_lado_fogata", new Vector3(0.6f, 1.8f, -10f), new Vector3(0.6f, 1.3f, 0f));
                Shot(camera, folder, "caravana_trasera34", new Vector3(-7.5f, 3.2f, 6.5f), new Vector3(0.2f, 1.2f, 0f));
                Shot(camera, folder, "caravana_alzada", new Vector3(-4f, 7.5f, -7f), new Vector3(0.4f, 1.0f, -0.6f));
                Object.DestroyImmediate(van);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void Shot(Camera camera, string folder, string name, Vector3 position, Vector3 target)
        {
            camera.transform.position = position;
            camera.transform.LookAt(target);
            var rt = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), texture.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(texture);
            rt.Release();
        }
    }
}
