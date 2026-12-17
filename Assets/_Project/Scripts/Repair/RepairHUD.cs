using BetterTogether.Interaction;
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
    /// The repair on screen. Each player sees their own objective: a short instruction at the top (what to do now), the objective list
    /// top left (the side's goal, its lines with the current one marked; gnomes also read what the camper is doing) and one arrow with
    /// the distance and the name of the place (<see cref="RepairHUD"/>'s Objectives part decides all three from the same answer). It
    /// never says whether a trap is planted. Top right, the camper's anger thermometer (its Thermometer part) shows the rage and
    /// the trap of each act. Built in code on its own overlay canvas; everything is derived from <see cref="CarRepair"/>
    /// every frame, and texts only change when the instruction does (no allocations per frame).
    /// </summary>
    public sealed partial class RepairHUD : MonoBehaviour
    {
        [Tooltip("Height of the beacon above its target (m).")]
        [SerializeField, Min(0f)] private float _beaconHeight = 1.6f;
        [Tooltip("Margin from the screen edge where an off-screen beacon is pinned (px at 1080p).")]
        [SerializeField, Min(0f)] private float _edgeMargin = 70f;
        [Tooltip("Height kept free at the top of the screen for the instruction and the warning (px at 1080p).")]
        [SerializeField, Min(0f)] private float _topReserve = 190f;
        [Tooltip("Colour of the beacon (safety orange of the camper's city palette).")]
        [SerializeField] private Color _beaconColor = new Color32(0xFF, 0x7A, 0x1A, 0xFF);
        [Tooltip("Colour of the pressure warning.")]
        [SerializeField] private Color _warningColor = new Color32(0xE8, 0x3B, 0x2E, 0xFF);

        private RectTransform _canvasRect;
        private GameObject _root;
        private TMP_Text _instruction;
        private Image _barBack;
        private Image _barFill;
        private TMP_Text _warning;
        private RectTransform _beacon;
        private Image _beaconArrow;
        private TMP_Text _beaconDistance;
        private TMP_Text _beaconLabel;
        private string _lastBeaconLabel;
        private string _lastInstruction;
        private TMP_Text _warningSeconds;
        private string _lastWarning;
        private int _lastWarningSecond = -1;
        private int _lastDistance = -1;
        private TMP_Text _disasters;
        private int _lastDisasters = -1;
        private Language _lastDisastersLanguage;
        private Image _soot;

        private void Awake() => Build();

        private void LateUpdate()
        {
            var repair = CarRepair.Current;
            var match = MatchManager.Instance;
            var local = PlayerCharacter.Local;
            var show = repair != null && repair.IsReady && match != null && match.Phase == MatchPhase.Playing && local != null;
            if (_root.activeSelf != show)
                _root.SetActive(show);
            // The anger thermometer has its own root: it lingers a moment after the gnomes win, to show the cap flying off.
            UpdateThermometer(repair, match, local);
            if (!show)
            {
                _listKey = -1;
                return;
            }

            // One objective for the local player (text, list row, arrow), from replicated state only: the top pill says what to do
            // now, the list on the left shows the whole goal with the current line marked, and the arrow points where to go.
            var camper = local.Role == PlayerRole.Camper;
            var objective = camper
                ? CamperObjective(repair, PlayerInteractor.Local, true)
                : GnomeObjective(repair, local, PlayerInteractor.Local);
            SetInstruction(objective.Text);
            UpdateObjectiveList(repair, camper, objective);

            UpdateDisasters(repair.Disasters);
            var soot = camper ? Mathf.Clamp01(repair.SootRemaining / Mathf.Max(0.01f, repair.SootSeconds)) : 0f;
            if (_soot.enabled != soot > 0f)
                _soot.enabled = soot > 0f;
            if (soot > 0f)
                _soot.color = new Color(0.05f, 0.05f, 0.05f, Mathf.Lerp(0f, 0.85f, Mathf.Sqrt(soot)));

            if (_barBack.gameObject.activeSelf)
                _barBack.gameObject.SetActive(false);

            UpdateWarning(null, 0f);
            UpdateBeacon(objective.HasTarget, objective.Target, objective.Label);
        }

        // What the camper should do now, and where. Tyres are a parallel task: they are suggested during the waits and before starting.
        private PlayerInteractor _camperInteractor;

        // The camper's interactor, cached (no lookup per frame unless the camper changed).
        private PlayerInteractor CamperInteractor()
        {
            if (_camperInteractor != null && _camperInteractor.Role == PlayerRole.Camper)
                return _camperInteractor;

            _camperInteractor = null;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].Role == PlayerRole.Camper && all[i].TryGetComponent(out PlayerInteractor interactor))
                {
                    _camperInteractor = interactor;
                    break;
                }
            }

            return _camperInteractor;
        }

        private void UpdateDisasters(int count)
        {
            if (count == _lastDisasters && Loc.Current == _lastDisastersLanguage)
                return;
            _lastDisasters = count;
            _lastDisastersLanguage = Loc.Current;
            // Plain digits: the HUD font has no dot glyphs (a fallback glyph would dirty the TMP fallback atlas).
            var needed = MatchManager.Instance != null ? MatchManager.Instance.DisastersToWin : 2;
            _disasters.SetText(Loc.T("objetivo.desastres"), Mathf.Clamp(count, 0, needed), needed);
        }

        // The top pill: what the local player does now. The string is only set when the instruction (or the language) changes.
        private void SetInstruction(string text)
        {
            if (ReferenceEquals(text, _lastInstruction))
                return;
            _lastInstruction = text;
            _instruction.SetText(text ?? string.Empty);
        }

        private void UpdateWarning(string label, float left)
        {
            var on = label != null;
            if (_warning.gameObject.activeSelf != on)
                _warning.gameObject.SetActive(on);
            if (!on)
                return;

            if (!ReferenceEquals(label, _lastWarning))
            {
                _lastWarning = label;
                _warning.SetText(label);
            }

            var second = Mathf.CeilToInt(left);
            if (second == _lastWarningSecond)
                return;
            _lastWarningSecond = second;
            _warningSeconds.SetText("{0} s", second);
        }

        private void UpdateBeacon(bool on, Vector3 target, string label)
        {
            var camera = Camera.main;
            on &= camera != null;
            if (_beacon.gameObject.activeSelf != on)
                _beacon.gameObject.SetActive(on);
            if (!on)
                return;

            var world = target + Vector3.up * _beaconHeight;
            var screen = camera.WorldToScreenPoint(world);
            var behind = screen.z < 0f;
            if (behind)
                screen = -screen;

            var scale = _canvasRect.rect.width / Mathf.Max(1f, Screen.width);
            var position = new Vector2(screen.x, screen.y) * scale;
            var size = _canvasRect.rect.size;
            var margin = _edgeMargin;
            var offScreen = behind || position.x < margin || position.x > size.x - margin || position.y < margin || position.y > size.y - margin;
            if (offScreen)
            {
                // Pin it to the edge, pointing towards the target.
                var centre = size * 0.5f;
                var direction = position - centre;
                if (behind)
                    direction = -direction;
                if (direction.sqrMagnitude < 0.01f)
                    direction = Vector2.down;
                var half = centre - Vector2.one * margin;
                var k = Mathf.Min(Mathf.Abs(half.x / Mathf.Max(0.001f, Mathf.Abs(direction.x))), Mathf.Abs(half.y / Mathf.Max(0.001f, Mathf.Abs(direction.y))));
                position = centre + direction * k;
                _beaconArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90f);
            }
            else
                _beaconArrow.rectTransform.localRotation = Quaternion.identity;

            // Never over the instruction, bar and warning at the top.
            position.y = Mathf.Min(position.y, size.y - _topReserve);
            _beacon.anchoredPosition = position;

            var local = PlayerCharacter.Local;
            var distance = local != null ? Mathf.RoundToInt(Vector3.Distance(local.transform.position, target)) : 0;
            if (distance != _lastDistance)
            {
                _lastDistance = distance;
                _beaconDistance.SetText("{0} m", distance);
            }

            if (!ReferenceEquals(label, _lastBeaconLabel))
            {
                _lastBeaconLabel = label;
                _beaconLabel.SetText(label ?? string.Empty);
            }
        }

        #region Build

        private void Build()
        {
            var theme = UiTheme.Safe;

            var canvasGo = new GameObject("RepairHUDCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            _canvasRect = (RectTransform)canvasGo.transform;

            _root = new GameObject("Root", typeof(RectTransform));
            _root.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)_root.transform);

            // Instruction pill, top centre.
            var pill = NewImage("Pill", _root.transform, theme.ink);
            var pillRect = pill.rectTransform;
            pillRect.anchorMin = pillRect.anchorMax = new Vector2(0.5f, 1f);
            pillRect.pivot = new Vector2(0.5f, 1f);
            pillRect.anchoredPosition = new Vector2(0f, -24f);
            pillRect.sizeDelta = new Vector2(760f, 64f);
            pill.color = UiTheme.WithAlpha(theme.ink, 0.82f);
            _instruction = NewText("Instruction", pill.transform, theme, 34f, theme.cream);
            Stretch(_instruction.rectTransform);
            _instruction.margin = new Vector4(16f, 0f, 16f, 0f);
            // Long instructions (the gnomes' tower ones) shrink to fit instead of spilling out of the pill.
            _instruction.enableAutoSizing = true;
            _instruction.fontSizeMin = 22f;
            _instruction.fontSizeMax = 34f;

            // Soot on the camper's face after the cone's backfire: a dark veil that fades.
            _soot = NewImage("Hollin", _root.transform, Color.clear);
            Stretch(_soot.rectTransform);
            _soot.transform.SetAsFirstSibling();
            _soot.enabled = false;

            // Disasters, top right: the gnomes win when they reach the match manager's count.
            _disasters = NewText("Disasters", _root.transform, theme, 32f, _warningColor);
            var disastersRect = _disasters.rectTransform;
            disastersRect.anchorMin = disastersRect.anchorMax = new Vector2(1f, 1f);
            disastersRect.pivot = new Vector2(1f, 1f);
            disastersRect.anchoredPosition = new Vector2(-30f, -30f);
            disastersRect.sizeDelta = new Vector2(360f, 48f);

            // Wait bar under the pill.
            _barBack = NewImage("WaitBar", _root.transform, UiTheme.WithAlpha(theme.ink, 0.7f));
            var barRect = _barBack.rectTransform;
            barRect.anchorMin = barRect.anchorMax = new Vector2(0.5f, 1f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.anchoredPosition = new Vector2(0f, -96f);
            barRect.sizeDelta = new Vector2(420f, 14f);
            _barFill = NewImage("Fill", _barBack.transform, _beaconColor);
            Stretch(_barFill.rectTransform);
            _barFill.type = Image.Type.Filled;
            _barFill.fillMethod = Image.FillMethod.Horizontal;
            _barFill.sprite = WhiteSprite();

            // Pressure warning.
            _warning = NewText("Warning", _root.transform, theme, 30f, _warningColor);
            var warningRect = _warning.rectTransform;
            warningRect.anchorMin = warningRect.anchorMax = new Vector2(0.5f, 1f);
            warningRect.pivot = new Vector2(0.5f, 1f);
            warningRect.anchoredPosition = new Vector2(0f, -120f);
            warningRect.sizeDelta = new Vector2(900f, 44f);
            _warningSeconds = NewText("Seconds", _warning.transform, theme, 30f, _warningColor);
            _warningSeconds.rectTransform.anchoredPosition = new Vector2(0f, -40f);
            _warningSeconds.rectTransform.sizeDelta = new Vector2(200f, 40f);

            // Beacon: a big arrow and the distance.
            var beaconGo = new GameObject("Beacon", typeof(RectTransform));
            beaconGo.transform.SetParent(_root.transform, false);
            _beacon = (RectTransform)beaconGo.transform;
            _beacon.anchorMin = _beacon.anchorMax = Vector2.zero;
            _beacon.sizeDelta = new Vector2(80f, 110f);
            // A drawn triangle (the game fonts have no arrow glyph, and a fallback glyph would dirty the TMP fallback atlas).
            _beaconArrow = NewImage("Arrow", beaconGo.transform, _beaconColor);
            _beaconArrow.sprite = TriangleSprite();
            _beaconArrow.rectTransform.sizeDelta = new Vector2(46f, 40f);
            _beaconArrow.rectTransform.anchoredPosition = new Vector2(0f, 12f);
            _beaconDistance = NewText("Distance", beaconGo.transform, theme, 24f, theme.cream);
            _beaconDistance.rectTransform.sizeDelta = new Vector2(120f, 30f);
            _beaconDistance.rectTransform.anchoredPosition = new Vector2(0f, -34f);
            // What the arrow points at, in one or two words, under the distance.
            _beaconLabel = NewText("Label", beaconGo.transform, theme, 24f, _beaconColor);
            _beaconLabel.rectTransform.sizeDelta = new Vector2(260f, 30f);
            _beaconLabel.rectTransform.anchoredPosition = new Vector2(0f, -64f);

            BuildObjectiveList(theme);
            BuildThermometer(theme);

            _root.SetActive(false);
        }

        private static Sprite _white;

        private static Sprite WhiteSprite()
        {
            if (_white == null)
                _white = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));
            return _white;
        }

        private static Sprite _triangle;

        // A downward-pointing triangle, made once.
        private static Sprite TriangleSprite()
        {
            if (_triangle != null)
                return _triangle;

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                // Row y (0 = bottom): the tip is at the bottom, the base at the top.
                var half = (y + 0.5f) * 0.5f;
                for (var x = 0; x < size; x++)
                {
                    var inside = Mathf.Abs(x + 0.5f - size * 0.5f) <= half;
                    pixels[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _triangle = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            return _triangle;
        }

        private static Image NewImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text NewText(string name, Transform parent, UiTheme theme, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            if (theme.bodyFont != null)
                text.font = theme.bodyFont;
            if (theme.bodyOutline != null)
                text.fontSharedMaterial = theme.bodyOutline;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        #endregion
    }
}
