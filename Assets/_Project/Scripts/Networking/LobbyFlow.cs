using BetterTogether.Match;
using BetterTogether.Player;
using BetterTogether.Environment;
using BetterTogether.Interaction;
using BetterTogether.Localization;
using Fusion;
using PrimeTween;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;

namespace BetterTogether.Networking
{
    /// <summary>Preloads the outside world, opens the house and unloads it after every human has left.</summary>
    [DefaultExecutionOrder(10000)]
    public class LobbyFlow : NetworkBehaviour, IPlayerJoined, IPlayerLeft
    {
        [SerializeField] private GameObject _presentation;
        [SerializeField] private TutorialBurrow _house;
        [SerializeField] private BurrowDoor _door;
        [SerializeField] private Transform _houseVisual;
        [SerializeField, Min(0f)] private float _sinkDepth = 2f;
        [SerializeField, Tooltip("Loads the outside world in the background as soon as the house opens, so it is ready when the players reach the door. The world only joins the network session once someone reaches the door area.")]
        private bool _preloadOnEnter = true;
        [SerializeField, Min(5f), Tooltip("Seconds the players get to walk out once the door has opened. Anyone still inside after that is moved just outside the door, so the house can unload for everybody.")]
        private float _maxExitSeconds = 20f;
        private const float ExitDelaySeconds = 3f;
        private const float HouseDisappearSeconds = 3f;
        [Networked] public NetworkBool Loading { get; private set; }
        [Networked] public NetworkBool WorldReady { get; private set; }
        [Networked] public NetworkBool DoorOpened { get; private set; }
        [Networked] private NetworkBool DoorRequested { get; set; }
        [Networked] private NetworkBool RegistrationRequested { get; set; }
        [Networked] private NetworkBool DoorReached { get; set; }
        [Networked] private TickTimer ExitDeadline { get; set; }
        [Networked] private TickTimer DoorTimer { get; set; }
        [Networked] private TickTimer ExitWaitTimer { get; set; }
        [Networked] private TickTimer HouseDisappearTimer { get; set; }
        [Networked] private NetworkBool HouseDisappearing { get; set; }
        [Networked, Capacity(10)] private NetworkDictionary<PlayerRef, int> HouseHidden => default;
        [Networked] private NetworkBool Started { get; set; }
        [Networked] private int RosterVersion { get; set; }
        [Networked, Capacity(10)] private NetworkDictionary<PlayerRef, int> Loaded => default;

        public static LobbyFlow Instance { get; private set; }
        private bool _spawned;
        private bool _prepared;
        private float _nextReady;
        private MatchManager _waitingRoom;
        private Task<bool> _localPreload;
        private Tween _houseExitTween;
        private bool _houseExitStarted, _houseExitFinished;
        private float _nextHouseAck;
        private Vector3 _houseStartPosition, _houseStartScale, _housePivot;
        private readonly HashSet<GameObject> _cameraRoots = new();
        private readonly HashSet<GameObject> _worldUi = new();
        private readonly List<EventSystem> _lobbyEvents = new();
        private readonly List<(Light light, float intensity)> _worldLights = new();
        private readonly List<(Volume volume, float weight, bool night)> _worldVolumes = new();
        // Reused every frame and every RPC instead of allocating (CLAUDE.md rule 7).
        private readonly List<NetworkObject> _networkObjects = new();
        private readonly List<PlayerRef> _departed = new();
        private int _sentAck = -1;
        private float _nextPreload;
        private int _statusKey = -1;
        private string _status;
        private int _guideKey = -1;
        private string _guide;
        private float _nextExitPush;
        private float _localSeenAt = -1f;
        private const float PreloadSettleSeconds = 6f;
        private readonly List<(Volume volume, float weight)> _lobbyVolumes = new();
        private FirstPersonCamera _lobbyView;
        private Light _lobbySun, _worldSun;
        private Quaternion _sunRotation;
        private Color _sunColor;
        private float _sunIntensity;
        private bool _sunEnabled, _worldSunEnabled;
        private bool _lookCaptured, _worldPresentationPrepared, _presentationHandedOff;
        private bool _worldDrivesAmbient, _worldDrivesFog;
        private float _blendStart = -1f;
        private LightingState _lobbyLook, _worldLook;
        private Vector4 _lobbySunDirection, _lobbyMoonDirection;
        private Vector3 _lobbyInkLook, _worldInkLook;
        private Vector4 _lobbyClearing, _worldClearing;
        private static readonly int SunDirectionId = Shader.PropertyToID("_SunDir");
        private static readonly int MoonDirectionId = Shader.PropertyToID("_MoonDir");
        private static readonly int InkStrengthId = Shader.PropertyToID("_GnoInkStrength");
        private static readonly int InkThicknessId = Shader.PropertyToID("_GnoInkThickness");
        private static readonly int DappleStrengthId = Shader.PropertyToID("_GnoDappleStrength");
        private static readonly int DappleClearId = Shader.PropertyToID("_GnoDappleClear");

