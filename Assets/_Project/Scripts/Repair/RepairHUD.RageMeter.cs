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
    /// The camper's anger meter (top right), in place of the old thermometer: a stone plaque in the menus' Figma look with the
    /// camper's illustrated head popping out of its left side and a glossy bar that fills from green to red.
    /// - Every thing that angers him (a can or a thrown item, a dance, the horn, the campfire, the honey, a big prank) pops a word
    ///   with its points ("+4 ¡Lata!") over the tip of the bar, punches the plaque and fills the bar a little: a light "gain" part
    ///   shows the new level at once and the liquid catches up just after, like a fighting game's health bar.
    /// - The head changes by thirds (annoyed, angry, furious) with a crossfade and a shake going up; it trembles when furious.
    /// - Close to furious the head glows red behind and steams; when the gnomes win it shakes hard and steams at full.
    /// - Left alone he calms down slowly (CampistaBot), so the bar drains, never under what the big pranks left.
    /// Presentation only, on every peer, from the replicated rage (<see cref="CampistaBot.Rage01"/>) and its last hit
    /// (<see cref="CampistaBot.RageHitSeq"/>). Without a bot (a player camper) the big pranks alone move it. Pools, no allocations
    /// per frame apart from a pop-up's text. Notes: Docs/ui-medidor-enojo.md. Off (<see cref="_rageMeterOn"/>): the old thermometer.
    /// </summary>
    public sealed partial class RepairHUD
    {
        [Header("Anger meter")]
        [Tooltip("Use the anger meter (stone plaque, illustrated head, bar). Off = the old thermometer.")]
        [SerializeField] private bool _rageMeterOn = true;
        [Tooltip("Faces from the mildest to the angriest. Empty = Resources/CampistaMolesto, CampistaEnojado, CampistaFurioso.")]
        [SerializeField] private Sprite[] _rageMeterFaces;
        [Tooltip("Stone and parchment frame of the plaque (sliced). Empty = Resources/TableroMisiones.")]
        [SerializeField] private Sprite _rageMeterFrame;
        [Tooltip("How fast the liquid catches up with the rage (higher is faster).")]
        [SerializeField, Min(0.1f)] private float _rageMeterFollow = 4f;
        [Tooltip("Seconds the light gain part shows before the liquid starts to catch up.")]
        [SerializeField, Min(0f)] private float _rageMeterCatchDelay = 0.3f;
        [Tooltip("Seconds a pop-up (\"+4 ¡Lata!\") stays on screen.")]
        [SerializeField, Min(0.2f)] private float _rageMeterPopSeconds = 1.3f;

        private const int MeterPops = 4;
        private const int MeterSteam = 7;
        private const int MeterBubbles = 6;
        private const float MeterBarWidth = 270f;
        private const float MeterBarHeight = 38f;
        private const string MeterFrameResource = "TableroMisiones";
        private static readonly string[] MeterFaceResources = { "CampistaMolesto", "CampistaEnojado", "CampistaFurioso" };

        private GameObject _meterRoot;
        private RectTransform _meterPlaque;
        private RectTransform _meterHead;
        private Image _meterFace;
        private Image _meterFaceBefore;
        private Image _meterHeat;
        private Image _meterLiquid;
        private Image _meterGain;
        private Image _meterTip;
        private Image _meterBarGlow;
        private Image _meterShine;
        private TMP_Text _meterLevel;
        private Sprite[] _meterFaceSprites;
        private readonly TMP_Text[] _meterPopText = new TMP_Text[MeterPops];
        private readonly float[] _meterPopAt = new float[MeterPops];
        private readonly float[] _meterPopX = new float[MeterPops];
        private readonly RectTransform[] _meterSteam = new RectTransform[MeterSteam];
        private readonly Image[] _meterSteamImage = new Image[MeterSteam];
        private readonly float[] _meterSteamAt = new float[MeterSteam];
        private readonly float[] _meterSteamX = new float[MeterSteam];
        private readonly RectTransform[] _meterBubbles = new RectTransform[MeterBubbles];

        private bool _meterPrimed;
        private float _meterShown;
        private float _meterTarget;
        private float _meterRaisedAt = -10f;
        private int _meterLevelShown = -1;
        private int _meterFaceShown = -1;
        private Language _meterLanguage;
        private float _meterFaceAt = -10f;
        private bool _meterFaceUp;
        private float _meterHitAt = -10f;
        private byte _meterHitSeq;
        private int _meterDisasters;
        private int _meterNextPop;
        private int _meterNextSteam;
        private float _meterSteamDue;
        private MatchPhase _meterLastPhase;
        private float _meterEndedAt = -10f;

        private static Sprite _meterBarSprite;

        #region Update

        private void UpdateRageMeter(CarRepair repair, MatchManager match, PlayerCharacter local)
        {
            var now = Time.unscaledTime;
            var phase = match != null ? match.Phase : MatchPhase.Waiting;
            if (phase == MatchPhase.Ended && _meterLastPhase == MatchPhase.Playing)
                _meterEndedAt = now;
            _meterLastPhase = phase;

            var gnomesWon = match != null && match.Result == MatchResult.GnomesWin;
            var lingers = gnomesWon || match != null && match.Result == MatchResult.Draw;
            var show = repair != null && repair.IsReady && match != null && local != null
                       && (phase == MatchPhase.Playing || (phase == MatchPhase.Ended && lingers && now - _meterEndedAt < _thermoEndLinger));
            if (_meterRoot.activeSelf != show)
                _meterRoot.SetActive(show);
            if (!show)
            {
                _meterPrimed = false;
                return;
            }

            var dt = Time.unscaledDeltaTime;
            var needed = match.DisastersToWin;
            var disasters = repair.Disasters;
            var bot = CampistaBot.Instance;
            var top = RageThermometer.AtTop(disasters, needed) || gnomesWon;
            var target = top ? 1f : bot != null ? bot.Rage01 : Mathf.Clamp01(disasters / (float)Mathf.Max(1, needed)) * 0.9f;

            // The hits: every new one pops its word; without a bot the big pranks are the only ones.
            if (bot != null)
            {
                var seq = bot.RageHitSeq;
                if (_meterPrimed && seq != _meterHitSeq)
                    PopRageHit(bot.RageHitKind, bot.RageHitPoints, now);
                _meterHitSeq = seq;
            }
            else
            {
                if (_meterPrimed && disasters > _meterDisasters)
                    PopRageHit(RageHit.Prank, 0, now);
            }

            _meterDisasters = disasters;

            // The fill: going up, the gain part jumps at once and the liquid follows after a short delay; going down both drain.
            if (!_meterPrimed)
            {
                _meterShown = target;
                _meterTarget = target;
            }

            if (target > _meterTarget + 0.001f)
                _meterRaisedAt = now;
            _meterTarget = target;
            if (target < _meterShown || now - _meterRaisedAt >= _rageMeterCatchDelay)
                _meterShown = Mathf.Lerp(_meterShown, target, 1f - Mathf.Exp(-_rageMeterFollow * dt));
            if (Mathf.Abs(_meterShown - target) < 0.002f)
                _meterShown = target;

            var shown = Mathf.Round(_meterShown * 400f) / 400f;
            _meterLiquid.fillAmount = shown;
            _meterGain.fillAmount = Mathf.Max(shown, target);
            _meterShine.fillAmount = Mathf.Clamp01((shown * MeterBarWidth - 14f) / (MeterBarWidth - 24f));
            var heat = MeterHeat(Mathf.Max(shown, target));
            var tip = _meterTip.rectTransform;
            tip.anchoredPosition = new Vector2(MeterBarWidth * Mathf.Max(shown, 0.04f) - 4f, 0f);
            var hit = now - _meterHitAt;
            var tipPulse = hit < 0.35f ? 1f + 0.6f * (1f - hit / 0.35f) : 1f + 0.08f * Mathf.Sin(now * 5f);
            tip.localScale = new Vector3(tipPulse, tipPulse, 1f);
            _meterTip.color = UiTheme.WithAlpha(heat, Mathf.Round(0.55f * 40f) / 40f);
            _meterTip.enabled = shown > 0.01f;

            // Bubbles drift along the liquid.
            for (var i = 0; i < MeterBubbles; i++)
            {
                var bubble = _meterBubbles[i];
                var x = Mathf.Repeat(i * 0.173f + now * (0.05f + 0.012f * i), 1f) * MeterBarWidth * shown;
                var y = Mathf.Sin(now * (2.1f + i * 0.4f) + i) * 6f;
                bubble.anchoredPosition = new Vector2(x, y);
                var visible = shown > 0.06f && x > 10f;
                if (bubble.gameObject.activeSelf != visible)
                    bubble.gameObject.SetActive(visible);
            }

            // Near furious the bar and the head glow, pulsing.
            var furyGlow = Mathf.Clamp01((Mathf.Max(shown, target) - 0.55f) / 0.35f);
            var pulse = 0.75f + 0.25f * Mathf.Sin(now * (3f + 5f * furyGlow));
            _meterBarGlow.color = UiTheme.WithAlpha(heat, Mathf.Round(furyGlow * 0.7f * pulse * 40f) / 40f);
            _meterHeat.color = UiTheme.WithAlpha(heat, Mathf.Round((0.15f + 0.6f * furyGlow) * pulse * 40f) / 40f);

            UpdateMeterFace(Mathf.Max(shown, target), top, now);
            UpdateMeterPlaque(now);
            UpdateMeterPops(now);
            UpdateMeterSteam(furyGlow, top, now, dt);
            _meterPrimed = true;
        }

        private void PopRageHit(RageHit kind, int points, float now)
        {
            _meterHitAt = now;
            var key = kind switch
            {
                RageHit.Can => "enojo.lata",
                RageHit.Throw => "enojo.golpe",
                RageHit.Dance => "enojo.baile",
                RageHit.Horn => "enojo.bocina",
                RageHit.Campfire => "enojo.fogata",
                RageHit.Honey => "enojo.miel",
                _ => "enojo.travesura",
            };

            var text = _meterPopText[_meterNextPop];
            text.SetText(points > 0 ? "+" + points + " " + Loc.T(key) : Loc.T(key));
            text.gameObject.SetActive(true);
            _meterPopAt[_meterNextPop] = now;
            _meterPopX[_meterNextPop] = MeterBarWidth * Mathf.Clamp(_meterTarget, 0.15f, 0.85f) + (_meterNextPop % 2 == 0 ? -14f : 14f);
            _meterNextPop = (_meterNextPop + 1) % MeterPops;
        }

        private void UpdateMeterPops(float now)
        {
            for (var i = 0; i < MeterPops; i++)
            {
                var text = _meterPopText[i];
                if (!text.gameObject.activeSelf)
                    continue;

                var t = (now - _meterPopAt[i]) / _rageMeterPopSeconds;
                if (t >= 1f)
                {
                    text.gameObject.SetActive(false);
                    continue;
                }

                var rise = 1f - (1f - t) * (1f - t);
                text.rectTransform.anchoredPosition = new Vector2(_meterPopX[i], 40f + 56f * rise);
                var scale = t < 0.12f ? Mathf.Lerp(1.8f, 1f, t / 0.12f) : 1f;
                text.rectTransform.localScale = new Vector3(scale, scale, 1f);
                text.alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            }
        }

        private void UpdateMeterPlaque(float now)
        {
            var t = now - _meterHitAt;
            if (t < 0.3f)
            {
                var k = 1f - t / 0.3f;
                var s = 1f + 0.06f * k;
                _meterPlaque.localScale = new Vector3(s, s, 1f);
                _meterPlaque.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 60f) * 2.5f * k);
            }
            else if (_meterPlaque.localScale.x != 1f)
            {
                _meterPlaque.localScale = Vector3.one;
                _meterPlaque.localRotation = Quaternion.identity;
            }
        }

        private void UpdateMeterFace(float level01, bool top, float now)
        {
            var face = top ? 2 : level01 >= 2f / 3f ? 2 : level01 >= 1f / 3f ? 1 : 0;
            if (face != _meterFaceShown)
            {
                var animate = _meterPrimed && _meterFaceShown >= 0;
                if (animate)
                {
                    _meterFaceBefore.sprite = _meterFace.sprite;
                    _meterFaceBefore.enabled = true;
                }

                _meterFaceUp = animate && face > _meterFaceShown;
                _meterFaceAt = animate ? now : now - 10f;
                _meterFaceShown = face;
                _meterFace.sprite = _meterFaceSprites[face];
            }

            // The level's name: calm while almost empty, then the face's.
            var level = top ? 3 : face == 0 && level01 < 0.08f ? 0 : face + 1;
            if (level != _meterLevelShown || _meterLanguage != Loc.Current)
            {
                _meterLevelShown = level;
                _meterLanguage = Loc.Current;
                _meterLevel.SetText(Loc.T("termometro.nivel" + level));
            }

            var t = now - _meterFaceAt;
            if (_meterFaceBefore.enabled)
            {
                var fade = Mathf.Clamp01(t / 0.18f);
                if (fade >= 1f)
                    _meterFaceBefore.enabled = false;
                else
                    _meterFaceBefore.color = new Color(1f, 1f, 1f, 1f - fade);
            }

            // A hit nods the head; going up a level shakes it; furious it trembles; the gnomes' win shakes it hard.
            var angle = 0f;
            var scale = 1f;
            var hit = now - _meterHitAt;
            if (top)
            {
                angle = Mathf.Sin(now * 31f) * 9f;
                scale = 1f + 0.07f * Mathf.Abs(Mathf.Sin(now * 9f));
            }
            else if (_meterFaceUp && t < 0.6f)
            {
                var k = 1f - t / 0.6f;
                angle = Mathf.Sin(t * 50f) * 13f * k * k;
                scale = 1f + 0.16f * k * k;
            }
            else
            {
                if (hit < 0.35f)
                {
                    var k = 1f - hit / 0.35f;
                    angle = Mathf.Sin(hit * 45f) * 6f * k;
                    scale = 1f + 0.08f * k;
                }

                if (face == 2)
                    angle += Mathf.Sin(now * 43f) * 1.8f;
            }

            _meterHead.localRotation = Quaternion.Euler(0f, 0f, angle);
            _meterHead.localScale = new Vector3(scale, scale, 1f);
        }

        private void UpdateMeterSteam(float fury, bool top, float now, float dt)
        {
            if (top)
                fury = 1f;

            if (fury > 0.05f && now >= _meterSteamDue)
            {
                var i = _meterNextSteam;
                _meterNextSteam = (_meterNextSteam + 1) % MeterSteam;
                _meterSteamAt[i] = now;
                _meterSteamX[i] = (i % 2 == 0 ? -1f : 1f) * (46f + 6f * (i % 3));
                _meterSteam[i].gameObject.SetActive(true);
                _meterSteamDue = now + Mathf.Lerp(0.9f, 0.14f, fury);
            }

            for (var i = 0; i < MeterSteam; i++)
            {
                var puff = _meterSteam[i];
                if (!puff.gameObject.activeSelf)
                    continue;

                var t = (now - _meterSteamAt[i]) / 1.1f;
                if (t >= 1f)
                {
                    puff.gameObject.SetActive(false);
                    continue;
                }

                puff.anchoredPosition = new Vector2(_meterSteamX[i] * (1f + 0.5f * t), 64f * t);
                var size = Mathf.Lerp(20f, 62f, t);
                puff.sizeDelta = new Vector2(size, size);
                _meterSteamImage[i].color = new Color(1f, 1f, 1f, Mathf.Round(0.75f * (1f - t) * Mathf.Clamp01(t * 6f) * 40f) / 40f);
            }
        }

        // Green, then amber, then red: the same colours the bar's sprite is painted with.
        private static Color MeterHeat(float t)
        {
            var green = new Color32(0x86, 0xC0, 0x4F, 0xFF);
            var amber = new Color32(0xF6, 0xC3, 0x43, 0xFF);
            var red = new Color32(0xE2, 0x48, 0x33, 0xFF);
            t = Mathf.Clamp01(t);
            return t < 0.5f ? Color.Lerp(green, amber, t / 0.5f) : Color.Lerp(amber, red, (t - 0.5f) / 0.5f);
        }

        #endregion

        #region Build

        private void BuildRageMeter(UiTheme theme)
        {
            BuildThermoSprites();
            BuildMeterBarSprite();

            _meterFaceSprites = new Sprite[MeterFaceResources.Length];
            for (var i = 0; i < MeterFaceResources.Length; i++)
            {
                var sprite = _rageMeterFaces != null && i < _rageMeterFaces.Length ? _rageMeterFaces[i] : null;
                _meterFaceSprites[i] = sprite != null ? sprite : Resources.Load<Sprite>(MeterFaceResources[i]);
                if (_meterFaceSprites[i] == null)
                    Debug.LogWarning("[RepairHUD] Missing camper face " + MeterFaceResources[i] + " for the anger meter.", this);
            }

            _meterRoot = new GameObject("MedidorEnojoRoot", typeof(RectTransform));
            _meterRoot.transform.SetParent(_canvasRect, false);
            Stretch((RectTransform)_meterRoot.transform);
            // A nested canvas: the bar, the head and the pop-ups move every frame, and the HUD canvas should not rebuild for them.
            _meterRoot.AddComponent<Canvas>();

            // Top right, under the disasters count. The plaque fills the box; the head pokes out of its left side.
            var box = new GameObject("MedidorEnojo", typeof(RectTransform));
            box.transform.SetParent(_meterRoot.transform, false);
            var boxRect = (RectTransform)box.transform;
            PlaceTopRight(boxRect, new Vector2(-24f, -100f), new Vector2(400f, 118f), new Vector2(1f, 1f));
            _meterPlaque = boxRect;

            // The glow behind the head, then the plaque, then the head over it.
            _meterHeat = NewImage("Calor", boxRect, UiTheme.WithAlpha(theme.ember, 0f));
            _meterHeat.sprite = _softCircle;
            _meterHeat.raycastTarget = false;
            PlaceTopLeft(_meterHeat.rectTransform, new Vector2(4f, -56f), new Vector2(260f, 260f), new Vector2(0.5f, 0.5f));

            var frame = NewImage("Marco", boxRect, Color.white);
            frame.sprite = _rageMeterFrame != null ? _rageMeterFrame : Resources.Load<Sprite>(MeterFrameResource);
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1f / 0.2f;
            Stretch(frame.rectTransform);
            if (frame.sprite == null)
            {
                frame.sprite = _capsule;
                frame.color = theme.aubergine;
                frame.pixelsPerUnitMultiplier = 0.5f;
            }

            // The level's name on a slate tag hanging from the plaque's bottom edge.
            var chip = NewImage("Nivel", boxRect, theme.aubergine);
            chip.sprite = _capsule;
            chip.type = Image.Type.Sliced;
            chip.pixelsPerUnitMultiplier = 2f;
            PlaceTopLeft(chip.rectTransform, new Vector2(214f, -116f), new Vector2(140f, 32f), new Vector2(0.5f, 0.5f));
            _meterLevel = NewText("Texto", chip.transform, theme, 22f, theme.cream);
            Stretch(_meterLevel.rectTransform);
            _meterLevel.enableAutoSizing = true;
            _meterLevel.fontSizeMin = 13f;
            _meterLevel.fontSizeMax = 22f;

            BuildMeterBar(boxRect, theme);
            BuildMeterHead(boxRect);
            // The tag goes over the head's chin and the bar's row.
            chip.transform.SetAsLastSibling();
            BuildMeterPops(theme);

            _meterRoot.SetActive(false);
        }

        private void BuildMeterBar(RectTransform box, UiTheme theme)
        {
            // Ink outline, a dark groove, the glow, the gain part, the liquid, the shine and the notches of the big pranks.
            var bar = new GameObject("Barra", typeof(RectTransform));
            bar.transform.SetParent(box, false);
            var barRect = (RectTransform)bar.transform;
            PlaceTopLeft(barRect, new Vector2(86f, -56f), new Vector2(MeterBarWidth, MeterBarHeight), new Vector2(0f, 0.5f));

            _meterBarGlow = NewImage("Brillo", barRect, UiTheme.WithAlpha(theme.hat, 0f));
            _meterBarGlow.sprite = _capsule;
            _meterBarGlow.type = Image.Type.Sliced;
            Stretch(_meterBarGlow.rectTransform);
            _meterBarGlow.rectTransform.offsetMin = new Vector2(-14f, -14f);
            _meterBarGlow.rectTransform.offsetMax = new Vector2(14f, 14f);

            var outline = NewImage("Contorno", barRect, theme.ink);
            outline.sprite = _capsule;
            outline.type = Image.Type.Sliced;
            Stretch(outline.rectTransform);
            outline.rectTransform.offsetMin = new Vector2(-5f, -5f);
            outline.rectTransform.offsetMax = new Vector2(5f, 5f);

            var groove = NewImage("Ranura", barRect, new Color32(0x2E, 0x22, 0x46, 0xFF));
            groove.sprite = _capsule;
            groove.type = Image.Type.Sliced;
            Stretch(groove.rectTransform);

            _meterGain = NewImage("Ganancia", barRect, new Color(1f, 0.96f, 0.85f, 0.9f));
            _meterGain.sprite = _meterBarSprite;
            _meterGain.type = Image.Type.Filled;
            _meterGain.fillMethod = Image.FillMethod.Horizontal;
            _meterGain.fillOrigin = (int)Image.OriginHorizontal.Left;
            Stretch(_meterGain.rectTransform);

            _meterLiquid = NewImage("Liquido", barRect, Color.white);
            _meterLiquid.sprite = _meterBarSprite;
            _meterLiquid.type = Image.Type.Filled;
            _meterLiquid.fillMethod = Image.FillMethod.Horizontal;
            _meterLiquid.fillOrigin = (int)Image.OriginHorizontal.Left;
            Stretch(_meterLiquid.rectTransform);

            // Bubbles inside the liquid, cut to the bar.
            var bubbles = new GameObject("Burbujas", typeof(RectTransform), typeof(RectMask2D));
            bubbles.transform.SetParent(barRect, false);
            var bubblesRect = (RectTransform)bubbles.transform;
            Stretch(bubblesRect);
            bubblesRect.offsetMin = new Vector2(4f, 4f);
            bubblesRect.offsetMax = new Vector2(-4f, -4f);
            for (var i = 0; i < MeterBubbles; i++)
            {
                var bubble = NewImage("Burbuja", bubblesRect, new Color(1f, 1f, 1f, 0.45f));
                bubble.sprite = _circle;
                var rect = bubble.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
                var size = 5f + 2f * (i % 3);
                rect.sizeDelta = new Vector2(size, size);
                bubble.gameObject.SetActive(false);
                _meterBubbles[i] = rect;
            }

            // The shine on the liquid's top, as long as the liquid.
            var shine = NewImage("Reflejo", barRect, new Color(1f, 1f, 1f, 0.38f));
            shine.sprite = _capsule;
            shine.type = Image.Type.Filled;
            shine.fillMethod = Image.FillMethod.Horizontal;
            shine.fillOrigin = (int)Image.OriginHorizontal.Left;
            _meterShine = shine;
            var shineRect = shine.rectTransform;
            shineRect.anchorMin = new Vector2(0f, 1f);
            shineRect.anchorMax = new Vector2(1f, 1f);
            shineRect.pivot = new Vector2(0.5f, 1f);
            shineRect.offsetMin = new Vector2(12f, -13f);
            shineRect.offsetMax = new Vector2(-10f, -4f);

            // The stretches the big pranks open (the stage edges): two small notches.
            for (var k = 1; k <= 2; k++)
            {
                var notch = NewImage("Muesca", barRect, UiTheme.WithAlpha(theme.ink, 0.7f));
                notch.sprite = WhiteSprite();
                var rect = notch.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.35f * k, 0.5f);
                rect.sizeDelta = new Vector2(3f, MeterBarHeight - 8f);
            }

            _meterTip = NewImage("Punta", barRect, UiTheme.WithAlpha(theme.ember, 0.55f));
            _meterTip.sprite = _softCircle;
            var tip = _meterTip.rectTransform;
            tip.anchorMin = tip.anchorMax = new Vector2(0f, 0.5f);
            tip.sizeDelta = new Vector2(58f, 58f);
        }

        private void BuildMeterHead(RectTransform box)
        {
            // The head pokes out of the plaque's left side, its chin on the plaque, the hat above it.
            var head = new GameObject("Cabeza", typeof(RectTransform));
            head.transform.SetParent(box, false);
            _meterHead = (RectTransform)head.transform;
            PlaceTopLeft(_meterHead, new Vector2(4f, -128f), new Vector2(128f, 222f), new Vector2(0.5f, 0.06f));

            _meterFaceBefore = NewImage("CaraAntes", _meterHead, Color.white);
            _meterFaceBefore.preserveAspect = true;
            Stretch(_meterFaceBefore.rectTransform);
            _meterFaceBefore.enabled = false;
            _meterFace = NewImage("Cara", _meterHead, Color.white);
            _meterFace.preserveAspect = true;
            Stretch(_meterFace.rectTransform);
            _meterFace.sprite = _meterFaceSprites[0];

            // Steam out of his ears, cartoon style: puffs that rise, grow and fade on both sides of the head.
            var steam = new GameObject("Vapor", typeof(RectTransform));
            steam.transform.SetParent(box, false);
            var steamRect = (RectTransform)steam.transform;
            PlaceTopLeft(steamRect, new Vector2(4f, -26f), Vector2.zero, new Vector2(0.5f, 0.5f));
            steamRect.SetSiblingIndex(_meterHead.GetSiblingIndex());
            for (var i = 0; i < MeterSteam; i++)
            {
                var puff = NewImage("Nube", steamRect, new Color(1f, 1f, 1f, 0f));
                puff.sprite = _softCircle;
                _meterSteamImage[i] = puff;
                _meterSteam[i] = puff.rectTransform;
                puff.gameObject.SetActive(false);
            }
        }

        private void BuildMeterPops(UiTheme theme)
        {
            // Over the bar, children of the bar's row so they follow the plaque's punch.
            var pops = new GameObject("Avisos", typeof(RectTransform));
            pops.transform.SetParent(_meterPlaque, false);
            var popsRect = (RectTransform)pops.transform;
            PlaceTopLeft(popsRect, new Vector2(86f, -56f), new Vector2(MeterBarWidth, MeterBarHeight), new Vector2(0f, 0.5f));
            for (var i = 0; i < MeterPops; i++)
            {
                var text = NewText("Aviso", popsRect, theme, 28f, theme.ember);
                text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                text.rectTransform.sizeDelta = new Vector2(260f, 40f);
                text.gameObject.SetActive(false);
                _meterPopText[i] = text;
            }
        }

        private static void PlaceTopLeft(RectTransform rect, Vector2 position, Vector2 size, Vector2 pivot)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        // The liquid: a rounded bar painted green to amber to red along its length, a little darker at the bottom. Made once.
        private static void BuildMeterBarSprite()
        {
            if (_meterBarSprite != null)
                return;

            const int width = 256;
            const int height = 32;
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
                    var d = RoundBox(x + 0.5f, y + 0.5f, width * 0.5f, height * 0.5f, width * 0.5f - 1f, height * 0.5f - 1f, height * 0.5f - 1f);
                    var a = Mathf.Clamp01(0.5f - d);
                    var c = MeterHeat(x / (width - 1f)) * Mathf.Lerp(0.78f, 1.05f, y / (height - 1f));
                    pixels[y * width + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), a);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _meterBarSprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        #endregion
    }
}
