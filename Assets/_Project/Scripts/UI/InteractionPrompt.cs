using BetterTogether.Localization;
using System.Collections.Generic;
using BetterTogether.Combat;
using BetterTogether.Diagnostics;
using BetterTogether.Environment;
using BetterTogether.Fireplace;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// Crosshair and interaction hint for the local player, drawn with uGUI/TMP on the HUD canvas.
    /// The text is resolved a few times per second and only written to the label when it changes.
    /// </summary>
    public partial class InteractionPrompt : MonoBehaviour
    {
        [Header("References (wired by GameHudBuilder)")]
        [Tooltip("Dot at the centre of the screen.")]
        [SerializeField] private Image _crosshair;
        [Tooltip("Panel under the crosshair (background plus label); hidden when there is nothing to say.")]
        [SerializeField] private GameObject _promptRoot;
        [Tooltip("Label inside the prompt panel.")]
        [SerializeField] private TMP_Text _promptText;
        [Tooltip("Red warning at the top shown to a gnome the camper is looking at.")]
        [SerializeField] private TMP_Text _watchedWarning;

        [Header("Style")]
        [Tooltip("Colour of the crosshair dot.")]
        [SerializeField] private Color _crosshairColor = new(1f, 1f, 1f, 0.8f); // ui-color-ok: serialized default for a world/scene-space graphic (tunable in the prefab), not themed text
        [Tooltip("Colour of the 'the camper is looking at you' warning.")]
        [SerializeField] private Color _watchedColor = new(1f, 0.25f, 0.2f); // ui-color-ok: serialized default for a world/scene-space graphic (tunable in the prefab), not themed text

        [Header("Behaviour")]
        [Tooltip("Seconds between prompt re-evaluations. The text is built from strings, so it is not rebuilt every frame.")]
        [SerializeField] private float _refreshInterval = 0.1f;

        private static readonly List<string> LineBuffer = new(4);

        // Set by ResolveText when the text it returned explains why something cannot be done (usability telemetry).
        private static bool _resolvedDenied;

        private object _lastFocused;
        private Carryable _lastCarried;
        private GnomeStack _lastAimed;
        private bool _lastStunned;
        private bool _lastRiding;
        private GnomeAssist _lastOffer;
        private GnomeAssist _lastPull;
        private GnomeAssist _lastPullRequest;
        private bool _lastCanRequestThrow;
        private bool _lastKickReady;
        private bool _lastConfirmed;
        private int _lastHoldStep = -1;

        private bool _valid;
        private float _nextRefresh;
        private string _shownText;

        private void Awake()
        {
            _valid = HudSupport.Require(this, _crosshair, nameof(_crosshair))
                     & HudSupport.Require(this, _promptRoot, nameof(_promptRoot))
                     & HudSupport.Require(this, _promptText, nameof(_promptText))
                     & HudSupport.Require(this, _watchedWarning, nameof(_watchedWarning));
            if (!_valid)
                return;

            _crosshair.color = _crosshairColor;
            _crosshair.enabled = false;
            _promptText.color = UiTheme.Safe.cream; // cream on the dark pill (night80)
            _watchedWarning.color = _watchedColor;
            _promptRoot.SetActive(false);
            _watchedWarning.gameObject.SetActive(false);
            BuildMarker();
        }

        private void Update()
        {
            if (!_valid)
                return;

            var local = PlayerInteractor.Local;
            if (local == null)
            {
                HideAll();
                return;
            }

            HudSupport.SetEnabled(_crosshair, true);

            // Channel A: one thing in the centre. A petrified or caged gnome sees its own widget only, so no prompt.
            if (Petrifiable.Local is { IsStone: true } or { IsLockedInCage: true })
            {
                HudSupport.SetActive(_promptRoot, false);
                HudSupport.SetActive(_watchedWarning.gameObject, false);
                _shownText = null;
                _nextRefresh = 0f;
                HideMarker();
                SetCrosshairFocus(false);
                return;
            }

            // C8.2: the "camper is looking at you" text is gone; GazeFeedbackHUD shows the three-level lens glint instead.
            HudSupport.SetActive(_watchedWarning.gameObject, false);

            // A change in anything that decides the prompt forces an immediate refresh.
            if (DecidingStateChanged(local))
                _nextRefresh = 0f;

            var now = Time.unscaledTime;
            if (now >= _nextRefresh)
            {
                _nextRefresh = now + _refreshInterval;
                ShowText(ResolveText(local));
            }

            UpdateAimHint(local);
        }

        // Compares the references and flags that pick the branch in ResolveText; allocation-free.
        private bool DecidingStateChanged(PlayerInteractor local)
        {
            var focused = local.Focused;
            var carried = local.CarriedOrPredicted;
            var stunned = local.TryGetComponent<Kickable>(out var kickable) && kickable.IsStunned;
            var stack = GnomeStack.Local;
            var riding = stack != null && stack.IsRiding;
            var aimed = stack != null ? stack.Aimed : null;
            var offer = GnomeAssist.Local != null ? GnomeAssist.Local.HandsOfferTarget : null;
            var pull = GnomeAssist.Local != null ? GnomeAssist.Local.PullTarget : null;
            var pullRequest = GnomeAssist.Local != null ? GnomeAssist.Local.PullRequestTarget : null;
            var canRequestThrow = stack != null && stack.CanRequestThrow;
            var kickReady = CamperKick.Local is { HasTargetInRange: true, IsReady: true };
            var confirmed = local.Carried != null;
            var holdStep = local.HoldProgress > 0f ? local.HoldPercentStep : -1;

            var changed = holdStep != _lastHoldStep
                          || !ReferenceEquals(focused, _lastFocused)
                          || carried != _lastCarried
                          || stunned != _lastStunned
                          || riding != _lastRiding
                          || offer != _lastOffer
                          || pull != _lastPull
                          || pullRequest != _lastPullRequest
                          || canRequestThrow != _lastCanRequestThrow
                          || aimed != _lastAimed
                          || kickReady != _lastKickReady
                          || confirmed != _lastConfirmed;

            _lastFocused = focused;
            _lastCarried = carried;
            _lastStunned = stunned;
            _lastRiding = riding;
            _lastOffer = offer;
            _lastPull = pull;
            _lastPullRequest = pullRequest;
            _lastCanRequestThrow = canRequestThrow;
            _lastAimed = aimed;
            _lastKickReady = kickReady;
            _lastConfirmed = confirmed;
            _lastHoldStep = holdStep;
            return changed;
        }

        private void HideAll()
        {
            HudSupport.SetEnabled(_crosshair, false);
            HudSupport.SetActive(_watchedWarning.gameObject, false);
            HudSupport.SetActive(_promptRoot, false);
            _shownText = null;
            _nextRefresh = 0f;
            HideMarker();
        }

        private void ShowText(string text)
        {
            if (text == null)
            {
                HudSupport.SetActive(_promptRoot, false);
                _shownText = null;
                return;
            }

            HudSupport.SetActive(_promptRoot, true);
            if (string.Equals(text, _shownText))
                return;

            _shownText = text;
            _shownDenied = _resolvedDenied;
            _promptText.text = StyleKeys(text);
            if (Telemetry.Enabled && _resolvedDenied) Telemetry.Begin("prompt_denied").Str("text", text).Send();
        }

        private static string ResolveText(PlayerInteractor local)
        {
            string text = null;
            _resolvedDenied = false;
            var carried = local.CarriedOrPredicted;
            if (local.TryGetComponent<Kickable>(out var kickable) && kickable.IsStunned)
            {
                text = Loc.T("prompt.aturdido");
            }
            else if (carried == null && GnomeStack.Local != null && GnomeStack.Local.IsRiding && Petrifiable.Local is not { IsStone: true })
            {
                text = GnomeStack.Local.CanRequestThrow ? Loc.T("prompt.bajarte") + "\n" + Loc.T("prompt.pedir_lanzamiento") : Loc.T("prompt.bajarte");
            }
            else if (local.Focused == null && carried == null && GnomeAssist.Local != null && GnomeAssist.Local.PullTarget != null)
            {
                // Standing on a ledge above a gnome that is within reach: R pulls it up (same predicate its authority checks).
                text = Loc.T("prompt.subir_a", GnomeAssist.Local.PullTarget.GetComponent<PlayerCharacter>().DisplayName);
            }
            else if (local.Focused == null && carried == null && GnomeAssist.Local != null && GnomeAssist.Local.PullRequestTarget != null)
            {
                // A bot on the ledge above offers its hands: R asks it to pull us up.
                text = Loc.T("prompt.que_te_suba", GnomeAssist.Local.PullRequestTarget.GetComponent<PlayerCharacter>().DisplayName);
            }
            else if (local.Focused == null && carried == null && GnomeAssist.Local != null && GnomeAssist.Local.HandsOfferTarget != null)
            {
                // A bot offers its hands (replicated BotOffer 1): R asks it to boost us, same predicate its authority checks.
                text = Loc.T("prompt.subir_manos", GnomeAssist.Local.HandsOfferTarget.GetComponent<PlayerCharacter>().DisplayName);
            }
            else if (carried == null && BalloonThrower.Local is not { HasBalloon: true } and not { CanFill: true }
                && GnomeStack.Local != null && GnomeStack.Local.Aimed != null)
            {
                // Climbing is a click and using is E: with a gnome aimed and something usable in focus (the burrow is full of
                // both) the two are shown together, the use first; before, the climb hint hid whenever anything was focused.
                var stack = GnomeStack.Local;
                var climb = stack.CanClimbAimed
                    ? Loc.T("prompt.subirte_a", stack.Aimed.GetComponent<PlayerCharacter>().DisplayName)
                    : stack.ClimbBlockReason;
                _resolvedDenied = !stack.CanClimbAimed;
                if (local.Focused != null && local.Focused.CanInteract(local))
                {
                    var use = local.Focused is IHoldInteractable hold && hold.GetHoldTime(local) > 0f
                        ? HoldText(local, local.Focused.GetPrompt(local))
                        : "[E] " + local.Focused.GetPrompt(local);
                    text = stack.CanClimbAimed ? use + "\n" + climb : use;
                    _resolvedDenied = false;
                }
                else
                {
                    text = climb;
                }
            }
            else if (carried != null && local.EdibleCarried != null)
            {
                // Mirrors PlayerInteractor: eating the cooked sausage wins over whatever is in focus.
                text = BuildCarriedText(local, carried);
            }
            else if (local.Focused != null && local.Focused.CanInteract(local))
            {
                text = local.Focused is IHoldInteractable hold && hold.GetHoldTime(local) > 0f
                    ? HoldText(local, local.Focused.GetPrompt(local))
                    : "[E] " + local.Focused.GetPrompt(local);
            }
            else if (local.TryGetComponent<GnomeCarrier>(out var gnomeCarrier) && gnomeCarrier.Carried != null)
            {
                text = Loc.T("prompt.soltar_a", gnomeCarrier.Carried.DisplayName);
            }
            else if (BalloonThrower.Local is { HasBalloon: true })
            {
                text = Loc.T("prompt.lanzar_bomba");
            }
            else if (carried == null && BalloonThrower.Local is { CanFill: true })
            {
                // Same predicate the thrower validates its fill with.
                text = Loc.T("prompt.llenar_bomba");
            }
            else if (CamperKick.Local is { HasTargetInRange: true, IsReady: true })
            {
                text = Loc.T("prompt.patear");
            }
            else if (carried != null)
            {
                // Grab not confirmed yet: E does nothing, so no key is shown until the authority answers.
                text = local.Carried == null ? Loc.T("prompt.tomando", carried.DisplayName) : BuildCarriedText(local, carried);
            }

            return text;
        }

        // "[Mantén E] Registrar arbusto", with the progress in steps of 10 % while the key is held.
        private static string HoldText(PlayerInteractor local, string prompt) =>
            local.HoldProgress > 0f ? Loc.T("prompt.manten_progreso", prompt, local.HoldPercentStep) : Loc.T("prompt.manten", prompt);

        // What to tell a player with something in the hands: status, passing it on (gnomes in a tower), what E does, getting off.
        private static string BuildCarriedText(PlayerInteractor local, Carryable carried)
        {
            var lines = LineBuffer;
            lines.Clear();
            var status = carried.StatusFor(local);
            if (status == null && carried.TryGetComponent<Sausage>(out var sausage))
                status = Loc.T("prompt.salchicha", sausage.StateLabel);

            var fire = FireplaceManager.Instance;
            if (status == null && fire != null && !fire.IsLit && !fire.HasEnoughWood && carried.TryGetComponent<Matches>(out _))
                status = Loc.T("prompt.faltan_lenos", fire.RequiredWood - fire.WoodCount);

            var hasBucket = carried.TryGetComponent<WaterBucket>(out var bucket);
            if (status == null && hasBucket)
                status = Loc.T(bucket.IsFull ? "prompt.cubeta_llena" : "prompt.cubeta_vacia");

            if (status != null)
                lines.Add(status);

            var stack = GnomeStack.Local;
            if (stack != null)
            {
                AddLine(lines, PassLine(local, carried, stack.Rider, Loc.T("prompt.clic"), Loc.T("prompt.arriba")));
                AddLine(lines, PassLine(local, carried, stack.Mount, Loc.T("prompt.clic_der"), Loc.T("prompt.abajo")));
            }

            // The burrow's key at the top of a tower of three by the trunk (BurrowKey's carried use, same predicate).
            var keySlot = BurrowKeySlot.Current;
            if (keySlot != null && carried.TryGetComponent<BurrowKey>(out _) && keySlot.CanPlace(local))
                lines.Add($"[E] {keySlot.GetPrompt(local)}");
            else if (fire != null && fire.CanPlace(local))
                lines.Add(Loc.T("prompt.colocar", carried.DisplayName, fire.WoodCount + 1, fire.RequiredWood));
            else if (hasBucket && bucket.CanFill(local))
                lines.Add(Loc.T("prompt.llenar_cubeta"));
            else if (fire != null && fire.CanPour(local))
                lines.Add(Loc.T("prompt.apagar_fogata"));
            else if (fire != null && fire.PourBlockedMessage(local) is { } pourBlocked)
            {
                lines.Add(pourBlocked);
                _resolvedDenied = true;
            }
            else
                lines.Add(local.EdibleCarried != null ? Loc.T("prompt.comer_salchicha") : Loc.T("prompt.soltar"));

            if (stack != null && stack.IsRiding && Petrifiable.Local is not { IsStone: true })
                lines.Add(Loc.T("prompt.bajarte"));

            return string.Join("\n", lines);
        }

        private static string PassLine(PlayerInteractor local, Carryable carried, GnomeStack target, string key, string direction)
        {
            if (target == null || target.Interactor == null)
                return null;

            if (carried.CanHandOff(local, target.Interactor, out var reason))
                return Loc.T("prompt.pasar", key, carried.DisplayName, direction);

            _resolvedDenied |= reason != null;
            return reason;
        }

        private static void AddLine(List<string> lines, string line)
        {
            if (line != null)
                lines.Add(line);
        }

    }
}
