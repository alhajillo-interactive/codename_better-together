// Editor-only tool. Menu GnoMore/Localizar textos fijos de UI: gives every fixed TMP label in the UI prefabs a LocalizedText
// whose key is found by its current Spanish text in Resources/Textos.txt. Labels the code rewrites are skipped by name, and
// labels with no row are left alone (add the row, run it again). Idempotent.
using BetterTogether.Localization;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace BetterTogether.EditorTools
{
    public static class UiTextLocalizer
    {
        private const string PrefabFolder = "Assets/_Project/Prefabs";

        // Labels the code rewrites (statuses, values, list rows, objectives…): a fixed key would fight the code.
        private static readonly string[] CodeDrivenLabels =
        {
            "Status", "Value", "State", "Players", "Name", "TalkKey", "Title", "Waiting", "Rematch", "Label", "TimeLabel",
            "Controls", "PlayersHeader",
        };

        [MenuItem("GnoMore/Localizar textos fijos de UI")]
        public static void LocalizePrefabsMenu() => Debug.Log($"[UiTextLocalizer] {LocalizePrefabs()} labels tagged.");

        /// <summary>Tags the fixed labels of every prefab under Prefabs; returns how many labels it tagged.</summary>
        public static int LocalizePrefabs()
        {
            Loc.Reload();
            var tagged = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || asset.GetComponentInChildren<TMP_Text>(true) == null)
                    continue;

                var contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var changed = 0;
                    foreach (var text in contents.GetComponentsInChildren<TMP_Text>(true))
                        if (Tag(text))
                            changed++;
                    if (changed > 0)
                    {
                        PrefabUtility.SaveAsPrefabAsset(contents, path);
                        tagged += changed;
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }

            return tagged;
        }

        /// <summary>Adds a LocalizedText to one label when its Spanish text has a row; true when it did.</summary>
        public static bool Tag(TMP_Text text)
        {
            if (text == null || text.GetComponent<LocalizedText>() != null)
                return false;
            foreach (var name in CodeDrivenLabels)
                if (text.name == name || text.name.StartsWith("Line") || text.name.StartsWith("Row"))
                    return false;
            var key = Loc.KeyForSpanish(text.text);
            if (key == null)
                return false;

            var localized = text.gameObject.AddComponent<LocalizedText>();
            var so = new SerializedObject(localized);
            so.FindProperty("_key").stringValue = key;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }
    }
}
