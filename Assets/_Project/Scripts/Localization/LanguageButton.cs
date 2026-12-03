using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.Localization
{
    /// <summary>A button that cycles the language (Español → English → Português) and shows the current one.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public class LanguageButton : MonoBehaviour
    {
        [Tooltip("Label of the button. When empty, the first TMP text among the children.")]
        [SerializeField] private TMP_Text _label;

        private Button _button;

        private void Awake()
        {
            _button = GetComponent<Button>();
            if (_label == null)
                _label = GetComponentInChildren<TMP_Text>(true);
            _button.onClick.AddListener(Loc.Next);
        }

        private void OnDestroy()
        {
            if (_button != null)
                _button.onClick.RemoveListener(Loc.Next);
        }

        private void OnEnable()
        {
            Loc.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => Loc.Changed -= Refresh;

        private void Refresh()
        {
            if (_label != null)
                _label.text = Loc.T("ajustes.idioma", Loc.NameOf(Loc.Current));
        }
    }
}
