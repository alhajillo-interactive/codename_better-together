using BetterTogether.Diagnostics;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Match
{
    /// <summary>
    /// Tutorial of the mushroom house (scene AlturasTutorial, <see cref="TutorialBurrow"/>): when the countdown ends the match is Playing
    /// but its clock is held while any gnome is still inside the house, up to the marker's limit, and the camper waits where he is
    /// (<see cref="HoldsMovement"/>). With no marker in the scene the clock starts at once, as before.
    /// Authority: the master decides (all gnomes out, or the limit) and writes the replicated <see cref="TutorialHold"/>; every peer reads
    /// it, so the camper's own client freezes him from the same bool (CLAUDE.md rule 4: a decision of another peer needs a replicated
    /// flag). Late joiner: reads the bool and the timer. New master: keeps checking from the replicated state. A gnome who leaves no
    /// longer counts; with no gnome at all the hold ends at once.
    /// </summary>
    public partial class MatchManager
    {
        [Networked] private NetworkBool TutorialHold { get; set; }
        [Networked] private TickTimer TutorialTimer { get; set; }

        /// <summary>True while the match is Playing and its clock waits for the gnomes to get out of the house (every peer).</summary>
        public bool TutorialHeld => _isSpawned && CurrentPhase == MatchPhase.Playing && TutorialHold;

        /// <summary>Seconds before the clock starts anyway, while <see cref="TutorialHeld"/>; otherwise 0.</summary>
        public float TutorialTimeRemaining => TutorialHeld ? TutorialTimer.RemainingTime(Runner) ?? 0f : 0f;

        /// <summary>True when <paramref name="character"/> must stay still: the camper waits outside (<see cref="CamperWaits"/>).</summary>
        public static bool HoldsMovement(PlayerCharacter character) =>
            character != null && character.Role == PlayerRole.Camper && CamperWaits;

        /// <summary>
        /// Every peer: true while the camper (person or bot) may act, i.e. the match plays, the tutorial does not hold him and, in a level
        /// with a burrow door, the gnomes opened it. Read from replicated state only (the phase, the tutorial hold, the slot's bool).
        /// </summary>
        public static bool CamperMayAct
        {
            get
            {
                var match = Instance;
                var door = BetterTogether.Environment.BurrowKeySlot.Current;
                return match != null && BetterTogether.Bot.Logic.CamperRoutineGate.CanWork(match.Phase == MatchPhase.Playing, match.TutorialHeld,
                    door != null, door != null && door.IsOpen);
            }
        }

        /// <summary>
        /// Every peer: true while the match plays but the camper still waits, shut out until the gnomes open the burrow's door (or the
        /// tutorial lets them out). He stands still, can't use, kick or raise the camera, and the bot camper does nothing.
        /// </summary>
        public static bool CamperWaits
        {
            get
            {
                var match = Instance;
                var door = BetterTogether.Environment.BurrowKeySlot.Current;
                return match != null && BetterTogether.Bot.Logic.CamperRoutineGate.Waits(match.Phase == MatchPhase.Playing, match.TutorialHeld,
                    door != null, door != null && door.IsOpen);
            }
        }

        // Authority, at the end of the countdown.
        private void StartMatchClock()
        {
            // The car repair has no clock to save: the camper starts repairing at once while the gnomes practise if they want.
            var burrow = BetterTogether.Repair.CarRepair.Current != null ? null : TutorialBurrow.Current;
            if (burrow != null && AnyGnomeInside(burrow))
            {
                TutorialHold = true;
                TutorialTimer = TickTimer.CreateFromSeconds(Runner, burrow.MaxHoldSeconds);
                MatchTimer = default;
                if (Telemetry.Enabled) Telemetry.Begin("tutorial_start").Float("limit", burrow.MaxHoldSeconds).Send();
                return;
            }

            ClearTutorialHold();
            MatchTimer = TickTimer.CreateFromSeconds(Runner, _matchDuration);
        }

        // Authority, every Playing tick: true while the clock is still held.
        private bool UpdateTutorialHold()
        {
            if (!TutorialHold)
                return false;

            var burrow = TutorialBurrow.Current;
            var expired = TutorialTimer.Expired(Runner);
            if (burrow != null && !expired && AnyGnomeInside(burrow))
                return true;

            if (Telemetry.Enabled) Telemetry.Begin("tutorial_end").Str("cause", expired ? "limit" : "all_out").Send();
            ClearTutorialHold();
            MatchTimer = TickTimer.CreateFromSeconds(Runner, _matchDuration);
            return false;
        }

        private void ClearTutorialHold()
        {
            TutorialHold = false;
            TutorialTimer = default;
        }

        private static bool AnyGnomeInside(TutorialBurrow burrow)
        {
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character != null && character.Role == PlayerRole.Gnome && burrow.IsInside(character.transform.position))
                    return true;
            }

            return false;
        }
    }
}
