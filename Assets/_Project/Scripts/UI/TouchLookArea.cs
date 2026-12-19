using BetterTogether.Player;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BetterTogether.UI
{
    /// <summary>
    /// The right half of the touch controls: a finger dragging there turns the camera. The Input System has no on-screen drag control
    /// (OnScreenStick is a rate, not a distance), so this feeds the drag in pixels to <see cref="FirstPersonCamera.AddTouchLook"/>.
    /// Only the first finger that lands here drags; the buttons sit above it and take their own touches. Local presentation only.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class TouchLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const int NoPointer = int.MinValue;
        private int _pointerId = NoPointer;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_pointerId == NoPointer)
                _pointerId = eventData.pointerId;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId == _pointerId)
                FirstPersonCamera.AddTouchLook(eventData.delta);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == _pointerId)
                _pointerId = NoPointer;
        }

        // Hidden while a menu is open: a finger lifted meanwhile never sends its pointer up here.
        private void OnDisable() => _pointerId = NoPointer;
    }
}
