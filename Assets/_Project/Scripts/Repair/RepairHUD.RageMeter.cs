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
    ///   with its points ("+4 ¡Lata!") over the tip of the bar, punches the plaque and smoothly fills the authored slider.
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
        [Tooltip("How fast the liquid catches up with the rage (higher is faster).")]
        [SerializeField, Min(0.1f)] private float _rageMeterFollow = 4f;
        [Tooltip("Seconds before the slider starts to catch up with a new rage value.")]
        [SerializeField, Min(0f)] private float _rageMeterCatchDelay = 0.3f;
        [Tooltip("Seconds a pop-up (\"+4 ¡Lata!\") stays on screen.")]
        [SerializeField, Min(0.2f)] private float _rageMeterPopSeconds = 1.3f;

        private const int MeterPops = 4;
        private const int MeterSteam = 7;
        private const int MeterBubbles = 6;

        private GameObject _meterRoot;
        private RectTransform _meterPlaque;
        private RectTransform _meterHead;
        private Image _meterFace;
        private Image _meterFaceBefore;
        private Image _meterHeat;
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

        private CamperRageView _meterView;
        [System.NonSerialized] private bool _meterBound;
        private float MeterBarWidth => _meterView != null ? Mathf.Max(1f, _meterView.RageSlider.fillRect.rect.width) : 270f;

        #region Update

        private bool BindRageMeter()
        {
            var hud = MatchHUD.Instance;
            var view = hud != null ? hud.CamperRage : null;
            if (_meterView == view && view != null && _meterBound) return view.IsReady;
            _meterBound = false;
            if (_meterRoot != null) _meterRoot.SetActive(false);
            _meterView = view;
            _meterRoot = null;
            _meterPrimed = false;
            if (view == null || !view.Prepare()) return false;

            _meterRoot = view.gameObject;
            _meterPlaque = view.Plaque;
            _meterHead = view.Head;
            _meterFace = view.Face;
            _meterFaceBefore = view.PreviousFace;
            _meterHeat = view.Heat;
            _meterLevel = view.Level;
            _meterFaceSprites = view.Faces;
            _meterFaceShown = _meterLevelShown = -1;
            _meterFaceAt = _meterHitAt = _meterRaisedAt = -10f;
            _meterFaceBefore.enabled = false;
            for (var i = 0; i < MeterPops; i++)
            {
                _meterPopText[i] = view.PopTexts[i];
                _meterPopText[i].gameObject.SetActive(false);
            }
            for (var i = 0; i < MeterSteam; i++)
            {
                _meterSteamImage[i] = view.Steam[i];
                _meterSteam[i] = view.Steam[i].rectTransform;
                _meterSteam[i].gameObject.SetActive(false);
            }
            for (var i = 0; i < MeterBubbles; i++)
            {
                _meterBubbles[i] = view.Bubbles[i].rectTransform;
                _meterBubbles[i].gameObject.SetActive(false);
            }
            _meterBound = true;
            return true;
        }

        private void UpdateRageMeter(CarRepair repair, MatchManager match, PlayerCharacter local)
        {
            if (!BindRageMeter()) return;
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

            // The slider follows a rise after a short delay and follows a decrease immediately.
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
            var slider = _meterView.RageSlider;
            slider.SetValueWithoutNotify(Mathf.Lerp(slider.minValue, slider.maxValue, shown));
            var heat = MeterHeat(Mathf.Max(shown, target));

            // The authored bubble area sits over the slider's fill. Account for its padding and the actual filled edge.
            var fill = slider.fillRect;
            var bubbleArea = _meterView.BubbleArea;
            var bounds = bubbleArea.rect;
            var edge = bubbleArea.InverseTransformPoint(fill.TransformPoint(
                new Vector3(fill.rect.xMin + fill.rect.width * slider.normalizedValue, fill.rect.center.y, 0f))).x;
            var filledWidth = Mathf.Clamp(edge - bounds.xMin, 0f, bounds.width);
            for (var i = 0; i < MeterBubbles; i++)
            {
                var bubble = _meterBubbles[i];
                var radius = bubble.rect.width * 0.5f;
                var x = radius + Mathf.Repeat(i * 0.173f + now * (0.05f + 0.012f * i), 1f)
                    * Mathf.Max(0f, filledWidth - radius * 2f);
                var amplitude = Mathf.Min(6f, Mathf.Max(0f, (bounds.height - bubble.rect.height) * 0.5f));
                var y = Mathf.Sin(now * (2.1f + i * 0.4f) + i) * amplitude;
                bubble.anchoredPosition = new Vector2(x, y);
                var visible = shown > 0f && filledWidth >= radius * 2f && bounds.height >= bubble.rect.height;
                if (bubble.gameObject.activeSelf != visible)
                    bubble.gameObject.SetActive(visible);
            }

            // Near furious the bar and the head glow, pulsing.
            var furyGlow = Mathf.Clamp01((Mathf.Max(shown, target) - 0.55f) / 0.35f);
            var pulse = 0.75f + 0.25f * Mathf.Sin(now * (3f + 5f * furyGlow));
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

    }
}
