// V2 editor tool: GnoMore > V2 > Reparación > Montar la reparación del carro en AlturasRed (with the traps, the spare tyre and the
// camper's trousers of phases 2-4).
// Adds the car repair of Docs/diseno-partida.md (phase 1) to Scenes/V2/AlturasRed.unity without touching the map prefab: a master
// client object with CarRepair + CarRepairView, the camper's spots (hood, bench, door, four tyres), a work bench, an engine block,
// the oil drum and the air pump (scene Carryables made from Prefabs/Items/Matches, like the burrow key), the exhaust smoke and the
// repair HUD. It turns off the old list of pranks (scene root "Travesuras"), which the repair replaces. Idempotent: the previous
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
        private static readonly Vector3 OilPosition = new(-6.6f, 0f, 5.3f);   // C: in front of the tent (-7.5, 0, 3.5).
        private static readonly Vector3 PumpPosition = new(-8.4f, 0f, 5.3f);
        private static readonly Vector3 DepartEnd = new(26f, 0f, 5f);         // The car root drives here (out of the level, +x).
        private static readonly Vector3 SparePosition = new(-4.8f, 0f, 5.3f); // The spare tyre, by the tent.
        private static readonly Vector3 PantsHome = new(-7.5f, 0f, 6.6f);     // The trousers rest hidden by the tent until they fly off.
        // The gnomes' ingredients (Docs/diseno-partida.md §6), on their side of the camp.
        private static readonly Vector3 HivePosition = new(6f, 0f, -8f);      // T1: the honey jar up on a hive post (a tower reaches it).
        private const float HiveHeight = 1.9f;
        private static readonly Vector3 ConePosition = new(-8f, 0f, -9f);     // T2: the giant pine cone under a pine.
        private static readonly Vector3 ThistlePosition = new(9f, 0f, -5f);   // T3: the thistle patch.

        // Car-relative points (local to the Caravana root).
        // Above the front tyres (their tops are at 1.11 m), so the crosshair finds the tyres below it.
        private static readonly Vector3 HoodCentre = new(3.4f, 1.65f, 0f);
        private static readonly Vector3 HoodSize = new(2.3f, 0.9f, 2.6f);
        private static readonly Vector3 EngineInCar = new(3.2f, 1.05f, 0f);
        private static readonly Vector3 ExhaustPoint = new(-2.7f, 2.75f, 1.2f); // Up on the snorkel at the back (design T2: needs a tower).
        private const float DoorOut = 0.12f;
        private const float PumpOut = 0.8f;

        private static readonly string[] TyreNames = { "Rueda_DD", "Rueda_DI", "Rueda_TD", "Rueda_TI" };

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
                    Debug.Log($"{LogPrefix} Car repair built in {ScenePath}.");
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
            foreach (var sceneRoot in scene.GetRootGameObjects())
            {
                if (sceneRoot.name == RootName)
                    Object.DestroyImmediate(sceneRoot);
                else if (sceneRoot.name == "MapaAlturas")
                    map = sceneRoot;
                else if (sceneRoot.name == "Travesuras" && sceneRoot.activeSelf)
                    sceneRoot.SetActive(false); // The repair replaces the old list of pranks.
            }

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

            // The two points that ride with the car are scene additions to the map's prefab instance: remove the previous ones.
            foreach (var added in new[] { "MotorEnCarro", "HumoEscape" })
            {
                var old = car.Find(added);
                if (old != null)
                    Object.DestroyImmediate(old.gameObject);
            }

            var environment = LayerMask.NameToLayer("Environment");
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

            // A · the car: hood, door and tyres (the spots are solid boxes a little bigger than what they cover, so the crosshair finds them first).
            var hood = Spot(root, "PuntoCapo", RepairSpotKind.Hood, 0, car.TransformPoint(HoodCentre), car.rotation, HoodSize, environment);
            var doorVisual = car.Find("Carroceria/Puerta");
            var doorPosition = doorVisual != null ? doorVisual.position : car.TransformPoint(new Vector3(0f, 0.8f, -1.17f));
            doorPosition.z -= DoorOut;
            var door = Spot(root, "PuntoPuerta", RepairSpotKind.Door, 0, doorPosition, car.rotation, new Vector3(1.0f, 1.4f, 0.3f), environment);

            var tyreSpots = new RepairSpot[CarRepair.TyreCount];
            var tyreVisuals = new Transform[CarRepair.TyreCount];
            var pumpPoints = new Transform[CarRepair.TyreCount];
            for (var i = 0; i < CarRepair.TyreCount; i++)
            {
                var tyre = car.Find(TyreNames[i]);
                if (tyre == null)
                {
                    Debug.LogError($"{LogPrefix} No {TyreNames[i]} on the car.");
                    Object.DestroyImmediate(rootGo);
                    return false;
                }

                tyreVisuals[i] = tyre;
                var outward = Mathf.Sign(tyre.position.z - car.position.z);
                tyreSpots[i] = Spot(root, "PuntoLlanta_" + TyreNames[i], RepairSpotKind.Tyre, i, tyre.position, car.rotation, new Vector3(1.25f, 1.25f, 0.6f), environment);
                var pumpPoint = new GameObject("BombaEn_" + TyreNames[i]).transform;
                pumpPoint.SetParent(root, false);
                pumpPoint.SetPositionAndRotation(Ground(tyre.position + Vector3.forward * (outward * PumpOut)), car.rotation);
                pumpPoints[i] = pumpPoint;
            }

            // B · the bench, with the engine's resting point on it.
            var benchFloor = Ground(BenchPosition);
            var benchRotation = Quaternion.Euler(0f, BenchYaw, 0f);
            var bench = new GameObject("BancoTrabajo").transform;
            bench.SetParent(root, false);
            bench.SetPositionAndRotation(benchFloor, benchRotation);
            Box(bench, "Tablero", new Vector3(0f, 0.86f, 0f), new Vector3(1.9f, 0.08f, 0.9f), woodMaterial, environment);
            foreach (var (x, z) in new[] { (-0.85f, -0.38f), (0.85f, -0.38f), (-0.85f, 0.38f), (0.85f, 0.38f) })
                Box(bench, "Pata", new Vector3(x, 0.41f, z), new Vector3(0.09f, 0.82f, 0.09f), woodMaterial, environment);
            var benchSpot = Spot(root, "PuntoBanco", RepairSpotKind.Bench, 0, benchFloor + Vector3.up * 0.95f, benchRotation, new Vector3(2.0f, 0.3f, 1.0f), environment);
            var onBench = new GameObject("MotorEnBanco").transform;
            onBench.SetParent(bench, false);
            onBench.localPosition = new Vector3(0f, 0.9f, 0f);

            // A child of the car, so it rides with it when it drives away.
            var inCar = new GameObject("MotorEnCarro").transform;
            inCar.SetParent(car, false);
            inCar.localPosition = EngineInCar;

            var engine = Engine(root, bodyMaterial, metalMaterial);
            engine.SetPositionAndRotation(inCar.position, inCar.rotation);

            // C · the tent: oil drum and pump.
            var oil = Item(root, "BidonAceite", "bidón de aceite", RepairItemKind.Oil, Ground(OilPosition), new Vector3(0.42f, 0.56f, 0.42f));
            Cylinder(oil.transform, "Bidon", new Vector3(0f, 0.28f, 0f), new Vector3(0.4f, 0.27f, 0.4f), coolerMaterial);
            Cylinder(oil.transform, "Tapa", new Vector3(0.1f, 0.57f, 0.05f), new Vector3(0.08f, 0.03f, 0.08f), metalMaterial);
            var pump = Item(root, "BombaAire", "bomba de aire", RepairItemKind.Pump, Ground(PumpPosition), new Vector3(0.5f, 0.5f, 0.32f));
            Box(pump.transform, "Cuerpo", new Vector3(0f, 0.2f, 0f), new Vector3(0.46f, 0.32f, 0.28f), bodyMaterial, -1);
            Box(pump.transform, "Asa", new Vector3(0f, 0.43f, 0f), new Vector3(0.3f, 0.05f, 0.05f), metalMaterial, -1);
            Cylinder(pump.transform, "Manometro", new Vector3(0.12f, 0.3f, -0.15f), new Vector3(0.12f, 0.02f, 0.12f), coolerMaterial, Quaternion.Euler(90f, 0f, 0f));
            foreach (var t in oil.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = oil.layer;
            foreach (var t in pump.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = pump.layer;

            // Exhaust smoke at the snorkel, riding with the car.
            var exhaust = Exhaust(car);

            // The car drives here at the end.
            var departEnd = new GameObject("FinSalida").transform;
            departEnd.SetParent(root, false);
            departEnd.position = DepartEnd;

            // D · the traps: the exhaust spot up on the snorkel, the spare tyre, the gnomes' three ingredients and the clues.
            var exhaustSpot = Spot(root, "PuntoEscape", RepairSpotKind.Exhaust, 0, car.TransformPoint(ExhaustPoint), car.rotation, new Vector3(0.6f, 0.6f, 0.6f), environment);
            var spare = Item(root, "LlantaRepuesto", "llanta de repuesto", RepairItemKind.SpareTyre, Ground(SparePosition), new Vector3(0.8f, 0.8f, 0.3f));
            Cylinder(spare.transform, "Llanta", new Vector3(0f, 0.4f, 0f), new Vector3(0.78f, 0.13f, 0.78f), MaterialOf(car.Find(TyreNames[0])) ?? metalMaterial, Quaternion.Euler(90f, 0f, 0f));

            var hiveFloor = Ground(HivePosition);
            var hive = new GameObject("Colmena").transform;
            hive.SetParent(root, false);
            hive.position = hiveFloor;
            Box(hive, "Poste", new Vector3(0f, HiveHeight * 0.5f, 0f), new Vector3(0.25f, HiveHeight, 0.25f), woodMaterial, environment);
            Box(hive, "Repisa", new Vector3(0f, HiveHeight, 0f), new Vector3(0.7f, 0.06f, 0.7f), woodMaterial, environment);
            var honeyMaterial = Tinted(coolerMaterial, new Color(0.95f, 0.62f, 0.1f), "Miel");
            var honey = Item(root, "TarroMiel", "tarro de miel", RepairItemKind.Honey, hiveFloor + Vector3.up * (HiveHeight + 0.03f), new Vector3(0.3f, 0.34f, 0.3f));
            Cylinder(honey.transform, "Tarro", new Vector3(0f, 0.16f, 0f), new Vector3(0.26f, 0.16f, 0.26f), honeyMaterial);

            var greenMaterial = Tinted(coolerMaterial, new Color(0.25f, 0.5f, 0.2f), "Cardo");
            var coneMaterial = Tinted(woodMaterial, new Color(0.45f, 0.28f, 0.14f), "Pina");
            var cone = Item(root, "PinaGigante", "piña gigante", RepairItemKind.Cone, Ground(ConePosition), new Vector3(0.6f, 0.8f, 0.6f));
            cone.GetComponent<RepairItem>().Configure(RepairItemKind.Cone, 0.55f, true);
            Cylinder(cone.transform, "Pina", new Vector3(0f, 0.4f, 0f), new Vector3(0.55f, 0.4f, 0.55f), coneMaterial);
            var thistle = Item(root, "Cardo", "cardo", RepairItemKind.Thistle, Ground(ThistlePosition), new Vector3(0.36f, 0.4f, 0.36f));
            foreach (var angle in new[] { 0f, 60f, 120f })
                Box(thistle.transform, "Espina", new Vector3(0f, 0.2f, 0f), new Vector3(0.05f, 0.4f, 0.34f), greenMaterial, -1).localRotation = Quaternion.Euler(25f, angle, 0f);
            var pantsMaterial = Tinted(coolerMaterial, new Color(0.55f, 0.45f, 0.3f), "Pantalones");
            var pants = Item(root, "Pantalones", "pantalones del campista", RepairItemKind.Pants, Ground(PantsHome), new Vector3(0.5f, 0.2f, 0.5f));
            Box(pants.transform, "Cintura", new Vector3(0f, 0.08f, 0.18f), new Vector3(0.46f, 0.1f, 0.12f), pantsMaterial, -1);
            Box(pants.transform, "PiernaI", new Vector3(-0.12f, 0.06f, -0.05f), new Vector3(0.18f, 0.08f, 0.42f), pantsMaterial, -1);
            Box(pants.transform, "PiernaD", new Vector3(0.12f, 0.06f, -0.05f), new Vector3(0.18f, 0.08f, 0.42f), pantsMaterial, -1);
            foreach (var item in new[] { spare, honey, cone, thistle, pants })
            foreach (var t in item.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = item.layer;

            // Clues the camper can spot: honey dripping off the engine, the cone in the exhaust, the thistle under a tyre.
            var honeyClue = Box(engine, "MielGoteando", new Vector3(0f, 0.6f, 0f), new Vector3(0.6f, 0.06f, 0.4f), honeyMaterial, -1).gameObject;
            Box(honeyClue.transform, "Gota", new Vector3(0.3f, -4f, 0.4f), new Vector3(0.15f, 6f, 0.2f), honeyMaterial, -1);
            honeyClue.SetActive(false);
            var coneClue = new GameObject("PinaEnEscape");
            coneClue.transform.SetParent(car, false);
            coneClue.transform.localPosition = ExhaustPoint + Vector3.up * 0.15f;
            Cylinder(coneClue.transform, "Pina", Vector3.zero, new Vector3(0.4f, 0.28f, 0.4f), coneMaterial);
            coneClue.SetActive(false);
            var thistleClue = new GameObject("CardoBajoLlanta");
            thistleClue.transform.SetParent(root, false);
            thistleClue.transform.position = Ground(car.Find(TyreNames[0]).position);
            foreach (var angle in new[] { 0f, 60f, 120f })
                Box(thistleClue.transform, "Espina", new Vector3(0f, 0.12f, 0f), new Vector3(0.04f, 0.26f, 0.28f), greenMaterial, -1).localRotation = Quaternion.Euler(30f, angle, 0f);
            thistleClue.SetActive(false);
            var swarm = Particles(root, "Enjambre", new Color(0.98f, 0.82f, 0.1f), 0.09f, 40f, 0.6f);
            var honeySplash = Particles(root, "SalpicaduraMiel", new Color(0.95f, 0.6f, 0.08f), 0.18f, 0f, 3.5f);

            repair.Configure(hood, benchSpot, door, tyreSpots, pumpPoints, oil.GetComponent<Carryable>(), pump.GetComponent<Carryable>());
            repair.ConfigureTraps(exhaustSpot, spare.GetComponent<Carryable>(),
                new[] { honey.GetComponent<Carryable>(), cone.GetComponent<Carryable>(), thistle.GetComponent<Carryable>() });
            view.ConfigureTraps(honeyClue, coneClue, thistleClue, swarm, honeySplash, Cue("SFX_StoneShatter"), Cue("SFX_Swarm"));
            repair.ConfigurePants(pants.GetComponent<Carryable>());
            view.ConfigureMolestias(Cue("SFX_FireExtinguish"), Cue("SFX_Horn"));
            view.Configure(engine, inCar, onBench, car, departEnd, tyreVisuals, exhaust);
            view.ConfigureSounds(
                Cue("SFX_MissionStep"),
                Cue("SFX_StatueBoom"),
                Cue("SFX_StoneShatter"),
                Cue("SFX_Horn"));

            var hud = new GameObject("RepairHUD");
            hud.transform.SetParent(root, false);
            hud.AddComponent<RepairHUD>();
            return true;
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

        private static RepairSpot Spot(Transform parent, string name, RepairSpotKind kind, int index, Vector3 position, Quaternion rotation, Vector3 size, int layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.layer = layer;
            go.AddComponent<BoxCollider>().size = size;
            var spot = go.AddComponent<RepairSpot>();
            spot.Configure(kind, index);
            return spot;
        }

        private static Transform Engine(Transform parent, Material body, Material metal)
        {
            var engine = new GameObject("Motor").transform;
            engine.SetParent(parent, false);
            Box(engine, "Bloque", new Vector3(0f, 0.22f, 0f), new Vector3(0.9f, 0.44f, 0.62f), metal, -1);
            Box(engine, "Culata", new Vector3(0f, 0.5f, 0f), new Vector3(0.78f, 0.14f, 0.5f), body, -1);
            Cylinder(engine, "Filtro", new Vector3(0.1f, 0.62f, 0f), new Vector3(0.34f, 0.05f, 0.34f), metal);
            Cylinder(engine, "Polea", new Vector3(0.48f, 0.22f, 0f), new Vector3(0.26f, 0.03f, 0.26f), body, Quaternion.Euler(0f, 0f, 90f));
            return engine;
        }

        private static GameObject Item(Transform parent, string name, string displayName, RepairItemKind kind, Vector3 position, Vector3 box)
        {
            const string prefabPath = "Assets/_Project/Prefabs/Items/Matches.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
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

        private static void Cylinder(Transform parent, string name, Vector3 localPosition, Vector3 scale, Material material) =>
            Cylinder(parent, name, localPosition, scale, material, Quaternion.identity);

        private static void Cylinder(Transform parent, string name, Vector3 localPosition, Vector3 scale, Material material, Quaternion rotation)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            if (material != null)
                go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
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
