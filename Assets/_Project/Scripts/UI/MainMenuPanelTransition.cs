using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    [DisallowMultipleComponent]
    public sealed class MainMenuPanelTransition : MonoBehaviour
    {
        [SerializeField] private RectTransform _itemsRoot;
        [SerializeField, Min(0.01f)] private float _duration = 0.25f;
        [SerializeField, Min(0f)] private float _stagger = 0.045f;
        [SerializeField] private float _slideDistance = 90f;

        private struct Item
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Vector2 Position;
            public float Alpha;
        }

        private Item[] _items;
        private CanvasGroup _group;
        private LayoutGroup _layout;
        private bool _layoutHeld;
        private bool _layoutWasEnabled;
        private Sequence _animation;

        public bool IsShown { get; private set; }
        public bool CanInteract => IsShown && _group != null && _group.interactable;

        public static MainMenuPanelTransition GetOrAdd(GameObject panel)
        {
            var transition = panel.GetComponent<MainMenuPanelTransition>()
                ?? panel.AddComponent<MainMenuPanelTransition>();
            if (transition._itemsRoot == null)
                transition._itemsRoot = panel.transform.Find("Buttons") as RectTransform;
            return transition;
        }

        public void Show(float delay = 0f) => Animate(true, delay);
        public void Hide() => Animate(false, 0f);

        public void HideImmediate()
        {
            IsShown = false;
            _animation.Stop();
            gameObject.SetActive(false);
        }

        private void Animate(bool show, float delay)
        {
            if (_itemsRoot == null || !show && !gameObject.activeSelf)
                return;

            var wasHidden = !gameObject.activeSelf;
            _animation.Stop();
            IsShown = show;
            gameObject.SetActive(true);

            if (_group == null)
                _group = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;

            if (!_layoutHeld)
            {
                Canvas.ForceUpdateCanvases();
                if (_items == null || _items.Length != _itemsRoot.childCount)
                {
                    _items = new Item[_itemsRoot.childCount];
                    for (var i = 0; i < _items.Length; i++)
                    {
                        var rect = (RectTransform)_itemsRoot.GetChild(i);
                        var group = rect.GetComponent<CanvasGroup>() ?? rect.gameObject.AddComponent<CanvasGroup>();
                        _items[i] = new Item { Rect = rect, Group = group, Alpha = group.alpha };
                    }
                }

                for (var i = 0; i < _items.Length; i++)
                    _items[i].Position = _items[i].Rect.anchoredPosition;
                _layout = _itemsRoot.GetComponent<LayoutGroup>();
                _layoutWasEnabled = _layout != null && _layout.enabled;
                if (_layoutWasEnabled) _layout.enabled = false;
                _layoutHeld = true;
            }

            var offset = Vector2.left * _slideDistance;
            if (wasHidden)
            {
                _group.alpha = 0f;
                foreach (var item in _items)
                {
                    var active = item.Rect.gameObject.activeSelf;
                    item.Rect.anchoredPosition = active ? item.Position + offset : item.Position;
                    item.Group.alpha = active ? 0f : item.Alpha;
                }
            }

            _animation = Sequence.Create(useUnscaledTime: true)
                .Group(Tween.Alpha(_group, show ? 1f : 0f, _duration, Ease.InOutSine, startDelay: delay));
            var order = 0;
            foreach (var item in _items)
            {
                if (!item.Rect.gameObject.activeSelf) continue;
                var start = delay + order++ * _stagger;
                _animation.Group(Tween.UIAnchoredPosition(item.Rect, show ? item.Position : item.Position + offset,
                        _duration, show ? Ease.OutCubic : Ease.InCubic, startDelay: start))
                    .Group(Tween.Alpha(item.Group, show ? item.Alpha : 0f, _duration,
                        Ease.InOutSine, startDelay: start));
            }
            _animation.OnComplete(this, self => self.Finish());
        }

        private void Finish()
        {
            RestoreLayout();
            _group.interactable = IsShown;
            _group.blocksRaycasts = IsShown;
            if (!IsShown) gameObject.SetActive(false);
        }

        private void RestoreLayout()
        {
            if (!_layoutHeld) return;
            foreach (var item in _items)
            {
                item.Rect.anchoredPosition = item.Position;
                item.Group.alpha = item.Alpha;
            }
            if (_layout != null) _layout.enabled = _layoutWasEnabled;
            _layoutHeld = false;
        }

        private void OnDisable()
        {
            _animation.Stop();
            IsShown = false;
            RestoreLayout();
        }
    }
}
