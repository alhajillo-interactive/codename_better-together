// V2 editor tool: GnoMore/V2/Bots/Crear prefab GnomeBot. Creates or updates Prefabs/GnomeBot.prefab as a variant of Prefabs/Gnome.prefab
// without the voice stack, then assigns it to MatchManager._botGnomePrefab in Prefabs/GameManager.prefab.
//
// Why: VoiceNetworkObject (Photon) treats whoever has state authority as the local speaker. A bot is owned by the master, so a
// bot with voice components would take the master's Recorder (its UserData, its microphone) and, on despawn, leave the master mute.
//
// Fusion: nothing to bake by hand. NetworkObjectPostprocessor.OnPostprocessAllAssets (Fusion.Unity.Editor) runs on every imported
// prefab with a NetworkObject: it sets the Fusion prefab label, bakes the NetworkObject (variants included) and rebuilds the prefab
// table, so SaveAsPrefabAsset (which imports the asset) is enough. The tool re-imports the asset and checks the global table.
using BetterTogether.Match;
using BetterTogether.Voice;
using Fusion;
using Fusion.Editor;
using Photon.Voice.Fusion;
using Photon.Voice.Unity;
using Photon.Voice.Unity.UtilityScripts;
using UnityEditor;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    public static class GnomeBotPrefabBuilder
    {
        private const string LogPrefix = "[GnomeBotPrefabBuilder]";
        private const string GnomePath = "Assets/_Project/Prefabs/Gnome.prefab";
        private const string BotPath = "Assets/_Project/Prefabs/GnomeBot.prefab";
        private const string GameManagerPath = "Assets/_Project/Prefabs/GameManager.prefab";
        private const string BotPrefabField = "_botGnomePrefab";

        [MenuItem("GnoMore/V2/Bots/Crear prefab GnomeBot")]
        public static void Build()
        {
            var gnome = AssetDatabase.LoadAssetAtPath<GameObject>(GnomePath);
            if (gnome == null)
            {
                Debug.LogError($"{LogPrefix} {GnomePath} not found.");
                return;
            }

            // 1. The variant itself (empty variant first, then edited through prefab contents).
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BotPath) == null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(gnome);
                try
                {
                    PrefabUtility.SaveAsPrefabAsset(instance, BotPath);
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }

            var root = PrefabUtility.LoadPrefabContents(BotPath);
            try
            {
                var removed = StripVoice(root);
                removed += " | " + FixSharedFlags(root);
                PrefabUtility.SaveAsPrefabAsset(root, BotPath);
                Debug.Log($"{LogPrefix} {BotPath} saved. Removed: {removed}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            // 2. Make sure Fusion imported (baked + registered) the variant.
            AssetDatabase.ImportAsset(BotPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.SaveAssets();
            var bot = AssetDatabase.LoadAssetAtPath<NetworkObject>(BotPath);
            if (bot == null)
            {
                Debug.LogError($"{LogPrefix} {BotPath} has no NetworkObject after saving.");
                return;
            }

            VerifyRegistered();

            // 3. MatchManager._botGnomePrefab in GameManager.prefab (the only game prefab this tool edits).
            AssignToGameManager(bot);
        }

        // Removes the voice stack of the Gnome and returns what was removed. Order matters: PlayerVoice requires VoiceNetworkObject,
        // Speaker requires the AudioSource. Footsteps and effect AudioSources stay: only the one the Speaker drives goes.
        private static string StripVoice(GameObject root)
        {
            var removed = "";
            foreach (var voice in root.GetComponentsInChildren<PlayerVoice>(true))
            {
                Object.DestroyImmediate(voice);
                removed += "PlayerVoice ";
            }

            foreach (var amplifier in root.GetComponentsInChildren<MicAmplifier>(true))
            {
                Object.DestroyImmediate(amplifier);
                removed += "MicAmplifier ";
            }

            // The prefab's own Recorder (recordWhenJoined) would try to take the microphone.
            foreach (var recorder in root.GetComponentsInChildren<Recorder>(true))
            {
                Object.DestroyImmediate(recorder);
                removed += "Recorder ";
            }

            foreach (var voiceObject in root.GetComponentsInChildren<VoiceNetworkObject>(true))
            {
                Object.DestroyImmediate(voiceObject);
                removed += "VoiceNetworkObject ";
            }

            foreach (var speaker in root.GetComponentsInChildren<Speaker>(true))
            {
                var source = speaker.GetComponent<AudioSource>();
                Object.DestroyImmediate(speaker);
                removed += "Speaker ";
                if (source != null)
                {
                    Object.DestroyImmediate(source);
                    removed += "Speaker-AudioSource ";
                }
            }

            return removed.Length == 0 ? "(nothing, already stripped)" : removed.Trim();
        }

        // Gnome.prefab is DestroyWhenStateAuthorityLeaves (1 << 18): inherited by the variant, the bot would vanish with the master
        // instead of migrating. A bot is a master-client object (1 << 17, the same state a SharedModeStateAuthMasterClient spawn gives it),
        // which in the Fusion inspector also forces Allow State Authority Override and Destroy When State Authority Leaves off.
        private static string FixSharedFlags(GameObject root)
        {
            var networkObject = root.GetComponent<NetworkObject>();
            if (networkObject == null)
                return "flags: no NetworkObject";

            var before = networkObject.Flags;
            var flags = before;
            flags &= ~NetworkObjectFlags.DestroyWhenStateAuthorityLeaves;
            flags &= ~NetworkObjectFlags.AllowStateAuthorityOverride;
            flags |= NetworkObjectFlags.MasterClientObject;
            if (flags != before)
            {
                networkObject.Flags = flags;
                EditorUtility.SetDirty(networkObject);
            }

            return $"flags {(int)before} -> {(int)flags} (DestroyWhenStateAuthorityLeaves off, MasterClientObject on)";
        }

        private static void VerifyRegistered()
        {
            var guidText = AssetDatabase.AssetPathToGUID(BotPath);
            if (!NetworkObjectGuid.TryParse(guidText, out var guid))
            {
                Debug.LogWarning($"{LogPrefix} Could not parse the asset guid {guidText}.");
                return;
            }

            if (NetworkProjectConfigUtilities.TryGetGlobalPrefabSource(guid, out INetworkPrefabSource _))
                Debug.Log($"{LogPrefix} GnomeBot is in Fusion's prefab table.");
            else
                Debug.LogWarning($"{LogPrefix} GnomeBot is not in Fusion's prefab table yet. Reimport the prefab or run the Fusion prefab table rebuild, then run this tool again.");
        }

        private static void AssignToGameManager(NetworkObject bot)
        {
            var root = PrefabUtility.LoadPrefabContents(GameManagerPath);
            try
            {
                var match = root.GetComponentInChildren<MatchManager>(true);
                if (match == null)
                {
                    Debug.LogError($"{LogPrefix} No MatchManager in {GameManagerPath}.");
                    return;
                }

                var serialized = new SerializedObject(match);
                var property = serialized.FindProperty(BotPrefabField);
                if (property == null)
                {
                    Debug.LogError($"{LogPrefix} MatchManager has no serialized field {BotPrefabField}.");
                    return;
                }

                property.objectReferenceValue = bot;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, GameManagerPath);
                Debug.Log($"{LogPrefix} MatchManager.{BotPrefabField} = GnomeBot in {GameManagerPath}.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
