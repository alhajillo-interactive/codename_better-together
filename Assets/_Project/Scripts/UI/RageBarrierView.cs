using BetterTogether.Bot;
using BetterTogether.Bot.Logic;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// The barriers on the anger meter (Bryan, 2026-12-17: "que la miel sea la primera barrera y el motor la segunda"): one stone notch
    /// with a padlock across the bar for each of the bot camper's barriers (<see cref="CampistaBot.RageBarrier01"/>), the padlock
    /// tinted by the prank that opens it (amber for the honey, lilac for the engine, green for the cone). While the lowest standing
    /// barrier holds, the small annoyances stop there: its padlock rattles and its notch flashes when one is wasted against it, and it
    /// breathes as the liquid gets close. Its big prank breaks it: the padlock jumps up and falls away, the two halves of the notch fly
    /// apart, the pad rumbles, and a faint crack stays.
    /// Presentation only, on every peer, from the bot camper's replicated rage and broken barriers; a late joiner who finds one broken
    /// sees the crack with no burst. Added by <see cref="CamperRageView"/> on the meter (shown with it); built once when the bot is
    /// first seen, animated by hand, nothing allocated per frame.
    /// </summary>
    public sealed class RageBarrierView : MonoBehaviour
    {
        private const float NotchWidth = 12f;
        private const float NotchOverhang = 10f;   // How far the notch sticks out over and under the bar.
        private const float LockSize = 34f;
        private const float RattleSeconds = 0.45f;
        private const float BreakSeconds = 0.75f;
        private const float NearRange = 0.08f;     // The notch starts to breathe this close under it (0..1 of the bar).
        private const float CrackAlpha = 0.28f;

        private static readonly Color HoneyLock = new(1f, 0.8f, 0.38f, 1f);
        private static readonly Color EngineLock = new(0.82f, 0.78f, 0.9f, 1f); // Lilac stone, as the boards' frame.
        private static readonly Color ConeLock = new(0.66f, 0.82f, 0.55f, 1f);

        private sealed class Notch
        {
            public RectTransform Root;
            public RectTransform Lock;
            public Image LockImage;
            public RectTransform Upper;
            public RectTransform Lower;
            public Image UpperImage;
            public Image LowerImage;
            public Color LockColor;
            public bool Holds;
            public float RattleAt = -10f;
            public float BrokeAt = -10f;
            public float Place = -1f;
        }

        private RectTransform _area;
        private Notch[] _notches = System.Array.Empty<Notch>();
        private Color _stone;
        private Color _flash;
        private Sprite _pill;

        private bool _primed;
        private byte _hitSeq;

        /// <summary>Keeps the slider's fill area; the notches are built when the bot camper is first seen. Call once.</summary>
        public void Init(Slider slider)
        {
            if (_area != null || slider == null || slider.fillRect == null)
                return;

            _area = slider.fillRect.parent as RectTransform;
            var theme = UiTheme.Safe;
            _stone = theme.aubergine;
            _flash = theme.rose;
            _pill = theme.pill;
        }

        // Once per count of barriers (the prefab's list; in practice once per match scene).
        private void Build(CampistaBot bot)
        {
            foreach (var old in _notches)
                if (old.Root != null)
                    Destroy(old.Root.gameObject);

            var count = bot.RageBarrierCount;
            _notches = new Notch[count];
            for (var i = 0; i < count; i++)
                _notches[i] = BuildNotch(i, bot.RageBarrierBreaker(i));
            _primed = false;
        }

        private Notch BuildNotch(int index, BigPrank breaker)
        {
            var notch = new Notch();
            var rootObject = new GameObject("Barrera" + (index + 1), typeof(RectTransform));
            notch.Root = (RectTransform)rootObject.transform;
            notch.Root.SetParent(_area, false);
            notch.Root.SetAsLastSibling();
            notch.Root.anchorMin = new Vector2(0.5f, 0f);
            notch.Root.anchorMax = new Vector2(0.5f, 1f);
            notch.Root.pivot = new Vector2(0.5f, 0.5f);
            notch.Root.sizeDelta = new Vector2(NotchWidth, NotchOverhang * 2f);

            // The notch is two halves, so it can split when it breaks.
            notch.UpperImage = Piece(notch.Root, "Arriba", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f));
            notch.LowerImage = Piece(notch.Root, "Abajo", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f));
            notch.Upper = notch.UpperImage.rectTransform;
            notch.Lower = notch.LowerImage.rectTransform;

            notch.LockColor = breaker switch
            {
                BigPrank.HoneyStolen => HoneyLock,
                BigPrank.ConeInExhaust => ConeLock,
                _ => EngineLock,
            };
            notch.LockImage = new GameObject("Candado", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            notch.Lock = notch.LockImage.rectTransform;
            notch.Lock.SetParent(notch.Root, false);
            notch.Lock.anchorMin = notch.Lock.anchorMax = new Vector2(0.5f, 1f);
            notch.Lock.pivot = new Vector2(0.5f, 0.15f);
            notch.Lock.sizeDelta = new Vector2(LockSize, LockSize);
            notch.LockImage.sprite = SoftSprites.Lock;
            notch.LockImage.preserveAspect = true;
            notch.LockImage.color = notch.LockColor;
            notch.LockImage.raycastTarget = false;
            return notch;
        }

        private Image Piece(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            image.sprite = _pill;
            image.type = _pill != null && _pill.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 4f; // The pill's round ends, shrunk to a thin notch.
            image.color = _stone;
            image.raycastTarget = false;
            return image;
        }

        private void OnDisable() => _primed = false;

        private void LateUpdate()
        {
            if (_area == null)
                return;

            var bot = CampistaBot.Instance;
            var present = bot != null && bot.IsPresentable;
            if (present && bot.RageBarrierCount != _notches.Length)
                Build(bot);

            var now = Time.unscaledTime;
            var seq = present ? bot.RageHitSeq : (byte)0;
            var rage = present ? bot.Rage01 : 0f;
            // Only the lowest barrier still standing stops the annoyances: it alone rattles and breathes.
            var lowest = -1;
            for (var i = 0; i < _notches.Length; i++)
            {
                var notch = _notches[i];
                var at = present ? bot.RageBarrier01(i) : 0f;
                var visible = at > 0f && at < 1f;
                if (notch.Root.gameObject.activeSelf != visible)
                    notch.Root.gameObject.SetActive(visible);
                if (!visible)
                    continue;

                if (!Mathf.Approximately(at, notch.Place))
                {
                    notch.Place = at;
                    notch.Root.anchorMin = new Vector2(at, 0f);
                    notch.Root.anchorMax = new Vector2(at, 1f);
                }

                var holds = !bot.RageBarrierBroken(i);
                if (!_primed)
                {
                    // First look (or shown again): no burst for what already happened.
                    notch.Holds = holds;
                    notch.BrokeAt = holds ? -10f : now - BreakSeconds;
                    notch.RattleAt = -10f;
                }

                if (notch.Holds && !holds)
                {
                    notch.BrokeAt = now;
                    Rumble.Pulse(0.45f, 0.8f, 0.3f);
                }

                var isLowest = holds && lowest < 0;
                if (isLowest)
                {
                    lowest = i;
                    // An annoyance wasted against it: the rage sits on it and the hit added nothing.
                    if (_primed && seq != _hitSeq && bot.RageHitPoints == 0 && rage >= at - 0.01f)
                        notch.RattleAt = now;
                }

                notch.Holds = holds;
                if (holds)
                    PoseHolding(notch, at, isLowest ? rage : 0f, now);
                else
                    PoseBroken(notch, now);
            }

            _primed = present;
            _hitSeq = seq;
        }

        private void PoseHolding(Notch notch, float at, float rage, float now)
        {
            var rattle = Mathf.Clamp01(1f - (now - notch.RattleAt) / RattleSeconds);
            var near = rage > 0f ? Mathf.Clamp01(1f - (at - rage) / NearRange) : 0f;
            var breathe = near * (0.5f + 0.5f * Mathf.Sin(now * 6f));

            notch.Lock.anchoredPosition = new Vector2(Mathf.Sin(now * 70f) * 3f * rattle, 2f + 2f * breathe);
            notch.Lock.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 55f) * 14f * rattle);
            notch.Lock.localScale = Vector3.one * (1f + 0.08f * breathe + 0.15f * rattle);
            notch.LockImage.color = Color.Lerp(notch.LockColor, Color.white, 0.5f * rattle);

            var color = Color.Lerp(_stone, _flash, Mathf.Max(rattle, 0.35f * breathe));
            notch.UpperImage.color = notch.LowerImage.color = color;
            notch.Upper.anchoredPosition = notch.Lower.anchoredPosition = Vector2.zero;
            notch.Upper.localRotation = notch.Lower.localRotation = Quaternion.identity;
        }

        private void PoseBroken(Notch notch, float now)
        {
            var t = Mathf.Clamp01((now - notch.BrokeAt) / BreakSeconds);
            var fade = 1f - t;

            // The padlock pops up, spins and drops away.
            var jump = 60f * t - 140f * t * t;
            notch.Lock.anchoredPosition = new Vector2(26f * t, 2f + jump);
            notch.Lock.localRotation = Quaternion.Euler(0f, 0f, -220f * t);
            notch.Lock.localScale = Vector3.one * (1f + 0.4f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 2f)));
            var lockColor = notch.LockColor;
            lockColor.a = fade;
            notch.LockImage.color = lockColor;

            // The notch splits, the halves fly up and down and tip over, then only a faint crack stays.
            var spread = 30f * Mathf.Sqrt(t);
            notch.Upper.anchoredPosition = new Vector2(-6f * t, spread);
            notch.Lower.anchoredPosition = new Vector2(6f * t, -spread);
            notch.Upper.localRotation = Quaternion.Euler(0f, 0f, 35f * t);
            notch.Lower.localRotation = Quaternion.Euler(0f, 0f, -35f * t);
            var color = Color.Lerp(Color.white, _stone, Mathf.Clamp01(t * 3f));
            color.a = fade;
            if (t >= 1f)
            {
                notch.Upper.anchoredPosition = notch.Lower.anchoredPosition = Vector2.zero;
                notch.Upper.localRotation = notch.Lower.localRotation = Quaternion.identity;
                color = _stone;
                color.a = CrackAlpha;
            }

            notch.UpperImage.color = notch.LowerImage.color = color;
        }
    }
}
