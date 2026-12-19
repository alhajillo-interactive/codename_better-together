using BetterTogether.Localization;
using BetterTogether.Match;
using BetterTogether.Networking;
using BetterTogether.Player;
using BetterTogether.UI;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Shows the connected players and the current room code, with a local shortcut to copy it.</summary>
public class StartMatchUI : MonoBehaviour
{
    [SerializeField] bool openWithPause;
    [SerializeField] TMP_Text roomCodeText;
    [SerializeField] Button copyButton;
    [SerializeField] TMP_Text copyLabel;
    [SerializeField] Image copyIcon;
    [SerializeField] InputGlyphs inputGlyphs;
    [SerializeField] TMP_Text playersHeader;
    [SerializeField] TMP_Text[] playerRows;
    [SerializeField] Color waitingCheckColor = new(1f, 1f, 1f, 0f);
    [SerializeField] Color readyCheckColor = new(0.07075471f, 1f, 0.28243357f, 1f);
    [Min(0.1f)] [SerializeField] float refreshInterval = 1f;
    [Min(0.1f)] [SerializeField] float copiedSeconds = 1.5f;

    const int MaxRows = 16;
    static string CamperColor => UiTheme.Hex(UiTheme.Safe.roleCamper);
    static string WaitColor => UiTheme.Hex(UiTheme.WithAlpha(UiTheme.Safe.cream, 0.7f));

    readonly PlayerCharacter[] _order = new PlayerCharacter[MaxRows];
    readonly int[] _orderIds = new int[MaxRows];
    Image[] _playerChecks;
    GraphicRaycaster _raycaster;
    InputAction _copyAction;
    int _lastSignature;
    bool _hasSignature;
    float _nextRefresh;
    float _copiedUntil = -1f;
    string _roomCode = "";
    static int _shownCount;

    /// <summary>True while a room panel is visible, so the HUD can hide its duplicate waiting line.</summary>
    public static bool Visible => _shownCount > 0;

    void Awake()
    {
        _raycaster = GetComponent<GraphicRaycaster>();
        if (playerRows != null)
        {
            _playerChecks = new Image[playerRows.Length];
            for (var i = 0; i < playerRows.Length; i++)
                if (playerRows[i] != null) _playerChecks[i] = playerRows[i].GetComponentInChildren<Image>(true);
        }
        _copyAction = new InputAction("CopyRoomCode", InputActionType.Button);
        _copyAction.AddBinding("<Keyboard>/enter");
        _copyAction.AddBinding("<Keyboard>/numpadEnter");
        _copyAction.AddBinding("<Gamepad>/select");
        if (copyButton != null) copyButton.onClick.AddListener(CopyCode);
        // In the house lobby, the bottom line and a beacon tell everyone to stand at the door (added here: no prefab edit).
        if (!openWithPause && GetComponent<LobbyDoorGuide>() == null) gameObject.AddComponent<LobbyDoorGuide>();
    }

    void Start()
    {
        ApplyCreamText();
        MatchManager.OnGameStarted += OnGameStarted;
        MatchManager.OnLobby += OnLobby;
        if (openWithPause) gameObject.SetActive(false);
    }

    void OnEnable()
    {
        _shownCount++;
        _hasSignature = false;
        _copiedUntil = -1f;
        ClearRows();
        _copyAction.Enable();
        InputDeviceWatcher.Changed += OnDeviceChanged;
        Loc.Changed += OnLanguageChanged;
        RefreshRoomCode();
        RefreshCopyPrompt();
    }

    void OnDisable()
    {
        _shownCount = Mathf.Max(0, _shownCount - 1);
        _copyAction?.Disable();
        InputDeviceWatcher.Changed -= OnDeviceChanged;
        Loc.Changed -= OnLanguageChanged;
    }

