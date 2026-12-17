using BetterTogether.Localization;
using BetterTogether.Voice;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// Small on-screen badge telling the local player whether their microphone is on.
    /// Uses the authored icons and CanvasGroup; refreshes when the microphone state or language changes.
    /// </summary>
    public class MicIndicator : MonoBehaviour
    {
        private static string OnText => Loc.T("hud.micro_abierto");
        private static string OffText => Loc.T("hud.micro_apagado");

        [Header("References")]
        [Tooltip("Root of the badge; hidden while there is no local voice.")]
        [SerializeField] private GameObject _badge;
        [Tooltip("Label of the badge.")]
        [SerializeField] private TMP_Text _label;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Image _icon;
        [SerializeField] private Sprite _onIcon;
        [SerializeField] private Sprite _offIcon;
        [SerializeField] private Image _keyIcon;
        [SerializeField] private InputGlyphs _inputGlyphs;

        [Header("Style")]
        [SerializeField, Range(0f, 1f)] private float _onAlpha = 1f;
        [SerializeField, Range(0f, 1f)] private float _offAlpha = 0.6f;
        private bool _valid;
        private int _shownState = -1;
        private PlayerVoice _shownVoice;
        private Key _shownKey;

        private void Awake()
        {
            if (_badge != null)
            {
                if (_group == null) _group = _badge.GetComponent<CanvasGroup>();
                if (_group == null) _group = _badge.AddComponent<CanvasGroup>();
                if (_icon == null) _icon = _badge.transform.Find("Icon")?.GetComponent<Image>();
                if (_keyIcon == null) _keyIcon = _badge.transform.Find("Tecla")?.GetComponent<Image>();
            }
            _valid = HudSupport.Require(this, _badge, nameof(_badge))
                     & HudSupport.Require(this, _label, nameof(_label));

            if (!_valid)
                return;

            _group.interactable = false;
            _group.blocksRaycasts = false;
            _label.raycastTarget = false;
            if (_label.TryGetComponent<LocalizedText>(out var localized)) localized.enabled = false;
            if (_icon != null)
            {
                _icon.raycastTarget = false;
                _icon.preserveAspect = true;
                _icon.color = Color.white;
            }
            if (_keyIcon != null)
            {
                _keyIcon.raycastTarget = false;
                _keyIcon.preserveAspect = true;
                _keyIcon.color = Color.white;
            }

            _badge.SetActive(false);
        }

        private void OnEnable()
        {
            Loc.Changed += RefreshLabel;
            InputDeviceWatcher.Changed += OnDeviceChanged;
            InputSystem.onActionChange += OnActionChanged;
            RefreshLabel();
        }

        private void OnDisable()
        {
            Loc.Changed -= RefreshLabel;
            InputDeviceWatcher.Changed -= OnDeviceChanged;
            InputSystem.onActionChange -= OnActionChanged;
            if (_valid) _badge.SetActive(false);
        }

        private void RefreshLabel() => _shownState = -1;
        private void OnDeviceChanged(bool gamepad) => RefreshLabel();
        private void OnActionChanged(object source, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged) RefreshLabel();
        }

        private void Update()
        {
            if (!_valid)
                return;

            var voice = PlayerVoice.Local;
            if (voice == null)
            {
                HudSupport.SetActive(_badge, false);
                _shownState = -1;
                return;
            }

            HudSupport.SetActive(_badge, true);
            var state = voice.IsMicOn ? 1 : 0;
            if (state == _shownState && voice == _shownVoice && voice.ToggleMicKey == _shownKey)
                return;

            _shownState = state;
            _shownVoice = voice;
            _shownKey = voice.ToggleMicKey;
            _group.alpha = state == 1 ? _onAlpha : _offAlpha;
            _label.SetText(state == 1 ? OnText : OffText);
            if (_icon != null)
            {
                var sprite = state == 1 ? _onIcon : _offIcon;
                if (sprite == null) sprite = UiTheme.Safe.Icon(state == 1 ? UiIcon.MicOn : UiIcon.MicOff);
                _icon.sprite = sprite;
                _icon.enabled = sprite != null;
            }
            if (_keyIcon != null)
            {
                var keySprite = _inputGlyphs != null ? _inputGlyphs.ForAction(voice.ToggleMicAction) : null;
                _keyIcon.sprite = keySprite;
                _keyIcon.enabled = keySprite != null;
                HudSupport.SetActive(_keyIcon.gameObject, keySprite != null);
            }
        }
    }
}
