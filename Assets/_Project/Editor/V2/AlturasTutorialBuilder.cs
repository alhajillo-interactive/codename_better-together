// V2 editor tool: GnoMore/V2/Construir Alturas tutorial en red. Builds Scenes/V2/AlturasTutorial.unity: the match scene of Alturas
// (same copy of CampClaro as AlturasRed) with the gnomes' mushroom house built in, the gnomes spawning inside it, a TutorialBurrow
// marker (the match clock waits until every gnome is out; the bots show the stations) and the pull-up zone of the hatch. Then it places
// the pranks, bakes the Gnomo NavMesh, generates the scene's own height graph (Resources/BotHeightGraph_AlturasTutorial) and makes it
// the gameplay scene of MainMenu ("Usar AlturasRed como nivel de juego" goes back). Idempotent: the scene is remade every time.
using BetterTogether.Match;
using BetterTogether.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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
        private const float HatchPullRadius = 1.3f;  // Pull-up zone around the hatch, horizontally.
        private const float HatchPullMax = 1.35f;    // Pillar (2.05) to hatch rim (3.3) is 1.25 m.
        private const float PillarPullMax = 1.3f;    // Bracket (0.85) to pillar (2.05) is 1.2 m.
        private const float FootClearance = 0.5f;    // A station's foot stands this far in front of it.

        // Gnome spawns inside the house: (radius, angle) around the rug, clear of the stations and of the pillar.
        private static readonly Vector2[] Spawns =
        {
            new(1.7f, 5f), new(1.7f, 25f), new(2.4f, 15f), new(2.4f, -5f),
            new(1.7f, -15f), new(2.4f, 35f), new(3.0f, 10f), new(3.0f, 25f),
        };

        [MenuItem("GnoMore/V2/Construir Alturas tutorial en red")]
        public static void Build()
        {
            BurrowLayout.ForceInNetwork = true;
            bool built;
            try
            {
                built = HeightsBlockoutBuilder.BuildNetworkScene(ScenePath, Setup);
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
            Debug.Log($"{LogPrefix} {ScenePath} built with the bots' graph.");
            AbrazoLevelBuilder.SetGameplayScene(ScenePath);
        }

        // Runs inside BuildNetworkScene, after the level and the default spawns, before the NavMesh bake.
        private static void Setup(Transform level)
        {
            var centre = BurrowLayout.Centre;
            for (var i = 0; i < 8; i++)
            {
                var s = Spawns[i % Spawns.Length];
                var p = Ground(BurrowLayout.At(s.x, s.y, 0f)) + Vector3.up * 0.2f;
                HeightsBlockoutBuilder.PlaceSpawnPoint($"GnomeSpawn{i + 1}", p, centre);
            }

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

            var zone = new GameObject("ZonaTirarTrampilla").AddComponent<PullReachZone>();
            zone.transform.position = centre + Vector3.up * BurrowLayout.HatchTop;
            zone.Configure(HatchPullRadius, -0.3f, 0.5f, HatchPullMax);

            // The pillar too: the last gnome left on the bracket is pulled up by those on the pillar (1.2 m), as at the hatch.
            var pillarZone = new GameObject("ZonaTirarPilar").AddComponent<PullReachZone>();
            pillarZone.transform.position = centre + Vector3.up * BurrowLayout.PillarTop;
            pillarZone.Configure(BurrowLayout.PillarCapRadius + 0.2f, -0.3f, 0.4f, PillarPullMax);

            Debug.Log($"{LogPrefix} Spawns, marker (wall {wallRadius:0.00} m, cap {capRadius:0.00} m) and hatch pull zone placed.");
        }

        private static TutorialBurrow.Station[] Stations()
        {
            return new[]
            {
                // The log's round top has no NavMesh (too narrow for the Gnomo agent): the bots show the jump on the table (0.30 m).
                Station(TutorialStationKind.Jump, BurrowLayout.TableRadius, BurrowLayout.TableAngle, BurrowLayout.TableTop, 0.5f),
                Station(TutorialStationKind.Tower2, BurrowLayout.StoolRadius, BurrowLayout.WindowAngle, BurrowLayout.TowerOfTwo, 0.45f),
                Station(TutorialStationKind.Boost, BurrowLayout.StumpRadius, BurrowLayout.ShelfAngle, BurrowLayout.ShelfTop, 0.42f),
                // The way out: the bracket (tower of two), then the pillar (boost) and the hatch (tower of three / pull from above).
                new TutorialBurrow.Station
                {
                    kind = TutorialStationKind.Exit,
                    foot = Ground(BurrowLayout.At(BurrowLayout.BracketInner + BurrowLayout.BracketDepth + FootClearance, BurrowLayout.BracketAngle, 0f)),
                    top = BurrowLayout.At(BurrowLayout.BracketInner + BurrowLayout.BracketDepth * 0.6f, BurrowLayout.BracketAngle, BurrowLayout.BracketTop),
                },
                new TutorialBurrow.Station
                {
                    kind = TutorialStationKind.Exit,
                    foot = BurrowLayout.At(BurrowLayout.PillarCapRadius + 0.3f, BurrowLayout.BracketAngle, BurrowLayout.BracketTop),
                    top = BurrowLayout.Centre + Vector3.up * BurrowLayout.PillarTop,
                },
                new TutorialBurrow.Station
                {
                    kind = TutorialStationKind.Exit,
                    foot = BurrowLayout.Centre + Vector3.up * BurrowLayout.PillarTop,
                    top = BurrowLayout.At(BurrowLayout.HatchRadius + 0.3f, BurrowLayout.BracketAngle, BurrowLayout.HatchTop),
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
