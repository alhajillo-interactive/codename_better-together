using BetterTogether.Localization;
using BetterTogether.Bot;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// The ping wheel (B2.5): four option plates around the centre of the screen and a dot that follows the mouse (or stick) travel. Pure view:
    /// <see cref="BetterTogether.Player.GnomePing"/> reads the input, moves the selection and sends the order. Built at run time under the
    /// canvas of <see cref="BotFeedbackHUD"/> (1920x1080 reference): a dark disc of 440 px at 40 % opacity, plates of 230x84 px 150 px from the
    /// centre (up ¡Ayuda!, right Ven, down Distrae, left Torre aquí) each with a 32 px glyph and LilitaOne 34 px; the chosen plate turns ember with
    /// ink text and grows 8 %. The dot sits at selection x 150 px (it reaches the plate centres) and a ring marks the dead zone (52 px for the mouse).
    /// With nothing aimed at the plates drop to 40 % and the centre reads "Apunta a un sitio".
    /// </summary>
    public sealed class PingWheelView
    {
        /// <summary>Number of options.</summary>
        public const int Options = 4;

        private static readonly string[] Labels = { "ping.ayuda", "ping.ven", "ping.distrae", "ping.torre" };
        private static readonly PingGlyph[] Glyphs = { PingGlyph.RaisedHand, PingGlyph.ArrowDown, PingGlyph.Eye, PingGlyph.Hand };
        private static readonly byte[] OrderKinds = { BotOrderKind.Help, BotOrderKind.Come, BotOrderKind.Distract, BotOrderKind.Tower };
        private static readonly Vector2[] Directions = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };

        private readonly GameObject _root;
        private readonly Image[] _plates = new Image[Options];
        private readonly Image[] _glyphImages = new Image[Options];
        private readonly TMP_Text[] _labels = new TMP_Text[Options];
        private readonly RectTransform[] _plateRects = new RectTransform[Options];
        private readonly RectTransform _dot;
        private readonly RectTransform _ring;
        private readonly TMP_Text _hint;
        private readonly float _radius;
        private readonly float _invalidAlpha;
        private int _selected = -2;
        private int _valid = -1;
        private float _ringDeadZone = -1f;

        public PingWheelView(RectTransform parent, BotBarkTable table, UiTheme theme)
        {
            _radius = table.wheelRadius;
            _invalidAlpha = table.wheelInvalidAlpha;
            _root = new GameObject("PingWheel", typeof(RectTransform));
            var rootRect = (RectTransform)_root.transform;
            rootRect.SetParent(parent, false);
            Center(rootRect, Vector2.zero);

            var disc = NewImage("Disc", rootRect, theme.knob, UiTheme.WithAlpha(theme.shade, table.wheelDiscAlpha), false);
            disc.rectTransform.sizeDelta = Vector2.one * table.wheelDiscSize;

            for (var i = 0; i < Options; i++)
            {
                var plate = NewImage("Option" + i, rootRect, theme.pill, theme.night80, true);
                plate.rectTransform.sizeDelta = table.wheelPlateSize;
                plate.rectTransform.anchoredPosition = Directions[i] * _radius;
                _plates[i] = plate;
                _plateRects[i] = plate.rectTransform;

                var glyph = NewImage("Glyph", plate.rectTransform, PingGlyphs.Get(Glyphs[i]), theme.cream, false);
                glyph.rectTransform.sizeDelta = Vector2.one * table.wheelGlyphSize;
                glyph.rectTransform.anchoredPosition = new Vector2(-table.wheelPlateSize.x * 0.5f + table.wheelGlyphSize * 0.5f + 16f, 0f);
                _glyphImages[i] = glyph;

                var label = BotFeedbackHUD.MakeText(plate.rectTransform, "Label", table.wheelFontSize, theme.cream, theme);
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(table.wheelGlyphSize + 20f, 0f);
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

        /// <summary>The order kind (<see cref="BotOrderKind"/>) of an option.</summary>
        public static byte KindOf(int option) => OrderKinds[option];

        /// <summary>The option the selection points at, or -1 inside the dead zone (releasing there cancels).</summary>
        public static int OptionAt(Vector2 selection, float deadZone)
        {
            if (selection.sqrMagnitude < deadZone * deadZone)
                return -1;

            return Mathf.Abs(selection.x) > Mathf.Abs(selection.y) ? (selection.x > 0f ? 1 : 3) : (selection.y > 0f ? 0 : 2);
        }

        public void Show(bool visible)
        {
            if (_root.activeSelf != visible)
                _root.SetActive(visible);

            if (visible)
            {
                _selected = -2;
                _valid = -1;
                SetSelection(Vector2.zero, -1, true, 0.35f);
            }
        }

        /// <summary>
        /// Moves the dot to <paramref name="selection"/> (length 0..1, x 150 px), highlights <paramref name="option"/> (-1 for none), draws the
        /// dead-zone ring and dims the plates when nothing <paramref name="aimed"/> at.
        /// </summary>
        public void SetSelection(Vector2 selection, int option, bool aimed, float deadZone)
        {
            _dot.anchoredPosition = selection * _radius;
            if (!Mathf.Approximately(deadZone, _ringDeadZone))
            {
                _ringDeadZone = deadZone;
                _ring.sizeDelta = Vector2.one * (deadZone * _radius * 2f);
            }

            var valid = aimed ? 1 : 0;
            if (option != _selected || valid != _valid)
            {
                _valid = valid;
                Select(option, aimed, UiTheme.Safe);
            }
        }

        private void Select(int option, bool aimed, UiTheme theme)
        {
            _selected = option;
            var alpha = aimed ? 1f : _invalidAlpha;
            for (var i = 0; i < Options; i++)
            {
                var on = i == option && aimed;
                _plates[i].color = UiTheme.WithAlpha(on ? theme.ember : theme.night80, (on ? theme.ember.a : theme.night80.a) * alpha);
                _labels[i].color = UiTheme.WithAlpha(on ? theme.ink : theme.cream, alpha);
                _glyphImages[i].color = UiTheme.WithAlpha(on ? theme.ink : theme.cream, alpha);
                _plateRects[i].localScale = on ? Vector3.one * 1.08f : Vector3.one;
            }

            if (_hint.gameObject.activeSelf == aimed)
                _hint.gameObject.SetActive(!aimed);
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
