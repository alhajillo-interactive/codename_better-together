using PrimeTween;
using UnityEngine;

namespace BetterTogether.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class MainMenuCamera : MonoBehaviour
    {
        [SerializeField] private Transform _mainMenuLocation;
        [SerializeField] private Transform _connectionLocation;
        [SerializeField] private Transform _publicLocation;
        [SerializeField] private Transform _creditsLocation;
        [SerializeField, Min(0.01f)] private float _duration = 0.8f;
        [SerializeField] private Ease _ease = Ease.InOutCubic;

        private Sequence _transition;

        private void Awake()
        {
            if (_mainMenuLocation != null)
                transform.SetPositionAndRotation(_mainMenuLocation.position, _mainMenuLocation.rotation);
        }

        private void OnDisable() => _transition.Stop();

        public void MoveToMainMenu() => MoveTo(_mainMenuLocation);
        public void MoveToConnection() => MoveTo(_connectionLocation);
        public void MoveToPublic() => MoveTo(_publicLocation);
        public void MoveToCredits() => MoveTo(_creditsLocation);

        private void MoveTo(Transform location)
        {
            if (!isActiveAndEnabled || location == null)
                return;

            // Stop at the current pose so another menu can interrupt the move smoothly.
            _transition.Stop();
            _transition = Sequence.Create(useUnscaledTime: true)
                .Group(Tween.Position(transform, location.position, _duration, _ease))
                .Group(Tween.Rotation(transform, location.rotation, _duration, _ease));
        }
    }
}
