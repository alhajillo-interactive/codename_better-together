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
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>
    /// Crosshair and interaction hint for the local player, reusing uGUI/TMP in the HUD and above focused world objects.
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
        private ClickAction _lastPrimary;
        private ClickAction _lastUse;
        private ClickAction _lastSecondary;

        private bool _valid;
        private float _nextRefresh;
        private string _shownText;

        internal Transform PromptTransform => _promptRoot != null ? _promptRoot.transform : null;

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

        private void OnEnable()
        {
            InputDeviceWatcher.Changed += OnPromptDeviceChanged;
            InputSystem.onActionChange += OnPromptActionChanged;
        }

        private void OnDisable()
        {
            InputDeviceWatcher.Changed -= OnPromptDeviceChanged;
            InputSystem.onActionChange -= OnPromptActionChanged;
            if (_valid) HideAll();
        }

        private void OnDestroy()
        {
            if (_worldCanvas != null) Destroy(_worldCanvas.gameObject);
        }

        private void OnPromptDeviceChanged(bool gamepad)
        {
            _shownText = null;
            _nextRefresh = 0f;
        }

        private void OnPromptActionChanged(object source, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged) OnPromptDeviceChanged(InputDeviceWatcher.UsingGamepad);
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
            var primary = ClickIntent.Primary;
            var secondary = ClickIntent.Secondary;
            var use = ClickIntent.Use;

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
                          || confirmed != _lastConfirmed
                          || primary != _lastPrimary
                          || use != _lastUse
                          || secondary != _lastSecondary;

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
            _lastPrimary = primary;
            _lastUse = use;
            _lastSecondary = secondary;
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
            _promptText.text = StyleKeys(text);
            if (_inputGlyphs != null)
                _inputGlyphs.BindFirstGlyph(_promptText, _promptText.text);
            if (Telemetry.Enabled && _resolvedDenied) Telemetry.Begin("prompt_denied").Str("text", text).Send();
        }

        // Reduced controls (Docs/diseno-partida.md §9): one line for the use key (E), one for the left click and one for the right
        // click, all read from ClickIntent, the same arbiter the components obey, so the prompt never promises what a press won't do.
        private static string ResolveText(PlayerInteractor local)
        {
            _resolvedDenied = false;
            if (local.TryGetComponent<Kickable>(out var kickable) && kickable.IsStunned)
            {
                _resolvedDenied = true;
                return Loc.T("prompt.aturdido");
            }

            // Waiting at the exit is a status, not an instruction to click.
            if (local.Focused is BurrowDoor door && !door.CanInteract(local))
            {
                _resolvedDenied = true;
                return door.GetPrompt(local);
            }

            var carried = local.CarriedOrPredicted;
            // Grab not confirmed yet: the click does nothing, so no key is shown until the authority answers.
            if (carried != null && local.Carried == null)
            {
                _resolvedDenied = true;
                return Loc.T("prompt.tomando", carried.DisplayName);
            }

            // Aiming a throw: only the release and the cancel matter (nothing else is used meanwhile).
            if (carried != null && local.IsAimingThrow)
                return Loc.T("prompt.apuntando_objeto", carried.DisplayName);

            var lines = LineBuffer;
            lines.Clear();
            if (carried != null)
                AddLine(lines, CarriedStatus(local, carried));

            AddLine(lines, UseLine(local, carried));
            AddLine(lines, SpotStatusLine(local, lines.Count == 0));
            AddLine(lines, PrimaryLine());
            AddLine(lines, SecondaryLine(local, carried));
            return lines.Count == 0 ? null : string.Join("\n", lines);
        }

        // A repair spot that can't be used right now but says why or what to do (the engine's "sabotage it with honey", "not now:
        // the engine is going to the bench"): shown without a key, since a press does nothing. Only when the use key isn't already
        // promising something there.
        private static string SpotStatusLine(PlayerInteractor local, bool only)
        {
            if (ClickIntent.Use == ClickAction.Interact || local.Focused is not BetterTogether.Repair.RepairSpot spot || spot.CanInteract(local))
                return null;
            // Only explanations (never the action text, which would read as an instruction that does nothing).
            var repair = BetterTogether.Repair.CarRepair.Current;
            var prompt = repair != null ? repair.StatusFor(local, spot) : null;
            if (string.IsNullOrWhiteSpace(prompt))
                return null;
            _resolvedDenied |= only;
            return prompt;
        }

        private static string PrimaryLine()
        {
            // A kick at the air is allowed but not advertised; shutter and minigame have their own widgets (GazeFeedbackHUD,
            // the stone gauge).
            return ClickIntent.Primary == ClickAction.Kick && CamperKick.Local is { HasTargetInRange: true, IsReady: true }
                ? Loc.T("prompt.patear")
                : null;
        }

        private static string UseLine(PlayerInteractor local, Carryable carried)
        {
            switch (ClickIntent.Use)
            {
                case ClickAction.Interact:
                    var focused = local.Focused;
                    if (focused == null || !focused.CanInteract(local))
                        return null;
                    var prompt = focused.GetPrompt(local);
                    if (string.IsNullOrWhiteSpace(prompt))
                        return null;
                    return focused is IHoldInteractable hold && hold.GetHoldTime(local) > 0f
                        ? HoldText(local, prompt)
                        : Loc.T("prompt.clic") + " " + prompt;
                case ClickAction.UseCarried:
                    return carried != null ? CarriedUseLine(local, carried) : null;
                case ClickAction.DropGnome:
                    var gnome = GnomeCarrier.Local != null ? GnomeCarrier.Local.Carried : null;
                    return gnome != null ? Loc.T("prompt.soltar_a", gnome.DisplayName) : null;
                case ClickAction.Climb:
                    var aimed = GnomeStack.Local != null ? GnomeStack.Local.Aimed : null;
                    return aimed != null ? Loc.T("prompt.subirte_a", aimed.GetComponent<PlayerCharacter>().DisplayName) : null;
                case ClickAction.None:
                    // A teammate in the crosshair that can't be climbed: say why.
                    var stack = GnomeStack.Local;
                    if (carried == null && stack != null && !stack.IsRiding && stack.Aimed != null && !stack.CanClimbAimed)
                    {
                        var reason = stack.ClimbBlockReason;
                        _resolvedDenied = reason != null;
                        return reason;
                    }

                    return null;
                default:
                    return null;
            }
        }

        private static string SecondaryLine(PlayerInteractor local, Carryable carried)
        {
            var stack = GnomeStack.Local;
            var assist = GnomeAssist.Local;
            switch (ClickIntent.Secondary)
            {
                case ClickAction.PassCarried:
                    if (carried == null || stack == null)
                        return null;
                    return PassLine(local, carried, stack.Rider, Loc.T("prompt.clic_der"), Loc.T("prompt.arriba"))
                           ?? PassLine(local, carried, stack.Mount, Loc.T("prompt.clic_der"), Loc.T("prompt.abajo"));
                case ClickAction.Dismount:
                    return Loc.T("prompt.bajarte");
                case ClickAction.ThrowCan:
                    return Loc.T("prompt.lanzar_lata");
                case ClickAction.ThrowCarried:
                    return carried != null ? Loc.T("prompt.lanzar_objeto", carried.DisplayName) : null;
                case ClickAction.AskThrow:
                    return Loc.T("prompt.pedir_lanzamiento");
                case ClickAction.ThrowRider:
                    return stack != null && stack.Rider != null ? Loc.T("prompt.lanzar_a", stack.Rider.GetComponent<PlayerCharacter>().DisplayName) : null;
                case ClickAction.Assist:
                    if (assist == null)
                        return null;
                    if (assist.PullTarget != null)
                        return Loc.T("prompt.subir_a", assist.PullTarget.GetComponent<PlayerCharacter>().DisplayName);
                    if (assist.PullRequestTarget != null)
                        return Loc.T("prompt.que_te_suba", assist.PullRequestTarget.GetComponent<PlayerCharacter>().DisplayName);
                    if (assist.HandsOfferTarget != null)
                        return Loc.T("prompt.subir_manos", assist.HandsOfferTarget.GetComponent<PlayerCharacter>().DisplayName);
                    return assist.BoostTarget != null ? Loc.T("prompt.aupar_a", assist.BoostTarget.GetComponent<PlayerCharacter>().DisplayName) : null;
                default:
                    // The camera is always on the right click and taught by the role card; listing it here would only add noise.
                    return null;
            }
        }

        // "[Mantén clic] Registrar arbusto", with the progress in steps of 10 % while the button is held.
        private static string HoldText(PlayerInteractor local, string prompt) =>
            local.HoldProgress > 0f ? Loc.T("prompt.manten_progreso", prompt, local.HoldPercentStep) : Loc.T("prompt.manten", prompt);

        // What the hands hold, when it has something to say (sausage, bucket, logs left).
        private static string CarriedStatus(PlayerInteractor local, Carryable carried)
        {
            var status = carried.StatusFor(local);
            if (status == null && carried.TryGetComponent<Sausage>(out var sausage))
                status = Loc.T("prompt.salchicha", sausage.StateLabel);

            var fire = FireplaceManager.Instance;
            if (status == null && fire != null && !fire.IsLit && !fire.HasEnoughWood && carried.TryGetComponent<Matches>(out _))
                status = Loc.T("prompt.faltan_lenos", fire.RequiredWood - fire.WoodCount);

            if (status == null && carried.TryGetComponent<WaterBucket>(out var bucket))
                status = Loc.T(bucket.IsFull ? "prompt.cubeta_llena" : "prompt.cubeta_vacia");

            return status;
        }

        // What the left click does with the hands full (mirror of PlayerInteractor.UseCarried).
        private static string CarriedUseLine(PlayerInteractor local, Carryable carried)
        {
            var keySlot = BurrowKeySlot.Current;
            var fire = FireplaceManager.Instance;
            var hasBucket = carried.TryGetComponent<WaterBucket>(out var bucket);
            if (keySlot != null && carried.TryGetComponent<BurrowKey>(out _) && keySlot.CanPlace(local))
                return Loc.T("prompt.clic") + " " + keySlot.GetPrompt(local);
            if (fire != null && fire.CanPlace(local))
                return Loc.T("prompt.colocar", carried.DisplayName, fire.WoodCount + 1, fire.RequiredWood);
            if (hasBucket && bucket.CanFill(local))
                return Loc.T("prompt.llenar_cubeta");
            if (fire != null && fire.CanPour(local))
                return Loc.T("prompt.apagar_fogata");
            if (fire != null && fire.PourBlockedMessage(local) is { } pourBlocked)
            {
                _resolvedDenied = true;
                return pourBlocked;
            }

            return local.EdibleCarried != null ? Loc.T("prompt.comer_salchicha") : Loc.T("prompt.soltar");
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
            if (!string.IsNullOrWhiteSpace(line))
                lines.Add(line);
        }

    }
}
