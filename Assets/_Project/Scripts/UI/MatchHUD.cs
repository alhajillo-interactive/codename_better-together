using BetterTogether.Localization;
using System.Collections.Generic;
using BetterTogether.Environment;
using BetterTogether.Fireplace;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.Networking;
using BetterTogether.Player;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// Match overlay: match clock, camper objectives, announcer, waiting notice and end screen.
    /// Purely local: it polls the shared state every frame and reacts to transitions, so it works
    /// even when the match manager is missing (then only the clock and objectives show).
    /// </summary>
    public class MatchHUD : MonoBehaviour
    {
        private const int ObjectiveCount = 4;
        private const int MaxQueued = 3;
        private const float DayCycleSearchInterval = 1f;

        private struct Announcement
        {
            public string Text;
            public Color Color;
            public float Hold;
        }

        private sealed class Line
        {
            public TMP_Text Text;
            public UIPunch Punch;
            public bool Done;
            public bool Known;
            public int Key = int.MinValue;
            public float RedUntil;
            // Optional child "Stamp" of the line text (made by UiThemeApplier): ink check when done, cross when it failed.
            public Image Stamp;
            public RectTransform StampRect;
            public int StampKind; // 0 hidden, 1 check, 2 cross
            public Tween StampTween;
            // Optional child "Icon" of the line text (made by HudPlateTools): the game icon of the objective.
            public Image Icon;
            public UiIcon IconKind;
            public Color IconColor = Color.white; // ui-color-ok: white is the untinted multiplier of a sprite, not a themed colour
        }

        [Header("Clock")]
        [SerializeField] private RectTransform _clock;
        [SerializeField] private RectTransform _track;
        [SerializeField] private RectTransform _sun;
        [SerializeField] private Image _sunImage;
        [SerializeField] private TMP_Text _timeLabel;
        [SerializeField] private Color _sunColor = new(1f, 0.85f, 0.3f); // ui-color-ok: serialized default for a world/scene-space graphic (tunable in the prefab), not themed text
        [SerializeField] private Color _moonColor = new(0.7f, 0.8f, 1f); // ui-color-ok: serialized default for a world/scene-space graphic (tunable in the prefab), not themed text
        [SerializeField] private Color _urgentColor = new(1f, 0.25f, 0.2f); // ui-color-ok: serialized default for a world/scene-space graphic (tunable in the prefab), not themed text
        [SerializeField] private float _urgentSeconds = 10f;

        [Header("Objectives")]
        [SerializeField] private ObjectivePanel _objectives;
        [SerializeField] private CamperRageView _camperRage;
        [Tooltip("Container for camper-only HUD elements.")]
        [SerializeField] private Transform _camperHud;
        [Tooltip("Container for gnome-only HUD elements.")]
        [SerializeField] private Transform _gnomeHud;
        [SerializeField] private TMP_Text _objectivesTitle;
        [SerializeField] private TMP_Text[] _objectiveTexts;
        [Tooltip("Opacity of the objective icon once its line is done (or while it is a muted hint).")]
        [Range(0f, 1f)] [SerializeField] private float _doneIconAlpha = 0.5f;
        [Tooltip("Seconds a line shows the failure colour and the cross stamp after it stops being done.")]
        [SerializeField] private float _failSeconds = 0.9f;
        [Tooltip("Scale the stamp starts at when it drops onto a line (it settles at 1).")]
        [SerializeField] private float _stampDropScale = 1.4f;
        [Tooltip("Seconds the stamp takes to drop.")]
        [SerializeField] private float _stampDropSeconds = 0.18f;

        [Header("Announcer")]
        [SerializeField] private TMP_Text _announcer;
        [SerializeField] private float _holdTime = 1.1f;
        [SerializeField] private float _popDuration = 0.35f;
        [SerializeField] private float _fadeDuration = 0.3f;

        [Header("Waiting")]
        [SerializeField] private TMP_Text _waiting;

        [Header("End screen")]
        [SerializeField] private GameObject _endScreen;
        [SerializeField] private CanvasGroup _endGroup;
        [SerializeField] private TMP_Text _endTitle;
        [SerializeField] private TMP_Text _endSubtitle;
        [SerializeField] private TMP_Text _endRematch;
        [SerializeField] private float _endFadeDuration = 0.4f;
        [Tooltip("Optional text for the gnome ranking, MVP and match numbers. When empty, one is cloned from the subtitle at start.")]
        [SerializeField] private TMP_Text _endScores;
        [Tooltip("Font size of the cloned ranking text (only used when End Scores is empty).")]
        [SerializeField] private float _endScoresFontSize = 26f;
        [Tooltip("Pixels between the rematch line and the cloned ranking text below it (only used when End Scores is empty).")]
        [SerializeField] private float _endScoresGap = 12f;

        private readonly List<MatchManager.ScoreEntry> _scoreRows = new();
        private readonly System.Text.StringBuilder _scoreText = new();

        private static readonly Dictionary<string, string> StruckCache = new();

        private readonly Queue<Announcement> _queue = new();
        private Line[] _lines;
        private bool _sceneHasRepair;
        private DayNightCycle _dayCycle;
        private float _nextDaySearch;
        private UIPunch _clockPunch;
        private UIPunch _announcerPunch;
        private UIPunch _titlePunch;
        private ElasticPlate _titlePlate;

        // Toast pill (optional parent "AnnouncerPill" of the announcer text, made by UiThemeApplier).
        private Image _pill;
        private CanvasGroup _pillGroup;
        private ElasticPlate _pillPlate;

        // Parts of the match HUD hidden by the end screen (found by name, hidden with a CanvasGroup so their logic keeps running).
        private static readonly string[] HiddenOnEnd = { "Objectives", "Clock", "ControlsHint", "Prompt", "Viewfinder", "PlatesRow", "FrozenView", "Barra interaccion", "AlbumSlot", "GnomeThreat", "Teammates", "Minimap" };
        private CanvasGroup[] _endHidden;
        private float[] _endHiddenAlpha;

        private Announcement _current;
        private bool _hasCurrent;
        private float _currentElapsed;

        private MatchPhase _lastPhase = (MatchPhase)(-1);
        private int _lastCountdown = -1;
        private int _lastTickSecond = -1;
        private float _prevSecondsUntilNight = -1f;
        private float _prevRemaining = -1f;
        private bool _hasFireState;
        private bool _prevLit;
        private bool _prevComeback;
        private bool _prevDoused;
        private float _nextDouseWarning;
        private int _titleVariant = -1;
        // Last cook state seen per sausage (the level has several); a sausage seen for the first time is not announced.
        private readonly Dictionary<Sausage, Sausage.CookState> _prevCook = new();
        private bool _endShown;
        private int _endPhaseFrame = -1;
        private float _endElapsed;
        private int _lastRematch = -1;
        private int _lastWaitingKey = -1;
        private int _lastClockSecond = -1;

        private static readonly List<MatchHUD> Huds = new();

        /// <summary>The HUD this client is showing. While the players are still in the house the outside world's HUD is
        /// already loaded but hidden, so the newest enabled HUD is returned first.</summary>
        public static MatchHUD Instance
        {
            get
            {
                for (var i = Huds.Count - 1; i >= 0; i--)
                    if (Huds[i] != null && Huds[i].isActiveAndEnabled) return Huds[i];
                return Huds.Count > 0 ? Huds[Huds.Count - 1] : null;
            }
        }

        /// <summary>True while the end screen is up (other HUD parts must not show themselves then).</summary>
        public bool EndScreenShown => _endShown;

        public ObjectivePanel Objectives => _objectives != null ? _objectives : (_objectives = GetComponentInChildren<ObjectivePanel>(true));
        public CamperRageView CamperRage => _camperRage != null ? _camperRage : (_camperRage = GetComponentInChildren<CamperRageView>(true));

        /// <summary>Shows a message in the announcer of this client only. Safe to call without a HUD.</summary>
        public static void AnnounceLocal(string text, Color color)
        {
            if (Instance != null)
                Instance.Announce(text, color);
        }

        private void OnDestroy()
        {
            Huds.Remove(this);
        }

        private void Awake()
        {
            Huds.Remove(this);
            Huds.Add(this);
            if (_camperHud == null) _camperHud = transform.Find("CAMPISTA");
            if (_gnomeHud == null) _gnomeHud = transform.Find("GNOMES");
            // RepairHUD supplies this same panel in car levels, including worlds preloaded from the lobby.
            _sceneHasRepair = FindFirstObjectByType<BetterTogether.Repair.CarRepair>() != null;
            _clockPunch = UIPunch.Of(_clock);
            _titlePunch = UIPunch.Of(_endTitle);
            _titlePlate = _objectivesTitle != null ? _objectivesTitle.GetComponentInParent<ElasticPlate>(true) : null;

            _lines = new Line[ObjectiveCount];
            for (var i = 0; i < ObjectiveCount; i++)
            {
                var line = new Line { Text = _objectiveTexts[i], Punch = UIPunch.Of(_objectiveTexts[i]) };
                var icon = _objectiveTexts[i].transform.Find("Icon");
                if (icon != null && icon.TryGetComponent(out line.Icon))
                {
                    line.Icon.raycastTarget = false;
                    line.Icon.enabled = false;
                }

                var stamp = _objectiveTexts[i].transform.Find("Stamp");
                if (stamp != null && stamp.TryGetComponent(out line.Stamp))
                {
                    line.StampRect = (RectTransform)stamp;
                    line.Stamp.raycastTarget = false;
                    line.Stamp.enabled = false;
                }

                _lines[i] = line;
            }

            var pillParent = _announcer.transform.parent;
            if (pillParent != null && pillParent.name == "AnnouncerPill" && pillParent.TryGetComponent(out _pill))
            {
                _pillGroup = pillParent.GetComponent<CanvasGroup>();
                _pillPlate = pillParent.GetComponent<ElasticPlate>();
                _announcerPunch = UIPunch.Of(pillParent);
                _announcer.color = Theme.cream;
            }
            else
            {
                _announcerPunch = UIPunch.Of(_announcer);
            }

            SetAnnouncerAlpha(0f);
            if (_waiting != null) _waiting.gameObject.SetActive(false);
            _endScreen.SetActive(false);

            if (_endScores == null && _endSubtitle != null)
            {
                _endScores = Instantiate(_endSubtitle, _endSubtitle.transform.parent);
                _endScores.name = "EndScores";
                _endScores.fontSize = _endScoresFontSize;
                _endScores.enableAutoSizing = false;
                _endScores.alignment = TextAlignmentOptions.Top;
                _endScores.color = Theme.ink; // sits on the paper end card
                _endScores.richText = true;
                // Hangs from the bottom edge of the rematch line, derived from its own rect.
                var rematch = _endRematch.rectTransform;
                var rect = _endScores.rectTransform;
                rect.anchorMin = rematch.anchorMin;
                rect.anchorMax = rematch.anchorMax;
                rect.sizeDelta = rematch.sizeDelta;
                rect.pivot = new Vector2(rematch.pivot.x, 1f);
                rect.anchoredPosition = rematch.anchoredPosition
                    - new Vector2(0f, rematch.rect.height * rematch.pivot.y + _endScoresGap);
            }
        }

        private static UiTheme Theme => UiTheme.Safe;

        private void Update()
        {
            FindDayCycle();

            var match = MatchManager.Instance;
            var phase = match != null ? match.Phase : MatchPhase.Waiting;
            var playing = phase == MatchPhase.Playing;

            UpdateClock(match, phase, playing);
            UpdateObjectives(playing);
            DetectPhase(match, phase);
            DetectTutorial(match, playing);
            DetectDoorWait(match, playing);
            DetectNight(match, playing);
            DetectFire(playing);
            DetectSausage(playing);
            UpdateWaiting(match, phase);
            UpdateEndScreen(match, phase);
            UpdateAnnouncer();
        }

        private void FindDayCycle()
        {
            if (_dayCycle != null || Time.unscaledTime < _nextDaySearch)
                return;

            _dayCycle = FindAnyObjectByType<DayNightCycle>();
            _nextDaySearch = Time.unscaledTime + DayCycleSearchInterval;
        }

        #region Clock

        /// <summary>Seconds on the clock: the match timer when there is a match, otherwise the daylight left.</summary>
        private float ClockSeconds(MatchManager match, MatchPhase phase)
        {
            if (match == null)
                return _dayCycle.SecondsUntilNight;

            return phase switch
            {
                MatchPhase.Playing => match.TimeRemaining,
                MatchPhase.Ended => 0f,
                _ => match.MatchDuration,
            };
        }

        private void UpdateClock(MatchManager match, MatchPhase phase, bool playing)
        {
            // The car repair has no match timer: no clock.
            var visible = _dayCycle != null && BetterTogether.Repair.CarRepair.Current == null;
            if (_clock.gameObject.activeSelf != visible)
                _clock.gameObject.SetActive(visible);

            if (!visible)
                return;

            var progress = Mathf.Clamp01(_dayCycle.DayProgress01);
            var half = _track.rect.width * 0.5f;
            _sun.anchoredPosition = new Vector2(Mathf.Lerp(-half, half, progress), 0f);

            var night = _dayCycle.IsNight;
            _sunImage.color = night ? _moonColor : _sunColor;

            var seconds = Mathf.Max(0f, ClockSeconds(match, phase));
            var whole = Mathf.CeilToInt(seconds);
            var urgent = seconds <= _urgentSeconds && match != null && phase == MatchPhase.Playing;
            _timeLabel.color = urgent ? _urgentColor : night ? _moonColor : Theme.cream;

            if (whole != _lastClockSecond)
            {
                _lastClockSecond = whole;
                _timeLabel.text = $"{whole / 60}:{whole % 60:00}";
            }

            if (!urgent)
            {
                _lastTickSecond = -1;
                return;
            }

            if (whole != _lastTickSecond)
            {
                _lastTickSecond = whole;
                if (playing)
                    _clockPunch.Punch(1.2f, 0.25f);
            }
        }

        #endregion

        #region Objectives

        // Four lines per role and milestone (see MatchStage); the variant is part of every line's key, so a change
        // of role or milestone rebuilds all of them. Texts are literals or SetText formats: nothing allocates per frame.
        private void UpdateObjectives(bool playing)
        {
            var panel = Objectives;
            if (panel == null) return;
            var match = MatchManager.Instance;
            // Other modes own the same panel. Releasing our ownership never hides another mode's content.
            if (!playing || _sceneHasRepair || TravesuraLayout.Current != null ||
                BetterTogether.Repair.CarRepair.Current != null || (match != null && match.MissionsRunning))
            {
                panel.Hide(this);
                return;
            }

            if (panel.Show(this))
            {
                _titleVariant = -1;
                foreach (var line in _lines)
                {
                    line.Key = int.MinValue;
                    line.Known = false;
                    line.StampKind = -1;
                    line.IconKind = (UiIcon)255;
                }
            }
            panel.ClearCounter();

            var local = PlayerCharacter.Local;
            var camper = local == null || local.Role == PlayerRole.Camper;
            var defend = MatchStage.Current == MatchStage.Stage.DefendFire;
            var variant = (camper ? 0 : 2) + (defend ? 1 : 0);
            SetTitle(variant);

            var fire = FireplaceManager.Instance;
            var sausage = Sausage.Featured;
            var wood = fire != null ? fire.WoodCount : 0;
            var required = fire != null ? fire.RequiredWood : 0;
            var cook = sausage != null ? sausage.State : Sausage.CookState.Raw;
            var eaten = sausage != null && sausage.Eaten;
            var cookDone = sausage != null && (eaten || cook == Sausage.CookState.Cooked);
            var sausageIcon = SausageIcon(cook);
            var sausageText = cook switch
            {
                Sausage.CookState.Cooked => Loc.T("hud.salchicha_lista"),
                Sausage.CookState.Burnt => Loc.T("hud.salchicha_quemada"),
                _ => Loc.T("hud.salchicha_cruda"),
            };

            switch (variant)
            {
                case 0: // Camper, milestone 1: build and light the fire.
                    var carried = PlayerInteractor.Local != null ? PlayerInteractor.Local.Carried : null;
                    var hasMatches = carried != null && carried.TryGetComponent<Matches>(out _);
                    ShowCount(0, variant, fire != null && wood >= required, false, UiIcon.Log, Loc.T("hud.lenos"), wood, required, playing);
                    ShowPlain(1, variant, hasMatches, false, UiIcon.Match, Loc.T("hud.consigue_fosforos"), 0, playing);
                    ShowPlain(2, variant, false, false, UiIcon.Fire, Loc.T("hud.enciende_fogata"), 0, playing);
                    ShowPlain(3, variant, false, true, UiIcon.SausageRaw, Loc.T("hud.luego_cocina"), 0, playing);
                    break;
                case 1: // Camper, milestone 2: defend the fire while the sausage cooks.
                    ShowPlain(0, variant, false, false, UiIcon.Fire, Loc.T("hud.defiende_fogata"), 0, playing);
                    ShowPlain(1, variant, cookDone, false, sausageIcon, sausageText, (int)cook, playing);
                    ShowPlain(2, variant, eaten, false, sausageIcon, Loc.T("hud.comela"), 0, playing);
                    ShowPlain(3, variant, false, false, UiIcon.Kick, Loc.T("hud.patea_agua"), 0, playing);
                    break;
                case 2: // Gnome, milestone 1: steal and hide.
                    ShowPlain(0, variant, false, false, UiIcon.Log, Loc.T("hud.roba"), 0, playing);
                    ShowPlain(1, variant, false, false, UiIcon.Hide, Loc.T("hud.escondelos"), 0, playing);
                    ShowCount(2, variant, false, false, UiIcon.Log, Loc.T("hud.lenos_campista"), wood, required, playing);
                    var withBalloons = BalloonThrower.Local is { Active: true };
                    ShowPlain(3, variant, false, true, UiIcon.Bucket, withBalloons ? Loc.T("hud.si_enciende_bomba") : Loc.T("hud.si_enciende_cubeta"), withBalloons ? 1 : 0, playing);
                    break;
                default: // Gnome, milestone 2: bring the water.
                    var held = PlayerInteractor.Local != null ? PlayerInteractor.Local.Carried : null;
                    var bucketState = 0;
                    string bucketText;
                    if (BalloonThrower.Local is { Active: true } balloon)
                    {
                        // A level without a bucket: water balloons. The state is the progress (0 = none yet, 1 = filled, 2 = thrown at a weakened fire).
                        var weakened = fire != null && fire.IsWeakened;
                        bucketState = balloon.HasBalloon ? 1 : weakened ? 2 : 0;
                        bucketText = balloon.HasBalloon ? Loc.T("hud.lanzala") : weakened ? Loc.T("hud.otra_mas") : Loc.T("hud.llena_bomba");
                    }
                    else
                    {
                        if (held != null && held.TryGetComponent<WaterBucket>(out var bucket))
                            bucketState = bucket.IsFull ? 2 : 1;

                        bucketText = bucketState switch
                        {
                            2 => Loc.T("hud.llevala"),
                            1 => Loc.T("hud.llenala_rio"),
                            _ => Loc.T("hud.busca_cubeta"),
                        };
                    }

                    ShowPlain(0, variant, false, false, UiIcon.Fire, Loc.T("hud.apaga_fogata"), 0, playing);
                    ShowPlain(1, variant, false, false, UiIcon.Bucket, bucketText, bucketState, playing);
                    ShowPlain(2, variant, false, false, sausageIcon, sausageText, (int)cook, playing);
                    ShowPlain(3, variant, false, false, sausageIcon, Loc.T("hud.que_no_coma"), 0, playing);
                    break;
            }
            var next = 0;
            while (next < ObjectiveCount - 1 && _lines[next].Done) next++;
            panel.SetVisibleRows(1, next);
        }

        // Icon of the featured sausage for its cook state.
        private static UiIcon SausageIcon(Sausage.CookState cook) => cook switch
        {
            Sausage.CookState.Cooked => UiIcon.SausageCooked,
            Sausage.CookState.Burnt => UiIcon.SausageBurnt,
            _ => UiIcon.SausageRaw,
        };

        private void SetTitle(int variant)
        {
            if (variant == _titleVariant)
                return;

            _titleVariant = variant;

            // A new variant is a new set of lines, not a state change of the old ones: no juice, no fail flash.
            foreach (var line in _lines)
                line.Known = false;

            _objectivesTitle.SetText(variant switch
            {
                0 => Loc.T("hud.hito_arma"),
                1 => Loc.T("hud.hito_defiende"),
                2 => Loc.T("hud.hito_sabotea"),
                _ => Loc.T("hud.hito_ataca"),
            });

            // The plate grows with the title (and shrinks the font when it hits its maximum width).
            if (_titlePlate != null)
                _titlePlate.Refresh();
        }

        // A line whose text is a literal; extra tells apart the literals a line can show in one variant.
        private void ShowPlain(int index, int variant, bool done, bool muted, UiIcon icon, string text, int extra, bool playing)
        {
            if (UpdateLine(index, done, variant * 16 + extra, playing, muted, icon))
                _lines[index].Text.SetText(done ? Struck(text) : text);
        }

        // A line with two numbers, written with SetText so no string is built.
        private void ShowCount(int index, int variant, bool done, bool muted, UiIcon icon, string format, int a, int b, bool playing)
        {
            if (UpdateLine(index, done, variant * 16 + (a * 100 + b) * 64, playing, muted, icon))
                _lines[index].Text.SetText(done ? Struck(format) : format, a, b);
        }

        // Strikethrough version of a literal; built once per literal.
        private static string Struck(string text)
        {
            if (!StruckCache.TryGetValue(text, out var struck))
            {
                struck = "<s>" + text + "</s>";
                StruckCache.Add(text, struck);
            }

            return struck;
        }

        /// <summary>Plays the completion or failure juice and returns true when the line text must be rebuilt.</summary>
        private bool UpdateLine(int index, bool done, int key, bool playing, bool muted, UiIcon icon)
        {
            var line = _lines[index];
            var changed = line.Known && done != line.Done && playing && line.Text.gameObject.activeInHierarchy;

            if (changed)
            {
                if (done)
                {
                    line.Punch.Punch(1.25f, 0.25f);
                }
                else
                {
                    line.Punch.Shake(10f, 0.4f);
                    line.RedUntil = Time.unscaledTime + _failSeconds;
                }
            }

            line.Known = true;
            line.Done = done;

            // The lines sit on paper: pending in ink, finished in the soft ink (plus strikethrough and a stamp), failed in hat red.
            var failing = Time.unscaledTime < line.RedUntil;
            var theme = Theme;
            var color = failing ? theme.hatDark : muted || done ? theme.inkSoft : theme.ink;
            if (line.Text.color != color)
                line.Text.color = color;

            SetStamp(line, failing ? 2 : done && !muted ? 1 : 0, changed);
            SetLineIcon(line, icon, failing ? theme.hatDark : UiTheme.WithAlpha(Color.white, done || muted ? _doneIconAlpha : 1f)); // ui-color-ok: white is the untinted multiplier of a sprite, not a themed colour

            var fullKey = key * 2 + (done ? 1 : 0);
            if (fullKey == line.Key)
                return false;

            line.Key = fullKey;
            return true;
        }

        // Sets the game icon of a line and its tint (written only on change): half alpha when finished or a muted hint, hat red when failed.
        private void SetLineIcon(Line line, UiIcon icon, Color color)
        {
            if (line.Icon == null)
                return;

            if (icon != line.IconKind)
            {
                line.IconKind = icon;
                var sprite = Theme.Icon(icon);
                line.Icon.sprite = sprite;
                line.Icon.enabled = sprite != null;
            }

            if (color != line.IconColor)
            {
                line.IconColor = color;
                line.Icon.color = color;
            }
        }

        // Shows the check or cross stamp of a line (0 hides it). It drops in (scale 1.4 to 1) only on a live change.
        private void SetStamp(Line line, int kind, bool animate)
        {
            if (line.Stamp == null || kind == line.StampKind)
                return;

            line.StampKind = kind;
            line.StampTween.Stop();
            var theme = Theme;
            var sprite = kind == 2 ? theme.stampFail : theme.stamp;
            if (kind == 0 || sprite == null)
            {
                line.Stamp.enabled = false;
                return;
            }

            line.Stamp.sprite = sprite;
            line.Stamp.enabled = true;
            line.StampRect.localScale = Vector3.one;
            if (animate)
            {
                line.StampTween = Tween.Scale(line.StampRect, _stampDropScale, 1f, _stampDropSeconds, Ease.OutQuad,
                    useUnscaledTime: true);
            }
        }

        #endregion

        #region Announcements

        private bool _lastTutorialHeld;

        private void DetectPhase(MatchManager match, MatchPhase phase)
        {
            if (phase != _lastPhase)
            {
                if (_lastPhase == MatchPhase.Countdown && phase == MatchPhase.Playing && (match == null || !match.TutorialHeld))
                    Announce(Loc.T("hud.a_jugar"), Theme.leafDark, true);

                _lastPhase = phase;
                _lastCountdown = -1;
            }

            if (match == null || phase != MatchPhase.Countdown)
                return;

            var remaining = Mathf.CeilToInt(match.PhaseTimeRemaining);
            if (remaining == _lastCountdown || remaining <= 0)
                return;

            _lastCountdown = remaining;
            Announce(remaining.ToString(), Theme.ember, true, 0.7f);
        }

        // Tutorial of the mushroom house (MatchManager.Tutorial): the clock waits until every gnome is out. Read from the replicated
        // hold on every peer; a late joiner gets the message of the state it finds.
        private void DetectTutorial(MatchManager match, bool playing)
        {
            var held = playing && match != null && match.TutorialHeld;
            if (held == _lastTutorialHeld)
                return;

            _lastTutorialHeld = held;
            var local = PlayerCharacter.Local;
            var camper = local != null && local.Role == PlayerRole.Camper;
            if (held)
                Announce(camper ? Loc.T("hud.salen_duendes") : Loc.T("hud.salid"), Theme.roleGnome, true, 4f);
            else if (playing)
                Announce(Loc.T("hud.todos_fuera"), Theme.leafDark, true);
        }

        private bool _lastDoorWait;

        // Player camper only: he is shut out until the gnomes open the burrow's door (MatchManager.CamperWaits). Read from replicated
        // state on his own peer, so a late joiner gets the message of the state it finds. The tutorial hold has its own message.
        private void DetectDoorWait(MatchManager match, bool playing)
        {
            var local = PlayerCharacter.Local;
            var waiting = playing && match != null && !match.TutorialHeld && local != null && local.Role == PlayerRole.Camper
                          && MatchManager.CamperWaits;
            if (waiting == _lastDoorWait)
                return;

            _lastDoorWait = waiting;
            if (waiting)
                Announce(Loc.T("hud.espera_puerta"), Theme.roleGnome, true, 4f);
            else if (playing)
                Announce(Loc.T("hud.a_jugar"), Theme.leafDark, true);
        }

        private void DetectNight(MatchManager match, bool playing)
        {
            DetectNightfall(playing);
            DetectLastSeconds(match, playing);
        }

        private void DetectNightfall(bool playing)
        {
            // The car repair has no timer: the sky follows the repair, so there is no "night is coming" countdown.
            if (_dayCycle == null || _dayCycle.IsNight || BetterTogether.Repair.CarRepair.Current != null)
            {
                _prevSecondsUntilNight = -1f;
                return;
            }

            var now = _dayCycle.SecondsUntilNight;
            var previous = _prevSecondsUntilNight;
            _prevSecondsUntilNight = now;

            // previous is -1 on the first frame seen, so a late joiner never gets past warnings.
            if (!playing)
                return;

            if (previous > 30f && now <= 30f)
                Announce(Loc.T("hud.se_acerca_noche"), Theme.roleGnome);
            else if (previous > 10f && now <= 10f)
                Announce(Loc.T("hud.diez_segundos"), Theme.hatDark);
        }

        private void DetectLastSeconds(MatchManager match, bool playing)
        {
            // No match timer with the car repair: no last-seconds warning.
            if (match == null || !playing || BetterTogether.Repair.CarRepair.Current != null)
            {
                _prevRemaining = -1f;
                return;
            }

            var now = match.TimeRemaining;
            var previous = _prevRemaining;
            _prevRemaining = now;

            if (previous > _urgentSeconds && now <= _urgentSeconds)
            {
                Announce(Loc.T("hud.segundos", Mathf.CeilToInt(_urgentSeconds)), Theme.hatDark);
                Flash(new Color(0.2f, 0.3f, 0.8f, 0.15f), 0.4f); // ui-color-ok: full-screen flash, not text
            }
        }

        // The change of milestone: the fire being lit starts milestone 2, putting it out brings milestone 1 back.
        // Texts differ per role, since the roles invert.
        private void DetectFire(bool playing)
        {
            var fire = FireplaceManager.Instance;
            if (fire == null)
            {
                _hasFireState = false;
                return;
            }

            // No local player (yet) means no role: nothing is announced, and the state is still tracked.
            var hasRole = PlayerCharacter.Local != null;
            var camper = hasRole && PlayerCharacter.Local.Role == PlayerRole.Camper;
            var lit = fire.IsLit;
            if (_hasFireState && playing && hasRole && lit != _prevLit)
            {
                if (lit)
                {
                    Announce(camper ? Loc.T("hud.fuego_campista") : Loc.T("hud.fuego_duendes"),
                        Theme.ember, true, 1.6f);
                    Flash(new Color(1f, 0.6f, 0.2f, 0.2f), 0.4f); // ui-color-ok: full-screen flash, not text
                    if (CameraPunch.Instance != null)
                        CameraPunch.Instance.PunchFov(5f, 0.4f);
                    Rumble.Pulse(0.35f, 0.45f, 0.25f);
                }
                else
                {
                    Announce(camper ? Loc.T("hud.apagada_campista") : Loc.T("hud.apagada_duendes"), Theme.roleGnome, true, 1.6f);
                    Flash(new Color(0.3f, 0.5f, 1f, 0.25f), 0.4f); // ui-color-ok: full-screen flash, not text
                    Rumble.Pulse(0.2f, 0.45f, 0.2f);
                }
            }

            // Warn the camper when the water starts to pour (not again right away if a pour is interrupted and restarted).
            var doused = fire.IsBeingDoused;
            if (_hasFireState && playing && doused && !_prevDoused && hasRole && Time.unscaledTime >= _nextDouseWarning && camper)
            {
                Announce(Loc.T("hud.te_apagan"), Theme.hatDark);
                _nextDouseWarning = Time.unscaledTime + 5f;
            }

            _prevDoused = doused;
            // Derived from the replicated comeback timer, so a late joiner (first frame seen) gets no announcement.
            var comeback = fire.ComebackActive;
            if (_hasFireState && playing && hasRole && comeback && !_prevComeback)
            {
                Announce(camper ? Loc.T("hud.segundo_aire") : Loc.T("hud.campista_recupera"),
                    camper ? Theme.leafDark : Theme.hatDark);
            }

            _prevComeback = comeback;
            _prevLit = lit;
            _hasFireState = true;
        }

        private void DetectSausage(bool playing)
        {
            foreach (var sausage in Sausage.All)
            {
                var state = sausage.State;
                if (_prevCook.TryGetValue(sausage, out var previous) && playing && state != previous)
                {
                    if (state == Sausage.CookState.Cooked)
                        Announce(Loc.T("hud.salchicha_lista_aviso"), Theme.leafDark);
                    else if (state == Sausage.CookState.Burnt)
                        Announce(Loc.T("hud.salchicha_quemada_aviso"), Theme.hatDark);
                }

                _prevCook[sausage] = state;
            }
        }

        private void Announce(string text, Color color, bool interrupt = false, float hold = -1f)
        {
            var announcement = new Announcement
            {
                Text = text,
                Color = color,
                Hold = hold > 0f ? hold : _holdTime,
            };

            if (interrupt)
            {
                _queue.Clear();
                Show(announcement);
                return;
            }

            if (_queue.Count >= MaxQueued)
                _queue.Dequeue();

            _queue.Enqueue(announcement);
        }

        private void Show(Announcement announcement)
        {
            _current = announcement;
            _hasCurrent = true;
            _currentElapsed = 0f;
            _announcer.text = announcement.Text;
            if (_pill != null)
            {
                // Cream text on the dark pill; the event colour goes to the pill border.
                _pill.color = announcement.Color;
                _pillPlate.Refresh();
            }
            else
            {
                _announcer.color = announcement.Color;
            }

            _announcerPunch.Pop(0.6f, 1.15f, _popDuration);
        }

        private void SetAnnouncerAlpha(float alpha)
        {
            if (_pillGroup != null)
                _pillGroup.alpha = alpha;
            else
                _announcer.alpha = alpha;
        }

        private void UpdateAnnouncer()
        {
            if (_hasCurrent)
            {
                _currentElapsed += Time.unscaledDeltaTime;
                var fadeStart = _popDuration + _current.Hold;
                var alpha = _currentElapsed < fadeStart
                    ? Mathf.Clamp01(_currentElapsed / 0.1f)
                    : 1f - (_currentElapsed - fadeStart) / _fadeDuration;

                SetAnnouncerAlpha(Mathf.Clamp01(alpha));
                if (_currentElapsed >= fadeStart + _fadeDuration)
                {
                    _hasCurrent = false;
                    SetAnnouncerAlpha(0f);
                }
            }

            if (!_hasCurrent && _queue.Count > 0)
                Show(_queue.Dequeue());
        }

        private static void Flash(Color color, float duration)
        {
            if (ScreenFlash.Instance != null)
                ScreenFlash.Instance.Flash(color, duration);
        }

        #endregion

        #region Waiting and end screen

        private void UpdateWaiting(MatchManager match, MatchPhase phase)
        {
            if (_waiting == null) return;
            // The lobby screen already says who is missing and who starts: the HUD's own line would sit on top of the room code.
            var flow = LobbyFlow.Instance;
            // Once the door is open, whoever is still inside sees how many are out and how long until they are moved out.
            var exitLine = phase == MatchPhase.Playing && flow != null && flow.UsesDoor && flow.LocalStillInside;
            var show = exitLine || (match != null && phase == MatchPhase.Waiting && !StartMatchUI.Visible);
            if (_waiting.gameObject.activeSelf != show)
                _waiting.gameObject.SetActive(show);

            if (!show)
                return;

            if (flow != null && flow.UsesDoor)
            {
                _waiting.text = flow.StatusText;
                return;
            }

            var ready = match.PlayerCount >= match.MinPlayers;
            var key = match.PlayerCount * 1000 + match.MinPlayers * 2 + (ready ? 1 : 0);
            if (key == _lastWaitingKey)
                return;

            _lastWaitingKey = key;
            _waiting.text = ready && !match.AutoStart
                ? Loc.T("hud.pulsa_iniciar")
                : Loc.T("hud.esperando_jugadores", match.PlayerCount, match.MinPlayers);
        }

        private void UpdateEndScreen(MatchManager match, MatchPhase phase)
        {
            if (match == null || phase != MatchPhase.Ended)
            {
                _endPhaseFrame = -1;
                if (_endShown)
                    HideEndScreen();

                return;
            }

            if (!_endShown)
            {
                if (match.Result == MatchResult.None)
                    return;

                // CarRepairView receives the final burst in LateUpdate, after this HUD's Update.
                // Let it start the shot, then keep the result card out of the way until the camera returns.
                if (_endPhaseFrame < 0) _endPhaseFrame = Time.frameCount;
                var cinematic = BetterTogether.Cinematics.PrankCinematic.Current;
                if (Time.frameCount == _endPhaseFrame || cinematic != null && cinematic.IsPlaying)
                    return;

                ShowEndScreen(match.Result);
            }

            _endElapsed += Time.unscaledDeltaTime;
            _endGroup.alpha = Mathf.Clamp01(_endElapsed / _endFadeDuration);
            HideMatchHud();

            var remaining = Mathf.CeilToInt(match.PhaseTimeRemaining);
            if (remaining != _lastRematch)
            {
                _lastRematch = remaining;
                _endRematch.text = Loc.T("hud.revancha_en", remaining);
            }
        }

        private void ShowEndScreen(MatchResult result)
        {
            _endShown = true;
            _endElapsed = 0f;
            _lastRematch = -1;
            _endGroup.alpha = 0f;
            _endScreen.SetActive(true);

            if (result == MatchResult.Draw)
            {
                // Car repair by acts: one act each (ActRules). Same card for both sides, neither victory nor defeat.
                _endTitle.text = Loc.T("hud.empate");
                _endSubtitle.text = Loc.T("hud.empate_sub");
                _endSubtitle.color = Theme.inkSoft; // sits on the paper end card
                _titlePunch.Pop(0.6f, 1.1f, 0.4f);
                BuildScoreboard();
                Flash(UiTheme.WithAlpha(Theme.ember, 0.3f), 0.6f);
                return;
            }

            var camperWon = result == MatchResult.CamperWins;
            var local = PlayerCharacter.Local;
            var isCamper = local == null || local.Role == PlayerRole.Camper;
            var victory = camperWon == isCamper;

            _endTitle.text = camperWon ? Loc.T("hud.gano_campista") : Loc.T("hud.ganaron_duendes");
            _endSubtitle.text = victory ? Loc.T("hud.victoria") : Loc.T("hud.derrota");
            _endSubtitle.color = victory ? Theme.leafDark : Theme.hatDark; // sits on the paper end card
            _titlePunch.Pop(0.6f, 1.15f, 0.4f);
            BuildScoreboard();

            // A bright buzz for the win, a long low rumble for the loss.
            if (victory)
                Rumble.Pulse(0.4f, 0.9f, 0.45f);
            else
                Rumble.Pulse(0.6f, 0.15f, 0.6f);

            if (camperWon)
            {
                Flash(new Color(1f, 0.6f, 0.2f, 0.3f), 0.6f); // ui-color-ok: full-screen flash, not text
                if (CameraPunch.Instance != null)
                    CameraPunch.Instance.PunchFov(6f, 0.6f);
            }
            else
            {
                Flash(new Color(0f, 0f, 0.1f, 0.6f), 0.8f); // ui-color-ok: full-screen flash, not text
            }
        }

        // Once per end screen (also for a late joiner, who reads the replicated scores): ranking, MVP and three match numbers.
        private void BuildScoreboard()
        {
            if (_endScores == null)
                return;

            var match = MatchManager.Instance;
            if (match == null)
            {
                _endScores.text = string.Empty;
                return;
            }

            match.GetScoreRows(_scoreRows);

            // Gnomes still connected without a row (joined late, never scored) appear with 0 points.
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character == null || character.Object == null || !character.Object.IsValid || character.Role != PlayerRole.Gnome)
                    continue;

                var owner = character.Participant;
                var found = false;
                for (var j = 0; j < _scoreRows.Count && !found; j++)
                    found = _scoreRows[j].Participant == owner;

                if (!found)
                    _scoreRows.Add(new MatchManager.ScoreEntry { Participant = owner });
            }

            for (var i = 1; i < _scoreRows.Count; i++)
            {
                var row = _scoreRows[i];
                var j = i - 1;
                while (j >= 0 && _scoreRows[j].Points < row.Points)
                {
                    _scoreRows[j + 1] = _scoreRows[j];
                    j--;
                }

                _scoreRows[j + 1] = row;
            }

            var sb = _scoreText;
            sb.Clear();
            var best = _scoreRows.Count > 0 ? _scoreRows[0].Points : 0;
            for (var i = 0; i < _scoreRows.Count; i++)
                sb.Append(i + 1).Append(". ").Append(NameOf(match.Runner, _scoreRows[i].Participant)).Append(" - ").Append(_scoreRows[i].Points).Append(Loc.T("hud.pts")).Append('\n');

            if (_scoreRows.Count > 0 && best > 0)
            {
                sb.Append("<b>").Append(Loc.T("hud.mvp")).Append(": "); // bold ink on the paper end card (yellow on paper is unreadable)
                var first = true;
                for (var i = 0; i < _scoreRows.Count && _scoreRows[i].Points == best; i++)
                {
                    if (!first)
                        sb.Append(Loc.T("hud.y"));
                    sb.Append(NameOf(match.Runner, _scoreRows[i].Participant));
                    first = false;
                }

                sb.Append("</b>\n");
            }

            var fire = match.FirstFireSeconds;
            sb.Append(Loc.T("hud.fuego_tiempo"));
            if (fire < 0f)
                sb.Append(Loc.T("hud.sin_fuego"));
            else
                sb.Append(Mathf.FloorToInt(fire / 60f)).Append(':').Append(Mathf.FloorToInt(fire % 60f).ToString("00"));
            sb.Append(Loc.T("hud.resumen_apagada", match.FiresExtinguished, match.ObjectsHidden));
            _endScores.text = sb.ToString();
        }

        // The participant's name, or "Jugador N" / "Gnomo N" when it has left (its character no longer exists).
        // Bots carry a small discreet "bot" mark (end screen only; never during the match).
        private static string NameOf(Fusion.NetworkRunner runner, ParticipantId participant)
        {
            var character = PlayerCharacter.Find(runner, participant);
            var name = character != null
                ? character.DisplayName
                : participant.IsBot ? Loc.T("comun.gnomo_n", participant.BotSeat) : Loc.T("comun.jugador_n", participant.ToPlayer().PlayerId);
            return participant.IsBot ? name + " <size=70%>(bot)</size>" : name;
        }

        private void HideEndScreen()
        {
            _endShown = false;
            _endScreen.SetActive(false);
            ShowMatchHud();
        }

        // The end screen stands alone: objectives, clock, controls, prompt, energy bar and stone notice go invisible.
        // A CanvasGroup (not SetActive) hides them, since their own scripts keep running; alpha is held at 0 every frame
        // because a script may fade one of them (ControlsHint does), and restored when the end screen goes away.
        private void HideMatchHud()
        {
            if (_endHidden == null)
                CollectHiddenOnEnd();

            for (var i = 0; i < _endHidden.Length; i++)
            {
                var group = _endHidden[i];
                if (group == null || group.alpha == 0f)
                    continue;

                if (_endHiddenAlpha[i] < 0f)
                    _endHiddenAlpha[i] = group.alpha;

                group.alpha = 0f;
            }
        }

        private void ShowMatchHud()
        {
            if (_endHidden == null)
                return;

            for (var i = 0; i < _endHidden.Length; i++)
            {
                if (_endHidden[i] != null && _endHiddenAlpha[i] >= 0f)
                    _endHidden[i].alpha = _endHiddenAlpha[i];

                _endHiddenAlpha[i] = -1f;
            }
        }

        private void CollectHiddenOnEnd()
        {
            _endHidden = new CanvasGroup[HiddenOnEnd.Length];
            _endHiddenAlpha = new float[HiddenOnEnd.Length];
            for (var i = 0; i < HiddenOnEnd.Length; i++)
            {
                _endHiddenAlpha[i] = -1f;
                var part = transform.Find(HiddenOnEnd[i])
                    ?? _camperHud?.Find(HiddenOnEnd[i]) ?? _gnomeHud?.Find(HiddenOnEnd[i]);
                if (part == null && HiddenOnEnd[i] == "Prompt")
                    part = GetComponentInChildren<InteractionPrompt>(true)?.PromptTransform;
                if (part == null)
                    continue;

                _endHidden[i] = part.TryGetComponent<CanvasGroup>(out var group) ? group : part.gameObject.AddComponent<CanvasGroup>();
            }
        }

        #endregion
    }
}
