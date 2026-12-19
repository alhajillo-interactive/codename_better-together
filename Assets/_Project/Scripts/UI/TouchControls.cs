using System.Collections.Generic;
using BetterTogether.Localization;
using BetterTogether.Player;
using BetterTogether.Voice;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// Touch controls for the gnome on phones (and in the editor with GnoMore > Android > Simular controles táctiles). Built in code at start
    /// and kept across scenes, so no scene or prefab changes. The stick and buttons are the Input System's OnScreenStick / OnScreenButton:
    /// they drive one on-screen gamepad, so every existing gamepad binding (jump = A, use = X, throw = RB, run = L3, wheel = LT + right
    /// stick, mic = d-pad down, pause = Start) works unchanged. The right half of the screen turns the camera (<see cref="TouchLookArea"/>).
    /// The gameplay part hides while a menu frees input; pause and mic stay while a player exists.
    /// Purely local presentation and input: late joiners, master changes and players leaving do not affect it.
    /// </summary>
    public sealed class TouchControls : MonoBehaviour
    {
        /// <summary>EditorPrefs key of the editor's "simulate touch controls" toggle.</summary>
        public const string SimulatePrefsKey = "gm_touch_sim";

        [Header("Canvas")]
        [Tooltip("Reference resolution of the layout (landscape); the canvas scales with the screen height.")]
        [SerializeField] private Vector2 _referenceResolution = new(1920f, 1080f);
        [Tooltip("Sorting order of the touch canvas: above the HUD, so the buttons take their touches.")]
        [SerializeField] private int _sortingOrder = 30;
        [Tooltip("Opacity of the buttons' backgrounds.")]
        [SerializeField, Range(0f, 1f)] private float _opacity = 0.45f;

        [Header("Move stick (from the bottom-left corner of the safe area)")]
        [Tooltip("Centre of the move stick.")]
        [SerializeField] private Vector2 _stickCentre = new(290f, 270f);
        [Tooltip("Diameter of the area that catches the thumb.")]
        [SerializeField, Min(10f)] private float _stickArea = 340f;
        [Tooltip("Diameter of the visible knob.")]
        [SerializeField, Min(10f)] private float _stickKnob = 140f;
        [Tooltip("Distance the knob travels for a full tilt.")]
        [SerializeField, Min(10f)] private float _stickRange = 110f;

        [Header("Buttons (centres from the bottom-right corner; pause and mic from the top-left one)")]
        [SerializeField] private Vector2 _jumpCentre = new(-210f, 210f);
        [SerializeField, Min(10f)] private float _jumpSize = 200f;
        [SerializeField] private Vector2 _useCentre = new(-450f, 150f);
        [SerializeField] private Vector2 _throwCentre = new(-200f, 450f);
        [SerializeField] private Vector2 _runCentre = new(-430f, 380f);
        [SerializeField] private Vector2 _wheelCentre = new(-680f, 150f);
        [Tooltip("Diameter of use, throw, run and wheel.")]
        [SerializeField, Min(10f)] private float _buttonSize = 150f;
        [Tooltip("Distance the wheel button is dragged to pick an option at full tilt.")]
        [SerializeField, Min(10f)] private float _wheelRange = 90f;
        [SerializeField] private Vector2 _pauseCentre = new(90f, -80f);
        [SerializeField] private Vector2 _micCentre = new(230f, -80f);
        [Tooltip("Diameter of pause and mic.")]
        [SerializeField, Min(10f)] private float _smallSize = 120f;

        private readonly List<GameObject> _gameplay = new();
        private readonly List<GameObject> _always = new();
        private readonly List<(TMP_Text label, string key)> _labels = new();
        private RectTransform _safeArea;
        private TMP_Text _micLabel;
        private Sprite _disc;
        private Rect _appliedSafeArea;
        private bool _gameplayShown = true;
        private bool _alwaysShown = true;
        private int _micState = -1;
        private Language _language;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var on = Application.isMobilePlatform;
#if UNITY_EDITOR
            on |= UnityEditor.EditorPrefs.GetBool(SimulatePrefsKey, false);
#endif
            FirstPersonCamera.TouchMode = on;
            if (!on)
                return;

            var host = new GameObject(nameof(TouchControls));
            DontDestroyOnLoad(host);
            host.SetActive(false); // the on-screen controls need their control path before their first OnEnable
            host.AddComponent<TouchControls>().Build();
            host.SetActive(true);
        }

        private void Build()
        {
            var theme = UiTheme.Safe;
            _disc = MakeDisc(128);

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = _sortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = _referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();

            _safeArea = NewRect("SafeArea", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            ApplySafeArea();

            // The look area goes first, so every button drawn after it takes its own touches.
            var look = NewRect("Look", _safeArea, new Vector2(0.5f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
            var lookImage = look.gameObject.AddComponent<Image>();
            lookImage.color = new Color(1f, 1f, 1f, 0f);
            look.gameObject.AddComponent<TouchLookArea>();
            _gameplay.Add(look.gameObject);

            var paper = theme.paper;
            var ink = theme.ink;

            // Move stick: a large transparent catch area that moves with the thumb, a ring that stays and a knob inside the catch area.
            var ring = NewRect("StickRing", _safeArea, Vector2.zero, Vector2.zero, _stickCentre, Vector2.one * (_stickRange * 2f + _stickKnob));
            AddDisc(ring.gameObject, paper, _opacity * 0.5f, false);
            _gameplay.Add(ring.gameObject);
            var stick = NewRect("Stick", _safeArea, Vector2.zero, Vector2.zero, _stickCentre, Vector2.one * _stickArea);
            var catchArea = stick.gameObject.AddComponent<Image>();
            catchArea.color = new Color(1f, 1f, 1f, 0f);
            var knob = NewRect("Knob", stick, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, Vector2.one * _stickKnob);
            AddDisc(knob.gameObject, paper, _opacity + 0.2f, false);
            var moveStick = stick.gameObject.AddComponent<OnScreenStick>();
            moveStick.behaviour = OnScreenStick.Behaviour.RelativePositionWithStaticOrigin;
            moveStick.movementRange = _stickRange;
            moveStick.controlPath = "<Gamepad>/leftStick";
            _gameplay.Add(stick.gameObject);

            var bottomRight = new Vector2(1f, 0f);
            _gameplay.Add(Button("Jump", bottomRight, _jumpCentre, _jumpSize, "<Gamepad>/buttonSouth", "tactil.saltar", paper, ink).gameObject);
            _gameplay.Add(Button("Use", bottomRight, _useCentre, _buttonSize, "<Gamepad>/buttonWest", "tactil.usar", paper, ink).gameObject);
            _gameplay.Add(Button("Throw", bottomRight, _throwCentre, _buttonSize, "<Gamepad>/rightShoulder", "tactil.lanzar", paper, ink).gameObject);
            _gameplay.Add(Button("Run", bottomRight, _runCentre, _buttonSize, "<Gamepad>/leftStickPress", "tactil.correr", paper, ink).gameObject);

            // Wheel: holding it presses LT (opens the wheel), dragging it is the right stick (picks the option), letting go picks.
            var wheel = Button("Wheel", bottomRight, _wheelCentre, _buttonSize, "<Gamepad>/leftTrigger", "tactil.rueda", paper, ink);
            var wheelStick = wheel.gameObject.AddComponent<OnScreenStick>();
            wheelStick.behaviour = OnScreenStick.Behaviour.RelativePositionWithStaticOrigin;
            wheelStick.movementRange = _wheelRange;
            wheelStick.controlPath = "<Gamepad>/rightStick";
            _gameplay.Add(wheel.gameObject);

            var topLeft = new Vector2(0f, 1f);
            _always.Add(Button("Pause", topLeft, _pauseCentre, _smallSize, "<Gamepad>/start", "tactil.pausa", paper, ink).gameObject);
            var mic = Button("Mic", topLeft, _micCentre, _smallSize, "<Gamepad>/dpad/down", "tactil.mic_on", paper, ink);
            _micLabel = mic.GetComponentInChildren<TMP_Text>();
            _always.Add(mic.gameObject);

            _language = Loc.Current;
        }

        private void LateUpdate()
        {
            if (Screen.safeArea != _appliedSafeArea)
                ApplySafeArea();

            var camera = FirstPersonCamera.Instance;
            var inGame = camera != null && camera.HasTarget;
            var gameplay = inGame && FirstPersonCamera.InputCaptured && !FirstPersonCamera.IsTyping && FirstPersonCamera.CinematicHolds <= 0;
            if (gameplay != _gameplayShown)
                SetShown(_gameplay, _gameplayShown = gameplay);
            if (inGame != _alwaysShown)
                SetShown(_always, _alwaysShown = inGame);

            if (Loc.Current != _language)
            {
                _language = Loc.Current;
                for (var i = 0; i < _labels.Count; i++)
                    _labels[i].label.text = Loc.T(_labels[i].key);
                _micState = -1;
            }

            var micOn = PlayerVoice.Local != null && PlayerVoice.Local.IsMicOn ? 1 : 0;
            if (inGame && micOn != _micState && _micLabel != null)
            {
                _micState = micOn;
                _micLabel.text = Loc.T(micOn == 1 ? "tactil.mic_on" : "tactil.mic_off");
            }
        }

        private static void SetShown(List<GameObject> objects, bool shown)
        {
            // Disabling an on-screen control releases it, so a held button or a tilted stick never stays pressed behind a menu.
            for (var i = 0; i < objects.Count; i++)
                objects[i].SetActive(shown);
        }

        private void ApplySafeArea()
        {
            _appliedSafeArea = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0)
                return;

            _safeArea.anchorMin = new Vector2(_appliedSafeArea.xMin / Screen.width, _appliedSafeArea.yMin / Screen.height);
            _safeArea.anchorMax = new Vector2(_appliedSafeArea.xMax / Screen.width, _appliedSafeArea.yMax / Screen.height);
        }

        private RectTransform Button(string name, Vector2 anchor, Vector2 centre, float size, string controlPath, string labelKey, Color paper, Color ink)
        {
            var rect = NewRect(name, _safeArea, anchor, anchor, centre, Vector2.one * size);
            AddDisc(rect.gameObject, paper, _opacity, true);
            var button = rect.gameObject.AddComponent<OnScreenButton>();
            button.controlPath = controlPath;

            var labelRect = NewRect("Label", rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var label = labelRect.gameObject.AddComponent<TextMeshProUGUI>();
            var font = UiTheme.Safe.bodyFont;
            if (font != null)
                label.font = font;
            label.text = Loc.T(labelKey);
            label.color = ink;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14f;
            label.fontSizeMax = size * 0.22f;
            label.raycastTarget = false;
            label.margin = Vector4.one * size * 0.12f;
            _labels.Add((label, labelKey));
            return rect;
        }

        private void AddDisc(GameObject target, Color colour, float alpha, bool raycast)
        {
            var image = target.AddComponent<Image>();
            image.sprite = _disc;
            colour.a = alpha;
            image.color = colour;
            image.raycastTarget = raycast;
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        // A soft-edged white disc, made once: the controls need no texture asset.
        private static Sprite MakeDisc(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "TouchDisc", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            var radius = size * 0.5f;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radius, radius));
                var alpha = Mathf.Clamp01(radius - distance);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
