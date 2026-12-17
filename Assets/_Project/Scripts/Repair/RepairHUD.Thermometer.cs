using BetterTogether.Bot;
using BetterTogether.Bot.Logic;
using BetterTogether.Localization;
using BetterTogether.Match;
using BetterTogether.Player;
using BetterTogether.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.Repair
{
    /// <summary>
    /// The camper's anger thermometer (top right, Fase 2 of the guided start): a vertical tube with a red bulb next to the camper's
    /// portrait. It reads the existing rage (<see cref="CampistaBot.Rage01"/>, replicated) and the acts of the repair
    /// (<see cref="CarRepair.Sabotage"/>, <see cref="ActRules"/>); it keeps no count of its own (<see cref="RageThermometer"/>).
    /// - Two marks at the rage's stage edges, one per act: a honey jar (act 1) and a pine cone (act 2, dark until act 2 starts).
    ///   Small annoyances raise the liquid, but it stops and trembles under the mark of the current act.
    /// - The act's trap breaks its mark: the glass cracks with a "crack!", the liquid jumps over and the icon is crossed out.
    /// - An act that ends without its trap leaves its icon grey.
    /// - At the top the camper's cap flies off: the gnomes win.
    /// - The portrait's face goes from calm to desperate with the rage.
    /// Presentation only, on every peer, derived every frame; a late joiner or a new master sees the current state without replaying
    /// the animations. Drawn sprites are made once; no allocations per frame.
    /// </summary>
    public sealed partial class RepairHUD
    {
        [Header("Anger thermometer")]
        [Tooltip("Seconds the thermometer stays on screen after the gnomes win, so the cap is seen flying off.")]
        [SerializeField, Min(0f)] private float _thermoEndLinger = 2.2f;
        [Tooltip("How fast the liquid follows the rage (higher is faster).")]
        [SerializeField, Min(0.1f)] private float _thermoFollow = 6f;
        [Tooltip("How far (0..1 of the tube) the liquid trembles while it presses under a mark.")]
        [SerializeField, Range(0f, 0.05f)] private float _thermoTremble = 0.012f;
        [Tooltip("Seconds of the crack of a mark (the text, the splash and the punch of the icon).")]
        [SerializeField, Min(0.1f)] private float _thermoCrackSeconds = 0.9f;
        [Tooltip("Seconds the cap takes to fly off the portrait.")]
        [SerializeField, Min(0.1f)] private float _thermoCapSeconds = 1.4f;

        private const float TubeHeight = 250f;
        private const float LiquidBottom = 6f;
        private const float LiquidTop = 8f;
        private const float LiquidHeight = TubeHeight - LiquidBottom - LiquidTop;
        private const int Droplets = 4;

        private GameObject _thermoRoot;
        private Image _thermoLiquid;
        private RectTransform _thermoTube;
        private readonly ThermoMarkView[] _thermoMarks = new ThermoMarkView[2];
        private TMP_Text _thermoCrack;
        private readonly RectTransform[] _thermoDrops = new RectTransform[Droplets];
        private RectTransform _thermoPortrait;
        private Image _thermoFeatures;
        private Image _thermoSweat;
        private RectTransform _thermoCap;
        private CanvasGroup _thermoCapGroup;

        private float _thermoFill;
        private bool _thermoPrimed;
        private int _thermoFace = -1;
        private float _thermoFacePunchAt = -10f;
        private bool _thermoCapGone;
        // Where the crack's word pops, beside the mark's icon (the illustrated look moves the icons to the right of the tube).
        private float _thermoCrackX = -62f;
        private float _thermoCapAt = -10f;
        private float _thermoCrackAt = -10f;
        private int _thermoCrackMark;
        private MatchPhase _thermoLastPhase;
        private float _thermoEndedAt = -10f;

        private static Sprite _circle;
        private static Sprite _softCircle;
        private static Sprite _capsule;
        private static Sprite _crackSprite;
        private static Sprite _jarBody;
        private static Sprite _jarLid;
        private static Sprite _coneBody;
        private static Sprite _coneScales;
        private static Sprite _faceSkin;
        private static Sprite _faceOutline;
        private static Sprite _sweatDrop;
        private static Sprite _capDome;
        private static Sprite _capBrim;
        private static readonly Sprite[] FaceSprites = new Sprite[4];

        private sealed class ThermoMarkView
        {
            public RectTransform Root;
            public Image Tick;
            public Image Crack;
            public Image Glow;
            public RectTransform Icon;
            public Image Body;
            public Image Detail;
            public Image Cross;
            public Color BodyColor;
            public Color DetailColor;
            public float At01;
            public ThermoMark Shown;
            public bool Valid;
        }

        private void UpdateThermometer(CarRepair repair, MatchManager match, PlayerCharacter local)
        {
            var now = Time.unscaledTime;
            var phase = match != null ? match.Phase : MatchPhase.Waiting;
            if (phase == MatchPhase.Ended && _thermoLastPhase == MatchPhase.Playing)
                _thermoEndedAt = now;
            _thermoLastPhase = phase;

            var gnomesWon = match != null && match.Result == MatchResult.GnomesWin;
            // It lingers after a win and after a draw: in both the burst that ended the match cracks a mark, and that crack is the news.
            var lingers = gnomesWon || match != null && match.Result == MatchResult.Draw;
            var show = repair != null && repair.IsReady && match != null && local != null
                       && (phase == MatchPhase.Playing || (phase == MatchPhase.Ended && lingers && now - _thermoEndedAt < _thermoEndLinger));
            if (_thermoRoot.activeSelf != show)
                _thermoRoot.SetActive(show);
            if (!show)
            {
                _thermoPrimed = false;
                return;
            }

            var theme = UiTheme.Safe;
            var needed = match.DisastersToWin;
            var disasters = repair.Disasters;
            var bot = CampistaBot.Instance;
            var edge1 = bot != null ? bot.StageEdge01(1) : 0.35f;
            var edge2 = bot != null ? bot.StageEdge01(2) : 0.7f;
            var top = RageThermometer.AtTop(disasters, needed) || gnomesWon;
            var ceiling = RageThermometer.Ceiling01(edge1, disasters, needed);
            // No bot (a player camper): the disasters alone place the liquid at the marks they opened.
            var rage = top ? 1f : bot != null ? Mathf.Min(bot.Rage01, ceiling) : edge1 * disasters;

            var dt = Time.unscaledDeltaTime;
            _thermoFill = _thermoPrimed ? Mathf.Lerp(_thermoFill, rage, 1f - Mathf.Exp(-_thermoFollow * dt)) : rage;
            // Act 1 closed without a sabotage (he ate his honey): nothing presses under its mark any more, it is out of reach.
            var currentAct = MatchAct.ForStep(repair.Step);
            var actClosed = currentAct == 1 && repair.HoneyState == HoneyStage.Eaten;
            var pressing = !top && !actClosed && RageThermometer.Pressing(rage, ceiling);
            var shown = _thermoFill;
            if (pressing)
                shown = Mathf.Min(shown, ceiling) - _thermoTremble * (0.5f + 0.5f * Mathf.Sin(now * 38f));
            _thermoLiquid.fillAmount = Mathf.Clamp01(shown);

            // Marks: where they sit, and how they look in this act.
            var sabotage = repair.Sabotage;
            PlaceMark(_thermoMarks[0], edge1);
            PlaceMark(_thermoMarks[1], edge2);
            for (var i = 0; i < _thermoMarks.Length; i++)
            {
                var mark = _thermoMarks[i];
                var state = RageThermometer.Mark(i + 1, sabotage, currentAct, actClosed);
                if (!mark.Valid || state != mark.Shown)
                {
                    if (_thermoPrimed && mark.Valid && state == ThermoMark.Broken)
                    {
                        _thermoCrackAt = now;
                        _thermoCrackMark = i;
                        _thermoCrack.rectTransform.anchoredPosition = new Vector2(_thermoCrackX, LiquidBottom + mark.At01 * LiquidHeight + 44f);
                        _thermoCrack.SetText(Loc.T("termometro.crac"));
                    }

                    ApplyMark(mark, state, theme);
                }

                // The mark the liquid presses under shakes a little; the lit one breathes.
                var shake = pressing && i == Mathf.Clamp(disasters, 0, 1) ? Mathf.Sin(now * 47f + i) * 2f : 0f;
                mark.Root.anchoredPosition = new Vector2(shake, mark.Root.anchoredPosition.y);
                // The alpha goes in steps of 1/40: Graphic.color skips a write that changes nothing, so most frames dirty nothing.
                if (state == ThermoMark.Current)
                    mark.Glow.color = UiTheme.WithAlpha(theme.ember, Mathf.Round((0.35f + 0.25f * Mathf.Sin(now * 4f)) * 40f) / 40f);
            }

            UpdateCrack(now);
            UpdateFace(top ? 3 : RageThermometer.Face(rage, edge1, edge2), now);
            UpdateCap(top, now);
            UpdateRageFace(_thermoFace, top, now);
            _thermoPrimed = true;
        }

        private static void PlaceMark(ThermoMarkView mark, float at01)
        {
            if (Mathf.Approximately(mark.At01, at01))
                return;
            mark.At01 = at01;
            mark.Root.anchoredPosition = new Vector2(0f, LiquidBottom + at01 * LiquidHeight);
        }

        private static void ApplyMark(ThermoMarkView mark, ThermoMark state, UiTheme theme)
        {
            mark.Shown = state;
            mark.Valid = true;
            var broken = state == ThermoMark.Broken;
            mark.Tick.enabled = !broken;
            mark.Crack.enabled = broken;
            mark.Cross.enabled = broken;
            mark.Glow.enabled = state == ThermoMark.Current;
            mark.Tick.color = state == ThermoMark.Escaped ? theme.inkSoft : theme.ink;
            switch (state)
            {
                case ThermoMark.Waiting:
                    // Off: a dark silhouette until its act starts.
                    mark.Body.color = theme.shade;
                    mark.Detail.color = theme.shade;
                    break;
                case ThermoMark.Escaped:
                    // Grey: its act ended without the trap.
                    mark.Body.color = UiTheme.WithAlpha(theme.plaster, 0.8f);
                    mark.Detail.color = UiTheme.WithAlpha(theme.inkSoft, 0.8f);
                    break;
                default:
                    mark.Body.color = mark.BodyColor;
                    mark.Detail.color = mark.DetailColor;
                    break;
            }
        }

        // The crack of a mark: the text pops, the icon punches and a few drops of liquid jump over it.
        private void UpdateCrack(float now)
        {
            var t = now - _thermoCrackAt;
            var on = t >= 0f && t < _thermoCrackSeconds;
            if (_thermoCrack.gameObject.activeSelf != on)
                _thermoCrack.gameObject.SetActive(on);
            for (var i = 0; i < Droplets; i++)
            {
                if (_thermoDrops[i].gameObject.activeSelf != on)
                    _thermoDrops[i].gameObject.SetActive(on);
            }

            var icon = _thermoMarks[_thermoCrackMark].Icon;
            if (!on)
            {
                if (icon.localScale.x != 1f)
                    icon.localScale = Vector3.one;
                return;
            }

            var k = t / _thermoCrackSeconds;
            _thermoCrack.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.7f, 1f, Mathf.Clamp01(t / 0.18f));
            _thermoCrack.alpha = 1f - Mathf.Clamp01((k - 0.6f) / 0.4f);
            icon.localScale = Vector3.one * Mathf.Lerp(1.45f, 1f, Mathf.Clamp01(t / 0.3f));

            var y = LiquidBottom + _thermoMarks[_thermoCrackMark].At01 * LiquidHeight;
            for (var i = 0; i < Droplets; i++)
            {
                var side = i - (Droplets - 1) * 0.5f;
                var x = side * 34f * t;
                var up = (150f + 30f * Mathf.Abs(side)) * t - 420f * t * t;
                _thermoDrops[i].anchoredPosition = new Vector2(x, y + 6f + up);
                _thermoDrops[i].localScale = Vector3.one * (1f - 0.6f * k);
            }
        }

        private void UpdateFace(int face, float now)
        {
            if (face != _thermoFace)
            {
                if (_thermoPrimed)
                    _thermoFacePunchAt = now;
                _thermoFace = face;
                _thermoFeatures.sprite = FaceSprites[Mathf.Clamp(face, 0, FaceSprites.Length - 1)];
            }

            var sweat = face >= 3;
            if (_thermoSweat.enabled != sweat)
                _thermoSweat.enabled = sweat;
            if (sweat)
                _thermoSweat.rectTransform.anchoredPosition = new Vector2(0f, -Mathf.Repeat(now * 18f, 14f));

            var p = Mathf.Clamp01((now - _thermoFacePunchAt) / 0.25f);
            _thermoPortrait.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, p);
        }

        // At the top the camper's cap flies off the portrait; a new match puts it back.
        private void UpdateCap(bool top, float now)
        {
            if (top && !_thermoCapGone)
            {
                _thermoCapGone = true;
                _thermoCapAt = _thermoPrimed ? now : now - _thermoCapSeconds;
            }
            else if (!top && _thermoCapGone)
            {
                _thermoCapGone = false;
                _thermoCap.anchoredPosition = Vector2.zero;
                _thermoCap.localRotation = Quaternion.identity;
                _thermoCapGroup.alpha = 1f;
                return;
            }

            if (!_thermoCapGone)
                return;

            var t = Mathf.Clamp(now - _thermoCapAt, 0f, _thermoCapSeconds);
            _thermoCap.anchoredPosition = new Vector2(70f * t, 330f * t - 90f * t * t);
            _thermoCap.localRotation = Quaternion.Euler(0f, 0f, -260f * t);
            _thermoCapGroup.alpha = 1f - t / _thermoCapSeconds;
        }

        #region Build

        private void BuildThermometer(UiTheme theme)
        {
            BuildThermoSprites();

            _thermoRoot = new GameObject("ThermometerRoot", typeof(RectTransform));
            _thermoRoot.transform.SetParent(_canvasRect, false);
            Stretch((RectTransform)_thermoRoot.transform);
            // A nested canvas of its own: the breathing glow, the shake and the liquid change every frame, and without it each change
            // would rebuild the whole HUD canvas. Nothing in it takes clicks, so it needs no raycaster.
            _thermoRoot.AddComponent<Canvas>();

            // Top right, under the disasters count: the portrait on the right, the tube to its left.
            var box = new GameObject("Termometro", typeof(RectTransform));
            box.transform.SetParent(_thermoRoot.transform, false);
            var boxRect = (RectTransform)box.transform;
            boxRect.anchorMin = boxRect.anchorMax = new Vector2(1f, 1f);
            boxRect.pivot = new Vector2(1f, 1f);
            boxRect.anchoredPosition = new Vector2(-30f, -84f);
            boxRect.sizeDelta = new Vector2(250f, 340f);

            // The tube: an ink outline, the glass, the liquid (filled from the bottom) and the bulb.
            var outline = NewImage("Contorno", box.transform, theme.ink);
            outline.sprite = _capsule;
            outline.type = Image.Type.Sliced;
            PlaceTopRight(outline.rectTransform, new Vector2(-170f, -9f), new Vector2(48f, TubeHeight + 10f), new Vector2(0.5f, 1f));

            var glass = NewImage("Tubo", box.transform, UiTheme.WithAlpha(theme.cream, 0.85f));
            glass.sprite = _capsule;
            glass.type = Image.Type.Sliced;
            _thermoTube = glass.rectTransform;
            PlaceTopRight(_thermoTube, new Vector2(-170f, -14f), new Vector2(38f, TubeHeight), new Vector2(0.5f, 1f));

            _thermoLiquid = NewImage("Liquido", _thermoTube, theme.hat);
            _thermoLiquid.sprite = WhiteSprite();
            _thermoLiquid.type = Image.Type.Filled;
            _thermoLiquid.fillMethod = Image.FillMethod.Vertical;
            _thermoLiquid.fillOrigin = (int)Image.OriginVertical.Bottom;
            var liquid = _thermoLiquid.rectTransform;
            liquid.anchorMin = Vector2.zero;
            liquid.anchorMax = Vector2.one;
            liquid.offsetMin = new Vector2(9f, LiquidBottom);
            liquid.offsetMax = new Vector2(-9f, -LiquidTop);

            var bulbOutline = NewImage("BulboContorno", box.transform, theme.ink);
            bulbOutline.sprite = _circle;
            PlaceTopRight(bulbOutline.rectTransform, new Vector2(-170f, -14f - TubeHeight + 6f), new Vector2(76f, 76f), new Vector2(0.5f, 0.5f));
            var bulb = NewImage("Bulbo", bulbOutline.transform, theme.hat);
            bulb.sprite = _circle;
            bulb.rectTransform.sizeDelta = new Vector2(62f, 62f);

            // The marks, children of the tube so they sit on the liquid's scale.
            _thermoMarks[0] = BuildMark("MarcaMiel", _jarBody, _jarLid, theme.ember, theme.wood, theme);
            _thermoMarks[1] = BuildMark("MarcaPina", _coneBody, _coneScales, theme.wood, theme.woodDark, theme);

            _thermoCrack = NewText("Crac", _thermoTube, theme, 30f, theme.hatDark);
            _thermoCrack.rectTransform.anchorMin = _thermoCrack.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            _thermoCrack.rectTransform.sizeDelta = new Vector2(170f, 40f);
            _thermoCrack.gameObject.SetActive(false);

            for (var i = 0; i < Droplets; i++)
            {
                var drop = NewImage("Gota", _thermoTube, theme.hat);
                drop.sprite = _circle;
                var rect = drop.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                rect.sizeDelta = new Vector2(12f, 12f);
                drop.gameObject.SetActive(false);
                _thermoDrops[i] = rect;
            }

            // The camper's portrait: outline, skin, the face of the moment, a sweat drop and the cap (which can fly off).
            var portrait = new GameObject("Retrato", typeof(RectTransform));
            portrait.transform.SetParent(box.transform, false);
            _thermoPortrait = (RectTransform)portrait.transform;
            PlaceTopRight(_thermoPortrait, new Vector2(-62f, -70f), new Vector2(124f, 124f), new Vector2(0.5f, 0.5f));
            StretchedImage("Contorno", _thermoPortrait, _faceOutline, theme.ink);
            StretchedImage("Piel", _thermoPortrait, _faceSkin, theme.woodLight);
            _thermoFeatures = StretchedImage("Cara", _thermoPortrait, FaceSprites[0], theme.ink);
            _thermoSweat = NewImage("Sudor", _thermoPortrait, theme.roleGnome);
            _thermoSweat.sprite = _sweatDrop;
            Stretch(_thermoSweat.rectTransform);
            _thermoSweat.enabled = false;

            var cap = new GameObject("Gorra", typeof(RectTransform), typeof(CanvasGroup));
            cap.transform.SetParent(_thermoPortrait, false);
            _thermoCap = (RectTransform)cap.transform;
            Stretch(_thermoCap);
            _thermoCapGroup = cap.GetComponent<CanvasGroup>();
            _thermoCapGroup.interactable = false;
            _thermoCapGroup.blocksRaycasts = false;
            StretchedImage("Visera", _thermoCap, _capBrim, theme.woodDark);
            StretchedImage("Copa", _thermoCap, _capDome, theme.roleCamper);

            // The stone frame and the illustrated head (RepairHUD.RageFaces).
            DressThermometer(boxRect, theme);
            _thermoRoot.SetActive(false);
        }

        private ThermoMarkView BuildMark(string name, Sprite body, Sprite detail, Color bodyColor, Color detailColor, UiTheme theme)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_thermoTube, false);
            var root = (RectTransform)go.transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.sizeDelta = Vector2.zero;

            var mark = new ThermoMarkView { Root = root, BodyColor = bodyColor, DetailColor = detailColor, At01 = -1f };
            mark.Tick = NewImage("Raya", root, theme.ink);
            mark.Tick.sprite = WhiteSprite();
            mark.Tick.rectTransform.sizeDelta = new Vector2(58f, 6f);
            mark.Crack = NewImage("Grieta", root, theme.ink);
            mark.Crack.sprite = _crackSprite;
            mark.Crack.rectTransform.sizeDelta = new Vector2(64f, 24f);
            mark.Crack.enabled = false;

            var iconGo = new GameObject("Icono", typeof(RectTransform));
            iconGo.transform.SetParent(root, false);
            mark.Icon = (RectTransform)iconGo.transform;
            mark.Icon.anchoredPosition = new Vector2(-62f, 0f);
            mark.Icon.sizeDelta = new Vector2(50f, 50f);
            mark.Glow = NewImage("Brillo", mark.Icon, UiTheme.WithAlpha(theme.ember, 0.4f));
            mark.Glow.sprite = _softCircle;
            mark.Glow.rectTransform.sizeDelta = new Vector2(84f, 84f);
            mark.Glow.enabled = false;
            mark.Body = StretchedImage("Cuerpo", mark.Icon, body, bodyColor);
            mark.Detail = StretchedImage("Detalle", mark.Icon, detail, detailColor);
            // Crossed out as done when its trap bursts.
            mark.Cross = NewImage("Tachado", mark.Icon, theme.ink);
            mark.Cross.sprite = WhiteSprite();
            mark.Cross.rectTransform.sizeDelta = new Vector2(62f, 6f);
            mark.Cross.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 35f);
            mark.Cross.enabled = false;
            return mark;
        }

        private static Image StretchedImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var image = NewImage(name, parent, color);
            image.sprite = sprite;
            Stretch(image.rectTransform);
            return image;
        }

        private static void PlaceTopRight(RectTransform rect, Vector2 position, Vector2 size, Vector2 pivot)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        #endregion

        #region Drawn sprites

        // White shapes with soft edges, drawn once from signed distances (in pixels, negative inside) and tinted by the images.
        private delegate float Shape(float x, float y);

        private static void BuildThermoSprites()
        {
            if (_circle != null)
                return;

            _circle = Draw(64, 64, (x, y) => Circle(x, y, 32f, 32f, 31f));
            _softCircle = Draw(64, 64, (x, y) => Circle(x, y, 32f, 32f, 4f) / 27f, soft: true);
            _capsule = Draw(32, 64, (x, y) => RoundBox(x, y, 16f, 32f, 15f, 31f, 15f), new Vector4(15f, 16f, 15f, 16f));
            _crackSprite = Draw(64, 24, (x, y) => Polyline(x, y, CrackPoints, 1.6f));

            // Honey jar: the body (honey) and the lid.
            _jarBody = Draw(64, 64, (x, y) => Mathf.Min(RoundBox(x, y, 32f, 24f, 21f, 20f, 9f), RoundBox(x, y, 32f, 46f, 13f, 5f, 2f)));
            _jarLid = Draw(64, 64, (x, y) => RoundBox(x, y, 32f, 54f, 17f, 5f, 2.5f));

            // Pine cone: the body and its scales with the stem.
            _coneBody = Draw(64, 64, (x, y) => Ellipse(x, y, 32f, 28f, 16f, 23f));
            _coneScales = Draw(64, 64, (x, y) =>
            {
                var d = Segment(x, y, 32f, 50f, 32f, 61f, 2.5f);
                for (var row = 0; row < 3; row++)
                {
                    var cy = 16f + row * 11f;
                    d = Mathf.Min(d, Segment(x, y, 20f, cy + 5f, 32f, cy - 1f, 1.6f));
                    d = Mathf.Min(d, Segment(x, y, 32f, cy - 1f, 44f, cy + 5f, 1.6f));
                }
                return d;
            });

            // The portrait (128 × 128, all layers aligned): outline, skin, faces, sweat and the cap.
            _faceOutline = Draw(128, 128, (x, y) => Circle(x, y, 64f, 56f, 52f));
            _faceSkin = Draw(128, 128, (x, y) => Circle(x, y, 64f, 56f, 47f));
            FaceSprites[0] = Draw(128, 128, (x, y) => Mathf.Min(Eyes(x, y, 6f), Arc(x, y, 64f, 52f, 18f, 200f, 340f, 2.6f)));
            FaceSprites[1] = Draw(128, 128, (x, y) => Mathf.Min(Mathf.Min(Eyes(x, y, 6f), Segment(x, y, 50f, 36f, 78f, 36f, 2.6f)),
                Mathf.Min(Segment(x, y, 36f, 74f, 54f, 74f, 2.4f), Segment(x, y, 74f, 74f, 92f, 74f, 2.4f))));
            FaceSprites[2] = Draw(128, 128, (x, y) => Mathf.Min(Mathf.Min(Eyes(x, y, 5.5f), Arc(x, y, 64f, 22f, 18f, 35f, 145f, 2.6f)),
                Mathf.Min(Segment(x, y, 34f, 78f, 56f, 70f, 3f), Segment(x, y, 72f, 70f, 94f, 78f, 3f))));
            FaceSprites[3] = Draw(128, 128, (x, y) => Mathf.Min(Mathf.Min(Eyes(x, y, 8f),
                    Ellipse(x, y, 64f, 32f, 13f, 10f)),
                Mathf.Min(Segment(x, y, 34f, 70f, 56f, 77f, 3f), Segment(x, y, 72f, 77f, 94f, 70f, 3f))));
            _sweatDrop = Draw(128, 128, (x, y) => Mathf.Min(Circle(x, y, 100f, 62f, 6f), Segment(x, y, 100f, 64f, 100f, 76f, 1.5f) - 1.5f));
            _capDome = Draw(128, 128, (x, y) => Mathf.Max(Circle(x, y, 64f, 88f, 40f), 90f - y));
            _capBrim = Draw(128, 128, (x, y) => RoundBox(x, y, 80f, 89f, 44f, 5f, 4.5f));
        }

        private static readonly Vector2[] CrackPoints =
        {
            new(2f, 12f), new(13f, 18f), new(22f, 6f), new(32f, 16f), new(42f, 4f), new(52f, 15f), new(62f, 10f),
        };

        private static float Eyes(float x, float y, float r) => Mathf.Min(Circle(x, y, 46f, 60f, r), Circle(x, y, 82f, 60f, r));

        private static Sprite Draw(int width, int height, Shape shape, Vector4 border = default, bool soft = false)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var d = shape(x + 0.5f, y + 0.5f);
                    var a = soft ? 1f - Mathf.Clamp01(d) : Mathf.Clamp01(0.5f - d);
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        private static float Circle(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

        private static float Ellipse(float x, float y, float cx, float cy, float a, float b)
        {
            var nx = (x - cx) / a;
            var ny = (y - cy) / b;
            return (Mathf.Sqrt(nx * nx + ny * ny) - 1f) * Mathf.Min(a, b);
        }

        private static float RoundBox(float x, float y, float cx, float cy, float hx, float hy, float r)
        {
            var qx = Mathf.Abs(x - cx) - hx + r;
            var qy = Mathf.Abs(y - cy) - hy + r;
            var outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static float Segment(float x, float y, float ax, float ay, float bx, float by, float half)
        {
            var px = x - ax;
            var py = y - ay;
            var dx = bx - ax;
            var dy = by - ay;
            var h = Mathf.Clamp01((px * dx + py * dy) / Mathf.Max(0.0001f, dx * dx + dy * dy));
            var ex = px - dx * h;
            var ey = py - dy * h;
            return Mathf.Sqrt(ex * ex + ey * ey) - half;
        }

        private static float Polyline(float x, float y, Vector2[] points, float half)
        {
            var d = float.MaxValue;
            for (var i = 1; i < points.Length; i++)
                d = Mathf.Min(d, Segment(x, y, points[i - 1].x, points[i - 1].y, points[i].x, points[i].y, half));
            return d;
        }

        // A stroke along a circle between two angles (degrees, counter-clockwise from +x), with round ends.
        private static float Arc(float x, float y, float cx, float cy, float r, float from, float to, float half)
        {
            var angle = Mathf.Atan2(y - cy, x - cx) * Mathf.Rad2Deg;
            if (angle < 0f)
                angle += 360f;
            if (angle >= from && angle <= to)
                return Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r) - half;

            var a = from * Mathf.Deg2Rad;
            var b = to * Mathf.Deg2Rad;
            var da = Circle(x, y, cx + r * Mathf.Cos(a), cy + r * Mathf.Sin(a), half);
            var db = Circle(x, y, cx + r * Mathf.Cos(b), cy + r * Mathf.Sin(b), half);
            return Mathf.Min(da, db);
        }

        #endregion
    }
}
