using BetterTogether.Combat;
using BetterTogether.Gaze;
using BetterTogether.Environment;
using BetterTogether.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.Player
{
    /// <summary>What a button does right now (Docs/diseno-partida.md §9): the left click, the use key (E) or Space.</summary>
    public enum ClickAction : byte
    {
        None,
        /// <summary>Camper: kick (CamperKick).</summary>
        Kick,
        /// <summary>Camper with the camera raised: take the photo (CamperGaze).</summary>
        Shutter,
        /// <summary>Use key (E): use the focused interactable; a hold target keeps the key held (PlayerInteractor).</summary>
        Interact,
        /// <summary>Use key (E): use what is in the hands, place it in its spot or drop it (PlayerInteractor).</summary>
        UseCarried,
        /// <summary>Use key (E), camper carrying a gnome, no cage in the crosshair: put it down (GnomeCarrier).</summary>
        DropGnome,
        /// <summary>Use key (E), gnome: climb on the aimed gnome (GnomeStack).</summary>
        Climb,
        /// <summary>Petrified or caged gnome: Space (or the left click) plays the stone or cage minigame, or struggles free when carried (Petrifiable).</summary>
        Minigame,
        /// <summary>Camper: hold to raise the camera (CamperGaze).</summary>
        Camera,
        /// <summary>Gnome at the top of a tower on a bot: ask it for the throw (GnomeAssist).</summary>
        AskThrow,
        /// <summary>Gnome riding: hop off the tower (GnomeStack).</summary>
        Dismount,
        /// <summary>Gnome at the base of a tower: throw the rider, which undoes the tower (GnomeAssist).</summary>
        ThrowRider,
        /// <summary>Gnome carrying in a tower: pass the item to the rider, or to the mount when there is no rider (GnomeStack).</summary>
        PassCarried,
        /// <summary>Gnome on foot next to a teammate: boost / pull up / ask for hands (GnomeAssist).</summary>
        Assist,
        /// <summary>Gnome holding a tin can with the camper in the crosshair: throw it at him (TinCan).</summary>
        ThrowCan,
        /// <summary>Gnome on foot carrying an item alone: throw it along the view (Carryable.RequestThrow, PlayerInteractor).</summary>
        ThrowCarried,
    }

    /// <summary>
    /// Single local arbiter of the action buttons (Docs/diseno-partida.md §9): the use key (E: use, grab, drop, climb), the left
    /// click (camper: kick, take the photo), the right click (camper: camera; gnome: tower moves) and Space while petrified (the
    /// stone minigame). Each does different things depending on the local player's state and aim, and every component that reacts
    /// to them asks here instead of reading the button, so two components never answer the same press and the crosshair prompt
    /// (which reads <see cref="Use"/> / <see cref="Primary"/> / <see cref="Secondary"/>) always says what the press will do.
    /// Consumers ask with <see cref="PrimaryPressed"/> / <see cref="PrimaryHeld"/> for every action that is not on the right
    /// click: each action belongs to one button, so the answer comes from that button.
    /// The decision is taken once per frame and latched on the press: a hold (a repair step, the camera) keeps its action until
    /// the button is released, even if the aim or the state changes meanwhile (a gnome walking into kick range does not cancel a hold).
    /// Local input only: nothing networked is read before Spawned (every accessor used is guarded by its component) and nothing is
    /// written; each consumer keeps its own authority path (RPC to StateAuthority with its mirror predicate).
    /// </summary>
    public static class ClickIntent
    {
        private static InputAction _primary;
        private static InputAction _secondary;
        private static InputAction _gnomeSecondary;
        private static InputAction _use;
        private static InputAction _jump;
        private static int _frame = -1;

        private static ClickAction _useNow;
        private static ClickAction _useLatch;
        private static bool _useDown;
        private static bool _useHeld;
        private static ClickAction _jumpNow;
        private static ClickAction _jumpLatch;
        private static bool _jumpDown;
        private static bool _jumpHeld;

        private static ClickAction _primaryNow;
        private static ClickAction _secondaryNow;
        private static ClickAction _primaryLatch;
        private static ClickAction _secondaryLatch;
        private static bool _primaryDown;
        private static bool _secondaryDown;
        private static bool _primaryHeld;
        private static bool _secondaryHeld;

        /// <summary>Gnomes keep tower/throw actions on RB while LT opens their wheel; campers keep LT for the camera.</summary>
        public static string SecondaryActionPath => PlayerInteractor.Local != null && PlayerInteractor.Local.Role == PlayerRole.Gnome
            ? "Player/GnomeSecondary" : "Player/Secondary";

        /// <summary>What the use key (E) would do now (for the prompt). None while the cursor is free or a text field has focus.</summary>
        public static ClickAction Use
        {
            get
            {
                Refresh();
                return _useNow;
            }
        }

        /// <summary>What a left click would do now (for the prompt). None while the cursor is free or a text field has focus.</summary>
        public static ClickAction Primary
        {
            get
            {
                Refresh();
                return _primaryNow;
            }
        }

        /// <summary>What a right click would do now (for the prompt).</summary>
        public static ClickAction Secondary
        {
            get
            {
                Refresh();
                return _secondaryNow;
            }
        }

        /// <summary>The button of <paramref name="action"/> (E, the left click or Space) went down this frame and its press was given to it.</summary>
        public static bool PrimaryPressed(ClickAction action)
        {
            Refresh();
            return action != ClickAction.None
                   && ((_primaryDown && _primaryLatch == action) || (_useDown && _useLatch == action) || (_jumpDown && _jumpLatch == action));
        }

        /// <summary>The button of <paramref name="action"/> is held and its press was given to it.</summary>
        public static bool PrimaryHeld(ClickAction action)
        {
            Refresh();
            return action != ClickAction.None
                   && ((_primaryHeld && _primaryLatch == action) || (_useHeld && _useLatch == action) || (_jumpHeld && _jumpLatch == action));
        }

        /// <summary>The right button went down this frame and the press was given to <paramref name="action"/>.</summary>
        public static bool SecondaryPressed(ClickAction action)
        {
            Refresh();
            return _secondaryDown && _secondaryLatch == action;
        }

        /// <summary>The right button is held and its press was given to <paramref name="action"/>.</summary>
        public static bool SecondaryHeld(ClickAction action)
        {
            Refresh();
            return _secondaryHeld && _secondaryLatch == action;
        }

        // Enter Play Mode without a domain reload keeps statics: start clean.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _primary = null;
            _secondary = null;
            _gnomeSecondary = null;
            _use = null;
            _jump = null;
            _frame = -1;
            _primaryLatch = ClickAction.None;
            _secondaryLatch = ClickAction.None;
            _useLatch = ClickAction.None;
            _jumpLatch = ClickAction.None;
        }

        private static void Refresh()
        {
            var frame = Time.frameCount;
            if (frame == _frame)
                return;

            _frame = frame;
            if (_primary == null && InputSystem.actions != null)
            {
                _primary = InputSystem.actions.FindAction("Player/Primary");
                _secondary = InputSystem.actions.FindAction("Player/Secondary");
                _gnomeSecondary = InputSystem.actions.FindAction("Player/GnomeSecondary");
                _use = InputSystem.actions.FindAction("Player/Interact");
                _jump = InputSystem.actions.FindAction("Player/Jump");
            }

            // The emote wheel takes the buttons while it is open, and on the frame its pick closes it.
            var free = Cursor.lockState != CursorLockMode.Locked || FirstPersonCamera.IsTyping || GnomePing.WheelBusy;
            var interactor = PlayerInteractor.Local;

            // Secondary first: the camera held decides what the left click is.
            _secondaryNow = free || interactor == null ? ClickAction.None : ResolveSecondary(interactor);
            var secondaryInput = interactor != null && interactor.Role == PlayerRole.Gnome ? _gnomeSecondary : _secondary;
            Latch(secondaryInput, _secondaryNow, ref _secondaryLatch, out _secondaryDown, out _secondaryHeld);

            _useNow = free || interactor == null ? ClickAction.None : ResolveUse(interactor);
            Latch(_use, _useNow, ref _useLatch, out _useDown, out _useHeld);

            _primaryNow = free || interactor == null ? ClickAction.None : ResolvePrimary(interactor);
            Latch(_primary, _primaryNow, ref _primaryLatch, out _primaryDown, out _primaryHeld);

            // Space only matters while petrified or caged (the gnome cannot jump then): it plays the minigames.
            _jumpNow = !free && interactor != null && interactor.Role != PlayerRole.Camper && InMinigame()
                ? ClickAction.Minigame
                : ClickAction.None;
            Latch(_jump, _jumpNow, ref _jumpLatch, out _jumpDown, out _jumpHeld);
        }

        private static void Latch(InputAction action, ClickAction now, ref ClickAction latch, out bool down, out bool held)
        {
            down = action != null && action.WasPressedThisFrame();
            if (down)
                latch = now;

            held = action != null && action.IsPressed();
            if (!held && !down)
                latch = ClickAction.None;
        }

        private static bool OutOfAction(PlayerInteractor interactor)
        {
            var movement = interactor.Movement;
            return movement != null && (movement.IsStunned || movement.IsFrozen);
        }

        private static ClickAction ResolveSecondary(PlayerInteractor interactor)
        {
            if (interactor.Role == PlayerRole.Camper)
            {
                // Carrying (an item or a gnome) there is no camera; only gnomes throw what they carry (Bryan, 2026-12-16).
                var gaze = CamperGaze.Local;
                return gaze != null && gaze.CanRaise && !OutOfAction(interactor) && GnomeCarrier.Local is not { IsCarrying: true }
                    ? ClickAction.Camera
                    : ClickAction.None;
            }

            if (Petrifiable.Local is { IsStone: true } || OutOfAction(interactor))
                return ClickAction.None;

            var stack = GnomeStack.Local;
            if (stack != null)
            {
                if (interactor.Carried != null && (stack.Rider != null || stack.Mount != null))
                    return ClickAction.PassCarried;

                if (stack.IsRiding)
                    return stack.Rider == null && stack.CanRequestThrow ? ClickAction.AskThrow : ClickAction.Dismount;

                if (stack.CanThrowRider(out _))
                    return ClickAction.ThrowRider;
            }

            var carried = interactor.Carried;
            if (carried != null && carried.TryGetComponent<TinCan>(out var can) && FirstPersonCamera.Instance != null)
            {
                var eye = FirstPersonCamera.Instance.transform;
                if (can.TargetFor(interactor, eye.position, eye.forward) != null)
                    return ClickAction.ThrowCan;
            }

            // On foot with an item alone (a tower passes it instead, above): throw it where the view points.
            if (carried != null && carried.CanThrow(interactor))
                return ClickAction.ThrowCarried;

            var assist = GnomeAssist.Local;
            if (interactor.CarriedOrPredicted == null && assist != null
                && (assist.PullTarget != null || assist.PullRequestTarget != null || assist.BoostTarget != null))
                return ClickAction.Assist;

            return ClickAction.None;
        }

        // Left click: the camper's kick and shutter; a petrified gnome's minigame. Everything else is on the use key.
        private static ClickAction ResolvePrimary(PlayerInteractor interactor)
        {
            if (interactor.Role != PlayerRole.Camper)
                return InMinigame() ? ClickAction.Minigame : ClickAction.None;

            if (OutOfAction(interactor))
                return ClickAction.None;

            if (_secondaryHeld && _secondaryLatch == ClickAction.Camera)
                return ClickAction.Shutter;

            // Hands full (an item or a gnome): no kick.
            if (GnomeCarrier.Local is { IsCarrying: true } || interactor.CarriedOrPredicted != null)
                return ClickAction.None;

            return ClickAction.Kick;
        }

        // Stone (on the ground or in the camper's hands) or in the cage: the escape minigames (Petrifiable).
        private static bool InMinigame() => Petrifiable.Local is { IsStone: true } or { IsLockedInCage: true };

        // Use key (E): use, grab, drop and climb, for both roles.
        private static ClickAction ResolveUse(PlayerInteractor interactor)
        {
            if (OutOfAction(interactor))
                return ClickAction.None;

            var camper = interactor.Role == PlayerRole.Camper;
            if (!camper && Petrifiable.Local is { IsStone: true })
                return ClickAction.None;

            var focused = interactor.Focused;
            var usable = focused != null && focused.CanInteract(interactor);
            if (camper && GnomeCarrier.Local is { IsCarrying: true })
                return usable ? ClickAction.Interact : ClickAction.DropGnome;

            // Gathering at the exit takes priority over climbing a teammate in the same small area.
            if (focused is BurrowDoor)
                return usable ? ClickAction.Interact : ClickAction.None;

            var carried = interactor.CarriedOrPredicted;
            if (carried != null)
            {
                // A grab the authority has not confirmed yet does nothing (PlayerInteractor ignores the press until then).
                if (interactor.Carried == null)
                    return ClickAction.None;

                var stackRiding = !camper && GnomeStack.Local != null && GnomeStack.Local.IsRiding;
                return usable && !stackRiding ? ClickAction.Interact : ClickAction.UseCarried;
            }

            var stack = camper ? null : GnomeStack.Local;
            if (stack != null && !stack.IsRiding && stack.Aimed != null && stack.CanClimbAimed && (!usable || AimedIsCloser(interactor, stack.Aimed, focused)))
                return ClickAction.Climb;

            return usable ? ClickAction.Interact : ClickAction.None;
        }

        // Gnome with a teammate and something usable both in the crosshair: the nearer one wins.
        private static bool AimedIsCloser(PlayerInteractor interactor, GnomeStack aimed, IInteractable focused)
        {
            if (focused is not Component component)
                return true;

            var eye = interactor.EyePosition;
            return (aimed.transform.position - eye).sqrMagnitude <= (component.transform.position - eye).sqrMagnitude;
        }
    }
}
