// V2 editor tool: GnoMore > V2 > Reparación > Montar la reparación del carro en AlturasRed.
// Adds the car repair of Docs/campista-bot-secuencia.md to Scenes/V2/AlturasRed.unity without touching the map prefab: a master
// client object with CarRepair + CarRepairView, the camper's spots (hood, bench, door, exhaust), a work bench with the resting
// points of the engine, the oil and the tools, the camper's chair and honey points (the honey break), and the items (engine, oil can, tool box, the gnomes' honey and pine cone, the
// camper's trousers: scene Carryables made from Prefabs/Items/Matches, like the burrow key), the exhaust smoke and the repair HUD.
// The gnomes' winning count is no longer set here: it is the number of acts (ActRules, 2). It turns off the old list of pranks (scene root "Travesuras"), which the repair replaces. Idempotent: the previous
// "ReparacionCarro" root is removed and made again. Works with the scene open or closed (it opens it additively and saves it).
// The positions are a first proposal on the current Alturas layout (constants below): move them here and run it again.
using BetterTogether.Interaction;
using BetterTogether.Repair;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BetterTogether.EditorTools.V2
{
    public static class CarRepairBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/V2/AlturasRed.unity";
        private const string RootName = "ReparacionCarro";
        private const string LogPrefix = "[CarRepairBuilder]";

        // Layout on Alturas (world, metres). The car is the camp's Caravana at (0, 0, 5), front towards +x, driver's door at -z.
        private static readonly Vector3 BenchPosition = new(-1f, 0f, -7.5f);  // B: ~11 m from the car, towards the gnomes' side.
        private const float BenchYaw = 0f;                                    // The bench's long side faces the car (+z).
        // The oil at the far end of the walkable camp, behind the car (~17 m walking from the bench): the engine waits alone on the
        // bench while he fetches it (Docs/propuesta-flujo-campista.md §3).
        private static readonly Vector3 OilPosition = new(9f, 0f, 8f);
        // The tool box hides at one of these each match, towards the burrow (12-18 m walking from the bench); he searches them.
        private static readonly Vector3[] ToolSpots =
        {
            new(-12f, 0f, 2f),
            new(-18f, 0f, 0f),
            new(-18f, 0f, -10f),
            new(-12f, 0f, -12f),
        };
        private static readonly Vector3 DepartEnd = new(26f, 0f, 5f);         // The car root drives here (out of the level, +x).
        private static readonly Vector3 PantsHome = new(-7.5f, 0f, 6.6f);     // The trousers rest hidden by the tent until they fly off.
        // The gnomes' ingredients (Docs/diseno-partida.md §6): the camper's honey, the pine cone on their side of the camp.
        // T1 (the honey break, first thing of the act since 2026-12-17): the jar waits inside the caravan by the door; the bot camper
        // takes it out, carries it to his chair (SillaA, by the camp table) and puts it on the table beside him, then sits and watches
        // it. The gnomes lure him off the chair (a throw, a gnome close by), steal it while he is up and hide it (EsconditeMiel); then
        // he takes the engine to the bench, and they pour it on the engine once they get him away from it.
        private const string ChairName = "SillaA";       // His chair: under MapaAlturas, looking at the table.
        private const string ChairSeatName = "Asiento";  // The chair's seat board (its top is where he sits).
        private const string TableName = "Mesa";         // The camp table beside the chair (the honey goes on its chair end).
        private static readonly Vector3 ChairFallback = new(-3.45f, 0f, 0.25f);
        // The honey comes first now (Bryan, 2026-12-17: "aleja un poco esto de la camper para distribuir mejor el espacio"): his chair,
        // the camp table with its legs, the second chair and the cooler move together this far from where alturasCampamentoBase has
        // them, towards the gnomes' side and away from the caravan's door. Set from their prefab places below, so a rebuild never
        // moves them twice (scene overrides on the map's prefab instance; the prefab itself is not touched).
        private static readonly Vector3 PicnicShift = new(-3.5f, 0f, -1.5f);
        private const string CampBaseName = "alturasCampamentoBase";
        private static readonly string[] PicnicNames = { "SillaA", "Silla", "Mesa", "PataMesa", "PataMesaA", "PataMesaB", "PataMesaC", "Hielera" };
        private static readonly Vector3[] PicnicHome =
        {
            new(0.05f, 0f, 1.75f), new(-1.3f, 0f, 1f), new(-1f, 0.7f, 1.75f), new(-1.55f, 0.36f, 1.45f), new(-1.55f, 0.36f, 2.05f),
            new(-0.45f, 0.36f, 1.45f), new(-0.45f, 0.36f, 2.05f), new(-2.1f, 0.21f, 1.75f),
        };
        // The gnomes' hiding place for the stolen honey ("ponla en un lugar seguro"): on their side, between the camp and the burrow,
        // out of his way from the chair to the caravan and the bench.
        private static readonly Vector3 HoneySafePosition = new(-9.5f, 0f, -5.5f);
        private const float HoneySafeRadius = 1.4f;
        // His hips over the seat board when seated (Campista_Intro_Sit): at its top, as the intro, the main menu and the pose sheet
        // place the same clip.
        private const float HipsOverSeat = 0f;
        private const float StandBesideChair = 0.8f;     // Where he stands to sit: beside the chair, on the side away from the table.
        private const float HoneyFromTableEnd = 0.18f;    // The jar's distance in from the table's chair end.
        private static readonly Vector3 HoneyInCar = new(0f, 0f, 0.7f); // From the door spot, into the caravan (hidden behind the door).
        private const string SitClipPath = "Assets/_Project/Models/V2/CampistaFinal/Animaciones/Campista_Intro_Sit.anim";
        // T2: a step of crates behind the car: from its top a gnome reaches the exhaust (CarRepair._exhaustMinFeet) without a tower.
        private static readonly Vector3 ExhaustStepSize = new(1.2f, 0.3f, 1.2f); // Low enough for a gnome's hop (0.5 m) with a load.
        private static readonly Vector3 ConePosition = new(-8f, 0f, -9f);     // T2: the giant pine cone under a pine.

        // Car-relative points (local to the Caravana root).
        private static readonly Vector3 HoodCentre = new(3.4f, 1.65f, 0f);
        private static readonly Vector3 HoodSize = new(2.3f, 0.9f, 2.6f);
        // Centred in the open bay (windscreen 2.92 to nose 3.95, the engine is 1.03 m long): it no longer cuts the windscreen.
        private static readonly Vector3 EngineInCar = new(3.43f, 1.05f, 0f);
        private static readonly Vector3 ExhaustPoint = new(-2.7f, 2.75f, 1.2f); // Up on the snorkel at the back (design T2: needs a tower).
        private const float DoorOut = 0.12f;
        // The visible horn (RepairPropModels.Horn): on the roof, a little in from the door side; its pull cord hangs beside the
        // door's hinge, from just under the door's top down to a knob a gnome reaches with a hop.
        private const float HornRoofZ = -0.6f;
        private const float CordBesideDoor = 0.15f;
        private const float CordBelowDoorTop = 0.1f;
        private const float HornKnobHeight = 0.85f;
        // The open hood (RepairPropModels.OpenHood): bay half width (the engine is 0.75 m deep), lid angle from the hood.
        private const float HoodBayHalfWidth = 0.52f;
        private const float HoodOpenDegrees = 115f; // Past the vertical: the lid's hinge end clears the engine's front.
        // Where the camper stands to use each spot (car-relative, on the ground): in front of the car, beside the door, beside the
        // exhaust. The bench's is in front of its long side, towards the car.
        private static readonly Vector3 HoodStand = new(5.5f, 0f, 0f);
        private static readonly Vector3 DoorStandOut = new(0f, 0f, -1.3f);
        private static readonly Vector3 ExhaustStand = new(-2.7f, 0f, 2.5f);
        private static readonly Vector3 BenchStand = new(0f, 0f, 1.2f);

        [MenuItem("GnoMore/V2/Reparación/Montar la reparación del carro en AlturasRed")]
        public static void Build()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var openedHere = false;
            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                openedHere = true;
            }

            try
            {
                if (BuildIn(scene))
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    Debug.Log($"{LogPrefix} Car repair built in {ScenePath}. The first build after the honey break needs a new NavMesh bake (the old hive on its post left a hole); later rebuilds don't.");
                }
            }
            finally
            {
                if (openedHere)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static bool BuildIn(Scene scene)
        {
            GameObject map = null;
            GameObject oldRoot = null;
            GameObject pranks = null;
            foreach (var sceneRoot in scene.GetRootGameObjects())
            {
                if (sceneRoot.name == RootName)
                    oldRoot = sceneRoot;
                else if (sceneRoot.name == "MapaAlturas")
                    map = sceneRoot;
                else if (sceneRoot.name == "Travesuras" && sceneRoot.activeSelf)
                    pranks = sceneRoot;
            }

            // Everything checked before anything is removed: a failed build leaves the scene as it was.
            if (map == null)
            {
                Debug.LogError($"{LogPrefix} No MapaAlturas in {ScenePath}.");
                return false;
            }

            var car = FindCar(map.transform);
            if (car == null)
            {
                Debug.LogError($"{LogPrefix} No Caravana (with Carroceria) under MapaAlturas.");
                return false;
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(ItemPrefabPath) == null)
            {
                Debug.LogError($"{LogPrefix} No item prefab at {ItemPrefabPath}: the repair items can't be built.");
                return false;
            }

            if (oldRoot != null)
                Object.DestroyImmediate(oldRoot);
            if (pranks != null)
                pranks.SetActive(false); // The repair replaces the old list of pranks.

            // What rides with the car is a scene addition to the map's prefab instance: remove every previous copy (the cone clue
            // used to pile up, one per build).
            var added = new[] { "MotorEnCarro", "MielEnCaravana", "HumoEscape", "Claxon", "PinaEnEscape", "CapoAbierto" };
            for (var i = car.childCount - 1; i >= 0; i--)
                if (System.Array.IndexOf(added, car.GetChild(i).name) >= 0)
                    Object.DestroyImmediate(car.GetChild(i).gameObject);

            var environment = LayerMask.NameToLayer("Environment");
            // The spots only catch the crosshair: on NoCollision nobody bumps into them and they hide nothing from sight.
            var spotLayer = LayerMask.NameToLayer("NoCollision");
            var bodyMaterial = MaterialOf(car.Find("Carroceria"));
            var metalMaterial = MaterialOf(FindDeep(map.transform, "Parrilla")) ?? bodyMaterial;
            var woodMaterial = MaterialOf(FindDeep(map.transform, "Mesa")) ?? metalMaterial;
            var coolerMaterial = MaterialOf(FindDeep(map.transform, "Hielera")) ?? bodyMaterial;

            var rootGo = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            var root = rootGo.transform;
            SetMasterClient(rootGo.AddComponent<NetworkObject>());
            var repair = rootGo.AddComponent<CarRepair>();
            var view = rootGo.AddComponent<CarRepairView>();

            // A · the car: hood and door (the spots are solid boxes a little bigger than what they cover, so the crosshair finds them first).
            var hood = Spot(root, "PuntoCapo", RepairSpotKind.Hood, car.TransformPoint(HoodCentre), car.rotation, HoodSize, spotLayer);
            var doorVisual = car.Find("Carroceria/Puerta");
            var doorPosition = doorVisual != null ? doorVisual.position : car.TransformPoint(new Vector3(0f, 0.8f, -1.17f));
            doorPosition.z -= DoorOut;
            var door = Spot(root, "PuntoPuerta", RepairSpotKind.Door, doorPosition, car.rotation, new Vector3(1.0f, 1.4f, 0.3f), spotLayer);
            // The visible horn a gnome honks at the door (look only: the door spot above stays the interaction).
            Horn(car, doorVisual);
            // The hood stays open the whole match (Bryan, 2026-12-16): the engine at EngineInCar sits in a visible bay.
            OpenHood(car);

            // B · the bench, with the engine's resting point on it.
            var benchFloor = Ground(BenchPosition);
            var benchRotation = Quaternion.Euler(0f, BenchYaw, 0f);
            var bench = new GameObject("BancoTrabajo").transform;
            bench.SetParent(root, false);
            bench.SetPositionAndRotation(benchFloor, benchRotation);
            Solid(bench, "Tablero", new Vector3(0f, 0.86f, 0f), new Vector3(1.9f, 0.08f, 0.9f), environment);
            foreach (var (x, z) in new[] { (-0.85f, -0.38f), (0.85f, -0.38f), (-0.85f, 0.38f), (0.85f, 0.38f) })
                Solid(bench, "Pata", new Vector3(x, 0.41f, z), new Vector3(0.09f, 0.82f, 0.09f), environment);
            RepairPropModels.Bench(bench);
            var benchSpot = Spot(root, "PuntoBanco", RepairSpotKind.Bench, benchFloor + Vector3.up * 0.95f, benchRotation, new Vector3(2.0f, 0.3f, 1.0f), spotLayer);
            var onBench = Point(bench, "MotorEnBanco", new Vector3(0f, 0.9f, 0f));
            var oilOnBench = Point(bench, "AceiteEnBanco", new Vector3(-0.7f, 0.9f, 0.1f));
            var toolsOnBench = Point(bench, "HerramientasEnBanco", new Vector3(0.7f, 0.9f, 0.1f));

            // A child of the car, so it rides with it when it drives away.
            var inCar = new GameObject("MotorEnCarro").transform;
            inCar.SetParent(car, false);
            inCar.localPosition = EngineInCar;

            // The engine: a heavy Carryable that starts in the car (CarRepair pins it there at every match start).
            var engineItem = Item(root, "Motor", "motor", RepairItemKind.Engine, inCar.position, new Vector3(0.9f, 0.68f, 0.62f));
            engineItem.GetComponent<RepairItem>().Configure(RepairItemKind.Engine, 0.7f, true);
            var engine = engineItem.transform;
            RepairPropModels.Engine(engine);

            // C · the tent: oil can and tool box.
            var oil = Item(root, "LataAceite", "lata de aceite", RepairItemKind.Oil, OnNavMesh(OilPosition), new Vector3(0.36f, 0.48f, 0.36f));
            RepairPropModels.OilCan(oil.transform);
            // The hiding places of the tool box: a point each, marked by a small open crate (no collider: the NavMesh stays as it is).
            var hidingRoot = new GameObject("Escondites").transform;
            hidingRoot.SetParent(root, false);
            var toolSpots = new Transform[ToolSpots.Length];
            for (var i = 0; i < ToolSpots.Length; i++)
            {
                var spot = Point(hidingRoot, "Escondite" + (i + 1), Vector3.zero);
                spot.position = OnNavMesh(ToolSpots[i]);
                var crate = Point(spot, "Cajon", new Vector3(0.7f, 0f, 0f));
                RepairPropModels.HidingBin(crate);
                toolSpots[i] = spot;
            }

            var tools = Item(root, "CajaHerramientas", "caja de herramientas", RepairItemKind.Tools, toolSpots[0].position, new Vector3(0.56f, 0.4f, 0.3f));
            RepairPropModels.ToolBox(tools.transform);
            foreach (var item in new[] { engineItem, oil, tools })
            foreach (var t in item.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = item.layer;

            // Exhaust smoke at the snorkel, riding with the car.
            var exhaust = Exhaust(car);

            // The car drives here at the end.
            var departEnd = new GameObject("FinSalida").transform;
            departEnd.SetParent(root, false);
            departEnd.position = DepartEnd;

            // D · the traps: the exhaust spot up on the snorkel, the gnomes' two ingredients and the clues.
            var exhaustSpot = Spot(root, "PuntoEscape", RepairSpotKind.Exhaust, car.TransformPoint(ExhaustPoint), car.rotation, new Vector3(0.6f, 0.6f, 0.6f), spotLayer);

            // The honey break: the jar at home in the caravan, its place on the table, the chair's seat and where he stands to sit.
            // Riding with the car (as the engine's place in it): the hidden jar leaves with the caravan at the end.
            var honeyHome = Point(car, "MielEnCaravana", Vector3.zero);
            honeyHome.gameObject.layer = car.gameObject.layer;
            honeyHome.SetPositionAndRotation(door.transform.position + car.rotation * HoneyInCar + Vector3.down * 0.3f, car.rotation);
            MovePicnic(map.transform);
            var chair = FindNamed(map.transform, ChairName, ChairFallback);
            if (chair == null)
                Debug.LogWarning($"{LogPrefix} No {ChairName} under MapaAlturas: he guards his honey standing, and the chair points use {ChairFallback}.");
            var chairPosition = chair != null ? chair.position : ChairFallback;
            var chairRotation = chair != null ? Quaternion.Euler(0f, chair.eulerAngles.y, 0f) : Quaternion.Euler(0f, -90f, 0f);
            var seatBoard = chair != null ? FindNamed(chair, ChairSeatName, chairPosition) : null;
            var seatTop = seatBoard != null ? TopOf(seatBoard, chairPosition.y + 0.4f) : chairPosition.y + 0.4f;
            if (seatTop < chairPosition.y + 0.2f || seatTop > chairPosition.y + 0.8f)
            {
                Debug.LogWarning($"{LogPrefix} The seat of {ChairName} measures {seatTop - chairPosition.y:0.00} m high: using 0.40 m.");
                seatTop = chairPosition.y + 0.4f;
            }
            // The seat point only with a real chair (with none he stands guard by the table: CarRepair.Seat stays null).
            Transform seat = null;
            if (chair != null)
            {
                seat = Point(root, "SillaCampista", Vector3.zero);
                seat.SetPositionAndRotation(new Vector3(seatBoard != null ? seatBoard.position.x : chairPosition.x, seatTop + HipsOverSeat,
                    seatBoard != null ? seatBoard.position.z : chairPosition.z), chairRotation);
            }
            var honeyOnTable = Point(root, "MielEnMesa", Vector3.zero);
            honeyOnTable.position = TablePoint(map.transform, chairPosition, chairRotation);
            // He stands beside the chair on the side away from the table (the table's end may sit at either side of it). With the
            // table straight in front (AlturasRed), the side away from the caravan's door, so the walk with the honey is seen.
            var side = chairRotation * Vector3.right;
            var tableSide = Vector3.Dot(honeyOnTable.position - chairPosition, side);
            if (Mathf.Abs(tableSide) > 0.1f ? tableSide > 0f : Vector3.Dot(door.transform.position - chairPosition, side) > 0f)
                side = -side;
            var seatStand = Point(root, "PieSilla", Vector3.zero);
            seatStand.position = OnNavMesh(chairPosition + side * StandBesideChair);
            var sitClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(SitClipPath);
            if (sitClip == null)
                Debug.LogWarning($"{LogPrefix} No seated clip at {SitClipPath}: he will watch his honey standing.");
            var honey = Item(root, "TarroMiel", "miel del campista", RepairItemKind.Honey, honeyHome.position, new Vector3(0.3f, 0.34f, 0.3f));
            // Hidden inside the caravan until the master pins it: kinematic from the start, so physics doesn't shoot it out of the
            // car's collider on the first frames (Carryable sets it again as soon as it is pinned or let go).
            if (honey.TryGetComponent<Rigidbody>(out var honeyBody))
                honeyBody.isKinematic = true;
            RepairPropModels.Honeycomb(honey.transform);

            var cone = Item(root, "PinaGigante", "piña gigante", RepairItemKind.Cone, Ground(ConePosition), new Vector3(0.6f, 0.8f, 0.6f));
            // Slow to carry, but a gnome can still hop onto the crate step with it (no tower needed any more).
            cone.GetComponent<RepairItem>().Configure(RepairItemKind.Cone, 0.55f, false);
            RepairPropModels.PineCone(cone.transform, false);
            var pantsMaterial = Tinted(coolerMaterial, new Color(0.55f, 0.45f, 0.3f), "Pantalones");
            var pants = Item(root, "Pantalones", "pantalones del campista", RepairItemKind.Pants, Ground(PantsHome), new Vector3(0.5f, 0.2f, 0.5f));
            Box(pants.transform, "Cintura", new Vector3(0f, 0.08f, 0.18f), new Vector3(0.46f, 0.1f, 0.12f), pantsMaterial, -1);
            Box(pants.transform, "PiernaI", new Vector3(-0.12f, 0.06f, -0.05f), new Vector3(0.18f, 0.08f, 0.42f), pantsMaterial, -1);
            Box(pants.transform, "PiernaD", new Vector3(0.12f, 0.06f, -0.05f), new Vector3(0.18f, 0.08f, 0.42f), pantsMaterial, -1);
            foreach (var item in new[] { honey, cone, pants })
            foreach (var t in item.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = item.layer;

            // Clues the camper can spot: honey dripping off the engine, the cone in the exhaust.
            var honeyClue = new GameObject("MielGoteando");
            honeyClue.transform.SetParent(engine, false);
            honeyClue.layer = engine.gameObject.layer;
            RepairPropModels.HoneyOnEngine(honeyClue.transform);
            honeyClue.SetActive(false);
            var coneClue = new GameObject("PinaEnEscape");
            coneClue.transform.SetParent(car, false);
            coneClue.transform.localPosition = ExhaustPoint + Vector3.up * 0.15f;
            // The same cone at half size, flared and tilted, its lower half sunk in the snorkel.
            var jammed = RepairPropModels.PineCone(coneClue.transform, true);
            jammed.localPosition = Vector3.down * 0.3f;
            jammed.localRotation = Quaternion.Euler(0f, 0f, -14f);
            jammed.localScale = Vector3.one * 0.5f;
            coneClue.SetActive(false);
            var oilSplash = Particles(root, "SalpicaduraAceite", new Color(0.12f, 0.1f, 0.06f), 0.18f, 0f, 3.5f);

            // The ground points where the camper stands for each spot (the bot walks there, not to the spot up on the car).
            Stand(hood, car.TransformPoint(HoodStand));
            Stand(door, door.transform.position + car.rotation * DoorStandOut);
            // The exhaust's stand is the top of the crate step (the camper climbs it too, to unplug the exhaust).
            // On the car's own ground level (not the NavMesh: the previous build's step is still baked in it).
            var stepFloor = car.TransformPoint(ExhaustStand);
            var step = new GameObject("EscalonEscape").transform;
            step.SetParent(root, false);
            step.SetPositionAndRotation(stepFloor, car.rotation);
            Solid(step, "Cajas", new Vector3(0f, ExhaustStepSize.y * 0.5f, 0f), ExhaustStepSize, environment);
            RepairPropModels.CrateStep(step, ExhaustStepSize);
            var stepTop = Point(exhaustSpot.transform, "Pie", Vector3.zero);
            stepTop.position = stepFloor + Vector3.up * ExhaustStepSize.y;
            exhaustSpot.ConfigureStand(stepTop);
            Stand(benchSpot, benchSpot.transform.position + Quaternion.Euler(0f, BenchYaw, 0f) * BenchStand);

            var pinPoints = new Transform[CarRepair.SlotCount];
            pinPoints[CarRepair.SlotEngineInCar] = inCar;
            pinPoints[CarRepair.SlotEngineOnBench] = onBench;
            pinPoints[CarRepair.SlotOil] = oilOnBench;
            pinPoints[CarRepair.SlotTools] = toolsOnBench;
            pinPoints[CarRepair.SlotHoneyHome] = honeyHome;
            pinPoints[CarRepair.SlotHoneyTable] = honeyOnTable;
            repair.Configure(hood, benchSpot, door, exhaustSpot, pinPoints, engineItem.GetComponent<Carryable>(), oil.GetComponent<Carryable>(),
                tools.GetComponent<Carryable>(), new[] { honey.GetComponent<Carryable>(), cone.GetComponent<Carryable>() }, pants.GetComponent<Carryable>());
            repair.ConfigureHoneyBreak(seat, seatStand, sitClip);
            repair.ConfigureHoneySafe(HoneyHideout(root, coolerMaterial), HoneySafeRadius);
            repair.ConfigureToolSpots(toolSpots);
            view.Configure(car, departEnd, exhaust);
            view.ConfigureTraps(honeyClue, coneClue, oilSplash, Cue("SFX_StoneShatter"), Cue("SFX_Horn"));
            view.ConfigureSounds(
                Cue("SFX_MissionStep"),
                Cue("SFX_StatueBoom"),
                Cue("SFX_StatueBoom"),
                Cue("SFX_Horn"));

            // The feel of the work (Docs/tareas-flujo-campista-gnomos.md T-J1, T-J2, T-J4, T-J5): dust, sparks and the engine's cough.
            var dust = Particles(root, "PolvoTrabajo", new Color(0.88f, 0.8f, 0.66f, 0.95f), 0.8f, 0f, 2.2f);
            var dustMain = dust.main;
            dustMain.gravityModifier = 0.1f;
            var dustShape = dust.shape;
            dustShape.radius = 0.5f;
            var sparks = Particles(root, "ChispasTrabajo", new Color(1f, 0.92f, 0.45f), 0.15f, 0f, 5f);
            var sparksMain = sparks.main;
            sparksMain.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            var cough = Particles(root, "TosMotor", new Color(0.16f, 0.15f, 0.15f, 0.95f), 0.9f, 0f, 2f);
            var coughMain = cough.main;
            coughMain.gravityModifier = -0.2f;
            var juice = rootGo.AddComponent<RepairJuice>();
            juice.Configure(dust, sparks, cough, Cue("SFX_LogDrop"), Cue("SFX_CeramicClink"), Cue("SFX_LandCamper"), Cue("SFX_FireExtinguish"));

            var hud = new GameObject("RepairHUD");
            hud.transform.SetParent(root, false);
            hud.AddComponent<RepairHUD>();
            return true;
        }

        // His chair, the table and its legs, the other chair and the cooler: at their prefab places plus PicnicShift (idempotent).
        private static void MovePicnic(Transform map)
        {
            var moved = 0;
            foreach (var t in map.GetComponentsInChildren<Transform>(true))
            {
                if (t.parent == null || t.parent.name != CampBaseName)
                    continue;
                var index = System.Array.IndexOf(PicnicNames, t.name);
                if (index < 0)
                    continue;

                Undo.RecordObject(t, "Move picnic");
                t.localPosition = PicnicHome[index] + PicnicShift;
                if (PrefabUtility.IsPartOfPrefabInstance(t))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                moved++;
            }

            if (moved < PicnicNames.Length)
                Debug.LogWarning($"{LogPrefix} Moved {moved} of {PicnicNames.Length} picnic pieces (chair, table, cooler) under {CampBaseName}: check the camp's names.");
        }

        // The gnomes' hiding place for his honey: a point on the walkable ground with a small ring of stones around it (no colliders:
        // nothing to trip on, and the jar rests on the ground inside it).
        private static Transform HoneyHideout(Transform root, Material stoneSource)
        {
            var hideout = Point(root, "EsconditeMiel", Vector3.zero);
            hideout.position = OnNavMesh(HoneySafePosition);
            var stone = Tinted(stoneSource, new Color(0.52f, 0.5f, 0.47f), "PiedraEscondite");
            const int stones = 7;
            for (var i = 0; i < stones; i++)
            {
                var angle = i * Mathf.PI * 2f / stones;
                var size = 0.22f + 0.06f * (i % 3);
                var at = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (HoneySafeRadius * 0.85f) + Vector3.up * (size * 0.3f);
                var piece = Box(hideout, "Piedra", at, new Vector3(size, size * 0.6f, size * 0.8f), stone, -1);
                piece.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg + 25f * (i % 2), 8f * (i % 3 - 1));
            }

            return hideout;
        }

        private static Transform FindCar(Transform map)
        {
            foreach (var t in map.GetComponentsInChildren<Transform>(true))
                if (t.name == "Caravana" && t.Find("Carroceria") != null && t.gameObject.activeInHierarchy)
                    return t;
            return null;
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (var t in parent.GetComponentsInChildren<Transform>(true))
                if (t.name == name && t.GetComponent<Renderer>() != null)
                    return t;
            return null;
        }

        // The nearest transform with this name (any, with or without a renderer); null when there is none.
        private static Transform FindNamed(Transform parent, string name, Vector3 near)
        {
            Transform best = null;
            var bestDistance = float.MaxValue;
            foreach (var t in parent.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != name)
                    continue;
                var d = (t.position - near).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = t;
                }
            }

            return best;
        }

        // The top of a piece of furniture.
        private static float TopOf(Transform t, float fallback) => WorldBounds(t, out var bounds) ? bounds.max.y : fallback;

        // World box of a piece of furniture from its meshes (or, with none, its box colliders), measured from the assets: the layout
        // boxes of the camp (Mesa, Asiento) have their renderers switched off, and a disabled renderer reports empty bounds.
        private static bool WorldBounds(Transform t, out Bounds bounds)
        {
            bounds = default;
            var found = false;
            foreach (var filter in t.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null)
                    Encapsulate(ref bounds, ref found, filter.transform, filter.sharedMesh.bounds);
            if (!found)
                foreach (var box in t.GetComponentsInChildren<BoxCollider>(true))
                    Encapsulate(ref bounds, ref found, box.transform, new Bounds(box.center, box.size));
            return found;
        }

        private static void Encapsulate(ref Bounds bounds, ref bool found, Transform owner, Bounds local)
        {
            for (var i = 0; i < 8; i++)
            {
                var corner = owner.TransformPoint(local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f)));
                if (found)
                    bounds.Encapsulate(corner);
                else
                {
                    bounds = new Bounds(corner, Vector3.zero);
                    found = true;
                }
            }
        }

        // The honey's place on the camp table: on its top, at the end nearest his chair, so he has it at hand while he sits.
        private const float TableMaxDistance = 3f;

        private static Vector3 TablePoint(Transform map, Vector3 chair, Quaternion chairRotation)
        {
            var table = FindNamed(map, TableName, chair);
            if (table == null || (table.position - chair).sqrMagnitude > TableMaxDistance * TableMaxDistance
                || !WorldBounds(table, out var bounds) || bounds.max.y < chair.y + 0.3f || bounds.max.y > chair.y + 1.5f)
            {
                Debug.LogWarning($"{LogPrefix} No {TableName} by the chair (within {TableMaxDistance} m, 0.3-1.5 m high): the honey waits on a point in front of it.");
                return chair + chairRotation * Vector3.forward * 0.6f + Vector3.up * 0.72f;
            }

            // The table's point nearest the chair, pulled back in from that edge.
            var edge = bounds.ClosestPoint(new Vector3(chair.x, bounds.max.y, chair.z));
            var inward = new Vector3(bounds.center.x - edge.x, 0f, bounds.center.z - edge.z);
            var point = edge + (inward.sqrMagnitude > 0.0001f ? inward.normalized * HoneyFromTableEnd : Vector3.zero);
            point.y = bounds.max.y;
            return point;
        }

        private static Material MaterialOf(Transform t)
        {
            if (t == null)
                return null;
            var renderer = t.GetComponent<Renderer>() ?? t.GetComponentInChildren<Renderer>();
            return renderer != null ? renderer.sharedMaterial : null;
        }

        private static Vector3 Ground(Vector3 at)
        {
            var mask = LayerMask.GetMask("Environment");
            return Physics.Raycast(new Vector3(at.x, at.y + 20f, at.z), Vector3.down, out var hit, 60f, mask) ? hit.point : at;
        }

        private static void Stand(RepairSpot spot, Vector3 at)
        {
            var stand = Point(spot.transform, "Pie", Vector3.zero);
            stand.position = OnNavMesh(new Vector3(at.x, 0f, at.z));
            spot.ConfigureStand(stand);
        }

        private static RepairSpot Spot(Transform parent, string name, RepairSpotKind kind, Vector3 position, Quaternion rotation, Vector3 size, int layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.layer = layer;
            go.AddComponent<BoxCollider>().size = size;
            var spot = go.AddComponent<RepairSpot>();
            spot.Configure(kind);
            return spot;
        }

        // The horn: trumpets on the roof above the door, the pull cord from an eyelet beside the door's hinge. Measured from the
        // door's mesh and the car's colliders, so it follows the caravan if it changes.
        // The open hood on the cab, from the caravan's own hood measures (prefab space = car space).
        private static void OpenHood(Transform car)
        {
            var (back, front, top) = CaravanCartoonBuilder.Hood;
            RepairPropModels.OpenHood(car, back, front, top, HoodBayHalfWidth, HoodOpenDegrees);
        }

        private static void Horn(Transform car, Transform doorVisual)
        {
            var door = doorVisual != null ? doorVisual.GetComponent<MeshFilter>() : null;
            if (door == null || door.sharedMesh == null)
            {
                Debug.LogWarning($"{LogPrefix} No Carroceria/Puerta mesh: the horn is not built.");
                return;
            }

            var bounds = door.sharedMesh.bounds;
            var min = Vector3.positiveInfinity;
            var max = Vector3.negativeInfinity;
            for (var i = 0; i < 8; i++)
            {
                var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                var local = car.InverseTransformPoint(door.transform.TransformPoint(corner));
                min = Vector3.Min(min, local);
                max = Vector3.Max(max, local);
            }

            var x = (min.x + max.x) * 0.5f;
            var roof = new Vector3(x, RoofHeight(car, new Vector3(x, 0f, HornRoofZ)), HornRoofZ);
            var eyelet = new Vector3(min.x - CordBesideDoor, max.y - CordBelowDoorTop, min.z - 0.02f);
            RepairPropModels.Horn(car, roof, eyelet, HornKnobHeight);
        }

        // Highest point of the car (local y) under a car-local point: its colliders first, the body's bounds if none is hit.
        private static float RoofHeight(Transform car, Vector3 local)
        {
            Physics.SyncTransforms();
            var best = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(car.TransformPoint(local + Vector3.up * 10f), -car.up, 20f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.transform.IsChildOf(car))
                    best = Mathf.Max(best, car.InverseTransformPoint(hit.point).y);
            if (float.IsNegativeInfinity(best))
            {
                var body = car.Find("Carroceria").GetComponent<Renderer>();
                best = car.InverseTransformPoint(body.bounds.max).y;
            }

            return best;
        }

        // A collider-only block (the props' look is RepairPropModels; the collision boxes stay what they were).
        private static void Solid(Transform parent, string name, Vector3 localPosition, Vector3 size, int layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.layer = layer;
            go.AddComponent<BoxCollider>().size = size;
        }

        // The walkable ground nearest to a layout point (under the camp's giant plants a ray from above would land on a leaf).
        private static Vector3 OnNavMesh(Vector3 at)
        {
            if (UnityEngine.AI.NavMesh.SamplePosition(at + Vector3.up * 0.5f, out var hit, 2f, UnityEngine.AI.NavMesh.AllAreas))
                return hit.position;

            Debug.LogWarning($"{LogPrefix} No NavMesh near {at}: placed with a ray instead.");
            return Ground(at);
        }

        private static Transform Point(Transform parent, string name, Vector3 localPosition)
        {
            var point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.localPosition = localPosition;
            return point;
        }

        private const string ItemPrefabPath = "Assets/_Project/Prefabs/Items/Matches.prefab";

        private static GameObject Item(Transform parent, string name, string displayName, RepairItemKind kind, Vector3 position, Vector3 box)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ItemPrefabPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            go.transform.SetParent(parent, false);
            var matches = go.GetComponent<BetterTogether.Fireplace.Matches>();
            if (matches != null)
                Object.DestroyImmediate(matches);
            for (var i = go.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(go.transform.GetChild(i).gameObject);

            var carryable = new SerializedObject(go.GetComponent<Carryable>());
            carryable.FindProperty("_displayName").stringValue = displayName;
            carryable.ApplyModifiedPropertiesWithoutUndo();
            var collider = go.GetComponent<BoxCollider>();
            collider.size = box;
            collider.center = new Vector3(0f, box.y * 0.5f, 0f);
            go.AddComponent<RepairItem>().Configure(kind);
            SetMasterClient(go.GetComponent<NetworkObject>());
            go.transform.SetPositionAndRotation(position + Vector3.up * 0.02f, Quaternion.identity);
            return go;
        }

        private static ParticleSystem Exhaust(Transform car)
        {
            var go = new GameObject("HumoEscape");
            go.transform.SetParent(car, false);
            go.layer = car.gameObject.layer;
            go.transform.localPosition = ExhaustPoint;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 5f;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.12f, 0.12f, 0.13f, 0.9f), new Color(0.3f, 0.3f, 0.32f, 0.85f));
            main.gravityModifier = -0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 25f;
            shape.radius = 0.12f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 2.4f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;

            // The campfire's smoke puff material (URP particle shader).
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            var fireplace = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Fireplace.prefab");
            var puff = fireplace != null ? fireplace.transform.Find("FeelSmokePuff") : null;
            var puffRenderer = puff != null ? puff.GetComponent<ParticleSystemRenderer>() : null;
            if (puffRenderer != null)
                renderer.sharedMaterial = puffRenderer.sharedMaterial;
            else
                Debug.LogWarning($"{LogPrefix} No smoke material found on Fireplace/FeelSmokePuff: the exhaust uses the default.");
            return ps;
        }

        private static Material Tinted(Material source, Color color, string name)
        {
            // A per-scene copy saved next to the scene would be cleaner; the builder keeps a small asset per tint instead.
            var path = $"Assets/_Project/Materials/V2/Reparacion_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                System.IO.Directory.CreateDirectory("Assets/_Project/Materials/V2");
                AssetDatabase.CreateAsset(material, path);
            }

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        // A small particle system: a looping swarm (rate > 0, driven by the view) or a one-shot splash (rate 0, emitted by the view).
        private static ParticleSystem Particles(Transform parent, string name, Color color, float size, float rate, float speed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
            main.startColor = color;
            main.gravityModifier = rate > 0f ? 0f : 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            // Emitted on demand far from its own transform: with automatic culling its empty bounds look off screen, the system pauses
            // and nothing ever shows.
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            emission.enabled = rate <= 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = rate > 0f ? 0.6f : 0.2f;
            if (rate > 0f)
            {
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = 2.5f;
                noise.frequency = 1.5f;
            }

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            // The campfire's puff material (URP particle shader), tinted by the start colour.
            var fireplace = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Fireplace.prefab");
            var puff = fireplace != null ? fireplace.transform.Find("FeelSmokePuff") : null;
            if (puff != null && puff.TryGetComponent<ParticleSystemRenderer>(out var puffRenderer))
                renderer.sharedMaterial = puffRenderer.sharedMaterial;
            return ps;
        }

        private static Transform Box(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material, int colliderLayer)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = size;
            if (material != null)
                go.GetComponent<Renderer>().sharedMaterial = material;
            if (colliderLayer >= 0)
                go.layer = colliderLayer;
            else
                Object.DestroyImmediate(go.GetComponent<Collider>());
            return go.transform;
        }

        private static BetterTogether.Audio.SoundCue Cue(string name) =>
            AssetDatabase.LoadAssetAtPath<BetterTogether.Audio.SoundCue>($"Assets/_Project/Audio/SFX/{name}.asset");

        /// <summary>Flags a NetworkObject as arbitrated by the master client (it migrates), never destroyed when its authority leaves.</summary>
        private static void SetMasterClient(NetworkObject networkObject)
        {
            if (networkObject == null)
                return;
            var flags = new SerializedObject(networkObject).FindProperty("Flags");
            if (flags == null)
                return;
            flags.intValue |= (int)NetworkObjectFlags.MasterClientObject;
            flags.intValue &= ~(int)NetworkObjectFlags.AllowStateAuthorityOverride;
            flags.intValue &= ~(int)NetworkObjectFlags.DestroyWhenStateAuthorityLeaves;
            flags.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
