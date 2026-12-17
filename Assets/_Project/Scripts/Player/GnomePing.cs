using System.Text;
using BetterTogether.Audio;
using BetterTogether.Bot;
using BetterTogether.Diagnostics;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.UI;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.Player
{
    /// <summary>
    /// Silent coordination for gnomes: pressing Ping marks the world point the gnome looks at, and only gnomes see
    /// the marker for a few seconds. The ping is a stateless presentation event (no networked state), so a late
    /// joiner simply misses past pings, a master change does not matter and a gnome that leaves just stops pinging.
    /// With bots in the match (B2.5) holding the key for <see cref="BotBarkTable.holdSeconds"/> opens the ping wheel. Repeating a ping on the
    /// marker of the last order cancels it. Markers carry one glyph per kind (eye, arrow down, hand, raised hand) so colour is not the only cue.
    /// <para>
    /// The emote wheel (Player/Emote: middle mouse button, F, gamepad LT) is the same wheel with every option (<see cref="PingWheelView"/>): the orders
    /// to the bot gnomes (¡Ayuda!, Ven aquí, Distrae, Torre aquí), the camper warning (¡Cuidado!) and the emotes (Bailar, Reír, Estatua). Hold the key, move
    /// the mouse or stick to an option and release; a quick tap leaves the wheel open until the key, E or a click picks the option under the dot.
    /// On gamepad the right stick selects; releasing LT or pressing the south button confirms, with no sticky tap.
    /// Emotes work in the lobby and with no bot; an order needs a bot gnome, a running match and an aimed spot, otherwise its plate is dimmed.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-400)] // Consume wheel input before camera look, tower actions and jump buffering.
    public class GnomePing : NetworkBehaviour
    {
        [Header("Sending")]
        [Tooltip("Seconds before the same gnome can ping again.")]
        [SerializeField, Min(0f)] private float _cooldown = 1f;
        [Tooltip("Maximum distance (m) of the look raycast.")]
        [SerializeField, Min(1f)] private float _range = 30f;
        [Tooltip("Layers the ping can land on: Player(8), Item(10), Environment(11), Occluder(12).")]
        [SerializeField] private LayerMask _mask = (1 << 8) | (1 << 10) | (1 << 11) | (1 << 12);

        [Header("Marker")]
        [Tooltip("Seconds a marker stays visible.")]
        [SerializeField, Min(0.1f)] private float _markerDuration = 3f;
        [Tooltip("Markers kept ready; the oldest is reused when all are busy.")]
        [SerializeField, Min(1)] private int _poolSize = 4;
        [Tooltip("TextMeshPro font size of the marker.")]
        [SerializeField] private float _fontSize = 4f;
        [Tooltip("World size of the marker per meter of distance, so it keeps a constant size on screen.")]
        [SerializeField] private float _screenScale = 0.05f;
        [SerializeField] private Color _placeColor = new(1f, 0.85f, 0.2f);
        [SerializeField] private Color _objectColor = new(0.4f, 0.9f, 1f);
        [SerializeField] private Color _camperColor = new(1f, 0.3f, 0.3f);
        [Tooltip("Size of the glyph above the marker text, in marker units (the marker itself is scaled by distance).")]
        [SerializeField] private float _glyphSize = 1.1f;
        [Tooltip("Height of the glyph above the marker text, in marker units.")]
        [SerializeField] private float _glyphLift = 1.1f;
        [Tooltip("Played where the ping lands, for gnomes only. May stay empty.")]
        [SerializeField] private SoundCue _pingSfx;

        /// <summary>Ping kinds (the byte sent to every peer).</summary>
        public const byte KindPlace = 0;
        public const byte KindObject = 1;
        public const byte KindCamper = 2;
        /// <summary>Marker of an order given with the wheel (raised hand). Sent only by the local human; a bot never uses it.</summary>
        public const byte KindOrder = 3;
        private const string OutlineMaterialPath = "Fonts & Materials/LiberationSans SDF - Outline";

        private GameObject _markerRoot;
        private TextMeshPro[] _markers;
        private SpriteRenderer[] _glyphs;
        private string[] _prefix;
        private readonly StringBuilder _text = new(48);
        private float[] _expireTime;
        private byte[] _kinds;
        private int[] _shownMeters;
        private int _next;
        private InputAction _ping;
        private InputAction _emote;
        private InputAction _use;
        private InputAction _primary;
        private InputAction _look;
        private float _readyTime;
        private bool _isSpawned;

        // A tap shorter than this leaves the emote wheel open (sticky) instead of picking on release.
        private const float StickyTapSeconds = 0.3f;

        // Ping wheel (B2.5), local human only.
        private InputAction _wheelKey;
        private Gamepad _wheelGamepad;
        private float _openedAt;
        private bool _sticky;
        private PlayerMovement _movement;
        private GardenDisguise _disguise;
        private bool _holding;
        private float _pressTime;
        private bool _wheelOpen;
        private Vector2 _selection;
        private FirstPersonCamera _lockedCamera;
        private PlayerCharacter _character;
        private SpriteRenderer _ghost;
        private bool _aimed;
        private Vector3 _aimPoint;
        private bool _hasOrder;
        private Vector3 _orderPoint;
        private float _orderUntil;
        private int _orderMarker = -1;

        public override void Spawned()
        {
            _isSpawned = true;
            if (PlayerCharacter.IsLocalHumanObject(this))
            {
                _ping = InputSystem.actions.FindAction("Player/Ping");
                _emote = InputSystem.actions.FindAction("Player/Emote");
                _use = InputSystem.actions.FindAction("Player/Interact");
                _primary = InputSystem.actions.FindAction("Player/Primary");
                _look = InputSystem.actions.FindAction("Player/Look");
                TryGetComponent(out _character);
                TryGetComponent(out _movement);
                TryGetComponent(out _disguise);
                BotFeedbackHUD.EnsureExists(Runner);
            }

            _holding = false;
            _wheelOpen = false;
            _hasOrder = false;
            _orderMarker = -1;
            _next = 0;
            BuildPool();
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            CloseWheel(false);
            _isSpawned = false;
            _ping = null;
            _emote = null;
            _use = null;
            _primary = null;
            _wheelKey = null;
            _look = null;
            ReleaseMarkers();
        }

        private void OnDestroy() => ReleaseMarkers();

        private void ReleaseMarkers()
        {
            if (_markerRoot != null) Destroy(_markerRoot);
            _markerRoot = null;
            _ghost = null;
            _markers = null;
            _glyphs = null;
        }

        private void BuildPool()
        {
            // Pings stay in world space and live as long as this player, across additive scene unloads.
            // Fusion also places this root correctly when running multiple peers in the same editor.
            _markerRoot = new GameObject("GnomePingMarkers");
            Runner.MakeDontDestroyOnLoad(_markerRoot);
            _markers = new TextMeshPro[_poolSize];
            _glyphs = new SpriteRenderer[_poolSize];
            _prefix = new string[_poolSize];
            _expireTime = new float[_poolSize];
            _kinds = new byte[_poolSize];
            _shownMeters = new int[_poolSize];

            // LilitaOne with the aubergine outline (B2.5); without a theme the old LiberationSans outline is used.
            var theme = UiTheme.Safe;
            var outline = theme.titleOutline != null ? theme.titleOutline : Resources.Load<Material>(OutlineMaterialPath);
            for (var i = 0; i < _poolSize; i++)
            {
                var marker = new GameObject("PingMarker");
                marker.transform.SetParent(_markerRoot.transform, false);
                var text = marker.AddComponent<TextMeshPro>();
                text.font = theme.titleFont != null ? theme.titleFont : TMP_Settings.defaultFontAsset;
                if (outline != null)
                    text.fontSharedMaterial = outline;
                text.outlineColor = theme.aubergine;
                text.outlineWidth = theme.outlineWidth;
                text.alignment = TextAlignmentOptions.Center;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.fontSize = _fontSize;
                text.raycastTarget = false;
                text.enabled = false;
                _markers[i] = text;
                _expireTime[i] = float.NegativeInfinity;

                // One glyph per kind above the text: a sprite that turns with the marker (the marker is a billboard).
                var glyph = new GameObject("Glyph").AddComponent<SpriteRenderer>();
                glyph.transform.SetParent(marker.transform, false);
                glyph.transform.localPosition = new Vector3(0f, _glyphLift, 0f);
                glyph.transform.localScale = Vector3.one * _glyphSize;
                glyph.sortingOrder = 100;
                glyph.enabled = false;
                _glyphs[i] = glyph;
            }
        }

        /// <summary>True while the local gnome has the ping or emote wheel open: the buttons pick an option instead of acting.</summary>
        public static bool WheelOpen { get; private set; }

        /// <summary>Frame the wheel last closed: the press that picked an option must not also act that frame.</summary>
        public static int WheelClosedFrame { get; private set; } = -1;

        /// <summary>True while the wheel is open or closed this very frame.</summary>
        public static bool WheelBusy => WheelOpen || WheelClosedFrame == Time.frameCount;

        private void Update()
        {
            if (!_isSpawned || (_ping == null && _emote == null))
                return;

            if (_wheelOpen)
            {
                UpdateWheel();
                return;
            }

            // The emote wheel opens at once (no hold): emotes need neither bots nor a running match.
            if (_emote != null && _emote.WasPressedThisFrame() && CanOpenEmoteWheel())
            {
                _holding = false;
                OpenWheel(_emote);
                return;
            }

            if (_ping == null)
                return;

            if (_holding)
            {
                if (!_ping.IsPressed())
                {
                    // Released before the wheel opened: a normal ping.
                    _holding = false;
                    TrySendPing();
                }
                else if (Time.unscaledTime - _pressTime >= BotBarkTable.Current.holdSeconds)
                {
                    _holding = false;
                    OpenWheel(_ping);
                }

                return;
            }

            if (!_ping.WasPressedThisFrame())
                return;

            // Ignore it while the cursor is free (debug panels, typing) and during the cooldown.
            if (Cursor.lockState != CursorLockMode.Locked || FirstPersonCamera.IsTyping || Time.time < _readyTime)
                return;

            // With no bot in the match there is no wheel: the ping goes out at once, as always. With bots it waits for the release, so a
            // press can still become the wheel.
            // The wheel only opens for a gnome that could give the order (free, match running): otherwise it is a normal ping, so the press never
            // turns into an order the master would refuse.
            if (HasBotGnomes() && MatchManager.CanGiveBotOrder(_character))
            {
                _holding = true;
                _pressTime = Time.unscaledTime;
                return;
            }

            TrySendPing();
        }

        // The statue picked on the wheel is on: still asked for, or already an ornament.
        private bool IsStatueOn()
        {
            return _movement != null && (_movement.StatueLatched || (_disguise != null && _disguise.IsDisguised));
        }

        // A free gnome with the cursor locked, in the lobby or in a match. The HUD is made again if a scene change took it away.
        private bool CanOpenEmoteWheel()
        {
            return Cursor.lockState == CursorLockMode.Locked && !FirstPersonCamera.IsTyping && _character != null
                && _character.Role == PlayerRole.Gnome
                && Petrifiable.Local is not ({ IsStone: true } or { IsLockedInCage: true })
                && BotFeedbackHUD.EnsureExists(Runner) != null;
        }

        private bool HasBotGnomes()
        {
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character != null && character.IsBot && character.Role == PlayerRole.Gnome && character.Runner == Runner)
                    return true;
            }

            return false;
        }

        // ---- Ping wheel (local human only) ----

        private void OpenWheel(InputAction key)
        {
            var hud = BotFeedbackHUD.Instance;
            if (hud == null || hud.Wheel == null)
                return;

            _wheelOpen = true;
            WheelOpen = true;
            _wheelKey = key;
            _wheelGamepad = key.activeControl?.device as Gamepad;
            _openedAt = Time.unscaledTime;
            _sticky = false;
            _selection = Vector2.zero;
            // The wheel reads the same look input as the camera: the camera is held still while it is open (its own lock, not SensitivityScale,
            // which CameraFocus rewrites every frame) and given back after.
            var camera = FirstPersonCamera.Instance;
            if (camera != null && _lockedCamera == null)
            {
                camera.LockLook();
                _lockedCamera = camera;
            }

            hud.Wheel.Show(true);
        }

        private void UpdateWheel()
        {
            var table = BotBarkTable.Current;
            var hud = BotFeedbackHUD.Instance;
            var alive = hud != null && hud.Wheel != null && hud.Wheel.IsOpen && _wheelKey != null && Cursor.lockState == CursorLockMode.Locked
                && !FirstPersonCamera.IsTyping && _character != null && _character.Role == PlayerRole.Gnome
                && (_wheelGamepad == null || (_wheelGamepad.added && _wheelGamepad.enabled));
            if (!alive)
            {
                CloseWheel(false);
                return;
            }

            // Mouse: the travel accumulates. Gamepad: the stick direction is absolute, with a wider dead zone.
            var deadZone = table.wheelDeadZone;
            if (_wheelGamepad != null)
            {
                deadZone = table.wheelStickDeadZone;
                var value = _wheelGamepad.rightStick.ReadValue();
                // Let go of LT and the stick together: keep the direction from the last held frame.
                if (_wheelKey.IsPressed() || value.sqrMagnitude >= deadZone * deadZone)
                    _selection = Vector2.ClampMagnitude(value, 1f);
            }
            else if (_look != null)
            {
                var value = _look.ReadValue<Vector2>();
                if (_look.activeControl != null && _look.activeControl.device is Gamepad)
                {
                    _selection = Vector2.ClampMagnitude(value, 1f);
                    deadZone = table.wheelStickDeadZone;
                }
                else
                {
                    _selection += value * table.wheelSensitivity;
                    if (_selection.sqrMagnitude > 1f)
                        _selection.Normalize();
                }
            }

            UpdateAim(table);
            var orders = HasBotGnomes() && MatchManager.CanGiveBotOrder(_character) && Time.time >= _readyTime;
            var wheel = hud.Wheel;
            for (var i = 0; i < PingWheelView.Options; i++)
            {
                var action = PingWheelView.ActionOf(i);
                wheel.SetUsable(i, action != WheelAction.Order || (orders && _aimed));
            }

            wheel.SetDancing(_movement != null && _movement.DanceLatched);
            wheel.SetStatue(IsStatueOn());
            var option = PingWheelView.OptionAt(_selection, deadZone);
            wheel.SetSelection(_selection, option, deadZone);

            bool pick;
            if (_wheelGamepad != null)
            {
                pick = !_wheelKey.IsPressed() || _wheelGamepad.buttonSouth.wasPressedThisFrame;
            }
            else if (_sticky)
            {
                // Sticky (opened with a tap): the key again, E or a click picks; the dead zone cancels.
                pick = _wheelKey.WasPressedThisFrame() || (_use != null && _use.WasPressedThisFrame()) || (_primary != null && _primary.WasPressedThisFrame());
            }
            else if (_wheelKey.IsPressed())
            {
                return;
            }
            else if (option < 0 && _wheelKey == _emote && Time.unscaledTime - _openedAt < StickyTapSeconds)
            {
                // A quick tap of the emote key: keep the wheel open and let the next press pick.
                _sticky = true;
                return;
            }
            else
            {
                pick = true;
            }

            if (!pick)
                return;

            // The option under the dot runs if it can; inside the dead zone, or on a dimmed plate, it is a cancel.
            var send = option >= 0 && (PingWheelView.ActionOf(option) != WheelAction.Order || (orders && _aimed));
            CloseWheel(send);
            if (send)
                RunOption(option);
        }

        // Where the order would land, with a ghost marker (raised hand at half opacity) while the wheel is open.
        private void UpdateAim(BotBarkTable table)
        {
            var cam = FirstPersonCamera.Instance;
            var hit = default(RaycastHit);
            _aimed = cam != null && Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, _range, _mask, QueryTriggerInteraction.Ignore);
            if (_aimed)
                _aimPoint = hit.point;

            if (_ghost == null)
            {
                _ghost = new GameObject("PingGhost").AddComponent<SpriteRenderer>();
                _ghost.transform.SetParent(_markerRoot.transform, false);
                _ghost.sprite = PingGlyphs.Get(PingGlyph.RaisedHand);
                _ghost.sortingOrder = 100;
            }

            var camTransform = Camera.main != null ? Camera.main.transform : null;
            _ghost.enabled = _aimed && camTransform != null;
            if (!_ghost.enabled)
                return;

            var offset = _aimPoint - camTransform.position;
            var color = UiTheme.Safe.leafLight;
            color.a = table.ghostAlpha;
            _ghost.color = color;
            var scale = Mathf.Max(offset.magnitude * _screenScale, 0.01f);
            _ghost.transform.SetPositionAndRotation(_aimPoint + Vector3.up * (_glyphLift * scale), Quaternion.LookRotation(offset, Vector3.up));
            _ghost.transform.localScale = Vector3.one * (_glyphSize * scale);
        }

        private void CloseWheel(bool chosen)
        {
            if (_lockedCamera != null)
            {
                _lockedCamera.UnlockLook();
                _lockedCamera = null;
            }

            if (_ghost != null)
                _ghost.enabled = false;

            var wasOpen = _wheelOpen;
            _wheelOpen = false;
            if (WheelOpen)
                WheelClosedFrame = Time.frameCount;
            WheelOpen = false;
            _wheelKey = null;
            _wheelGamepad = null;
            _sticky = false;
            _holding = false;
            var hud = BotFeedbackHUD.Instance;
            if (hud != null && hud.Wheel != null)
                hud.Wheel.Show(false);

            if (wasOpen && !chosen && Telemetry.Enabled)
                Telemetry.Begin("ping_wheel").Int("chosen", 0).Send();
        }

        private void OnDisable()
        {
            CloseWheel(false);
        }

        // Runs the option picked on the wheel.
        private void RunOption(int option)
        {
            switch (PingWheelView.ActionOf(option))
            {
                case WheelAction.Order:
                    SendOrder(PingWheelView.KindOf(option));
                    break;
                case WheelAction.Warn:
                    SendWarning();
                    break;
                case WheelAction.Dance:
                    if (_movement != null)
                        _movement.DanceLatched = !_movement.DanceLatched;
                    break;
                case WheelAction.Laugh:
                    if (_movement != null)
                    {
                        _movement.DanceLatched = false;
                        _movement.PlayCoopGesture(PlayerMovement.CoopGesture.Laugh);
                    }

                    break;
                case WheelAction.Statue:
                    if (_movement != null)
                    {
                        // A second pick wakes the statue (StatueLatched off = stand up, which ends the disguise).
                        var on = !IsStatueOn();
                        _movement.StatueLatched = on;
                        if (on)
                            _movement.DanceLatched = false;
                    }

                    break;
            }

            if (Telemetry.Enabled) Telemetry.Begin("emote_wheel").Int("option", option).Send();
        }

        // "¡Cuidado!": a camper marker where the gnome looks, or at its feet when it looks at nothing (the bots read it like any camper ping).
        private void SendWarning()
        {
            var cam = FirstPersonCamera.Instance;
            var point = transform.position;
            if (cam != null && Physics.Raycast(cam.transform.position, cam.transform.forward, out var hit, _range, _mask, QueryTriggerInteraction.Ignore))
                point = hit.point;

            _readyTime = Time.time + _cooldown;
            RPC_Ping(point, KindCamper);
        }

        // Aims like a ping, shows the raised-hand marker to every gnome and asks the master to give the order.
        private void SendOrder(byte kind)
        {
            var cam = FirstPersonCamera.Instance;
            var match = MatchManager.Instance;
            if (cam == null || match == null)
                return;

            var eye = cam.transform;
            if (!Physics.Raycast(eye.position, eye.forward, out var hit, _range, _mask, QueryTriggerInteraction.Ignore))
                return;

            _readyTime = Time.time + _cooldown;
            NetworkBehaviour target = hit.collider.GetComponentInParent<Carryable>();
            if (target == null)
                target = hit.collider.GetComponentInParent<GnomeCage>();

            if (target == null)
                target = hit.collider.GetComponentInParent<Petrifiable>();

            _orderPoint = hit.point;
            _hasOrder = true;
            _orderMarker = -1;
            if (Telemetry.Enabled) Telemetry.Begin("ping_wheel").Int("chosen", 1).Int("kind", kind).Float("distance", hit.distance).Send();
            RPC_Ping(hit.point, KindOrder);
            match.RequestBotOrder(kind, hit.point, target);
        }

        // A normal ping on the marker of the last order repeats it: the order is cancelled and the marker goes away.
        private bool TryCancelOrder(Vector3 point)
        {
            var radius = BotBarkTable.Current.cancelRadius;
            var flat = point - _orderPoint;
            flat.y = 0f;
            var match = MatchManager.Instance;
            if (!_hasOrder || Time.time >= _orderUntil || match == null || flat.sqrMagnitude > radius * radius)
                return false;

            _hasOrder = false;
            if (_orderMarker >= 0 && _markers != null && _orderMarker < _markers.Length)
                _expireTime[_orderMarker] = 0f;

            _readyTime = Time.time + _cooldown;
            if (Telemetry.Enabled) Telemetry.Begin("ping_order_cancel").Send();
            match.RequestBotOrder(BotOrderKind.Cancel, point, null);
            return true;
        }

        /// <summary>
        /// A bot answered the last order of this gnome: the marker reads "Pipo: ¡Voy! 6 m" from now on. Ignored when there is no order marker
        /// alive (the answer came too late or the marker was cancelled). Local human only.
        /// </summary>
        public void ReplyToLastOrder(string who, string line)
        {
            if (!_hasOrder || _orderMarker < 0 || _markers == null || _orderMarker >= _markers.Length ||
                _markers[_orderMarker] == null || !_markers[_orderMarker].enabled)
                return;

            // Replies pile up ("Pipo: ¡Voy! · Tina: ¡Y yo! 6 m"), capped so the marker stays short.
            var reply = who + ": " + line;
            var current = _prefix[_orderMarker];
            if (current == null)
                _prefix[_orderMarker] = reply + " ";
            else if (current.Length < 48)
                _prefix[_orderMarker] = current.Substring(0, current.Length - 1) + " · " + reply + " ";
            _shownMeters[_orderMarker] = -1;
        }

        private void TrySendPing()
        {
            var cam = FirstPersonCamera.Instance;
            if (cam == null)
                return;

            var eye = cam.transform;
            if (!Physics.Raycast(eye.position, eye.forward, out var hit, _range, _mask, QueryTriggerInteraction.Ignore))
                return;

            if (TryCancelOrder(hit.point))
                return;

            _readyTime = Time.time + _cooldown;

            var kind = KindPlace;
            if (hit.collider.GetComponentInParent<Carryable>() != null)
            {
                kind = KindObject;
            }
            else
            {
                var player = hit.collider.GetComponentInParent<PlayerCharacter>();
                if (player != null && player.Role == PlayerRole.Camper)
                    kind = KindCamper;
            }

            if (Telemetry.Enabled) Telemetry.Begin("ping").Int("kind", kind).Float("distance", hit.distance).Send();
            RPC_Ping(hit.point, kind);
        }

        /// <summary>
        /// Bot verb (owner of a bot only): ping a world <paramref name="point"/> of the given <paramref name="kind"/>
        /// (<see cref="KindPlace"/>, <see cref="KindObject"/>, <see cref="KindCamper"/>) with the human's cooldown and the same
        /// <see cref="RPC_Ping"/>. No camera, no raycast.
        /// </summary>
        public bool PingAt(Vector3 point, byte kind)
        {
            PlayerCharacter character = null;
            var bot = _isSpawned && TryGetComponent(out character) && character.IsBotSimulated;
            var ok = bot && kind <= KindCamper && Time.time >= _readyTime;
            if (ok)
            {
                _readyTime = Time.time + _cooldown;
                RPC_Ping(point, kind);
            }

            if (Telemetry.Enabled && bot)
                Telemetry.Begin("bot_verb", character).Str("verb", "ping").Int("ok", ok ? 1 : 0).Send();
            return ok;
        }

        // Limitation (accepted): only the LAST ping is kept and the coordinator polls at 5 Hz; the 1 s cooldown makes a lost ping impossible in practice.
        // Last ping any peer saw (B2.4): the bot coordinator on the master polls it as the human's signal. Read-only for everyone else.
        private PlayerCharacter _senderCharacter;

        /// <summary>Increases with every ping this peer receives (any gnome, bots included).</summary>
        public static int PingSerial { get; private set; }
        /// <summary>Who sent the last ping received (may be a bot), or null.</summary>
        public static PlayerCharacter LastPingSender { get; private set; }
        public static Vector3 LastPingPoint { get; private set; }
        public static byte LastPingKind { get; private set; }
        /// <summary>Time.time when the last ping was received.</summary>
        public static float LastPingTime { get; private set; }
        /// <summary>Raised on every peer for every ping received: sender (may be null), point, kind. Read by the bots' intent reader.</summary>
        public static event System.Action<PlayerCharacter, Vector3, byte> Received;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            PingSerial = 0;
            WheelOpen = false;
            WheelClosedFrame = -1;
            LastPingSender = null;
            LastPingKind = 0;
            LastPingTime = float.NegativeInfinity;
            Received = null;
        }

        /// <summary>Stateless presentation event: every peer runs it, but only gnomes show anything.</summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_Ping(Vector3 point, byte kind)
        {
            if (_isSpawned)
            {
                if (_senderCharacter == null)
                    TryGetComponent(out _senderCharacter);

                LastPingSender = _senderCharacter;
                LastPingPoint = point;
                LastPingKind = kind;
                LastPingTime = Time.time;
                PingSerial++;
                Received?.Invoke(_senderCharacter, point, kind);
            }

            var local = PlayerCharacter.Local;
            if (!_isSpawned || _markers == null || local == null || local.Role != PlayerRole.Gnome)
                return;

            var index = _next;
            _next = (_next + 1) % _markers.Length;

            // The marker of our last order was reused by another ping: that order can no longer be answered or cancelled from its marker.
            if (index == _orderMarker && kind != KindOrder)
            {
                _hasOrder = false;
                _orderMarker = -1;
            }

            var marker = _markers[index];
            var glyph = _glyphs[index];
            if (marker == null || glyph == null) return;
            marker.transform.position = point;
            var color = kind == KindCamper ? _camperColor : kind == KindObject ? _objectColor : kind == KindOrder ? UiTheme.Safe.leafLight : _placeColor;
            marker.color = color;
            marker.enabled = true;
            _kinds[index] = kind;
            _prefix[index] = null;
            _shownMeters[index] = -1; // Forces the text to be written on the next LateUpdate.
            _expireTime[index] = Time.time + _markerDuration;

            glyph.sprite = PingGlyphs.Get(kind == KindCamper ? PingGlyph.Eye : kind == KindObject ? PingGlyph.Hand : kind == KindOrder ? PingGlyph.RaisedHand : PingGlyph.ArrowDown);
            glyph.color = color;
            glyph.enabled = true;

            // The sender keeps the marker of an order alive longer, so a repeated ping on it can cancel the order (see TryCancelOrder).
            if (kind == KindOrder && HasStateAuthority)
            {
                _expireTime[index] = Time.time + BotBarkTable.Current.orderMarkerSeconds;
                _orderUntil = _expireTime[index];
                _orderMarker = index;
                _orderPoint = point;
            }

            if (_pingSfx != null)
                _pingSfx.PlayAt(point);
        }

        private void LateUpdate()
        {
            if (!_isSpawned || _markers == null)
                return;

            var cam = Camera.main;
            var camTransform = cam != null ? cam.transform : null;
            for (var i = 0; i < _markers.Length; i++)
            {
                var marker = _markers[i];
                if (marker == null || !marker.enabled)
                    continue;

                if (camTransform == null || Time.time >= _expireTime[i])
                {
                    marker.enabled = false;
                    if (_glyphs[i] != null) _glyphs[i].enabled = false;
                    continue;
                }

                var markerTransform = marker.transform;
                var offset = markerTransform.position - camTransform.position;
                var distance = offset.magnitude;
                if (offset.sqrMagnitude > 0.0001f)
                    markerTransform.rotation = Quaternion.LookRotation(offset, Vector3.up);

                markerTransform.localScale = Vector3.one * Mathf.Max(distance * _screenScale, 0.01f);

                // The text only changes when the whole-meter distance does; SetText formats without allocating.
                var meters = Mathf.RoundToInt(distance);
                if (meters == _shownMeters[i])
                    continue;

                // "6 m", or "Pipo: ¡Voy! 6 m" once a bot answered the order. The builder is reused: no allocation per change.
                _shownMeters[i] = meters;
                _text.Clear();
                if (_prefix[i] != null)
                    _text.Append(_prefix[i]);

                _text.Append(meters).Append(" m");
                marker.SetText(_text);
            }
        }
    }
}