        private struct LightingState
        {
            public Color ambient, sky, equator, ground, fogColor;
            public float ambientIntensity, density, start, end;
            public bool fog;
            public FogMode fogMode;
            public AmbientMode ambientMode;
            public Material skybox;
            public Light sun;
            public static LightingState Capture() => new()
            {
                ambient = RenderSettings.ambientLight, sky = RenderSettings.ambientSkyColor,
                equator = RenderSettings.ambientEquatorColor, ground = RenderSettings.ambientGroundColor,
                ambientIntensity = RenderSettings.ambientIntensity, fog = RenderSettings.fog,
                fogMode = RenderSettings.fogMode, fogColor = RenderSettings.fogColor,
                density = RenderSettings.fogDensity, start = RenderSettings.fogStartDistance,
                end = RenderSettings.fogEndDistance, ambientMode = RenderSettings.ambientMode,
                skybox = RenderSettings.skybox, sun = RenderSettings.sun
            };
        }

        private void CaptureLobbyPresentation()
        {
            if (_lookCaptured || _presentation == null) return;
            _lookCaptured = true;
            _lobbyLook = LightingState.Capture();
            _lobbySunDirection = Shader.GetGlobalVector(SunDirectionId);
            _lobbyMoonDirection = Shader.GetGlobalVector(MoonDirectionId);
            _lobbyInkLook = new Vector3(Shader.GetGlobalFloat(InkStrengthId), Shader.GetGlobalFloat(InkThicknessId), Shader.GetGlobalFloat(DappleStrengthId));
            _lobbyClearing = Shader.GetGlobalVector(DappleClearId);
            _lobbyView = _presentation.GetComponentInChildren<FirstPersonCamera>(true);
            foreach (var camera in _presentation.GetComponentsInChildren<Camera>(true)) _cameraRoots.Add(camera.gameObject);
            if (_lobbyView != null) _cameraRoots.Add(_lobbyView.gameObject);
            foreach (var light in _presentation.GetComponentsInChildren<Light>(true))
                if (light.type == LightType.Directional) { _lobbySun = light; break; }
            if (_lobbySun != null)
            {
                _sunRotation = _lobbySun.transform.rotation;
                _sunColor = _lobbySun.color;
                _sunIntensity = _lobbySun.intensity;
                _sunEnabled = _lobbySun.enabled;
            }
            foreach (var volume in _presentation.GetComponentsInChildren<Volume>(true)) _lobbyVolumes.Add((volume, volume.weight));
            foreach (var events in FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
                if (events.gameObject.scene == gameObject.scene) _lobbyEvents.Add(events);
        }

        public void PrepareWorldPresentation(Scene scene)
        {
            if (_worldPresentationPrepared) return;
            CaptureLobbyPresentation();
            _worldPresentationPrepared = true;
            var active = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene);
            _worldLook = LightingState.Capture();
            _worldInkLook = new Vector3(Shader.GetGlobalFloat(InkStrengthId), Shader.GetGlobalFloat(InkThicknessId), Shader.GetGlobalFloat(DappleStrengthId));
            _worldClearing = Shader.GetGlobalVector(DappleClearId);
            if (active.IsValid()) SceneManager.SetActiveScene(active);
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var camera in root.GetComponentsInChildren<Camera>(true)) camera.gameObject.SetActive(false);
                foreach (var view in root.GetComponentsInChildren<FirstPersonCamera>(true)) view.gameObject.SetActive(false);
                foreach (var canvas in root.GetComponentsInChildren<Canvas>(true))
                    if (canvas.isRootCanvas) { _worldUi.Add(canvas.gameObject); canvas.gameObject.SetActive(false); }
                foreach (var events in root.GetComponentsInChildren<EventSystem>(true))
                { _worldUi.Add(events.gameObject); events.gameObject.SetActive(false); }
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                {
                    _worldLights.Add((light, light.intensity));
                    if (light.type == LightType.Directional && _worldSun == null)
                    { _worldSun = light; _worldSunEnabled = light.enabled; light.enabled = false; }
                }
                // The name is read once here: Object.name allocates a new string on every call.
                foreach (var volume in root.GetComponentsInChildren<Volume>(true)) _worldVolumes.Add((volume, volume.weight, volume.name == "NightVolume"));
                _worldDrivesAmbient |= root.GetComponentInChildren<SkyLighting>(true) != null;
                _worldDrivesFog |= root.GetComponentInChildren<DayNightFeel>(true) != null;
            }
            _lobbyView?.MakeActive();
            ApplyLighting(0f);
        }

        private void LateUpdate()
        {
            if (!_worldPresentationPrepared || _presentationHandedOff) return;
            _lobbyView?.MakeActive();
            if (_worldDrivesAmbient) _worldLook.ambient = RenderSettings.ambientLight;
            if (_worldDrivesFog)
            {
                _worldLook.fog = RenderSettings.fog;
                _worldLook.fogMode = RenderSettings.fogMode;
                _worldLook.fogColor = RenderSettings.fogColor;
                _worldLook.density = RenderSettings.fogDensity;
            }
            if (WorldReady && DoorRequested && _blendStart < 0f) _blendStart = Time.unscaledTime;
            var t = _blendStart < 0f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - _blendStart) / 1.5f));
            ApplyLighting(t);
            if (t < 1f || !_prepared) return;
            if (_presentation != null)
                foreach (var canvas in _presentation.GetComponentsInChildren<Canvas>(true))
                    if (canvas.isRootCanvas && canvas.GetComponent<StartMatchUI>() == null) canvas.gameObject.SetActive(false);
            foreach (var events in _lobbyEvents) if (events != null) events.gameObject.SetActive(false);
            foreach (var ui in _worldUi) if (ui != null && ui.GetComponent<StartMatchUI>() == null) ui.SetActive(true);
            if (_lobbySun != null) _lobbySun.enabled = false;
            if (_worldSun != null) _worldSun.enabled = _worldSunEnabled;
            RenderSettings.sun = _worldSun;
            _presentationHandedOff = true;
        }

        private static bool IsColourAmbient(AmbientMode mode) => mode == AmbientMode.Flat || mode == AmbientMode.Trilight;

        // One of Trilight's three colours for a look: a Flat look shows its single colour everywhere.
        private static Color AmbientSky(AmbientMode mode, Color flat, Color trilight, bool blending) =>
            blending && mode == AmbientMode.Flat ? flat : trilight;

        private void ApplyLighting(float t)
        {
            // When the two looks use different ambient modes, the blend runs in Trilight with each look's colours as that mode
            // shows them (Flat = one colour on all three), so the ambient does not jump on the blend's first frame.
            var sameMode = _lobbyLook.ambientMode == _worldLook.ambientMode;
            var blending = t > 0f && t < 1f && !sameMode && IsColourAmbient(_lobbyLook.ambientMode) && IsColourAmbient(_worldLook.ambientMode);
            RenderSettings.ambientMode = blending ? AmbientMode.Trilight : t == 0f ? _lobbyLook.ambientMode : _worldLook.ambientMode;
            RenderSettings.ambientLight = Color.Lerp(_lobbyLook.ambient, _worldLook.ambient, t);
            RenderSettings.ambientSkyColor = Color.Lerp(AmbientSky(_lobbyLook.ambientMode, _lobbyLook.ambient, _lobbyLook.sky, blending),
                AmbientSky(_worldLook.ambientMode, _worldLook.ambient, _worldLook.sky, blending), t);
            RenderSettings.ambientEquatorColor = Color.Lerp(AmbientSky(_lobbyLook.ambientMode, _lobbyLook.ambient, _lobbyLook.equator, blending),
                AmbientSky(_worldLook.ambientMode, _worldLook.ambient, _worldLook.equator, blending), t);
            RenderSettings.ambientGroundColor = Color.Lerp(AmbientSky(_lobbyLook.ambientMode, _lobbyLook.ambient, _lobbyLook.ground, blending),
                AmbientSky(_worldLook.ambientMode, _worldLook.ambient, _worldLook.ground, blending), t);
            RenderSettings.ambientIntensity = Mathf.Lerp(_lobbyLook.ambientIntensity, _worldLook.ambientIntensity, t);
            RenderSettings.skybox = t < 1f ? _lobbyLook.skybox : _worldLook.skybox;
            RenderSettings.fog = t < 1f ? _lobbyLook.fog || _worldLook.fog : _worldLook.fog;
            RenderSettings.fogColor = Color.Lerp(_lobbyLook.fogColor, _worldLook.fogColor, t);
            RenderSettings.fogMode = t < 1f && !_worldLook.fog ? _lobbyLook.fogMode : (t == 0f ? _lobbyLook.fogMode : _worldLook.fogMode);
            RenderSettings.fogDensity = Mathf.Lerp(_lobbyLook.fog ? _lobbyLook.density : 0f, _worldLook.fog ? _worldLook.density : 0f, t);
            RenderSettings.fogStartDistance = Mathf.Lerp(_lobbyLook.fog ? _lobbyLook.start : 10000f, _worldLook.fog ? _worldLook.start : 10000f, t);
            RenderSettings.fogEndDistance = Mathf.Lerp(_lobbyLook.fog ? _lobbyLook.end : 10000f, _worldLook.fog ? _worldLook.end : 10000f, t);
            foreach (var entry in _worldLights)
                if (entry.light != null && entry.light != _worldSun) entry.light.intensity = entry.intensity * t;
            foreach (var entry in _worldVolumes)
                if (entry.volume != null) entry.volume.weight = (entry.night ? entry.volume.weight : entry.weight) * t;
            foreach (var entry in _lobbyVolumes) if (entry.volume != null) entry.volume.weight = entry.weight * (1f - t);
            if (_lobbySun != null && _worldSun != null)
            {
                _worldSun.enabled = false;
                _lobbySun.enabled = _sunEnabled;
                _lobbySun.transform.rotation = Quaternion.Slerp(_sunRotation, _worldSun.transform.rotation, t);
                _lobbySun.color = Color.Lerp(_sunColor, _worldSun.color, t);
                _lobbySun.intensity = Mathf.Lerp(_sunIntensity, _worldSun.intensity, t);
            }
            RenderSettings.sun = t < 1f ? _lobbySun : _worldSun;
            Shader.SetGlobalVector(SunDirectionId, Vector4.Lerp(_lobbySunDirection, Shader.GetGlobalVector(SunDirectionId), t));
            Shader.SetGlobalVector(MoonDirectionId, Vector4.Lerp(_lobbyMoonDirection, Shader.GetGlobalVector(MoonDirectionId), t));
            var ink = Vector3.Lerp(_lobbyInkLook, _worldInkLook, t);
            Shader.SetGlobalFloat(InkStrengthId, ink.x);
            Shader.SetGlobalFloat(InkThicknessId, ink.y);
            Shader.SetGlobalFloat(DappleStrengthId, ink.z);
            Shader.SetGlobalVector(DappleClearId, Vector4.Lerp(_lobbyClearing, _worldClearing, t));
        }
        public bool HasStarted => _spawned && Started;
        public bool UsesDoor
        {
            get
            {
                ResolveDoor();
                return _door != null && _door.StartArea != null;
            }
        }

        private void ResolveDoor()
        {
            if (_door != null) return;
            var house = _houseVisual != null ? _houseVisual : _presentation != null ? _presentation.transform : null;
            if (house != null) _door = house.GetComponentInChildren<BurrowDoor>(true);
        }
        public int PlayersAtDoor => CountPlayers(false);
        public int PlayersOutsideHouse => CountPlayers(true);

        public bool IsAtDoor(PlayerCharacter character)
        {
            if (character == null || character.IsBot || character.Runner != Runner || !UsesDoor) return false;
            var area = _door.StartArea;
            var position = character.transform.position;
            return area.enabled && area.gameObject.activeInHierarchy &&
                   (area.ClosestPoint(position) - position).sqrMagnitude <= 0.000001f;
        }

        public bool HasLeftHouse(PlayerCharacter character) => character != null && _house != null && !_house.IsInside(character.transform.position);

        /// <summary>True once the outside world has started joining the network session; the room panel is no longer offered from then on.</summary>
        public bool WorldRegistering => _spawned && RegistrationRequested;

        /// <summary>True while the door is open and the local gnome is still inside the house (the HUD shows the exit line then).</summary>
        public bool LocalStillInside => _spawned && DoorOpened && !HouseDisappearing && LocalInside();

        /// <summary>Where the house's door is, for the HUD's arrow while the local player still has to walk out.</summary>
        public Vector3 DoorPosition => _door != null ? _door.Centre : transform.position;

        private bool LocalInside()
        {
            var local = PlayerCharacter.Local;
            return local != null && local.Runner == Runner && !local.IsBot && _house != null && _house.IsInside(local.transform.position);
        }

        private PlayerCharacter CharacterFor(PlayerRef player)
        {
            foreach (var character in PlayerCharacter.All)
                if (character != null && character.Runner == Runner && !character.IsBot && character.Object != null &&
                    character.Object.IsValid && character.Object.StateAuthority == player)
                    return character;
            return null;
        }

        private int CountPlayers(bool outside)
        {
            if (!_spawned) return 0;
            var count = 0;
            foreach (var player in Runner.ActivePlayers)
            {
                var character = CharacterFor(player);
                if (character != null && (outside ? _house != null && !_house.IsInside(character.transform.position) : IsAtDoor(character)))
                    count++;
            }
            return count;
        }

        private bool AllClientsAtStage(int stage)
        {
            if (!_spawned || !Loading || _waitingRoom == null || _waitingRoom.PlayerCount == 0) return false;
            var stamp = RosterVersion * 3;
            foreach (var player in Runner.ActivePlayers)
                if (!Loaded.TryGet(player, out var value) || value < stamp + stage || value > stamp + 3) return false;
            return true;
        }

        public bool CanBeginMatch => AllClientsAtStage(3) && DoorRequested && !DoorOpened &&
            _waitingRoom != null && PlayersAtDoor == _waitingRoom.PlayerCount;

        private bool CanUnloadHouse => AllClientsAtStage(3) && DoorOpened && _house != null &&
            PlayersOutsideHouse == _waitingRoom.PlayerCount && DoorTimer.Expired(Runner);

        private bool CanFocusDoor(BurrowDoor door, PlayerInteractor who) => _spawned && !DoorOpened && door != null && door == _door &&
            who != null && who.Runner == Runner && IsAtDoor(who.GetComponent<PlayerCharacter>());
        public bool CanUseDoor(BurrowDoor door, PlayerInteractor who) => CanFocusDoor(door, who) &&
            WorldReady && !DoorRequested && _waitingRoom != null && _waitingRoom.PlayerCount >= _waitingRoom.MinPlayers &&
            PlayersAtDoor == _waitingRoom.PlayerCount;
        public IInteractable DoorInteraction(PlayerInteractor who) => CanFocusDoor(_door, who) ? _door : null;
        public string DoorPrompt
        {
            get
            {
                if (_waitingRoom != null)
                {
                    var count = _waitingRoom.PlayerCount;
                    if (count > 1 && PlayersAtDoor < count) return Loc.T("sala.puerta_reunirse");
                    var missing = _waitingRoom.MinPlayers - count;
                    if (missing > 0) return Loc.T(missing == 1 ? "sala.falta_uno" : "sala.faltan", missing);
                }
                if (!WorldReady) return Loc.T("hud.cargando_mundo");
                return Loc.T(DoorRequested ? "sala.puerta_pendiente" : "sala.puerta_abrir");
            }
        }
        /// <summary>HUD line for the door lobby. Rebuilt only when what it says changes (the HUD reads it every frame).</summary>
        public string StatusText
        {
            get
            {
                var opened = DoorOpened;
                var count = _waitingRoom != null ? _waitingRoom.PlayerCount : 0;
                var people = opened ? PlayersOutsideHouse : PlayersAtDoor;
                var minimum = _waitingRoom != null ? _waitingRoom.MinPlayers : 0;
                var seconds = opened && ExitDeadline.IsRunning ? Mathf.Clamp(Mathf.CeilToInt(ExitDeadline.RemainingTime(Runner) ?? 0f), 0, 63) : 0;
                var key = (((((people * 32 + count) * 32 + minimum) * 8 + (int)Loc.Current) * 8) +
                           (opened ? 4 : 0) + (WorldReady ? 2 : 0) + (DoorRequested ? 1 : 0)) * 64 + seconds;
                if (_status != null && key == _statusKey) return _status;
                _statusKey = key;
                _status = !opened ? DoorPrompt
                    : seconds > 0 ? Loc.T("sala.salir_casa_tiempo", people, count, seconds)
                    : Loc.T("sala.salir_casa", people, count);
                return _status;
            }
        }

        /// <summary>True while the house's door lobby is on and the door is still shut: the lobby guides everyone to the door's circle.</summary>
        public bool GuidesToDoor => _spawned && UsesDoor && !DoorOpened;

        /// <summary>True while the local gnome stands in the door's start circle.</summary>
        public bool LocalAtDoor => _spawned && IsAtDoor(PlayerCharacter.Local);

        /// <summary>Centre of the door's start circle (world), where the lobby's beacon stands.</summary>
        public Vector3 DoorAreaCentre
        {
            get
            {
                if (!UsesDoor) return DoorPosition;
                var area = _door.StartArea;
                return area.transform.TransformPoint(area.center);
            }
        }

        /// <summary>
        /// The room panel's bottom line while the door is shut: tells everyone to stand in the door's circle and how many already do.
        /// Rebuilt only when what it says changes (the panel reads it every frame). Empty before this object is spawned.
        /// </summary>
        public string LobbyGuideText
        {
            get
            {
                if (!_spawned) return string.Empty;
                var count = _waitingRoom != null ? _waitingRoom.PlayerCount : 0;
                var minimum = _waitingRoom != null ? _waitingRoom.MinPlayers : 0;
                var people = PlayersAtDoor;
                var mine = LocalAtDoor;
                var key = (((((people * 32 + count) * 32 + minimum) * 8 + (int)Loc.Current) * 2 + (mine ? 1 : 0)) * 2 +
                           (WorldReady ? 1 : 0)) * 2 + (DoorRequested ? 1 : 0);
                if (_guide != null && key == _guideKey) return _guide;
                _guideKey = key;
                _guide = count > 0 && count < minimum ? DoorPrompt
                    : people < count ? mine ? Loc.T("sala.guia_puerta_esperar", people, count)
                        : count > 1 ? Loc.T("sala.guia_puerta", people, count) : Loc.T("sala.guia_puerta_solo")
                    : count == 0 || !WorldReady || DoorRequested ? DoorPrompt
                    : Loc.T("sala.guia_puerta_abrir");
                return _guide;
            }
        }

        public void UseDoor(BurrowDoor door, PlayerInteractor who)
        {
            if (CanUseDoor(door, who)) RPC_UseDoor(who.Id);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_UseDoor(NetworkBehaviourId interactorId, RpcInfo info = default)
        {
            if (!Runner.TryFindBehaviour(interactorId, out PlayerInteractor who) || !CanUseDoor(_door, who))
                return;
            var owner = who.Object.StateAuthority;
            if (info.Source != owner && !(info.Source == PlayerRef.None && Runner.LocalPlayer == owner)) return;
            // All peers have the world registered; presentation and the countdown follow this request.
            DoorRequested = true;
        }

        public override void Spawned()
        {
            _spawned = true;
            Instance = this;
            ResolveDoor();
            foreach (var match in FindObjectsByType<MatchManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (match.IsWaitingRoom && match.gameObject.scene == gameObject.scene) _waitingRoom = match;
            if (HasStateAuthority && RosterVersion == 0) RosterVersion = 1;
            if (DoorOpened && _door != null) _door.Open(false);
        }

        public void PlayerJoined(PlayerRef player)
        {
            if (_spawned && HasStateAuthority) RosterVersion++;
        }

        public void PlayerLeft(PlayerRef player)
        {
            if (_spawned && HasStateAuthority) RosterVersion++;
        }

        public override void Render()
        {
            if (DoorOpened && _door != null && !_door.IsOpen) _door.Open(true);
            if (HouseDisappearing && !_houseExitStarted) AnimateHouseExit();
        }

        private void AnimateHouseExit()
        {
            _houseExitStarted = true;
            if (_houseVisual == null || _house == null)
            {
                _houseExitFinished = true;
                return;
            }
            _houseStartPosition = _houseVisual.position;
            _houseStartScale = _houseVisual.localScale;
            _housePivot = _house.Centre;
            // Players and cameras already belong to the world. The disappearing house no longer supplies physics.
            if (_presentation != null)
            {
                foreach (var collider in _presentation.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                foreach (var body in _presentation.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
                foreach (var obj in _presentation.GetComponentsInChildren<NetworkObject>(true))
                {
                    if (!obj.IsValid) continue;
                    if (obj.HasStateAuthority) Runner.SetIsSimulated(obj, false);
                    // Practice props must not be held at their old world pose by NetworkTransform during the shrink.
                    foreach (var renderer in obj.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
                }
            }
            _houseExitTween = Tween.Custom(this, 0f, 1f, HouseDisappearSeconds,
                    static (self, progress) => self.ApplyHouseExit(progress), Ease.InOutSine, useUnscaledTime: true)
                .OnComplete(this, static self => self._houseExitFinished = true);
            // Joining late or changing master continues the same replicated timeline instead of restarting it.
            _houseExitTween.elapsedTime = Mathf.Clamp(HouseDisappearSeconds - (HouseDisappearTimer.RemainingTime(Runner) ?? 0f), 0f, HouseDisappearSeconds);
        }

        private void ApplyHouseExit(float progress)
        {
            if (_houseVisual == null) return;
            var scale = 1f - progress;
            _houseVisual.localScale = _houseStartScale * scale;
            _houseVisual.position = _housePivot + (_houseStartPosition - _housePivot) * scale + Vector3.down * (_sinkDepth * progress);
        }

        private void OnDestroy()
        {
            if (_houseExitTween.isAlive) _houseExitTween.Stop();
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _spawned = false;
            if (_houseExitTween.isAlive) _houseExitTween.Stop();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!_spawned || !Loading) return;
            if (HouseDisappearing && _houseExitFinished &&
                (!HouseHidden.TryGet(Runner.LocalPlayer, out var version) || version != RosterVersion) && Time.unscaledTime >= _nextHouseAck)
            {
                _nextHouseAck = Time.unscaledTime + 0.5f;
                RPC_HouseHidden(RosterVersion);
            }
            // Each peer moves its own gnome (it has the state authority over it), so this works the same after a master change.
            if (DoorOpened && !HouseDisappearing && ExitDeadline.Expired(Runner) && Time.unscaledTime >= _nextExitPush && LocalInside())
            {
                _nextExitPush = Time.unscaledTime + 1f;
                PushLocalOutside();
            }
            var connection = ConnectionManager.Instance;
            if (connection == null) return;
            if (_localPreload == null && Time.unscaledTime >= _nextPreload && PreloadMayStart())
            {
                CaptureLobbyPresentation();
                _localPreload = connection.PreloadGameplayLocal();
            }
            if (_localPreload == null || !_localPreload.IsCompleted) return;
            if (_localPreload.Status != TaskStatus.RanToCompletion || !_localPreload.Result)
            {
                // Without a retry this peer would never report stage 1 and the door would stay closed for everybody.
                _localPreload = null;
                _nextPreload = Time.unscaledTime + 2f;
                return;
            }
            var stage = 1;
            var match = MatchManager.Instance;
            var spawner = PlayerSpawner.Instance;
            if (RegistrationRequested && !Runner.SceneManager.IsBusy && match != null && !match.IsWaitingRoom &&
                match.Object != null && match.Object.IsValid && spawner != null && !spawner.IsLobbySpawner && PlayerCharacter.Local != null)
            {
                if (!_prepared)
                {
                    var camerasMoved = true;
                    foreach (var camera in _cameraRoots)
                    {
                        camera.transform.SetParent(null, true);
                        if (!connection.MoveToGameplayScene(camera)) camerasMoved = false;
                    }
                    _lobbyView?.MakeActive();
                    _prepared = camerasMoved;
                }
                var moved = _prepared;
                var gameplayScene = match.gameObject.scene;
                var gameplayRoot = match.transform.root;
                var multiplePeers = Runner.Config.PeerMode == NetworkProjectConfig.PeerModes.Multiple;
                // Bots and other runtime objects can spawn after the first acknowledgement, during the countdown.
                _networkObjects.Clear();
                Runner.GetAllNetworkObjects(_networkObjects);
                foreach (var obj in _networkObjects)
                {
                    if (obj == null || !obj.IsValid || obj.NetworkTypeId.IsSceneObject) continue;
                    if (obj.transform.parent != null && obj.transform.parent.GetComponentInParent<NetworkObject>() != null) continue;
                    if (obj.gameObject.scene == gameplayScene && (!multiplePeers || obj.transform.IsChildOf(gameplayRoot))) continue;
                    if (!connection.MoveToGameplayScene(obj.gameObject)) moved = false;
                }
                foreach (var player in Runner.ActivePlayers)
                    if (CharacterFor(player) == null) moved = false;
                if (moved) stage = _presentationHandedOff ? 3 : 2;
            }
            var ack = RosterVersion * 3 + stage;
            if (Loaded.TryGet(Runner.LocalPlayer, out var acknowledged) && acknowledged == ack) return;
            // A new stage (or a new roster) is reported at once; only repeats of the same one wait for the retry interval.
            if (ack <= _sentAck && Time.unscaledTime < _nextReady) return;
            _sentAck = ack;
            _nextReady = Time.unscaledTime + 0.5f;
            RPC_MapLoaded(RosterVersion, stage);
        }

        // Loading the world while this peer is still joining adds a long frame on top of the lobby's own load; a stall
        // longer than the network timeout (10 s in NetworkProjectConfig) drops the peer. So the preload waits until this
        // peer's gnome has been in the house for a few seconds, unless someone has already reached the door.
        private bool PreloadMayStart()
        {
            if (DoorReached) return true;
            if (Runner.SceneManager != null && Runner.SceneManager.IsBusy) return false;
            var local = PlayerCharacter.Local;
            if (local == null || local.Runner != Runner)
            {
                _localSeenAt = -1f;
                return false;
            }
            if (_localSeenAt < 0f) _localSeenAt = Time.unscaledTime;
            return Time.unscaledTime - _localSeenAt >= PreloadSettleSeconds;
        }

        // Puts the local gnome just outside the door once the exit time is over, so one player left inside can't keep the
        // house (and its scene) loaded for the whole match.
        private void PushLocalOutside()
        {
            var local = PlayerCharacter.Local;
            if (local == null || _house == null || !local.TryGetComponent<PlayerMovement>(out var movement)) return;
            var centre = _house.Centre;
            var outward = (_door != null ? _door.Centre : local.transform.position) - centre;
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.forward;
            var target = centre + outward * (_house.CapRadius + 2f);
            target.y = _door != null ? _door.Centre.y : local.transform.position.y;
            if (NavMesh.SamplePosition(target, out var hit, 3f, NavMesh.AllAreas) && !_house.IsInside(hit.position))
                target = hit.position;
            else if (Physics.Raycast(target + Vector3.up * 20f, Vector3.down, out var ground, 40f, LayerMask.GetMask("Environment"),
                         QueryTriggerInteraction.Ignore))
                target = ground.point;
            movement.Teleport(target + Vector3.up * 0.05f, Quaternion.LookRotation(outward, Vector3.up));
            BetterTogether.UI.MatchHUD.AnnounceLocal(Loc.T("sala.fuera_casa"), BetterTogether.UI.UiTheme.Safe.ember);
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || Started) return;
            var connection = ConnectionManager.Instance;
            if (!DoorReached && PlayersAtDoor > 0) DoorReached = true;
            if (!Loading)
            {
                // The local additive load starts as soon as the house opens (or, with the preload off, when someone enters
                // the door area) while the players are still inside.
                if ((_preloadOnEnter && UsesDoor) || DoorReached) Loading = true;
                return;
            }
            // The world joins the session (and its match manager takes over) only once someone has reached the door, so the
            // house keeps its own room panel and HUD while the players get ready.
            if (!RegistrationRequested && DoorReached && AllClientsAtStage(1) && connection != null && connection.LoadGameplayAdditive())
                RegistrationRequested = true;
            WorldReady = RegistrationRequested && AllClientsAtStage(2);
            var match = MatchManager.Instance;
            if (match != null && !match.IsWaitingRoom && match.HasStateAuthority)
            {
                // Every peer has switched to the world HUD before it shows the countdown.
                if (CanBeginMatch && match.Phase == MatchPhase.Waiting)
                {
                    match.SetBotDifficulty(_waitingRoom.BotDifficultyLevel);
                    match.StartMatch();
                }
                // The players finish the countdown inside the house, then leave through the door.
                if (WorldReady && DoorRequested && !DoorOpened && match.Phase == MatchPhase.Playing)
                {
                    DoorOpened = true;
                    DoorTimer = TickTimer.CreateFromSeconds(Runner, _door.OpenDuration);
                    ExitDeadline = TickTimer.CreateFromSeconds(Runner, _door.OpenDuration + _maxExitSeconds);
                }
            }
            if (HouseDisappearing)
            {
                if (!HouseDisappearTimer.Expired(Runner) || !AllClientsAtStage(3)) return;
                foreach (var player in Runner.ActivePlayers)
                    if (!HouseHidden.TryGet(player, out var version) || version != RosterVersion) return;
                if (connection != null && connection.UnloadLobby()) Started = true;
                return;
            }
            if (!CanUnloadHouse)
            {
                // Returning to the house resets the three-second wait.
                ExitWaitTimer = default;
                return;
            }
            if (!ExitWaitTimer.IsRunning)
            {
                ExitWaitTimer = TickTimer.CreateFromSeconds(Runner, ExitDelaySeconds);
                return;
            }
            if (!ExitWaitTimer.Expired(Runner) || Runner.SceneManager.IsBusy || !Runner.IsSceneAuthority || connection == null) return;
            HouseDisappearing = true;
            HouseDisappearTimer = TickTimer.CreateFromSeconds(Runner, HouseDisappearSeconds);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_HouseHidden(int version, RpcInfo info = default)
        {
            if (!HouseDisappearing || version != RosterVersion) return;
            var player = info.Source == PlayerRef.None ? Runner.LocalPlayer : info.Source;
            foreach (var active in Runner.ActivePlayers)
                if (active == player)
                {
                    HouseHidden.Set(player, version);
                    return;
                }
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_MapLoaded(int version, int stage, RpcInfo info = default)
        {
            if (!Loading || version != RosterVersion || stage < 1 || stage > 3 ||
                (stage >= 2 && !RegistrationRequested) || (stage == 3 && !DoorRequested)) return;
            var player = info.Source == PlayerRef.None ? Runner.LocalPlayer : info.Source;
            var active = false;
            foreach (var other in Runner.ActivePlayers)
                if (other == player) { active = true; break; }
            if (!active) return;
            _departed.Clear();
            foreach (var entry in Loaded)
            {
                var present = false;
                foreach (var other in Runner.ActivePlayers)
                    if (entry.Key == other) { present = true; break; }
                if (!present) _departed.Add(entry.Key);
            }
            foreach (var other in _departed) Loaded.Remove(other);
            var value = version * 3 + stage;
            if (!Loaded.TryGet(player, out var current) || current < value) Loaded.Set(player, value);
        }
    }
}
