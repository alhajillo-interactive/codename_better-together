// V2 editor tool: GnoMore/V2/Bots/Colocar travesuras en Alturas (B3.4). Gives AlturasRed its list of pranks and the bot routes that play
// them: a "Travesuras" root with a TravesuraLayout and its TravesuraPoints (same pattern as the Claro: AbrazoLevelBuilder.AddPoint), a
// CoopSpot of kind Point next to each point, and one CoopRecipe per prank that chains the cooperative steps of B2.2 with the new UsePoint
// verb. The recipes are handed to the MatchManager (appended after the two plain routes). Idempotent. The scene is marked dirty, never
// saved: the user saves it.
//
// Pranks (index = place in the layout):
//   0  Bocinazo: point 0 on the steering wheel over the hood (1.1 m, reached with the boost of the capo route), point 1 at the pedal,
//      at ground level beside the cab. 5 s window, SFX_Horn.
//   1  Salchicha de la parrilla: point 0 on top of the grill (0.85 m, reached with the tower of 2 of the parrilla route), point 1 on
//      the ground 1.5 m from the tower base ("vigilar").
//  The third prank of the card (Leno a la hielera) is NOT placed: Wood.prefab has no tag of its own (Untagged), so RequiredItemTag could
//  not tell it from any other item, and the scene has no heavy log of its own (a networked scene copy of the prefab would interfere with
//  the fire's wood). Per the card the prank is dropped and the list keeps two entries (_needed = 2).
//
// Positions are derived, never typed as magic numbers: from HeightsBlockoutBuilder.CabHood / Grill and the cab footprint constants of
// BotCoopSpotsBuilder (taken from HeightsBlockoutBuilder.Camp()), and from the CoopSpots of the two cooperative routes already in the scene.
using System.IO;
using BetterTogether.Audio;
using BetterTogether.Bot;
using BetterTogether.Match;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BetterTogether.EditorTools.V2
{
    public static class AlturasTravesurasBuilder
    {
        private const string LogPrefix = "[AlturasTravesurasBuilder]";
        private const string SceneName = "AlturasRed";
        private const string RootName = "Travesuras";
        private const string SpotsRootName = "BotCoopSpots";
        private const string RecipesDir = "Assets/_Project/Settings/V2/Bots";
        private const string CueDir = "Assets/_Project/Audio/SFX/";
        private const string MarkerMaterial = "Assets/_Project/Materials/V2/M2_Limon.mat";

        private const float PedalBesideCab = 0.4f;     // The pedal point is this far in front of the nose (m).
        private const float PedalAlongCab = 0.55f;     // ...and this far past the cab's south face, towards the fire.
        private const float PedalHeight = 0.1f;        // Ground level: the 0.5 m aim collider of the point reaches the gnome.
        private const float WheelInsideHood = 0.55f;   // The steering wheel is this far further in (towards the windshield) than the capo landing.
        private const float WatchFromBase = 1.5f;      // "Vigilar" stands this far from the base of the grill tower.
        private const float WatchHeight = 0.1f;

        private readonly struct PointDef
        {
            public readonly int Prank;
            public readonly int Index;
            public readonly Vector3 Position;
            public readonly float Yaw;
            public readonly string SpotId;
            public readonly CoopLink Link;
            public readonly float Ledge;
            public readonly string Prompt;

            public PointDef(int prank, int index, Vector3 position, float yaw, string spotId, CoopLink link, float ledge, string prompt)
            {
                Prank = prank;
                Index = index;
                Position = position;
                Yaw = yaw;
                SpotId = spotId;
                Link = link;
                Ledge = ledge;
                Prompt = prompt;
            }
        }

        private static CoopRecipe.Step S(CoopSlot slot, CoopVerb verb, string spot, float timeout) =>
            new CoopRecipe.Step { slot = slot, verb = verb, spotId = spot, timeout = timeout };

        [MenuItem("GnoMore/V2/Bots/Colocar travesuras en Alturas")]
        public static void Place()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || scene.name != SceneName && scene.name != AlturasTutorialBuilder.SceneName)
            {
                Debug.LogError($"{LogPrefix} Open {SceneName} (Scenes/V2/{SceneName}.unity) as the active scene first.");
                return;
            }

            var spotsRoot = FindRoot(scene, SpotsRootName);
            if (spotsRoot == null || spotsRoot.transform.Find("capo.landing") == null || spotsRoot.transform.Find("parrilla.base") == null)
            {
                BotCoopSpotsBuilder.Place(); // The pranks hang from the two cooperative routes: make sure they exist.
                spotsRoot = FindRoot(scene, SpotsRootName);
            }

            var capoLanding = spotsRoot != null ? spotsRoot.transform.Find("capo.landing") : null;
            var grillBase = spotsRoot != null ? spotsRoot.transform.Find("parrilla.base") : null;
            var grillLanding = spotsRoot != null ? spotsRoot.transform.Find("parrilla.landing") : null;
            if (capoLanding == null || grillBase == null || grillLanding == null)
            {
                Debug.LogError($"{LogPrefix} The CoopSpots of the capo and parrilla routes are missing: run GnoMore/V2/Bots/Colocar CoopSpots en Alturas.");
                return;
            }

            var hood = HeightsBlockoutBuilder.CabHood;
            var grill = HeightsBlockoutBuilder.Grill;
            var hoodEdgeZ = BotCoopSpotsBuilder.CabZ - BotCoopSpotsBuilder.CabDepth / 2f;
            var noseX = CaravanCartoonBuilder.NoseFrontX;
            var away = grillBase.position - grillLanding.position;
            away.y = 0f;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.right;

            var points = new[]
            {
                // Bocinazo: wheel on the hood (a ledge: the capo route boosts a gnome over the nose), pedal on the ground at the
                // nose's fire-side corner, clear of the route and of the big front wheel.
                new PointDef(0, 0, new Vector3(capoLanding.position.x - WheelInsideHood, hood, capoLanding.position.z), 0f,
                    "bocina.volante", CoopLink.Boost, hood, "Mantén para tocar la bocina"),
                new PointDef(0, 1, new Vector3(noseX + PedalBesideCab, PedalHeight, hoodEdgeZ - PedalAlongCab), -90f,
                    "bocina.pedal", CoopLink.Boost, 0f, "Mantén para pisar el pedal"),
                // Salchicha: on top of the grill (the tower of 2 route puts a gnome there), and "vigilar" on the ground beside the tower base.
                new PointDef(1, 0, new Vector3(grillLanding.position.x, grill, grillLanding.position.z), -90f,
                    "salchicha.parrilla", CoopLink.Tower2, grill, "Mantén para pinchar la salchicha"),
                new PointDef(1, 1, grillBase.position + away * WatchFromBase + Vector3.up * WatchHeight, -90f,
                    "salchicha.vigilar", CoopLink.Tower2, 0f, "Mantén para vigilar"),
            };

            var layoutRoot = BuildLayout(scene);
            var marker = AssetDatabase.LoadAssetAtPath<Material>(MarkerMaterial);
            if (marker == null)
                Debug.LogWarning($"{LogPrefix} {MarkerMaterial} not found: the point markers get the default material.");

            var log = new System.Text.StringBuilder();
            foreach (var def in points)
            {
                AbrazoLevelBuilder.AddPoint(layoutRoot.transform, def.Prank, def.Index, def.Position, def.Prompt, null, marker);
                var spot = PlaceSpot(spotsRoot.transform, def);
                log.Append("  prank ").Append(def.Prank).Append(" point ").Append(def.Index).Append(' ').Append(def.SpotId).Append(" (")
                    .Append(def.Position.x.ToString("0.00")).Append(", ").Append(def.Position.y.ToString("0.00")).Append(", ")
                    .Append(def.Position.z.ToString("0.00")).Append(") spot ").Append(spot.name).Append('\n');
            }

            var bocinazo = WriteRecipe("Receta_Bocinazo", "bocinazo", 0, new[]
            {
                // Capo route (A boosts B onto the hood), then both go to their point, meet, and hold the key within the 5 s window.
                S(CoopSlot.A, CoopVerb.GoTo, "capo.base", 30f),
                S(CoopSlot.B, CoopVerb.GoTo, "capo.flyer", 30f),
                S(CoopSlot.A, CoopVerb.Face, "capo.landing", 5f),
                S(CoopSlot.B, CoopVerb.Face, "capo.landing", 5f),
                S(CoopSlot.A, CoopVerb.WaitPartner, "", 40f),
                S(CoopSlot.B, CoopVerb.WaitPartner, "", 40f),
                S(CoopSlot.A, CoopVerb.Boost, "capo.landing", 12f),
                S(CoopSlot.B, CoopVerb.Hold, "capo.landing", 14f),
                S(CoopSlot.B, CoopVerb.GoTo, "capo.landing", 8f),
                S(CoopSlot.A, CoopVerb.GoTo, "bocina.pedal", 15f),
                S(CoopSlot.A, CoopVerb.WaitPartner, "", 25f),
                S(CoopSlot.B, CoopVerb.WaitPartner, "", 25f),
                S(CoopSlot.A, CoopVerb.UsePoint, "bocina.pedal", 25f),
                S(CoopSlot.B, CoopVerb.UsePoint, "bocina.volante", 25f),
            });
            var salchicha = WriteRecipe("Receta_Salchicha", "salchicha", 1, new[]
            {
                // Parrilla route (tower of 2: B climbs A and hops onto the grill), then A watches and B pokes the sausage.
                S(CoopSlot.A, CoopVerb.GoTo, "parrilla.base", 30f),
                S(CoopSlot.B, CoopVerb.GoTo, "parrilla.climb", 30f),
                S(CoopSlot.A, CoopVerb.Face, "parrilla.landing", 5f),
                S(CoopSlot.B, CoopVerb.Face, "parrilla.base", 5f),
                S(CoopSlot.A, CoopVerb.WaitPartner, "", 40f),
                S(CoopSlot.B, CoopVerb.WaitPartner, "", 40f),
                S(CoopSlot.A, CoopVerb.Hold, "parrilla.landing", 20f),
                S(CoopSlot.B, CoopVerb.Climb, "parrilla.base", 8f),
                S(CoopSlot.B, CoopVerb.DismountJump, "parrilla.landing", 8f),
                S(CoopSlot.B, CoopVerb.GoTo, "parrilla.landing", 8f),
                S(CoopSlot.A, CoopVerb.GoTo, "salchicha.vigilar", 15f),
                S(CoopSlot.A, CoopVerb.WaitPartner, "", 25f),
                S(CoopSlot.B, CoopVerb.WaitPartner, "", 25f),
                S(CoopSlot.A, CoopVerb.UsePoint, "salchicha.vigilar", 25f),
                S(CoopSlot.B, CoopVerb.UsePoint, "salchicha.parrilla", 25f),
            });

            var assigned = false;
            foreach (var match in Object.FindObjectsByType<MatchManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(match);
                var recipes = so.FindProperty("_botRecipes");
                if (recipes == null)
                    continue;

                AddRecipe(recipes, bocinazo);
                AddRecipe(recipes, salchicha);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(match);
                assigned = true;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"{LogPrefix} {RootName} placed in {scene.name} (2 pranks, 4 points, 4 Point spots); recipes written to {RecipesDir}; MatchManager recipes " +
                      $"{(assigned ? "assigned" : "NOT found in the scene")}. Leno a la hielera was not placed (see the header of the tool). Save the scene.\n{log}");
        }

        // The "Travesuras" root of the scene with a TravesuraLayout of two entries; its points are rebuilt every time.
        private static GameObject BuildLayout(Scene scene)
        {
            var root = FindRoot(scene, RootName);
            if (root == null)
            {
                root = new GameObject(RootName);
                Undo.RegisterCreatedObjectUndo(root, "Colocar travesuras");
            }

            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            for (var i = root.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

            var layout = root.GetComponent<TravesuraLayout>();
            if (layout == null)
                layout = root.AddComponent<TravesuraLayout>();

            var entries = new (string label, string hint, int points, float window, string cue)[]
            {
                ("¡Bocinazo! Uno en el volante y otro en el pedal, a la vez", "en la cabina", 2, 5f, "SFX_Horn"),
                ("Chamuscad la salchicha: uno sube a la parrilla y otro vigila", "en la parrilla", 2, 0f, "SFX_MissionStep"),
            };

            var so = new SerializedObject(layout);
            so.FindProperty("_needed").intValue = entries.Length;
            var array = so.FindProperty("_entries");
            array.arraySize = entries.Length;
            for (var i = 0; i < entries.Length; i++)
            {
                var entry = array.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("Label").stringValue = entries[i].label;
                entry.FindPropertyRelative("CamperHint").stringValue = entries[i].hint;
                entry.FindPropertyRelative("Kind").enumValueIndex = (int)TravesuraLayout.Kind.Points;
                entry.FindPropertyRelative("PointCount").intValue = entries[i].points;
                entry.FindPropertyRelative("WindowSeconds").floatValue = entries[i].window;
                entry.FindPropertyRelative("Result").objectReferenceValue = null;
                entry.FindPropertyRelative("DoneSfx").objectReferenceValue = AssetDatabase.LoadAssetAtPath<SoundCue>($"{CueDir}{entries[i].cue}.asset");
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(layout);
            return root;
        }

        // A Point CoopSpot at the point (same position, the bot stands there), under the BotCoopSpots root. Updated if it exists.
        private static Transform PlaceSpot(Transform spotsRoot, in PointDef def)
        {
            var child = spotsRoot.Find(def.SpotId);
            if (child == null)
            {
                var go = new GameObject(def.SpotId);
                Undo.RegisterCreatedObjectUndo(go, "Colocar travesuras");
                child = go.transform;
                child.SetParent(spotsRoot, false);
            }

            // Stand on the real surface under the point: raycast down, keeping only colliders of the target scene (MainMenu has another
            // Terrain) and ignoring the point's own aim sphere. Falls back to the designed ledge height (0 on the ground).
            var floor = FloorUnder(def.Position, spotsRoot.gameObject.scene, def.Ledge);
            child.SetPositionAndRotation(new Vector3(def.Position.x, floor, def.Position.z), Quaternion.Euler(0f, def.Yaw, 0f));
            if (!child.TryGetComponent<CoopSpot>(out var spot))
                spot = child.gameObject.AddComponent<CoopSpot>();

            var so = new SerializedObject(spot);
            so.FindProperty("_id").stringValue = def.SpotId;
            so.FindProperty("_kind").enumValueIndex = (int)CoopSpotKind.Point;
            so.FindProperty("_link").enumValueIndex = (int)def.Link;
            so.FindProperty("_ledgeHeight").floatValue = def.Ledge;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(spot);
            return child;
        }

        private const float FloorProbeUp = 0.6f;
        private const float FloorProbeRange = 3f;

        private static float FloorUnder(Vector3 position, Scene scene, float fallback)
        {
            Physics.SyncTransforms();
            var hits = Physics.RaycastAll(position + Vector3.up * FloorProbeUp, Vector3.down, FloorProbeRange, ~0, QueryTriggerInteraction.Ignore);
            var best = float.NegativeInfinity;
            foreach (var hit in hits)
            {
                if (hit.collider.gameObject.scene != scene || hit.collider.GetComponentInParent<TravesuraLayout>() != null)
                    continue;

                best = Mathf.Max(best, hit.point.y);
            }

            return float.IsNegativeInfinity(best) ? fallback : best;
        }

        private static void AddRecipe(SerializedProperty recipes, CoopRecipe recipe)
        {
            for (var i = 0; i < recipes.arraySize; i++)
            {
                if (recipes.GetArrayElementAtIndex(i).objectReferenceValue == recipe)
                    return;
            }

            recipes.arraySize++;
            recipes.GetArrayElementAtIndex(recipes.arraySize - 1).objectReferenceValue = recipe;
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == name)
                    return go;
            }

            return null;
        }

        private static CoopRecipe WriteRecipe(string assetName, string id, int prank, CoopRecipe.Step[] steps)
        {
            Directory.CreateDirectory(RecipesDir);
            var path = $"{RecipesDir}/{assetName}.asset";
            var recipe = AssetDatabase.LoadAssetAtPath<CoopRecipe>(path);
            if (recipe == null)
            {
                recipe = ScriptableObject.CreateInstance<CoopRecipe>();
                recipe.Configure(id, steps, prank);
                AssetDatabase.CreateAsset(recipe, path);
            }
            else
            {
                recipe.Configure(id, steps, prank);
                EditorUtility.SetDirty(recipe);
            }

            AssetDatabase.SaveAssets();
            return recipe;
        }
    }
}
