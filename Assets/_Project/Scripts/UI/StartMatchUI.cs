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

/// <summary>
/// Lobby screen: room code (copyable), connected players with "(tú)", who will be the next camper, who is ready, and the
/// start button (master only). The list is rebuilt only when something it shows changes (checked with an int signature,
/// no allocations), plus a slow refresh to pick up renamed players. Everything it shows is already replicated state.
/// </summary>
public class StartMatchUI : MonoBehaviour
{
    [SerializeField] Button startButton;
    [SerializeField] bool openWithPause;
    GraphicRaycaster _raycaster;

    [Header("Lobby (built by GnoMore/Construir lobby)")]
    [Tooltip("Label with the start button text.")]
    [SerializeField] TMP_Text startLabel;
    [Tooltip("Big room code text.")]
    [SerializeField] TMP_Text roomCodeText;
    [Tooltip("Copies the room code to the clipboard.")]
    [SerializeField] Button copyButton;
    [Tooltip("Label of the copy button (shows a confirmation for a moment).")]
    [SerializeField] TMP_Text copyLabel;
    [Tooltip("Header: connected players over room size.")]
    [SerializeField] TMP_Text playersHeader;
    [Tooltip("One text per player row, top to bottom; extra rows stay hidden.")]
    [SerializeField] TMP_Text[] playerRows;
    [Tooltip("Says who will be the camper of the next match.")]
    [SerializeField] TMP_Text camperInfo;
    [Tooltip("Shows how many players are missing to start (empty when there are enough).")]
    [SerializeField] TMP_Text statusText;
    [Tooltip("Toggles the local player's ready flag.")]
    [SerializeField] Button readyButton;
    [Tooltip("Label of the ready button.")]
    [SerializeField] TMP_Text readyLabel;

    [Tooltip("Seconds between forced refreshes (catches renamed players, which the signature cannot see).")]
    [Min(0.1f)] [SerializeField] float refreshInterval = 1f;
    [Tooltip("Vertical gap (UI units) between the ready button and the bot difficulty button cloned above it.")]
    [Min(0f)] [SerializeField] float difficultyButtonSpacing = 12f;
    [Tooltip("Seconds the copy button shows its confirmation.")]
    [Min(0.1f)] [SerializeField] float copiedSeconds = 1.5f;

    // Bot difficulty selector (B4.2): a clone of the ready button built at runtime (the lobby scene is not edited), shown only with bots.
    Button _difficultyButton;
    TMP_Text _difficultyLabel;

    const int MaxRows = 16;
    // Rich-text colours come from the theme (cached strings); the rows sit over the dark lobby backdrop.
    static string CamperColor => UiTheme.Hex(UiTheme.Safe.roleCamper);
    static string ReadyColor => UiTheme.Hex(UiTheme.Safe.leafLight);
    static string WaitColor => UiTheme.Hex(UiTheme.WithAlpha(UiTheme.Safe.cream, 0.7f));

    readonly PlayerCharacter[] _order = new PlayerCharacter[MaxRows];
    readonly int[] _orderIds = new int[MaxRows];
    int _lastSignature;
    bool _hasSignature;
    float _nextRefresh;
    float _copiedUntil = -1f;
    string _roomCode = "";

    void Start()
    {
        _raycaster = GetComponent<GraphicRaycaster>();
        startButton.onClick.AddListener(StartMatchBTN);
        if (copyButton != null) copyButton.onClick.AddListener(CopyCode);
        if (readyButton != null) readyButton.onClick.AddListener(ToggleReady);
        BuildDifficultyButton();
        ApplyCreamText();
        if (copyLabel != null) copyLabel.text = Loc.T("sala.copiar");
        MatchManager.OnGameStarted += OnGameStarted;
        MatchManager.OnLobby += OnLobby;
        if (openWithPause) gameObject.SetActive(false);
    }

    void OnEnable()
    {
        _shownCount++;
        _hasSignature = false;
        _roomCode = "";
    }

