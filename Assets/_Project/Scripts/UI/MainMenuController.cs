using BetterTogether.Localization;
using System.Threading.Tasks;
using BetterTogether.Networking;
using BetterTogether.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// Main menu: create or join a room by code, set the player name, credits and quit.
    /// Connects through <see cref="ConnectionManager"/>, which loads the gameplay scene on success.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        private enum JoinMode
        {
            Create,
            Join,
        }

        private const string RoomCodeChars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private const int GeneratedCodeLength = 5;
        private const int MaxRoomCodeLength = 8;
        private const int MinRoomCodeLength = 3;
        private const string LastRoomKey = "BetterTogether.LastRoom";

        private static Color ErrorColor => UiTheme.Safe.hatDark;

        [SerializeField] Button createRoomBTN;
        [SerializeField] Button joinRoomBTN;
        [SerializeField] Button creditsBTN;
        [SerializeField] Button exitBTN;
        [SerializeField] private MainMenuCamera _menuCamera;
        [Tooltip("Optional: opens the settings panel (built by GnoMore/Construir ajustes).")]
        [SerializeField] Button settingsBTN;
        [SerializeField] SettingsPanel settingsPanel;
        [Tooltip("Optional: opens the public games panel (built by GnoMore/Construir partidas públicas).")]
        [SerializeField] Button publicBTN;
        [SerializeField] PublicLobbyPanel publicPanel;
        [SerializeField] Button joinBTN;
        [SerializeField] Button creditsCloseBTN;
        [SerializeField] GameObject credits;
        [SerializeField] GameObject mainMenu;
        [SerializeField] private GameObject _buttonsContainer;
        [SerializeField] GameObject joinUI;
        [SerializeField] TMP_InputField roomName;
        [SerializeField] TMP_InputField playerName;
        [Tooltip("Optional label for validation, progress and connection errors. No label is created when left empty.")]
        [SerializeField] TMP_Text _status;
        [Tooltip("Optional: 'Back' button of the connect screen (Esc does the same).")]
        [SerializeField] Button backBTN;

        private bool _busy;
        private MainMenuPanelTransition _buttonsTransition;
        private MainMenuPanelTransition _connectionTransition;

        private void Awake()
        {
            joinUI.SetActive(false);
            _buttonsTransition = MainMenuPanelTransition.GetOrAdd(_buttonsContainer);
            _connectionTransition = MainMenuPanelTransition.GetOrAdd(joinUI);
            createRoomBTN.onClick.AddListener(OpenCreateMenu);
            joinRoomBTN.onClick.AddListener(OpenJoinMenu);
            creditsBTN.onClick.AddListener(ShowCredits);
            exitBTN.onClick.AddListener(ExitGame);
            joinBTN.onClick.AddListener(OnSubmitClicked);
            creditsCloseBTN.onClick.AddListener(CreditClose);
            if (backBTN != null)
                backBTN.onClick.AddListener(BackToMainMenu);
            if (settingsBTN != null)
                settingsBTN.onClick.AddListener(OpenSettings);
            if (publicBTN != null)
                publicBTN.onClick.AddListener(OpenPublic);
            if (publicPanel != null)
                publicPanel.Closed += OnPublicClosed;

            roomName.characterLimit = MaxRoomCodeLength;
            roomName.onValueChanged.AddListener(OnRoomNameChanged);
            playerName.characterLimit = LocalPlayerProfile.MaxNameLength;

            SetStatus(null);

            mainMenu.SetActive(true);
            _buttonsTransition.HideImmediate();
            _connectionTransition.HideImmediate();
            credits.SetActive(false);
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            var pending = ConnectionManager.PendingMenuMessage;
            if (!string.IsNullOrEmpty(pending))
            {
                ConnectionManager.PendingMenuMessage = null;
                OpenJoinPanel(JoinMode.Join);
                SetStatus(pending, true);
            }
            else _buttonsTransition.Show();
        }

        private void OnDestroy()
        {
            createRoomBTN.onClick.RemoveListener(OpenCreateMenu);
            joinRoomBTN.onClick.RemoveListener(OpenJoinMenu);
            creditsBTN.onClick.RemoveListener(ShowCredits);
            exitBTN.onClick.RemoveListener(ExitGame);
            joinBTN.onClick.RemoveListener(OnSubmitClicked);
            creditsCloseBTN.onClick.RemoveListener(CreditClose);
            if (backBTN != null)
                backBTN.onClick.RemoveListener(BackToMainMenu);
            if (settingsBTN != null)
                settingsBTN.onClick.RemoveListener(OpenSettings);
            if (publicBTN != null)
                publicBTN.onClick.RemoveListener(OpenPublic);
            if (publicPanel != null)
                publicPanel.Closed -= OnPublicClosed;
            roomName.onValueChanged.RemoveListener(OnRoomNameChanged);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (settingsPanel != null && settingsPanel.IsOpen)
                return; // the panel closes itself with Esc

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (credits.activeSelf)
                    CreditClose();
                else if (publicPanel != null && publicPanel.IsOpen)
                    publicPanel.Close();
                else if (_connectionTransition.IsShown && !_busy)
                    BackToMainMenu();
            }
            else if (_connectionTransition.CanInteract && !_busy
                && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                OnSubmitClicked();
            }
        }

        private void OpenSettings()
        {
            if (settingsPanel != null)
                settingsPanel.Open();
        }

        private void OpenPublic()
        {
            if (publicPanel == null)
                return;

            _buttonsTransition.Hide();
            publicPanel.Open();
            if (_menuCamera != null) _menuCamera.MoveToPublic();
        }

        private void OnPublicClosed()
        {
            _buttonsTransition.Show(0.28f);
            if (_menuCamera != null) _menuCamera.MoveToMainMenu();
        }

        private void CreditClose()
        {
            credits.SetActive(false);
            _buttonsTransition.Show(0.28f);
            if (_menuCamera != null) _menuCamera.MoveToMainMenu();
        }

        private void ShowCredits()
        {
            credits.SetActive(true);
            _buttonsTransition.Hide();
            if (_menuCamera != null) _menuCamera.MoveToCredits();
        }

        private void ExitGame() => Application.Quit();

        private void OpenCreateMenu() => OpenJoinPanel(JoinMode.Create);

        private void OpenJoinMenu() => OpenJoinPanel(JoinMode.Join);

        private void BackToMainMenu()
        {
            _connectionTransition.Hide();
            _buttonsTransition.Show(0.28f);
            SetStatus(null);
            if (_menuCamera != null) _menuCamera.MoveToMainMenu();
        }

        /// <summary>Opens the connect panel: Create fills a fresh random code, Join prefills the last used one.</summary>
        private void OpenJoinPanel(JoinMode mode)
        {
            _buttonsTransition.Hide();
            if (_menuCamera != null) _menuCamera.MoveToConnection();

            roomName.text = mode == JoinMode.Create ? GenerateRoomCode() : PlayerPrefs.GetString(LastRoomKey, "");
            playerName.text = LocalPlayerProfile.Name;
            // The confirm button says what it does: create a room or join one (shared mode joins or creates the same way).
            var joinLabel = joinBTN.GetComponentInChildren<TMP_Text>(true);
            if (joinLabel != null)
                joinLabel.text = Loc.T(mode == JoinMode.Create ? "menu.crear" : "menu.unirse");
            SetStatus(null);
            SetInteractable(true);
            _connectionTransition.Show(0.28f);
        }

        private static string GenerateRoomCode()
        {
            var chars = new char[GeneratedCodeLength];
            for (var i = 0; i < chars.Length; i++)
                chars[i] = RoomCodeChars[Random.Range(0, RoomCodeChars.Length)];
            return new string(chars);
        }

        private void OnRoomNameChanged(string value)
        {
            var upper = value.ToUpperInvariant();
            if (upper != value)
                roomName.SetTextWithoutNotify(upper);
        }

        private void OnSubmitClicked() => _ = SubmitAsync();

        private async Task SubmitAsync()
        {
            if (_busy || !_connectionTransition.CanInteract)
                return;

            var code = roomName.text.Trim().ToUpperInvariant();
            if (code.Length < MinRoomCodeLength)
            {
                SetStatus(Loc.T("conexion.codigo_falta"), true);
                return;
            }

            var manager = ConnectionManager.Instance != null ? ConnectionManager.Instance : FindAnyObjectByType<ConnectionManager>();
            if (manager == null)
            {
                SetStatus(Loc.T("conexion.sin_gestor"), true);
                return;
            }

            var chosenName = LocalPlayerProfile.Sanitize(playerName.text);
            if (string.IsNullOrEmpty(chosenName))
                chosenName = Loc.T("conexion.nombre_azar", Random.Range(1000, 10000));
            LocalPlayerProfile.Name = chosenName;
            playerName.SetTextWithoutNotify(LocalPlayerProfile.Name);

            PlayerPrefs.SetString(LastRoomKey, code);
            PlayerPrefs.Save();

            _busy = true;
            SetInteractable(false);
            SetStatus(Loc.T("conexion.conectando"));

            var ok = false;
            try
            {
                ok = await manager.JoinOrCreate(code);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e, this);
            }

            // On success the gameplay scene is loading and this menu goes away with it.
            if (this == null || ok)
                return;

            _busy = false;
            SetInteractable(true);
            SetStatus(string.IsNullOrEmpty(manager.LastError) ? Loc.T("conexion.fallo") : manager.LastError, true);
        }

        private void SetInteractable(bool value)
        {
            createRoomBTN.interactable = value;
            joinRoomBTN.interactable = value;
            if (publicBTN != null)
                publicBTN.interactable = value;
            creditsBTN.interactable = value;
            exitBTN.interactable = value;
            joinBTN.interactable = value;
            roomName.interactable = value;
            playerName.interactable = value;
        }

        private void SetStatus(string message, bool isError = false)
        {
            if (_status == null)
                return;

            _status.text = message ?? "";
            _status.color = isError ? ErrorColor : UiTheme.Safe.cream; // sits over the menu illustration
            _status.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

    }
}
