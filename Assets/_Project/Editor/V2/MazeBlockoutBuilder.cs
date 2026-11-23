// V2 editor tool: GnoMore/V2/Construir blockout del Laberinto. Builds Scenes/V2/Laberinto.unity from the chosen level proposal
// (Docs/v2/propuestas/C-laberinto-vivo.svg): fixed hedge walls, living gates on a cycle (MazeGate), camp and gnome den corners,
// the Mother Plant clearing, prank spots, cage, rabbit holes and bounce mushrooms, all in V2 materials, plus a walkable camper
// with collisions to time the routes. Positions are the SVG rectangles converted to metres, so the paper and the scene match.
// Idempotent: the scene is rebuilt from scratch.
using BetterTogether.Diagnostics;
using BetterTogether.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BetterTogether.EditorTools.V2
{
    public static class MazeBlockoutBuilder
    {
        private const string LogPrefix = "[MazeBlockoutBuilder]";
        private const string ScenePath = "Assets/_Project/Scenes/V2/Laberinto.unity";
        private const string MaterialFolder = "Assets/_Project/Materials/V2";

        // SVG frame of the inner play area: 608 px square from (76, 96) = 36 m.
        private const float SvgLeft = 76f;
        private const float SvgTop = 96f;
        private const float SvgSize = 608f;
        private const float Size = 36f;
        private const float PxToM = Size / SvgSize;

        private const float WallHeight = 3f;
        private const float BorderHeight = 4f;

        // Rectangles straight from the SVG (x, y, width, height in px).
        private static readonly Rect[] Walls =
        {
            new(76, 230, 160, 22), new(300, 96, 22, 150), new(300, 320, 160, 22), new(520, 230, 164, 22),
            new(438, 420, 22, 160), new(160, 420, 22, 160), new(160, 560, 160, 22), new(560, 440, 22, 150),
        };

        private static readonly (Rect rect, int group)[] Gates =
        {
            (new Rect(236, 230, 64, 22), 0), (new Rect(300, 246, 22, 74), 1), (new Rect(460, 320, 60, 22), 0),
            (new Rect(438, 580, 22, 64), 1), (new Rect(182, 420, 70, 22), 1),
        };

        private static readonly Vector2[] Pranks = { new(600, 165), new(120, 340), new(520, 540), new(250, 670) };
        private static readonly Vector2[] Bounce = { new(280, 270), new(470, 300), new(420, 600), new(200, 400) };
        private static readonly Vector2[] Holes = { new(636, 590), new(110, 680), new(660, 120), new(380, 380) };

        private static Material _hedge, _gate, _ground, _camp, _den, _mother, _star, _bounce, _hole, _cage, _caravan, _fire, _border;

        [MenuItem("GnoMore/V2/Construir blockout del Laberinto")]
        public static void Build()
        {
            if (SceneManager.GetActiveScene().isDirty)
            {
                Debug.LogError($"{LogPrefix} Save or discard the open scene first.");
                return;
            }

            StyleTestBuilder.EnsureFolder("Assets/_Project/Scenes/V2");
            LoadMaterials();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            StyleTestBuilder.SetupLightingAndSky();
            RenderSettings.fogStartDistance = 25f;
            RenderSettings.fogEndDistance = 160f;

            var root = new GameObject("Laberinto").transform;
            BuildFloorAndBorder(root);
            BuildWalls(root);
            BuildZones(root);
            var player = BuildPlayer(root);

            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = player.position + new Vector3(0f, 2.3f, -5.5f);
                camera.transform.LookAt(player.position + Vector3.up * 1.1f);
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"{LogPrefix} {ScenePath} built.");
        }

        private static void LoadMaterials()
        {
            _hedge = Load("M2_PinoTurquesa");
            _gate = Load("M2P_TrampaPiel");
            _ground = Load("M2_Cesped");
            _camp = Load("M2_Tierra");
            _den = Load("M2_Lila");
            _mother = Load("M2P_Jarra");
            _star = Load("M2_Limon");
            _bounce = Load("M2_Menta");
            _hole = Load("M2_Berenjena");
            _cage = Load("M2_Berenjena");
            _caravan = Load("M2_Vainilla");
            _fire = Load("M2_Coral");
            _border = Load("M2_PinoTurquesa");
        }

        private static Material Load(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{name}.mat");
            if (material == null)
                Debug.LogWarning($"{LogPrefix} Missing {name}: build the style scene first (GnoMore/V2/Construir escena de estilo).");
            return material;
        }

        // ---------- Geometry ----------

        private static void BuildFloorAndBorder(Transform root)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Suelo";
            floor.transform.SetParent(root);
            floor.transform.localScale = new Vector3(12f, 1f, 12f);
            floor.GetComponent<Renderer>().sharedMaterial = _ground;

            // Jungle border: four thick walls just outside the play area.
            const float thick = 2f;
            var half = Size * 0.5f + thick * 0.5f;
            Block(root, "Borde", new Vector3(0f, BorderHeight * 0.5f, half), new Vector3(Size + thick * 2f, BorderHeight, thick), _border);
            Block(root, "Borde", new Vector3(0f, BorderHeight * 0.5f, -half), new Vector3(Size + thick * 2f, BorderHeight, thick), _border);
            Block(root, "Borde", new Vector3(half, BorderHeight * 0.5f, 0f), new Vector3(thick, BorderHeight, Size), _border);
            Block(root, "Borde", new Vector3(-half, BorderHeight * 0.5f, 0f), new Vector3(thick, BorderHeight, Size), _border);
        }

        private static void BuildWalls(Transform root)
        {
            var walls = new GameObject("Setos").transform;
            walls.SetParent(root);
            foreach (var rect in Walls)
            {
                var (centre, size) = ToWorld(rect);
                Block(walls, "Seto", new Vector3(centre.x, WallHeight * 0.5f, centre.y), new Vector3(size.x, WallHeight, size.y), _hedge);
            }

            var gates = new GameObject("Puertas").transform;
            gates.SetParent(root);
            foreach (var (rect, group) in Gates)
            {
                var (centre, size) = ToWorld(rect);
                // Slightly thinner than the hedges so a sinking gate never z-fights with the wall it closes.
                var gate = Block(gates, $"Puerta_G{group}", new Vector3(centre.x, WallHeight * 0.5f, centre.y),
                    new Vector3(size.x * (size.x > size.y ? 1f : 0.85f), WallHeight, size.y * (size.y > size.x ? 1f : 0.85f)), _gate);
                gate.AddComponent<MazeGate>().Configure(group, WallHeight + 0.05f);
            }
        }

        private static void BuildZones(Transform root)
        {
            var zones = new GameObject("Zonas").transform;
            zones.SetParent(root);

            // Camp corner (NW): sandy floor, caravan, fire.
            var (campCentre, campSize) = ToWorld(new Rect(96, 112, 190, 104));
            Block(zones, "Campamento", new Vector3(campCentre.x, 0.01f, campCentre.y), new Vector3(campSize.x, 0.02f, campSize.y), _camp, false);
            var (caravanCentre, caravanSize) = ToWorld(new Rect(112, 128, 80, 32));
            Block(zones, "Caravana", new Vector3(caravanCentre.x, 1.25f, caravanCentre.y), new Vector3(caravanSize.x, 2.3f, caravanSize.y), _caravan);
            var fire = ToWorld(new Vector2(240, 180));
            Cylinder(zones, "Fogata", new Vector3(fire.x, 0.2f, fire.y), new Vector3(1.2f, 0.2f, 1.2f), _fire);

            // Gnome den (SE).
            var (denCentre, denSize) = ToWorld(new Rect(596, 604, 80, 84));
            Block(zones, "Madriguera", new Vector3(denCentre.x, 0.01f, denCentre.y), new Vector3(denSize.x, 0.02f, denSize.y), _den, false);

            // Mother Plant clearing.
            var mother = ToWorld(new Vector2(380, 440));
            Cylinder(zones, "ClaroMadre", new Vector3(mother.x, 0.01f, mother.y), new Vector3(56 * 2 * PxToM, 0.01f, 56 * 2 * PxToM), _camp, false);
            Cylinder(zones, "PlantaMadre", new Vector3(mother.x, 1.2f, mother.y), new Vector3(1.4f, 1.2f, 1.4f), _mother);

            foreach (var p in Pranks)
            {
                var w = ToWorld(p);
                Cylinder(zones, "Travesura", new Vector3(w.x, 0.02f, w.y), new Vector3(1.6f, 0.02f, 1.6f), _star, false);
            }

            foreach (var p in Bounce)
            {
                var w = ToWorld(p);
                Cylinder(zones, "Bejin", new Vector3(w.x, 0.3f, w.y), new Vector3(1.1f, 0.3f, 1.1f), _bounce);
            }

            foreach (var p in Holes)
            {
                var w = ToWorld(p);
                Cylinder(zones, "HuecoConejo", new Vector3(w.x, 0.02f, w.y), new Vector3(0.9f, 0.02f, 0.9f), _hole, false);
            }

            var (cageCentre, cageSize) = ToWorld(new Rect(96, 460, 24, 24));
            Block(zones, "Jaula", new Vector3(cageCentre.x, 0.7f, cageCentre.y), new Vector3(cageSize.x, 1.4f, cageSize.y), _cage);
        }

        private static Transform BuildPlayer(Transform root)
        {
            var start = ToWorld(new Vector2(200, 190));
            var player = new GameObject("Jugador");
            player.transform.SetParent(root);
            player.transform.position = new Vector3(start.x, 0f, start.y);
            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.75f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            player.AddComponent<PlantToucher>();
            var camper = StyleTestBuilder.ModelConverted(player.transform, "campista", "Prefabs/Camper", player.transform.position, 1.75f, 0f);

            // Autopilot route: camp -> Mother Plant -> den -> back, through gates of both groups, for unattended timing.
            var route = new[]
            {
                ToWorld3(new Vector2(268, 270)), ToWorld3(new Vector2(268, 380)), ToWorld3(new Vector2(380, 380)),
                ToWorld3(new Vector2(500, 380)), ToWorld3(new Vector2(500, 500)), ToWorld3(new Vector2(620, 620)),
                ToWorld3(new Vector2(500, 500)), ToWorld3(new Vector2(380, 380)), ToWorld3(new Vector2(268, 270)), ToWorld3(new Vector2(200, 190)),
            };
            player.AddComponent<StyleTestWalker>().Configure(camper != null ? camper.transform : null, route, false);
            new GameObject("InteraccionPlantas").AddComponent<PlantInteractionHub>();
            return player.transform;
        }

        // ---------- Helpers ----------

        private static Vector2 ToWorld(Vector2 px) => new((px.x - SvgLeft) * PxToM - Size * 0.5f, Size * 0.5f - (px.y - SvgTop) * PxToM);

        private static Vector3 ToWorld3(Vector2 px)
        {
            var w = ToWorld(px);
            return new Vector3(w.x, 0f, w.y);
        }

        private static (Vector2 centre, Vector2 size) ToWorld(Rect px) => (ToWorld(px.center), px.size * PxToM);

        private static GameObject Block(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject Cylinder(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
    }
}