    void Update()
    {
        var doorLobby = LobbyFlow.Instance != null && LobbyFlow.Instance.UsesDoor;
        if (_raycaster != null) _raycaster.enabled = !doorLobby || Cursor.lockState != CursorLockMode.Locked;
        if (LobbyFlow.Instance != null && !doorLobby && LobbyFlow.Instance.Loading && !LobbyFlow.Instance.HasStarted)
        {
            gameObject.SetActive(false);
            return;
        }
        var manager = MatchManager.Instance;

        // Hide as soon as the countdown starts, not only when playing.
        if (manager != null && manager.Phase != MatchPhase.Waiting)
        {
            gameObject.SetActive(false);
            return;
        }

        if (manager == null)
            return;

        if (!FirstPersonCamera.IsTyping && Keyboard.current != null)
        {
            // Enter starts (master only); R toggles ready. The lobby frees the cursor, so the buttons work too.
            if (!openWithPause && Keyboard.current.enterKey.wasPressedThisFrame && IsMaster(manager))
                StartMatchBTN();
            if (Keyboard.current.rKey.wasPressedThisFrame)
                ToggleReady();
        }

        var signature = ComputeSignature(manager);
        if (!_hasSignature || signature != _lastSignature || Time.unscaledTime >= _nextRefresh)
        {
            _hasSignature = true;
            _lastSignature = signature;
            _nextRefresh = Time.unscaledTime + refreshInterval;
            Rebuild(manager);
        }

        if (_copiedUntil > 0f && Time.unscaledTime >= _copiedUntil)
        {
            _copiedUntil = -1f;
            if (copyLabel != null) copyLabel.text = Loc.T("sala.copiar");
        }
    }

    void OnDestroy()
    {
        MatchManager.OnGameStarted -= OnGameStarted;
        MatchManager.OnLobby -= OnLobby;
    }

    // The lobby sits over the dark world now (no painted backdrop): its texts are cream with the ink outline. The match scenes'
    // instances still carry the old ink colours as overrides, so the colour is applied here instead of trusting them.
    void ApplyCreamText()
    {
        var theme = UiTheme.Current;
        if (theme == null)
            return;
        foreach (var text in new[] { roomCodeText, playersHeader, camperInfo, statusText })
            if (text != null)
                text.color = theme.cream;
        if (playerRows != null)
            foreach (var row in playerRows)
                if (row != null)
                    row.color = theme.cream;
        var label = roomCodeText != null ? roomCodeText.transform.parent.Find("RoomCodeLabel") : null;
        if (label != null && label.TryGetComponent<TMP_Text>(out var labelText))
            labelText.color = theme.cream;
    }

    private static int _shownCount;

    /// <summary>True while a lobby screen is on screen (the match HUD hides its own waiting line meanwhile).</summary>
    public static bool Visible => _shownCount > 0;

    private void OnDisable() => _shownCount = Mathf.Max(0, _shownCount - 1);

    private void OnGameStarted()
    {
        gameObject.SetActive(false);
    }

    private void OnLobby()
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

    void BuildDifficultyButton()
    {
        if (readyButton == null || readyButton.transform.parent == null)
            return;

        _difficultyButton = Instantiate(readyButton, readyButton.transform.parent);
        _difficultyButton.name = "BotDifficultyButton";
        // The parent has no layout group: the clone would sit on top of the ready button and steal its clicks.
        var ready = (RectTransform)readyButton.transform;
        ((RectTransform)_difficultyButton.transform).anchoredPosition =
            ready.anchoredPosition + new Vector2(0f, ready.rect.height + difficultyButtonSpacing);
        _difficultyButton.onClick.RemoveAllListeners();
        _difficultyButton.onClick.AddListener(CycleDifficulty);
        _difficultyLabel = _difficultyButton.GetComponentInChildren<TMP_Text>(true);
        _difficultyButton.gameObject.SetActive(false);
    }

    void CycleDifficulty()
    {
        var manager = MatchManager.Instance;
        if (manager == null)
            return;

        var next = (byte)((manager.BotDifficultyLevel + 1) % 3);
        // The label follows the replicated value (ComputeSignature), so a refused request never shows a wrong level.
        manager.SetBotDifficulty(next);
    }

    static bool IsMaster(MatchManager manager) => manager.Runner != null && manager.Runner.IsSharedModeMasterClient;

