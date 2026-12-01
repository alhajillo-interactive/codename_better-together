// V2 editor tool: the gnomes' gallery of deeds (Bryan 2026-12-01: "los letreros son el corazón de este lugar ... como tesoros de
// los gnomos, como cuadros de conquistadores"). Big framed paintings without words, one or more per mechanic, hung over the
// stations of the practice circuit and over the door; a brass plate under each shows the key for keyboard or gamepad
// (InputPromptSign). The pictures are painted by code (signed distances, ligne claire: ink outline, flat colour, a shade
// crescent and a light rim) into PNGs, so the room can be rebuilt from scratch like everything else.
using System.Collections.Generic;
using BetterTogether.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>What a painting of the gallery shows.</summary>
    internal enum Deed { Jump, Climb, Boost, Mark, Door, Squash }

    internal static partial class BurrowLayout
    {
        /// <summary>
        /// The gallery (door layout): deed, wall angle, centre height, width, height and the input action on its plate (null: none).
        /// North wall between the buttresses at 22, 95 and 128; the lunette over the door; a small one by the ledge.
        /// </summary>
        internal static readonly (Deed deed, float angle, float y, float width, float height, string action)[] Gallery =
        {
            // Bryan 2026-12-01: big, and above every station (their bottoms at 1.27 m, the stump tops at 1.2 m), so nothing
            // stands in front of them; the stations sit right under their painting.
            (Deed.Boost, 39.2f, 1.82f, 1.5f, 1.1f, "Boost"),
            (Deed.Mark, 58.75f, 1.78f, 1.1f, 0.82f, "Ping"),
            (Deed.Climb, 78.3f, 1.82f, 1.5f, 1.1f, "Attack"),
            (Deed.Jump, 111.5f, 1.82f, 1.5f, 1.1f, "Jump"),
            (Deed.Door, 340f, 2.13f, 1.3f, 0.62f, null),
            (Deed.Squash, LedgeAngle + 2f, 1.36f, 0.62f, 0.46f, null),
        };

        /// <summary>Keep-out circles (angle, y, radius) that cover a painting and its plate, for the roots and the rock.</summary>
        internal static IEnumerable<(float angle, float y, float radius)> GalleryKeepOuts()
        {
            foreach (var (_, angle, y, width, height, action) in Gallery)
            {
                var r = height * 0.62f;
                var step = Mathf.Max(0f, width * 0.5f - r * 0.7f) / InnerRadius * Mathf.Rad2Deg;
                foreach (var k in new[] { -1f, 0f, 1f })
                    yield return (angle + k * step, y, r);
                if (action != null)
                    yield return (angle, y - height * 0.5f - 0.1f, 0.22f);
            }
        }
    }

    internal static partial class AlturasDressing
    {
        private static Material _frameGold, _frameBack, _plateBrass;

        /// <summary>Hangs the gallery (door layout).</summary>
        private static void BurrowGallery(Transform house)
        {
            _frameGold ??= WarmMat("MadrigueraMarcoOro", "#FFD870", "#B8702C");
            _frameBack ??= WarmMat("MadrigueraMarcoFondo", "#6A3A22", "#341A16");
            _plateBrass ??= WarmMat("MadrigueraPlaca", "#E8B866", "#7A4A26");
            var gallery = new GameObject("GaleriaHazanas").transform;
            gallery.SetParent(house);
            foreach (var (deed, angle, y, width, height, action) in BurrowLayout.Gallery)
                Painting(gallery, deed, angle, y, width, height, action);
        }

        /// <summary>Door layout: the hatch sealed by a big amber cluster that glows over the room (Bryan: "más ámbar que ilumine").</summary>
        private static void AmberSkylight(Transform house)
        {
            var c = BurrowLayout.Centre;
            var top = BurrowLayout.HatchTop;
            var r = BurrowLayout.HatchRadius + 0.14f;
            var plug = new GameObject("TapaAmbar").transform;
            plug.SetParent(house);
            plug.position = c + Vector3.up * top;
            // A hanging drop of amber filling the shaft, its belly under the rim.
            S.Spawn(plug, "Gota", PlantMeshFactory.Lathe("Madriguera_TapaAmbar", new[]
            {
                new Vector2(0f, -0.62f), new Vector2(r * 0.35f, -0.58f), new Vector2(r * 0.8f, -0.44f), new Vector2(r * 1.02f, -0.26f), new Vector2(r * 0.98f, -0.08f),
                new Vector2(r * 0.9f, 0.12f), new Vector2(0f, 0.16f),
            }, 28, 0.06f, 7), _burrowAmber, Vector3.zero, Quaternion.identity, 1f, local: true);
            var random = new System.Random(808);
            for (var i = 0; i < 14; i++)
            {
                var a = (float)random.NextDouble() * Mathf.PI * 2f;
                var d = r * (0.75f + (float)random.NextDouble() * 0.6f);
                var y = -0.05f - (float)random.NextDouble() * 0.45f;
                Ball(plug, "Ambar", plug.TransformPoint(new Vector3(Mathf.Cos(a) * d, y, Mathf.Sin(a) * d)), 0.05f + (float)random.NextDouble() * 0.09f, _burrowAmber);
            }

            // Drips hanging under it.
            for (var i = 0; i < 6; i++)
            {
                var a = i * Mathf.PI / 3f + 0.4f;
                var p = plug.TransformPoint(new Vector3(Mathf.Cos(a) * r * 0.55f, -0.5f - (i % 3) * 0.08f, Mathf.Sin(a) * r * 0.55f));
                Ball(plug, "GotaColgante", p, 0.035f + (i % 2) * 0.015f, _burrowAmber);
            }

            // One soft halo (a bigger one blinded the room) and the amber pool on the floor around the pillar.
            HaloAt(plug, plug.position + Vector3.down * 0.4f, 0.7f, _haloHoney);
            FloorPool(plug, c + Vector3.up * 0.03f, 2.2f, _poolAmber);
        }

        private static void Painting(Transform parent, Deed deed, float angle, float y, float w, float h, string action)
        {
            var face = BurrowLayout.WallSurface(angle, y) - 0.06f;
            var root = new GameObject($"Cuadro_{deed}").transform;
            root.SetParent(parent);
            // Local +Z faces the room; hung with the top leaning out a little, like a painting on a cord.
            root.SetPositionAndRotation(BurrowLayout.At(face, angle, y), Quaternion.Euler(0f, BurrowLayout.Outward(angle) + 180f, 0f) * Quaternion.Euler(-5f, 0f, 0f));
            var seed = (int)deed * 7 + 3;
            // Dark backing board, the painted canvas, the gilded root frame with its inner lip, corner acorns and the amber crest.
            BakeLight(S.Spawn(root, "Fondo", Plaque($"Madriguera_CuadroFondo{(int)deed}", w + 0.08f, h + 0.08f, 0.04f, 0.05f, seed), _frameBack, Vector3.zero,
                Quaternion.identity, 1f, local: true));
            var canvas = S.Spawn(root, "Lienzo", Panel("Madriguera_CuadroLienzo", w - 0.06f, h - 0.06f), DeedMaterial(deed, w / h), new Vector3(0f, 0f, 0.022f),
                Quaternion.identity, 1f, local: true);
            canvas.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var frame = FrameSpine(w, h, 0.07f, seed);
            BakeLight(S.Spawn(root, "Marco", PlantMeshFactory.Tube($"Madriguera_CuadroMarco{(int)deed}", frame, FrameRadii(frame.Count, 0.05f, seed), 10), _burrowGold,
                new Vector3(0f, 0f, 0.03f), Quaternion.identity, 1f, local: true));
            var lip = FrameSpine(w - 0.075f, h - 0.075f, 0.04f, seed + 1);
            S.Spawn(root, "Filete", PlantMeshFactory.Tube($"Madriguera_CuadroFilete{(int)deed}", lip, FrameRadii(lip.Count, 0.012f, seed + 1), 6), _inBeam,
                new Vector3(0f, 0f, 0.03f), Quaternion.identity, 1f, local: true);
            foreach (var (sx, sy) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
                Ball(root, "Bellota", root.TransformPoint(new Vector3(sx * (w * 0.5f + 0.005f), sy * (h * 0.5f + 0.005f), 0.06f)), 0.032f, _frameGold);
            var crest = Mathf.Clamp(w * 0.06f, 0.035f, 0.07f);
            Ball(root, "Ambar", root.TransformPoint(new Vector3(0f, h * 0.5f + crest * 0.6f, 0.06f)), crest, _burrowAmber);
            foreach (var side in new[] { -1f, 1f })
                S.Spawn(root, "Hoja", PlantMeshFactory.Tube($"Madriguera_CuadroHoja{(side < 0 ? "I" : "D")}",
                        new[] { new Vector3(0f, 0f, 0f), new Vector3(side * crest * 1.4f, crest * 0.5f, 0.01f), new Vector3(side * crest * 2.6f, crest * 0.2f, 0.02f) },
                        new[] { 0.012f, 0.022f, 0.004f }, 6), _burrowMoss, new Vector3(0f, h * 0.5f + crest * 0.5f, 0.055f), Quaternion.identity, 1f, local: true);

            // A warm aura on the wall around the frame: the paintings are the brightest, first thing in the room.
            var aura = GameObject.CreatePrimitive(PrimitiveType.Quad);
            aura.name = "Aura";
            Object.DestroyImmediate(aura.GetComponent<Collider>());
            aura.transform.SetParent(root, false);
            aura.transform.localPosition = new Vector3(0f, 0f, -0.02f);
            aura.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            aura.transform.localScale = new Vector3(w + 0.9f, h + 0.8f, 1f);
            var auraRenderer = aura.GetComponent<MeshRenderer>();
            auraRenderer.sharedMaterial = _poolHoney;
            auraRenderer.shadowCastingMode = ShadowCastingMode.Off;
            auraRenderer.receiveShadows = false;

            if (action == null)
                return;
            // The key lives inside the painting: a painted gold medallion at the key moment holds the badge (keyboard or gamepad).
            var slot = DeedPainter.KeySlot(deed, w / h);
            var cw = w - 0.06f;
            var ch = h - 0.06f;
            var at = new Vector3((0.5f - slot.uv.x) * cw, (slot.uv.y - 0.5f) * ch, 0.03f);
            KeyBadge(root, action, at);
            var badge = slot.radius * ch * 2f * 0.72f / 0.13f;
            foreach (var name in new[] { "Teclado", "Mando" })
            {
                var t = root.Find(name);
                if (t != null)
                    t.localScale = Vector3.one * badge;
            }
        }

        /// <summary>A closed spine around a rounded rectangle (w x h, corner radius rc), a little uneven like carved root.</summary>
        private static List<Vector3> FrameSpine(float w, float h, float rc, int seed)
        {
            var spine = new List<Vector3>();
            Vector2[] corners = { new(w / 2 - rc, h / 2 - rc), new(-w / 2 + rc, h / 2 - rc), new(-w / 2 + rc, -h / 2 + rc), new(w / 2 - rc, -h / 2 + rc) };
            for (var c = 0; c < 4; c++)
            {
                for (var i = 0; i <= 5; i++)
                {
                    var a = (c * 90f + i * 18f) * Mathf.Deg2Rad;
                    var p = corners[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rc;
                    spine.Add(new Vector3(p.x, p.y, 0.006f * Mathf.Sin(c * 1.7f + i + seed)));
                }

                // Points along the straight side to the next corner, with a gentle carved wave.
                var from = corners[c] + new Vector2(Mathf.Cos((c + 1) * 90f * Mathf.Deg2Rad), Mathf.Sin((c + 1) * 90f * Mathf.Deg2Rad)) * rc;
                var next = corners[(c + 1) % 4];
                var to = next + new Vector2(Mathf.Cos((c + 1) * 90f * Mathf.Deg2Rad), Mathf.Sin((c + 1) * 90f * Mathf.Deg2Rad)) * rc;
                for (var i = 1; i < 6; i++)
                {
                    var t = i / 6f;
                    var p = Vector2.Lerp(from, to, t);
                    spine.Add(new Vector3(p.x, p.y, 0.008f * Mathf.Sin(t * 9f + seed + c)));
                }
            }

            spine.Add(spine[0]);
            return spine;
        }

        private static List<float> FrameRadii(int count, float radius, int seed)
        {
            var radii = new List<float>(count);
            for (var i = 0; i < count; i++)
            {
                var knot = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(i * 0.9f + seed)), 10f);
                radii.Add(radius * (0.9f + 0.12f * Mathf.Sin(i * 0.37f + seed) + 0.4f * knot));
            }

            radii[^1] = radii[0];
            return radii;
        }

        private static Material DeedMaterial(Deed deed, float aspect)
        {
            var texture = SignPainter.Save($"{SignFolder}/T_Cuadro_{deed}.png", DeedPainter.Paint(deed, aspect));
            var material = WarmMat($"MadrigueraCuadro{deed}", "#FFFFFF", "#E2CCB8");
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_MottleStrength", 0.03f);
            material.SetFloat("_RimDarken", 0f);
            material.SetFloat("_LightInfluence", 0.15f);
            return material;
        }
    }

    /// <summary>
    /// Paints the deeds: a warm burrow interior, panels split by painted roots with gold pips (1, 2, 3: no words), gnomes in
    /// several poses with a shade crescent and a light rim, sparkles on the key moment, motion lines and arrows.
    /// </summary>
    internal static class DeedPainter
    {
        private static readonly Color Ink = new(0.16f, 0.12f, 0.2f);
        private static readonly Color Hat = new(0.82f, 0.2f, 0.16f);
        private static readonly Color Coat = new(0.24f, 0.36f, 0.68f);
        private static readonly Color Beard = new(0.98f, 0.95f, 0.88f);
        private static readonly Color Skin = new(0.96f, 0.72f, 0.56f);
        private static readonly Color Boot = new(0.36f, 0.22f, 0.14f);
        private static readonly Color Wood = new(0.74f, 0.47f, 0.26f);
        private static readonly Color WoodLight = new(0.95f, 0.78f, 0.5f);
        private static readonly Color Gold = new(1f, 0.78f, 0.25f);
        private static readonly Color Cyan = new(0.32f, 0.88f, 0.98f);
        private static readonly Color Leaf = new(0.45f, 0.62f, 0.28f);

        internal enum Pose { Stand, Crouch, ArmsUp, Jump, Fly, Point, Run }

        private sealed class Canvas
        {
            public readonly int W, H;
            public readonly Color[] Px;
            public Canvas(int w, int h)
            {
                W = w;
                H = h;
                Px = new Color[w * h];
            }

            public void Fill(System.Func<Vector2, float> sdf, Color colour, float grow = 0f, Rect? area = null)
            {
                var b = area ?? new Rect(0, 0, W, H);
                int x0 = Mathf.Max(0, (int)b.xMin - 10), x1 = Mathf.Min(W, (int)b.xMax + 10);
                int y0 = Mathf.Max(0, (int)b.yMin - 10), y1 = Mathf.Min(H, (int)b.yMax + 10);
                for (var y = y0; y < y1; y++)
                for (var x = x0; x < x1; x++)
                {
                    var d = sdf(new Vector2(x + 0.5f, y + 0.5f)) - grow;
                    var cover = Mathf.Clamp01(0.5f - d / 1.3f);
                    if (cover <= 0f)
                        continue;
                    var i = y * W + x;
                    Px[i] = Color.Lerp(Px[i], colour, cover * colour.a);
                }
            }

            /// <summary>Ligne claire shape: ink outline, flat colour, a shade crescent (lower right) and a light rim (upper left).</summary>
            public void Shape(System.Func<Vector2, float> sdf, Color colour, float line, Rect area, float shade = 0.18f)
            {
                Fill(sdf, Ink, line, area);
                Fill(sdf, colour, 0f, area);
                var off = Mathf.Max(3f, area.width * 0.06f);
                Fill(p => Mathf.Max(sdf(p), -sdf(p + new Vector2(-off, off))), Color.Lerp(colour, new Color(0.3f, 0.15f, 0.35f), shade), 0f, area);
                Fill(p => Mathf.Max(sdf(p), -sdf(p + new Vector2(off * 0.5f, -off * 0.5f))), Color.Lerp(colour, Color.white, 0.22f) * new Color(1, 1, 1, 0.8f), 0f, area);
            }
        }

        private static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;
        private static float Ellipse(Vector2 p, Vector2 c, Vector2 r)
        {
            var q = new Vector2((p.x - c.x) / r.x, (p.y - c.y) / r.y);
            return (q.magnitude - 1f) * Mathf.Min(r.x, r.y);
        }

        private static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude - r;
        }

        private static float Box(Vector2 p, Vector2 c, Vector2 half, float round)
        {
            var d = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + Vector2.one * round;
            return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - round;
        }

        private static float Triangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            var pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            var pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            var pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            var s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            var d = Mathf.Min(Mathf.Min(Vector2.Dot(pq0, pq0), Vector2.Dot(pq1, pq1)), Vector2.Dot(pq2, pq2));
            var sg = Mathf.Min(Mathf.Min(s * (v0.x * e0.y - v0.y * e0.x), s * (v1.x * e1.y - v1.y * e1.x)), s * (v2.x * e2.y - v2.y * e2.x));
            return -Mathf.Sqrt(d) * Mathf.Sign(sg);
        }

        private static float Hash(float x, float y)
        {
            var h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        // ---------------- scenery ----------------

        /// <summary>Warm burrow interior: ochre glow in the middle, dark toasted edges, brush dabs, a floor band.</summary>
        private static void Backdrop(Canvas c, Rect r, int seed, bool night = false)
        {
            var top = night ? new Color(0.22f, 0.2f, 0.42f) : new Color(0.5f, 0.27f, 0.16f);
            var mid = night ? new Color(0.5f, 0.42f, 0.7f) : new Color(0.93f, 0.66f, 0.38f);
            var floor = new Color(0.45f, 0.28f, 0.18f);
            for (var y = (int)r.yMin; y < (int)r.yMax; y++)
            for (var x = (int)r.xMin; x < (int)r.xMax; x++)
            {
                var u = (x - r.xMin) / r.width;
                var v = (y - r.yMin) / r.height;
                var glow = Mathf.Clamp01(1f - new Vector2((u - 0.5f) * 1.3f, (v - 0.55f) * 1.6f).magnitude);
                var col = Color.Lerp(top, mid, glow);
                if (v < 0.2f)
                    col = Color.Lerp(floor, col, Mathf.SmoothStep(0.15f, 0.21f, v));
                // Brush dabs.
                var dab = Hash(Mathf.Floor(x / 14f) + seed, Mathf.Floor(y / 9f));
                col *= 0.94f + 0.1f * dab;
                col.a = 1f;
                c.Px[y * c.W + x] = col;
            }

            // Roots hanging from the top edge, grass tufts on the floor band.
            var rand = new System.Random(seed);
            for (var i = 0; i < 4; i++)
            {
                var x = r.xMin + (float)rand.NextDouble() * r.width;
                var len = r.height * (0.12f + (float)rand.NextDouble() * 0.15f);
                var a = new Vector2(x, r.yMax);
                var b = new Vector2(x + ((float)rand.NextDouble() - 0.5f) * 30f, r.yMax - len);
                c.Fill(p => Capsule(p, a, b, 6f), new Color(0.38f, 0.22f, 0.15f), 0f, new Rect(Mathf.Min(a.x, b.x) - 20, b.y - 10, 60, len + 20));
            }

            for (var i = 0; i < 10; i++)
            {
                var x = r.xMin + 20 + (float)rand.NextDouble() * (r.width - 40);
                var y0 = r.yMin + r.height * 0.18f;
                var tuft = new Vector2(x, y0);
                c.Fill(p => Mathf.Min(Triangle(p, tuft + new Vector2(-8, 0), tuft + new Vector2(0, 0), tuft + new Vector2(-12, 22)),
                    Triangle(p, tuft + new Vector2(-2, 0), tuft + new Vector2(6, 0), tuft + new Vector2(6, 26))), Leaf * new Color(1, 1, 1, 0.8f), 0f,
                    new Rect(x - 20, y0 - 5, 40, 40));
            }
        }

        /// <summary>Splits the picture into n panels with painted root dividers and gold pips (1, 2, 3...) in each top left corner.</summary>
        private static Rect[] Panels(Canvas c, int n, int seed, bool[] night = null)
        {
            var rects = new Rect[n];
            for (var i = 0; i < c.Px.Length; i++)
                c.Px[i] = new Color(0.42f, 0.25f, 0.15f);
            const float border = 26f;
            const float gap = 22f;
            var w = (c.W - border * 2 - gap * (n - 1)) / n;
            for (var i = 0; i < n; i++)
            {
                rects[i] = new Rect(border + i * (w + gap), border, w, c.H - border * 2);
                Backdrop(c, rects[i], seed + i * 13, night != null && night[i]);
            }

            // Root dividers and the outer root border.
            var outer = new Rect(border, border, c.W - border * 2, c.H - border * 2);
            c.Fill(p => Mathf.Abs(Box(p, outer.center, outer.size * 0.5f + Vector2.one * 6f, 18f)) - 9f, Ink, 0f);
            c.Fill(p => Mathf.Abs(Box(p, outer.center, outer.size * 0.5f + Vector2.one * 6f, 18f)) - 6f, Wood, 0f);
            for (var i = 1; i < n; i++)
            {
                var x = border + i * (w + gap) - gap * 0.5f;
                var k = i;
                c.Fill(p => Mathf.Abs(p.x - (x + 5f * Mathf.Sin(p.y * 0.03f + k))) - 12f, Ink, 0f, new Rect(x - 20, 0, 40, c.H));
                c.Fill(p => Mathf.Abs(p.x - (x + 5f * Mathf.Sin(p.y * 0.03f + k))) - 8.5f, Wood, 0f, new Rect(x - 20, 0, 40, c.H));
            }

            if (n > 1)
                for (var i = 0; i < n; i++)
                for (var k = 0; k <= i; k++)
                {
                    var pip = new Vector2(rects[i].xMin + 30 + k * 30, rects[i].yMax - 30);
                    c.Shape(p => Circle(p, pip, 11f), Gold, 4f, new Rect(pip.x - 20, pip.y - 20, 40, 40));
                }

            return rects;
        }

        // ---------------- figures ----------------

        /// <summary>A gnome: <paramref name="size"/> px tall from the boots to the hat tip, facing +x (face = 1) or -x.</summary>
        private static void Gnome(Canvas c, Vector2 foot, float size, Pose pose, int face = 1, float alpha = 1f, Vector2? target = null)
        {
            var u = size / 120f;
            var crouch = pose == Pose.Crouch ? 0.72f : 1f;
            Vector2 P(float x, float y) => foot + new Vector2(x * face, y * crouch) * u;
            var area = new Rect(foot.x - 90 * u, foot.y - 10 * u, 180 * u, 150 * u);
            Color A(Color col) => new(col.r, col.g, col.b, col.a * alpha);
            var line = Mathf.Max(3f, 5f * u);

            // Legs and boots by pose.
            Vector2 lf, rf;
            switch (pose)
            {
                case Pose.Jump:
                case Pose.Fly:
                    lf = P(-16, 8);
                    rf = P(18, 14);
                    break;
                case Pose.Run:
                    lf = P(-22, 2);
                    rf = P(20, 10);
                    break;
                case Pose.Crouch:
                    lf = P(-24, 0);
                    rf = P(24, 0);
                    break;
                default:
                    lf = P(-12, 0);
                    rf = P(12, 0);
                    break;
            }

            c.Shape(p => Mathf.Min(Capsule(p, P(-8, 26), lf + new Vector2(0, 6 * u), 7 * u), Capsule(p, P(8, 26), rf + new Vector2(0, 6 * u), 7 * u)), A(Coat * 0.8f), line, area);
            c.Shape(p => Mathf.Min(Ellipse(p, lf + new Vector2(4 * face * u, 3 * u), new Vector2(13, 7) * u), Ellipse(p, rf + new Vector2(4 * face * u, 3 * u), new Vector2(13, 7) * u)),
                A(Boot), line, area);
            // Body.
            c.Shape(p => Ellipse(p, P(0, 40), new Vector2(28, 26) * u), A(Coat), line, area);
            // Arms by pose.
            Vector2 la, ra;
            switch (pose)
            {
                case Pose.ArmsUp:
                case Pose.Fly:
                    la = P(-30, 92);
                    ra = P(30, 92);
                    break;
                case Pose.Crouch:
                    la = P(30, 38);
                    ra = P(38, 30);
                    break;
                case Pose.Point:
                    la = P(-26, 28);
                    ra = target ?? P(70, 70);
                    break;
                case Pose.Jump:
                    la = P(-34, 74);
                    ra = P(36, 76);
                    break;
                case Pose.Run:
                    la = P(-34, 30);
                    ra = P(32, 52);
                    break;
                default:
                    la = P(-28, 22);
                    ra = P(28, 22);
                    break;
            }

            var shoulderL = P(-20, 50);
            var shoulderR = P(20, 50);
            var handR = pose == Pose.Point ? shoulderR + (ra - shoulderR).normalized * 46f * u : ra;
            c.Shape(p => Mathf.Min(Capsule(p, shoulderL, la, 7 * u), Capsule(p, shoulderR, handR, 7 * u)), A(Coat), line, area);
            c.Shape(p => Mathf.Min(Circle(p, la, 8 * u), Circle(p, handR, 8 * u)), A(Skin), line * 0.8f, area);
            // Beard, face, nose, hat.
            c.Shape(p => Mathf.Min(Ellipse(p, P(0, 54), new Vector2(21, 22) * u), Triangle(p, P(-19, 60), P(19, 60), P(2, 22))), A(Beard), line * 0.8f, area, 0.1f);
            c.Shape(p => Ellipse(p, P(2, 72), new Vector2(18, 11) * u), A(Skin), line * 0.8f, area, 0.12f);
            c.Shape(p => Circle(p, P(10, 67), 8 * u), A(new Color(0.95f, 0.55f, 0.45f)), line * 0.7f, area, 0.12f);
            var tip = pose == Pose.Fly || pose == Pose.Jump ? P(-24, 128) : P(-14, 132);
            c.Shape(p => Mathf.Min(Triangle(p, P(-30, 76), P(30, 76), tip), Ellipse(p, P(0, 78), new Vector2(31, 8) * u)), A(Hat), line, area);
        }

        private static void Sparkle(Canvas c, Vector2 at, float r, Color colour)
        {
            var area = new Rect(at.x - r * 1.4f, at.y - r * 1.4f, r * 2.8f, r * 2.8f);
            c.Shape(p => Mathf.Min(Triangle(p, at + new Vector2(0, r), at + new Vector2(-r * 0.22f, 0), at + new Vector2(r * 0.22f, 0)),
                Mathf.Min(Triangle(p, at - new Vector2(0, r), at + new Vector2(-r * 0.22f, 0), at + new Vector2(r * 0.22f, 0)),
                    Mathf.Min(Triangle(p, at + new Vector2(r, 0), at + new Vector2(0, r * 0.22f), at - new Vector2(0, r * 0.22f)),
                        Triangle(p, at - new Vector2(r, 0), at + new Vector2(0, r * 0.22f), at - new Vector2(0, r * 0.22f))))), colour, 3.5f, area, 0.05f);
        }

        private static void Burst(Canvas c, Vector2 at, float r, Color colour)
        {
            for (var i = 0; i < 8; i++)
            {
                var a = i * Mathf.PI / 4f + 0.2f;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var p0 = at + d * r * 0.55f;
                var p1 = at + d * r;
                c.Fill(p => Capsule(p, p0, p1, 4.5f), Ink, 2.5f, new Rect(at.x - r - 10, at.y - r - 10, r * 2 + 20, r * 2 + 20));
                c.Fill(p => Capsule(p, p0, p1, 4.5f), colour, 0f, new Rect(at.x - r - 10, at.y - r - 10, r * 2 + 20, r * 2 + 20));
            }
        }

        private static void Arrow(Canvas c, Vector2 from, Vector2 to, float width = 9f)
        {
            var dir = (to - from).normalized;
            var side = new Vector2(-dir.y, dir.x);
            var head = to - dir * width * 3.4f;
            var area = new Rect(Mathf.Min(from.x, to.x) - 50, Mathf.Min(from.y, to.y) - 50, Mathf.Abs(to.x - from.x) + 100, Mathf.Abs(to.y - from.y) + 100);
            c.Shape(p => Mathf.Min(Capsule(p, from, head, width), Triangle(p, to, head + side * width * 2.6f, head - side * width * 2.6f)), Gold, 4.5f, area, 0.1f);
        }

        private static void DashedArc(Canvas c, Vector2 a, Vector2 control, Vector2 b)
        {
            Vector2 Q(float t) => (1 - t) * (1 - t) * a + 2 * (1 - t) * t * control + t * t * b;
            const int dashes = 9;
            for (var i = 0; i < dashes - 1; i++)
            {
                var p0 = Q(i / (float)dashes);
                var p1 = Q((i + 0.55f) / dashes);
                c.Shape(p => Capsule(p, p0, p1, 6f), Gold, 4f, new Rect(Mathf.Min(p0.x, p1.x) - 30, Mathf.Min(p0.y, p1.y) - 30, Mathf.Abs(p1.x - p0.x) + 60,
                    Mathf.Abs(p1.y - p0.y) + 60), 0.1f);
            }

            Arrow(c, Q((dashes - 1f) / dashes), b, 7f);
        }

        private static void Speed(Canvas c, Vector2 at, Vector2 dir, int count, float len)
        {
            var side = new Vector2(-dir.y, dir.x);
            for (var i = 0; i < count; i++)
            {
                var o = at + side * ((i - (count - 1) * 0.5f) * 16f) - dir * (i % 2) * 10f;
                var e = o - dir * len;
                c.Fill(p => Capsule(p, o, e, 3.5f), Ink, 0f, new Rect(Mathf.Min(o.x, e.x) - 10, Mathf.Min(o.y, e.y) - 10, Mathf.Abs(e.x - o.x) + 20, Mathf.Abs(e.y - o.y) + 20));
            }
        }

        private static void Log(Canvas c, Vector2 centre, float length, float radius)
        {
            var area = new Rect(centre.x - length, centre.y - radius * 2, length * 2, radius * 4);
            c.Shape(p => Box(p, centre, new Vector2(length / 2, radius), radius * 0.95f), Wood, 5f, area);
            var end = centre + new Vector2(length / 2 - radius * 0.45f, 0);
            c.Shape(p => Ellipse(p, end, new Vector2(radius * 0.55f, radius * 0.92f)), WoodLight, 4f, area, 0.05f);
            for (var k = 1; k <= 2; k++)
            {
                var s = k / 3f;
                c.Fill(p => Mathf.Abs(Ellipse(p, end, new Vector2(radius * 0.55f * s, radius * 0.92f * s))) - 2f, Wood, 0f, area);
            }
        }

        /// <summary>A tree stump whose top is at <paramref name="top"/> (x centre, y of the top surface).</summary>
        private static void Stump(Canvas c, Vector2 top, float width, float height)
        {
            var area = new Rect(top.x - width, top.y - height - 10, width * 2, height + 40);
            var foot = top - new Vector2(0, height);
            c.Shape(p => Mathf.Min(Box(p, top - new Vector2(0, height * 0.5f), new Vector2(width * 0.5f, height * 0.5f), 8f),
                Triangle(p, foot + new Vector2(-width * 0.75f, 0), foot + new Vector2(-width * 0.3f, 0), foot + new Vector2(-width * 0.45f, height * 0.4f))), Wood, 5f, area);
            c.Shape(p => Ellipse(p, top, new Vector2(width * 0.5f, 13f)), WoodLight, 4f, area, 0.05f);
            c.Fill(p => Mathf.Abs(Ellipse(p, top, new Vector2(width * 0.28f, 7f))) - 2f, Wood, 0f, area);
        }

        /// <summary>The cyan button mushroom standing at <paramref name="foot"/>: stem and spotted cap; squashed, the cap flattens.</summary>
        private static void ButtonShroom(Canvas c, Vector2 foot, float r, bool squashed)
        {
            var stem = squashed ? r * 0.35f : r * 0.75f;
            var capH = squashed ? r * 0.38f : r * 0.62f;
            var capW = squashed ? r * 1.35f : r;
            var area = new Rect(foot.x - r * 1.8f, foot.y - 10, r * 3.6f, stem + capH * 2 + 30);
            c.Shape(p => Box(p, foot + new Vector2(0, stem * 0.5f), new Vector2(r * 0.32f, stem * 0.5f), 6f), new Color(0.97f, 0.92f, 0.82f), 5f, area, 0.12f);
            var capC = foot + new Vector2(0, stem);
            c.Shape(p => Mathf.Max(Ellipse(p, capC, new Vector2(capW, capH * 1.6f)), capC.y - p.y), Cyan, 5f, area, 0.15f);
            foreach (var (x, y, k) in new[] { (-0.45f, 0.45f, 0.16f), (0.2f, 0.85f, 0.13f), (0.55f, 0.35f, 0.11f) })
                c.Fill(p => Circle(p, capC + new Vector2(x * capW, y * capH), r * k), new Color(1, 1, 1, 0.95f), 0f, area);
        }

        /// <summary>A bracket fungus out of an earth wall at its right end (top at left.y, from left.x to the wall).</summary>
        private static void Shelf(Canvas c, Vector2 left, float width)
        {
            var wallX = left.x + width;
            var area = new Rect(left.x - 20, left.y - 110, width + 80, 230);
            c.Fill(p => Box(p, new Vector2(wallX + 20, left.y), new Vector2(26, 100), 6), new Color(0.36f, 0.22f, 0.15f), 0f, area);
            c.Shape(p => Mathf.Max(Ellipse(p, new Vector2(wallX, left.y), new Vector2(width, 44f)), p.y - left.y), new Color(0.97f, 0.8f, 0.5f), 5f, area);
            for (var i = 1; i < 5; i++)
            {
                var x = wallX - width * i / 5f;
                c.Fill(p => Capsule(p, new Vector2(x, left.y - 4), new Vector2(x + 14, left.y - 26), 2.5f), new Color(0.6f, 0.4f, 0.25f), 0f, area);
            }
        }

        private static void RoundDoor(Canvas c, Vector2 centre, float r, float open)
        {
            var area = new Rect(centre.x - r * 1.5f, centre.y - r * 1.4f, r * 3f, r * 2.8f);
            // Light behind, the root frame, the leaf swung by `open` (0 shut, 1 wide).
            c.Fill(p => Circle(p, centre, r), new Color(0.75f, 0.7f, 1f), 0f, area);
            for (var i = 0; i < 6 && open > 0f; i++)
            {
                var a = -0.9f + i * 0.36f;
                var p0 = centre;
                var p1 = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 1.5f;
                c.Fill(p => Capsule(p, p0, p1, 6f), new Color(1f, 0.97f, 0.8f, 0.5f), 0f, area);
            }

            c.Fill(p => Mathf.Abs(Circle(p, centre, r)) - 10f, Ink, 0f, area);
            c.Fill(p => Mathf.Abs(Circle(p, centre, r)) - 7f, Wood, 0f, area);
            var squeeze = Mathf.Lerp(1f, 0.25f, open);
            var leafCentre = centre + new Vector2(r * (1f - squeeze), 0f);
            c.Shape(p => Ellipse(p, leafCentre, new Vector2(r * squeeze * 0.95f, r * 0.95f)), new Color(0.88f, 0.62f, 0.36f), 5f, area, 0.2f);
            for (var k = 1; k <= 2; k++)
            {
                var s = k / 3f;
                c.Fill(p => Mathf.Abs(Ellipse(p, leafCentre, new Vector2(r * squeeze * 0.95f * s, r * 0.95f * s))) - 2.5f, Wood, 0f, area);
            }
        }

        private static void Marker(Canvas c, Vector2 tip, float size)
        {
            var area = new Rect(tip.x - size, tip.y - 10, size * 2, size * 2.6f);
            c.Shape(p => Mathf.Min(Circle(p, tip + new Vector2(0, size * 1.5f), size * 0.75f), Triangle(p, tip, tip + new Vector2(-size * 0.62f, size * 1.2f),
                tip + new Vector2(size * 0.62f, size * 1.2f))), Gold, 5f, area, 0.12f);
            c.Fill(p => Mathf.Min(Capsule(p, tip + new Vector2(0, size * 1.35f), tip + new Vector2(0, size * 1.85f), size * 0.1f),
                Circle(p, tip + new Vector2(0, size * 1.1f), size * 0.1f)), Ink, 0f, area);
        }

        private static void Acorn(Canvas c, Vector2 foot, float size)
        {
            var area = new Rect(foot.x - size, foot.y - 5, size * 2, size * 2.2f);
            c.Shape(p => Ellipse(p, foot + new Vector2(0, size * 0.7f), new Vector2(size * 0.62f, size * 0.72f)), new Color(0.85f, 0.55f, 0.25f), 5f, area);
            c.Shape(p => Mathf.Min(Ellipse(p, foot + new Vector2(0, size * 1.3f), new Vector2(size * 0.72f, size * 0.32f)),
                Capsule(p, foot + new Vector2(0, size * 1.5f), foot + new Vector2(size * 0.15f, size * 1.85f), size * 0.08f)), new Color(0.55f, 0.36f, 0.2f), 5f, area);
        }

        // ---------------- the key medallion ----------------

        /// <summary>Where a deed's key medallion goes: centre in UV (0..1, v up) and radius as a fraction of the picture's height.</summary>
        internal static (Vector2 uv, float radius) KeySlot(Deed deed, float aspect)
        {
            const float w = 1024f;
            var h = w / aspect;
            (Vector2 px, float r) slot = deed switch
            {
                Deed.Boost => (new Vector2(512f, h - 165f), 95f),
                Deed.Climb => (new Vector2(452f, h - 165f), 92f),
                Deed.Jump => (new Vector2(205f, h - 175f), 105f),
                Deed.Mark => (new Vector2(215f, h - 175f), 100f),
                _ => (Vector2.zero, 0f),
            };
            return (new Vector2(slot.px.x / w, slot.px.y / h), slot.r / h);
        }

        /// <summary>A gold medallion with a cream face (the key badge sits on it) and a little tail towards the action.</summary>
        private static void Medallion(Canvas c, Deed deed, float aspect, Vector2 towards)
        {
            var (uv, radius) = KeySlot(deed, aspect);
            if (radius <= 0f)
                return;
            var centre = new Vector2(uv.x * c.W, uv.y * c.H);
            var r = radius * c.H;
            var dir = (towards - centre).normalized;
            var side = new Vector2(-dir.y, dir.x);
            var area = new Rect(centre.x - r * 2f, centre.y - r * 2f, r * 4f, r * 4f);
            // Rays first (it is the jewel of the panel), then the ring and the face.
            for (var i = 0; i < 12; i++)
            {
                var a = i * Mathf.PI / 6f;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var p0 = centre + d * r * 1.08f;
                var p1 = centre + d * r * (i % 2 == 0 ? 1.4f : 1.25f);
                c.Fill(p => Capsule(p, p0, p1, 5f), new Color(1f, 0.85f, 0.35f, 0.9f), 0f, area);
            }

            c.Shape(p => Mathf.Min(Circle(p, centre, r), Triangle(p, centre + dir * r * 1.55f, centre + side * r * 0.45f, centre - side * r * 0.45f)), Gold, 6f, area, 0.12f);
            c.Fill(p => Circle(p, centre, r * 0.84f), Ink, 0f, area);
            c.Fill(p => Circle(p, centre, r * 0.8f), new Color(1f, 0.95f, 0.84f), 0f, area);
        }

        // ---------------- the deeds ----------------

        /// <summary>Paints a deed at the frame's aspect (width / height).</summary>
        internal static (Color[] px, int w, int h) Paint(Deed deed, float aspect)
        {
            const int w = 1024;
            var h = Mathf.RoundToInt(w / aspect);
            var c = new Canvas(w, h);
            switch (deed)
            {
                case Deed.Jump:
                {
                    var r = Panels(c, 1, 11)[0];
                    var floor = r.yMin + r.height * 0.2f;
                    Log(c, new Vector2(r.center.x, floor + 48), 230, 48);
                    // Onion-skin trail: take-off, over the log, landing.
                    Gnome(c, new Vector2(r.xMin + 150, floor), 150, Pose.Crouch, 1, 0.7f);
                    Gnome(c, new Vector2(r.xMax - 140, floor), 150, Pose.ArmsUp, 1, 0.7f);
                    DashedArc(c, new Vector2(r.xMin + 200, floor + 120), new Vector2(r.center.x, floor + 420), new Vector2(r.xMax - 230, floor + 170));
                    Gnome(c, new Vector2(r.center.x - 20, floor + 200), 175, Pose.Jump);
                    Sparkle(c, new Vector2(r.xMin + 150, floor + 10), 38, Gold);
                    Speed(c, new Vector2(r.center.x - 70, floor + 260), new Vector2(1, 0.5f).normalized, 3, 60);
                    break;
                }
                case Deed.Climb:
                {
                    var rs = Panels(c, 3, 23);
                    foreach (var r in rs)
                        Stump(c, new Vector2(r.xMax - 70, r.yMin + r.height * 0.2f + 135), 100, 135);
                    float F(Rect r) => r.yMin + r.height * 0.2f;
                    Gnome(c, new Vector2(rs[0].xMin + 70, F(rs[0])), 130, Pose.Stand);
                    Gnome(c, new Vector2(rs[0].xMin + 160, F(rs[0])), 130, Pose.Run, -1);
                    // 2: one jumps onto the other's shoulders (the key).
                    Gnome(c, new Vector2(rs[1].xMax - 175, F(rs[1])), 130, Pose.Stand);
                    Gnome(c, new Vector2(rs[1].xMax - 168, F(rs[1]) + 115), 130, Pose.ArmsUp);
                    Sparkle(c, new Vector2(rs[1].xMax - 172, F(rs[1]) + 118), 30, Gold);
                    Arrow(c, new Vector2(rs[1].xMin + 40, F(rs[1]) + 40), new Vector2(rs[1].xMax - 235, F(rs[1]) + 110), 6f);
                    // 3: the tower walks to the stump; the top one steps onto it.
                    Gnome(c, new Vector2(rs[2].xMin + 70, F(rs[2])), 130, Pose.Stand);
                    Gnome(c, new Vector2(rs[2].xMax - 80, F(rs[2]) + 135), 130, Pose.ArmsUp);
                    Arrow(c, new Vector2(rs[2].xMin + 105, F(rs[2]) + 160), new Vector2(rs[2].xMax - 120, F(rs[2]) + 210), 6f);
                    Burst(c, new Vector2(rs[2].xMax - 80, F(rs[2]) + 280), 46, Gold);
                    break;
                }
                case Deed.Boost:
                {
                    var rs = Panels(c, 3, 37);
                    float F(Rect r) => r.yMin + r.height * 0.2f;
                    Stump(c, new Vector2(rs[2].xMax - 75, F(rs[2]) + 250), 105, 250);
                    // 1: one crouches with cupped hands, the other runs in.
                    Gnome(c, new Vector2(rs[0].xMin + 110, F(rs[0])), 130, Pose.Crouch);
                    Gnome(c, new Vector2(rs[0].xMin + 40, F(rs[0])), 120, Pose.Run, 1, 0.9f);
                    // 2: a foot in the hands (the key), the push.
                    Gnome(c, new Vector2(rs[1].xMin + 100, F(rs[1])), 130, Pose.Crouch);
                    Gnome(c, new Vector2(rs[1].xMin + 150, F(rs[1]) + 60), 125, Pose.Jump);
                    Sparkle(c, new Vector2(rs[1].xMin + 140, F(rs[1]) + 55), 34, Gold);
                    Arrow(c, new Vector2(rs[1].xMin + 210, F(rs[1]) + 40), new Vector2(rs[1].xMin + 210, F(rs[1]) + 230), 8f);
                    // 3: up onto the tall stump, the helper cheers.
                    Gnome(c, new Vector2(rs[2].xMin + 60, F(rs[2])), 120, Pose.ArmsUp);
                    Gnome(c, new Vector2(rs[2].xMax - 80, F(rs[2]) + 250), 125, Pose.ArmsUp);
                    Arrow(c, new Vector2(rs[2].xMin + 110, F(rs[2]) + 140), new Vector2(rs[2].xMax - 130, F(rs[2]) + 300), 7f);
                    Burst(c, new Vector2(rs[2].xMax - 80, F(rs[2]) + 390), 48, Gold);
                    break;
                }
                case Deed.Mark:
                {
                    var r = Panels(c, 1, 51)[0];
                    var floor = r.yMin + r.height * 0.2f;
                    var tip = new Vector2(r.xMax - 210, floor + 150);
                    Acorn(c, new Vector2(tip.x, floor), 80);
                    Marker(c, tip + new Vector2(0, 40), 62);
                    Burst(c, tip + new Vector2(0, 140), 120, new Color(1f, 0.9f, 0.5f, 0.8f));
                    Gnome(c, new Vector2(r.xMin + 170, floor), 190, Pose.Point, 1, 1f, tip + new Vector2(-40, 120));
                    for (var i = 0; i < 6; i++)
                    {
                        var q = Vector2.Lerp(new Vector2(r.xMin + 270, floor + 130), tip + new Vector2(-70, 110), i / 5f);
                        c.Shape(p => Circle(p, q, 7f), Gold, 3f, new Rect(q.x - 15, q.y - 15, 30, 30), 0.05f);
                    }
                    // Two friends turn towards the mark.
                    Gnome(c, new Vector2(r.xMin + 360, floor), 120, Pose.Run, 1, 0.85f);
                    Gnome(c, new Vector2(r.xMax - 70, floor), 115, Pose.Run, -1, 0.85f);
                    foreach (var head in new[] { new Vector2(r.xMin + 360, floor + 150), new Vector2(r.xMax - 70, floor + 145) })
                    {
                        var h0 = head;
                        c.Shape(p => Mathf.Min(Capsule(p, h0 + new Vector2(0, 14), h0 + new Vector2(0, 40), 6f), Circle(p, h0, 6f)), Gold, 3.5f,
                            new Rect(h0.x - 20, h0.y - 20, 40, 70), 0.05f);
                    }
                    break;
                }
                case Deed.Door:
                {
                    var rs = Panels(c, 4, 63, new[] { false, false, false, true });
                    float F(Rect r) => r.yMin + r.height * 0.18f;
                    // 1: a tower of two onto the ledge; 2: the boost up; 3: the squash; 4: the door opens, everyone out.
                    Shelf(c, new Vector2(rs[0].xMin + 40, F(rs[0]) + 120), rs[0].width - 80);
                    Gnome(c, new Vector2(rs[0].xMin + 90, F(rs[0])), 95, Pose.Stand);
                    Gnome(c, new Vector2(rs[0].xMin + 95, F(rs[0]) + 85), 95, Pose.ArmsUp);
                    Arrow(c, new Vector2(rs[0].xMin + 140, F(rs[0]) + 100), new Vector2(rs[0].xMin + 170, F(rs[0]) + 140), 5f);
                    Shelf(c, new Vector2(rs[1].xMin + 20, F(rs[1]) + 20), rs[1].width - 40);
                    Gnome(c, new Vector2(rs[1].xMin + 90, F(rs[1]) + 20), 95, Pose.Crouch);
                    Gnome(c, new Vector2(rs[1].xMin + 130, F(rs[1]) + 120), 95, Pose.Fly);
                    Arrow(c, new Vector2(rs[1].xMin + 175, F(rs[1]) + 40), new Vector2(rs[1].xMin + 175, F(rs[1]) + 200), 6f);
                    ButtonShroom(c, new Vector2(rs[2].center.x - 20, F(rs[2]) + 10), 60, true);
                    Gnome(c, new Vector2(rs[2].center.x - 20, F(rs[2]) + 10 + 60 * 0.35f + 18), 95, Pose.ArmsUp);
                    Burst(c, new Vector2(rs[2].center.x - 20, F(rs[2]) + 40), 85, Gold);
                    Arrow(c, new Vector2(rs[2].xMax - 70, F(rs[2]) + 150), new Vector2(rs[2].xMax + 5, F(rs[2]) + 150), 6f);
                    RoundDoor(c, new Vector2(rs[3].center.x, F(rs[3]) + rs[3].height * 0.32f), rs[3].height * 0.32f, 1f);
                    Gnome(c, new Vector2(rs[3].center.x - 40, F(rs[3])), 85, Pose.Run, 1);
                    Gnome(c, new Vector2(rs[3].center.x + 35, F(rs[3])), 80, Pose.Run, 1, 0.8f);
                    break;
                }
                case Deed.Squash:
                {
                    // 1: the button mushroom up, the door shut; 2: squashed, the door open with light.
                    var rs = Panels(c, 2, 71, new[] { false, true });
                    float F(Rect r) => r.yMin + r.height * 0.2f;
                    ButtonShroom(c, new Vector2(rs[0].xMin + 140, F(rs[0])), 70, false);
                    Gnome(c, new Vector2(rs[0].xMin + 140, F(rs[0]) + 260), 120, Pose.Fly);
                    Arrow(c, new Vector2(rs[0].xMin + 235, F(rs[0]) + 330), new Vector2(rs[0].xMin + 235, F(rs[0]) + 140), 7f);
                    RoundDoor(c, new Vector2(rs[0].xMax - 85, F(rs[0]) + 95), 70, 0f);
                    ButtonShroom(c, new Vector2(rs[1].xMin + 120, F(rs[1])), 70, true);
                    Gnome(c, new Vector2(rs[1].xMin + 120, F(rs[1]) + 70 * 0.35f + 18), 120, Pose.ArmsUp);
                    Burst(c, new Vector2(rs[1].xMin + 120, F(rs[1]) + 30), 110, Gold);
                    RoundDoor(c, new Vector2(rs[1].xMax - 95, F(rs[1]) + 100), 80, 1f);
                    break;
                }
            }

            // The key medallion of the deed, pointing at its key moment.
            var aim = deed switch
            {
                Deed.Boost => new Vector2(512f, 260f),
                Deed.Climb => new Vector2(470f, 330f),
                Deed.Jump => new Vector2(176f, 180f),
                Deed.Mark => new Vector2(300f, 330f),
                _ => Vector2.zero,
            };
            Medallion(c, deed, aspect, aim);
            return (c.Px, w, h);
        }
    }
}
