using BetterTogether.Interaction;
using BetterTogether.Player;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// Aim hints (Bryan 2026-12-02: "hay que mejorar los hints cuando apunto"; third person is the default). In third person the
    /// thing in focus is often not under the crosshair (soft targeting, the camera metres behind), so the hint goes to the thing:
    /// four corner brackets frame the target on screen and breathe, cyan when it can be used and coral when it can't; the prompt
    /// pill sits right under them; the crosshair grows and turns cyan while something usable is in focus; the keys in the prompt
    /// are drawn bold and cyan. Local presentation only: it reads what PlayerInteractor, GnomeStack and GnomeAssist already decided.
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
        [Tooltip("Gap (canvas units) between the bracket box and the prompt under it.")]
        [SerializeField] private float _promptGap = 18f;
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
        private Vector2 _markerPos;
        private bool _markerShown;
        private bool _shownDenied;
        private Color _barColor;

        // Called once from Awake: four corners of two bars each, under the prompt's parent so both share one space.
        private void BuildMarker()
        {
            _promptRect = _promptRoot.transform as RectTransform;
            _space = _promptRoot.transform.parent as RectTransform;
            if (_promptRect == null || _space == null)
                return;

            _promptHome = _promptRect.localPosition;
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
        private static string StyleKeys(string text) => text.IndexOf('[') < 0 ? text : text.Replace("[", KeyOpen).Replace("]", KeyClose);

        // Every frame: which thing the prompt is about, and where it is on screen.
        private void UpdateAimHint(PlayerInteractor local)
        {
            if (_markerRoot == null)
                return;

            var target = _promptRoot.activeSelf ? PickTarget(local) : null;
            if (target != _target)
            {
                _target = target;
                // Once per change, never per frame.
                _targetRenderer = target != null ? target.GetComponentInChildren<Renderer>() : null;
                _markerShown = false;
            }

            var usable = target != null && !_shownDenied;
            SetCrosshairFocus(usable);
            if (target == null || !TryPlace(target, out var centre, out var size))
            {
                HideMarker();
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

            // The prompt under the brackets, kept on screen.
            var area = _space.rect;
            var pill = _promptRect.rect;
            var at = new Vector2(_markerPos.x, _markerPos.y - size * 0.5f - _promptGap - pill.height * 0.5f);
            at.x = Mathf.Clamp(at.x, area.xMin + pill.width * 0.5f, area.xMax - pill.width * 0.5f);
            at.y = Mathf.Clamp(at.y, area.yMin + pill.height * 0.5f, area.yMax - pill.height * 0.5f);
            _promptRect.localPosition = at;
        }

        // Mirrors the order ResolveText picks its branch in, for the branches that are about a thing in the world.
        private static Component PickTarget(PlayerInteractor local)
        {
            if (local.CarriedOrPredicted != null)
                return null;
            if (local.Focused is Component focused && focused != null)
                return focused;
            var assist = GnomeAssist.Local;
            if (assist != null)
            {
                if (assist.PullTarget != null)
                    return assist.PullTarget;
                if (assist.PullRequestTarget != null)
                    return assist.PullRequestTarget;
                if (assist.HandsOfferTarget != null)
                    return assist.HandsOfferTarget;
            }

            var stack = GnomeStack.Local;
            return stack != null && stack.Aimed != null ? stack.Aimed : null;
        }

        // The target's bounds on screen: centre in the prompt's parent space and the bracket box size. False when off screen.
        private bool TryPlace(Component target, out Vector2 centre, out float size)
        {
            centre = default;
            size = 0f;
            var camera = Camera.main;
            if (camera == null)
                return false;

            Bounds bounds;
            if (_targetRenderer != null && _targetRenderer.enabled)
                bounds = _targetRenderer.bounds;
            else
                bounds = new Bounds(target.transform.position + Vector3.up * 0.3f, Vector3.one * 0.5f);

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
            if (_markerRoot != null)
                HudSupport.SetActive(_markerRoot.gameObject, false);
            if (_promptRect != null && _promptRect.localPosition != _promptHome)
                _promptRect.localPosition = _promptHome;
        }
    }
}
