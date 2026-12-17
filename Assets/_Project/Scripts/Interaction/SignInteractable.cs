using BetterTogether.Localization;
using BetterTogether.Match;
using PrimeTween;
using UnityEngine;
using UnityEngine.Events;

namespace BetterTogether.Interaction
{
    /// <summary>Local sign interaction. Assign its action through On Interact in the prefab or scene instance.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class SignInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform _visual;
        [SerializeField] private UnityEvent _onInteract = new();

        private Quaternion _restRotation;
        private Sequence _feedback;

        private void Awake()
        {
            if (_visual != null) _restRotation = _visual.localRotation;
        }

        public string GetPrompt(PlayerInteractor interactor) => Loc.T("prompt.interactuar");

        public bool CanInteract(PlayerInteractor interactor) =>
            isActiveAndEnabled && interactor != null && MatchManager.AllowsInteraction;

        public void Interact(PlayerInteractor interactor)
        {
            if (!CanInteract(interactor)) return;

            if (_visual != null)
            {
                _feedback.Stop();
                _feedback = Sequence.Create()
                    .Chain(Tween.LocalRotation(_visual, _restRotation * Quaternion.Euler(0f, 0f, -6f), 0.08f, Ease.OutQuad))
                    .Chain(Tween.LocalRotation(_visual, _restRotation * Quaternion.Euler(0f, 0f, 3f), 0.12f, Ease.InOutSine))
                    .Chain(Tween.LocalRotation(_visual, _restRotation, 0.12f, Ease.OutSine));
            }

            _onInteract.Invoke();
        }

        private void OnDisable()
        {
            _feedback.Stop();
            if (_visual != null) _visual.localRotation = _restRotation;
        }
    }
}
