using BetterTogether.Bot;
using BetterTogether.Localization;
using BetterTogether.Player;
using BetterTogether.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.Repair
{
    /// <summary>
    /// A compass strip at the top centre of the repair HUD (Bryan, 2026-12-17: "una brújula nos ayude a ver dónde hay cosas importantes"):
    /// a slate pill in the Figma's art line where the current mission (the big orange marker, the same target as the board, the arrow and
    /// the beacon) and the match's key places slide left and right as the camera turns: the car, the engine, and for the gnomes the
    /// camper and the trap ingredients that are worth fetching now. The four cardinal letters give the turn a reference. A place behind
    /// the camera waits dimmed at the edge it is nearer to. Read from replicated state every frame; fixed pool of markers, texts set only
    /// when they change, nothing allocates per frame.
    /// </summary>
    public sealed partial class RepairHUD
    {
        private const int CompassSlots = 7;
        private const int CompassObjective = 0;
        private const float CompassHalfAngle = 90f;  // Degrees from the camera's forward to either end of the strip.
        private const float CompassSameSpot = 2f;    // A key place this close to the mission's target is the mission's marker.

        [Header("Compass")]
        [Tooltip("Show the compass strip at the top centre.")]
        [SerializeField] private bool _compass = true;
        [Tooltip("Width of the compass strip (px at 1080p).")]
        [SerializeField, Min(200f)] private float _compassWidth = 560f;
        [Tooltip("Colour of the camper's marker on the gnomes' compass.")]
        [SerializeField] private Color _compassCamperColor = new Color32(0xE8, 0x3B, 0x2E, 0xFF);

        private struct CompassMark
        {
            public RectTransform Root;
            public Image Icon;
            public TMP_Text Label;
            public string LastLabel;
            public float LastAlpha;
            public Color LastColor;
            public bool On;
        }

        private RectTransform _compassBar;
        private CompassMark[] _compassMarks;
        private RectTransform[] _compassLetters;
        private TMP_Text[] _compassLetterTexts;
        private Language _compassLanguage = (Language)255;
        private float _compassHalf;

        // Per frame: what each slot shows (reused, no allocation).
        private readonly Vector3[] _compassAt = new Vector3[CompassSlots];
        private readonly string[] _compassLabel = new string[CompassSlots];
        private readonly bool[] _compassWanted = new bool[CompassSlots];
        private readonly Color[] _compassColor = new Color[CompassSlots];
        private Color _compassCream;

        private static readonly Vector3[] CardinalDirections = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
        private static readonly string[] CardinalKeys = { "brujula.norte", "brujula.este", "brujula.sur", "brujula.oeste" };

        private void UpdateCompass(CarRepair repair, bool camper, Objective now, Vector3 from)
        {
            if (_compassBar == null)
                return;

            var camera = Camera.main;
            var on = _compass && camera != null;
            if (_compassBar.gameObject.activeSelf != on)
                _compassBar.gameObject.SetActive(on);
            if (!on)
                return;

            var forward = camera.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = camera.transform.up;
            forward.y = 0f;

            UpdateCardinals(forward);
            FillCompass(repair, camper, now);

            for (var i = 0; i < CompassSlots; i++)
            {
                ref var mark = ref _compassMarks[i];
                var wanted = _compassWanted[i];
                if (mark.On != wanted)
                {
                    mark.On = wanted;
                    mark.Root.gameObject.SetActive(wanted);
                }
                if (!wanted)
                    continue;

                var direction = _compassAt[i] - from;
                direction.y = 0f;
                var angle = direction.sqrMagnitude > 0.01f ? Vector3.SignedAngle(forward, direction, Vector3.up) : 0f;
                var behind = Mathf.Abs(angle) > CompassHalfAngle;
                mark.Root.anchoredPosition = new Vector2(Mathf.Clamp(angle / CompassHalfAngle, -1f, 1f) * _compassHalf, 0f);

                var alpha = behind ? 0.5f : 1f;
                var color = _compassColor[i];
                if (!Mathf.Approximately(alpha, mark.LastAlpha) || color != mark.LastColor)
                {
                    mark.LastAlpha = alpha;
                    mark.LastColor = color;
                    color.a *= alpha;
                    mark.Icon.color = color;
                    if (i != CompassObjective)
                        mark.Label.color = color;
                    mark.Label.alpha = alpha;
                }

                var label = _compassLabel[i];
                if (!ReferenceEquals(label, mark.LastLabel))
                {
                    mark.LastLabel = label;
                    mark.Label.SetText(label ?? string.Empty);
                }
            }
        }

        // The places of this frame, in slot order: the mission, then the key places that are not the mission's own target.
        private void FillCompass(CarRepair repair, bool camper, Objective now)
        {
            for (var i = 0; i < CompassSlots; i++)
                _compassWanted[i] = false;

            if (now.HasTarget)
                SetCompass(CompassObjective, now.Target, now.Label, _beaconColor);

            var slot = CompassObjective + 1;
            var honeyMission = now.Row == RowHoney || now.Row == RowHoneySteal;
            var coneMission = now.Row == RowCone;
            if (repair.Door != null && repair.Step < RepairStep.Gone && (camper || coneMission || now.Row == RowHorn))
                slot = AddCompass(slot, repair.Door.Position, Loc.T("objetivo.f_carro"), _compassCream, now);
            if (repair.EngineItem != null && repair.Step < RepairStep.Gone && (camper || honeyMission))
                slot = AddCompass(slot, EnginePosition(repair), Loc.T("objetivo.f_motor"), _compassCream, now);

            if (camper)
                return;

            var them = CamperTransform();
            if (them != null && honeyMission)
                slot = AddCompass(slot, them.position, Loc.T("objetivo.f_campista"), _compassCamperColor, now);
            // The gnomes' hiding place for his honey, while the honey act is on.
            if (honeyMission && repair.HasHoneySafe && repair.HoneyActOn)
                slot = AddCompass(slot, repair.HoneySafePoint, Loc.T("objetivo.f_escondite"), _compassCream, now);
            for (var trap = TrapKind.Honey; trap <= TrapKind.Cone && slot < CompassSlots; trap++)
            {
                if (trap == TrapKind.Honey ? !honeyMission : !coneMission) continue;
                var ingredient = repair.GetIngredient(trap);
                if (ingredient != null && WorthFetching(repair, trap) && repair.IngredientFree(trap) && !ingredient.IsHeld)
                    slot = AddCompass(slot, ingredient.transform.position,
                        Loc.T(trap == TrapKind.Honey ? "objetivo.f_miel" : "objetivo.f_pina"), _compassCream, now);
            }
        }

        private int AddCompass(int slot, Vector3 at, string label, Color color, Objective now)
        {
            if (slot >= CompassSlots)
                return slot;
            if (now.HasTarget && Flat(at - now.Target).sqrMagnitude < CompassSameSpot * CompassSameSpot)
                return slot;
            SetCompass(slot, at, label, color);
            return slot + 1;
        }

        private void SetCompass(int slot, Vector3 at, string label, Color color)
        {
            _compassWanted[slot] = true;
            _compassColor[slot] = color;
            _compassAt[slot] = at;
            _compassLabel[slot] = label;
        }

        // The camper, for the gnomes' compass: the bot when there is one, else the human camper's character (a short list, read in place).
        private static Transform CamperTransform()
        {
            var bot = CampistaBot.Instance;
            if (bot != null && bot.isActiveAndEnabled)
                return bot.transform;

            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].Role == PlayerRole.Camper)
                    return all[i].transform;
            }

            return null;
        }

        private void UpdateCardinals(Vector3 forward)
        {
            var language = Loc.Current;
            var relabel = language != _compassLanguage;
            _compassLanguage = language;
            for (var i = 0; i < CardinalDirections.Length; i++)
            {
                if (relabel)
                    _compassLetterTexts[i].SetText(Loc.T(CardinalKeys[i]));
                var angle = Vector3.SignedAngle(forward, CardinalDirections[i], Vector3.up);
                var show = Mathf.Abs(angle) <= CompassHalfAngle;
                if (_compassLetters[i].gameObject.activeSelf != show)
                    _compassLetters[i].gameObject.SetActive(show);
                if (show)
                    _compassLetters[i].anchoredPosition = new Vector2(angle / CompassHalfAngle * _compassHalf, 0f);
            }
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        private void BuildCompass(UiTheme theme)
        {
            _compassCream = theme.cream;
            var bar = NewImage("Compass", _root.transform, UiTheme.WithAlpha(_slateColor, 0.88f));
            bar.sprite = theme.pill;
            bar.type = theme.pill != null && theme.pill.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            _compassBar = bar.rectTransform;
            _compassBar.anchorMin = _compassBar.anchorMax = new Vector2(0.5f, 1f);
            _compassBar.pivot = new Vector2(0.5f, 1f);
            _compassBar.anchoredPosition = new Vector2(0f, -18f);
            _compassBar.sizeDelta = new Vector2(_compassWidth, 46f);
            _compassHalf = _compassWidth * 0.5f - 28f;

            // The camera's heading: a small cream notch under the strip's middle.
            var notch = NewImage("Heading", _compassBar, theme.cream);
            notch.sprite = TriangleSprite();
            notch.rectTransform.anchorMin = notch.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            notch.rectTransform.sizeDelta = new Vector2(14f, 10f);
            notch.rectTransform.anchoredPosition = new Vector2(0f, -4f);
            notch.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);

            _compassLetters = new RectTransform[CardinalDirections.Length];
            _compassLetterTexts = new TMP_Text[CardinalDirections.Length];
            for (var i = 0; i < CardinalDirections.Length; i++)
            {
                var letter = NewText("Cardinal" + i, _compassBar, theme, 20f, UiTheme.WithAlpha(theme.cream, 0.55f));
                var rect = letter.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(30f, 30f);
                _compassLetters[i] = rect;
                _compassLetterTexts[i] = letter;
            }

            // Built in reverse: the mission's marker (slot 0) is drawn last, on top of the others.
            _compassMarks = new CompassMark[CompassSlots];
            for (var i = CompassSlots - 1; i >= 0; i--)
            {
                var mission = i == CompassObjective;
                var root = new GameObject("Mark" + i, typeof(RectTransform));
                root.transform.SetParent(_compassBar, false);
                var rect = (RectTransform)root.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(40f, 40f);

                var icon = NewImage("Icon", rect, mission ? _beaconColor : theme.cream);
                icon.sprite = mission ? TriangleSprite() : BoxSprite();
                icon.rectTransform.sizeDelta = mission ? new Vector2(26f, 22f) : new Vector2(14f, 14f);
                icon.rectTransform.anchoredPosition = new Vector2(0f, mission ? 4f : 2f);

                var label = NewText("Label", rect, theme, mission ? 18f : 15f, mission ? _beaconColor : theme.cream);
                label.rectTransform.sizeDelta = new Vector2(140f, 22f);
                label.rectTransform.anchoredPosition = new Vector2(0f, -34f);

                root.SetActive(false);
                _compassMarks[i] = new CompassMark { Root = rect, Icon = icon, Label = label, LastAlpha = 1f, LastColor = icon.color };
            }
        }
    }
}