    void OnDestroy()
    {
        MatchManager.OnGameStarted -= OnGameStarted;
        MatchManager.OnLobby -= OnLobby;
        if (copyButton != null) copyButton.onClick.RemoveListener(CopyCode);
        _copyAction?.Dispose();
    }

    void Update()
    {
        var flow = LobbyFlow.Instance;
        var doorLobby = flow != null && flow.UsesDoor;
        if (_raycaster != null) _raycaster.enabled = !doorLobby || Cursor.lockState != CursorLockMode.Locked;
        if (flow != null && !doorLobby && flow.Loading && !flow.HasStarted)
        {
            gameObject.SetActive(false);
            return;
        }
        var manager = MatchManager.Instance;
        if (manager != null && manager.Phase != MatchPhase.Waiting)
        {
            gameObject.SetActive(false);
            return;
        }

        // The session can become valid before the match manager spawns.
        RefreshRoomCode();
        if (!FirstPersonCamera.IsTyping && _copyAction.WasPressedThisFrame()) CopyCode();
        if (_copiedUntil > 0f && Time.unscaledTime >= _copiedUntil)
        {
            _copiedUntil = -1f;
            RefreshCopyPrompt();
        }
        if (manager == null) return;

        var signature = ComputeSignature(manager);
        if (!_hasSignature || signature != _lastSignature || Time.unscaledTime >= _nextRefresh)
        {
            _hasSignature = true;
            _lastSignature = signature;
            _nextRefresh = Time.unscaledTime + refreshInterval;
            Rebuild(manager);
        }
    }

    void ApplyCreamText()
    {
        var theme = UiTheme.Current;
        if (theme == null) return;
        if (roomCodeText != null) roomCodeText.color = theme.cream;
        if (playersHeader != null) playersHeader.color = theme.cream;
        if (playerRows != null)
            foreach (var row in playerRows)
                if (row != null) row.color = theme.cream;
        var label = roomCodeText != null ? roomCodeText.transform.parent.Find("RoomCodeLabel") : null;
        if (label != null && label.TryGetComponent<TMP_Text>(out var labelText)) labelText.color = theme.cream;
    }

    void OnGameStarted() => gameObject.SetActive(false);

    void OnLobby()
    {
        if (!openWithPause) gameObject.SetActive(true);
    }

