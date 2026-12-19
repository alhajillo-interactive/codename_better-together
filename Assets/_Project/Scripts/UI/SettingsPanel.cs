using BetterTogether.Networking;
using BetterTogether.Localization;
using BetterTogether.Audio;
using BetterTogether.Player;
using BetterTogether.Voice;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// Local player settings: volume per channel, look sensitivity, camera bob (motion sickness) and microphone mode.
    /// Changes apply at once and are saved in PlayerPrefs. Local only: nothing here touches the network.
    /// In the main menu it opens from a button; in a match it opens and closes with Esc (the game keeps running
    /// because it is online) and frees the cursor through <see cref="FirstPersonCamera.CursorFree"/>.
    /// Built by the editor tool GnoMore/Construir ajustes.
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        [Tooltip("Content shown while the panel is open. The component itself stays active so it can read Esc.")]
        [SerializeField] private GameObject _content;
        [Tooltip("Open and close with Esc. On in matches; off in the main menu, where a button opens it.")]
        [SerializeField] private bool _toggleWithEscape = true;

        [Header("Volume")]
        [SerializeField] private Slider _masterSlider;
        [SerializeField] private Slider _musicSlider;
        [SerializeField] private Slider _sfxSlider;
        [SerializeField] private Slider _voiceSlider;

        [Header("Controls")]
        [Tooltip("Mouse and gamepad look sensitivity multiplier (1 = default).")]
        [SerializeField] private Slider _sensitivitySlider;
        [Tooltip("0 = no head bob, 1 = full bob.")]
        [SerializeField] private Slider _bobSlider;

        [Header("Microphone")]
        [SerializeField] private Button _micModeButton;
        [SerializeField] private TMP_Text _micModeLabel;
        [SerializeField] private TMP_Text _talkKeyLabel;
        [Tooltip("Same asset the player voice uses; gives the default mode and the push-to-talk key.")]
        [SerializeField] private VoiceChatSettings _voiceSettings;

        [Header("Accessibility")]
        [Tooltip("Toggle (same style as the microphone button) for 'Reducir destellos': caps the camera flashes. Saved in PlayerPrefs 'reduceFlashes'.")]
        [SerializeField] private Button _reduceFlashesButton;
        [SerializeField] private TMP_Text _reduceFlashesLabel;
        [Tooltip("Toggle for 'Efectos de velocidad: sí/no' (screen-edge wind lines while sprinting). Saved in PlayerPrefs 'speedFx'.")]
        [SerializeField] private Button _speedFxButton;
        [SerializeField] private TMP_Text _speedFxLabel;
        [Tooltip("Toggle for 'Mapa: mantener / alternar' (camp plan key held or toggled). Saved in PlayerPrefs 'mapToggle'.")]
        [SerializeField] private Button _mapModeButton;
        [SerializeField] private TMP_Text _mapModeLabel;
        [Tooltip("Button that cycles 'Resolución: 100 / 85 / 70 %' (3D image only, the HUD stays sharp). Saved in PlayerPrefs 'renderScale'.")]
        [SerializeField] private Button _renderScaleButton;
        [SerializeField] private TMP_Text _renderScaleLabel;

        [Tooltip("Button that cycles 'Charla de bots: Normal / Poca / Nada' (speech bubbles of the bots). Saved in PlayerPrefs 'botChat'. When left empty, the panel clones the map-mode button at run time.")]
        [SerializeField] private Button _botChatButton;
        [SerializeField] private TMP_Text _botChatLabel;

        [SerializeField] private Button _closeButton;

        [Tooltip("Optional: 'Leave to menu' button, shown only in a match. When empty, the panel clones the close button at run time.")]
        [SerializeField] private Button _leaveButton;

        [Tooltip("Optional: language button (LanguageButton). When empty, the panel clones the speed-effects toggle at run time.")]
        [SerializeField] private LanguageButton _languageButton;

        private bool _open;
        private bool _freedCursor;
        private CameraFeel _cameraFeel;

        public bool IsOpen => _open;

        private void Awake()
        {
            Wire(_masterSlider, AudioChannel.Master);
            Wire(_musicSlider, AudioChannel.Music);
            Wire(_sfxSlider, AudioChannel.Sfx);
            Wire(_voiceSlider, AudioChannel.Voice);

            if (_sensitivitySlider != null)
                _sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
            if (_bobSlider != null)
                _bobSlider.onValueChanged.AddListener(OnBobChanged);
            if (_micModeButton != null)
                _micModeButton.onClick.AddListener(OnMicModeClicked);
            if (_reduceFlashesButton != null)
                _reduceFlashesButton.onClick.AddListener(OnReduceFlashesClicked);
            if (_mapModeButton != null)
                _mapModeButton.onClick.AddListener(OnMapModeClicked);
            if (_speedFxButton != null)
                _speedFxButton.onClick.AddListener(OnSpeedFxClicked);
            if (_renderScaleButton != null)
                _renderScaleButton.onClick.AddListener(OnRenderScaleClicked);
            EnsureBotChatButton();
            if (_botChatButton != null)
                _botChatButton.onClick.AddListener(OnBotChatClicked);
            EnsureLanguageButton();
            EnsureLeaveButton();
            Loc.Changed += RefreshControls;
            if (_closeButton != null)
                _closeButton.onClick.AddListener(Close);

            if (_content != null)
                _content.SetActive(false);

            EnsureEventSystem();
        }

        private void OnDestroy()
        {
            if (_sensitivitySlider != null)
                _sensitivitySlider.onValueChanged.RemoveListener(OnSensitivityChanged);
            if (_bobSlider != null)
                _bobSlider.onValueChanged.RemoveListener(OnBobChanged);
            if (_micModeButton != null)
                _micModeButton.onClick.RemoveListener(OnMicModeClicked);
            if (_reduceFlashesButton != null)
                _reduceFlashesButton.onClick.RemoveListener(OnReduceFlashesClicked);
            if (_mapModeButton != null)
                _mapModeButton.onClick.RemoveListener(OnMapModeClicked);
            if (_speedFxButton != null)
                _speedFxButton.onClick.RemoveListener(OnSpeedFxClicked);
            if (_renderScaleButton != null)
                _renderScaleButton.onClick.RemoveListener(OnRenderScaleClicked);
            if (_botChatButton != null)
                _botChatButton.onClick.RemoveListener(OnBotChatClicked);
            if (_closeButton != null)
                _closeButton.onClick.RemoveListener(Close);
            if (_leaveButton != null)
                _leaveButton.onClick.RemoveListener(OnLeaveClicked);
            Loc.Changed -= RefreshControls;
        }

        private void OnDisable()
        {
            if (_open)
                Close();
        }

        private void Update()
        {
            // Esc on a keyboard; Start on a gamepad, which is also the pause button of the touch controls (an on-screen gamepad).
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            if ((keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) && (gamepad == null || !gamepad.startButton.wasPressedThisFrame))
                return;

            if (_open)
                Close();
            else if (_toggleWithEscape && !FirstPersonCamera.IsTyping)
                Open();
        }

        public void Open()
        {
            if (_open)
                return;

            _open = true;
            _cameraFeel = null; // looked up again on the first bob change: the camera may have been recreated
            RefreshControls();
            var showLobby = Match.MatchManager.InLobby && Match.MatchManager.Instance.IsWaitingRoom &&
                            (LobbyFlow.Instance == null || !LobbyFlow.Instance.WorldRegistering) && StartMatchUI.ShowForPause(true);
            if (_content != null)
                _content.SetActive(!showLobby);
            // "Leave to menu" only means something inside a match.
            if (_leaveButton != null)
                _leaveButton.gameObject.SetActive(InMatch);

            // In a match the camera relocks the cursor when this goes back to false, so Esc never leaves it free.
            if (_toggleWithEscape && !FirstPersonCamera.CursorFree)
            {
                FirstPersonCamera.CursorFree = true;
                _freedCursor = true;
            }
        }

        public void Close()
        {
            if (!_open)
                return;

            _open = false;
            StartMatchUI.ShowForPause(false);
            if (_content != null)
                _content.SetActive(false);

            if (_freedCursor)
            {
                FirstPersonCamera.CursorFree = false;
                _freedCursor = false;
            }

            PlayerPrefs.Save();
        }

        private void Wire(Slider slider, AudioChannel channel)
        {
            if (slider == null)
                return;

            slider.onValueChanged.AddListener(value =>
            {
                AudioManager.SetVolume(channel, value);
                SetPercentLabel(slider, value);
            });
        }

        // Shows the saved values without raising the change events (which would save them again).
        private void RefreshControls()
        {
            SetSlider(_masterSlider, AudioManager.GetVolume(AudioChannel.Master));
            SetSlider(_musicSlider, AudioManager.GetVolume(AudioChannel.Music));
            SetSlider(_sfxSlider, AudioManager.GetVolume(AudioChannel.Sfx));
            SetSlider(_voiceSlider, AudioManager.GetVolume(AudioChannel.Voice));
            SetSlider(_sensitivitySlider, FirstPersonCamera.SensitivityMultiplier);
            SetSlider(_bobSlider, PlayerPrefs.GetFloat(CameraFeel.BobPrefsKey, 1f));
            RefreshMic();
            RefreshFlashes();
            RefreshMapMode();
            RefreshSpeedFx();
            RefreshRenderScale();
            RefreshBotChat();
        }

        private static void SetSlider(Slider slider, float value)
        {
            if (slider == null)
                return;

            slider.SetValueWithoutNotify(value);
            SetPercentLabel(slider, slider.value);
        }

        // Each slider sits in a row that also holds a TMP label named "Value".
        private static void SetPercentLabel(Slider slider, float value)
        {
            var label = slider.transform.parent != null ? slider.transform.parent.Find("Value") : null;
            if (label != null && label.TryGetComponent(out TMP_Text text))
                text.text = Mathf.RoundToInt(value * 100f) + " %";
        }

        private void OnSensitivityChanged(float value)
        {
            FirstPersonCamera.SensitivityMultiplier = value;
            SetPercentLabel(_sensitivitySlider, value);
        }

        private void OnBobChanged(float value)
        {
            PlayerPrefs.SetFloat(CameraFeel.BobPrefsKey, value);
            SetPercentLabel(_bobSlider, value);

            // Apply live when a camera exists (in a match); in the menu it reads the saved value when it starts.
            if (_cameraFeel == null)
                _cameraFeel = FindAnyObjectByType<CameraFeel>();
            if (_cameraFeel != null)
                _cameraFeel.BobScale = value;
        }

        private void OnMicModeClicked()
        {
            if (_voiceSettings == null)
                return;

            RefreshMic();
        }

        private void OnReduceFlashesClicked()
        {
            FlashSettings.ReduceFlashes = !FlashSettings.ReduceFlashes;
            PlayerPrefs.Save();
            RefreshFlashes();
        }

        private void OnMapModeClicked()
        {
            MapSettings.Toggle = !MapSettings.Toggle;
            PlayerPrefs.Save();
            RefreshMapMode();
        }

        private void OnSpeedFxClicked()
        {
            SpeedFxSettings.Enabled = !SpeedFxSettings.Enabled;
            PlayerPrefs.Save();
            RefreshSpeedFx();
        }

        private void OnRenderScaleClicked()
        {
            RenderScaleSettings.Next();
            PlayerPrefs.Save();
            RefreshRenderScale();
        }

        // The option is added without touching the scene: the first time, the map-mode toggle is cloned right after itself (same style, same row).
        private void EnsureBotChatButton()
        {
            if (_botChatButton != null || _mapModeButton == null)
                return;

            var clone = Instantiate(_mapModeButton.gameObject, _mapModeButton.transform.parent);
            clone.name = "BotChatButton";
            clone.transform.SetSiblingIndex(_mapModeButton.transform.GetSiblingIndex() + 1);
            _botChatButton = clone.GetComponent<Button>();
            _botChatLabel = clone.GetComponentInChildren<TMP_Text>();
        }

        // Language (Español / English / Português): like the bot chat option, added without touching the scene by cloning the
        // full-width flashes toggle, placed first under the title; LanguageButton cycles the language and keeps its own label.
        private void EnsureLanguageButton()
        {
            if (_languageButton != null || _reduceFlashesButton == null)
                return;

            var clone = Instantiate(_reduceFlashesButton.gameObject, _reduceFlashesButton.transform.parent);
            clone.name = "LanguageButton";
            clone.transform.SetSiblingIndex(1);
            _languageButton = clone.AddComponent<LanguageButton>();
        }

        private static bool InMatch => ConnectionManager.Instance != null && ConnectionManager.Instance.IsConnected;

        // "Salir al menú": like the language option, cloned from the close button (same style), placed just above it.
        private void EnsureLeaveButton()
        {
            if (_leaveButton == null && _closeButton != null)
            {
                var clone = Instantiate(_closeButton.gameObject, _closeButton.transform.parent);
                clone.name = "LeaveButton";
                clone.transform.SetSiblingIndex(_closeButton.transform.GetSiblingIndex());
                _leaveButton = clone.GetComponent<Button>();
                var label = clone.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    if (label.TryGetComponent<LocalizedText>(out var localized))
                        localized.Key = "ajustes.salir_menu";
                    else
                        label.text = Loc.T("ajustes.salir_menu");
                }
            }

            if (_leaveButton != null)
            {
                _leaveButton.onClick.AddListener(OnLeaveClicked);
                _leaveButton.gameObject.SetActive(false);
            }
        }

        private void OnLeaveClicked()
        {
            Close();
            if (ConnectionManager.Instance != null)
                _ = ConnectionManager.Instance.ReturnToMenu();
        }

        private void OnBotChatClicked()
        {
            BotChatSettings.Next();
            PlayerPrefs.Save();
            RefreshBotChat();
        }

        private void RefreshBotChat()
        {
            if (_botChatLabel != null)
                _botChatLabel.text = Loc.T("ajustes.charla", BotChatSettings.Label(BotChatSettings.Mode));
        }

        private void RefreshRenderScale()
        {
            if (_renderScaleLabel != null)
                _renderScaleLabel.text = Loc.T("ajustes.resolucion", Mathf.RoundToInt(RenderScaleSettings.Value * 100f));
        }

        private void RefreshSpeedFx()
        {
            if (_speedFxLabel != null)
                _speedFxLabel.text = Loc.T("ajustes.velocidad", Loc.T(SpeedFxSettings.Enabled ? "comun.si" : "comun.no"));
        }

        private void RefreshMapMode()
        {
            if (_mapModeLabel != null)
                _mapModeLabel.text = Loc.T("ajustes.mapa", Loc.T(MapSettings.Toggle ? "ajustes.mapa_alternar" : "ajustes.mapa_mantener"));
        }

        private void RefreshFlashes()
        {
            if (_reduceFlashesLabel != null)
                _reduceFlashesLabel.text = Loc.T("ajustes.destellos", Loc.T(FlashSettings.ReduceFlashes ? "comun.si" : "comun.no"));
        }

        private void RefreshMic()
        {
            if (_voiceSettings == null)
                return;

            // Push-to-talk was removed: the mic is always open and M turns it on and off.
            if (_micModeButton != null)
                _micModeButton.gameObject.SetActive(false);
            if (_micModeLabel != null)
                _micModeLabel.text = Loc.T("ajustes.mic_abierto");
            if (_talkKeyLabel != null)
                _talkKeyLabel.text = Loc.T("ajustes.silenciar");
        }

        // Menus and the match scene may not have one yet; without it the sliders would not react to the mouse.
        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null)
                return;

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
    }
}
