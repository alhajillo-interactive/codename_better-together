using BetterTogether.Repair;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// The horn prank (a false alarm, once per match): while the camper is busy away from the car, one free bot sneaks to the driver's
    /// door, holds the interact key there empty-handed (the same verb and mirror predicate as a human, <see cref="CarRepair.CanAct"/>)
    /// and runs off. Only from the base behaviour, like the traps. Master-local, nothing networked: the honk itself is the car's
    /// replicated state. Late joiner: nothing to replay. New master: its bots look again (the horn stays used if it was). A bot that
    /// leaves frees the claim (the claimant is checked every look). No allocation per tick.
    /// </summary>
    public sealed partial class GnomeBotBrain
    {
        private const float HornDelayMin = 8f;      // Seconds the camper must be busy before a bot goes for the horn (min, max).
        private const float HornDelayMax = 20f;
        private const float HornCamperFar = 9f;     // The camper must be at least this far from the door (m).
        private const float HornGiveUp = 30f;       // A horn run that lasts longer than this is dropped.

        // The one bot on the horn, and when the camper's busy spell is long enough for it.
        private static GnomeBotBrain _hornClaim;
        private static float _hornReadyAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetHornStatics()
        {
            _hornClaim = null;
            _hornReadyAt = -1f;
        }

        private float _hornStart;
        private bool _hornHolding;

        /// <summary>From the base behaviour: runs this bot's horn prank. True when it moved the bot this tick.</summary>
        private bool TickHorn(float now, float dt)
        {
            var repair = CarRepair.Current;
            var door = repair != null && repair.IsReady ? repair.Door : null;
            if (door == null || _interactor == null || repair.HornUsed || repair.Step < RepairStep.Repair || repair.Step >= RepairStep.Gone || _trap >= 0)
            {
                DropHorn();
                if (repair == null || repair.Step < RepairStep.Repair)
                    _hornReadyAt = -1f;
                return false;
            }

            if (_hornClaim != this)
            {
                // Another bot on it (unless it was pulled away by an order or a fight long ago).
                if (_hornClaim != null && _hornClaim._character != null && now - _hornClaim._hornStart <= HornGiveUp)
                    return false;

                // The camper busy far from the car for a while: one bot takes the prank.
                if (!CamperFarFrom(door.Position))
                    return false;
                if (_hornReadyAt < 0f)
                    _hornReadyAt = now + Random.Range(HornDelayMin, HornDelayMax);
                if (now < _hornReadyAt)
                    return false;

                _hornClaim = this;
                _hornStart = now;
                _hornHolding = false;
                Say(BotBark.Jeje);
            }

            if (now - _hornStart > HornGiveUp)
            {
                DropHorn();
                return false;
            }

            if (_hornHolding)
            {
                _navigator.ZeroIntent();
                if (_interactor.BotHoldTick(dt))
                    return true;

                _hornHolding = false;
                if (_interactor.BotHoldJustCompleted && repair.HornUsed)
                {
                    DropHorn();
                    BeginRetreat(door.Position, now);
                }

                return true;
            }

            if (_interactor.Carried != null)
            {
                _interactor.TryRelease();
                return true;
            }

            if (!MoveNear(door.Position, now, dt))
                return true;

            _navigator.Face(Yaw(door.Position), dt);
            if (now >= _trapNextTry)
            {
                _trapNextTry = now + VerbRetry;
                _hornHolding = _interactor.BotHold(door, door);
            }

            return true;
        }

        private bool CamperFarFrom(Vector3 point)
        {
            if (_team == null || !_team.CamperKnown)
                return true;
            return Flat(_team.LastKnownPosition - point).sqrMagnitude >= HornCamperFar * HornCamperFar;
        }

        private void DropHorn()
        {
            if (_hornClaim != this)
                return;

            _hornClaim = null;
            if (_hornHolding && _interactor != null)
                _interactor.CancelBotHold();
            _hornHolding = false;
        }
    }
}
