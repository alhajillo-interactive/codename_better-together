using BetterTogether.Localization;
using BetterTogether.Fireplace;
using BetterTogether.Match;
using BetterTogether.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.UI
{
    /// <summary>
    /// The camp notebook: same paper style as the plan. Held with the map key in a level without a plan. It tells each team its goal
    /// and tools, and the camper's recipe ticks itself from replicated state. Local presentation, nothing is networked.
    /// </summary>
    public class ManualHUD : MonoBehaviour
    {
        private const string MapActionPath = "Player/Map";
        private const float RefreshSeconds = 0.5f;

        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _body;

        private InputAction _action;
        private float _nextRefresh;

        private void Awake() => _panel.SetActive(false);

        private void LateUpdate()
        {
            var open = WantsOpen();
            if (open != _panel.activeSelf)
            {
                _panel.SetActive(open);
                _nextRefresh = 0f;
            }

            if (!open || Time.unscaledTime < _nextRefresh)
                return;

            _nextRefresh = Time.unscaledTime + RefreshSeconds;
            Refresh();
        }

        private bool WantsOpen()
        {
            var match = MatchManager.Instance;
            if (match == null || !match.TravesurasRunning || PlayerCharacter.Local == null || MinimapArea.Current != null)
                return false;

            _action ??= InputSystem.actions != null ? InputSystem.actions.FindAction(MapActionPath) : null;
            return _action != null && _action.IsPressed() && !FirstPersonCamera.CursorFree && !FirstPersonCamera.IsTyping;
        }

        private void Refresh()
        {
            var match = MatchManager.Instance;
            var needed = TravesuraLayout.Current != null ? TravesuraLayout.Current.Needed : 0;
            if (PlayerCharacter.Local.Role == PlayerRole.Camper)
            {
                var fire = FireplaceManager.Instance;
                var wood = fire != null ? fire.WoodCount : 0;
                var required = fire != null ? fire.RequiredWood : 0;
                var lit = fire != null && fire.IsLit;
                _title.text = Loc.T("manual.campista_titulo");
                _body.text = Loc.T("manual.campista_objetivo", needed) + "\n\n"
                             + Step(wood >= required, Loc.T("manual.campista_lenos", required, wood)) + "\n"
                             + Step(lit, Loc.T("manual.campista_fosforos")) + "\n"
                             + Step(false, Loc.T("manual.campista_parrilla")) + "\n"
                             + Step(false, Loc.T("manual.campista_comer")) + "\n\n"
                             + Loc.T("manual.campista_ayuda");
                return;
            }

            _title.text = Loc.T("manual.gnomo_titulo");
            _body.text = Loc.T("manual.gnomo_objetivo", needed) + "\n\n" + Loc.T("manual.gnomo_cuerpo");
        }

        private static string Step(bool done, string text) => done ? "<s>" + text + "</s>" : text;
    }
}
