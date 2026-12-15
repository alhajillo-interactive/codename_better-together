using UnityEngine;

namespace BetterTogether.UI
{
    /// <summary>One glyph per kind of ping, so the marker does not rely on colour alone (B2.5, accessibility).</summary>
    public enum PingGlyph : byte
    {
        /// <summary>The camper (an eye).</summary>
        Eye,
        /// <summary>A place (an arrow down).</summary>
        ArrowDown,
        /// <summary>An object (an open hand).</summary>
        Hand,
        /// <summary>A request to the bots, and the badge of a bot that asks for help (a raised hand).</summary>
        RaisedHand,
    }

    /// <summary>
    /// The four ping glyphs, drawn once at run time from simple shapes (no art asset needed): a white fill with an aubergine outline, so a tint
    /// recolours the fill and the outline stays dark. Sprites are cached for the session and do not allocate after the first use.
    /// </summary>
    public static class PingGlyphs
    {
        private const int Size = 64;
        private const float PixelSize = 2f / Size;
        private const float OutlineWidth = 0.09f;

        private static readonly Sprite[] Sprites = new Sprite[4];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            // The textures are HideAndDontSave, so they would outlive a session: destroy them before forgetting them.
            for (var i = 0; i < Sprites.Length; i++)
            {
                if (Sprites[i] == null)
                    continue;

                var texture = Sprites[i].texture;
                if (Application.isPlaying)
                {
                    Object.Destroy(Sprites[i]);
                    Object.Destroy(texture);
                }
                else
                {
                    Object.DestroyImmediate(Sprites[i]);
                    Object.DestroyImmediate(texture);
                }

                Sprites[i] = null;
            }
        }

        /// <summary>The sprite of a glyph (64 px, 64 pixels per unit, pivot at the centre).</summary>
        public static Sprite Get(PingGlyph glyph)
        {
            var index = (int)glyph;
            if (Sprites[index] == null)
                Sprites[index] = Build(glyph);

            return Sprites[index];
        }

        private static Sprite Build(PingGlyph glyph)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "PingGlyph_" + glyph,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };

            var fill = Color.white; // ui-color-ok: white is the untinted multiplier of a sprite, not a themed colour
            var outline = UiTheme.Safe.aubergine;
            var pixels = new Color32[Size * Size];
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var p = new Vector2((x + 0.5f) * PixelSize - 1f, (y + 0.5f) * PixelSize - 1f);
                    var d = Distance(glyph, p);
                    var inner = Mathf.Clamp01(0.5f - d / PixelSize);
                    var outer = Mathf.Clamp01(0.5f + (OutlineWidth - d) / PixelSize);
                    var color = Color.Lerp(outline, fill, inner);
                    color.a = outer;
                    pixels[y * Size + x] = color;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), Size);
        }

        // Signed distance to the glyph in a [-1, 1] square: negative inside.
        private static float Distance(PingGlyph glyph, Vector2 p)
        {
            switch (glyph)
            {
                case PingGlyph.Eye:
                {
                    var almond = Mathf.Max(Circle(p, new Vector2(0f, -0.55f), 0.95f), Circle(p, new Vector2(0f, 0.55f), 0.95f));
                    var withPupil = Mathf.Max(almond, -Circle(p, Vector2.zero, 0.3f));
                    return Mathf.Min(withPupil, Circle(p, Vector2.zero, 0.13f));
                }
                case PingGlyph.ArrowDown:
                {
                    var stem = Box(p, new Vector2(0f, 0.35f), new Vector2(0.2f, 0.45f));
                    var head = Convex(p, new Vector2(-0.7f, 0f), new Vector2(0f, -0.8f), new Vector2(0.7f, 0f));
                    return Mathf.Min(stem, head);
                }
                case PingGlyph.Hand:
                    return Hand(p, 1f, 0f);
                default:
                {
                    var hand = Hand(p, 0.78f, 0.2f);
                    var forearm = Box(p, new Vector2(0f, -0.78f), new Vector2(0.27f, 0.22f));
                    var left = Segment(p, new Vector2(-0.84f, 0.5f), new Vector2(-0.72f, 0.78f)) - 0.06f;
                    var right = Segment(p, new Vector2(0.84f, 0.5f), new Vector2(0.72f, 0.78f)) - 0.06f;
                    return Mathf.Min(Mathf.Min(hand, forearm), Mathf.Min(left, right));
                }
            }
        }

        // Open hand, fingers up: a palm, four capsule fingers and a thumb. Drawn in a space scaled by 1 / scale and moved up by lift.
        private static float Hand(Vector2 p, float scale, float lift)
        {
            var q = new Vector2(p.x / scale, (p.y - lift) / scale);
            var palm = Box(q, new Vector2(0f, -0.25f), new Vector2(0.48f, 0.42f));
            var d = palm;
            d = Mathf.Min(d, Segment(q, new Vector2(-0.36f, 0.05f), new Vector2(-0.36f, 0.44f)) - 0.11f);
            d = Mathf.Min(d, Segment(q, new Vector2(-0.12f, 0.05f), new Vector2(-0.12f, 0.64f)) - 0.11f);
            d = Mathf.Min(d, Segment(q, new Vector2(0.12f, 0.05f), new Vector2(0.12f, 0.69f)) - 0.11f);
            d = Mathf.Min(d, Segment(q, new Vector2(0.36f, 0.05f), new Vector2(0.36f, 0.54f)) - 0.11f);
            d = Mathf.Min(d, Segment(q, new Vector2(-0.45f, -0.3f), new Vector2(-0.72f, 0.0f)) - 0.12f);
            return d * scale;
        }

        private static float Circle(Vector2 p, Vector2 center, float radius) => (p - center).magnitude - radius;

        private static float Box(Vector2 p, Vector2 center, Vector2 half)
        {
            var q = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - half;
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f);
        }

        private static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        // Convex triangle given in any winding: the largest signed distance to its three edge lines (exact inside, a little short outside).
        private static float Convex(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            var winding = Mathf.Sign((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));
            return Mathf.Max(Edge(p, a, b, winding), Mathf.Max(Edge(p, b, c, winding), Edge(p, c, a, winding)));
        }

        private static float Edge(Vector2 p, Vector2 a, Vector2 b, float winding)
        {
            var edge = b - a;
            var outward = new Vector2(edge.y, -edge.x).normalized * winding;
            return Vector2.Dot(p - a, outward);
        }
    }
}
