using BetterTogether.UI;
using UnityEngine;

namespace BetterTogether.Interaction
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SignInteractable))]
    public sealed class TutorialSign : MonoBehaviour
    {
        [SerializeField] private TutorialDefinition _tutorial;

        public void Open()
        {
            if (_tutorial == null) return;
            var hud = MatchHUD.Instance;
            var panel = hud != null ? hud.GetComponent<TutorialPanel>() : null;
            if (panel != null) panel.Open(_tutorial);
            else Debug.LogWarning("[TutorialSign] The active MatchHUD needs its TutorialPanel component.", this);
        }
    }
}
