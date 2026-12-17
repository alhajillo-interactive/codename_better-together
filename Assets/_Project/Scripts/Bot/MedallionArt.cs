using UnityEngine;
using UnityEngine.Rendering;

namespace BetterTogether.Bot
{
    /// <summary>
    /// The prank medallion's art, baked once in code from the camper's face sprites (Resources/CampistaMolesto, CampistaEnojado,
    /// CampistaFurioso, the same faces as the anger meter): a dark outline, a lilac stone ring in blocks, moss on top and a parchment
    /// disc with the face cropped to a circle (Figma "Bosque mágico" palette, Docs: figma-linea-grafica.md). The face textures are not
    /// readable, so they are copied through the GPU once. Without a graphics device or without the faces, the medallion keeps a
    /// plain parchment disc. Shared by every medallion; nothing is rebuilt per match.
    /// </summary>
    public static class MedallionArt
    {
        private const int Size = 256;
        // The circle is a bit smaller than the texture so the moss can stick out over the rim.
        private const float CircleFill = 0.9f;
        private const float OutlineFrom = 0.93f;
        private const float StoneFrom = 0.8f;
        private const float RimFrom = 0.77f;
        // Where the face sits in the portrait (296x512, face at the bottom): centre (u, v) and the half width of the crop in u and v.
        private const float FaceU = 0.5f;
        private const float FaceV = 0.2625f;
        private const float FaceHalfU = 0.432f;
        private const float FaceHalfV = 0.25f;

        private static readonly string[] FaceNames = { "CampistaMolesto", "CampistaEnojado", "CampistaFurioso" };
        private static readonly Color32 Outline = new(61, 56, 82, 255);
        private static readonly Color32 Stone = new(124, 115, 168, 255);
        private static readonly Color32 StoneDark = new(88, 80, 128, 255);
        private static readonly Color32 Parchment = new(248, 212, 188, 255);
        private static readonly Color32 Moss = new(150, 190, 70, 255);
        private static readonly Color32 MossDark = new(86, 120, 42, 255);

        /// <summary>Width of the medallion sprite in units: the stone circle is one unit across.</summary>
        public const float BodyUnits = 1f / CircleFill;

        private static Sprite[] _faces;

        public static Sprite Pill { get; private set; }

        public static Sprite Face(int tier) => _faces[Mathf.Clamp(tier, 0, _faces.Length - 1)];

        public static void Build()
        {
            if (_faces != null)
                return;

            _faces = new Sprite[FaceNames.Length];
            var canRead = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            for (var i = 0; i < FaceNames.Length; i++)
            {
                var source = canRead ? Resources.Load<Sprite>(FaceNames[i]) : null;
                Color32[] pixels = null;
                int w = 0, h = 0;
                if (source != null)
                    pixels = ReadSprite(source, out w, out h);
                var tex = Bake(pixels, w, h, i);
                tex.name = "Medallon" + FaceNames[i];
                _faces[i] = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size * CircleFill);
            }

            Pill = Sprite.Create(DrawPill(64, 32), new Rect(0, 0, 64, 32), new Vector2(0.5f, 0.5f), 88f, 0, SpriteMeshType.FullRect,
                new Vector4(15f, 15f, 15f, 15f));
        }

        // The portrait as pixels: blitted to a render texture and read back (the imported texture is compressed and not readable).
        private static Color32[] ReadSprite(Sprite sprite, out int width, out int height)
        {
            var source = sprite.texture;
            var rect = sprite.textureRect;
            width = Mathf.RoundToInt(rect.width);
            height = Mathf.RoundToInt(rect.height);
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var read = new Texture2D(width, height, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(rect.x, rect.y, width, height), 0, 0);
            read.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            var pixels = read.GetPixels32();
            Object.Destroy(read);
            return pixels;
        }

