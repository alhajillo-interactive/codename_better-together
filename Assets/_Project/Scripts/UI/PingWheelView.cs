using BetterTogether.Localization;
using BetterTogether.Bot;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>What an option of the emote wheel does.</summary>
    public enum WheelAction : byte
    {
        /// <summary>An order to the bot gnomes (<see cref="PingWheelView.KindOf"/> gives its <see cref="BotOrderKind"/>). Needs bots and an aimed spot.</summary>
        Order,
        /// <summary>A camper warning ping ("¡Cuidado!") where the gnome looks, or at its feet when it looks at nothing.</summary>
        Warn,
        /// <summary>Starts or stops dancing (the dance stays on until the gnome moves).</summary>
        Dance,
        /// <summary>A laugh every player sees.</summary>
        Laugh,
        /// <summary>Crouches and holds still until the gnome turns into a garden ornament (GardenDisguise); moving or jumping wakes it.</summary>
        Statue,
    }

    /// <summary>
    /// The emote wheel: eight option plates on a circle around the centre of the screen and a dot that follows the mouse (or stick) travel.
    /// Pure view: <see cref="BetterTogether.Player.GnomePing"/> reads the input, moves the selection and runs the option. Built at run time under
    /// the canvas of <see cref="BotFeedbackHUD"/> (1920x1080 reference). Clockwise from the top: ¡Ayuda!, Ven aquí, ¡Cuidado!, Distrae, Reír, Bailar,
    /// Estatua, Torre aquí. The chosen plate turns ember with ink text and grows 8 %. A plate that cannot be used right now (an order with no bot gnome, or
    /// with nothing aimed at) drops to <see cref="BotBarkTable.wheelInvalidAlpha"/>, and the centre reads "Apunta a un sitio" while such an order is
    /// under the dot.
    /// </summary>
    public sealed class PingWheelView
    {
        /// <summary>Number of options.</summary>
        public const int Options = 8;

        // The wheel was built for four plates; eight need a wider circle and slightly smaller plates.
        private const float MinRadius = 280f;
        private const float PlateScale = 0.82f;

        private static readonly string[] Labels =
            { "ping.ayuda", "ping.ven", "ping.cuidado", "ping.distrae", "emote.reir", "emote.bailar", "emote.estatua", "ping.torre" };
        private static readonly PingGlyph[] Glyphs =
            { PingGlyph.RaisedHand, PingGlyph.ArrowDown, PingGlyph.Eye, PingGlyph.Eye, PingGlyph.Hand, PingGlyph.Hand, PingGlyph.Hand, PingGlyph.Hand };
        private static readonly WheelAction[] Actions =
        {
            WheelAction.Order, WheelAction.Order, WheelAction.Warn, WheelAction.Order, WheelAction.Laugh, WheelAction.Dance, WheelAction.Statue,
            WheelAction.Order,
        };
        private static readonly byte[] OrderKinds =
        {
            BotOrderKind.Help, BotOrderKind.Come, BotOrderKind.Cancel, BotOrderKind.Distract, BotOrderKind.Cancel, BotOrderKind.Cancel,
            BotOrderKind.Cancel, BotOrderKind.Tower,
        };

        private readonly GameObject _root;
        private readonly Image[] _plates = new Image[Options];
        private readonly Image[] _glyphImages = new Image[Options];
        private readonly TMP_Text[] _labels = new TMP_Text[Options];
        private readonly RectTransform[] _plateRects = new RectTransform[Options];
        private readonly bool[] _usable = new bool[Options];
        private readonly RectTransform _dot;
        private readonly RectTransform _ring;
        private readonly TMP_Text _hint;
        private readonly float _radius;
        private readonly float _invalidAlpha;
        private int _selected = -2;
        private bool _dirty = true;
        private bool _dancing;
        private bool _statue;
        private float _ringDeadZone = -1f;

        public PingWheelView(RectTransform parent, BotBarkTable table, UiTheme theme)
        {
            _radius = Mathf.Max(table.wheelRadius, MinRadius);
            _invalidAlpha = table.wheelInvalidAlpha;
            _root = new GameObject("PingWheel", typeof(RectTransform));
            var rootRect = (RectTransform)_root.transform;
            rootRect.SetParent(parent, false);
            Center(rootRect, Vector2.zero);

            var plateSize = table.wheelPlateSize * PlateScale;
            var glyphSize = table.wheelGlyphSize * PlateScale;
            var disc = NewImage("Disc", rootRect, theme.knob, UiTheme.WithAlpha(theme.shade, table.wheelDiscAlpha), false);
            disc.rectTransform.sizeDelta = Vector2.one * Mathf.Max(table.wheelDiscSize, _radius * 2f + plateSize.y * 2f);

            for (var i = 0; i < Options; i++)
            {
                var plate = NewImage("Option" + i, rootRect, theme.pill, theme.night80, true);
                plate.rectTransform.sizeDelta = plateSize;
                plate.rectTransform.anchoredPosition = Direction(i) * _radius;
                _plates[i] = plate;
                _plateRects[i] = plate.rectTransform;
                _usable[i] = true;

                var glyph = NewImage("Glyph", plate.rectTransform, PingGlyphs.Get(Glyphs[i]), theme.cream, false);
                glyph.rectTransform.sizeDelta = Vector2.one * glyphSize;
                glyph.rectTransform.anchoredPosition = new Vector2(-plateSize.x * 0.5f + glyphSize * 0.5f + 12f, 0f);
                _glyphImages[i] = glyph;

                var label = BotFeedbackHUD.MakeText(plate.rectTransform, "Label", table.wheelFontSize * PlateScale, theme.cream, theme);
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(glyphSize + 16f, 0f);
                label.rectTransform.offsetMax = Vector2.zero;
                label.SetText(Loc.T(Labels[i]));
                _labels[i] = label;
            }

            var ring = NewImage("DeadZone", rootRect, theme.ring, UiTheme.WithAlpha(theme.cream, 0.35f), false);
            _ring = ring.rectTransform;

            var dot = NewImage("Dot", rootRect, theme.knob, theme.cream, false);
            dot.rectTransform.sizeDelta = Vector2.one * 26f;
            _dot = dot.rectTransform;

            _hint = BotFeedbackHUD.MakeText(rootRect, "Hint", 26f, theme.cream, theme);
            _hint.rectTransform.sizeDelta = new Vector2(300f, 40f);
            _hint.SetText(Loc.T("ping.apunta"));
            _hint.gameObject.SetActive(false);

            _root.SetActive(false);
        }

        public bool IsOpen => _root != null && _root.activeSelf;

        /// <summary>What <paramref name="option"/> does.</summary>
        public static WheelAction ActionOf(int option) => Actions[option];

        /// <summary>The order kind (<see cref="BotOrderKind"/>) of an <see cref="WheelAction.Order"/> option.</summary>
        public static byte KindOf(int option) => OrderKinds[option];

        /// <summary>The option the selection points at, or -1 inside the dead zone (releasing there cancels).</summary>
        public static int OptionAt(Vector2 selection, float deadZone)
        {
            if (selection.sqrMagnitude < deadZone * deadZone)
                return -1;

            // Clockwise angle from the top, shifted by half a sector so each plate owns the slice centred on it.
            var sector = 360f / Options;
            var angle = Mathf.Atan2(selection.x, selection.y) * Mathf.Rad2Deg;
            angle = Mathf.Repeat(angle + sector * 0.5f, 360f);
            return Mathf.Min((int)(angle / sector), Options - 1);
        }

        // Plate i sits clockwise from the top.
        private static Vector2 Direction(int option)
        {
            var radians = option * (360f / Options) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        }

        public void Show(bool visible)
        {
            if (_root.activeSelf != visible)
                _root.SetActive(visible);

            if (visible)
            {
                _selected = -2;
                _dirty = true;
                SetSelection(Vector2.zero, -1, 0.35f);
            }
        }

        /// <summary>Marks which options can be used right now; unusable plates are dimmed. Cheap when nothing changed.</summary>
        public void SetUsable(int option, bool usable)
        {
            if (_usable[option] == usable)
                return;

            _usable[option] = usable;
            _dirty = true;
        }

        /// <summary>The dance plate reads "Parar baile" while the gnome dances.</summary>
        public void SetDancing(bool dancing)
        {
            if (_dancing == dancing)
                return;

            _dancing = dancing;
            for (var i = 0; i < Options; i++)
            {
                if (Actions[i] == WheelAction.Dance)
                    _labels[i].SetText(Loc.T(dancing ? "emote.parar" : "emote.bailar"));
            }
        }

        /// <summary>The statue plate reads "Despertar" while the gnome is (or is becoming) a statue.</summary>
        public void SetStatue(bool statue)
        {
            if (_statue == statue)
                return;

            _statue = statue;
            for (var i = 0; i < Options; i++)
            {
                if (Actions[i] == WheelAction.Statue)
                    _labels[i].SetText(Loc.T(statue ? "emote.despertar" : "emote.estatua"));
            }
        }

        /// <summary>
        /// Moves the dot to <paramref name="selection"/> (length 0..1), highlights <paramref name="option"/> (-1 for none) and draws the dead-zone
        /// ring.
        /// </summary>
        public void SetSelection(Vector2 selection, int option, float deadZone)
        {
            _dot.anchoredPosition = selection * _radius;
            if (!Mathf.Approximately(deadZone, _ringDeadZone))
            {
                _ringDeadZone = deadZone;
                _ring.sizeDelta = Vector2.one * (deadZone * _radius * 2f);
            }

            if (option != _selected || _dirty)
                Select(option, UiTheme.Safe);
        }

        private void Select(int option, UiTheme theme)
        {
            _selected = option;
            _dirty = false;
            for (var i = 0; i < Options; i++)
            {
                var alpha = _usable[i] ? 1f : _invalidAlpha;
                var on = i == option && _usable[i];
                _plates[i].color = UiTheme.WithAlpha(on ? theme.ember : theme.night80, (on ? theme.ember.a : theme.night80.a) * alpha);
                _labels[i].color = UiTheme.WithAlpha(on ? theme.ink : theme.cream, alpha);
                _glyphImages[i].color = UiTheme.WithAlpha(on ? theme.ink : theme.cream, alpha);
                _plateRects[i].localScale = on ? Vector3.one * 1.08f : Vector3.one;
            }

            // The hint only matters when the dot is on an order that waits for an aimed spot.
            var needsAim = option >= 0 && !_usable[option] && Actions[option] == WheelAction.Order;
            if (_hint.gameObject.activeSelf != needsAim)
                _hint.gameObject.SetActive(needsAim);
        }

        private static void Center(RectTransform rect, Vector2 position)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
        }

        private static Image NewImage(string name, RectTransform parent, Sprite sprite, Color color, bool sliced)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            Center(rect, Vector2.zero);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.type = sliced && sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}
