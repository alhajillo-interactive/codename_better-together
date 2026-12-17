using BetterTogether.Bot.Logic;
using BetterTogether.Localization;
using BetterTogether.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.Bot
{
    /// <summary>
    /// One prank medallion (Bryan, 2026-12-17, design in figma-ref/10-caritas-travesura-propuesta.png): the camper's face (the same
    /// art as the anger meter) inside a lilac stone medallion with moss, and under it a slate pill with what it adds to his rage
    /// ("+6 ¡Bocina!"). It replaces the angry emoji over the pranks and shows only while the local gnome can do that prank right now.
    /// Juice (<see cref="MedallionMotion"/>): pops in with a bounce and a wobble, the pill follows a beat later, it bobs and breathes,
    /// a glow pulses behind it, the angry face huffs now and then and the furious one trembles with steam puffs. Leaving range shrinks
    /// it away; doing the prank pops it bigger and fades it. Over a main-mission item (the engine, the exhaust) it is bigger and sits
    /// higher, on top of the mission's light column.
    /// Drawn on a screen overlay canvas that follows the prank's spot (Bryan, 2026-12-17: "a los medallones no les afecte el
    /// desenfoque"): an overlay canvas comes after the post-processing, so the gnome lens never blurs it. It keeps the world size it
    /// had as a sprite (scaled by the distance to the camera), so it still reads as hanging over the prank.
    /// Plain class driven by <see cref="CampistaRageView"/> (LateUpdate, local presentation only). The medallion art is baked once
    /// from the face sprites in Resources; no allocation per frame (the text changes only with its label or the language).
    /// </summary>
    public sealed class PrankMedallion
    {
        private const float AppearSeconds = 0.45f;
        private const float PillDelay = 0.1f;
        private const float PillSeconds = 0.3f;
        private const float LeaveSeconds = 0.2f;
        private const float PopSeconds = 0.32f;
        private const int Puffs = 3;

        private static readonly Color[] GlowColors =
        {
            new(1f, 0.85f, 0.35f, 1f),
            new(1f, 0.6f, 0.2f, 1f),
            new(1f, 0.35f, 0.15f, 1f),
        };
        private static readonly Color Cream = new(0.94f, 0.9f, 0.83f, 1f);
        private static readonly Color Slate = new(0.19f, 0.16f, 0.31f, 1f);

        // The pill's 9-slice border is 15 px of a 88 px-per-unit sprite; the canvas counts 100 px per unit, so 100 keeps it at 15/88.
        private const float PillSliceMultiplier = 100f;

        private readonly RectTransform _root;
        private readonly Image _glow;
        private readonly Image _body;
        private readonly RectTransform _pillRoot;
        private readonly Image _pill;
        private readonly TextMeshProUGUI _text;
        private readonly Image[] _puffs = new Image[Puffs];

        private bool _shown;
        private bool _leaving;
        private bool _pop;
        private float _appearAt;
        private float _leaveAt;
        private Vector3 _point;
        private int _tier = -1;
        private string _labelKey;
        private int _points = -1;
        private Language _language;

        /// <param name="parent">The screen overlay canvas the medallions live on (one shared by all of them).</param>
        public PrankMedallion(string name, RectTransform parent, Sprite glow)
        {
            MedallionArt.Build();
            _root = Rect(name, parent);
            // Anchored at the bottom left of the canvas, so the anchored position is the screen point in pixels.
            _root.anchorMin = _root.anchorMax = Vector2.zero;
            _glow = Picture("Brillo", _root, glow, 1f);
            _glow.rectTransform.localScale = Vector3.one * 1.9f;
            _body = Picture("Medallon", _root, MedallionArt.Face(0), MedallionArt.BodyUnits);

            _pillRoot = Rect("Pastilla", _root);
            _pillRoot.localPosition = new Vector3(0f, -0.72f, 0f);
            _pill = Picture("Fondo", _pillRoot, MedallionArt.Pill, 1f);
            _pill.type = Image.Type.Sliced;
            _pill.pixelsPerUnitMultiplier = PillSliceMultiplier;
            _pill.color = Slate;

            _text = Rect("Texto", _pillRoot).gameObject.AddComponent<TextMeshProUGUI>();
            _text.raycastTarget = false;
            var theme = UiTheme.Safe;
            _text.font = theme.titleFont != null ? theme.titleFont : TMP_Settings.defaultFontAsset;
            if (theme.titleOutline != null)
                _text.fontSharedMaterial = theme.titleOutline;
            _text.outlineColor = theme.aubergine;
            _text.outlineWidth = theme.outlineWidth * 0.6f;
            _text.alignment = TextAlignmentOptions.Center;
            _text.textWrappingMode = TextWrappingModes.NoWrap;
            // Same size as the 2.6 of the world text it replaces (a world TextMeshPro is a tenth of a canvas one).
            _text.fontSize = 0.26f;
            _text.color = Cream;
            _text.rectTransform.sizeDelta = new Vector2(4f, 0.5f);

            for (var i = 0; i < Puffs; i++)
                _puffs[i] = Picture("Vapor" + i, _root, glow, 1f);

            _root.gameObject.SetActive(false);
        }

        /// <summary>On screen and not on its way out.</summary>
        public bool Showing => _shown && !_leaving;

        public void Destroy()
        {
            if (_root != null)
                Object.Destroy(_root.gameObject);
        }

        public void Hide()
        {
            _shown = _leaving = false;
            _root.gameObject.SetActive(false);
        }

        /// <param name="want">The local gnome can do this prank now (in reach and possible).</param>
        /// <param name="done">When it stops being wanted: the prank was just done (pop) rather than the gnome walking off (shrink).</param>
        /// <param name="point">Where the medallion floats (only read while wanted).</param>
        /// <param name="view">The camera the local player sees through (where the medallion is projected).</param>
        public void Tick(bool want, bool done, Vector3 point, float points, string labelKey, bool main, float size, Camera view,
            float now)
        {
            if (want)
            {
                _point = point;
                if (!_shown || _leaving)
                {
                    _shown = true;
                    _leaving = false;
                    _appearAt = now;
                    _root.gameObject.SetActive(true);
                }
                SetContent(points, labelKey);
            }
            else if (_shown && !_leaving)
            {
                _leaving = true;
                _pop = done;
                _leaveAt = now;
            }

            if (!_shown)
                return;

            var age = now - _appearAt;
            var scale = MedallionMotion.BackOut(age / AppearSeconds, 2.2f);
            var alpha = 1f;
            if (_leaving)
            {
                var k = (now - _leaveAt) / (_pop ? PopSeconds : LeaveSeconds);
                if (k >= 1f)
                {
                    Hide();
                    return;
                }
                if (_pop)
                {
                    scale *= 1f + 0.55f * MedallionMotion.BackOut(k, 1f);
                    alpha = 1f - k * k;
                }
                else
                {
                    scale *= 1f - MedallionMotion.BackIn(k, 1.6f);
                }
            }

            // Idle life: bob, breathe, the entrance wobble, and the anger: a huff (angry) or a steady tremble (furious).
            var shake = MedallionMotion.Shake(_tier, now, 2.2f, 0.35f);
            var bob = Mathf.Sin(now * 2.6f) * 0.06f;
            var breathe = 1f + 0.045f * Mathf.Sin(now * 5f + 0.7f) + 0.06f * shake;
            var tilt = MedallionMotion.Wobble(age, 16f, 5f, 2.6f) + Mathf.Sin(now * 1.7f) * 3f + Mathf.Sin(now * 47f) * 6f * shake;
            var jitter = (Mathf.Sin(now * 61f) * 0.025f + Mathf.Sin(now * 37f) * 0.015f) * shake;

            var world = Mathf.Max(0.05f, size * (main ? 1.3f : 1f) * Mathf.Max(0f, scale) * breathe);
            if (!Place(view, world, bob, jitter, tilt))
                return;

            var glowColor = GlowColors[Mathf.Clamp(_tier, 0, 2)];
            glowColor.a = alpha * ((main ? 0.55f : 0.35f) + 0.2f * Mathf.Sin(now * 4f) + 0.25f * shake);
            _glow.color = glowColor;
            _glow.rectTransform.localScale = Vector3.one * ((main ? 2.3f : 1.9f) + 0.12f * Mathf.Sin(now * 4f));
            var white = new Color(1f, 1f, 1f, alpha);
            _body.color = white;

            // The pill pops a beat after the face and counters the tilt, so its text stays level.
            var pill = Mathf.Max(0f, MedallionMotion.BackOut((age - PillDelay) / PillSeconds, 2f));
            _pillRoot.localScale = new Vector3(1f, pill, 1f);
            _pillRoot.localRotation = Quaternion.Euler(0f, 0f, -tilt);
            _pill.color = new Color(Slate.r, Slate.g, Slate.b, alpha);
            var text = Cream;
            text.a = alpha;
            _text.color = text;

            // Steam off the furious face: three puffs rising from the sides of the hat and fading.
            for (var i = 0; i < Puffs; i++)
            {
                var puff = _puffs[i];
                var on = _tier >= 2;
                if (puff.gameObject.activeSelf != on)
                    puff.gameObject.SetActive(on);
                if (!on)
                    continue;
                var p = MedallionMotion.PuffPhase(now, i, Puffs, 0.9f);
                var side = (i % 2 == 0 ? -1f : 1f) * (0.48f + 0.12f * p);
                puff.rectTransform.localPosition = new Vector3(side, 0.3f + 0.55f * p, 0f);
                puff.rectTransform.localScale = Vector3.one * (0.22f + 0.3f * p);
                puff.color = new Color(1f, 1f, 1f, alpha * 0.85f * (1f - p) * Mathf.Clamp01(p * 6f));
            }
        }

        // Face and label: only when they change (and on a language change), so there is no text work per frame.
        private void SetContent(float points, string labelKey)
        {
            var tier = MedallionMotion.TierOf(points);
            if (tier != _tier)
            {
                _tier = tier;
                _body.sprite = MedallionArt.Face(tier);
            }

            var rounded = Mathf.RoundToInt(points);
            if (rounded == _points && labelKey == _labelKey && Loc.Current == _language)
                return;
            _points = rounded;
            _labelKey = labelKey;
            _language = Loc.Current;
            _text.text = "+" + rounded + "  " + Loc.T(labelKey);
            _text.ForceMeshUpdate();
            var width = _text.preferredWidth + 0.36f;
            _pill.rectTransform.sizeDelta = new Vector2(Mathf.Max(0.8f, width), 0.36f);
        }

        // Projects the floating spot onto the screen: position in pixels, and a scale that keeps the medallion's world size at that
        // distance (one canvas unit = one metre there). Behind the camera it is shrunk to nothing. No allocation.
        private bool Place(Camera view, float world, float bob, float jitter, float tilt)
        {
            if (view == null)
            {
                _root.localScale = Vector3.zero;
                return false;
            }

            var cameraTransform = view.transform;
            var spot = _point + Vector3.up * bob + cameraTransform.right * jitter;
            var screen = view.WorldToScreenPoint(spot);
            if (screen.z < 0.1f)
            {
                _root.localScale = Vector3.zero;
                return false;
            }

            var pixelsPerMetre = view.pixelHeight / (2f * screen.z * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad));
            _root.anchoredPosition = new Vector2(screen.x, screen.y);
            _root.localRotation = Quaternion.Euler(0f, 0f, tilt);
            _root.localScale = Vector3.one * (world * pixelsPerMetre);
            return true;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)child.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = Vector2.one;
            return rect;
        }

        // A picture of `units` x `units` canvas units (metres at the medallion), never a click target.
        private static Image Picture(string name, Transform parent, Sprite sprite, float units)
        {
            var image = Rect(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(units, units);
            return image;
        }
    }
}