    // Cheap int digest of everything the lobby shows except names: who is here, who is ready, the camper prediction,
    // whether this client is the master and the room size.
    static int ComputeSignature(MatchManager manager)
    {
        unchecked
        {
            var hash = 17;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                hash = hash * 31 + character.Participant.Raw;
                hash = hash * 31 + (character.IsReady ? 1 : 0);
                hash = hash * 31 + (character.WantsCamper ? 1 : 0);
            }

            hash = hash * 31 + manager.PredictedNextCamper.PlayerId;
            hash = hash * 31 + (IsMaster(manager) ? 1 : 0);
            hash = hash * 31 + manager.PlayerCount;
            hash = hash * 31 + manager.BotDifficultyLevel;
            hash = hash * 31 + (manager.FillWithBots ? 1 : 0);
            return hash;
        }
    }

    // Rebuilds every text from the replicated state. Runs only when the signature changes (or on the slow refresh).
    void Rebuild(MatchManager manager)
    {
        // Players sorted by id, one entry per id (a role change can briefly leave two characters for the same player).
        var count = 0;
        var all = PlayerCharacter.All;
        for (var i = 0; i < all.Count && count < MaxRows; i++)
        {
            var character = all[i];
            if (character.Object == null || !character.Object.IsValid)
                continue;

            // Keyed by participant, not by state authority: the master's bots share its authority but are their own rows.
            var id = character.Participant.Raw;
            var duplicate = false;
            for (var j = 0; j < count; j++)
                duplicate |= _orderIds[j] == id;
            if (duplicate)
                continue;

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
        var doorLobby = LobbyFlow.Instance != null && LobbyFlow.Instance.UsesDoor;
        var readyCount = 0;
        var localReady = false;
        for (var i = 0; i < count; i++)
        {
            var character = _order[i];
            var isBot = character.IsBot;
            var isLocal = !isBot && character.Object.StateAuthority == manager.Runner.LocalPlayer;
            var ready = doorLobby
                ? (LobbyFlow.Instance.DoorOpened ? LobbyFlow.Instance.HasLeftHouse(character) : LobbyFlow.Instance.IsAtDoor(character))
                : character.IsReady;
            if (ready && !isBot) readyCount++;
            if (isLocal) localReady = ready;

            if (playerRows == null || i >= playerRows.Length || playerRows[i] == null)
                continue;

            var row = playerRows[i];
            row.gameObject.SetActive(true);
            var isCamper = !isBot && camper != PlayerRef.None && character.Object.StateAuthority == camper;
            row.text = string.Concat(
                character.DisplayName,
                isBot ? $" <size=70%><color={WaitColor}>bot</color></size>" : "",
                isLocal ? Loc.T("sala.tu") : "",
                isCamper ? $"   <color={CamperColor}>{Loc.T("sala.campista")}</color>" : "",
                !isBot && character.WantsCamper ? $"   <color={CamperColor}>{Loc.T("sala.quiere")}</color>" : "",
                ready ? $"   <color={ReadyColor}>{Loc.T("sala.listo")}</color>" : $"   <color={WaitColor}>{Loc.T("sala.esperando")}</color>");
        }

        if (playerRows != null)
        {
            for (var i = count; i < playerRows.Length; i++)
            {
                if (playerRows[i] != null)
                    playerRows[i].gameObject.SetActive(false);
            }
        }

        // _order holds references to characters; drop them so a despawned player isn't kept alive.
        for (var i = 0; i < count; i++)
            _order[i] = null;

        var max = ConnectionManager.Instance != null ? ConnectionManager.Instance.MaxPlayers : MaxRows;
        var total = manager.PlayerCount;
        var min = manager.MinPlayers;
        var master = IsMaster(manager);
        readyCount = doorLobby
            ? (LobbyFlow.Instance.DoorOpened ? LobbyFlow.Instance.PlayersOutsideHouse : LobbyFlow.Instance.PlayersAtDoor)
            : manager.ReadyPlayerCount;

        if (playersHeader != null) playersHeader.text = Loc.T("sala.jugadores", total, max);

        if (camperInfo != null)
        {
            // Volunteers (the old man's glasses from the burrow's coat rack) win: the draw is among them.
            var volunteers = 0;
            for (var i = 0; i < all.Count; i++)
                if (all[i] != null && !all[i].IsBot && all[i].WantsCamper)
                    volunteers++;
            camperInfo.text = manager.HasBotCamper
                ? Loc.T("sala.campista_bot")
                : volunteers > 0
                ? Loc.T(volunteers == 1 ? "sala.un_voluntario" : "sala.voluntarios", volunteers)
                : camper != PlayerRef.None
                    ? Loc.T("sala.proximo_campista", $"<color={CamperColor}>{NameOf(camper)}</color>")
                    // The coat rack can only be reached in a lobby the players walk around.
                    : Loc.T(MatchManager.PlayableLobby ? "sala.sorteo_perchero" : "sala.sorteo");
        }

        if (statusText != null)
        {
            var missing = min - total;
            statusText.text = missing > 0
                ? Loc.T(missing == 1 ? "sala.falta_uno" : "sala.faltan", missing)
                : doorLobby ? LobbyFlow.Instance.StatusText
                : !manager.AllHumansReady ? Loc.T("sala.todos_listos", readyCount, total)
                : master ? "" : Loc.T("sala.esperando_anfitrion");
        }

        startButton.gameObject.SetActive(master && !doorLobby);
        if (readyButton != null) readyButton.gameObject.SetActive(!doorLobby);
        startButton.interactable = total >= min && manager.AllHumansReady;
        if (startLabel != null) startLabel.text = Loc.T("sala.empezar", readyCount, total);

        if (readyLabel != null) readyLabel.text = Loc.T(localReady ? "sala.quitar_listo" : "sala.estoy_listo");

        if (_difficultyButton != null)
        {
            // Everyone sees the replicated level; any player may cycle it while the lobby is open.
            _difficultyButton.gameObject.SetActive(manager.FillWithBots);
            if (_difficultyLabel != null) _difficultyLabel.text = Loc.T("sala.bots", BetterTogether.Bot.BotDifficulty.LevelName(manager.BotDifficultyLevel));
        }

        if (string.IsNullOrEmpty(_roomCode))
        {
            var runner = ConnectionManager.Instance != null ? ConnectionManager.Instance.Runner : null;
            _roomCode = runner != null && runner.SessionInfo.IsValid ? runner.SessionInfo.Name : "";
            if (roomCodeText != null) roomCodeText.text = string.IsNullOrEmpty(_roomCode) ? "—" : _roomCode;
        }

        if (copyButton != null) copyButton.interactable = !string.IsNullOrEmpty(_roomCode);
    }

    static string NameOf(PlayerRef player)
    {
        var all = PlayerCharacter.All;
        for (var i = 0; i < all.Count; i++)
        {
            if (all[i].Object != null && all[i].Object.IsValid && all[i].Object.StateAuthority == player)
                return all[i].DisplayName;
        }

        return Loc.T("comun.jugador_n", player.PlayerId);
    }

    void CopyCode()
    {
        if (string.IsNullOrEmpty(_roomCode))
            return;

        GUIUtility.systemCopyBuffer = _roomCode;
        if (copyLabel != null) copyLabel.text = Loc.T("sala.copiado");
        _copiedUntil = Time.unscaledTime + copiedSeconds;
    }

    void ToggleReady()
    {
        if (LobbyFlow.Instance != null && LobbyFlow.Instance.UsesDoor) return;
        var local = PlayerCharacter.Local;
        if (local == null)
            return;

        // Flip from what is replicated so a double click can't desync the label; the replicated change refreshes it.
        var next = !local.IsReady;
        local.SetReady(next);
        if (readyLabel != null) readyLabel.text = Loc.T(next ? "sala.quitar_listo" : "sala.estoy_listo");
    }

    void StartMatchBTN()
    {
        if (openWithPause)
            foreach (var settings in FindObjectsByType<SettingsPanel>(FindObjectsSortMode.None))
                if (settings.gameObject.scene == gameObject.scene) settings.Close();
        if (MatchManager.Instance != null)
            MatchManager.Instance.StartMatch();
    }
}
