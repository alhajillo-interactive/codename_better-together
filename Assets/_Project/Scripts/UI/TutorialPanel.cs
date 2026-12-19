using BetterTogether.Match;
using BetterTogether.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>The authored tutorial panel of this HUD. Only the reader's controls are held; the match keeps running.</summary>
    public sealed class TutorialPanel : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private MainMenuPanelTransition _transition;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _description;
        [SerializeField] private Image _illustration;
        [SerializeField] private Image _actionIcon;
        [SerializeField] private Button _continueButton;
        [SerializeField] private Image _continueIcon;
        [SerializeField] private InputGlyphs _inputGlyphs;

        private TutorialDefinition _current;
        private FirstPersonCamera _heldView;
        private bool _holding, _previousCursorFree, _previousTyping;
        private bool _closing, _selected;
        private static readonly string[] MoveParts = { "up", "left", "down", "right" };
        private static readonly (string Token, string Action)[] DescriptionControls =
        {
            ("{move}", "Player/Move"), ("{look}", "Player/Look"), ("{jump}", "Player/Jump"),
            ("{interact}", "Player/Interact"), ("{secondary}", "Player/GnomeSecondary"),
            ("{sprint}", "Player/Sprint"), ("{emote}", "Player/Emote"),
        };

        private void Awake()
        {
            _continueButton.navigation = new Navigation { mode = Navigation.Mode.None };
            _continueButton.onClick.AddListener(Close);
            _transition.HideImmediate();
        }

        private void OnEnable()
        {
            InputDeviceWatcher.Changed += OnDeviceChanged;
            InputSystem.onActionChange += OnActionChanged;
        }

        private void OnDisable()
        {
            InputDeviceWatcher.Changed -= OnDeviceChanged;
            InputSystem.onActionChange -= OnActionChanged;
            if (_transition != null) _transition.HideImmediate();
            ReleaseControls();
            _current = null;
        }

        private void OnDestroy()
        {
            if (_continueButton != null) _continueButton.onClick.RemoveListener(Close);
        }

        public void Open(TutorialDefinition tutorial)
        {
            if (tutorial == null || !isActiveAndEnabled) return;
            _current = tutorial;
            _closing = _selected = false;
            _title.text = tutorial.Title;
            _illustration.sprite = tutorial.Illustration;
            _illustration.gameObject.SetActive(tutorial.Illustration != null);
            RefreshGlyphs();
            HoldControls();
            _transition.Show();
        }

        public void Close()
        {
            if (_current == null || _closing) return;
            _closing = true;
            _transition.Hide();
            ClearSelection();
        }

        private void Update()
        {
            if (_current == null) return;
            if (_closing)
            {
                if (_panel.activeSelf) return;
                ReleaseControls();
                _current = null;
                return;
            }
            if (MatchManager.Instance != null && MatchManager.Instance.Phase == MatchPhase.Ended)
            {
                Close();
                return;
            }
            // Escape or the gamepad's back button always close it, so the reader is never stuck on the sign.
            if (_transition.CanInteract && CancelPressed())
            {
                Close();
                return;
            }
            if (!_selected && _transition.CanInteract && EventSystem.current != null)
            {
                _continueButton.Select();
                _selected = true;
            }
        }

        private static bool CancelPressed() =>
            Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame ||
            Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;

        private void OnDeviceChanged(bool gamepad) => RefreshGlyphs();

        private void OnActionChanged(object source, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged) RefreshGlyphs();
        }

        private void RefreshGlyphs()
        {
            if (_current == null) return;
            var action = _current.ActionPath != null ? InputSystem.actions?.FindAction(_current.ActionPath) : null;
            SetGlyph(_actionIcon, action);
            SetGlyph(_continueIcon, InputSystem.actions?.FindAction("UI/Submit"));
            var text = _current.Description ?? string.Empty;
            foreach (var control in DescriptionControls)
                if (text.Contains(control.Token)) text = text.Replace(control.Token, InlineControl(control.Action));
            _description.text = text;
        }

        private string InlineControl(string path)
        {
            var action = InputSystem.actions?.FindAction(path);
            if (_inputGlyphs == null) return ControlLabels.KeyText(action);
            if (path == "Player/Move" && !InputDeviceWatcher.UsingGamepad && action != null)
            {
                // Show every direction of the keyboard composite instead of teaching only its first key.
                var keys = string.Empty;
                foreach (var part in MoveParts)
                    foreach (var binding in action.bindings)
                        if (binding.isPartOfComposite && binding.name == part && !string.IsNullOrEmpty(binding.effectivePath) &&
                            binding.effectivePath.StartsWith("<Keyboard>/", System.StringComparison.OrdinalIgnoreCase))
                        {
                            if (keys.Length > 0) keys += " ";
                            keys += _inputGlyphs.InlineKey(_description, binding.effectivePath.Substring(11))
                                ?? InputControlPath.ToHumanReadableString(binding.effectivePath, InputControlPath.HumanReadableStringOptions.OmitDevice);
                            break;
                        }
                if (keys.Length > 0) return keys;
            }
            return _inputGlyphs.InlineAction(_description, action);
        }

        private void SetGlyph(Image image, InputAction action)
        {
            if (image == null) return;
            var sprite = _inputGlyphs != null ? _inputGlyphs.ForAction(action) : null;
            image.sprite = sprite;
            image.gameObject.SetActive(sprite != null);
        }

        private void HoldControls()
        {
            if (_holding) return;
            _holding = true;
            _previousCursorFree = FirstPersonCamera.CursorFree;
            _previousTyping = FirstPersonCamera.UiTyping;
            FirstPersonCamera.CursorFree = true;
            FirstPersonCamera.UiTyping = true;
            _heldView = FirstPersonCamera.Instance;
            if (_heldView != null) _heldView.LockLook();
        }

        private void ReleaseControls()
        {
            if (!_holding) return;
            _holding = false;
            FirstPersonCamera.CursorFree = _previousCursorFree;
            FirstPersonCamera.UiTyping = _previousTyping;
            if (_heldView != null) _heldView.UnlockLook();
            _heldView = null;
            ClearSelection();
        }

        private void ClearSelection()
        {
            var events = EventSystem.current;
            var selected = events != null ? events.currentSelectedGameObject : null;
            if (selected != null && selected.transform.IsChildOf(_panel.transform))
                events.SetSelectedGameObject(null);
        }
    }
}