        private static Texture2D Bake(Color32[] face, int faceWidth, int faceHeight, int tier)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Size * Size];
            var half = Size * 0.5f;
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var nx = ((x + 0.5f) / half - 1f) / CircleFill;
                    var ny = ((y + 0.5f) / half - 1f) / CircleFill;
                    var d = Mathf.Sqrt(nx * nx + ny * ny);
                    Color color;
                    if (d > 1f)
                    {
                        color = Color.clear;
                    }
                    else if (d > OutlineFrom)
                    {
                        color = Outline;
                    }
                    else if (d > StoneFrom)
                    {
                        // Stone blocks: twelve around the ring with dark seams, lit from above.
                        var angle = Mathf.Atan2(ny, nx) / (2f * Mathf.PI) + 0.5f;
                        var block = angle * 12f - Mathf.Floor(angle * 12f);
                        var seam = block < 0.05f || block > 0.95f;
                        color = seam ? (Color)StoneDark : Color.Lerp(StoneDark, Stone, 0.55f + 0.45f * ny);
                    }
                    else if (d > RimFrom)
                    {
                        color = Outline;
                    }
                    else
                    {
                        color = Parchment;
                        if (face != null)
                        {
                            var u = FaceU + nx / RimFrom * FaceHalfU;
                            var v = FaceV + ny / RimFrom * FaceHalfV;
                            var sample = Sample(face, faceWidth, faceHeight, u, v);
                            color = Color.Lerp(color, new Color(sample.r, sample.g, sample.b, 1f), sample.a);
                        }
                        // A soft inner shadow under the rim.
                        color = Color.Lerp(color, Outline, Mathf.Clamp01((d - 0.68f) / 0.09f) * 0.25f);
                    }

                    // Antialiased outer edge.
                    color.a *= Mathf.Clamp01((1f - d) * half * CircleFill);
                    pixels[y * Size + x] = Mossy(nx, ny, color);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        // Moss tufts along the top of the ring (over the stone, sticking out a little).
        private static Color32 Mossy(float nx, float ny, Color under)
        {
            for (var i = 0; i < 9; i++)
            {
                var angle = Mathf.Deg2Rad * (52f + i * 9.5f);
                var r = i % 2 == 0 ? 0.085f : 0.07f;
                var cx = Mathf.Cos(angle) * 0.92f;
                var cy = Mathf.Sin(angle) * 0.92f + (i % 2 == 0 ? 0.015f : 0f);
                var dx = nx - cx;
                var dy = ny - cy;
                var d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d <= r)
                    return d > r - 0.022f ? (Color)MossDark : Color.Lerp(Moss, Color.white, Mathf.Clamp01(dy / r) * 0.25f);
            }
            return under;
        }

        private static Color Sample(Color32[] pixels, int width, int height, float u, float v)
        {
            if (u < 0f || u > 1f || v < 0f || v > 1f)
                return Color.clear;
            var fx = u * (width - 1);
            var fy = v * (height - 1);
            var x0 = (int)fx;
            var y0 = (int)fy;
            var x1 = Mathf.Min(x0 + 1, width - 1);
            var y1 = Mathf.Min(y0 + 1, height - 1);
            var tx = fx - x0;
            var ty = fy - y0;
            var a = Color.Lerp(pixels[y0 * width + x0], pixels[y0 * width + x1], tx);
            var b = Color.Lerp(pixels[y1 * width + x0], pixels[y1 * width + x1], tx);
            return Color.Lerp(a, b, ty);
        }

        // A white rounded pill with a dark rim, tinted at runtime (9-sliced, so it stretches to the text).
        private static Texture2D DrawPill(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var r = height * 0.5f;
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var px = x + 0.5f;
                    var py = y + 0.5f;
                    var cx = Mathf.Clamp(px, r, width - r);
                    var d = Mathf.Sqrt((px - cx) * (px - cx) + (py - r) * (py - r));
                    var a = Mathf.Clamp01(r - d);
                    var rim = d > r - 3f ? 0.45f : 1f;
                    tex.SetPixel(x, y, new Color(rim, rim, rim, a));
                }
            }
            tex.Apply(false, true);
            return tex;
        }
    }
}