    public static bool ShowForPause(bool show)
    {
        var found = false;
        foreach (var panel in FindObjectsByType<StartMatchUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!panel.openWithPause) continue;
            panel.gameObject.SetActive(show);
            found = true;
        }
        return found;
    }

    static bool ReadyInLobby(PlayerCharacter character)
    {
        var flow = LobbyFlow.Instance;
        return flow != null && flow.UsesDoor
            ? flow.DoorOpened ? flow.HasLeftHouse(character) : flow.IsAtDoor(character)
            : character.IsReady;
    }

    static int ComputeSignature(MatchManager manager)
    {
        unchecked
        {
            var hash = 17;
            foreach (var character in PlayerCharacter.All)
            {
                if (character == null || character.Object == null || !character.Object.IsValid) continue;
                hash = hash * 31 + character.Participant.Raw;
                hash = hash * 31 + (ReadyInLobby(character) ? 1 : 0);
                hash = hash * 31 + (character.WantsCamper ? 1 : 0);
            }
            hash = hash * 31 + manager.PredictedNextCamper.PlayerId;
            hash = hash * 31 + manager.PlayerCount;
            return hash;
        }
    }

    void Rebuild(MatchManager manager)
    {
        var count = 0;
        foreach (var character in PlayerCharacter.All)
        {
            if (count >= MaxRows) break;
            if (character == null || character.Object == null || !character.Object.IsValid) continue;
            var id = character.Participant.Raw;
            var duplicate = false;
            for (var j = 0; j < count; j++) duplicate |= _orderIds[j] == id;
            if (duplicate) continue;

            var at = count++;
            while (at > 0 && _orderIds[at - 1] > id)
            {
                _orderIds[at] = _orderIds[at - 1];
                _order[at] = _order[at - 1];
                at--;
            }
            _orderIds[at] = id;
            _order[at] = character;
        }

        var camper = manager.PredictedNextCamper;
        for (var i = 0; i < count; i++)
        {
            var character = _order[i];
            var isBot = character.IsBot;
            var isLocal = !isBot && character.Object.StateAuthority == manager.Runner.LocalPlayer;
            var ready = ReadyInLobby(character);
            if (playerRows == null || i >= playerRows.Length || playerRows[i] == null) continue;
            var row = playerRows[i];
            row.gameObject.SetActive(true);
            SetRowReady(i, ready);
            var isCamper = !isBot && camper != PlayerRef.None && character.Object.StateAuthority == camper;
            row.text = string.Concat(
                character.DisplayName,
                isBot ? $" <size=70%><color={WaitColor}>bot</color></size>" : "",
                isLocal ? Loc.T("sala.tu") : "",
                isCamper ? $"   <color={CamperColor}>{Loc.T("sala.campista")}</color>" : "",
                !isBot && character.WantsCamper ? $"   <color={CamperColor}>{Loc.T("sala.quiere")}</color>" : "");
        }
        if (playerRows != null)
            for (var i = count; i < playerRows.Length; i++)
            {
                if (playerRows[i] != null) playerRows[i].text = "";
                SetRowReady(i, false);
            }
        for (var i = 0; i < count; i++) _order[i] = null;

        var max = ConnectionManager.Instance != null ? ConnectionManager.Instance.MaxPlayers : MaxRows;
        if (playersHeader != null) playersHeader.text = Loc.T("sala.jugadores", manager.PlayerCount, max);
    }

    void ClearRows()
    {
        if (playerRows == null) return;
        for (var i = 0; i < playerRows.Length; i++)
        {
            if (playerRows[i] != null)
            {
                playerRows[i].gameObject.SetActive(true);
                playerRows[i].text = "";
            }
            SetRowReady(i, false);
        }
    }

    void SetRowReady(int index, bool ready)
    {
        if (_playerChecks == null || index >= _playerChecks.Length || _playerChecks[index] == null) return;
        _playerChecks[index].color = ready ? readyCheckColor : waitingCheckColor;
    }

    void RefreshRoomCode()
    {
        var runner = ConnectionManager.Instance != null ? ConnectionManager.Instance.Runner : MatchManager.Instance?.Runner;
        var code = runner != null && runner.SessionInfo is { IsValid: true } info ? info.Name : "";
        _roomCode = code ?? "";
        var shown = string.IsNullOrEmpty(_roomCode) ? "\u2014" : _roomCode;
        if (roomCodeText != null && roomCodeText.text != shown) roomCodeText.text = shown;
        if (copyButton != null) copyButton.interactable = !string.IsNullOrEmpty(_roomCode);
    }

    void CopyCode()
    {
        RefreshRoomCode();
        if (string.IsNullOrEmpty(_roomCode)) return;
        GUIUtility.systemCopyBuffer = _roomCode;
        _copiedUntil = Time.unscaledTime + copiedSeconds;
        RefreshCopyPrompt();
    }

    void OnDeviceChanged(bool gamepad) => RefreshCopyPrompt();

    void OnLanguageChanged()
    {
        _hasSignature = false;
        RefreshCopyPrompt();
    }

    void RefreshCopyPrompt()
    {
        var sprite = inputGlyphs != null ? inputGlyphs.ForAction(_copyAction) : null;
        if (copyIcon != null)
        {
            copyIcon.sprite = sprite;
            copyIcon.enabled = sprite != null;
        }
        var label = Loc.T(_copiedUntil > Time.unscaledTime ? "sala.copiado" : "sala.copiar");
        if (copyLabel != null)
            copyLabel.text = sprite != null && copyIcon != null ? label : $"[{ControlLabels.KeyText(_copyAction)}] {label}";
    }
}
