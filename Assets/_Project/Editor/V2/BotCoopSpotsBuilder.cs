// V2 editor tool: GnoMore/V2/Bots/Colocar CoopSpots en Alturas (B2.2). Puts the CoopSpots of the two measured cooperative routes (hood
// of the cab, Boost, 1.1 m; grill, Tower2, 0.85 m) under a "BotCoopSpots" root of the open scene, writes the two CoopRecipe assets
// and hands them to the MatchManager. Positions come from HeightsBlockoutBuilder's constants and from the geometry of its Camp()
// method (cab and grill footprints, repeated below as constants because they are literals there). Idempotent. The scene is marked
// dirty, never saved: the user saves it.
using System.IO;
using BetterTogether.Bot;
using BetterTogether.Match;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BetterTogether.EditorTools.V2
{
    public static class BotCoopSpotsBuilder
    {
        private const string LogPrefix = "[BotCoopSpotsBuilder]";
        private const string RootName = "BotCoopSpots";
        private const string RecipesDir = "Assets/_Project/Settings/V2/Bots";

        // Footprints as built by HeightsBlockoutBuilder.Camp(): Box("Cabina", (3.25, CabHood/2, 5), (1.3, CabHood, 1.9)) and
        // Box("Parrilla", (1.2, Grill/2, 0), (0.7, Grill, 0.5)).
        internal const float CabX = 3.25f;
        internal const float CabZ = 5f;
        internal const float CabDepth = 1.9f;
        internal const float CabWidth = 1.3f;
        internal const float GrillX = 1.2f;
        internal const float GrillZ = 0f;
        internal const float GrillWidth = 0.7f;

        // Distances (m) that place the gnomes. The boost carries about 1.5 m forward (apex 1.3 m, 1.2 m/s plus the air control).
        private const float FlyerToEdge = 0.35f;     // The flyer stands this far before the nose (the hood's front edge).
        private const float BaseToFlyer = 0.65f;     // The helper stands behind it (boost reach is 1.1 m, the design asks for 1 m or less).
        private const float LandingInside = 0.6f;    // The landing is this far inside the edge.
        private const float GrillBaseToEdge = 0.4f;  // The base of the tower stands this far before the grill edge.
        private const float ClearOffset = 1f;        // Where the tower base steps aside to once its rider has hopped off.
        private const float ClimbBehindBase = 0.65f; // The climber waits this far behind the base.

        // Map is 24 x 20 centred on the origin, cage at (9, 7): x within +-9, z within +-7 keeps 3 m from the edge.
        private static readonly Vector2[] SafeLandings =
        {
            new Vector2(-6f, -4f), new Vector2(-6f, 3f), new Vector2(-3f, -6f), new Vector2(2f, -4.5f), new Vector2(5f, -3f),
            new Vector2(-8f, -1f), new Vector2(-8f, 6f), new Vector2(-4.5f, 5.5f), new Vector2(-3.5f, -1f), new Vector2(0f, 5.5f), new Vector2(7.5f, -5f),
        };

        private readonly struct SpotDef
        {
            public readonly string Id;
            public readonly Vector3 Position;
            public readonly float Yaw;
            public readonly CoopSpotKind Kind;
            public readonly CoopLink Link;
            public readonly float Ledge;

            public SpotDef(string id, Vector3 position, float yaw, CoopSpotKind kind, CoopLink link, float ledge)
            {
                Id = id;
                Position = position;
                Yaw = yaw;
                Kind = kind;
                Link = link;
                Ledge = ledge;
            }
        }

        /// <summary>The spots of the two routes, derived from the level constants.</summary>
        private static SpotDef[] BuildSpots()
        {
            var hood = HeightsBlockoutBuilder.CabHood;
            var grill = HeightsBlockoutBuilder.Grill;
            // The capo route boosts over the motorhome's nose (bumper and bull bar, flush with the hood), along -X: the sides of
            // the cab are taken by the big off-road front wheels and their flares. The van sits at x 0 (AlturasDressing).
            var noseX = CaravanCartoonBuilder.NoseFrontX;
            var flyerX = noseX + FlyerToEdge;
            var grillEdgeX = GrillX + GrillWidth / 2f;          // East face of the grill.
            var grillBaseX = grillEdgeX + GrillBaseToEdge;

            var spots = new System.Collections.Generic.List<SpotDef>
            {
                new SpotDef("capo.base", new Vector3(flyerX + BaseToFlyer, 0f, CabZ), -90f, CoopSpotKind.Base, CoopLink.Boost, hood),
                new SpotDef("capo.flyer", new Vector3(flyerX, 0f, CabZ), -90f, CoopSpotKind.Flyer, CoopLink.Boost, hood),
                new SpotDef("capo.landing", new Vector3(noseX - LandingInside, hood, CabZ), -90f, CoopSpotKind.Landing, CoopLink.Boost, hood),
                new SpotDef("parrilla.base", new Vector3(grillBaseX, 0f, GrillZ), -90f, CoopSpotKind.Base, CoopLink.Tower2, grill),
                new SpotDef("parrilla.climb", new Vector3(grillBaseX + ClimbBehindBase, 0f, GrillZ), -90f, CoopSpotKind.Flyer, CoopLink.Tower2, grill),
                new SpotDef("parrilla.clear", new Vector3(grillBaseX, 0f, GrillZ - ClearOffset), -90f, CoopSpotKind.Approach, CoopLink.Tower2, 0f),
                new SpotDef("parrilla.landing", new Vector3(GrillX, grill, GrillZ), -90f, CoopSpotKind.Landing, CoopLink.Tower2, grill),
            };

            // Soft landings for the joker's bait and switch (B3.2): open lawn 2-4 m from where the pranks are offered, more than 8 m from
            // the cage and more than 3 m from the edge of the map. Each one is snapped to the Gnomo NavMesh in Place().
            for (var i = 0; i < SafeLandings.Length; i++)
                spots.Add(new SpotDef("safe." + (i + 1), new Vector3(SafeLandings[i].x, 0f, SafeLandings[i].y), 0f, CoopSpotKind.SafeLanding, CoopLink.Jump, 0f));

            return spots.ToArray();
        }

        private static CoopRecipe.Step S(CoopSlot slot, CoopVerb verb, string spot, float timeout) =>
            new CoopRecipe.Step { slot = slot, verb = verb, spotId = spot, timeout = timeout };

        [MenuItem("GnoMore/V2/Bots/Colocar CoopSpots en Alturas")]
        public static void Place()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogError($"{LogPrefix} Open AlturasRed first.");
                return;
            }

            var root = FindRoot(scene);
            if (root == null)
            {
                root = new GameObject(RootName);
                Undo.RegisterCreatedObjectUndo(root, "Colocar CoopSpots");
            }

            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var log = new System.Text.StringBuilder();
            foreach (var def in BuildSpots())
            {
                var child = root.transform.Find(def.Id);
                if (child == null)
                {
                    var go = new GameObject(def.Id);
                    Undo.RegisterCreatedObjectUndo(go, "Colocar CoopSpots");
                    child = go.transform;
                    child.SetParent(root.transform, false);
                }

                var position = def.Position;
                if (def.Kind == CoopSpotKind.SafeLanding)
                    position = SnapToGnomeNavMesh(position);

                child.SetPositionAndRotation(position, Quaternion.Euler(0f, def.Yaw, 0f));
                if (!child.TryGetComponent<CoopSpot>(out var spot))
                    spot = child.gameObject.AddComponent<CoopSpot>();

                var so = new SerializedObject(spot);
                so.FindProperty("_id").stringValue = def.Id;
                so.FindProperty("_kind").enumValueIndex = (int)def.Kind;
                so.FindProperty("_link").enumValueIndex = (int)def.Link;
                so.FindProperty("_ledgeHeight").floatValue = def.Ledge;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(spot);
                log.Append("  ").Append(def.Id).Append(" (").Append(def.Position.x.ToString("0.00")).Append(", ")
                    .Append(def.Position.y.ToString("0.00")).Append(", ").Append(def.Position.z.ToString("0.00"))
                    .Append(") yaw ").Append(def.Yaw.ToString("0")).Append(" ").Append(def.Kind).Append('/').Append(def.Link).Append('\n');
            }

            var capo = WriteRecipe("Receta_Capo", "capo", new[]
            {
                S(CoopSlot.A, CoopVerb.GoTo, "capo.base", 30f),
                S(CoopSlot.B, CoopVerb.GoTo, "capo.flyer", 30f),
                S(CoopSlot.A, CoopVerb.Face, "capo.landing", 5f),
                S(CoopSlot.B, CoopVerb.Face, "capo.landing", 5f),
                S(CoopSlot.A, CoopVerb.WaitPartner, "", 40f),
                S(CoopSlot.B, CoopVerb.WaitPartner, "", 40f),
                S(CoopSlot.A, CoopVerb.Boost, "capo.landing", 12f),
                S(CoopSlot.B, CoopVerb.Hold, "capo.landing", 14f),
                S(CoopSlot.B, CoopVerb.GoTo, "capo.landing", 8f),
            });
            var parrilla = WriteRecipe("Receta_Parrilla", "parrilla", new[]
            {
                S(CoopSlot.A, CoopVerb.GoTo, "parrilla.base", 30f),
                S(CoopSlot.B, CoopVerb.GoTo, "parrilla.climb", 30f),
                S(CoopSlot.A, CoopVerb.Face, "parrilla.landing", 5f),
                S(CoopSlot.B, CoopVerb.Face, "parrilla.base", 5f),
                S(CoopSlot.A, CoopVerb.WaitPartner, "", 40f),
                S(CoopSlot.B, CoopVerb.WaitPartner, "", 40f),
                S(CoopSlot.A, CoopVerb.Hold, "parrilla.landing", 20f),
                S(CoopSlot.A, CoopVerb.GoTo, "parrilla.clear", 10f),
                S(CoopSlot.B, CoopVerb.Climb, "parrilla.base", 8f),
                S(CoopSlot.B, CoopVerb.DismountJump, "parrilla.landing", 8f),
                S(CoopSlot.B, CoopVerb.GoTo, "parrilla.landing", 8f),
            });

            var assigned = false;
            foreach (var match in Object.FindObjectsByType<MatchManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(match);
                var recipes = so.FindProperty("_botRecipes");
                if (recipes == null)
                    continue;

                // The two plain routes take places 0 and 1; prank recipes added by AlturasTravesurasBuilder stay after them.
                if (recipes.arraySize < 2)
                    recipes.arraySize = 2;

                recipes.GetArrayElementAtIndex(0).objectReferenceValue = capo;
                recipes.GetArrayElementAtIndex(1).objectReferenceValue = parrilla;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(match);
                assigned = true;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"{LogPrefix} {RootName} placed in {scene.name}; recipes written to {RecipesDir}; MatchManager recipes {(assigned ? "assigned" : "NOT found in the scene")}. Save the scene.\n{log}");
        }

        // Nearest point of the Gnomo NavMesh within 1.5 m; the same point when the NavMesh is not baked (the EditMode test then flags it).
        private static Vector3 SnapToGnomeNavMesh(Vector3 point)
        {
            var id = GnomeNavMeshBaker.GnomeAgentName;
            for (var i = 0; i < UnityEngine.AI.NavMesh.GetSettingsCount(); i++)
            {
                var settings = UnityEngine.AI.NavMesh.GetSettingsByIndex(i);
                if (UnityEngine.AI.NavMesh.GetSettingsNameFromID(settings.agentTypeID) != id)
                    continue;

                var filter = new UnityEngine.AI.NavMeshQueryFilter { agentTypeID = settings.agentTypeID, areaMask = UnityEngine.AI.NavMesh.AllAreas };
                return UnityEngine.AI.NavMesh.SamplePosition(point, out var hit, 1.5f, filter) ? hit.position : point;
            }

            return point;
        }

        private static GameObject FindRoot(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == RootName)
                    return go;
            }

            return null;
        }

        private static CoopRecipe WriteRecipe(string assetName, string id, CoopRecipe.Step[] steps)
        {
            Directory.CreateDirectory(RecipesDir);
            var path = $"{RecipesDir}/{assetName}.asset";
            var recipe = AssetDatabase.LoadAssetAtPath<CoopRecipe>(path);
            if (recipe == null)
            {
                recipe = ScriptableObject.CreateInstance<CoopRecipe>();
                recipe.Configure(id, steps);
                AssetDatabase.CreateAsset(recipe, path);
            }
            else
            {
                recipe.Configure(id, steps);
                EditorUtility.SetDirty(recipe);
            }

            AssetDatabase.SaveAssets();
            return recipe;
        }
    }
}
