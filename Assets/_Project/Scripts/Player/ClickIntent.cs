using BetterTogether.Combat;
using BetterTogether.Gaze;
using BetterTogether.Environment;
using BetterTogether.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.Player
{
    /// <summary>What a click does right now (Docs/diseno-partida.md §9).</summary>
    public enum ClickAction : byte
    {
        None,
        /// <summary>Camper: kick (CamperKick).</summary>
        Kick,
        /// <summary>Camper with the camera raised: take the photo (CamperGaze).</summary>
        Shutter,
        /// <summary>Use the focused interactable; a hold target keeps the click held (PlayerInteractor).</summary>
        Interact,
        /// <summary>Use what is in the hands: place it in its spot or drop it (PlayerInteractor).</summary>
        UseCarried,
        /// <summary>Camper carrying a gnome, no cage in the crosshair: put it down (GnomeCarrier).</summary>
        DropGnome,
        /// <summary>Gnome: climb on the aimed gnome (GnomeStack).</summary>
        Climb,
        /// <summary>Petrified gnome: the stone minigame (Petrifiable).</summary>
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
    }

    /// <summary>
    /// Single local arbiter of the two clicks (reduced controls, Docs/diseno-partida.md §9): Primary (left) and Secondary (right)
    /// do different things depending on the local player's state and aim, and every component that reacts to a click asks here
    /// instead of reading the button, so two components never answer the same click and the crosshair prompt (which reads
    /// <see cref="Primary"/> / <see cref="Secondary"/>) always says what the click will do.
    /// The decision is taken once per frame and latched on the press: a hold (a repair step, the camera) keeps its action until
    /// the button is released, even if the aim or the state changes meanwhile (a gnome walking into kick range does not cancel a hold).
    /// Local input only: nothing networked is read before Spawned (every accessor used is guarded by its component) and nothing is
    /// written; each consumer keeps its own authority path (RPC to StateAuthority with its mirror predicate).
    /// </summary>
    public static class ClickIntent
    {
        private static InputAction _primary;
        private static InputAction _secondary;
        private static int _frame = -1;

        private static ClickAction _primaryNow;
        private static ClickAction _secondaryNow;
        private static ClickAction _primaryLatch;
        private static ClickAction _secondaryLatch;
        private static bool _primaryDown;
        private static bool _secondaryDown;
        private static bool _primaryHeld;
        private static bool _secondaryHeld;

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

        /// <summary>The left button went down this frame and the press was given to <paramref name="action"/>.</summary>
        public static bool PrimaryPressed(ClickAction action)
        {
            Refresh();
            return _primaryDown && _primaryLatch == action;
        }

        /// <summary>The left button is held and its press was given to <paramref name="action"/>.</summary>
        public static bool PrimaryHeld(ClickAction action)
        {
            Refresh();
            return _primaryHeld && _primaryLatch == action;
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
            _frame = -1;
            _primaryLatch = ClickAction.None;
            _secondaryLatch = ClickAction.None;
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
            }

            var free = Cursor.lockState != CursorLockMode.Locked || FirstPersonCamera.IsTyping;
            var interactor = PlayerInteractor.Local;

            // Secondary first: the camera held decides what the left click is.
            _secondaryNow = free || interactor == null ? ClickAction.None : ResolveSecondary(interactor);
            Latch(_secondary, _secondaryNow, ref _secondaryLatch, out _secondaryDown, out _secondaryHeld);

            _primaryNow = free || interactor == null ? ClickAction.None : ResolvePrimary(interactor);
            Latch(_primary, _primaryNow, ref _primaryLatch, out _primaryDown, out _primaryHeld);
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
                // Carrying (an item or a gnome) there is no camera; throwing them is a later task.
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

            var assist = GnomeAssist.Local;
            if (interactor.CarriedOrPredicted == null && assist != null
                && (assist.PullTarget != null || assist.PullRequestTarget != null || assist.BoostTarget != null))
                return ClickAction.Assist;

            return ClickAction.None;
        }

        private static ClickAction ResolvePrimary(PlayerInteractor interactor)
        {
            if (interactor.Role == PlayerRole.Camper)
                return ResolveCamperPrimary(interactor);

            if (Petrifiable.Local is { IsStone: true })
                return ClickAction.Minigame;

            if (OutOfAction(interactor))
                return ClickAction.None;

            var focused = interactor.Focused;
            var usable = focused != null && focused.CanInteract(interactor);
            // Gathering at the exit takes priority over climbing a teammate in the same small area.
            if (focused is BurrowDoor)
                return usable ? ClickAction.Interact : ClickAction.None;
            var carried = interactor.CarriedOrPredicted;
            if (carried != null)
            {
                // A grab the authority has not confirmed yet does nothing (PlayerInteractor ignores the click until then).
                if (interactor.Carried == null)
                    return ClickAction.None;

                var stackRiding = GnomeStack.Local != null && GnomeStack.Local.IsRiding;
                return usable && !stackRiding ? ClickAction.Interact : ClickAction.UseCarried;
            }

            var stack = GnomeStack.Local;
            if (stack != null && !stack.IsRiding && stack.Aimed != null && stack.CanClimbAimed && (!usable || AimedIsCloser(interactor, stack.Aimed, focused)))
                return ClickAction.Climb;

            return usable ? ClickAction.Interact : ClickAction.None;
        }

        private static ClickAction ResolveCamperPrimary(PlayerInteractor interactor)
        {
            if (OutOfAction(interactor))
                return ClickAction.None;

            if (_secondaryHeld && _secondaryLatch == ClickAction.Camera)
                return ClickAction.Shutter;

            var focused = interactor.Focused;
            var usable = focused != null && focused.CanInteract(interactor);
            if (GnomeCarrier.Local is { IsCarrying: true })
                return usable ? ClickAction.Interact : ClickAction.DropGnome;

            var carried = interactor.CarriedOrPredicted;
            if (carried != null)
                return interactor.Carried == null ? ClickAction.None : usable ? ClickAction.Interact : ClickAction.UseCarried;

            // A petrified or stunned gnome in the crosshair is caught, not kicked.
            if (usable && focused is GnomeCapture)
                return ClickAction.Interact;

            var kick = CamperKick.Local;
            if (kick != null && kick.HasTargetInRange)
                return ClickAction.Kick;

            return usable ? ClickAction.Interact : ClickAction.Kick;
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
