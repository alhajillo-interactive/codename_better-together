using BetterTogether.Localization;
// Requires Photon Fusion 2. The FUSION_WEAVER define is added automatically when the SDK is imported,
// so this file compiles to nothing until then.
#if FUSION_WEAVER
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BetterTogether.Diagnostics;
using BetterTogether.Match;
using Eflatun.SceneReference;
using Fusion;
using Fusion.Sockets;
using Photon.Voice.Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BetterTogether.Networking
{
    /// <summary>
    /// Creates a NetworkRunner and joins (or creates) a Photon session by room code, or a public one (create, pick from
    /// the list, quick join).
    /// Uses Shared mode: no host/dedicated server needed, each client owns its own player.
    /// </summary>
    public class ConnectionManager : MonoBehaviour
    {
        public static ConnectionManager Instance { get; private set; }

        [Tooltip("Players per room: one camper, the rest gnomes. Fusion caps it at the Player Count of NetworkProjectConfig.")]
        [SerializeField, Range(2, 10)] private int _maxPlayers = 8;
        [Tooltip("Gameplay scene loaded additively when the lobby starts the match. Must be in Build Settings.")]
        [SerializeField] private SceneReference _gameplayScene;
        [Tooltip("Playable waiting scene loaded when joining a room. Must be in Build Settings.")]
        [SerializeField] private SceneReference _lobbyScene;
        [Tooltip("Scene to go back to when leaving the room or losing the connection. Optional; must be in Build Settings.")]
        [SerializeField] private SceneReference _menuScene;
        [Tooltip("Seconds to wait for the session to start before giving up.")]
        [SerializeField, Min(1f)] private float _connectTimeout = 15f;
        [Tooltip("Loads the lobby in the background while the player is in the menu, hidden until a room starts. Joining then " +
                 "needs no long load while connected, which is when a long frame can drop the connection. Off: the lobby " +
                 "loads after connecting, as before.")]
        [SerializeField] private bool _preloadLobbyInMenu = true;
        [Tooltip("Shader variants the lobby draws, recorded in Project Settings > Graphics > Shader Loading > Save to asset. " +
                 "Warmed up a few per frame while the player is in the menu, so the lobby's first frames compile nothing. " +
                 "Empty: no warm-up.")]
        [SerializeField] private ShaderVariantCollection _lobbyShaders;
        [Tooltip("Variants warmed up per menu frame. Higher finishes sooner; lower keeps each frame shorter.")]
        [SerializeField, Range(1, 64)] private int _shaderWarmupPerFrame = 8;

        /// <summary>Session property that marks a room as public (also the filter used by quick join).</summary>
        public const string PublicKey = "pub";

        /// <summary>Session property with the room state: <see cref="PhaseLobby"/> or <see cref="PhaseGame"/>.</summary>
        public const string PhaseKey = "fase";
        public const string PhaseLobby = "lobby";
        public const string PhaseGame = "juego";

        private NetworkRunner _runner;
        private RunnerWatcher _watcher;
        private bool _wasConnected;
        private bool _leaving;
        private Task<bool> _preloadTask;
        private bool _holdsPreloadBudget;
        private Task<bool> _lobbyPreloadTask;
        private bool _holdsLobbyBudget;
        private Task _shaderWarmupTask;
        // When the menu became the active scene; the lobby preload starts a moment later. Negative: not waiting.
        private float _menuShownAt = -1f;
        private string _startScenePath;

        // Lets the menu draw its first frames before the lobby load takes the disk and its long final frame.
        private const float LobbyPreloadDelay = 1f;

        // Public rooms: only the Shared master client publishes the phase; late join stays allowed.
        private bool _isPublic;
        private readonly Dictionary<string, SessionProperty> _publicProps = new Dictionary<string, SessionProperty>(2);

        // Lobby browsing runner (separate from the game runner; shut down before entering a room).
        private NetworkRunner _browseRunner;
        private SessionListListener _browseListener;
        private Task<bool> _browseTask;
        private ShutdownReason _lastFailure;

        // Matchmaking telemetry waits for the match file to open (the menu has no file), then is sent once.
        private string _pendingMode;
        private float _pendingSeconds;

        public NetworkRunner Runner => _runner;

        /// <summary>Room size, never above what the Fusion project config allows.</summary>
        public int MaxPlayers => Mathf.Min(_maxPlayers, NetworkProjectConfig.Global.Simulation.PlayerCount);
        public bool IsConnecting { get; private set; }
        public bool IsConnected => _runner != null && _runner.IsRunning;

        /// <summary>Why the last <see cref="JoinOrCreate"/> failed (player-facing, Spanish); null while none failed.</summary>
        public string LastError { get; private set; }

        /// <summary>True while a lobby browsing runner is up.</summary>
        public bool IsBrowsing => _browseRunner != null;

        /// <summary>Public sessions of the last list received while browsing (reused list; empty when not browsing).</summary>
        public IReadOnlyList<SessionInfo> Sessions => _browseListener != null ? _browseListener.Sessions : Array.Empty<SessionInfo>();

        /// <summary>Raised each time the public session list changes while browsing.</summary>
        public event Action<IReadOnlyList<SessionInfo>> SessionsUpdated;

        /// <summary>Message the main menu shows once when it loads (e.g. after losing the connection), then clears.</summary>
        public static string PendingMenuMessage { get; set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            // The scene this manager lives in is the menu when no Menu Scene is assigned.
            _startScenePath = gameObject.scene.path;
            DontDestroyOnLoad(gameObject);
            MatchManager.OnGameStarted += OnMatchStarted;
            MatchManager.OnLobby += OnMatchLobby;
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            OnActiveSceneChanged(default, SceneManager.GetActiveScene());
        }

        private void OnActiveSceneChanged(Scene previous, Scene next)
        {
            var menuPath = _menuScene != null && _menuScene.UnsafeReason == SceneReferenceUnsafeReason.None ? _menuScene.Path : _startScenePath;
            _menuShownAt = next.IsValid() && next.path == menuPath ? Time.unscaledTime : -1f;
        }

        private void OnDestroy()
        {
            if (Instance != this)
                return;

            ReleasePreloadBudget();
            ReleaseLobbyBudget();

            MatchManager.OnGameStarted -= OnMatchStarted;
            MatchManager.OnLobby -= OnMatchLobby;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        }

        private void Update()
        {
            if (_menuShownAt >= 0f && Time.unscaledTime - _menuShownAt >= LobbyPreloadDelay)
            {
                _menuShownAt = -1f;
                // Starting a session preloads it too, so a player who joins at once only waits a little longer.
                if (_preloadLobbyInMenu && _runner == null && !IsConnecting && !_leaving) _ = PreloadLobbyLocal();
                // Warmed variants stay ready for the rest of the run, so this happens once per launch.
                if (_lobbyShaders != null && _shaderWarmupTask == null) _shaderWarmupTask = WarmUpLobbyShaders();
            }

            if (IsConnected)
            {
                _wasConnected = true;
            }
            else if (_wasConnected && !IsConnecting && !_leaving)
            {
                // The runner stopped without us asking (kicked, network drop, session closed).
                _wasConnected = false;
                var reason = _watcher != null ? _watcher.Reason : null;
                Debug.LogWarning($"[ConnectionManager] Lost the session ({reason ?? "no reason reported"}) in scene " +
                                 $"'{SceneManager.GetActiveScene().name}'.", this);
                _ = ReturnToMenu(reason != null ? Loc.T("red.perdida_motivo", reason) : Loc.T("red.perdida"));
            }
        }

        /// <summary>Private room by code: invisible in the public list.</summary>
        public Task<bool> JoinOrCreate(string roomCode)
        {
            var name = string.IsNullOrWhiteSpace(roomCode) ? null : roomCode.Trim().ToUpperInvariant();
            return StartSession("code", name, false, null);
        }

        /// <summary>Creates a visible room with a readable random name.</summary>
        public Task<bool> CreatePublic()
        {
            return CreatePublicAs("public");
        }

        private Task<bool> CreatePublicAs(string mode)
        {
            return StartSession(mode, Loc.T("red.campamento_n", UnityEngine.Random.Range(1000, 10000)), true, PublicProps(PhaseLobby));
        }

        /// <summary>Joins a room picked from <see cref="Sessions"/>.</summary>
        public Task<bool> JoinPublic(SessionInfo session)
        {
            if (session == null || !session.IsValid)
            {
                LastError = Loc.T("red.no_existe");
                return Task.FromResult(false);
            }

            if (session.PlayerCount >= session.MaxPlayers)
            {
                LastError = Loc.T("red.llena");
                return Task.FromResult(false);
            }

            return StartSession("public", session.Name, true, null);
        }

        /// <summary>
        /// Joins any open public room with space (Fusion random matching, filtered by the public property); creates a
        /// new public room if there is none.
        /// </summary>
        public async Task<bool> QuickJoin()
        {
            // Join only (no automatic creation, which would give the room a random non-readable name).
            var joined = await StartSession("quick", null, true, new Dictionary<string, SessionProperty> { [PublicKey] = 1 }, false);
            if (joined || _lastFailure != ShutdownReason.GameNotFound)
                return joined;

            // No public room with space: create one with a readable name.
            LastError = null;
            return await CreatePublicAs("quick");
        }

        private static Dictionary<string, SessionProperty> PublicProps(string phase)
        {
            return new Dictionary<string, SessionProperty> { [PublicKey] = 1, [PhaseKey] = phase };
        }

        private async Task<bool> StartSession(string mode, string sessionName, bool visible, Dictionary<string, SessionProperty> properties,
            bool allowCreate = true)
        {
            _lastFailure = ShutdownReason.Ok;
            if (IsConnecting || IsConnected || _leaving)
                return false;

            LastError = null;

            if (!TryGetSceneRef(_gameplayScene, out _, out var sceneError))
            {
                Debug.LogError($"[ConnectionManager] Gameplay Scene: {sceneError}", this);
                LastError = Loc.T("red.escena_invalida", sceneError);
                return false;
            }

            if (!TryGetSceneRef(_lobbyScene, out var lobbySceneRef, out sceneError))
            {
                Debug.LogError($"[ConnectionManager] Lobby Scene: {sceneError}", this);
                LastError = Loc.T("red.escena_invalida", sceneError);
                return false;
            }

            IsConnecting = true;
            var startedAt = Time.realtimeSinceStartup;

            // The browsing runner must be gone before the game runner starts.
            await StopBrowsing();

            // A runner can't be reused after shutdown, so each session gets its own GameObject.
            if (_preloadTask != null && !_preloadTask.IsCompleted) await _preloadTask;
            _preloadTask = null;
            if (_preloadLobbyInMenu)
            {
                // The lobby's long first frame happens here, before any connection exists, and Fusion takes the loaded
                // scene over instead of loading it while connected. The player is waiting now: full loading speed.
                var lobbyPreload = PreloadLobbyLocal();
                ReleaseLobbyBudget();
                await lobbyPreload;
                if (this == null) return false;
            }
            var runnerObject = new GameObject("NetworkRunner");
            DontDestroyOnLoad(runnerObject);
            _runner = runnerObject.AddComponent<NetworkRunner>();
            _runner.ProvideInput = true;
            // Keeps why the runner stopped, so a dropped connection says why in the log and in the menu.
            _watcher = new RunnerWatcher();
            _runner.AddCallbacks(_watcher);
            // Joins the matching voice room automatically; players' VoiceNetworkObject uses it. It follows the session through
            // the runner's callbacks (the local player joining is what sends it into the voice room), so it is registered
            // explicitly: with another callback added above, the runner no longer picked it up by itself and voice never connected.
            var voiceClient = runnerObject.AddComponent<FusionVoiceClient>();
            _runner.AddCallbacks(voiceClient);

            // Path-based scene refs; see PathSceneManager for why the default (index-based) one must not be used.
            var sceneManager = runnerObject.AddComponent<PathSceneManager>();

            var sceneInfo = new NetworkSceneInfo();
            sceneInfo.AddSceneRef(lobbySceneRef, LoadSceneMode.Single);

            var startTask = _runner.StartGame(new StartGameArgs
            {
                GameMode = GameMode.Shared,
                SessionName = sessionName,
                IsVisible = visible,
                IsOpen = true,
                SessionProperties = properties,
                EnableClientSessionCreation = allowCreate,
                PlayerCount = MaxPlayers,
                Scene = sceneInfo,
                SceneManager = sceneManager,
            });

            var finished = await Task.WhenAny(startTask, Task.Delay(Mathf.RoundToInt(_connectTimeout * 1000f)));
            if (finished != startTask && _runner != null && _runner.IsRunning)
            {
                // Already in the room and still loading the lobby (a slow disk or PC): giving up here would drop a
                // connection that works, so it gets twice as long again before it counts as failed.
                Debug.LogWarning($"[ConnectionManager] Session start still running after {_connectTimeout:0}s; waiting longer.");
                finished = await Task.WhenAny(startTask, Task.Delay(Mathf.RoundToInt(_connectTimeout * 2000f)));
            }
            if (finished != startTask)
            {
                Debug.LogError($"[ConnectionManager] Timed out after {_connectTimeout:0}s starting the session.");
                LastError = Loc.T("red.tardo");
                // The abandoned start call fails once the runner shuts down; observe it so it isn't reported as unobserved.
                _ = startTask.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                IsConnecting = false;
                await Disconnect();
                return false;
            }

            var result = await startTask;
            IsConnecting = false;

            if (!result.Ok)
            {
                Debug.LogError($"[ConnectionManager] Failed to start: {result.ShutdownReason}");
                _lastFailure = result.ShutdownReason;
                LastError = result.ShutdownReason switch
                {
                    ShutdownReason.GameIsFull => Loc.T("red.llena"),
                    ShutdownReason.GameNotFound => Loc.T("red.no_existe"),
                    _ => Loc.T("red.fallo_motivo", result.ShutdownReason),
                };
                await Disconnect();
                return false;
            }

            _wasConnected = true;
            _isPublic = visible;
            _pendingMode = mode;
            _pendingSeconds = Time.realtimeSinceStartup - startedAt;
            if (_isPublic)
                PublishPhase(MatchManager.Instance != null && MatchManager.Instance.Phase == MatchPhase.Playing);

            Debug.Log($"[ConnectionManager] Connected to session '{_runner.SessionInfo.Name}' in region {_runner.SessionInfo.Region}");
            return true;
        }

        /// <summary>
        /// Moves every player in the session to another scene. Only the scene authority (Shared mode master client)
        /// may do this; other clients follow automatically.
        /// </summary>
        public bool LoadNetworkScene(SceneReference scene)
        {
            if (!IsConnected || !_runner.IsSceneAuthority)
            {
                Debug.LogWarning("[ConnectionManager] Only the scene authority can change the networked scene.", this);
                return false;
            }

            if (!TryGetSceneRef(scene, out var sceneRef, out var error))
            {
                Debug.LogError($"[ConnectionManager] {error}", this);
                return false;
            }

            _runner.LoadScene(sceneRef, LoadSceneMode.Single);
            return true;
        }

        public bool LoadGameplayAdditive()
        {
            if (!IsConnected || !_runner.IsSceneAuthority || _runner.SceneManager.IsBusy)
                return false;
            if (!TryGetSceneRef(_gameplayScene, out var sceneRef, out var error))
            {
                Debug.LogError($"[ConnectionManager] {error}", this);
                return false;
            }
            // Fusion spawns prefabs in the active scene, including on remote peers and in multi-peer mode.
            _runner.LoadScene(sceneRef, LoadSceneMode.Additive, setActiveOnLoad: true);
            return true;
        }

        public Task<bool> PreloadGameplayLocal()
        {
            // A failed preload can be tried again; a running or successful one is shared.
            if (_preloadTask != null && _preloadTask.IsCompleted && (_preloadTask.Status != TaskStatus.RanToCompletion || !_preloadTask.Result))
                _preloadTask = null;
            return _preloadTask ??= PreloadGameplayCore();
        }

        private async Task<bool> PreloadGameplayCore()
        {
            if (!IsConnected || !TryGetSceneRef(_gameplayScene, out _, out _)) return false;
            // Multi-peer runners share one process; let Fusion manage their isolated scenes.
            if (_runner.Config.PeerMode == NetworkProjectConfig.PeerModes.Multiple) return true;
            var existing = SceneManager.GetSceneByPath(_gameplayScene.Path);
            // A late joiner may already be loading the world through Fusion: wait for that load instead of starting a second copy.
            while (existing.IsValid() && !existing.isLoaded)
            {
                await Task.Yield();
                if (this == null) return false;
                existing = SceneManager.GetSceneByPath(_gameplayScene.Path);
            }
            if (existing.IsValid() && existing.isLoaded)
            {
                LobbyFlow.Instance?.PrepareWorldPresentation(existing);
                return true;
            }
            var runner = _runner;
            var path = _gameplayScene.Path;
            Scene loaded = default;
            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                if (scene.path != path) return;
                loaded = scene;
                if (runner != null && _runner == runner && runner.IsRunning)
                    LobbyFlow.Instance?.PrepareWorldPresentation(scene);
                else
                    foreach (var root in scene.GetRootGameObjects()) root.SetActive(false);
            }
            SceneManager.sceneLoaded += OnLoaded;
            PathSceneManager.BeginLocalLoad();
            _holdsPreloadBudget = true;
            try
            {
                var operation = SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
                if (operation == null) return false;
                operation.priority = -10;
                while (!operation.isDone)
                {
                    if (this == null) return false;
                    await Task.Yield();
                }
                if (runner == null || _runner != runner || !runner.IsRunning)
                {
                    if (loaded.IsValid() && loaded.isLoaded) SceneManager.UnloadSceneAsync(loaded);
                    return false;
                }
                return loaded.IsValid() && loaded.isLoaded;
            }
            catch (Exception error)
            {
                Debug.LogError($"[ConnectionManager] Local world preload failed: {error.Message}", this);
                return false;
            }
            finally
            {
                SceneManager.sceneLoaded -= OnLoaded;
                ReleasePreloadBudget();
            }
        }

        /// <summary>
        /// Loads the lobby additively before any session exists and hides it until Fusion takes it over as the room's
        /// scene (<see cref="PathSceneManager.HideUntilTakenOver"/>). Shared while running; a failed or removed copy is
        /// loaded again. Local only: nothing is sent, so late joiners, master changes and players leaving are unaffected.
        /// A session whose scene is not the lobby (a match already past it) loads its own scene in single mode, which
        /// unloads the hidden copy.
        /// </summary>
        private Task<bool> PreloadLobbyLocal()
        {
            if (_lobbyPreloadTask != null && _lobbyPreloadTask.IsCompleted &&
                (_lobbyPreloadTask.Status != TaskStatus.RanToCompletion || !_lobbyPreloadTask.Result || !PathSceneManager.HasHiddenScene))
                _lobbyPreloadTask = null;
            return _lobbyPreloadTask ??= PreloadLobbyCore();
        }

        private async Task<bool> PreloadLobbyCore()
        {
            if (!TryGetSceneRef(_lobbyScene, out _, out _)) return false;
            // Multi-peer runners share one process and isolate their scenes; Fusion loads the lobby for each of them.
            if (NetworkProjectConfig.Global.PeerMode == NetworkProjectConfig.PeerModes.Multiple) return false;
            var path = _lobbyScene.Path;
            if (SceneManager.GetSceneByPath(path).IsValid()) return PathSceneManager.HasHiddenScene;
            Scene loaded = default;
            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                if (scene.path != path) return;
                loaded = scene;
                PathSceneManager.HideUntilTakenOver(scene);
            }
            SceneManager.sceneLoaded += OnLoaded;
            // Low priority while the player is in the menu; StartSession lifts it when they are waiting for the room.
            PathSceneManager.BeginLocalLoad();
            _holdsLobbyBudget = true;
            try
            {
                var operation = SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
                if (operation == null) return false;
                while (!operation.isDone)
                {
                    if (this == null) return false;
                    await Task.Yield();
                }
                return loaded.IsValid() && loaded.isLoaded;
            }
            catch (Exception error)
            {
                Debug.LogError($"[ConnectionManager] Lobby preload failed: {error.Message}", this);
                return false;
            }
            finally
            {
                SceneManager.sceneLoaded -= OnLoaded;
                ReleaseLobbyBudget();
            }
        }

        /// <summary>
        /// Compiles the lobby's shader variants a few per frame (<see cref="ShaderVariantCollection.WarmUpProgressively"/>),
        /// so the GPU programs exist before the lobby is shown. Local only. If the player joins first it carries on during
        /// the connection, still a few per frame. Variants the build stripped are skipped by Unity.
        /// </summary>
        private async Task WarmUpLobbyShaders()
        {
            var collection = _lobbyShaders;
            var startedAt = Time.realtimeSinceStartup;
            try
            {
                while (!collection.WarmUpProgressively(_shaderWarmupPerFrame))
                {
                    await Task.Yield();
                    if (this == null || collection == null) return;
                }
                Debug.Log($"[ConnectionManager] Warmed up {collection.warmedUpVariantCount} lobby shader variants in " +
                          $"{Time.realtimeSinceStartup - startedAt:0.0}s.", this);
            }
            catch (Exception error)
            {
                Debug.LogWarning($"[ConnectionManager] Lobby shader warm-up stopped: {error.Message}", this);
            }
        }

        private void ReleaseLobbyBudget()
        {
            if (!_holdsLobbyBudget) return;
            _holdsLobbyBudget = false;
            PathSceneManager.EndLocalLoad();
        }

        private void ReleasePreloadBudget()
        {
            if (!_holdsPreloadBudget) return;
            _holdsPreloadBudget = false;
            PathSceneManager.EndLocalLoad();
        }

        public bool MoveToGameplayScene(GameObject target)
        {
            return IsConnected && TryGetSceneRef(_gameplayScene, out var sceneRef, out _) &&
                   _runner.MoveGameObjectToScene(target, sceneRef);
        }

        public bool UnloadLobby()
        {
            if (!IsConnected || !_runner.IsSceneAuthority || _runner.SceneManager.IsBusy ||
                !TryGetSceneRef(_lobbyScene, out var sceneRef, out _))
                return false;
            _runner.UnloadScene(sceneRef);
            return true;
        }

        /// <summary>
        /// Resolves a scene picked in the inspector to the networked scene to load. It is sent by asset path, never by
        /// Build Settings index: the index depends on each machine's scene list (see <see cref="PathSceneManager"/>).
        /// </summary>
        private static bool TryGetSceneRef(SceneReference scene, out SceneRef sceneRef, out string error)
        {
            sceneRef = SceneRef.None;

            if (scene == null || scene.UnsafeReason != SceneReferenceUnsafeReason.None)
            {
                error = scene == null
                    ? "No scene assigned."
                    : $"The scene can't be loaded ({scene.UnsafeReason}); add it to the Build Settings scene list.";
                return false;
            }

            sceneRef = SceneRef.FromPath(scene.Path);
            error = null;
            return true;
        }

        #region Public rooms

        /// <summary>
        /// Starts a runner in the shared session lobby so <see cref="SessionsUpdated"/> reports the public rooms.
        /// Does nothing while connecting or inside a room. Call <see cref="StopBrowsing"/> when the list is no longer shown.
        /// </summary>
        public async Task<bool> StartBrowsing()
        {
            // A start already in flight (e.g. Close then Open quickly): wait for it, then decide again.
            while (_browseTask != null)
                await _browseTask;

            if (_browseRunner != null)
                return true;
            if (IsConnecting || IsConnected || _leaving)
                return false;

            _browseTask = BrowseCore();
            try
            {
                return await _browseTask;
            }
            finally
            {
                _browseTask = null;
            }
        }

        private async Task<bool> BrowseCore()
        {
            LastError = null;

            var runnerObject = new GameObject("SessionBrowser");
            DontDestroyOnLoad(runnerObject);
            var runner = runnerObject.AddComponent<NetworkRunner>();
            var listener = new SessionListListener();
            listener.Updated += OnBrowseListUpdated;
            runner.AddCallbacks(listener);
            _browseRunner = runner;
            _browseListener = listener;

            var joinTask = runner.JoinSessionLobby(SessionLobby.Shared);
            var finished = await Task.WhenAny(joinTask, Task.Delay(Mathf.RoundToInt(_connectTimeout * 1000f)));

            var ok = false;
            if (finished == joinTask)
            {
                var result = await joinTask;
                ok = result.Ok;
                if (!ok)
                    Debug.LogWarning($"[ConnectionManager] Could not join the session lobby: {result.ShutdownReason}");
            }
            else
            {
                _ = joinTask.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            }

            // StopBrowsing ran while connecting: it already took this runner and shuts it down; never shut it down twice.
            if (_browseRunner != runner)
                return false;

            if (!ok)
            {
                LastError = Loc.T("publicas.lista_fallo");
                await StopBrowsing();
            }

            return ok;
        }

        /// <summary>Shuts the browsing runner down. Safe to call at any time.</summary>
        public async Task StopBrowsing()
        {
            var runner = _browseRunner;
            if (runner == null)
                return;

            var listener = _browseListener;
            _browseRunner = null;
            _browseListener = null;
            await ShutdownBrowseRunner(runner, listener);
        }

        private async Task ShutdownBrowseRunner(NetworkRunner runner, SessionListListener listener)
        {
            if (listener != null)
                listener.Updated -= OnBrowseListUpdated;

            // `runner` is a UnityEngine.Object: the comparison is false once its GameObject was destroyed.
            if (runner != null)
                await runner.Shutdown(); // Also destroys the runner's GameObject.
        }

        private void OnBrowseListUpdated(IReadOnlyList<SessionInfo> sessions) => SessionsUpdated?.Invoke(sessions);

        /// <summary>Reads the room state of a listed session; a room that never published it counts as lobby.</summary>
        public static bool IsInGame(SessionInfo session)
        {
            if (session == null || session.Properties == null || !session.Properties.TryGetValue(PhaseKey, out var phase))
                return false;

            return phase.PropertyValue?.ToString() == PhaseGame;
        }

        private void OnMatchStarted()
        {
            PublishPhase(true);

            if (_pendingMode != null && Telemetry.Enabled)
            {
                Telemetry.Begin("matchmaking").Str("mode", _pendingMode).Float("seconds", _pendingSeconds).Send();
                _pendingMode = null;
            }
        }

        private void OnMatchLobby() => PublishPhase(false);

        /// <summary>
        /// Updates the room property that tells the list whether a match is running. Only the Shared master client does
        /// it (it migrates with the master); the room stays open, so late join keeps working.
        /// </summary>
        private void PublishPhase(bool inGame)
        {
            if (!_isPublic || _runner == null || !_runner.IsRunning || !_runner.IsSharedModeMasterClient)
                return;

            var value = inGame ? PhaseGame : PhaseLobby;
            var info = _runner.SessionInfo;
            if (info != null && info.Properties != null && info.Properties.TryGetValue(PhaseKey, out var current)
                && current.PropertyValue?.ToString() == value)
                return;

            _publicProps[PublicKey] = 1;
            _publicProps[PhaseKey] = value;
            info?.UpdateCustomProperties(_publicProps);
        }

        #endregion

        /// <summary>Remembers why the game runner stopped (main thread, Fusion callbacks); every other callback is empty.</summary>
        private sealed class RunnerWatcher : INetworkRunnerCallbacks
        {
            /// <summary>Last reason reported, as a name for the log and the menu; null while none was reported.</summary>
            public string Reason { get; private set; }

            public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
            {
                if (shutdownReason != ShutdownReason.Ok || Reason == null) Reason = shutdownReason.ToString();
            }

            public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) => Reason = reason.ToString();
            public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
            public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
            public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) { }
            public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) { }
            public void OnInput(NetworkRunner runner, NetworkInput input) { }
            public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
            public void OnConnectedToServer(NetworkRunner runner) { }
            public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
            public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) => Reason = reason.ToString();
            public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
            public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
            public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
            public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
            public void OnSceneLoadDone(NetworkRunner runner) { }
            public void OnSceneLoadStart(NetworkRunner runner) { }
            public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
        }

        public async Task Disconnect()
        {
            if (_runner == null)
                return;

            _wasConnected = false; // An intentional disconnect must not look like a lost connection.
            _isPublic = false;
            _pendingMode = null;
            var runner = _runner;
            _runner = null;
            await runner.Shutdown(); // Also destroys the runner's GameObject.
        }

        /// <summary>
        /// Leaves the room and goes back to the menu scene (if one is assigned), leaving <paramref name="message"/>
        /// for the menu to show once.
        /// </summary>
        public async Task ReturnToMenu(string message = null)
        {
            if (_leaving)
                return;

            _leaving = true;
            try
            {
                PendingMenuMessage = message;
                await Disconnect();

                if (_menuScene != null && _menuScene.UnsafeReason == SceneReferenceUnsafeReason.None)
                    SceneManager.LoadScene(_menuScene.Path);
                else
                    Debug.LogWarning("[ConnectionManager] No valid Menu Scene assigned; staying in the current scene.", this);

                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            finally
            {
                _leaving = false;
            }
        }
    }
}
#endif
