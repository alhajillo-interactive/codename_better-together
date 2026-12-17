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
    /// Each player sees the current mission's checklist in MatchHUD's shared Objectives panel and a beacon pointing
    /// at that task's destination. The beacon and camper effects use a local canvas.
    /// Everything is derived from <see cref="CarRepair"/>
    /// every frame, and texts only change when the instruction does (no allocations per frame).
    /// </summary>
    public sealed partial class RepairHUD : MonoBehaviour
    {
        [Tooltip("Height of the beacon above its target (m).")]
        [SerializeField, Min(0f)] private float _beaconHeight = 1.6f;
        [Tooltip("Margin from the screen edge where an off-screen beacon is pinned (px at 1080p).")]
        [SerializeField, Min(0f)] private float _edgeMargin = 70f;
        [Tooltip("Height reserved at the top for the other HUD elements (px at 1080p).")]
        [SerializeField, Min(0f)] private float _topReserve = 190f;
        [Tooltip("Colour of the beacon (safety orange of the camper's city palette).")]
        [SerializeField] private Color _beaconColor = new Color32(0xFF, 0x7A, 0x1A, 0xFF);
        [Tooltip("Colour of the pressure warning.")]
        [SerializeField] private Color _warningColor = new Color32(0xE8, 0x3B, 0x2E, 0xFF);

        [SerializeField] private Color _slateColor = new Color32(0x29, 0x2B, 0x40, 0xFF);

        private RectTransform _canvasRect;
        private GameObject _root;
        private RectTransform _beacon;
        private Image _beaconArrow;
        private TMP_Text _beaconDistance;
        private TMP_Text _beaconLabel;
        private string _lastBeaconLabel;
        private int _lastDistance = -1;
        private TMP_Text _disasters;
        private int _lastDisasters = -1;
        private Language _lastDisastersLanguage;
        private Image _soot;
        private MissionBeacon _worldBeacon;

        private void Awake() => Build();

        private void OnDestroy()
        {
            if (_worldBeacon != null)
                Destroy(_worldBeacon.gameObject);
        }

        private void OnDisable()
        {
            if (_objectives != null) _objectives.Hide(this);
            if (_worldBeacon != null) _worldBeacon.Clear();
            if (_meterRoot != null) _meterRoot.SetActive(false);
        }

        private void LateUpdate()
        {
            var repair = CarRepair.Current;
            var match = MatchManager.Instance;
            var local = PlayerCharacter.Local;
            var show = repair != null && repair.IsReady && match != null && match.Phase == MatchPhase.Playing && local != null;
            if (_root.activeSelf != show)
                _root.SetActive(show);
            // The anger meter (or the old thermometer) has its own root: it lingers a moment after the gnomes win.
            if (_rageMeterOn)
                UpdateRageMeter(repair, match, local);
            else
                UpdateThermometer(repair, match, local);
            if (!show)
            {
                if (_objectives != null) _objectives.Hide(this);
                _checklistRow = NoRow;
                _checklistHoldUntil = 0f;
                if (_worldBeacon != null) _worldBeacon.Clear();
                return;
            }

            // The visible task and navigation target always come from the same decision.
            var camper = local.Role == PlayerRole.Camper;
            var objective = camper
                ? CamperObjective(repair, PlayerInteractor.Local, true)
                : GnomeObjective(repair, local, PlayerInteractor.Local);
            objective = ChecklistObjective(repair, camper, objective);
            UpdateObjectivePanel(repair, camper, objective);

            if (_disasters.gameObject.activeSelf != camper) _disasters.gameObject.SetActive(camper);
            if (camper) UpdateDisasters(repair.Disasters);
            var soot = camper ? Mathf.Clamp01(repair.SootRemaining / Mathf.Max(0.01f, repair.SootSeconds)) : 0f;
            if (_soot.enabled != soot > 0f)
                _soot.enabled = soot > 0f;
            if (soot > 0f)
                _soot.color = new Color(0.05f, 0.05f, 0.05f, Mathf.Lerp(0f, 0.85f, Mathf.Sqrt(soot)));

            UpdateBeacon(objective.HasTarget, objective.Target, objective.Label);
            if (_worldBeacon != null)
                _worldBeacon.Tick(objective.HasTarget, objective.Target, objective.Focus, local.transform.position, Time.deltaTime);
            UpdateCompass(repair, camper, objective, local.transform.position);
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

            // Never over the compass at the top (nor the hidden bar and warning under it), nor over the mission board in the top left corner.
            var reserve = _topReserve;

            position.y = Mathf.Min(position.y, size.y - reserve);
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

            if (!_rageMeterOn)
                BuildThermometer(theme);
            BuildCompass(theme);
            _worldBeacon = MissionBeacon.Create(_beaconColor);

            _root.SetActive(false);
        }

        private static Sprite _white;

        private static Sprite WhiteSprite()
        {
            if (_white == null)
                _white = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));
            return _white;
        }

        private static Sprite _box;

        // An empty tick box: a rounded square outline, made once.
        private static Sprite BoxSprite()
        {
            if (_box != null)
                return _box;

            const int size = 48;
            const float radius = 9f, thickness = 5f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            var half = size * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    // Distance to a rounded square (signed, negative inside), antialiased over one pixel at both edges of the outline.
                    var qx = Mathf.Abs(x + 0.5f - half) - (half - 1f - radius);
                    var qy = Mathf.Abs(y + 0.5f - half) - (half - 1f - radius);
                    var outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    var a = Mathf.Clamp01(0.5f - outside) * Mathf.Clamp01(outside + thickness + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _box = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            return _box;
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
