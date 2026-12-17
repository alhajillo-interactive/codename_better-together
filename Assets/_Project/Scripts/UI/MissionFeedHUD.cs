using BetterTogether.Interaction;
using BetterTogether.Localization;
using BetterTogether.Match;
using BetterTogether.Player;
using BetterTogether.Repair;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// The gnomes' mission feed (Bryan, 2026-12-17: "que todos sepamos" when anyone, bot or human, does a step of a mission): small
    /// stone-and-parchment notes at the top right, under the teammates, such as "Pepe agarró la miel" or "Lola va a echar la miel al
    /// motor: ¡distraigan al campista!". The camper never sees them.
    /// Everything comes from replicated state read on this peer (the repair's honey stage, hiding place and armed traps, who holds the
    /// honey and the pine cone, the first hit), plus the throw hit RPC for who threw, so every gnome sees the same notes, a late joiner
    /// starts from what is already done (the first state seen is a baseline) and a new master changes nothing. Steps done by the local
    /// player are not repeated to them.
    /// At most <see cref="Slots"/> notes show at once, newest on top; more wait in a short queue and the oldest leaves early for them, so
    /// they never overlap. Fixed pool of slots, animated by hand (no tween, nothing allocated per frame); strings are built only when a
    /// step happens. Built by <see cref="BotFeedbackHUD"/> (the local gnome's HUD), on its own overlay canvas under the bot bubbles.
    /// </summary>
    public sealed class MissionFeedHUD : MonoBehaviour
    {
        private const int Slots = 3;
        private const int QueueSize = 6;
        private const float ShowSeconds = 4.5f;
        private const float RushedSeconds = 1.2f;   // A note leaves this soon after showing when others wait.
        private const float EnterSeconds = 0.35f;
        private const float ExitSeconds = 0.35f;
        private const float Width = 470f;
        private const float Height = 96f;
        private const float RowStep = 100f;
        private const float SlideIn = 520f;
        private const float RowFollow = 12f;       // How fast a note slides to its new row (1/s).
        private const float FramePixelsPerUnit = 5.5f; // Shrinks the board's sliced border to a note's size.
        private const float HitMemory = 3f;        // A throw hit names the thrower of a first hit seen within this many seconds.
        private const float CarryRepeat = 12f;     // At most one "is taking X" note per item in this many seconds.
        private const float StealWait = 0.6f;      // How long a steal waits for the thief's hold to replicate, to name them.

        private enum SlotState : byte { Free, In, Out }

        private Canvas _canvas;
        private RectTransform _root;
        private readonly RectTransform[] _slot = new RectTransform[Slots];
        private readonly CanvasGroup[] _group = new CanvasGroup[Slots];
        private readonly TMP_Text[] _text = new TMP_Text[Slots];
        private readonly SlotState[] _state = new SlotState[Slots];
        private readonly float[] _since = new float[Slots];
        private readonly float[] _until = new float[Slots];
        private readonly float[] _row = new float[Slots];
        private readonly int[] _order = new int[Slots]; // Slot indices, newest first; -1 = empty.
        private readonly string[] _queue = new string[QueueSize];
        private int _queueHead;
        private int _queueCount;
        private string _nameHex;
        private string _urgentHex;

        // What was seen of the repair (baseline first).
        private CarRepair _repair;
        private bool _primed;
        private HoneyStage _honeyStage;
        private bool _honeyStashed;
        private bool _honeyArmed;
        private bool _coneArmed;
        private bool _camperHit;
        private PlayerCharacter _honeyGnome;      // The gnome holding the honey now (null if none).
        private PlayerCharacter _lastHoneyGnome;  // The last gnome who held it (who poured it, who hid it).
        private PlayerInteractor _honeyHolder;    // Last holder seen, to look the character up only on a change.
        private PlayerCharacter _coneGnome;
        private PlayerCharacter _lastConeGnome;
        private PlayerInteractor _coneHolder;
        private float _honeyEngineSaidAt = -100f;
        private float _coneSaidAt = -100f;
        private float _stealSeenAt = -1f;
        private PlayerInteractor _hitThrower;
        private float _hitAt = -100f;

        private void Awake()
        {
            for (var i = 0; i < Slots; i++)
                _order[i] = -1;
            Build();
            Carryable.ThrowHitSeen += OnThrowHit;
        }

        private void OnDestroy() => Carryable.ThrowHitSeen -= OnThrowHit;

        // Every peer, from the throw hit RPC: remember who last hit the camper (a gnome hit does not count).
        private void OnThrowHit(PlayerInteractor thrower, bool gnomeVictim)
        {
            if (gnomeVictim)
                return;

            _hitThrower = thrower;
            _hitAt = Time.unscaledTime;
        }

        private void Build()
        {
            var theme = UiTheme.Safe;
            _nameHex = UiTheme.Hex(theme.leafDark);
            _urgentHex = UiTheme.Hex(theme.hatDark);

            var canvasObject = new GameObject("MissionFeedCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 55; // Under the bot bubbles (60), over the match HUD.
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Top right, under the teammates' row.
            var rootObject = new GameObject("Feed", typeof(RectTransform));
            _root = (RectTransform)rootObject.transform;
            _root.SetParent(canvasObject.transform, false);
            _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(1f, 1f);
            _root.anchoredPosition = new Vector2(-36f, -165f);
            _root.sizeDelta = new Vector2(Width, RowStep * Slots);

            var board = Resources.Load<Sprite>("TableroMisiones");
            for (var i = 0; i < Slots; i++)
            {
                var slotObject = new GameObject("Aviso" + i, typeof(RectTransform), typeof(CanvasGroup));
                var slot = (RectTransform)slotObject.transform;
                slot.SetParent(_root, false);
                slot.anchorMin = slot.anchorMax = slot.pivot = new Vector2(1f, 1f);
                slot.sizeDelta = new Vector2(Width, Height);
                _slot[i] = slot;
                _group[i] = slotObject.GetComponent<CanvasGroup>();
                _group[i].blocksRaycasts = false;
                _group[i].interactable = false;

                var frame = new GameObject("Marco", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                var frameRect = frame.rectTransform;
                frameRect.SetParent(slot, false);
                frameRect.anchorMin = Vector2.zero;
                frameRect.anchorMax = Vector2.one;
                frameRect.offsetMin = frameRect.offsetMax = Vector2.zero;
                frame.sprite = board != null ? board : theme.panel;
                frame.type = frame.sprite != null && frame.sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                frame.pixelsPerUnitMultiplier = board != null ? FramePixelsPerUnit : 1f;
                frame.color = board != null || theme.panel != null ? Color.white : theme.paper;
                frame.raycastTarget = false;

                var textObject = new GameObject("Texto", typeof(RectTransform));
                var textRect = (RectTransform)textObject.transform;
                textRect.SetParent(slot, false);
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                // Inside the parchment: the board's stone is thicker at the right and the bottom.
                textRect.offsetMin = new Vector2(34f, 26f);
                textRect.offsetMax = new Vector2(-58f, -22f);
                var text = textObject.AddComponent<TextMeshProUGUI>();
                text.font = theme.bodyFont != null ? theme.bodyFont : theme.titleFont != null ? theme.titleFont : TMP_Settings.defaultFontAsset;
                text.color = theme.ink;
                text.enableAutoSizing = true;
                text.fontSizeMin = 18f;
                text.fontSizeMax = 24f;
                text.alignment = TextAlignmentOptions.MidlineLeft;
                text.textWrappingMode = TextWrappingModes.Normal;
                text.overflowMode = TextOverflowModes.Ellipsis;
                text.richText = true;
                text.raycastTarget = false;
                _text[i] = text;

                slotObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            var local = PlayerCharacter.Local;
            var match = MatchManager.Instance;
            var active = local != null && local.Role == PlayerRole.Gnome && match != null && match.Phase == MatchPhase.Playing;
            var repair = CarRepair.Current;
            if (!active || repair == null || !repair.IsReady)
            {
                // Outside a match (or for the camper): nothing shows, and the next match starts from a fresh baseline.
                if (_queueCount > 0 || AnyShown())
                    ClearAll();
                _primed = false;
                return;
            }

            if (repair != _repair)
            {
                _repair = repair;
                _primed = false;
            }

            var now = Time.unscaledTime;
            Watch(repair, now);
            Animate(now, Time.unscaledDeltaTime);
        }

        #region Steps

        private void Watch(CarRepair repair, float now)
        {
            var honey = repair.GetIngredient(TrapKind.Honey);
            var cone = repair.GetIngredient(TrapKind.Cone);
            TrackHolder(honey, ref _honeyHolder, ref _honeyGnome, ref _lastHoneyGnome);
            TrackHolder(cone, ref _coneHolder, ref _coneGnome, ref _lastConeGnome);

            var stage = repair.HoneyState;
            var stashed = repair.HoneyStashed;
            var honeyArmed = repair.IsArmed(TrapKind.Honey);
            var coneArmed = repair.IsArmed(TrapKind.Cone);
            var camperHit = repair.CamperHit;
            if (!_primed)
            {
                _primed = true;
                _honeyStage = stage;
                _honeyStashed = stashed;
                _honeyArmed = honeyArmed;
                _coneArmed = coneArmed;
                _camperHit = camperHit;
                _stealSeenAt = -1f;
                return;
            }

            // The first mission: somebody hit the camper with a throw.
            if (camperHit && !_camperHit)
            {
                var thrower = now - _hitAt <= HitMemory && _hitThrower != null ? CharacterOf(_hitThrower) : null;
                Announce(thrower, "aviso.golpe_campista", "aviso.golpe_campista_alguien");
            }

            // The honey heist: stolen from him (again, if he took it back), hidden, taken back by him, eaten.
            if (stage != _honeyStage)
            {
                if (stage == HoneyStage.Taken && (_honeyStage == HoneyStage.OnTable || _honeyStage == HoneyStage.Carried) && !honeyArmed)
                    _stealSeenAt = now;
                else if (stage == HoneyStage.Carried && _honeyStage == HoneyStage.Taken)
                    Push(Loc.T("aviso.miel_recuperada"));
                else if (stage == HoneyStage.Eaten)
                    Push(Loc.T("aviso.miel_comida"));
            }

            // The steal waits a moment for the thief's hold to replicate, to name them.
            if (_stealSeenAt >= 0f && (_honeyGnome != null || now - _stealSeenAt > StealWait || stage != HoneyStage.Taken))
            {
                _stealSeenAt = -1f;
                if (stage == HoneyStage.Taken)
                    Announce(_honeyGnome, "aviso.miel_robada", "aviso.miel_robada_alguien");
            }

            if (stashed && !_honeyStashed)
                Announce(_lastHoneyGnome, "aviso.miel_escondida", "aviso.miel_escondida_alguien");

            // A gnome walks the honey to the engine while it waits for it: everyone else, keep him busy.
            if (_honeyGnome != null && !honeyArmed && repair.EngineReadyForHoney && repair.HoneyActOn && now - _honeyEngineSaidAt > CarryRepeat)
            {
                _honeyEngineSaidAt = now;
                if (!_honeyGnome.IsLocalHuman)
                    Push(Loc.T("aviso.miel_al_motor", Name(_honeyGnome), _urgentHex));
            }

            if (honeyArmed && !_honeyArmed)
                Announce(_lastHoneyGnome, "aviso.miel_en_motor", "aviso.miel_en_motor_alguien");

            if (_coneGnome != null && !coneArmed && repair.ConeActAhead && now - _coneSaidAt > CarryRepeat)
            {
                _coneSaidAt = now;
                if (!_coneGnome.IsLocalHuman)
                    Push(Loc.T("aviso.pina_lleva", Name(_coneGnome)));
            }

            if (coneArmed && !_coneArmed)
                Announce(_lastConeGnome, "aviso.pina_puesta", "aviso.pina_puesta_alguien");

            _honeyStage = stage;
            _honeyStashed = stashed;
            _honeyArmed = honeyArmed;
            _coneArmed = coneArmed;
            _camperHit = camperHit;
        }

        // Follows who holds an item; the character is looked up only when the holder changes.
        private static void TrackHolder(Carryable item, ref PlayerInteractor holder, ref PlayerCharacter gnome, ref PlayerCharacter lastGnome)
        {
            var now = item != null ? item.FirstHolder : null;
            if (now == holder)
                return;

            holder = now;
            gnome = now != null ? CharacterOf(now) : null;
            if (gnome != null && gnome.Role != PlayerRole.Gnome)
                gnome = null;
            if (gnome != null)
                lastGnome = gnome;
        }

        private static PlayerCharacter CharacterOf(Component component) =>
            component != null && component.TryGetComponent<PlayerCharacter>(out var character) ? character : null;

        // A step by a named gnome (not repeated to the gnome who did it), or by somebody unknown.
        private void Announce(PlayerCharacter actor, string named, string anonymous)
        {
            if (actor != null && actor.IsLocalHuman)
                return;

            Push(actor != null ? Loc.T(named, Name(actor)) : Loc.T(anonymous));
        }

        // The gnome's name in green, safe from rich text tags. Allocates: only when a step happens.
        private string Name(PlayerCharacter character)
        {
            var name = character.DisplayName;
            if (name.IndexOf('<') >= 0)
                name = name.Replace('<', '‹');
            return "<color=" + _nameHex + ">" + name + "</color>";
        }

        #endregion

        #region Notes

        private void Push(string line)
        {
            if (string.IsNullOrEmpty(line))
                return;

            if (_queueCount == QueueSize)
            {
                // Full: the oldest waiting note gives way.
                _queueHead = (_queueHead + 1) % QueueSize;
                _queueCount--;
            }

            _queue[(_queueHead + _queueCount) % QueueSize] = line;
            _queueCount++;
        }

        private void Animate(float now, float dt)
        {
            // Notes that are done leave their row.
            for (var i = 0; i < Slots; i++)
            {
                if (_state[i] == SlotState.In && now >= _until[i])
                {
                    _state[i] = SlotState.Out;
                    _since[i] = now;
                }
                else if (_state[i] == SlotState.Out && now - _since[i] >= ExitSeconds)
                {
                    _state[i] = SlotState.Free;
                    _slot[i].gameObject.SetActive(false);
                    RemoveFromOrder(i);
                }
            }

            // Waiting notes: into a free slot, or the oldest shown note is hurried along for them.
            if (_queueCount > 0)
            {
                var free = FreeSlot();
                if (free >= 0)
                {
                    Show(free, _queue[_queueHead], now);
                    _queue[_queueHead] = null;
                    _queueHead = (_queueHead + 1) % QueueSize;
                    _queueCount--;
                }
                else
                {
                    var oldest = _order[Slots - 1];
                    if (oldest >= 0 && _state[oldest] == SlotState.In)
                        _until[oldest] = Mathf.Min(_until[oldest], Mathf.Max(now, _since[oldest] + RushedSeconds));
                }
            }

            // Slide in from the right with a little overshoot, settle into the row, fade out.
            var follow = 1f - Mathf.Exp(-RowFollow * dt);
            for (var rank = 0; rank < Slots; rank++)
            {
                var i = _order[rank];
                if (i < 0)
                    continue;

                _row[i] = Mathf.Lerp(_row[i], -rank * RowStep, follow);
                float x;
                float alpha;
                if (_state[i] == SlotState.In)
                {
                    var t = Mathf.Clamp01((now - _since[i]) / EnterSeconds);
                    x = SlideIn * (1f - BackOut(t));
                    alpha = Mathf.Clamp01(t * 2.5f);
                }
                else
                {
                    var t = Mathf.Clamp01((now - _since[i]) / ExitSeconds);
                    x = SlideIn * 0.25f * t * t;
                    alpha = 1f - t;
                }

                _slot[i].anchoredPosition = new Vector2(x, _row[i]);
                _group[i].alpha = alpha;
            }
        }

        private void Show(int slot, string line, float now)
        {
            _text[slot].text = line;
            _state[slot] = SlotState.In;
            _since[slot] = now;
            _until[slot] = now + ShowSeconds;
            _row[slot] = 0f;
            _group[slot].alpha = 0f;
            _slot[slot].anchoredPosition = new Vector2(SlideIn, 0f);
            _slot[slot].gameObject.SetActive(true);
            _slot[slot].SetAsLastSibling();

            // Newest on top: the others move down a row.
            for (var k = Slots - 1; k > 0; k--)
                _order[k] = _order[k - 1];
            _order[0] = slot;
        }

        private int FreeSlot()
        {
            for (var i = 0; i < Slots; i++)
            {
                if (_state[i] == SlotState.Free)
                    return i;
            }

            return -1;
        }

        private void RemoveFromOrder(int slot)
        {
            var write = 0;
            for (var read = 0; read < Slots; read++)
            {
                if (_order[read] != slot)
                    _order[write++] = _order[read];
            }

            for (; write < Slots; write++)
                _order[write] = -1;
        }

        private bool AnyShown()
        {
            for (var i = 0; i < Slots; i++)
            {
                if (_state[i] != SlotState.Free)
                    return true;
            }

            return false;
        }

        private void ClearAll()
        {
            for (var i = 0; i < Slots; i++)
            {
                _state[i] = SlotState.Free;
                _order[i] = -1;
                _slot[i].gameObject.SetActive(false);
            }

            for (var i = 0; i < QueueSize; i++)
                _queue[i] = null;
            _queueHead = 0;
            _queueCount = 0;
        }

        // Ease out with a small overshoot (as PrimeTween's BackOut).
        private static float BackOut(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            var u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        #endregion
    }
}
