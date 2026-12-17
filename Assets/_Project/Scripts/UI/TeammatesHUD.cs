using System.Collections.Generic;
using BetterTogether.Bot;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.Player;
using BetterTogether.Voice;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// Teammate grid (gnome only): an icon per teammate that tells at a glance whether it is free,
    /// frozen, carried or caged, plus its name. Purely presentation: everything is derived from replicated state
    /// (<see cref="Petrifiable"/>, <see cref="GnomeCapture"/>), so a late joiner sees the current state and no old pulses.
    /// Slots keep their teammate for the whole match unless someone joins or leaves.
    /// </summary>
    public class TeammatesHUD : MonoBehaviour
    {
        private const float NameRefreshInterval = 0.5f;
        private const float NameRefreshWindow = 5f;

        private enum State : byte
        {
            Free,
            Stone,
            Carried,
            Caged,
        }

        private sealed class Mate
        {
            public ParticipantId Participant;
            public Petrifiable Gnome;
            public GnomeCapture Capture;
            public PlayerCharacter Character;
            public PlayerVoice Voice;
            public string Name;
            public float NameUntil;
            public float NextNameRead;
        }

        private sealed class Slot
        {
            public RectTransform Root;
            public Image Icon;
            public Sprite GnomeIcon;
            public RectTransform IconRect;
            public TMP_Text Name;
            public CanvasGroup Group;
            public Mate Mate;
            public bool HasShown;
            public State ShownState;
            public float ShownAngle;
            public Tween Pulse;
            // Raised hand of a bot that asks for help (B2.5), a child of the icon built at run time.
            public GameObject Badge;
            public bool BadgeShown;
        }

        [Header("Slots")]
        [Tooltip("Reusable teammate slot prefab. Its Icon and NameBG/Name fill the grid on this object.")]
        [SerializeField] private RectTransform _slotPrefab;
        [Tooltip("The fixed slots (root of each: icon + name).")]
        [SerializeField] private RectTransform[] _slotRoots;
        [Tooltip("Icon image of each slot, same order as the slot roots.")]
        [SerializeField] private Image[] _icons;
        [Tooltip("Name label of each slot, same order as the slot roots.")]
        [SerializeField] private TMP_Text[] _names;

        [Header("Voice")]
        [SerializeField, Range(0f, 1f)] private float _idleAlpha = 0.6f;
        [SerializeField, Range(0f, 1f)] private float _talkingAlpha = 1f;

        [Header("Feel")]
        [Tooltip("Opacity of the icon of a free teammate.")]
        [Range(0f, 1f)] [SerializeField] private float _freeAlpha = 0.8f;
        [Tooltip("Sway of the icon of a carried teammate, in degrees either side.")]
        [SerializeField] private float _swayDegrees = 6f;
        [Tooltip("Sway speed of a carried teammate, in radians per second.")]
        [SerializeField] private float _swaySpeed = 6f;
        [Tooltip("Scale the icon starts at when a teammate gets frozen, carried or caged (it settles at 1).")]
        [SerializeField] private float _pulseScale = 1.3f;
        [Tooltip("Seconds the pulse takes.")]
        [SerializeField] private float _pulseSeconds = 0.2f;

        private readonly Dictionary<ParticipantId, Mate> _mates = new();
        private readonly List<Slot> _slots = new();

        private static UiTheme Theme => UiTheme.Safe;

        private void Awake()
        {
            if (_slotPrefab != null)
            {
                var icon = _slotPrefab.Find("Icon")?.GetComponent<Image>();
                var nameLabel = _slotPrefab.Find("NameBG/Name")?.GetComponent<TMP_Text>();
                if (icon == null || nameLabel == null)
                {
                    Debug.LogError("[TeammatesHUD] The slot prefab needs Icon (Image) and NameBG/Name (TMP_Text).", this);
                    enabled = false;
                }
                return;
            }

            // Existing HUDs can keep their authored slots until they adopt the shared prefab.
            var count = _slotRoots != null ? _slotRoots.Length : 0;
            if (count == 0 || _icons == null || _icons.Length < count || _names == null || _names.Length < count)
            {
                Debug.LogError("[TeammatesHUD] Assign the teammate slot prefab or the existing slot references.", this);
                enabled = false;
                return;
            }

            for (var i = 0; i < count; i++)
            {
                if (_slotRoots[i] != null && _icons[i] != null && _names[i] != null)
                    AddSlot(_slotRoots[i], _icons[i], _names[i]);
            }
        }

        private Slot AddSlot(RectTransform root, Image icon, TMP_Text nameLabel)
        {
            var group = root.GetComponent<CanvasGroup>();
            if (group == null) group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = _idleAlpha;
            group.interactable = false;
            group.blocksRaycasts = false;
            var slot = new Slot
            {
                Root = root,
                Icon = icon,
                GnomeIcon = icon.sprite,
                IconRect = icon.rectTransform,
                Name = nameLabel,
                Group = group,
                Badge = BuildBadge(icon.rectTransform),
            };
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            nameLabel.raycastTarget = false;
            _slots.Add(slot);
            SetSlotActive(slot, false);
            return slot;
        }

        private void OnDisable()
        {
            for (var i = 0; i < _slots.Count; i++)
                _slots[i].Pulse.Stop();
        }

        private void LateUpdate()
        {
            if (!ShouldShow())
            {
                ReleaseAll();
                return;
            }

            DropGoneMates();
            AssignNewMates();

            for (var i = 0; i < _slots.Count; i++)
                Refresh(_slots[i]);
        }

        // Only a gnome in a running match sees the row.
        private static bool ShouldShow()
        {
            var local = Petrifiable.Local;
            if (local == null || !local.IsAvailable)
                return false;

            var match = MatchManager.Instance;
            return match != null && match.Phase == MatchPhase.Playing;
        }

        private void ReleaseAll()
        {
            for (var i = 0; i < _slots.Count; i++)
                ClearSlot(_slots[i]);

            if (_mates.Count > 0)
                _mates.Clear();
        }

        // A slot whose gnome left (or is no longer available) is freed; the others keep their place.
        private void DropGoneMates()
        {
            for (var i = 0; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                var mate = slot.Mate;
                if (mate == null)
                    continue;

                if (mate.Gnome != null && mate.Gnome.IsAvailable && IsListed(mate.Gnome))
                    continue;

                // A relief (respawn) replaces the Petrifiable but not the participant: the slot follows the participant.
                var replacement = FindGnome(mate.Participant);
                if (replacement != null)
                {
                    Rebind(mate, replacement);
                    continue;
                }

                _mates.Remove(mate.Participant);

                ClearSlot(slot);
            }
        }

        private static void ClearSlot(Slot slot)
        {
            slot.Pulse.Stop();
            slot.Mate = null;
            slot.HasShown = false;
            SetSlotActive(slot, false);
        }

        private static bool IsListed(Petrifiable gnome)
        {
            var all = Petrifiable.All;
            for (var i = 0; i < all.Count; i++)
            {
                if (all[i] == gnome)
                    return true;
            }

            return false;
        }

        private static ParticipantId ParticipantOf(Petrifiable gnome) =>
            gnome != null && gnome.TryGetComponent<PlayerCharacter>(out var character) ? character.Participant : ParticipantId.None;

        // The available teammate (never the local gnome) of this participant, or null.
        private static Petrifiable FindGnome(ParticipantId id)
        {
            var local = Petrifiable.Local;
            var all = Petrifiable.All;
            for (var i = 0; i < all.Count; i++)
            {
                var gnome = all[i];
                if (gnome != null && gnome != local && gnome.IsAvailable && ParticipantOf(gnome) == id)
                    return gnome;
            }

            return null;
        }

        private static void Rebind(Mate mate, Petrifiable gnome)
        {
            gnome.TryGetComponent<GnomeCapture>(out var capture);
            gnome.TryGetComponent<PlayerCharacter>(out var character);
            gnome.TryGetComponent<PlayerVoice>(out var voice);
            mate.Gnome = gnome;
            mate.Capture = capture;
            mate.Character = character;
            mate.Voice = voice;
        }

        // A participant that has no slot takes the first free one, lowest participant first so the order is the same on
        // every peer (the set only changes when someone joins or leaves; a relief keeps its slot, see DropGoneMates).
        private void AssignNewMates()
        {
            var local = Petrifiable.Local;
            var all = Petrifiable.All;
            while (true)
            {
                Petrifiable gnome = null;
                var id = ParticipantId.None;
                for (var i = 0; i < all.Count; i++)
                {
                    var candidate = all[i];
                    if (candidate == null || candidate == local || !candidate.IsAvailable)
                        continue;

                    var candidateId = ParticipantOf(candidate);
                    if (!candidateId.IsValid || _mates.ContainsKey(candidateId))
                        continue;

                    if (gnome == null || candidateId.CompareTo(id) < 0)
                    {
                        gnome = candidate;
                        id = candidateId;
                    }
                }

                if (gnome == null)
                    return;

                var slot = FreeSlot();
                if (slot == null)
                    return;

                gnome.TryGetComponent<GnomeCapture>(out var capture);
                gnome.TryGetComponent<PlayerCharacter>(out var character);
                gnome.TryGetComponent<PlayerVoice>(out var voice);
                var mate = new Mate
                {
                    Participant = id,
                    Gnome = gnome,
                    Capture = capture,
                    Character = character,
                    Voice = voice,
                    NameUntil = Time.unscaledTime + NameRefreshWindow,
                    NextNameRead = Time.unscaledTime + NameRefreshInterval,
                };

                mate.Name = NameOf(mate);
                _mates.Add(id, mate);
                slot.Mate = mate;
                slot.HasShown = false; // first sight: sets the state without a pulse (a late joiner sees no old pulses)
                if (slot.Name != null)
                    slot.Name.SetText(mate.Name);

                SetSlotActive(slot, true);
            }
        }

        private Slot FreeSlot()
        {
            for (var i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Mate == null)
                    return _slots[i];
            }

            if (_slotPrefab == null) return null;
            var root = Instantiate(_slotPrefab, transform, false);
            root.name = _slotPrefab.name + " " + (_slots.Count + 1);
            return AddSlot(root, root.Find("Icon").GetComponent<Image>(), root.Find("NameBG/Name").GetComponent<TMP_Text>());
        }

        private static State StateOf(Mate mate)
        {
            var capture = mate.Capture;
            if (capture != null)
            {
                if (capture.IsCaged)
                    return State.Caged;

                if (capture.IsCarried)
                    return State.Carried;
            }

            return mate.Gnome.IsStone ? State.Stone : State.Free;
        }

        private static string NameOf(Mate mate) => mate.Character != null ? mate.Character.DisplayName : mate.Participant.IsBot ? "Gnomo" : "Jugador";

        private void Refresh(Slot slot)
        {
            var mate = slot.Mate;
            if (mate == null)
                return;

            var voice = mate.Voice;
            var talking = voice != null && voice.Object != null && voice.Object.IsValid && voice.IsTalking;
            var alpha = talking ? _talkingAlpha : _idleAlpha;
            if (!Mathf.Approximately(slot.Group.alpha, alpha)) slot.Group.alpha = alpha;

            // The name can arrive after the gnome spawns: it is read again for a few seconds, and written only if it changed.
            var now = Time.unscaledTime;
            if (slot.Name != null && now < mate.NameUntil && now >= mate.NextNameRead)
            {
                mate.NextNameRead = now + NameRefreshInterval;
                var text = NameOf(mate);
                if (text != mate.Name)
                {
                    mate.Name = text;
                    slot.Name.SetText(text);
                }
            }

            var state = StateOf(mate);

            // A bot that asks for help shows a raised hand, but never over a worse state: caged > carried > stone > request.
            var asking = state == State.Free && BotFeedbackHUD.IsAskingForHelp(mate.Character);
            if (asking != slot.BadgeShown)
            {
                slot.BadgeShown = asking;
                slot.Badge.SetActive(asking);
            }

            if (!slot.HasShown || state != slot.ShownState)
            {
                var pulse = slot.HasShown && state != State.Free;
                slot.HasShown = true;
                slot.ShownState = state;
                ApplyLook(slot, state);
                if (pulse)
                    PlayPulse(slot);
            }

            // Carried teammates sway a little; the others sit straight.
            var angle = state == State.Carried ? Mathf.Sin(now * _swaySpeed) * _swayDegrees : 0f;
            if (!Mathf.Approximately(angle, slot.ShownAngle))
            {
                slot.ShownAngle = angle;
                slot.IconRect.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        private void ApplyLook(Slot slot, State state)
        {
            var theme = Theme;
            var sprite = state == State.Caged ? theme.Icon(UiIcon.Cage)
                : slot.GnomeIcon != null ? slot.GnomeIcon : theme.Icon(UiIcon.Gnome);
            slot.Icon.sprite = sprite;
            slot.Icon.enabled = sprite != null;

            Color tint;
            switch (state)
            {
                case State.Caged:
                    tint = Color.white; // ui-color-ok: white is the untinted multiplier of a sprite, not a themed colour
                    break;
                case State.Carried:
                case State.Stone:
                    tint = theme.plaster;
                    break;
                default:
                    tint = UiTheme.WithAlpha(Color.white, _freeAlpha); // ui-color-ok: white is the untinted multiplier of a sprite, not a themed colour
                    break;
            }

            slot.Icon.color = tint;
        }

        private void PlayPulse(Slot slot)
        {
            slot.Pulse.Stop();
            slot.Pulse = Tween.Scale(slot.IconRect, _pulseScale, 1f, _pulseSeconds, Ease.OutQuad, useUnscaledTime: true);
        }

        // The raised-hand badge sits on the top-right corner of the icon, 24 px (BotBarkTable.badgeSize), tinted ember.
        private static GameObject BuildBadge(RectTransform icon)
        {
            var go = new GameObject("HelpBadge", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(icon, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.one * BotBarkTable.Current.badgeSize;
            var image = go.GetComponent<Image>();
            image.sprite = PingGlyphs.Get(PingGlyph.RaisedHand);
            image.color = Theme.ember;
            image.raycastTarget = false;
            go.SetActive(false);
            return go;
        }

        private static void SetSlotActive(Slot slot, bool active)
        {
            if (slot.Root != null && slot.Root.gameObject.activeSelf != active)
                slot.Root.gameObject.SetActive(active);

            if (!active)
            {
                slot.BadgeShown = false;
                if (slot.Badge != null)
                    slot.Badge.SetActive(false);

                slot.IconRect.localScale = Vector3.one;
                slot.IconRect.localRotation = Quaternion.identity;
                slot.ShownAngle = 0f;
            }
        }
    }
}
