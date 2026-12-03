using TMPro;
using UnityEngine;

namespace BetterTogether.Localization
{
    /// <summary>
    /// A fixed label in the player's language: shows the key's text from <see cref="Loc"/> and redraws when the language
    /// changes. For labels the code rewrites (statuses, toggles), the code calls <see cref="Loc.T(string)"/> instead.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    public class LocalizedText : MonoBehaviour
    {
        [Tooltip("Key in Resources/Textos.txt (key, es, en, pt).")]
        [SerializeField] private string _key;

        private TMP_Text _text;

        public string Key
        {
            get => _key;
            set
            {
                _key = value;
                Apply();
            }
        }

        private void Awake() => _text = GetComponent<TMP_Text>();

        private void OnEnable()
        {
            Loc.Changed += Apply;
            Apply();
        }

        private void OnDisable() => Loc.Changed -= Apply;

        private void Apply()
        {
            if (_text == null)
                _text = GetComponent<TMP_Text>();
            if (_text != null && !string.IsNullOrEmpty(_key))
                _text.text = Loc.T(_key);
        }
    }
}
