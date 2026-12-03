// V2 editor tool: GnoMore/V2/Construir blockout de Alturas. Builds Scenes/V2/Alturas.unity from Docs/v2/nivel-D-alturas.md (rev. 2):
// a 24 x 20 m camp built to the CAMPER's scale (real camping furniture), so a 0.5 m gnome lives among giants and every surface
// above 0.45 m needs two or more gnomes (tower, boost, throw, see-saw, geyser). World coordinates are the design doc's. Idempotent.
using BetterTogether.Diagnostics;
using BetterTogether.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BetterTogether.EditorTools.V2
{
    public static class HeightsBlockoutBuilder
    {
        private const string LogPrefix = "[HeightsBlockoutBuilder]";
        private const string ScenePath = "Assets/_Project/Scenes/V2/Alturas.unity";
        private const float Width = 24f;
        private const float Depth = 20f;

        // Real camping sizes (m).
        private const float CaravanRoof = 2.6f;
        private const float Awning = 2.0f;
        private const float Antenna = 3.2f;
        internal const float CabHood = 1.1f;
        private const float TableTop = 0.72f;
        private const float ChairSeat = 0.42f;
        private const float Cooler = 0.42f;
        internal const float Grill = 0.85f;
        private const float Clothesline = 1.8f;
        private const float Tent = 1.2f;
        private const float GiantParasol = 3.2f;
        private const float FernCrown = 3.0f;
        private const float TrapHead = 2.2f;
        private const float TableX = -1.0f;
        private const float TableZ = 1.75f;

        private static Material _ground, _border, _caravan, _awning, _cab, _wood, _table, _cooler, _fire, _stem, _capBig, _bounce,
            _leaf, _trap, _pitcher, _fern, _trunk, _prank, _ink, _sand, _tent;

        [MenuItem("GnoMore/V2/Construir blockout de Alturas")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError($"{LogPrefix} Leave Play Mode first.");
                return;
            }

            if (SceneManager.GetActiveScene().isDirty)
            {
                Debug.LogError($"{LogPrefix} Save or discard the open scene first.");
                return;
            }

            LoadMaterials();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            StyleTestBuilder.SetupLightingAndSky();
            RenderSettings.fogStartDistance = 12f;
            RenderSettings.fogEndDistance = 75f;

            var root = BuildGeometry();
            Player(root);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"{LogPrefix} {ScenePath} built.");
        }

        /// <summary>The whole level (floor, borders, props, helpers, prank markers) under a new "Alturas" root.</summary>
        private static Transform BuildGeometry(bool network = false)
        {
            var root = new GameObject("Alturas").transform;
            Floor(root, BurrowLayout.Builds(network));
            Camp(root);
            West(root);
            South(root);
            East(root);
            Pranks(root);
            if (BurrowLayout.Builds(network))
                BurrowLayout.BuildColliders(root);
            AlturasDressing.Dress(root, network);
            return root;
        }

        // ---------- Network scene ----------

        private const string NetworkScenePath = "Assets/_Project/Scenes/V2/AlturasRed.unity";
        private const string MatchSourcePath = "Assets/_Project/_Archive/Scenes/CampClaro.unity";
        private const string GnomePrefabPath = "Assets/_Project/Prefabs/Gnome.prefab";
        private static readonly Vector3[] GnomeSpawns = { new(-10.5f, 0.2f, -8.5f), new(-9.5f, 0.2f, -8.8f), new(-10.8f, 0.2f, -7.5f), new(-9.2f, 0.2f, -7.8f) };
        private static readonly Vector3 CamperSpawn = new(1.8f, 0.2f, -2.2f);

        /// <summary>
        /// GnoMore/V2/Construir Alturas en red: copies CampClaro (match, HUD, spawner, camera, voice), swaps its level for the
        /// heights blockout dressed like the look-dev Alturas (Bryan 2026-12-01: "lo que rige es Alturas"), with everything
        /// integrated to play (AlturasTutorialBuilder.BuildMatch): the gnomes' house with its networked key and door, gnome spawns
        /// inside, bots filling the gnome seats, the burrow marker, pranks and the bots' height graph; makes it the gameplay scene of
        /// MainMenu and gives the gnome prefab its V2 cooperative moves (GnomeAssist). Idempotent: the copy is remade every time.
        /// </summary>
        [MenuItem("GnoMore/V2/Construir Alturas en red")]
        public static void BuildNetwork() => AlturasTutorialBuilder.BuildMatch(NetworkScenePath);

        /// <summary>
        /// Shared body of the network scenes (AlturasRed and AlturasTutorial, through AlturasTutorialBuilder.BuildMatch).
        /// <paramref name="setup"/> runs after the level and the default spawns, before the NavMesh bake (burrow spawns, key, door,
        /// marker and bots). Saves the scene; BuildMatch then adds the pranks and the bots' graph and sets MainMenu's gameplay scene.
        /// </summary>
        internal static bool BuildNetworkScene(string scenePath, System.Action<Transform> setup)
        {
            // The scene file is deleted and recopied before it is opened: in Play Mode the open fails and AlturasRed is lost.
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError($"{LogPrefix} Leave Play Mode first.");
                return false;
            }

            if (SceneManager.GetActiveScene().isDirty)
            {
                Debug.LogError($"{LogPrefix} Save or discard the open scene first.");
                return false;
            }

            EnsureGnomeAssist();
            EnsureCamperToucher();
            LoadMaterials();
            AssetDatabase.DeleteAsset(scenePath);
            if (!AssetDatabase.CopyAsset(MatchSourcePath, scenePath))
            {
                Debug.LogError($"{LogPrefix} Could not copy {MatchSourcePath}.");
                return false;
            }

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == "Claro" || go.GetComponentInChildren<Terrain>(true) != null)
                    Object.DestroyImmediate(go);
            }

            foreach (var area in Object.FindObjectsByType<BetterTogether.UI.MinimapArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(area.gameObject);

            var root = BuildGeometry(true);
            MatchSkyToHeights();
            // V2 sky and aerial perspective (the copied DayNightCycle still drives the sun over the match).
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 12f;
            RenderSettings.fogEndDistance = 75f;
            var environment = LayerMask.NameToLayer("Environment");
            // Volumes keep the layer they were built on (Default; the camp and carnivore zones Ignore Raycast, as in Alturas): the
            // match camera's volume mask is Default only, so a global grade on Environment never applied (no post-processing).
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (!t.TryGetComponent<UnityEngine.Rendering.Volume>(out _))
                    t.gameObject.layer = environment;

            // The match's real fire and cage take the places of their blockout stand-ins; the Claro pond goes.
            MoveRoot(scene, "Fireplace", Vector3.zero, root, "Fogata");
            MoveRoot(scene, "GnomeCage", new Vector3(9f, 0f, 7f), root, "Jaula");
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "WaterSource" || go.name == "RiverAudio")
                    Object.DestroyImmediate(go);

            PlaceSpawn("CamperSpawn", CamperSpawn);
            for (var i = 0; i < 8; i++)
            {
                PlaceSpawn($"GnomeSpawn{i + 1}", GnomeSpawns[i % GnomeSpawns.Length] + Vector3.right * (i / GnomeSpawns.Length) * 0.6f);
                PlaceSpawn($"SpawnPoint{i + 1}", new Vector3(-3f + i * 0.9f, 0.2f, -7.5f));
            }

            setup?.Invoke(root);
            GnomeNavMeshBaker.Bake();
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"{LogPrefix} {scenePath} built. Remaining roots: {string.Join(", ", System.Array.ConvertAll(scene.GetRootGameObjects(), g => g.name))}");
            return true;
        }

        /// <summary>GnoMore/V2/Usar AlturasRed como nivel de juego: MainMenu loads the match scene again (after trying the tutorial).</summary>
        [MenuItem("GnoMore/V2/Usar AlturasRed como nivel de juego")]
        public static void UseNetworkScene() => GameplaySceneSetup.SetGameplayScene(NetworkScenePath);

        /// <summary>Same as <see cref="PlaceSpawn"/>, for the tutorial builder.</summary>
        internal static void PlaceSpawnPoint(string name, Vector3 position, Vector3 lookAt)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name != name)
                    continue;
                t.position = position;
                var look = lookAt - position;
                look.y = 0f;
                t.rotation = Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look.normalized : Vector3.forward);
            }
        }

        // The copied day cycle (SkyLighting) rewrites the ambient and the sun every frame with the camp's colours, which washed
        // out the heights look: give it the heights values, so the match shows the same dusk and still turns to night.
        private static void MatchSkyToHeights()
        {
            foreach (var sky in Object.FindObjectsByType<BetterTogether.Environment.SkyLighting>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(sky);
                so.FindProperty("_dayAmbient").colorValue = AlturasDressing.AmbientColour;
                so.FindProperty("_nightAmbient").colorValue = AlturasDressing.NightAmbientColour;
                so.FindProperty("_sunIntensity").floatValue = AlturasDressing.SunIntensity;
                so.FindProperty("_sunYaw").floatValue = AlturasDressing.SunYaw;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void MoveRoot(Scene scene, string name, Vector3 position, Transform level, string standIn)
        {
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == name)
                    go.transform.position = position;
            foreach (var t in level.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == standIn)
                    Object.DestroyImmediate(t.gameObject);
        }

        private static void PlaceSpawn(string name, Vector3 position)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name != name)
                    continue;
                t.position = position;
                t.rotation = Quaternion.LookRotation(new Vector3(-position.x, 0f, -position.z).normalized + Vector3.forward * 0.001f);
            }
        }

        // Grass and plants part around the camper too (local presentation, no network state).
        private static void EnsureCamperToucher()
        {
            const string camperPath = "Assets/_Project/Prefabs/Camper.prefab";
            var contents = PrefabUtility.LoadPrefabContents(camperPath);
            try
            {
                if (contents.GetComponent<PlantToucher>() != null)
                    return;
                contents.AddComponent<PlantToucher>();
                PrefabUtility.SaveAsPrefabAsset(contents, camperPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void EnsureGnomeAssist()
        {
            var contents = PrefabUtility.LoadPrefabContents(GnomePrefabPath);
            try
            {
                if (contents.GetComponent<BetterTogether.Player.GnomeAssist>() != null && contents.GetComponent<PlantToucher>() != null)
                    return;
                if (contents.GetComponent<BetterTogether.Player.GnomeAssist>() == null)
                    contents.AddComponent<BetterTogether.Player.GnomeAssist>();
                if (contents.GetComponent<PlantToucher>() == null)
                    contents.AddComponent<PlantToucher>();
                PrefabUtility.SaveAsPrefabAsset(contents, GnomePrefabPath);
                Debug.Log($"{LogPrefix} GnomeAssist added to the gnome prefab.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void LoadMaterials()
        {
            _ground = M("M2_Cesped"); _border = M("M2_PinoTurquesa"); _caravan = M("M2_Vainilla"); _awning = M("M2_Menta");
            _cab = M("M2_Coral"); _wood = M("M2_Lila"); _table = M("M2_Vainilla"); _cooler = M("M2_Menta"); _fire = M("M2_Coral");
            _stem = M("M2P_ParasolPie"); _capBig = M("M2P_FarolilloSombrero"); _bounce = M("M2P_Bejin"); _leaf = M("M2P_TrampaHoja");
            _trap = M("M2P_TrampaPiel"); _pitcher = M("M2P_Jarra"); _fern = M("M2P_HelechoTurquesa"); _trunk = M("M2P_TroncoHelecho");
            _prank = M("M2_Limon"); _ink = M("M2_Berenjena"); _sand = M("M2_Tierra"); _tent = M("M2_Coral");
        }

        private static Material M(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/V2/{name}.mat");
            if (material == null)
                Debug.LogWarning($"{LogPrefix} Missing {name}: build the style scene first.");
            return material;
        }

        // ---------- Areas ----------

        private static void Floor(Transform root, bool burrow)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Suelo";
            floor.transform.SetParent(root);
            floor.transform.localScale = new Vector3(10f, 1f, 10f);
            floor.GetComponent<Renderer>().sharedMaterial = _ground;
            Disc(root, "ClaroFogata", new Vector3(0f, 0.005f, 0f), 3.2f, 0.01f, _sand, false);

            const float t = 2f;
            const float h = 4f;
            Box(root, "Borde", new Vector3(0f, h / 2f, Depth / 2f + t / 2f), new Vector3(Width + 2 * t, h, t), _border);
            // South border: with the mushroom house it starts east of the cap's overhang (the garden fence closes the corner).
            var southWest = burrow ? BurrowLayout.SouthBorderStartX : -Width / 2f - t;
            Box(root, "Borde", new Vector3((southWest + Width / 2f + t) / 2f, h / 2f, -Depth / 2f - t / 2f), new Vector3(Width / 2f + t - southWest, h, t), _border);
            Box(root, "Borde", new Vector3(Width / 2f + t / 2f, h / 2f, 0f), new Vector3(t, h, Depth), _border);
            if (burrow)
            {
                // The gnomes' mushroom house sits on the west edge: the border starts north of it and its garden fence closes the gap.
                var south = BurrowLayout.BorderStartZ;
                Box(root, "Borde", new Vector3(-Width / 2f - t / 2f, h / 2f, (south + Depth / 2f) / 2f), new Vector3(t, h, Depth / 2f - south), _border);
            }
            else
            {
                Box(root, "Borde", new Vector3(-Width / 2f - t / 2f, h / 2f, 0f), new Vector3(t, h, Depth), _border);
            }
        }

        private static void Camp(Transform root)
        {
            var camp = Group(root, "Campamento");

            // Caravan: a real one, roof at 2.6 m on wheels; awning 2.0 m toward the fire; cab hood 1.1 m; antenna 3.2 m.
            Box(camp, "Caravana", new Vector3(0f, (CaravanRoof + 0.35f) / 2f, 5f), new Vector3(5.2f, CaravanRoof - 0.35f, 2.3f), _caravan);
            Box(camp, "Bajos", new Vector3(0f, 0.175f, 5f), new Vector3(4.6f, 0.35f, 1.9f), _ink);
            Box(camp, "Toldo", new Vector3(0f, Awning, 3.0f), new Vector3(4f, 0.06f, 1.7f), _awning);
            foreach (var x in new[] { -1.9f, 1.9f })
                Cylinder(camp, "PosteToldo", new Vector3(x, Awning / 2f, 2.2f), new Vector3(0.04f, Awning / 2f, 0.04f), _ink, false);
            Box(camp, "Cabina", new Vector3(3.25f, CabHood / 2f, 5f), new Vector3(1.3f, CabHood, 1.9f), _cab);
            Cylinder(camp, "Antena", new Vector3(-1.5f, (CaravanRoof + Antenna) / 2f, 5.5f), new Vector3(0.03f, (Antenna - CaravanRoof) / 2f, 0.03f), _ink, false);

            // Camper ladder on the back: steps every 0.6 m (one camper jump each), too high for a gnome hop.
            for (var i = 0; i < 4; i++)
                Box(camp, "PeldanoCampista", new Vector3(1.6f, 0.6f + i * 0.6f, 6.45f + (3 - i) * 0.4f), new Vector3(0.6f, 0.04f, 0.4f), _wood);

            // Fire, grill, seat logs.
            Disc(camp, "Fogata", new Vector3(0f, 0.1f, 0f), 0.55f, 0.2f, _fire);
            Box(camp, "Parrilla", new Vector3(1.2f, Grill / 2f, 0f), new Vector3(0.7f, Grill, 0.5f), _ink);
            Box(camp, "TroncoAsiento", new Vector3(-2.2f, 0.2f, -0.6f), new Vector3(0.4f, 0.4f, 1.4f), _wood);
            Box(camp, "TroncoAsiento", new Vector3(1.6f, 0.2f, -1.6f), new Vector3(1.4f, 0.4f, 0.4f), _wood);

            // Kitchen at the awning edge: camping table 0.72 m just in front of the awning (a tower of 3 on it reaches the awning),
            // folding chairs (seat 0.42, back to 0.85) and a cooler 0.42 m as the solo steps up to the table.
            Box(camp, "Mesa", new Vector3(TableX, TableTop - 0.02f, TableZ), new Vector3(1.2f, 0.04f, 0.7f), _table);
            foreach (var x in new[] { TableX - 0.55f, TableX + 0.55f })
            foreach (var z in new[] { TableZ - 0.3f, TableZ + 0.3f })
                Box(camp, "PataMesa", new Vector3(x, TableTop / 2f, z), new Vector3(0.04f, TableTop, 0.04f), _ink);
            Chair(camp, new Vector3(TableX - 0.3f, 0f, TableZ - 0.75f), 0f);
            Chair(camp, new Vector3(TableX + 1.05f, 0f, TableZ), -90f);
            Box(camp, "Hielera", new Vector3(TableX - 1.1f, Cooler / 2f, TableZ), new Vector3(0.6f, Cooler, 0.4f), _cooler);
        }

        private static void Chair(Transform parent, Vector3 basePosition, float yaw)
        {
            var chair = new GameObject("Silla").transform;
            chair.SetParent(parent);
            chair.SetPositionAndRotation(basePosition, Quaternion.Euler(0f, yaw, 0f));
            var seat = Box(chair, "Asiento", Vector3.zero, new Vector3(0.5f, 0.04f, 0.45f), _wood);
            seat.transform.localPosition = new Vector3(0f, ChairSeat - 0.02f, 0f);
            var back = Box(chair, "Respaldo", Vector3.zero, new Vector3(0.5f, 0.45f, 0.04f), _wood);
            back.transform.localPosition = new Vector3(0f, ChairSeat + 0.22f, -0.22f);
            foreach (var x in new[] { -0.22f, 0.22f })
            {
                var leg = Box(chair, "Pata", Vector3.zero, new Vector3(0.03f, ChairSeat, 0.03f), _ink, false);
                leg.transform.localPosition = new Vector3(x, ChairSeat / 2f, 0f);
            }
        }

        private static void West(Transform root)
        {
            var west = Group(root, "TiendaYHelecho");

            // Dome tent 1.2 m: a gnome reaches its top with a tower of 3 or a boost.
            var tent = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            tent.name = "Tienda";
            tent.transform.SetParent(west);
            tent.transform.position = new Vector3(-7.5f, 0f, 3.5f);
            tent.transform.localScale = new Vector3(2.2f, Tent * 2f, 1.8f);
            tent.GetComponent<Renderer>().sharedMaterial = _tent;

            // Tree fern crown 3.0 m: reached by the pitcher geyser beside it or a throw from the tent.
            Cylinder(west, "TroncoHelecho", new Vector3(-9f, FernCrown / 2f, 7f), new Vector3(0.3f, FernCrown / 2f, 0.3f), _trunk);
            Disc(west, "CopaHelecho", new Vector3(-9f, FernCrown, 7f), 1.8f, 0.12f, _fern);
            Pad(west, "JarraGeiser", new Vector3(-6.6f, 0.6f, 7.6f), 0.5f, 1.2f, _pitcher, 2.5f, new Vector3(-2f, 0f, -0.4f));

            // Clothesline 1.8 m from a pole to the caravan corner.
            Cylinder(west, "PosteTendedero", new Vector3(-5.5f, Clothesline / 2f, 6.5f), new Vector3(0.04f, Clothesline / 2f, 0.04f), _ink);
            var from = new Vector3(-5.5f, Clothesline, 6.5f);
            var to = new Vector3(-2.6f, Clothesline, 6.1f);
            var rope = Box(west, "CuerdaTendedero", (from + to) / 2f, new Vector3(0.02f, 0.02f, Vector3.Distance(from, to)), _ink, false);
            rope.transform.rotation = Quaternion.LookRotation(to - from);

            // Giant parasol over the fire: cap at 3.2 m, stem off to the side so the cap overhangs the fire.
            Cylinder(west, "PieParasolGigante", new Vector3(-2.4f, GiantParasol / 2f, -2.2f), new Vector3(0.3f, GiantParasol / 2f, 0.3f), _stem);
            Disc(west, "ParasolGigante", new Vector3(-1.1f, GiantParasol, -1.1f), 2.0f, 0.15f, _capBig);
        }

        private static void South(Transform root)
        {
            var south = Group(root, "Rebotes");

            // Puffballs: a small hop alone, a big one when two land together (the walker tests the solo value).
            Pad(south, "Bejin", new Vector3(-3f, 0.25f, -6f), 0.9f, 0.5f, _bounce, 0.8f, Vector3.zero);
            Pad(south, "Bejin", new Vector3(2f, 0.25f, -6.5f), 0.7f, 0.5f, _bounce, 0.8f, Vector3.zero);
            Pad(south, "BejinEsporas", new Vector3(-6f, 0.2f, -3f), 0.8f, 0.4f, _bounce, 0.8f, Vector3.zero);

            // Leaf see-saw: a partner dropping on the far end sends you 3 m toward the giant parasol.
            var leaf = Box(south, "Balancin", new Vector3(4.5f, 0.3f, -4.5f), new Vector3(2.4f, 0.08f, 0.7f), _leaf);
            leaf.transform.rotation = Quaternion.Euler(0f, -18f, 8f);
            Disc(south, "PiedraBalancin", new Vector3(4.5f, 0.12f, -4.5f), 0.3f, 0.24f, _cab);
            var toParasol = new Vector3(-1.1f, 0f, -1.1f) - new Vector3(4.5f, 0f, -4.5f);
            leaf.AddComponent<LaunchPad>().Configure(3.4f, toParasol.normalized * 7.7f);
        }

        private static void East(Transform root)
        {
            var east = Group(root, "Carnivoras");

            foreach (var p in new[] { new Vector3(8f, 0f, 1f), new Vector3(9f, 0f, -3f), new Vector3(7f, 0f, -6f) })
            {
                Cylinder(east, "TalloTrampa", p + Vector3.up * TrapHead / 2f, new Vector3(0.15f, TrapHead / 2f, 0.15f), _leaf);
                Disc(east, "CabezaTrampa", p + Vector3.up * TrapHead, 0.8f, 0.25f, _trap);
            }

            Pad(east, "JarraGeiser", new Vector3(10f, 0.6f, 2f), 0.5f, 1.2f, _pitcher, 2.5f, Vector3.zero);
            Box(east, "Jaula", new Vector3(9f, 0.6f, 7f), new Vector3(1.2f, 1.2f, 1.2f), _ink);
            Disc(east, "EntradaGnoma", new Vector3(-11f, 0.01f, -9f), 0.5f, 0.02f, _ink, false);
        }

        private static void Pranks(Transform root)
        {
            var pranks = Group(root, "Travesuras");
            Marker(pranks, 1, new Vector3(-1.5f, Antenna + 0.1f, 5.5f));
            Marker(pranks, 2, new Vector3(-0.6f, GiantParasol + 0.15f, -0.6f));
            Marker(pranks, 3, new Vector3(-9f, FernCrown + 0.15f, 7f));
            Marker(pranks, 4, new Vector3(3.25f, CabHood + 0.1f, 5f));
            Marker(pranks, 5, new Vector3(-4f, Clothesline - 0.15f, 6.3f));
            Marker(pranks, 6, new Vector3(8f, TrapHead + 0.2f, 1f));
            Marker(pranks, 7, new Vector3(1.2f, Grill + 0.1f, 0f));
            Marker(pranks, 8, new Vector3(-6f, 0.5f, -3f));
        }

        private static void Player(Transform root)
        {
            var player = new GameObject("Jugador");
            player.transform.SetParent(root);
            // The gnomes start inside their mushroom house (BurrowLayout), beside the rug.
            player.transform.position = BurrowLayout.At(1.6f, 20f, 0.05f);
            // Door layout: from the south side of the room, facing the gallery of deeds (the first thing a player sees).
            if (BurrowLayout.DoorExit)
            {
                player.transform.position = BurrowLayout.At(1.4f, 235f, 0.05f);
                var look = BurrowLayout.At(4.5f, 70f, 0f) - player.transform.position;
                player.transform.rotation = Quaternion.LookRotation(new Vector3(look.x, 0f, look.z));
            }
            player.AddComponent<CharacterController>();
            player.AddComponent<PlantToucher>();
            var gnome = StyleTestBuilder.ModelConverted(player.transform, "gnomo1", "Prefabs/Gnome", player.transform.position, 0.5f, 0f);
            var camper = StyleTestBuilder.ModelConverted(player.transform, "campista", "Prefabs/Camper", player.transform.position, 1.8f, 0f);
            // Same animators as the match characters (avatar and controller read from the prefabs), driven by the walker.
            Animate(gnome, "Prefabs/Gnome");
            Animate(camper, "Prefabs/Camper");
            player.AddComponent<HeightTestWalker>().Configure(gnome, camper);
            new GameObject("InteraccionPlantas").AddComponent<PlantInteractionHub>();

            // Two stand-ins so the scale reads in every shot: a camper by the fire and a gnome on the table.
            var camperRef = StyleTestBuilder.ModelConverted(root, "campista", "Prefabs/Camper", new Vector3(1.4f, 0f, 1.4f), 1.8f, 200f);
            camperRef.name = "CampistaReferencia";
            Animate(camperRef, "Prefabs/Camper");
            var gnomeRef = StyleTestBuilder.ModelConverted(root, "gnomo1", "Prefabs/Gnome", new Vector3(TableX + 0.3f, TableTop, TableZ), 0.5f, 140f);
            gnomeRef.name = "GnomoReferencia";
            Animate(gnomeRef, "Prefabs/Gnome");

            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = new Vector3(-7f, 5f, -11f);
                camera.transform.LookAt(new Vector3(-1f, 1.2f, 1f));
            }
        }

        private static void Animate(GameObject model, string prefab)
        {
            if (model == null)
                return;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/{prefab}.prefab").GetComponentInChildren<Animator>(true);
            // Unity's fake-null components defeat ??: test explicitly.
            if (!model.TryGetComponent<Animator>(out var animator))
                animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = source.runtimeAnimatorController;
            animator.avatar = source.avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        // ---------- Helpers ----------

        private static void Pad(Transform parent, string name, Vector3 centre, float radius, float height, Material material, float launch, Vector3 push)
        {
            var pad = Disc(parent, name, centre, radius, height, material);
            pad.AddComponent<LaunchPad>().Configure(launch, push);
        }

        private static void Marker(Transform parent, int number, Vector3 position)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = $"Travesura_{number}";
            Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.transform.SetParent(parent);
            marker.transform.position = position;
            marker.transform.localScale = Vector3.one * 0.2f;
            marker.GetComponent<Renderer>().sharedMaterial = _prank;
        }

        private static Transform Group(Transform root, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(root);
            return group;
        }

        private static GameObject Box(Transform parent, string name, Vector3 centre, Vector3 size, Material material, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject Cylinder(Transform parent, string name, Vector3 centre, Vector3 halfScale, Material material, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = centre;
            go.transform.localScale = new Vector3(halfScale.x * 2f, halfScale.y, halfScale.z * 2f);
            go.GetComponent<Renderer>().sharedMaterial = material;
            FlatCollider(go, collider);
            return go;
        }

        /// <summary>A flat cylinder centred at <paramref name="centre"/>; its top face is at centre.y + thickness / 2.</summary>
        private static GameObject Disc(Transform parent, string name, Vector3 centre, float radius, float thickness, Material material, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = centre;
            go.transform.localScale = new Vector3(radius * 2f, thickness / 2f, radius * 2f);
            go.GetComponent<Renderer>().sharedMaterial = material;
            FlatCollider(go, collider);
            return go;
        }

        // The primitive cylinder's capsule collider rounds the top; a convex mesh collider keeps the platform flat.
        private static void FlatCollider(GameObject go, bool collider)
        {
            Object.DestroyImmediate(go.GetComponent<Collider>());
            if (collider)
                go.AddComponent<MeshCollider>().convex = true;
        }
    }
}
