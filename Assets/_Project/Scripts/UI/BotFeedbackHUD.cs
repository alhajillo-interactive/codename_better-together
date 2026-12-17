using BetterTogether.Audio;
using BetterTogether.Bot;
using BetterTogether.Match;
using BetterTogether.Player;
using Fusion;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// What a gnome sees of the bots (B2.5), all derived from replicated state of the bots' <see cref="PlayerCharacter"/> (the line counter
    /// <see cref="PlayerCharacter.BarkSeq"/>, <see cref="PlayerCharacter.BotOffer"/> and <see cref="PlayerCharacter.JobIcon"/>), so a late joiner
    /// sees no old lines (the first counter seen is a baseline), a new master changes nothing and a bot that leaves just stops talking:
    /// <list type="bullet">
    /// <item>one speech bubble at a time (LilitaOne 28 px on a night pill with a tail, 2.5 s, only with line of sight and within 15 m; at most one
    /// per bot every 8 s, except the answers to an order, which always show; a second bot's answer waits 0.6 s instead of cutting the first;
    /// "No llego" and "No puedo" are rose, not cream);</item>
    /// <item>an arrow of 24 px at the screen edge while a bot's request is alive and the bot is out of view, and a 36 px raised-hand indicator over
    /// the bot when it is in view but its bubble is not shown (too far or hidden);</item>
    /// <item>the verb of a bot ("Base", "Cebo", "Rescate", "De camino") in a 22 px pill with a glyph when the player looks at it (10 degrees for
    /// 0.3 s), hidden while that bot has a bubble;</item>
    /// <item>the ping wheel (<see cref="PingWheelView"/>) and the helpers of the teammates row.</item>
    /// </list>
    /// Built at run time (no scene object) by the local gnome's <see cref="GnomePing"/>. Everything is hidden unless the local player is a gnome
    /// in a running match: the camper sees no bubble, wheel, arrow or badge. Nothing here allocates per frame (fixed pool of one bubble, one
    /// arrow, one indicator and one label); every number is a field of <see cref="BotBarkTable"/>.
    /// </summary>
    public sealed class BotFeedbackHUD : MonoBehaviour
    {
        private const int SeatSlots = 4; // Seat 1..3; index 0 unused.
        private const float LineOfSightInterval = 0.1f;
        private const float VerbMargin = 10f;
        private const float VerbGap = 6f;

        private Canvas _canvas;
        private RectTransform _root;
        private TMP_Text _bubble;
        private RectTransform _bubbleRect;
        private RectTransform _bubbleRoot;
        private RectTransform _bubblePill;
        private float _bubbleTail;
        private Image _arrow;
        private RectTransform _arrowRect;
        private GameObject _indicator;
        private RectTransform _indicatorRect;
        private TMP_Text _verb;
        private RectTransform _verbRect;
        private RectTransform _verbText;
        private Image _verbGlyph;
        private Tween _pop;

        private readonly PlayerCharacter[] _seatCharacter = new PlayerCharacter[SeatSlots];
        private readonly byte[] _seenSeq = new byte[SeatSlots];
        private readonly float[] _nextAllowed = new float[SeatSlots];
        private readonly float[] _requestUntil = new float[SeatSlots];
        private readonly float[] _lookTime = new float[SeatSlots];

        private PlayerCharacter _bubbleCharacter;
        private float _bubbleUntil;
        private float _bubbleShownAt;
        private bool _bubbleVisible;
        private PlayerCharacter _pendingCharacter;
        private BotBark _pendingId;
        private PlayerCharacter _arrowCharacter;
        private float _arrowUntil;
        private float _nextLineOfSight;
        private bool _lineOfSight;
        private string _shownVerb;

        /// <summary>The HUD of this scene, or null before the local gnome created it.</summary>
        public static BotFeedbackHUD Instance { get; private set; }

        /// <summary>The ping wheel view (built with the HUD).</summary>
        public PingWheelView Wheel { get; private set; }

        /// <summary>
        /// Creates the HUD when it does not exist yet. Call from the local human gnome only. The HUD lives outside the scenes, like the ping
        /// markers: the local gnome spawns in the additive lobby (<see cref="BetterTogether.Networking.LobbyFlow"/>), which is unloaded after the
        /// house exit and would take the HUD, and with it the emote wheel, along.
        /// </summary>
        public static BotFeedbackHUD EnsureExists(NetworkRunner runner = null)
        {
            if (Instance != null)
                return Instance;

            var hud = new GameObject("BotFeedbackHUD").AddComponent<BotFeedbackHUD>();
            if (runner != null)
                runner.MakeDontDestroyOnLoad(hud.gameObject);
            else
                DontDestroyOnLoad(hud.gameObject);
            return hud;
        }

        /// <summary>
        /// True while <paramref name="character"/> is a bot that asks the human for help: it offers its hands or its back (replicated
        /// <see cref="PlayerCharacter.BotOffer"/>) or said a request line that is still alive. Reads state only.
        /// </summary>
        public static bool IsAskingForHelp(PlayerCharacter character)
        {
            if (character == null || !character.IsBot)
                return false;

            if (character.BotOffer != 0)
                return true;

            var seat = character.BotSeat;
            return Instance != null && seat >= 1 && seat < SeatSlots && Time.time < Instance._requestUntil[seat];
        }

        /// <summary>
        /// Creates a UI label with the theme font (LilitaOne) and the aubergine outline, centred in its parent.
        /// Shared with the wheel. Allocates: call it at build time only.
        /// </summary>
        public static TMP_Text MakeText(RectTransform parent, string name, float size, Color color, UiTheme theme)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            var text = go.AddComponent<TextMeshProUGUI>();
            text.font = theme.titleFont != null ? theme.titleFont : TMP_Settings.defaultFontAsset;
            if (theme.titleOutline != null)
                text.fontSharedMaterial = theme.titleOutline;

            text.outlineColor = theme.aubergine;
            text.outlineWidth = theme.outlineWidth;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        private static Image NewImage(string name, RectTransform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null && sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private void Awake()
        {
            Instance = this;
            Build();
            // The gnomes' mission feed lives with this HUD (same local gnome, same lifetime, hidden for the camper).
            gameObject.AddComponent<MissionFeedHUD>();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            _pop.Stop();
        }

        private void Build()
        {
            var table = BotBarkTable.Current;
            var theme = UiTheme.Safe;

            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 60;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            _root = (RectTransform)canvasObject.transform;

            // Bubble: a night pill with a small tail, anchored at the bottom centre so the tail points at the bot's head.
            var rootObject = new GameObject("BubbleRoot", typeof(RectTransform));
            _bubbleRoot = (RectTransform)rootObject.transform;
            _bubbleRoot.SetParent(_root, false);
            _bubbleRoot.anchorMin = _bubbleRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _bubbleRoot.pivot = new Vector2(0.5f, 0f);
            _bubbleTail = 10f;
            var tail = NewImage("Tail", _bubbleRoot, null, theme.night80);
            tail.rectTransform.sizeDelta = Vector2.one * 14f;
            tail.rectTransform.anchorMin = tail.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            tail.rectTransform.anchoredPosition = new Vector2(0f, _bubbleTail);
            tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var pill = NewImage("Pill", _bubbleRoot, theme.pill, theme.night80);
            _bubblePill = pill.rectTransform;
            _bubblePill.anchorMin = _bubblePill.anchorMax = new Vector2(0.5f, 0f);
            _bubblePill.pivot = new Vector2(0.5f, 0f);
            _bubblePill.anchoredPosition = new Vector2(0f, _bubbleTail);
            _bubble = MakeText(_bubblePill, "Bubble", table.bubbleFontSize, theme.cream, theme);
            _bubbleRect = _bubble.rectTransform;
            _bubbleRoot.gameObject.SetActive(false);

            var arrowObject = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
            _arrowRect = (RectTransform)arrowObject.transform;
            _arrowRect.SetParent(_root, false);
            _arrowRect.anchorMin = _arrowRect.anchorMax = _arrowRect.pivot = new Vector2(0.5f, 0.5f);
            _arrowRect.sizeDelta = Vector2.one * table.arrowSize;
            _arrow = arrowObject.GetComponent<Image>();
            _arrow.sprite = PingGlyphs.Get(PingGlyph.ArrowDown);
            _arrow.color = theme.ember;
            _arrow.raycastTarget = false;
            arrowObject.SetActive(false);

            // Request indicator: raised hand on a night disc.
            var disc = NewImage("Indicator", _root, theme.knob, theme.night80);
            disc.rectTransform.sizeDelta = Vector2.one * table.indicatorSize;
            _indicator = disc.gameObject;
            _indicatorRect = disc.rectTransform;
            var hand = NewImage("Hand", _indicatorRect, PingGlyphs.Get(PingGlyph.RaisedHand), theme.ember);
            hand.rectTransform.sizeDelta = Vector2.one * (table.indicatorSize * 0.68f);
            _indicator.SetActive(false);

            // Verb: a pill with a glyph and the word.
            var verbPill = NewImage("Verb", _root, theme.pill, theme.night80);
            _verbRect = verbPill.rectTransform;
            _verbGlyph = NewImage("Glyph", _verbRect, null, theme.cream);
            _verb = MakeText(_verbRect, "Text", table.verbFontSize, theme.cream, theme);
            _verbText = _verb.rectTransform;
            _verbRect.gameObject.SetActive(false);

            Wheel = new PingWheelView(_root, table, theme);
        }

        private void LateUpdate()
        {
            var local = PlayerCharacter.Local;
            var match = MatchManager.Instance;
            var gnome = local != null && local.Role == PlayerRole.Gnome;
            var active = gnome && match != null && match.Phase == MatchPhase.Playing;

            // The counters are followed even while the HUD is hidden, so showing it later never replays a line.
            PollBarks(active);

            // The emote wheel also opens in the lobby: the HUD root stays on for it, with nothing else shown.
            HudSupport.SetActive(_root.gameObject, active || (gnome && Wheel != null && Wheel.IsOpen));
            var camera = Camera.main;
            if (!active || camera == null)
            {
                ClearTransient();
                return;
            }

            var now = Time.time;
            UpdateBubble(camera, now);
            UpdateArrow(camera, now);
            UpdateVerb(camera, Time.unscaledDeltaTime);
        }

        // ---- Lines ----

        private void PollBarks(bool active)
        {
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character == null || !character.IsBot)
                    continue;

                int seat = character.BotSeat;
                if (seat < 1 || seat >= SeatSlots)
                    continue;

                var seq = character.BarkSeq;
                if (_seatCharacter[seat] != character)
                {
                    // First sight of this bot (late joiner, new master, a bot that came in): what it already said is not news.
                    _seatCharacter[seat] = character;
                    _seenSeq[seat] = seq;
                    _requestUntil[seat] = 0f;
                    continue;
                }

                if (seq == _seenSeq[seat])
                    continue;

                _seenSeq[seat] = seq;
                OnBark(character, seat, (BotBark)character.BarkId, active);
            }
        }

        private void OnBark(PlayerCharacter character, int seat, BotBark id, bool active)
        {
            var table = BotBarkTable.Current;
            var kind = table.Kind(id);
            var now = Time.time;
            if (kind == BotBarkKind.Request)
                _requestUntil[seat] = now + table.requestAliveSeconds;

            var text = table.Text(id);
            if (!active || text.Length == 0)
                return;

            // The answers addressed to this player also go on the marker of their ping ("Pipo: ¡Voy! 6 m"), whatever the chat option says.
            // "¡A la de tres!" and "¡Y yo!" are not addressed to anybody, so they never touch it.
            var local = PlayerCharacter.Local;
            if (BotBarkTable.IsDirectedAck(id) && local != null && character.BarkTo != 0 && character.BarkTo == (byte)local.Participant.Raw
                && local.TryGetComponent<GnomePing>(out var ping))
                ping.ReplyToLastOrder(character.DisplayName, text);

            var mode = BotChatSettings.Mode;
            if (mode == BotChatMode.Nada || (mode == BotChatMode.Poca && kind == BotBarkKind.Chatter))
                return;

            // One request on screen for the whole team: the arrow follows the last one.
            if (kind == BotBarkKind.Request)
            {
                _arrowCharacter = character;
                _arrowUntil = _requestUntil[seat];
            }

            var priority = kind == BotBarkKind.Ack;
            var busy = _bubbleCharacter != null && now < _bubbleUntil;
            if (!priority && (now < _nextAllowed[seat] || busy))
                return;

            // A second bot's answer does not cut the one being read: it waits until that one has been up for bubbleMinSeconds.
            if (busy && _bubbleCharacter != character && now - _bubbleShownAt < table.bubbleMinSeconds)
            {
                _pendingCharacter = character;
                _pendingId = id;
                return;
            }

            ShowBubble(character, seat, id);
        }

        private void ShowBubble(PlayerCharacter character, int seat, BotBark id)
        {
            var table = BotBarkTable.Current;
            var theme = UiTheme.Safe;
            var now = Time.time;
            var text = table.Text(id);
            _nextAllowed[seat] = now + table.perBotCooldown;
            _bubbleCharacter = character;
            _bubbleShownAt = now;
            _bubbleUntil = now + table.bubbleSeconds;
            _bubble.color = BotBarkTable.IsNegative(id) ? theme.rose : theme.cream;
            _bubble.SetText(text);
            var size = _bubble.GetPreferredValues(text);
            _bubbleRect.sizeDelta = size;
            _bubblePill.sizeDelta = size + Vector2.one * (table.bubbleMargin * 2f);
            _bubbleRoot.sizeDelta = _bubblePill.sizeDelta + new Vector2(0f, _bubbleTail);
            var cue = table.Sound(id);
            if (cue != null)
                cue.PlayAt(character.transform.position);

            _pop.Stop();
            _bubbleRoot.localScale = Vector3.one * 0.6f;
            _pop = Tween.Scale(_bubbleRoot, 0.6f, 1f, 0.15f, Ease.OutBack, useUnscaledTime: true);
        }

        // ---- Bubble, arrow and verb ----

        private void UpdateBubble(Camera camera, float now)
        {
            var table = BotBarkTable.Current;
            if (_pendingCharacter != null && (_bubbleCharacter == null || now >= _bubbleUntil || now - _bubbleShownAt >= table.bubbleMinSeconds))
            {
                var pending = _pendingCharacter;
                _pendingCharacter = null;
                int seat = pending.BotSeat;
                if (seat >= 1 && seat < SeatSlots)
                    ShowBubble(pending, seat, _pendingId);
            }

            var shown = false;
            if (_bubbleCharacter != null && now < _bubbleUntil)
            {
                var head = _bubbleCharacter.transform.position + Vector3.up * table.bubbleHeight;
                if (ToScreen(camera, head, out var screen, out var inFront) && inFront
                    && (head - camera.transform.position).sqrMagnitude <= table.bubbleRange * table.bubbleRange
                    && HasLineOfSight(camera, head, now, table))
                {
                    _bubbleRoot.anchoredPosition = ToCanvas(screen);
                    shown = true;
                }
            }
            else
            {
                _bubbleCharacter = null;
            }

            _bubbleVisible = shown;
            HudSupport.SetActive(_bubbleRoot.gameObject, shown);
        }

        // The arrow at the edge while the requesting bot is out of view; the hand indicator over it while it is in view but its bubble is not shown.
        private void UpdateArrow(Camera camera, float now)
        {
            var showArrow = false;
            var showIndicator = false;
            if (_arrowCharacter != null && now < _arrowUntil && BotChatSettings.Mode != BotChatMode.Nada)
            {
                var table = BotBarkTable.Current;
                var head = _arrowCharacter.transform.position + Vector3.up * table.bubbleHeight;
                var onScreen = ToScreen(camera, head, out var screen, out var inFront) && inFront;
                if (onScreen)
                {
                    if (!(_bubbleVisible && _bubbleCharacter == _arrowCharacter))
                    {
                        _indicatorRect.anchoredPosition = ToCanvas(screen);
                        showIndicator = true;
                    }
                }
                else
                {
                    var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                    var direction = new Vector2(screen.x, screen.y) - center;
                    if (!inFront)
                        direction = -direction;

                    if (direction.sqrMagnitude < 1f)
                        direction = Vector2.up;

                    var half = center - Vector2.one * (table.arrowMargin * _canvas.scaleFactor);
                    var scale = Mathf.Min(half.x / Mathf.Max(Mathf.Abs(direction.x), 0.001f), half.y / Mathf.Max(Mathf.Abs(direction.y), 0.001f));
                    _arrowRect.anchoredPosition = ToCanvas(center + direction * scale);
                    _arrowRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90f);
                    showArrow = true;
                }
            }
            else
            {
                _arrowCharacter = null;
            }

            HudSupport.SetActive(_arrow.gameObject, showArrow);
            HudSupport.SetActive(_indicator, showIndicator);
        }

        // The verb of the bot in the centre of the view for lookSeconds.
        private void UpdateVerb(Camera camera, float dt)
        {
            var table = BotBarkTable.Current;
            var camTransform = camera.transform;
            PlayerCharacter looked = null;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character == null || !character.IsBot)
                    continue;

                int seat = character.BotSeat;
                if (seat < 1 || seat >= SeatSlots)
                    continue;

                var offset = character.transform.position + Vector3.up - camTransform.position;
                var distance = offset.magnitude;
                var inView = character.JobIcon != 0 && distance > 0.5f && distance <= table.lookRange
                    && Vector3.Angle(camTransform.forward, offset) <= table.lookAngle;
                _lookTime[seat] = inView ? _lookTime[seat] + dt : 0f;
                if (looked == null && inView && _lookTime[seat] >= table.lookSeconds)
                    looked = character;
            }

            var shown = false;
            if (looked != null && !(_bubbleVisible && looked == _bubbleCharacter))
            {
                var head = looked.transform.position + Vector3.up * (table.bubbleHeight + 0.35f);
                if (ToScreen(camera, head, out var screen, out var inFront) && inFront
                    && !Physics.Linecast(camTransform.position, head, table.bubbleBlockers, QueryTriggerInteraction.Ignore))
                {
                    var verb = table.JobVerb(looked.JobIcon);
                    if (!ReferenceEquals(verb, _shownVerb))
                    {
                        _shownVerb = verb;
                        LayoutVerb(verb, looked.JobIcon, table);
                    }

                    _verbRect.anchoredPosition = ToCanvas(screen);
                    shown = verb.Length > 0;
                }
            }

            HudSupport.SetActive(_verbRect.gameObject, shown);
        }

        // Pill = margin + glyph + gap + word + margin, sized from the word. Runs when the word changes only.
        private void LayoutVerb(string verb, byte icon, BotBarkTable table)
        {
            var size = table.verbFontSize;
            _verb.SetText(verb);
            var word = _verb.GetPreferredValues(verb);
            _verbRect.sizeDelta = new Vector2(VerbMargin + size + VerbGap + word.x + VerbMargin, Mathf.Max(word.y, size) + 8f);
            _verbGlyph.rectTransform.sizeDelta = Vector2.one * size;
            _verbGlyph.rectTransform.anchorMin = _verbGlyph.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _verbGlyph.rectTransform.anchoredPosition = new Vector2(VerbMargin + size * 0.5f, 0f);
            _verbGlyph.sprite = PingGlyphs.Get(icon == 1 ? PingGlyph.Hand : icon == 2 ? PingGlyph.Eye : icon == 3 ? PingGlyph.RaisedHand : PingGlyph.ArrowDown);
            _verbText.anchorMin = Vector2.zero;
            _verbText.anchorMax = Vector2.one;
            _verbText.offsetMin = new Vector2(VerbMargin + size + VerbGap, 0f);
            _verbText.offsetMax = new Vector2(-VerbMargin, 0f);
        }

        private void ClearTransient()
        {
            _pendingCharacter = null;
            _bubbleVisible = false;
            _bubbleCharacter = null;
            _arrowCharacter = null;
            for (var i = 0; i < SeatSlots; i++)
                _lookTime[i] = 0f;
        }

        // Screen position of a world point; false when it is outside the screen rectangle (or behind the camera). Behind the camera the
        // projection is mirrored by Unity, which UpdateArrow undoes with the returned flag.
        private static bool ToScreen(Camera camera, Vector3 world, out Vector3 screen, out bool inFront)
        {
            screen = camera.WorldToScreenPoint(world);
            inFront = screen.z > 0.05f;
            return screen.x >= 0f && screen.x <= Screen.width && screen.y >= 0f && screen.y <= Screen.height;
        }

        private bool HasLineOfSight(Camera camera, Vector3 target, float now, BotBarkTable table)
        {
            if (now >= _nextLineOfSight)
            {
                _nextLineOfSight = now + LineOfSightInterval;
                _lineOfSight = !Physics.Linecast(camera.transform.position, target, table.bubbleBlockers, QueryTriggerInteraction.Ignore);
            }

            return _lineOfSight;
        }

        private Vector2 ToCanvas(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out var local);
            return local;
        }
    }
}
