using BetterTogether.Interaction;
using BetterTogether.Repair;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// The bots plant the gnomes' traps on the camper's car (Docs/diseno-partida.md §6, phase 5): a free bot takes the ingredient of a
    /// trap whose window is open (or about to open; today only the thistle, see PickTrap), walks it to the trap's spot and holds the interact key there, through the same
    /// verbs and the same mirror predicate as a human (<see cref="PlayerInteractor.TryInteract"/>, <see cref="PlayerInteractor.BotHold"/>,
    /// <see cref="CarRepair.CanAct"/>). Only from the base behaviour: a threat, a rescue, an order or a job always go first. The pine cone
    /// needs a tower at the exhaust, which the bots do not build yet: they leave it to the humans. Master-local, nothing networked:
    /// a new master's bots simply look again. No allocation per tick.
    /// </summary>
    public sealed partial class GnomeBotBrain
    {
        private const float TrapLookMin = 6f;   // Seconds between two looks for a trap to plant (min, max).
        private const float TrapLookMax = 14f;
        private const float TrapGiveUp = 40f;
        private const float TrapRetryAfterFail = 60f; // Seconds a bot that gave up waits before it looks for a trap again.
        private const float TrapSampleRadius = 3f; // How far below or beside a point the bot looks for ground to walk to (m).   // A trap run that lasts longer than this is dropped (stuck, blocked).

        // Which bot is on which trap (index = TrapKind), so two bots never fetch the same ingredient.
        private static readonly GnomeBotBrain[] TrapClaims = new GnomeBotBrain[3];

        private int _trap = -1;
        private float _trapStart;
        private float _trapNextLook;
        private float _trapNextTry;
        private bool _trapHolding;
        // Why the last trap run ended (debug overlay and tests; constant strings, no allocation).
        private string _trapEnd = "";

        /// <summary>Why this bot's last trap run ended ("" while none ended yet).</summary>
        public string TrapEnd => _trapEnd;

        /// <summary>
        /// From the base behaviour (Wander, Escort) only: runs the bot's trap. Returns true when it moved the bot this tick.
        /// </summary>
        private bool TickTrap(float now, float dt)
        {
            var repair = CarRepair.Current;
            if (repair == null || !repair.IsReady || _interactor == null || repair.Step == RepairStep.Gone)
            {
                DropTrap("no_repair");
                return false;
            }

            if (_trap < 0)
            {
                if (now < _trapNextLook)
                    return false;

                _trapNextLook = now + Random.Range(TrapLookMin, TrapLookMax);
                if (!PickTrap(repair, now))
                    return false;

                _trapStart = now;
            }

            var trap = (TrapKind)_trap;
            var ingredient = repair.GetIngredient(trap);
            if (ingredient == null || repair.IsArmed(trap) || now - _trapStart > TrapGiveUp || !StillPossible(repair, trap))
            {
                DropTrap(repair.IsArmed(trap) ? "armed" : now - _trapStart > TrapGiveUp ? "timeout" : "window_closed");
                return false;
            }

            // A hold in progress at the spot: keep holding (the authority validates at the end).
            if (_trapHolding)
            {
                _navigator.ZeroIntent();
                if (_interactor.BotHoldTick(dt))
                    return true;

                _trapHolding = false;
                if (_interactor.BotHoldJustCompleted && repair.IsArmed(trap))
                {
                    DropTrap("planted");
                    return false;
                }

                return true;
            }

            if (_interactor.Carried != ingredient)
            {
                // Someone else carries it (a human): leave it to them.
                if (ingredient.IsHeld)
                {
                    DropTrap("taken_by_other");
                    return false;
                }

                if (_interactor.Carried != null)
                {
                    _interactor.TryRelease();
                    return true;
                }

                if (MoveNear(ingredient.transform.position, now, dt) && now >= _trapNextTry)
                {
                    _trapNextTry = now + VerbRetry;
                    _interactor.TryInteract(ingredient);
                }

                return true;
            }

            var spot = SpotFor(repair, trap);
            if (spot == null)
            {
                DropTrap("no_spot");
                return false;
            }

            // A tyre is reached from the ground beside it (the pump's resting point), never from its centre on the car.
            var approach = spot.Kind == RepairSpotKind.Tyre ? repair.GetPinPoint(spot.Index).position : spot.Position;
            if (!MoveNear(approach, now, dt))
                return true;

            // At the spot: wait for the window (the thistle waits for the engine to start), then plant.
            _navigator.Face(Yaw(spot.Position), dt);
            if (repair.WindowOpen(trap) && now >= _trapNextTry)
            {
                _trapNextTry = now + VerbRetry;
                _trapHolding = _interactor.BotHold(spot, spot);
            }

            return true;
        }

        // A trap whose window is open, or opens later in this repair, with a free ingredient and no other bot on it.
        private bool PickTrap(CarRepair repair, float now)
        {
            for (var i = 0; i < TrapClaims.Length; i++)
            {
                var claimant = TrapClaims[i];
                if (claimant == null)
                    continue;

                if (claimant._trap != i || claimant._character == null)
                    TrapClaims[i] = null;
                else if (now - claimant._trapStart > TrapGiveUp)
                    claimant.DropTrap("stale"); // Stranded (on a parasol, in a fight): the trap goes to another bot.
            }

            // Only the thistle: the honey jar (up on its post) and the exhaust (up on the snorkel) need a tower, which the bots do not
            // build for a trap yet. Those two are the humans' (tested 2026-12-14: a bot by the hive could not reach the jar).
            return TryClaim(repair, TrapKind.Thistle);
        }

        private bool TryClaim(CarRepair repair, TrapKind trap)
        {
            var i = (int)trap;
            var ingredient = repair.GetIngredient(trap);
            if (TrapClaims[i] != null || ingredient == null || ingredient.IsHeld || repair.IsArmed(trap) || !StillPossible(repair, trap))
                return false;

            TrapClaims[i] = this;
            _trap = i;
            _trapHolding = false;
            return true;
        }

        // The window is open now or will open later in this repair (the thistle's opens when the engine is back in).
        private static bool StillPossible(CarRepair repair, TrapKind trap) => trap switch
        {
            TrapKind.Honey => repair.WindowOpen(TrapKind.Honey),
            TrapKind.Thistle => !repair.IsArmed(TrapKind.Thistle) && repair.Step >= RepairStep.Oil,
            _ => false,
        };

        private RepairSpot SpotFor(CarRepair repair, TrapKind trap)
        {
            if (trap == TrapKind.Honey)
                return repair.EngineSpot;

            // The thistle goes under the nearest tyre that is not burst.
            RepairSpot best = null;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < CarRepair.TyreCount; i++)
            {
                if (i == repair.FlatTyreIndex)
                    continue;

                var tyre = repair.GetTyre(i);
                var distance = (tyre.Position - _character.transform.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = tyre;
                }
            }

            return best;
        }

        // Walks towards a point; true once close enough to act on it.
        private bool MoveNear(Vector3 point, float now, float dt)
        {
            var offset = point - _character.transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude <= 1.6f * 1.6f)
            {
                _navigator.Stop();
                _navigator.ZeroIntent();
                return true;
            }

            // A route that gives up (a gnome in the way, a corner) is simply asked again: the run's own time limit ends a stuck one.
            // Walk to the ground beside the target, at the bot's own level: an item up on a post has no NavMesh under it, and a tyre's
            // point would snap onto the car's roof, which needs a tower.
            var level = new Vector3(point.x, _character.transform.position.y, point.z);
            if (_navigator.TrySample(level, TrapSampleRadius, out var ground))
                point = ground;

            _navigator.SetDestination(point, false);
            if (_navigator.Tick(now, dt) is BotNavigator.Status.Unreachable or BotNavigator.Status.GaveUp)
                _navigator.Stop();

            return false;
        }

        private float Yaw(Vector3 point)
        {
            var offset = point - _character.transform.position;
            return Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
        }

        // Ends the bot's trap run: frees the claim, stops a hold, puts down an ingredient it still carries.
        private void DropTrap(string reason)
        {
            if (_trap < 0)
                return;

            _trapEnd = reason;
            // A bot that could not finish steps back for a while, so another one gets the trap.
            if (reason == "timeout" || reason == "stale")
                _trapNextLook = _nowSeen + TrapRetryAfterFail;

            if (TrapClaims[_trap] == this)
                TrapClaims[_trap] = null;

            if (_trapHolding && _interactor != null)
                _interactor.CancelBotHold();

            var repair = CarRepair.Current;
            var ingredient = repair != null ? repair.GetIngredient((TrapKind)_trap) : null;
            if (_interactor != null && ingredient != null && _interactor.Carried == ingredient)
                _interactor.TryRelease();

            _trap = -1;
            _trapHolding = false;
        }
    }
}
