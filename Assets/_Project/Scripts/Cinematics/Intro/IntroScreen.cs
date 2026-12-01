using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace BetterTogether.Cinematics.Intro
{
    /// <summary>
    /// 2D layer of the intro, driven by <see cref="IntroScreenTrack"/>s: letterbox bars with the animatic slate in them (shot
    /// on top, sound below), comic words on jagged burst panels, the view through his glasses, the iris, tints, fades, flashes
    /// and the title. Its textures are generated once (lazily, so Timeline can preview it in edit mode); after that a frame only
    /// moves, scales and recolours existing elements. Presentation only.
    /// </summary>
    public class IntroScreen : MonoBehaviour
    {
        [Header("Letterbox and slate (animatic review)")]
        [Tooltip("Slate in the top bar: shot number, framing, length.")]
        [SerializeField] private TMP_Text _slateTop;
        [Tooltip("Slate in the bottom bar: the sound of the shot.")]
        [SerializeField] private TMP_Text _slateBottom;

        [Header("Comic words")]
        [Tooltip("Pool of word texts (as many as words can overlap).")]
        [SerializeField] private TMP_Text[] _words;
        [Tooltip("Jagged burst panel behind each word (same order as the words).")]
        [SerializeField] private RawImage[] _bursts;
        [Tooltip("Hard ink shadow of each burst panel.")]
        [SerializeField] private RawImage[] _burstShadows;
        [Tooltip("Base font size of a word at Size 1.")]
        [SerializeField] private float _wordSize = 140f;
        [Tooltip("Time a word takes to pop in (s).")]
        [SerializeField] private float _wordPop = 0.18f;
        [Tooltip("Time a word takes to shrink away at the end of its clip (s).")]
        [SerializeField] private float _wordFade = 0.1f;
        [Tooltip("Offset of the burst's ink shadow (px).")]
        [SerializeField] private Vector2 _shadowOffset = new(12f, -14f);

        [Header("Overlays")]
        [Tooltip("Full-screen mask of his glasses (generated texture).")]
        [SerializeField] private RawImage _glasses;
        [Tooltip("Volume that blurs the distance while we look through his glasses.")]
        [SerializeField] private Volume _blur;
        [Tooltip("Full-screen iris mask (generated texture, clamped so outside the circle stays black).")]
        [SerializeField] private RawImage _iris;
        [Tooltip("Coloured tint (golden slow motion, the shadow of the falling van).")]
        [SerializeField] private Image _tint;
        [Tooltip("Black fade.")]
        [SerializeField] private Image _fade;
        [Tooltip("White flash.")]
        [SerializeField] private Image _flash;
        [Tooltip("Game title.")]
        [SerializeField] private TMP_Text _title;

        [Header("Glasses mask")]
        [Tooltip("Radius of each lens (fraction of the screen height). The right lens holds the whole view (script rule v5.2).")]
        [SerializeField] private float _lensRadius = 0.47f;
        [Tooltip("Distance between the lens centres (fraction of the screen height).")]
        [SerializeField] private float _lensGap = 1.08f;
        [Tooltip("Horizontal position of the right lens centre (fraction of the screen width): 0.5 puts the view in one lens, " +
                 "with only the edge of the left lens showing.")]
        [SerializeField] private float _viewLensX = 0.5f;
        [Tooltip("Thickness of the frame (fraction of the screen height).")]
        [SerializeField] private float _frameWidth = 0.045f;
        [Tooltip("Colour of the frame.")]
        [SerializeField] private Color _frameColour = new(0.15f, 0.15f, 0.17f, 1f);
        [Tooltip("Number of bottle-bottom rings in each lens.")]
        [SerializeField] private int _rings = 6;

        private bool _initialised;
        private RectTransform _canvas;
        private Texture2D _glassesTexture, _irisTexture, _burstTexture;
        // Burst panel size per word slot, measured once per (text, size) pair; the slate keeps its own cache.
        private string[] _measuredText;
        private float[] _measuredSize;
        private Vector2[] _panelSize;
        private string _slateText;

        /// <summary>The slate is a review aid: the director hides it for the final cut.</summary>
        public bool SlateVisible { get; set; } = true;

        private void Awake() => Init();

        private void OnDestroy()
        {
            if (_glassesTexture != null) DestroyImmediate(_glassesTexture);
            if (_irisTexture != null) DestroyImmediate(_irisTexture);
            if (_burstTexture != null) DestroyImmediate(_burstTexture);
        }

        private void Init()
        {
            if (_initialised)
                return;
            _initialised = true;
            _canvas = transform as RectTransform;
            var slots = _words != null ? _words.Length : 0;
            _measuredText = new string[slots];
            _measuredSize = new float[slots];
            _panelSize = new Vector2[slots];
            if (_glasses != null)
                _glasses.texture = _glassesTexture = BuildGlasses();
            if (_iris != null)
                _iris.texture = _irisTexture = BuildIris();
            _burstTexture = BuildBurst();
            if (_bursts != null)
                foreach (var burst in _bursts)
                    if (burst != null) burst.texture = _burstTexture;
            if (_burstShadows != null)
                foreach (var shadow in _burstShadows)
                    if (shadow != null) shadow.texture = _burstTexture;
            for (var channel = IntroScreenChannel.Slate; channel <= IntroScreenChannel.Overlay; channel++)
                Clear(channel);
        }

        /// <summary>Hides every element of a layer (each track calls it before drawing its active clips).</summary>
        public void Clear(IntroScreenChannel channel)
        {
            Init();
            switch (channel)
            {
                case IntroScreenChannel.Slate:
                    if (_slateTop != null) _slateTop.gameObject.SetActive(false);
                    if (_slateBottom != null) _slateBottom.gameObject.SetActive(false);
                    break;
                case IntroScreenChannel.Words:
                    if (_words == null)
                        break;
                    for (var i = 0; i < _words.Length; i++)
                    {
                        if (_words[i] != null) _words[i].gameObject.SetActive(false);
                        if (_bursts != null && i < _bursts.Length && _bursts[i] != null) _bursts[i].gameObject.SetActive(false);
                        if (_burstShadows != null && i < _burstShadows.Length && _burstShadows[i] != null) _burstShadows[i].gameObject.SetActive(false);
                    }

                    break;
                default:
                    if (_glasses != null) _glasses.gameObject.SetActive(false);
                    if (_blur != null) _blur.weight = 0f;
                    if (_iris != null) _iris.gameObject.SetActive(false);
                    if (_tint != null) _tint.gameObject.SetActive(false);
                    if (_fade != null) _fade.gameObject.SetActive(false);
                    if (_flash != null) _flash.gameObject.SetActive(false);
                    if (_title != null) _title.gameObject.SetActive(false);
                    break;
            }
        }

        /// <summary>Draws one active clip. <paramref name="slot"/> counts the active clips of its track this frame.</summary>
        public void Show(IntroScreenClip clip, int slot, float progress, float seconds, float duration)
        {
            Init();
            var k = IntroEasing.Evaluate(clip.Ease, progress);
            switch (clip.Kind)
            {
                case IntroScreenKind.Slate:
                    Slate(clip.Text);
                    break;
                case IntroScreenKind.Word:
                    Word(clip, slot, seconds, duration);
                    break;
                case IntroScreenKind.Glasses:
                    if (_glasses != null) _glasses.gameObject.SetActive(true);
                    if (_blur != null) _blur.weight = 1f;
                    break;
                case IntroScreenKind.Iris:
                    Iris(clip.Position, Mathf.LerpUnclamped(clip.From, clip.To, k));
                    break;
                case IntroScreenKind.Tint:
                    Tint(_tint, clip.Colour, Mathf.LerpUnclamped(clip.From, clip.To, k));
                    break;
                case IntroScreenKind.Fade:
                    Tint(_fade, Color.black, Mathf.LerpUnclamped(clip.From, clip.To, k));
                    break;
                case IntroScreenKind.Flash:
                    Tint(_flash, Color.white, 1f - progress);
                    break;
                case IntroScreenKind.Title:
                    Title(clip, seconds);
                    break;
            }
        }

        /// <summary>Slate text is "top bar|bottom bar".</summary>
        private void Slate(string text)
        {
            if (!SlateVisible || _slateTop == null || _slateBottom == null || string.IsNullOrEmpty(text))
                return;
            _slateTop.gameObject.SetActive(true);
            _slateBottom.gameObject.SetActive(true);
            // Split only when the clip changes (the texts keep their strings, so this does not run every frame).
            if (_slateText != text)
            {
                _slateText = text;
                var bar = text.IndexOf('|');
                _slateTop.text = bar < 0 ? text : text.Substring(0, bar);
                _slateBottom.text = bar < 0 ? string.Empty : text.Substring(bar + 1);
            }
        }

        private void Word(IntroScreenClip clip, int slot, float seconds, float duration)
        {
            if (_words == null || slot >= _words.Length || _words[slot] == null)
                return;
            var word = _words[slot];
            word.gameObject.SetActive(true);
            word.fontSize = _wordSize * clip.Size;
            word.text = clip.Text;
            // The same word can come back at another size (BOING! in 25 and 29c): the cache key is the text and the size.
            if (slot < _panelSize.Length && (_measuredText[slot] != clip.Text || !Mathf.Approximately(_measuredSize[slot], clip.Size)))
            {
                _measuredText[slot] = clip.Text;
                _measuredSize[slot] = clip.Size;
                var size = word.GetPreferredValues(clip.Text);
                _panelSize[slot] = new Vector2(size.x * 1.25f + word.fontSize * 0.9f, word.fontSize * 1.9f);
            }

            var rect = word.rectTransform;
            rect.anchorMin = rect.anchorMax = clip.Position;
            rect.anchoredPosition = Vector2.zero;
            // Slam in big, overshoot and settle, a nervous wobble while it stays, a quick shrink at the end.
            var pop = seconds < _wordPop ? IntroEasing.Evaluate(IntroEase.OutBack, seconds / _wordPop) * 1.15f : 1f + Mathf.Max(0f, 0.2f - (seconds - _wordPop)) * Mathf.Sin(seconds * 40f) * 0.5f;
            var left = duration - seconds;
            if (_wordFade > 0f && left < _wordFade)
                pop *= Mathf.Max(0f, left / _wordFade);
            var rotation = Quaternion.Euler(0f, 0f, clip.Tilt);
            rect.localScale = Vector3.one * pop;
            rect.localRotation = rotation;

            word.color = clip.Burst ? Color.white : clip.Colour;
            if (!clip.Burst)
                return;
            Panel(_bursts, slot, clip.Position, Vector2.zero, rotation, pop, clip.Colour);
            Panel(_burstShadows, slot, clip.Position, _shadowOffset, rotation, pop, new Color(0.15f, 0.15f, 0.17f, 1f));
        }

        private void Panel(RawImage[] panels, int slot, Vector2 anchor, Vector2 offset, Quaternion rotation, float scale, Color colour)
        {
            if (panels == null || slot >= panels.Length || slot >= _panelSize.Length || panels[slot] == null)
                return;
            var panel = panels[slot];
            panel.gameObject.SetActive(true);
            panel.color = colour;
            var rect = panel.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = offset;
            rect.sizeDelta = _panelSize[slot];
            rect.localRotation = rotation;
            rect.localScale = Vector3.one * scale;
        }

        private void Iris(Vector2 centre, float radius)
        {
            if (_iris == null)
                return;
            _iris.gameObject.SetActive(true);
            var size = _canvas != null ? _canvas.rect.size : new Vector2(1920f, 1080f);
            radius = Mathf.Max(radius, 0.0005f);
            // The texture's circle has radius 0.5 in uv; scale the uv rect so it covers `radius` screen heights.
            var width = 0.5f * size.x / (radius * size.y);
            var height = 0.5f / radius;
            _iris.uvRect = new Rect(0.5f - centre.x * width, 0.5f - centre.y * height, width, height);
        }

        private void Title(IntroScreenClip clip, float seconds)
        {
            if (_title == null)
                return;
            _title.gameObject.SetActive(true);
            _title.text = clip.Text;
            var drop = IntroEasing.Evaluate(IntroEase.OutBounce, seconds / 0.8f);
            var rect = _title.rectTransform;
            rect.anchorMin = rect.anchorMax = clip.Position;
            rect.anchoredPosition = new Vector2(0f, Mathf.Lerp(700f, 0f, drop));
            rect.localRotation = Quaternion.Euler(0f, 0f, clip.Tilt * (1f - drop * 0.6f));
            rect.localScale = Vector3.one * clip.Size;
        }

        private static void Tint(Graphic graphic, Color colour, float alpha)
        {
            if (graphic == null)
                return;
            graphic.gameObject.SetActive(alpha > 0.001f);
            colour.a = Mathf.Clamp01(alpha);
            graphic.color = colour;
        }

        // ---------- Generated textures (once) ----------

        private Texture2D BuildGlasses()
        {
            const int w = 1024, h = 576;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "IntroGafas", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var pixels = new Color32[w * h];
            // What he sees sits inside one lens (the right one), never split by the bridge; the left lens peeks in at the edge.
            var right = new Vector2(_viewLensX * w, 0.5f * h);
            var left = new Vector2(right.x - _lensGap * h, 0.5f * h);
            var radius = _lensRadius * h;
            var frame = _frameWidth * h;
            var outside = new Color32(26, 10, 34, 255); // very dark aubergine, never pure black
            var frameColour = (Color32)_frameColour;
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var p = new Vector2(x, y);
                var d = Mathf.Min(Vector2.Distance(p, right), Vector2.Distance(p, left));
                Color32 c;
                if (d < radius)
                {
                    // Bottle-bottom glass: dark rings that crowd towards the rim.
                    var r = d / radius;
                    var ring = Mathf.Abs(Mathf.Sin(Mathf.Pow(r, 1.4f) * _rings * Mathf.PI));
                    var alpha = Mathf.Lerp(0.05f, 0.38f, Mathf.Pow(r, 2f)) * (1f - ring * 0.7f);
                    c = new Color32(20, 26, 36, (byte)(alpha * 255f));
                }
                else if (d < radius + frame)
                {
                    c = frameColour;
                }
                else
                {
                    var bridge = x > left.x && x < right.x && Mathf.Abs(y - right.y) < frame * 0.5f;
                    c = bridge ? frameColour : outside;
                }

                pixels[y * w + x] = c;
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D BuildIris()
        {
            const int size = 512;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "IntroIris", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var pixels = new Color32[size * size];
            var centre = (size - 1) * 0.5f;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var d = Mathf.Sqrt((x - centre) * (x - centre) + (y - centre) * (y - centre)) / (size * 0.5f);
                var alpha = Mathf.Clamp01((d - 0.98f) / 0.02f);
                // The border row must be opaque so the clamped outside reads black.
                if (x == 0 || y == 0 || x == size - 1 || y == size - 1)
                    alpha = 1f;
                pixels[y * size + x] = new Color32(0, 0, 0, (byte)(alpha * 255f));
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Comic explosion: a 16-spike star, white inside with a thick ink rim (tinted per word).</summary>
        private static Texture2D BuildBurst()
        {
            const int size = 256, spikes = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "IntroEstallido", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var pixels = new Color32[size * size];
            var radii = new float[spikes * 2];
            for (var i = 0; i < radii.Length; i++)
                radii[i] = i % 2 == 1 ? 0.7f : 0.93f + Mathf.Repeat(Mathf.Sin(i * 127.1f) * 43758.5f, 1f) * 0.07f;
            const float rim = 0.055f;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var u = (x + 0.5f) / size * 2f - 1f;
                var v = (y + 0.5f) / size * 2f - 1f;
                var r = Mathf.Sqrt(u * u + v * v);
                var a = Mathf.Repeat(Mathf.Atan2(v, u) / (Mathf.PI * 2f), 1f) * radii.Length;
                var i0 = Mathf.FloorToInt(a) % radii.Length;
                var edge = Mathf.Lerp(radii[i0], radii[(i0 + 1) % radii.Length], a - Mathf.Floor(a));
                Color32 c;
                if (r > edge) c = new Color32(0, 0, 0, 0);
                else if (r > edge - rim) c = new Color32(38, 39, 43, 255);
                else c = new Color32(255, 255, 255, 255);
                pixels[y * size + x] = c;
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

#if UNITY_EDITOR
        /// <summary>Editor only: wiring from the intro scene builder.</summary>
        public void Configure(TMP_Text slateTop, TMP_Text slateBottom, TMP_Text[] words, RawImage[] bursts, RawImage[] burstShadows, RawImage glasses,
            Volume blur, RawImage iris, Image tint, Image fade, Image flash, TMP_Text title)
        {
            _slateTop = slateTop;
            _slateBottom = slateBottom;
            _words = words;
            _bursts = bursts;
            _burstShadows = burstShadows;
            _glasses = glasses;
            _blur = blur;
            _iris = iris;
            _tint = tint;
            _fade = fade;
            _flash = flash;
            _title = title;
        }
#endif
    }
}
