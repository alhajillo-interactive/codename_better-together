using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// Round sprites baked once at runtime. They stand in for an Image whose sprite asset is missing from the project: such an
    /// Image draws a plain tinted square (the anger meter's heat glow, steam and bubbles showed as coloured boxes that way).
    /// </summary>
    public static class SoftSprites
    {
        private const int Size = 64;

        private static Sprite _glow;
        private static Sprite _ball;
        private static Sprite _lock;

        /// <summary>A soft white halo that fades to nothing at the rim (tint it with the Image colour).</summary>
        public static Sprite Glow => _glow != null ? _glow : _glow = Bake("SoftGlow", false);

        /// <summary>A white disc with a soft edge and a small highlight, for bubbles.</summary>
        public static Sprite Ball => _ball != null ? _ball : _ball = Bake("SoftBall", true);

        /// <summary>A white padlock with a dark keyhole (tint it), for the anger meter's barrier.</summary>
        public static Sprite Lock => _lock != null ? _lock : _lock = BakeLock();

        /// <summary>Gives the image <paramref name="fallback"/> when its sprite is missing. True when it had to.</summary>
        public static bool Patch(Image image, Sprite fallback)
        {
            if (image == null || image.sprite != null) return false;
            image.sprite = fallback;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            return true;
        }

        private static Sprite BakeLock()
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "SoftLock",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[Size * Size];
            const float cx = 31.5f;
            const float shackleY = 36f;
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    float a = 0f;
                    var v = 1f;
                    // The body: a rounded block in the lower part, lighter at the top.
                    var bx = Mathf.Max(Mathf.Abs(x - cx) - 15f, 0f);
                    var by = Mathf.Max(Mathf.Abs(y - 20f) - 11f, 0f);
                    var body = 4f - Mathf.Sqrt(bx * bx + by * by);
                    if (body > -1f)
                    {
                        a = Mathf.Clamp01(body + 1f);
                        v = 0.78f + 0.22f * Mathf.Clamp01((y - 9f) / 26f);
                        // The keyhole: a round hole over a short slot.
                        var kx = x - cx;
                        var ky = y - 23f;
                        if (kx * kx + ky * ky < 16f || Mathf.Abs(kx) < 1.6f && y > 13f && y < 23f)
                            v = 0.3f;
                    }
                    else
                    {
                        // The shackle: half a ring over the body.
                        var dx = x - cx;
                        var dy = y - shackleY;
                        var r = Mathf.Sqrt(dx * dx + dy * dy);
                        var ring = 4.5f - Mathf.Abs(r - 13f);
                        if (y >= 28f && (dy >= 0f || Mathf.Abs(Mathf.Abs(dx) - 13f) < 4.5f) && ring > -1f)
                        {
                            a = Mathf.Clamp01(ring + 1f);
                            v = 0.85f;
                        }
                    }

                    var c = (byte)Mathf.RoundToInt(255f * v);
                    pixels[y * Size + x] = new Color32(c, c, c, (byte)Mathf.RoundToInt(255f * a));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
        }

        private static Sprite Bake(string name, bool ball)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[Size * Size];
            var c = (Size - 1) * 0.5f;
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var dx = (x - c) / c;
                    var dy = (y - c) / c;
                    var d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a;
                    var shade = 1f;
                    if (ball)
                    {
                        // Solid disc with a one-pixel soft rim, a bit darker at the bottom and a highlight top left.
                        a = Mathf.Clamp01((1f - d) * c);
                        shade = 0.8f + 0.2f * Mathf.Clamp01(0.5f + dy * 0.5f);
                        var hx = dx + 0.35f;
                        var hy = dy - 0.35f;
                        if (hx * hx + hy * hy < 0.06f) shade = 1f;
                    }
                    else
                    {
                        a = d >= 1f ? 0f : Mathf.Pow(1f - d, 2f);
                    }

                    var v = (byte)Mathf.RoundToInt(255f * shade);
                    pixels[y * Size + x] = new Color32(v, v, v, (byte)Mathf.RoundToInt(255f * a));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
        }
    }
}
