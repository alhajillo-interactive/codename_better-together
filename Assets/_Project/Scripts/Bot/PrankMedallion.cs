using BetterTogether.Bot.Logic;
using BetterTogether.Localization;
using BetterTogether.UI;
using TMPro;
using UnityEngine;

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

        private readonly Transform _root;
        private readonly SpriteRenderer _glow;
        private readonly SpriteRenderer _body;
        private readonly Transform _pillRoot;
        private readonly SpriteRenderer _pill;
        private readonly TextMeshPro _text;
        private readonly SpriteRenderer[] _puffs = new SpriteRenderer[Puffs];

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

        public PrankMedallion(string name, int sortingBase, Sprite glow)
        {
            MedallionArt.Build();
            _root = new GameObject(name).transform;
            _glow = Renderer("Brillo", _root, glow, sortingBase);
            _glow.transform.localScale = Vector3.one * 1.9f;
            _body = Renderer("Medallon", _root, MedallionArt.Face(0), sortingBase + 1);

            _pillRoot = new GameObject("Pastilla").transform;
            _pillRoot.SetParent(_root, false);
            _pillRoot.localPosition = new Vector3(0f, -0.72f, -0.01f);
            _pill = Renderer("Fondo", _pillRoot, MedallionArt.Pill, sortingBase + 2);
            _pill.drawMode = SpriteDrawMode.Sliced;
            _pill.color = Slate;

            var textObject = new GameObject("Texto");
            textObject.transform.SetParent(_pillRoot, false);
            textObject.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            _text = textObject.AddComponent<TextMeshPro>();
            var theme = UiTheme.Safe;
            _text.font = theme.titleFont != null ? theme.titleFont : TMP_Settings.defaultFontAsset;
            if (theme.titleOutline != null)
                _text.fontSharedMaterial = theme.titleOutline;
            _text.outlineColor = theme.aubergine;
            _text.outlineWidth = theme.outlineWidth * 0.6f;
            _text.alignment = TextAlignmentOptions.Center;
            _text.textWrappingMode = TextWrappingModes.NoWrap;
            _text.fontSize = 2.6f;
            _text.color = Cream;
            _text.sortingOrder = sortingBase + 3;
            _text.rectTransform.sizeDelta = new Vector2(4f, 0.5f);

            for (var i = 0; i < Puffs; i++)
                _puffs[i] = Renderer("Vapor" + i, _root, glow, sortingBase + 4);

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
        public void Tick(bool want, bool done, Vector3 point, float points, string labelKey, bool main, float size, Quaternion facing,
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
            var right = facing * Vector3.right;
            _root.SetPositionAndRotation(_point + Vector3.up * bob + right * jitter, facing * Quaternion.Euler(0f, 0f, tilt));
            _root.localScale = Vector3.one * world;

            var glowColor = GlowColors[Mathf.Clamp(_tier, 0, 2)];
            glowColor.a = alpha * ((main ? 0.55f : 0.35f) + 0.2f * Mathf.Sin(now * 4f) + 0.25f * shake);
            _glow.color = glowColor;
            _glow.transform.localScale = Vector3.one * ((main ? 2.3f : 1.9f) + 0.12f * Mathf.Sin(now * 4f));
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
                puff.transform.localPosition = new Vector3(side, 0.3f + 0.55f * p, -0.02f);
                puff.transform.localScale = Vector3.one * (0.22f + 0.3f * p);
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
            var width = _text.preferredWidth * _text.transform.localScale.x + 0.36f;
            _pill.size = new Vector2(Mathf.Max(0.8f, width), 0.36f);
        }

        private static SpriteRenderer Renderer(string name, Transform parent, Sprite sprite, int order)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }
    }
}
