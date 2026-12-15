// V2 editor tool: the gnomes' gallery of deeds (Bryan 2026-12-01: "los letreros son el corazón de este lugar ... como tesoros de
// los gnomos, como cuadros de conquistadores"). Big framed paintings without words, one or more per mechanic, hung over the
// stations of the practice circuit and over the door; a brass plate under each shows the key for keyboard or gamepad
// (InputPromptSign). The pictures are painted by code (signed distances, ligne claire: ink outline, flat colour, a shade
// crescent and a light rim) into PNGs, so the room can be rebuilt from scratch like everything else.
using System.Collections.Generic;
using BetterTogether.Environment;
using BetterTogether.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>What a painting of the gallery shows.</summary>
    internal enum Deed { Jump, Tower, Boost, Pass, Door, Place, Mark }

    internal static partial class BurrowLayout
    {
        /// <summary>
        /// The gallery (door layout): deed, wall angle, centre height, width, height and the input action on its plate (null: none).
        /// North wall between the buttresses at 22, 95 and 128, and one between the door and the buttress at 22.
        /// Bryan 2026-12-01: the way out is the key trunk, so the gallery tells it in order: form the tower of three (Tower), pass the
        /// key mushroom up it (Pass), put it on the trunk (Place). The whole story (Deed.Door) is painted on the door leaf itself (BurrowDoor).
        /// </summary>
        internal static readonly (Deed deed, float angle, float y, float width, float height, string action)[] Gallery =
        {
            // Bryan 2026-12-01: big, and above every station (their bottoms at 1.27 m, the stump tops at 1.2 m), so nothing
            // stands in front of them; the stations sit right under their painting.
            // Bryan 2026-12-02: fewer and much bigger. Left to right from the room: Jump, Tower, Boost, and one to mark (ping) by the
            // door; Pass and Place went (the door's mural still tells the whole way out). Same aspect as before (about 1.36).
            // Hoja 4: the wall only rises to about 2.4 m before the cap overhangs, so they grow wide and go down to just above
            // the station under each one (log 0.45, stool 0.85, stump 1.2) instead of up into the cap. The painter keeps the
            // figures' size and widens the scene (DeedPainter.CanvasSize).
            (Deed.Jump, 111.5f, 1.63f, 2.15f, 1.55f, "Jump"),
            (Deed.Tower, 76.5f, 1.71f, 2.35f, 1.4f, "Primary"),
            (Deed.Boost, 41.5f, 1.84f, 2.35f, 1.13f, "Secondary"),
            (Deed.Mark, LedgeAngle - 0.5f, 1.67f, 1.75f, 1.45f, "Ping"),
        };

        /// <summary>Keep-out circles (angle, y, radius) that cover a painting and its plate, for the roots and the rock.</summary>
        internal static IEnumerable<(float angle, float y, float radius)> GalleryKeepOuts()
        {
            foreach (var (_, angle, y, width, height, action) in Gallery)
            {
                // Circles every 0.4 m along the whole width, big enough to cover the corners (2026-12-02: three circles left
                // the corners of the wide paintings under the earth).
                var r = height * 0.5f + 0.25f;
                var count = Mathf.CeilToInt(width / 0.4f) + 1;
                for (var i = 0; i < count; i++)
                {
                    var x = Mathf.Lerp(-width * 0.5f, width * 0.5f, i / (count - 1f));
                    yield return (angle + x / InnerRadius * Mathf.Rad2Deg, y, r);
                }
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
            _frameGold ??= WarmMat("MadrigueraMarcoOro", "#D89A44", "#7E4620");
            _frameBack ??= WarmMat("MadrigueraMarcoFondo", "#6A3A22", "#341A16");
            _plateBrass ??= WarmMat("MadrigueraPlaca", "#E8B866", "#7A4A26");
            // The light textures are painted again on every build (a static cache outlived edits to the painter between builds).
            _shaftMat = _shaftSoft = _upWash = _upGlow = _paintingPool = null;
            var gallery = new GameObject("GaleriaHazanas").transform;
            gallery.SetParent(house);
            foreach (var (deed, angle, y, width, height, action) in BurrowLayout.Gallery)
            {
                Painting(gallery, deed, angle, y, width, height, action);
                // Bryan 2026-12-02: "que su iluminación resalte en la sala". The painting's light spills onto the floor in front
                // of it, a warm pool that reads from across the room and leads the eye up to the picture.
                FloorPool(gallery, BurrowLayout.At(BurrowLayout.InnerRadius - 0.75f - width * 0.15f, angle, 0.03f), 0.75f + width * 0.35f, PaintingPool());
            }
        }

        private static Material _paintingPool;

        /// <summary>The warm pool of light a painting throws on the floor (brighter and more golden than the amber pool).</summary>
        private static Material PaintingPool()
        {
            if (_paintingPool != null)
                return _paintingPool;
            var additive = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Feel/FeelAdd.mat");
            var pool = AssetDatabase.LoadAssetAtPath<Texture2D>(PoolTexturePath);
            return _paintingPool = Additive("M2_CharcoCuadro", additive, new Color(0.95f, 0.62f, 0.2f, 1f), pool);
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
            // The board is flat and the wall curves (and leans in as it rises): stand it off by the closest wall point over the
            // whole frame plus the curve's sagitta, or the wide paintings' corners sink into the earth (hoja 6, 2026-12-02).
            var halfAngle = w * 0.5f / BurrowLayout.InnerRadius * Mathf.Rad2Deg;
            var closest = float.MaxValue;
            foreach (var da in new[] { -halfAngle, 0f, halfAngle })
            foreach (var dy in new[] { -h * 0.5f, 0f, h * 0.5f })
                closest = Mathf.Min(closest, BurrowLayout.WallSurface(angle + da, y + dy));
            var sagitta = w * w / (8f * BurrowLayout.InnerRadius);
            var face = closest - 0.06f - sagitta;
            // Local +Z faces the room; hung with the top leaning out a little, like a painting on a cord.
            PaintingAt(parent, deed, BurrowLayout.At(face, angle, y), Quaternion.Euler(0f, BurrowLayout.Outward(angle) + 180f, 0f) * Quaternion.Euler(-5f, 0f, 0f),
                w, h, action);
        }

        /// <summary>A framed painting at a world pose (local +Z towards the viewer): the gallery's, and the one on the door leaf.</summary>
        private static Transform PaintingAt(Transform parent, Deed deed, Vector3 position, Quaternion rotation, float w, float h, string action)
        {
            _frameGold ??= WarmMat("MadrigueraMarcoOro", "#D89A44", "#7E4620");
            _frameBack ??= WarmMat("MadrigueraMarcoFondo", "#6A3A22", "#341A16");
            // Bryan 2026-12-01: "glow and shine" on the gold: a brighter breathing gold, twinkles on the corners and a glint round the frame.
            _frameShine ??= GlowPlant("MadrigueraMarcoBrillo", "#D0601E", "#FFD45A", new Color(1.9f, 1.2f, 0.25f), 0.25f, 0.9f, 0.35f);
            var root = new GameObject($"Cuadro_{deed}").transform;
            root.SetParent(parent);
            root.SetPositionAndRotation(position, rotation);
            var seed = (int)deed * 7 + 3;
            // Dark backing board, the painted canvas, the gilded root frame with its inner lip, corner acorns and the amber crest.
            BakeLight(S.Spawn(root, "Fondo", Plaque($"Madriguera_CuadroFondo{(int)deed}", w + 0.08f, h + 0.08f, 0.04f, 0.05f, seed), _frameBack, Vector3.zero,
                Quaternion.identity, 1f, local: true));
            var canvas = S.Spawn(root, "Lienzo", Panel("Madriguera_CuadroLienzo", w - 0.06f, h - 0.06f), DeedMaterial(deed, w / h), new Vector3(0f, 0f, 0.022f),
                Quaternion.identity, 1f, local: true);
            canvas.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var frame = FrameSpine(w, h, 0.07f, seed);
            BakeLight(S.Spawn(root, "Marco", PlantMeshFactory.Tube($"Madriguera_CuadroMarco{(int)deed}", frame, FrameRadii(frame.Count, 0.05f, seed), 10), _frameGold,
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

            // Bryan 2026-12-01: no aura round the sides and top; a treasure light from below instead (contrapicado), glowing and magic.
            TreasureLight(root, w, h, seed);
            FrameShine(root, frame, w, h, seed);

            if (action == null)
                return root;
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

            return root;
        }

        private static Material _frameShine, _glintA, _glintB, _upWash, _upGlow, _sillGlow;

        /// <summary>
        /// The treasure light under a painting: a glowing gold sill along the bottom of the frame, a bright band of glow under it, halos
        /// on the sill, a wash that climbs up the canvas from below and fades by two thirds of its height, and motes rising off the sill.
        /// </summary>
        private static void TreasureLight(Transform root, float w, float h, int seed)
        {
            if (_upWash == null)
            {
                var additive = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Feel/FeelAdd.mat");
                // Even across the whole width (soft only at the very ends) and climbing higher up the canvas.
                var ramp = SignPainter.Save($"{SignFolder}/T_LuzContrapicada.png", UpRamp(64, 128, 1.6f, 0.18f));
                _upWash = Additive("M2_LuzContrapicada", additive, new Color(0.81f, 0.55f, 0.21f, 1f), ramp);   // 2026-12-02: -35 %, it burnt the drawing
                var band = SignPainter.Save($"{SignFolder}/T_LuzContrapicadaBanda.png", UpRamp(64, 64, 1.2f, 0.25f, true));
                _upGlow = Additive("M2_LuzContrapicadaBanda", additive, new Color(0.78f, 0.53f, 0.18f, 1f), band);
            }

            // The sill's own glow is even along all of it (start -1: no gradient, a soft breath and no pulse spots).
            _sillGlow ??= GlowPlant("MadrigueraRepisaLuz", "#FFB648", "#FFE7A6", new Color(2.6f, 1.6f, 0.48f), -1f, 0.15f, 0.12f);
            var sillY = -h * 0.5f - 0.075f;
            // The sill: a gilded root bar that glows (the light source the eye reads).
            S.Spawn(root, "RepisaLuz", PlantMeshFactory.Tube($"Madriguera_CuadroRepisa{Mathf.RoundToInt(w * 100f)}",
                    new[] { new Vector3(-w * 0.5f - 0.03f, sillY + 0.01f, 0.05f), new Vector3(0f, sillY - 0.012f, 0.07f), new Vector3(w * 0.5f + 0.03f, sillY + 0.01f, 0.05f) },
                    new[] { 0.03f, 0.042f, 0.03f }, 10), _sillGlow, Vector3.zero, Quaternion.identity, 1f, local: true);
            // The wash up the canvas (in front of it, additive) and the bright band of glow round the sill, both facing the viewer.
            // Only over the lower half (2026-12-02): the drawing above keeps its own colours.
            Quad(root, "LuzArriba", new Vector3(0f, sillY + h * 0.275f, 0.045f), new Vector2(w + 0.1f, h * 0.55f), _upWash);
            Quad(root, "BrilloRepisa", new Vector3(0f, sillY + 0.06f, 0.02f), new Vector2(w + 0.5f, 0.45f), _upGlow);
            LightShafts(root, w, h, sillY, seed);
            // Bryan 2026-12-01: no point glows on the sill; the whole bar glows evenly and lights the painting from below.
            // Motes rising off the sill (gold sparks, tiny, staggered up the bottom third).
            var random = new System.Random(seed * 31 + 7);
            for (var i = 0; i < 7; i++)
            {
                var x = ((float)random.NextDouble() - 0.5f) * w * 0.9f;
                var y = sillY + 0.06f + (float)random.NextDouble() * h * 0.4f;
                Ball(root, "Mota", root.TransformPoint(new Vector3(x, y, 0.08f)), 0.008f + (float)random.NextDouble() * 0.008f, _frameShine);
            }
        }

        private static Material _shaftMat, _shaftSoft;

        /// <summary>
        /// Bryan 2026-12-01: "un rayo de luz que ilumina esos cuadros de forma épica". A fan of light shafts rising from the lit sill,
        /// narrow at the foot and opening upwards, leaning back onto the canvas and spilling on the wall above; two wide soft beams
        /// behind them; dust motes drifting up inside the light; the rays sway and breathe (LightShaftSway).
        /// </summary>
        private static void LightShafts(Transform root, float w, float h, float sillY, int seed)
        {
            if (_shaftMat == null)
            {
                var additive = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Feel/FeelAdd.mat");
                var ray = SignPainter.Save($"{SignFolder}/T_HazLuz.png", ShaftRamp(64, 256, 0.22f, 1.25f, true));
                _shaftMat = Additive("M2_HazLuzCuadro", additive, new Color(0.88f, 0.6f, 0.23f, 1f), ray);
                var soft = SignPainter.Save($"{SignFolder}/T_HazLuzSuave.png", ShaftRamp(64, 256, 0.34f, 1.6f, false));
                _shaftSoft = Additive("M2_HazLuzCuadroSuave", additive, new Color(0.46f, 0.3f, 0.11f, 1f), soft);
            }

            var mesh = ShaftMesh();
            var shafts = new GameObject("HacesLuz").transform;
            shafts.SetParent(root, false);
            // The glory: a fan of rays rising from the sill over the painting and
            // spreading past the frame's sides and top, so they read against the dark wall like light pouring out of a treasure.
            // In front of the canvas, just behind the frame tube: the wall's earth stands in front of anything behind the board.
            shafts.localPosition = new Vector3(0f, sillY + 0.05f, 0.026f);
            var rays = new List<Transform>();
            const int fan = 11;
            for (var i = 0; i < fan; i++)
            {
                var t = i / (fan - 1f) * 2f - 1f;                  // -1..1 across the fan
                var tilt = -t * 68f;                                // outermost rays lean far out
                var length = h * (1.5f + 0.35f * (1f - Mathf.Abs(t))) * (i % 2 == 0 ? 1f : 0.8f);
                var width = w * (i % 2 == 0 ? 0.11f : 0.07f);
                var r = S.Spawn(shafts, "Rayo", mesh, i % 2 == 0 ? _shaftMat : _shaftSoft, new Vector3(t * w * 0.18f, 0f, 0f), Quaternion.Euler(0f, 0f, tilt), 1f,
                    local: true);
                r.transform.localScale = new Vector3(width, length, 1f);
                var renderer = r.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                rays.Add(r.transform);
            }

            // Two wide soft beams in front of the canvas, leaning a little towards the viewer, so the light also falls on the painting.
            foreach (var (x, tilt) in new[] { (-w * 0.2f, 8f), (w * 0.2f, -8f) })
            {
                var beam = S.Spawn(root, "HazFrente", mesh, _shaftSoft, new Vector3(x, sillY, 0.12f), Quaternion.Euler(4f, 0f, tilt), 1f, local: true);
                beam.transform.localScale = new Vector3(w * 0.6f, h * 1.25f, 1f);
                beam.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                rays.Add(beam.transform);
            }

            shafts.gameObject.AddComponent<LightShaftSway>().Configure(rays.ToArray(), 2.2f, 0.16f, 0.55f + (seed % 5) * 0.05f);
            // Dust motes rising slowly through the light.
            S.Particles(root, "PolvoLuz", new Vector3(0f, sillY + h * 0.45f, 0.1f), "#FFDFA0", "#FFF6DA", new Vector2(0.008f, 0.02f), new Vector2(0.02f, 0.07f),
                new Vector2(3f, 6f), -0.01f, 7f, ParticleSystemShapeType.Box, 0f, 0f, new Vector3(w * 0.85f, h * 0.9f, 0.1f), 0.25f, 45, additive: true, glow: 2.2f);
        }

        /// <summary>A unit shaft (foot at the origin, 1 wide at the foot... it opens to 2.4 at the top, 1 tall), facing +Z, UV v up.</summary>
        private static Mesh ShaftMesh()
        {
            var mesh = new Mesh { name = "Madriguera_HazLuz" };
            mesh.SetVertices(new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(1.2f, 1f, 0f), new Vector3(-1.2f, 1f, 0f) });
            mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            mesh.SetNormals(new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
            mesh.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
            // Both windings: the shaft reads from either side whatever the shader culls.
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateBounds();
            return PlantMeshFactory.Save(mesh);
        }

        /// <summary>A shaft's light: bright at the foot fading up (power <paramref name="fall"/>), a soft bell across, optional streaks.</summary>
        private static (Color[] px, int w, int h) ShaftRamp(int w, int h, float across, float fall, bool streaks)
        {
            var px = new Color[w * h];
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var v = (y + 0.5f) / h;
                var u = (x + 0.5f) / w;
                var bell = Mathf.Exp(-Mathf.Pow((u - 0.5f) / across, 2f));
                // A soft start (Mathf.SmoothStep interpolates between its two values: it is not the shader smoothstep).
                // Soft over the first 40 %: the foot of the rays crosses the bottom of the drawing, so it stays faint there (Bryan 2026-12-01).
                var foot = Mathf.Clamp01(v / 0.4f);
                var up = Mathf.Pow(1f - v, fall) * foot * foot * (3f - 2f * foot);
                var streak = streaks ? 0.75f + 0.25f * Mathf.Sin(u * 37f + Mathf.Sin(u * 11f) * 2f) : 1f;
                var k = bell * up * streak;
                px[y * w + x] = new Color(k, k, k, 1f);
            }

            return (px, w, h);
        }

        /// <summary>A light ramp: bright at the bottom row, fading upwards (power <paramref name="fall"/>), soft at the sides.</summary>
        private static (Color[] px, int w, int h) UpRamp(int w, int h, float fall, float sideSoft, bool bothWays = false)
        {
            var px = new Color[w * h];
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var v = (y + 0.5f) / h;
                var u = (x + 0.5f) / w;
                var up = bothWays ? 1f - Mathf.Abs(v - 0.3f) / 0.7f : 1f - v;
                var side = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) / (0.5f * sideSoft));
                var k = Mathf.Pow(Mathf.Clamp01(up), fall) * side;
                px[y * w + x] = new Color(k, k, k, 1f);
            }

            return (px, w, h);
        }

        private static void Quad(Transform root, string name, Vector3 local, Vector2 size, Material material)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(root, false);
            quad.transform.localPosition = local;
            quad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // a quad faces -Z; the painting's viewer is on +Z
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>
        /// The shine on a frame: a twinkle on each corner acorn (two halo materials that breathe at different speeds, so they don't blink
        /// together) and one bright glint that runs round the frame now and then (FrameGlint, presentation only).
        /// </summary>
        private static void FrameShine(Transform root, List<Vector3> frame, float w, float h, int seed)
        {
            if (_glintA == null)
            {
                _glintA = HaloMaterial("M2_HaloBrilloMarcoA", new Color(1.6f, 1.25f, 0.55f, 1f));
                _glintA.SetFloat("_Breath", 0.3f);
                _glintA.SetFloat("_Pulse", 2.3f);
                _glintA.SetFloat("_InnerBoost", 1.2f);
                _glintB = HaloMaterial("M2_HaloBrilloMarcoB", new Color(1.6f, 1.25f, 0.55f, 1f));
                _glintB.SetFloat("_Breath", 0.3f);
                _glintB.SetFloat("_Pulse", 3.1f);
                _glintB.SetFloat("_InnerBoost", 1.2f);
            }

            // Bryan 2026-12-01: no point glows under the painting (the bottom-corner twinkles are gone); the lit sill carries the light.

            var glint = new GameObject("Destello").transform;
            glint.SetParent(root, false);
            HaloAt(glint, root.TransformPoint(new Vector3(0f, 0f, 0.1f)), 0.22f, _glintA);
            var path = new Vector3[frame.Count];
            for (var i = 0; i < frame.Count; i++)
                path[i] = frame[i] + new Vector3(0f, 0f, 0.03f);   // the frame tube is spawned 0.03 m forward; the halo adds its own 0.1
            glint.gameObject.AddComponent<FrameGlint>().Configure(path, (seed % 7) * 0.6f);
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
            // Bryan 2026-12-02: the paintings must stand out in the dim room, so the canvas is self-lit (unlit, a little under white so
            // the treasure light added on top never burns the drawing; 2026-12-02 sheet: 1.12 washed it out) instead of taking the room's dark light like the walls.
            var path = $"Assets/_Project/Materials/V2/M2_MadrigueraCuadro{deed}.mat";
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(unlit);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != unlit)
                material.shader = unlit;
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", new Color(0.92f, 0.88f, 0.82f, 1f));
            EditorUtility.SetDirty(material);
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

        /// <summary>The ping marker the gnomes see: a cyan pin pointing down at <paramref name="tip"/>, with two rings around its head.</summary>
        private static void PingMarker(Canvas c, Vector2 tip, float r)
        {
            var head = tip + new Vector2(0, r * 1.7f);
            var area = new Rect(tip.x - r * 2.6f, tip.y - r * 0.8f, r * 5.2f, r * 5.2f);
            for (var k = 0; k < 2; k++)
            {
                var ring = r * (1.45f + k * 0.5f);
                var alpha = 0.75f - k * 0.3f;
                c.Fill(p => Mathf.Abs(Circle(p, head, ring)) - 4f, new Color(Cyan.r, Cyan.g, Cyan.b, alpha), 0f, area);
            }

            c.Shape(p => Mathf.Min(Circle(p, head, r), Triangle(p, tip, head + new Vector2(-r * 0.8f, -r * 0.5f), head + new Vector2(r * 0.8f, -r * 0.5f))),
                Cyan, 5f, area, 0.15f);
            c.Fill(p => Circle(p, head, r * 0.42f), new Color(1f, 1f, 1f, 0.95f), 0f, area);
        }

        // ---------------- the door mural ----------------

        /// <summary>
        /// Bryan 2026-12-01: "la forma de salir debería estar pintada en la puerta". The way out painted straight onto the door's wood
        /// (no frame, no canvas): the leaf's growth rings, a big key mushroom on top, and the four steps across the middle in a row,
        /// numbered with gold pips and joined by gold arrows: take the key, tower of three by the trunk, pass it up, the door opens.
        /// Square texture; the leaf's disc maps it (centre = centre).
        /// </summary>
        internal static (Color[] px, int w, int h) DoorMural()
        {
            const int s = 1024;
            const float radius = 512f;
            var c = new Canvas(s, s);
            var centre = new Vector2(s * 0.5f, s * 0.5f);
            var wood = new Color(0.93f, 0.74f, 0.47f);
            var ring = new Color(0.72f, 0.48f, 0.28f);
            for (var y = 0; y < s; y++)
            for (var x = 0; x < s; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f) - centre;
                var d = p.magnitude / radius;
                var wobble = 0.012f * Mathf.Sin(Mathf.Atan2(p.y, p.x) * 5f + d * 9f) + 0.006f * (Hash(x * 0.05f, y * 0.05f) - 0.5f);
                var t = Mathf.Repeat((d + wobble) * 11f, 1f);
                var line = Mathf.Clamp01(1f - Mathf.Abs(t - 0.5f) * 9f);
                c.Px[y * s + x] = Color.Lerp(wood, ring, 0.55f * line + 0.12f * d);
            }

            // A warm paint wash behind the row of steps, so the figures read on the grain.
            var band = new Rect(70, 330, s - 140, 390);
            c.Fill(p => Box(p, band.center, band.size * 0.5f, 60f), new Color(1f, 0.93f, 0.76f, 0.75f), 0f, band);
            c.Fill(p => Mathf.Abs(Box(p, band.center, band.size * 0.5f, 60f)) - 4f, Ink, 0f, new Rect(band.x - 10, band.y - 10, band.width + 20, band.height + 20));

            const float floor = 370f;
            const float size = 92f;
            var trunkH = TowerReach(size, 3) - 6f;
            for (var i = 0; i < 4; i++)
            {
                var x0 = 95f + i * 212f;
                // Gold pips (1..4) over each step.
                for (var k = 0; k <= i; k++)
                {
                    var pip = new Vector2(x0 + 18 + k * 30, 690);
                    c.Shape(p => Circle(p, pip, 11f), Gold, 4f, new Rect(pip.x - 20, pip.y - 20, 40, 40));
                }

                c.Fill(p => Box(p, new Vector2(x0 + 95, floor - 6), new Vector2(90, 5), 4), new Color(0.45f, 0.62f, 0.28f, 0.9f), 0f,
                    new Rect(x0 - 10, floor - 20, 210, 30));
                if (i < 3)
                    Arrow(c, new Vector2(x0 + 182, 560), new Vector2(x0 + 222, 560), 5f);
            }

            // 1: take the key mushroom from its cushion.
            var cushion = new Vector2(175, floor + 4);
            c.Fill(p => Ellipse(p, cushion, new Vector2(40, 10)), Leaf, 0f, new Rect(cushion.x - 50, cushion.y - 20, 100, 40));
            KeyShroom(c, cushion + new Vector2(0, 4), 22);
            Gnome(c, new Vector2(118, floor), 120, Pose.Point, 1, 1f, cushion + new Vector2(0, 26));
            Sparkle(c, cushion + new Vector2(0, 70), 24, Cyan);
            // 2: the tower of three by the trunk, the base holds the key.
            var foot2 = new Vector2(330, floor);
            KeyTrunk(c, 455, floor, 60, trunkH, false);
            Tower(c, foot2, size, 3, 0);
            // 3: pass it up, hand to hand.
            var foot3 = new Vector2(542, floor);
            KeyTrunk(c, 667, floor, 60, trunkH, false);
            Tower(c, foot3, size, 3, 2);
            Arrow(c, HoldPoint(foot3, size, 0) + new Vector2(26, 0), HoldPoint(foot3, size, 2) + new Vector2(26, -12), 5f);
            // 4: in the socket, the door swings open, out!
            RoundDoor(c, new Vector2(840, floor + 120), 100, 1f);
            Gnome(c, new Vector2(800, floor), 96, Pose.Run, 1);
            Gnome(c, new Vector2(880, floor), 90, Pose.ArmsUp, 1, 0.9f);

            // The treasure on top: the key mushroom, big, with its burst; a little trunk-and-socket under the row.
            Burst(c, new Vector2(512, 850), 120, new Color(1f, 0.9f, 0.5f, 0.9f));
            KeyShroom(c, new Vector2(512, 790), 60);
            Sparkle(c, new Vector2(600, 900), 26, Cyan);
            Sparkle(c, new Vector2(420, 880), 20, Gold);
            KeyTrunk(c, 512, 120, 80, 180, true);
            return (c.Px, s, s);
        }

        // ---------------- the key puzzle ----------------

        /// <summary>How high a gnome's seat is over the one below, as a fraction of its drawn size.</summary>
        private const float Step = 0.8f;

        /// <summary>Height of the top gnome's raised hands over the floor in a tower of <paramref name="count"/>.</summary>
        private static float TowerReach(float size, int count) => (count - 1) * size * Step + size * 0.8f;

        private static Vector2 Level(Vector2 foot, float size, int level) => foot + new Vector2(level * 4f, level * size * Step);

        /// <summary>Where the gnome at <paramref name="level"/> holds the key: in front, at chest height.</summary>
        private static Vector2 HoldPoint(Vector2 foot, float size, int level) => Level(foot, size, level) + new Vector2(size * 0.4f, size * 0.42f);

        private static void KeyShroom(Canvas c, Vector2 foot, float r) => ButtonShroom(c, foot, r, false);

        /// <summary>A gnome holding the key mushroom out in front, towards <paramref name="towards"/>.</summary>
        private static void HoldKey(Canvas c, Vector2 foot, float size, Vector2 towards)
        {
            Gnome(c, foot, size, Pose.Point, 1, 1f, towards);
            KeyShroom(c, HoldPoint(foot, size, 0) + new Vector2(6, -8), size * 0.17f);
        }

        /// <summary>
        /// A tower of <paramref name="count"/> gnomes; the one at <paramref name="holder"/> holds the key mushroom (-1: nobody). The top
        /// one strikes <paramref name="top"/> (pointing at <paramref name="target"/> when it points).
        /// </summary>
        private static void Tower(Canvas c, Vector2 foot, float size, int count, int holder = -1, Pose top = Pose.ArmsUp, Vector2? target = null)
        {
            for (var i = 0; i < count; i++)
            {
                var at = Level(foot, size, i);
                if (i == holder)
                    Gnome(c, at, size, Pose.Point, 1, 1f, HoldPoint(foot, size, i) + new Vector2(10, 4));
                else
                    Gnome(c, at, size, i == count - 1 ? top : Pose.Stand, 1, 1f, target);
            }

            if (holder >= 0)
                KeyShroom(c, HoldPoint(foot, size, holder) + new Vector2(6, -8), size * 0.17f);
        }

        /// <summary>The key trunk: a tall stump with three gold pips up its side and the socket on top (cyan and empty, or with the key).</summary>
        private static void KeyTrunk(Canvas c, float x, float floor, float width, float height, bool filled)
        {
            var top = new Vector2(x, floor + height);
            Stump(c, top, width, height);
            var area = new Rect(x - width, floor - 10, width * 2, height + 160);
            var pip = Mathf.Max(5f, width * 0.08f);
            for (var i = 0; i < 3; i++)
            {
                var q = new Vector2(x - width * 0.1f, floor + height * (0.2f + i * 0.27f));
                c.Shape(p => Circle(p, q, pip), Gold, 3f, area, 0.05f);
            }

            if (filled)
                KeyShroom(c, top + new Vector2(0, -3), width * 0.24f);
            else
            {
                c.Fill(p => Ellipse(p, top, new Vector2(width * 0.2f, 5f)), Ink, 0f, area);
                Sparkle(c, top + new Vector2(0, width * 0.35f), width * 0.22f, Cyan);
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

        // ---------------- the key medallion ----------------

        /// <summary>Where a deed's key medallion goes: centre in UV (0..1, v up) and radius as a fraction of the picture's height.</summary>
        internal static (Vector2 uv, float radius) KeySlot(Deed deed, float aspect)
        {
            var (wi, hi) = CanvasSize(aspect);
            float w = wi, h = hi;
            var sx = w / 1024f;
            (Vector2 px, float r) slot = deed switch
            {
                Deed.Boost => (new Vector2(512f, h - 165f), 95f),
                Deed.Tower => (new Vector2(512f, h - 165f), 92f),
                Deed.Jump => (new Vector2(205f, h - 175f), 105f),
                Deed.Pass => (new Vector2(512f, h - 150f), 86f),
                Deed.Place => (new Vector2(300f, h - 150f), 84f),
                Deed.Mark => (new Vector2(250f, h - 165f), 95f),
                _ => (Vector2.zero, 0f),
            };
            return (new Vector2(slot.px.x * sx / w, slot.px.y / h), slot.r / h);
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
            var (w, h) = CanvasSize(aspect);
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
                case Deed.Tower:
                {
                    // 1: the gnome with the key mushroom calls two friends to the trunk; 2: one climbs onto its shoulders (the key);
                    // 3: the tower of three stands by the trunk, the top one's hands at the socket.
                    var rs = Panels(c, 3, 23);
                    float F(Rect r) => r.yMin + r.height * 0.2f;
                    const float size = 125f;
                    var trunkH = TowerReach(size, 3) - 10f;
                    foreach (var r in rs)
                        KeyTrunk(c, r.xMax - 62, F(r), 86, trunkH, false);
                    Gnome(c, new Vector2(rs[0].xMin + 50, F(rs[0])), 100, Pose.Run, 1, 0.85f);
                    Speed(c, new Vector2(rs[0].xMin + 30, F(rs[0]) + 60), new Vector2(1, 0), 3, 40);
                    HoldKey(c, new Vector2(rs[0].xMin + 120, F(rs[0])), size, new Vector2(rs[0].xMin + 190, F(rs[0]) + 70));
                    Gnome(c, new Vector2(rs[1].xMin + 95, F(rs[1])), size, Pose.Stand);
                    Gnome(c, new Vector2(rs[1].xMin + 100, F(rs[1]) + size * Step + 25), size, Pose.Jump);
                    Sparkle(c, new Vector2(rs[1].xMin + 100, F(rs[1]) + size * Step + 20), 30, Gold);
                    Arrow(c, new Vector2(rs[1].xMin + 30, F(rs[1]) + 40), new Vector2(rs[1].xMin + 55, F(rs[1]) + size * Step + 10), 6f);
                    Tower(c, new Vector2(rs[2].xMin + 90, F(rs[2])), size, 3);
                    Burst(c, new Vector2(rs[2].xMin + 95, F(rs[2]) + TowerReach(size, 3) + 20), 44, Gold);
                    break;
                }
                case Deed.Pass:
                {
                    // The tower of three passes the key mushroom up, hand to hand: base -> middle -> top.
                    var rs = Panels(c, 3, 51);
                    float F(Rect r) => r.yMin + r.height * 0.2f;
                    const float size = 120f;
                    for (var i = 0; i < 3; i++)
                    {
                        var foot = new Vector2(rs[i].center.x - 40, F(rs[i]));
                        Tower(c, foot, size, 3, i);
                        if (i < 2)
                        {
                            var from = HoldPoint(foot, size, i) + new Vector2(16, 26);
                            var to = HoldPoint(foot, size, i + 1) + new Vector2(18, -6);
                            DashedArc(c, from, from + new Vector2(70, (to.y - from.y) * 0.6f), to + new Vector2(22, 0));
                        }
                        else
                            Burst(c, HoldPoint(foot, size, 2) + new Vector2(0, 30), 46, Gold);
                    }

                    break;
                }
                case Deed.Place:
                {
                    // 1: the top of the tower puts the key mushroom in the trunk's socket; 2: the round door swings open, everyone out.
                    var rs = Panels(c, 2, 71, new[] { false, true });
                    float F(Rect r) => r.yMin + r.height * 0.2f;
                    const float size = 112f;
                    var trunkH = TowerReach(size, 3) - 10f;
                    var trunkX = rs[0].xMax - 80;
                    KeyTrunk(c, trunkX, F(rs[0]), 90, trunkH, true);
                    Tower(c, new Vector2(rs[0].xMin + 95, F(rs[0])), size, 3, -1, Pose.Point, new Vector2(trunkX, F(rs[0]) + trunkH + 20));
                    Burst(c, new Vector2(trunkX, F(rs[0]) + trunkH + 20), 70, Gold);
                    RoundDoor(c, new Vector2(rs[1].center.x + 20, F(rs[1]) + 110), 105, 1f);
                    Gnome(c, new Vector2(rs[1].center.x - 60, F(rs[1])), 110, Pose.Run, 1);
                    Gnome(c, new Vector2(rs[1].center.x + 40, F(rs[1])), 100, Pose.ArmsUp, 1, 0.9f);
                    break;
                }
                case Deed.Mark:
                {
                    // 1: a gnome points at the key mushroom and a cyan marker pops over it; 2: the others see it and run there.
                    var rs = Panels(c, 2, 89);
                    float F(Rect r) => r.yMin + r.height * 0.2f;
                    var cushion = new Vector2(rs[0].xMax - 110, F(rs[0]) + 4);
                    c.Fill(p => Ellipse(p, cushion, new Vector2(60, 14)), Leaf, 0f, rs[0]);
                    KeyShroom(c, cushion + new Vector2(0, 6), 32);
                    Gnome(c, new Vector2(rs[0].xMin + 130, F(rs[0])), 150, Pose.Point, 1, 1f, cushion + new Vector2(0, 40));
                    PingMarker(c, cushion + new Vector2(0, 110), 38);
                    var spot = new Vector2(rs[1].xMax - 100, F(rs[1]) + 4);
                    c.Fill(p => Ellipse(p, spot, new Vector2(60, 14)), Leaf, 0f, rs[1]);
                    KeyShroom(c, spot + new Vector2(0, 6), 32);
                    PingMarker(c, spot + new Vector2(0, 110), 38);
                    Gnome(c, new Vector2(rs[1].xMin + 70, F(rs[1])), 120, Pose.Run, 1, 0.85f);
                    Gnome(c, new Vector2(rs[1].xMin + 190, F(rs[1])), 130, Pose.Run, 1);
                    Speed(c, new Vector2(rs[1].xMin + 40, F(rs[1]) + 70), new Vector2(1, 0), 3, 50);
                    Burst(c, spot + new Vector2(0, 150), 60, Cyan);
                    break;
                }
                case Deed.Door:
                {
                    // The whole way out: 1 take the key mushroom, 2 the tower of three by the trunk, 3 pass it up, 4 the door opens.
                    var rs = Panels(c, 4, 63, new[] { false, false, false, true });
                    float F(Rect r) => r.yMin + r.height * 0.18f;
                    const float size = 95f;
                    var trunkH = TowerReach(size, 3) - 6f;
                    var cushion = new Vector2(rs[0].center.x + 30, F(rs[0]) + 4);
                    c.Fill(p => Ellipse(p, cushion, new Vector2(42, 10)), Leaf, 0f, rs[0]);
                    KeyShroom(c, cushion + new Vector2(0, 4), 22);
                    Gnome(c, new Vector2(rs[0].center.x - 30, F(rs[0])), 118, Pose.Point, 1, 1f, cushion + new Vector2(0, 26));
                    Sparkle(c, cushion + new Vector2(0, 66), 24, Cyan);
                    var foot1 = new Vector2(rs[1].xMin + 65, F(rs[1]));
                    KeyTrunk(c, rs[1].xMax - 45, F(rs[1]), 60, trunkH, false);
                    Tower(c, foot1, size, 3, 0);
                    var foot2 = new Vector2(rs[2].xMin + 65, F(rs[2]));
                    KeyTrunk(c, rs[2].xMax - 45, F(rs[2]), 60, trunkH, false);
                    Tower(c, foot2, size, 3, 2);
                    Arrow(c, HoldPoint(foot2, size, 0) + new Vector2(28, 0), HoldPoint(foot2, size, 2) + new Vector2(28, -12), 5f);
                    RoundDoor(c, new Vector2(rs[3].center.x, F(rs[3]) + rs[3].height * 0.32f), rs[3].height * 0.32f, 1f);
                    Gnome(c, new Vector2(rs[3].center.x - 40, F(rs[3])), 85, Pose.Run, 1);
                    Gnome(c, new Vector2(rs[3].center.x + 35, F(rs[3])), 80, Pose.Run, 1, 0.8f);
                    break;
                }
            }

            // The key medallion of the deed, pointing at its key moment.
            var aim = deed switch
            {
                Deed.Boost => new Vector2(512f, 260f),
                Deed.Tower => new Vector2(500f, 300f),
                Deed.Jump => new Vector2(176f, 180f),
                Deed.Pass => new Vector2(560f, 330f),
                Deed.Place => new Vector2(430f, 420f),
                Deed.Mark => new Vector2(300f, 330f),
                _ => Vector2.zero,
            };
            aim.x *= w / 1024f;
            Medallion(c, deed, aspect, aim);
            return (c.Px, w, h);
        }

        /// <summary>
        /// Canvas pixels for a frame aspect: the height of the original 1024-wide, 1.36 design (so the figures keep their size and
        /// every vertical measure fits) and the width the aspect asks for. A wider frame is a wider scene, not smaller figures.
        /// </summary>
        internal static (int w, int h) CanvasSize(float aspect)
        {
            const int h = 753;
            return (Mathf.RoundToInt(h * aspect), h);
        }
    }
}
