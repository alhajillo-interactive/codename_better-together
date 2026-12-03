using System;
using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether.Localization
{
    /// <summary>Languages the game ships in. The order is the column order of Resources/Textos.txt.</summary>
    public enum Language
    {
        Es,
        En,
        Pt,
    }

    /// <summary>
    /// Player-facing text in Spanish, English and Portuguese. The table is Resources/Textos.txt, tab separated, one row per
    /// key: <c>key  es  en  pt</c> (lines starting with # are comments). It is meant to be edited by hand or in a spreadsheet.
    /// A missing translation falls back to Spanish, a missing key to the key itself, so nothing ever shows blank.
    /// The choice is saved in PlayerPrefs; the first time, the system language decides (anything else gets English).
    /// Local presentation only: nothing here is networked.
    /// </summary>
    public static class Loc
    {
        private const string TableResource = "Textos";
        private const string PrefKey = "language";

        private static Dictionary<string, string[]> _table;
        private static readonly Dictionary<string, string> _bySpanish = new();
        private static Language? _current;

        /// <summary>Raised after the language changes, so visible texts can redraw.</summary>
        public static event Action Changed;

        public static Language Current
        {
            get
            {
                _current ??= LoadChoice();
                return _current.Value;
            }
            set
            {
                if (_current == value)
                    return;
                _current = value;
                PlayerPrefs.SetInt(PrefKey, (int)value);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>The text for a key in the current language.</summary>
        public static string T(string key)
        {
            EnsureTable();
            if (key != null && _table.TryGetValue(key, out var row))
            {
                var text = row[(int)Current];
                if (!string.IsNullOrEmpty(text))
                    return text;
                if (!string.IsNullOrEmpty(row[0]))
                    return row[0];
            }

            return key;
        }

        /// <summary>The text for a key with string.Format arguments ({0}, {1}…). For menus and events, not per frame.</summary>
        public static string T(string key, params object[] args) => string.Format(T(key), args);

        /// <summary>Whether the table has this key.</summary>
        public static bool Has(string key)
        {
            EnsureTable();
            return key != null && _table.ContainsKey(key);
        }

        /// <summary>Finds the key whose Spanish text is exactly this one (the editor tools use it to tag existing labels).</summary>
        public static string KeyForSpanish(string spanish)
        {
            EnsureTable();
            return spanish != null && _bySpanish.TryGetValue(spanish, out var key) ? key : null;
        }

        /// <summary>
        /// Translates text authored in Spanish in data (prefab item names, prank labels, bot lines): the row whose Spanish
        /// column equals it, in the current language; text with no row comes back unchanged.
        /// </summary>
        public static string FromSpanish(string spanish)
        {
            if (string.IsNullOrEmpty(spanish) || Current == Language.Es)
                return spanish;
            var key = KeyForSpanish(spanish);
            return key != null ? T(key) : spanish;
        }

        /// <summary>Each language's name written in itself.</summary>
        public static string NameOf(Language language) => language switch
        {
            Language.En => "English",
            Language.Pt => "Português",
            _ => "Español",
        };

        /// <summary>Moves to the next language (for a cycling button).</summary>
        public static void Next() => Current = (Language)(((int)Current + 1) % Enum.GetValues(typeof(Language)).Length);

        /// <summary>Drops the cached table (the editor calls it after the file changes).</summary>
        public static void Reload() => _table = null;

        private static Language LoadChoice()
        {
            if (PlayerPrefs.HasKey(PrefKey))
            {
                var saved = PlayerPrefs.GetInt(PrefKey);
                if (Enum.IsDefined(typeof(Language), saved))
                    return (Language)saved;
            }

            return Application.systemLanguage switch
            {
                SystemLanguage.Spanish => Language.Es,
                SystemLanguage.Portuguese => Language.Pt,
                _ => Language.En,
            };
        }

        private static void EnsureTable()
        {
            if (_table != null)
                return;

            _table = new Dictionary<string, string[]>();
            _bySpanish.Clear();
            var asset = Resources.Load<TextAsset>(TableResource);
            if (asset == null)
            {
                Debug.LogWarning("[Loc] Resources/Textos.txt not found: texts show their keys.");
                return;
            }

            var columns = Enum.GetValues(typeof(Language)).Length;
            foreach (var raw in asset.text.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#')
                    continue;
                var cells = line.Split('\t');
                if (cells.Length < 2 || string.IsNullOrWhiteSpace(cells[0]))
                    continue;
                var row = new string[columns];
                for (var i = 0; i < columns; i++)
                    row[i] = i + 1 < cells.Length ? cells[i + 1].Replace("\\n", "\n") : string.Empty;
                var key = cells[0].Trim();
                _table[key] = row;
                if (!string.IsNullOrEmpty(row[0]))
                    _bySpanish.TryAdd(row[0], key);
            }
        }
    }
}
