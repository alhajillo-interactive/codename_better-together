// V2 editor tool: GnoMore/V2/Construir Alturas tutorial en red (and, through BuildMatch, Construir Alturas en red: AlturasRed is built
// the same way). Builds Scenes/V2/AlturasTutorial.unity: the match scene of Alturas
// (same copy of CampClaro as AlturasRed) with the gnomes' mushroom house built in, the gnomes spawning inside it and a TutorialBurrow
// marker (the match clock waits until every gnome is out; the bots show the stations). The way out is the round door (Bryan
// 2026-12-01): the key mushroom (a networked Carryable, AlturasDressing.NetworkKey) goes up a tower of three onto the central trunk
// (BurrowKeySlot) and the door opens; the door leaf carves the NavMesh instead of being baked into it, so the doorway is walkable
// once it swings open. Then it places the pranks, bakes the Gnomo NavMesh, generates the scene's own height graph
// (Resources/BotHeightGraph_AlturasTutorial) and makes it the gameplay scene of MainMenu ("Usar AlturasRed como nivel de juego" goes
// back). Idempotent: the scene is remade every time.
using System.Collections.Generic;
using BetterTogether.Match;
using BetterTogether.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace BetterTogether.EditorTools.V2
{
    public static class AlturasTutorialBuilder
    {
        internal const string SceneName = "AlturasTutorial";
        private const string ScenePath = "Assets/_Project/Scenes/V2/" + SceneName + ".unity";
        private const string LogPrefix = "[AlturasTutorialBuilder]";

        // Balance of the tutorial (seconds, metres).
        private const float MaxHoldSeconds = 180f;   // The clock starts anyway after this.
        private const float ExitMargin = 0.35f;      // Past the wall (on the ground) or the rim of the cap by this much = out of the house.
        private const float CapHeight = 0.9f;        // Within the cap radius, higher than this is still on the cap (the rim is at 1.3 m).
        private const float FootClearance = 0.5f;    // A station's foot stands this far in front of it.
        private const float SpawnClear = 0.35f;      // A gnome spawn keeps this far from any collider (and from the other spawns).

        // Gnome spawn candidates inside the house, (radius, angle): the south side of the room, where the look-dev player starts
        // (facing the gallery). The first eight that are clear of props, the trunk and the key's cushion are used.
        private static readonly Vector2[] Spawns =
        {
            new(1.6f, 240f), new(1.9f, 255f), new(2.2f, 235f), new(1.7f, 270f), new(2.5f, 250f), new(2.2f, 280f),
            new(2.8f, 240f), new(1.5f, 290f), new(2.9f, 262f), new(2.6f, 295f), new(3.2f, 250f), new(1.9f, 305f),
            new(3.3f, 235f), new(2.4f, 220f), new(3.0f, 285f), new(1.6f, 320f),
        };

        [MenuItem("GnoMore/V2/Construir Alturas tutorial en red")]
        public static void Build() => BuildMatch(ScenePath);

        /// <summary>
        /// The whole match scene with the burrow (Bryan 2026-12-01: "una escena con todo integrado para probar"): the level dressed
        /// like Alturas, the house with its key and door, gnome spawns inside, bots filling the gnome seats, the burrow marker, the
        /// pranks and the bots' height graph; then it becomes MainMenu's gameplay scene. Used for AlturasTutorial and AlturasRed.
        /// </summary>
        internal static void BuildMatch(string scenePath)
        {
            BurrowLayout.ForceInNetwork = true;
            bool built;
            try
            {
                built = HeightsBlockoutBuilder.BuildNetworkScene(scenePath, Setup);
            }
            finally
            {
                BurrowLayout.ForceInNetwork = false;
            }

            if (!built)
                return;

            AlturasTravesurasBuilder.Place();
            HeightGraphBuilder.Generate();
            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"{LogPrefix} {scenePath} built with the bots' graph.");
            GameplaySceneSetup.SetGameplayScene(scenePath);
        }

        // Runs inside BuildNetworkScene, after the level and the default spawns, before the NavMesh bake.
        private static void Setup(Transform level)
        {
            BurrowMatch(level);
            var centre = BurrowLayout.Centre;

            // The tutorial is played with bots: the match fills the gnome seats up to three (MatchManager._fillWithBots).
            foreach (var match in Object.FindObjectsByType<MatchManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(match);
                so.FindProperty("_fillWithBots").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var marker = new GameObject("TutorialMadriguera").AddComponent<TutorialBurrow>();
            marker.transform.position = centre;
            var wallRadius = BurrowLayout.OuterRadius + ExitMargin;
            var capRadius = BurrowLayout.CapTop[0].x + ExitMargin;
            marker.Configure(centre, wallRadius, capRadius, CapHeight, MaxHoldSeconds, Stations());
            Debug.Log($"{LogPrefix} Marker (wall {wallRadius:0.00} m, cap {capRadius:0.00} m) and bots set.");
        }

        /// <summary>
        /// The burrow as a match piece, shared by AlturasTutorial and AlturasRed (inside BuildNetworkScene, with the house built):
        /// the gnome spawns inside the house, the networked key mushroom on its cushion and the door leaf carving the NavMesh.
        /// </summary>
        internal static void BurrowMatch(Transform level)
        {
            PlaceSpawns(BurrowLayout.Centre);

            // The key: a networked Carryable on its cushion, on the Carryable layer (out of the NavMesh bake, like any item).
            var house = GameObject.Find("Madriguera");
            var key = AlturasDressing.NetworkKey(house != null ? house.transform : level);

            // The door leaf: out of the bake (Default layer: players still collide with it) and carving the NavMesh where it is, so the
            // doorway is closed while the door is and walkable once it swings open.
            var leaf = GameObject.Find("HojaColision");
            if (leaf != null && leaf.TryGetComponent<BoxCollider>(out var leafBox))
            {
                leaf.layer = 0;
                var obstacle = leaf.TryGetComponent<NavMeshObstacle>(out var existing) ? existing : leaf.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.center = leafBox.center;
                obstacle.size = leafBox.size + new Vector3(0f, 0f, 0.1f);
                obstacle.carving = true;
                obstacle.carveOnlyStationary = false;
            }
            else
            {
                Debug.LogWarning($"{LogPrefix} No door leaf collider (HojaColision): the doorway stays as baked.");
            }

            Debug.Log($"{LogPrefix} Burrow spawns, key ({(key != null ? "ok" : "MISSING")}) and door leaf set.");
        }

        // The first eight clear candidates: on the floor, nothing within SpawnClear, apart from each other.
        private static void PlaceSpawns(Vector3 centre)
        {
            Physics.SyncTransforms();
            var placed = new List<Vector3>();
            var keepOut = new[] { (BurrowLayout.Centre, BurrowLayout.TrunkFootRadius + 0.6f), (BurrowLayout.KeyStart, BurrowLayout.KeyCushionRadius + 0.45f) };
            foreach (var s in Spawns)
            {
                if (placed.Count == 8)
                    break;
                var p = Ground(BurrowLayout.At(s.x, s.y, 0f));
                if (p.y > 0.05f)
                    continue;
                var clear = true;
                foreach (var (at, radius) in keepOut)
                    clear &= Flat(p - at) > radius;
                foreach (var q in placed)
                    clear &= Flat(p - q) > 2f * SpawnClear;
                var bottom = p + Vector3.up * (SpawnClear + 0.05f);
                clear &= !Physics.CheckCapsule(bottom, bottom + Vector3.up * 0.3f, SpawnClear, ~0, QueryTriggerInteraction.Ignore);
                if (clear)
                    placed.Add(p);
            }

            if (placed.Count < 8)
                Debug.LogWarning($"{LogPrefix} Only {placed.Count} clear gnome spawns in the house: the rest repeat them.");
            for (var i = 0; i < 8; i++)
            {
                var p = placed.Count > 0 ? placed[i % placed.Count] : BurrowLayout.At(1.6f, 240f, 0f);
                HeightsBlockoutBuilder.PlaceSpawnPoint($"GnomeSpawn{i + 1}", p + Vector3.up * 0.2f, centre);
            }
        }

        private static float Flat(Vector3 d) => Mathf.Sqrt(d.x * d.x + d.z * d.z);

        private static TutorialBurrow.Station[] Stations()
        {
            return new[]
            {
                // The log's round top has no NavMesh (too narrow for the Gnomo agent): the bots show the jump on the table (0.30 m).
                Station(TutorialStationKind.Jump, BurrowLayout.TableRadius, BurrowLayout.TableAngle, BurrowLayout.TableTop, 0.5f),
                Station(TutorialStationKind.Tower2, BurrowLayout.StoolRadius, BurrowLayout.StoolAngle, BurrowLayout.TowerOfTwo, 0.45f),
                Station(TutorialStationKind.Boost, BurrowLayout.StumpRadius, BurrowLayout.StumpAngle, BurrowLayout.ShelfTop, 0.42f),
                // The way out: the key mushroom on its cushion (foot) goes up onto the central trunk (top), a tower of three high.
                new TutorialBurrow.Station
                {
                    kind = TutorialStationKind.Exit,
                    foot = Ground(BurrowLayout.KeyStart),
                    top = BurrowLayout.Centre + Vector3.up * BurrowLayout.TrunkTop,
                },
            };
        }

        // A station on the ring of the room: the foot is on the floor towards the centre, the top on the station.
        private static TutorialBurrow.Station Station(TutorialStationKind kind, float radius, float angle, float top, float halfSize) => new()
        {
            kind = kind,
            foot = Ground(BurrowLayout.At(radius - halfSize - FootClearance, angle, 0f)),
            top = BurrowLayout.At(radius, angle, top),
        };

        // The floor under a point (raycast against the level colliders), or the point at y = 0.
        private static Vector3 Ground(Vector3 p)
        {
            Physics.SyncTransforms();
            if (Physics.Raycast(new Vector3(p.x, 1.5f, p.z), Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y < 0.4f)
                return hit.point;

            return new Vector3(p.x, 0f, p.z);
        }
    }
}
