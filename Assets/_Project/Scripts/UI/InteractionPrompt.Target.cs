using System;
using System.Text;
using BetterTogether.Environment;
using BetterTogether.Fireplace;
using BetterTogether.Interaction;
using BetterTogether.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// Shows device-specific button artwork above the focused object, using the existing prompt's image.
    /// Keeps the screen brackets and crosshair feedback. All presentation is local to the observing player.
    /// </summary>
    public partial class InteractionPrompt
    {
        [Header("Aim hint")]
        [Tooltip("Colour of the target brackets and crosshair while the target can be used.")]
        [SerializeField] private Color _usableColor = new(0.48f, 0.94f, 1f, 1f); // ui-color-ok: serialized default for a world/scene-space graphic (tunable in the prefab), not themed text
        [Tooltip("Colour of the target brackets while the target can't be used (the prompt says why).")]
        [SerializeField] private Color _deniedColor = new(1f, 0.5f, 0.4f, 0.9f); // ui-color-ok: serialized default for a world/scene-space graphic (tunable in the prefab), not themed text
        [Tooltip("Smallest and largest bracket box (canvas units), whatever the target's size on screen.")]
        [SerializeField] private Vector2 _bracketSize = new(56f, 180f);
        [Tooltip("Button artwork selected from the current action binding and device.")]
        [SerializeField] private InputGlyphs _inputGlyphs;
        [Tooltip("World metres per UI unit for the existing interaction panel.")]
        [SerializeField, Min(0.0001f)] private float _worldPromptScale = 0.0025f;
        [Tooltip("Size of the button image above a world object, in UI units.")]
        [SerializeField, Min(1f)] private float _worldIconSize = 64f;
        [Tooltip("How far (canvas units) the brackets breathe in and out.")]
        [SerializeField] private float _bracketBreath = 5f;
        [Tooltip("Crosshair scale while something usable is in focus.")]
        [SerializeField] private float _crosshairFocusScale = 1.7f;

        private const float BarLength = 16f;
        private const float BarThickness = 3.5f;
        private const string KeyOpen = "<b><color=#7AF0FF>[";
        private const string KeyClose = "]</color></b>";

        private RectTransform _markerRoot;
        private readonly RectTransform[] _corners = new RectTransform[4];
        private readonly Image[] _bars = new Image[8];
        private RectTransform _promptRect;
        private RectTransform _space;
        private Vector3 _promptHome;
        private Component _target;
        private Renderer _targetRenderer;
        private Collider _targetCollider;
        private Vector2 _markerPos;
        private bool _markerShown;
        private Color _barColor;
        private Canvas _worldCanvas;
        private Image _buttonIcon;
        private VerticalLayoutGroup _promptLayout;
        private ContentSizeFitter _promptFitter;
        private Image _promptBackground;
        private Vector2 _hudPromptSize;
        private bool _worldPromptMode;
        private bool _hudTextEnabled, _hudBackgroundEnabled, _hudLayoutEnabled, _hudFitterEnabled;
        private int _originalPadding;

        // One local world canvas and button image; the existing panel and label are reused.
        private void BuildMarker()
        {
            _promptRect = _promptRoot.transform as RectTransform;
            _space = _promptRoot.transform.parent as RectTransform;
            if (_promptRect == null || _space == null)
                return;

            _promptHome = _promptRect.localPosition;
            var world = new GameObject("AvisoInteraccionMundo", typeof(RectTransform), typeof(Canvas));
            world.layer = gameObject.layer;
            SceneManager.MoveGameObjectToScene(world, gameObject.scene);
            _worldCanvas = world.GetComponent<Canvas>();
            _worldCanvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)world.transform).sizeDelta = new Vector2(560f, 160f);
            world.SetActive(false);

            var badge = new GameObject("BotonInteraccion", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            badge.layer = _promptRoot.layer;
            var badgeRect = (RectTransform)badge.transform;
            badgeRect.SetParent(_promptRect, false);
            badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(0f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(34f, 0f);
            badgeRect.sizeDelta = new Vector2(42f, 42f);
            badge.GetComponent<LayoutElement>().ignoreLayout = true;
            _buttonIcon = badge.GetComponent<Image>();
            _buttonIcon.raycastTarget = false;
            _buttonIcon.preserveAspect = true;
            _buttonIcon.enabled = false;
            _promptLayout = _promptRoot.GetComponent<VerticalLayoutGroup>();
            if (_promptLayout != null) _originalPadding = _promptLayout.padding.left;
            _promptFitter = _promptRoot.GetComponent<ContentSizeFitter>();
            _promptBackground = _promptRoot.GetComponent<Image>();
            _hudPromptSize = _promptRect.sizeDelta;
            _hudTextEnabled = _promptText.enabled;
            _hudBackgroundEnabled = _promptBackground != null && _promptBackground.enabled;
            _hudLayoutEnabled = _promptLayout != null && _promptLayout.enabled;
            _hudFitterEnabled = _promptFitter != null && _promptFitter.enabled;

            var go = new GameObject("MarcadorObjetivo", typeof(RectTransform));
            _markerRoot = (RectTransform)go.transform;
            _markerRoot.SetParent(_space, false);
            _markerRoot.SetAsFirstSibling();
            for (var i = 0; i < 4; i++)
            {
                var corner = new GameObject($"Esquina{i}", typeof(RectTransform));
                var rect = (RectTransform)corner.transform;
                rect.SetParent(_markerRoot, false);
                _corners[i] = rect;
                var sx = i % 2 == 0 ? -1f : 1f;
                var sy = i < 2 ? 1f : -1f;
                // Horizontal and vertical bar of an L pointing inwards.
                _bars[i * 2] = Bar(rect, new Vector2(-sx * BarLength * 0.5f, 0f), new Vector2(BarLength, BarThickness));
                _bars[i * 2 + 1] = Bar(rect, new Vector2(0f, -sy * BarLength * 0.5f), new Vector2(BarThickness, BarLength));
            }

            go.SetActive(false);
        }

        private static Image Bar(RectTransform parent, Vector2 offset, Vector2 size)
        {
            var go = new GameObject("Barra", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        /// <summary>The prompt's keys ("[E]", "[Clic]") bold and cyan. Only runs when the text changes.</summary>
        private string StyleKeys(string text)
        {
            if (text.IndexOf('[') < 0) return text;
            var primaryAction = InputSystem.actions?.FindAction("Player/Primary");
            var secondaryAction = InputSystem.actions?.FindAction(ClickIntent.SecondaryActionPath);
            var primary = _inputGlyphs != null ? _inputGlyphs.InlineAction(_promptText, primaryAction) : ControlLabels.KeyText(primaryAction);
            var secondary = _inputGlyphs != null ? _inputGlyphs.InlineAction(_promptText, secondaryAction) : ControlLabels.KeyText(secondaryAction);
            // The texts name the use key "E" ("[E]", "[Mantén E]"): on a gamepad it becomes its button.
            var useAction = InputSystem.actions?.FindAction("Player/Interact");
            var use = _inputGlyphs != null ? _inputGlyphs.InlineAction(_promptText, useAction) : null;
            if (use == null || use.IndexOf("<sprite", StringComparison.Ordinal) < 0)
                use = ControlLabels.KeyText(useAction);
            var result = new StringBuilder(text.Length + 64);
            var start = 0;
            while (start < text.Length)
            {
                var open = text.IndexOf('[', start);
                var close = open < 0 ? -1 : text.IndexOf(']', open);
                if (close < 0) { result.Append(text, start, text.Length - start); break; }
                result.Append(text, start, open - start);
                var key = text.Substring(open + 1, close - open - 1);
                var secondaryName = BetterTogether.Localization.Loc.T("tecla.clic_der");
                key = key.IndexOf(secondaryName, StringComparison.OrdinalIgnoreCase) >= 0
                    ? ReplaceButtonName(key, secondaryName, secondary)
                    : key.IndexOf(BetterTogether.Localization.Loc.T("tecla.clic"), StringComparison.OrdinalIgnoreCase) >= 0
                        ? ReplaceButtonName(key, BetterTogether.Localization.Loc.T("tecla.clic"), primary)
                        : ReplaceWord(key, "E", use);
                if (key.IndexOf("<sprite", StringComparison.Ordinal) < 0 && _inputGlyphs != null)
                    key = _inputGlyphs.InlineKey(_promptText, key) ?? key;
                // A bare button glyph goes as is; words around a glyph ("Mantén <glyph>") keep the bold cyan of the keys.
                if (key.StartsWith("<sprite", StringComparison.Ordinal) && key.IndexOf('>') == key.Length - 1) result.Append(key);
                else result.Append(KeyOpen).Append(key).Append(KeyClose);
                start = close + 1;
            }
            return result.ToString();
        }

        private static string ReplaceButtonName(string text, string oldName, string newName)
        {
            if (string.IsNullOrEmpty(oldName) || string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase)) return text;
            if (string.Equals(text, oldName, StringComparison.OrdinalIgnoreCase)) return newName;
            return text.EndsWith(" " + oldName, StringComparison.OrdinalIgnoreCase)
                ? text.Substring(0, text.Length - oldName.Length) + newName
                : text;
        }

        // Replaces "E" only as a whole word ("Segure E" keeps the e of "Segure").
        private static string ReplaceWord(string text, string word, string newWord)
        {
            if (string.IsNullOrEmpty(newWord) || string.Equals(word, newWord, StringComparison.OrdinalIgnoreCase)) return text;
            for (var at = text.IndexOf(word, StringComparison.Ordinal); at >= 0; at = text.IndexOf(word, at + 1, StringComparison.Ordinal))
            {
                var end = at + word.Length;
                if ((at == 0 || !char.IsLetter(text[at - 1])) && (end == text.Length || !char.IsLetter(text[end])))
                    return text.Substring(0, at) + newWord + text.Substring(end);
            }
            return text;
        }

        private void UpdateButtonIcon(string action)
        {
            if (_buttonIcon == null) return;
            var sprite = _inputGlyphs == null || action == null ? null : _inputGlyphs.ForAction(InputSystem.actions?.FindAction(action));
            _buttonIcon.sprite = sprite;
            _buttonIcon.enabled = _worldPromptMode && sprite != null;
            if (_promptLayout != null && !_worldPromptMode)
            {
                var padding = _originalPadding;
                if (_promptLayout.padding.left != padding)
                {
                    _promptLayout.padding.left = padding;
                    LayoutRebuilder.MarkLayoutForRebuild(_promptRect);
                }
            }
        }

        // Every frame: which thing the prompt is about, and where it is on screen.
        private void UpdateAimHint(PlayerInteractor local)
        {
            if (_markerRoot == null)
                return;

            var target = PickTarget(local, out var action);
            if (!_promptRoot.activeSelf) target = null;
            UpdateButtonIcon(target != null ? action : null);
            if (target != _target)
            {
                _target = target;
                // Once per change, never per frame.
                _targetRenderer = target != null ? target.GetComponentInChildren<Renderer>() : null;
                _targetCollider = target != null ? target.GetComponent<Collider>() : null;
                _markerShown = false;
            }

            var usable = target != null;
            SetCrosshairFocus(usable);
            if (target == null)
            {
                HideMarker();
                return;
            }

            // The button alone above the thing only when it says everything: with no glyph, or while a hold fills (its
            // progress lives in the text, e.g. freeing a caged teammate), the full text stays on the HUD.
            if (_buttonIcon != null && _buttonIcon.sprite != null && local.HoldProgress <= 0f)
                PlaceWorldPrompt(target);
            else
                LeaveWorldPrompt();

            if (!TryPlace(target, out var centre, out var size))
            {
                HudSupport.SetActive(_markerRoot.gameObject, false);
                _markerShown = false;
                return;
            }

            // Snap on a new target, then follow smoothly (no jitter from the bounds while the target moves).
            _markerPos = _markerShown ? Vector2.Lerp(_markerPos, centre, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 20f)) : centre;
            _markerShown = true;
            HudSupport.SetActive(_markerRoot.gameObject, true);
            _markerRoot.localPosition = _markerPos;

            var half = size * 0.5f + _bracketBreath * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));
            for (var i = 0; i < 4; i++)
                _corners[i].localPosition = new Vector3(i % 2 == 0 ? -half : half, i < 2 ? half : -half, 0f);

            var colour = usable ? _usableColor : _deniedColor;
            if (colour != _barColor)
            {
                _barColor = colour;
                for (var i = 0; i < _bars.Length; i++)
                    _bars[i].color = colour;
            }

        }

        private void PlaceWorldPrompt(Component target)
        {
            var camera = Camera.main;
            if (_worldCanvas == null) return;
            if (camera == null) { _worldCanvas.gameObject.SetActive(false); return; }
            SetWorldPromptMode(true);
            if (_promptRect.parent != _worldCanvas.transform)
            {
                _promptRect.SetParent(_worldCanvas.transform, false);
                _promptRect.localPosition = Vector3.zero;
            }
            var bounds = TargetBounds(target);
            var point = bounds.center;
            point.y = bounds.max.y + 0.35f;
            var visible = camera.WorldToViewportPoint(point);
            _worldCanvas.gameObject.SetActive(visible.z > camera.nearClipPlane && visible.x >= 0f && visible.x <= 1f && visible.y >= 0f && visible.y <= 1f);
            _worldCanvas.worldCamera = camera;
            _worldCanvas.transform.SetPositionAndRotation(point, camera.transform.rotation);
            _worldCanvas.transform.localScale = Vector3.one * _worldPromptScale;
        }

        // Back to the HUD text under the crosshair (same as HideMarker, but the brackets stay on the target).
        private void LeaveWorldPrompt()
        {
            SetWorldPromptMode(false);
            if (_promptRect != null && _space != null && _promptRect.parent != _space)
                _promptRect.SetParent(_space, false);
            if (_worldCanvas != null) _worldCanvas.gameObject.SetActive(false);
            if (_promptRect != null && _promptRect.localPosition != _promptHome)
                _promptRect.localPosition = _promptHome;
        }

        private void SetWorldPromptMode(bool world)
        {
            if (_worldPromptMode == world || _promptRect == null) return;
            _worldPromptMode = world;
            _promptText.enabled = !world && _hudTextEnabled;
            if (_promptBackground != null) _promptBackground.enabled = !world && _hudBackgroundEnabled;
            if (_promptLayout != null) _promptLayout.enabled = !world && _hudLayoutEnabled;
            if (_promptFitter != null) _promptFitter.enabled = !world && _hudFitterEnabled;
            _promptRect.sizeDelta = world ? Vector2.one * _worldIconSize : _hudPromptSize;
            if (_buttonIcon != null)
            {
                _buttonIcon.enabled = world && _buttonIcon.sprite != null;
                var rect = _buttonIcon.rectTransform;
                rect.anchorMin = rect.anchorMax = world ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 0.5f);
                rect.anchoredPosition = world ? Vector2.zero : new Vector2(34f, 0f);
                rect.sizeDelta = Vector2.one * (world ? _worldIconSize : 42f);
            }
            if (!world) LayoutRebuilder.MarkLayoutForRebuild(_promptRect);
        }

        private Bounds TargetBounds(Component target)
        {
            if (target is BurrowDoor door) return new Bounds(door.Centre, Vector3.one * 0.8f);
            if (_targetCollider != null && _targetCollider.enabled && !_targetCollider.isTrigger) return _targetCollider.bounds;
            return _targetRenderer != null && _targetRenderer.enabled
                ? _targetRenderer.bounds
                : new Bounds(target.transform.position + Vector3.up * 0.3f, Vector3.one * 0.5f);
        }

        // Mirrors the order ResolveText picks its branch in, for the branches that are about a thing in the world.
        private static Component PickTarget(PlayerInteractor local, out string action)
        {
            action = "Player/Interact";
            if (local.CarriedOrPredicted != null && local.Carried == null)
                return null;

            if (ClickIntent.Use == ClickAction.Interact && local.Focused is Component focused && focused != null && local.Focused.CanInteract(local))
                return focused;

            if (ClickIntent.Use == ClickAction.UseCarried && local.Carried != null)
            {
                var slot = BurrowKeySlot.Current;
                if (slot != null && local.Carried.TryGetComponent<BurrowKey>(out _) && slot.CanPlace(local)) return slot;
                var fire = FireplaceManager.Instance;
                if (fire != null && (fire.CanPlace(local) || fire.CanPour(local))) return fire;
            }

            var stack = GnomeStack.Local;
            if (ClickIntent.Use == ClickAction.Climb && stack != null && stack.CanClimbAimed)
                return stack.Aimed;

            action = ClickIntent.SecondaryActionPath;
            var assist = GnomeAssist.Local;
            if (ClickIntent.Secondary == ClickAction.Assist && assist != null)
            {
                if (assist.PullTarget != null)
                    return assist.PullTarget;
                if (assist.PullRequestTarget != null)
                    return assist.PullRequestTarget;
                if (assist.HandsOfferTarget != null)
                    return assist.HandsOfferTarget;
                return assist.BoostTarget;
            }

            if (ClickIntent.Secondary == ClickAction.ThrowRider && stack != null) return stack.Rider;
            if (ClickIntent.Secondary == ClickAction.PassCarried && stack != null && local.Carried != null)
            {
                var recipient = stack.Rider != null ? stack.Rider : stack.Mount;
                if (recipient != null && recipient.Interactor != null && local.Carried.CanHandOff(local, recipient.Interactor, out _)) return recipient;
            }
            return null;
        }

        // The target's bounds on screen: centre in the prompt's parent space and the bracket box size. False when off screen.
        private bool TryPlace(Component target, out Vector2 centre, out float size)
        {
            centre = default;
            size = 0f;
            var camera = Camera.main;
            if (camera == null)
                return false;

            var bounds = TargetBounds(target);

            var top = camera.WorldToScreenPoint(bounds.center + Vector3.up * bounds.extents.y);
            var bottom = camera.WorldToScreenPoint(bounds.center - Vector3.up * bounds.extents.y);
            var middle = camera.WorldToScreenPoint(bounds.center);
            if (middle.z <= 0f)
                return false;

            var canvas = _crosshair.canvas;
            var uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_space, middle, uiCamera, out centre))
                return false;

            var scale = canvas != null ? canvas.scaleFactor : 1f;
            var height = Mathf.Abs(top.y - bottom.y) / Mathf.Max(scale, 0.01f);
            size = Mathf.Clamp(height * 1.1f, _bracketSize.x, _bracketSize.y);
            return true;
        }

        private void SetCrosshairFocus(bool usable)
        {
            var scale = usable ? _crosshairFocusScale : 1f;
            var t = _crosshair.rectTransform;
            if (!Mathf.Approximately(t.localScale.x, scale))
                t.localScale = Vector3.one * scale;
            var colour = usable ? _usableColor : _crosshairColor;
            if (_crosshair.color != colour)
                _crosshair.color = colour;
        }

        private void HideMarker()
        {
            _markerShown = false;
            SetWorldPromptMode(false);
            if (_markerRoot != null)
                HudSupport.SetActive(_markerRoot.gameObject, false);
            if (_promptRect != null && _space != null && _promptRect.parent != _space)
                _promptRect.SetParent(_space, false);
            if (_worldCanvas != null) _worldCanvas.gameObject.SetActive(false);
            if (_promptRect != null && _promptRect.localPosition != _promptHome)
                _promptRect.localPosition = _promptHome;
        }
    }
}
