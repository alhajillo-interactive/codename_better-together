using BetterTogether.Bot.Logic;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.Player;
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
    /// Roles (Docs/plan-bots-ia.md): an ingredient lying free where a bot can walk to it waits a while for a human (<see cref="CarrierHandoff"/>);
    /// when nobody takes it a bot becomes the carrier and the humans its protectors. The carrier does not walk up to the spot while the
    /// camper stands by it (<see cref="ApproachGate"/>): it waits at a safe distance and asks another bot to distract him. After planting
    /// it walks away from the camper before going back to its business.
    /// </summary>
    public sealed partial class GnomeBotBrain
    {
        private const float TrapLookMin = 2f;   // Seconds between two looks for a trap to plant (min, max). Short: the bots go for
        private const float TrapLookMax = 5f;   // the mission's next step on their own (Bryan, 2026-12-17: "más proactivos").
        private const float TrapGiveUp = 40f;
        private const float TrapRetryAfterFail = 20f; // Seconds a bot that gave up waits before it looks for a trap again.
        private const float TrapSampleRadius = 3f; // How far below or beside a point the bot looks for ground to walk to (m).   // A trap run that lasts longer than this is dropped (stuck, blocked).

        // Which bot is on which trap (index = TrapKind), so two bots never fetch the same ingredient.
        private static readonly GnomeBotBrain[] TrapClaims = new GnomeBotBrain[3];

        private const float CarrierSafeRadius = 7f;    // The carrier waits while the camper is closer than this to the spot (m).
        private const float CarrierWaitDistance = 8f;  // How far from the spot it waits, on the side away from the camper (m).
        private const float BaitRequestInterval = 4f;  // Seconds between two requests for a bait.
        private const float RetreatSeconds = 5f;       // Seconds it walks away after planting.
        private const float ReachableHeight = 1.2f;
        private const float OntoOvershoot = 0.9f;     // How far past a point to step onto the bot aims (over the navigator's arrive radius).    // An ingredient higher than this over the walkable ground needs a tower.

        // Who should carry each trap's ingredient (index = TrapKind); shared by the bots of this master.
        // The humans get a short moment to take an ingredient first, then a bot goes for it.
        private const float HumanGrace = 4f;
        private static readonly CarrierHandoff[] Handoffs = { new() { HumanGraceSeconds = HumanGrace }, new() { HumanGraceSeconds = HumanGrace } };
        private static float _nextBaitRequest;

        // Fast play mode without a domain reload keeps statics: start every play session clean.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTrapStatics()
        {
            System.Array.Clear(TrapClaims, 0, TrapClaims.Length);
            for (var i = 0; i < Handoffs.Length; i++)
                Handoffs[i].Reset();
            _nextBaitRequest = 0f;
        }

        private Vector3 _retreatPoint;
        private float _retreatUntil = -1f;
        private int _trap = -1;
        private float _trapStart;
        private float _trapNextLook;
        private float _trapNextTry;
        private bool _trapHolding;
        private bool _trapCarrying; // The ingredient reached its hands on this run (the clock restarted then).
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

            // After planting: a few seconds away from the camper, then back to its business.
            if (_trap < 0 && now < _retreatUntil)
            {
                if (MoveNear(_retreatPoint, now, dt))
                    _retreatUntil = -1f;
                return true;
            }

            // The honey just reached his table: look at once (even a 2-5 s wait is a slice of his watch), unless a failed run put this bot
            // on its long pause.
            var honeyOut = repair.HoneyRoutine && repair.HoneyState == HoneyStage.OnTable;
            if (honeyOut && !_trapSawHoneyOut && _trap < 0 && TrapClaims[(int)TrapKind.Honey] == null && _trapNextLook - now <= TrapLookMax)
                _trapNextLook = Mathf.Min(_trapNextLook, now + (float)_rng.NextDouble());
            _trapSawHoneyOut = honeyOut;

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
            if (ingredient == null || repair.IsArmed(trap) || now - _trapStart > TrapGiveUp || !StillPossible(repair, trap)
                || !repair.IngredientFree(trap))
            {
                DropTrap(repair.IsArmed(trap) ? "armed" : now - _trapStart > TrapGiveUp ? "timeout"
                    : trap == TrapKind.Honey && repair.HoneyState == HoneyStage.Eaten ? "eaten"
                    : !repair.IngredientFree(trap) ? "put_away" : "window_closed");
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
                    var spotPoint = SpotFor(repair, trap) != null ? SpotFor(repair, trap).Position : _character.transform.position;
                    DropTrap("planted");
                    BeginRetreat(spotPoint, now);
                    return true;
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

                // The honey break: while the camper guards his jar from the chair (or stands by it), wait beside him, out of his fear
                // radius and out of the cone he looks along, for a lure (TickHoneyLure, or a human's throw). The wait does not count
                // against the run. Once there (and not hiding: hiding does not run this), the lurer may throw.
                if (trap == TrapKind.Honey && HoneyGuarded(repair, ingredient.transform.position))
                {
                    _trapStart = now;
                    if (MoveNear(HoneyWaitPoint(repair), now, dt, HoneyWaitArrive))
                        _honeyThiefReadyAt = now;
                    return true;
                }

                if (MoveNear(ingredient.transform.position, now, dt) && now >= _trapNextTry)
                {
                    _trapNextTry = now + VerbRetry;
                    _interactor.TryInteract(ingredient);
                }

                return true;
            }

            // In its hands now: the run's clock starts again for the walk to the engine (a late steal must not time out on the way).
            if (!_trapCarrying)
            {
                _trapCarrying = true;
                _trapStart = now;
            }

            // The honey before the engine is on the bench (Bryan, 2026-12-17): the jar goes to the gnomes' hiding place first, and waits
            // there for the engine (a later run takes it out again, PickTrap).
            if (trap == TrapKind.Honey
                && HoneyStash.CarryToHidingPlace(repair.HasHoneySafe, repair.WindowOpen(trap), repair.EngineReadyForHoney))
            {
                if (MoveNear(repair.HoneySafePoint, now, dt, HoneyStashArrive))
                    DropTrap("stashed"); // Puts the jar down right there.
                return true;
            }

            var spot = SpotFor(repair, trap);
            if (spot == null)
            {
                DropTrap("no_spot");
                return false;
            }

            // The camper by the spot: wait at a safe distance while somebody distracts him.
            if (!MayApproach(spot.Position, now))
            {
                // With the honey, and him working at the engine: standing ready there is what the lurer waits for (TickHoneyLure).
                if (MoveNear(WaitPoint(spot.Position), now, dt) && trap == TrapKind.Honey)
                    _honeyThiefReadyAt = now;
                return true;
            }

            // The cone is planted from the crate step behind the car (the spot's stand), the honey from the ground beside the engine.
            if (!(trap == TrapKind.Cone ? MoveOnto(spot.StandPosition, now, dt) : MoveNear(spot.Position, now, dt)))
                return true;

            // At the spot: wait for the window, then plant.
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

            // A bot only carries an ingredient that lies where it can walk or hop (the jar on the camper's side table or wherever it fell, the cone under its pine),
            // after the humans had their moment to take it.
            var anyHuman = AnyHumanGnome();
            for (var i = 0; i < Handoffs.Length; i++)
            {
                var trap = (TrapKind)i;
                var ingredient = repair.GetIngredient(trap);
                var available = ingredient != null && repair.IngredientFree(trap) && !repair.IsArmed(trap) && StillPossible(repair, trap)
                                && TrapClaims[i] == null
                                && (ingredient.IsHeld || Reachable(ingredient.transform.position));
                var verdict = Handoffs[i].Tick(now, available, available && HeldByHuman(ingredient), available && HeldByBot(ingredient), anyHuman);
                if (verdict == CarrierVerdict.WaitForHuman)
                    _trapNextLook = Mathf.Min(_trapNextLook, now + 1f); // Look again soon: the humans' moment is about to end.

                if (verdict == CarrierVerdict.BotTakes && TryClaim(repair, trap))
                {
                    Say(BotBark.Voy);
                    return true;
                }
            }

            return false;
        }

        // The ground right under the point is walkable and close below it (not up on a post or a roof).
        private bool Reachable(Vector3 point) =>
            _navigator.TrySample(point, ReachableHeight, out var ground) && point.y - ground.y <= ReachableHeight;

        private static bool HeldByHuman(Carryable item) => item.IsHeld && !HeldByBot(item);

        private static bool HeldByBot(Carryable item)
        {
            var holder = item.FirstHolder;
            return holder != null && holder.TryGetComponent<PlayerCharacter>(out var character) && character.IsBot;
        }

        private static bool AnyHumanGnome()
        {
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character != null && !character.IsBot && character.Role == PlayerRole.Gnome)
                    return true;
            }

            return false;
        }

        // The camper is unknown, or far from the spot, or kept busy by a bait: the carrier may go. Otherwise it asks for a bait.
        private bool MayApproach(Vector3 spot, float now)
        {
            var known = _team != null && _team.CamperKnown;
            var camperToSpot = known ? Flat(_team.LastKnownPosition - spot).magnitude : float.MaxValue;
            var coordinator = MatchManager.Instance != null ? MatchManager.Instance.BotCoordinator : null;
            var baiting = coordinator != null && coordinator.AnyBotDistracting();
            if (ApproachGate.MayApproach(known, camperToSpot, CarrierSafeRadius, baiting))
                return true;

            if (!baiting && coordinator != null && now >= _nextBaitRequest)
            {
                _nextBaitRequest = now + BaitRequestInterval;
                coordinator.RequestBait(_team.LastKnownPosition, spot);
            }

            return false;
        }

        private const float HoneyThiefMargin = 2f;     // The thief waits this far past his close fear radius (m), from his capsule...
        private const float HoneyWaitArrive = 1f;      // ...and stops within this of its point, so 1 m past the radius at worst.
        private const float HoneyThiefSide = 30f;      // ...and this far outside the cone he looks along (degrees), to his side.

        private Vector3 _honeyWait;
        private Vector3 _honeyWaitFor;
        private bool _honeyWaitSet;
        private float _honeyWaitSide = 1f;          // +1 / -1: which of his sides (from where he looks) the thief waits on.
        private float _honeyThiefReadyAt = -10f;    // Last tick it stood at its wait point.
        private bool _trapSawHoneyOut;

        /// <summary>Master: this bot claimed the honey and stands at its wait point right now (the lurer throws only then).</summary>
        private bool HoneyThiefReady(float now) => _trap == (int)TrapKind.Honey && now - _honeyThiefReadyAt < 0.5f;

        // Beside him: from his capsule (what the fear reads), rotated off where he looks by the facing cone plus a margin, past his close
        // radius; the side nearer to the bot first, the other if there is no ground there. Kept while he stays put.
        private Vector3 HoneyWaitPoint(CarRepair repair)
        {
            var camper = CampistaBot.Instance;
            var from = camper.transform.position;
            if (_honeyWaitSet && Flat(from - _honeyWaitFor).sqrMagnitude < 1f)
                return _honeyWait;

            var facing = Flat(camper.transform.forward);
            if (facing.sqrMagnitude < 0.01f)
                facing = Flat(repair.HoneyTablePoint - from);
            if (facing.sqrMagnitude < 0.01f)
                facing = Vector3.forward;
            facing.Normalize();
            var balance = BotBalance.Current;
            var distance = CloseFearRadius + HoneyThiefMargin;
            var angle = balance.facingThreatAngle + HoneyThiefSide;
            var mine = Flat(_character.transform.position - from);
            var first = Vector3.Cross(facing, mine).y >= 0f ? 1f : -1f;
            _honeyWaitFor = from;
            _honeyWaitSet = true;
            for (var k = 0; k < 2; k++)
            {
                var side = k == 0 ? first : -first;
                var point = from + Quaternion.Euler(0f, side * angle, 0f) * facing * distance;
                if (_navigator.TrySample(point, 2f, out var sampled))
                {
                    _honeyWaitSide = side;
                    return _honeyWait = sampled;
                }
            }

            _honeyWaitSide = first;
            return _honeyWait = from + Quaternion.Euler(0f, first * angle, 0f) * facing * distance;
        }

        // The camper bot guards the jar right now: seated by it, or standing near it. Standing, it is clear once he is past his own
        // guard radius and the bot can reach the jar without walking into his close fear radius (else it hides on the way).
        private static bool HoneyGuarded(CarRepair repair, Vector3 jar)
        {
            var camper = CampistaBot.Instance;
            if (camper == null || !camper.IsPresentable || !repair.HoneyBreakByBot || repair.HoneyState != HoneyStage.OnTable)
                return false;
            if (camper.Seated)
                return true;
            var clear = Mathf.Max(camper.HoneyGuardRadius + 1f, CloseFearRadius + 0.5f);
            return Flat(camper.transform.position - jar).sqrMagnitude < clear * clear;
        }

        // How close the camper scares a bot whichever way he looks (BotTeamSense.ThreatFor's close threat), for this match's difficulty.
        private static float CloseFearRadius => BotBalance.Current.closeThreatDistance * BotDifficulty.Current.fearDistanceMultiplier;

        private Vector3 WaitPoint(Vector3 spot)
        {
            var away = _team != null && _team.CamperKnown ? Flat(spot - _team.LastKnownPosition) : Flat(_character.transform.position - spot);
            if (away.sqrMagnitude < 0.01f)
                away = Vector3.forward;
            return spot + away.normalized * CarrierWaitDistance;
        }

        private void BeginRetreat(Vector3 spot, float now)
        {
            _retreatPoint = WaitPoint(spot);
            _retreatUntil = now + RetreatSeconds;
        }

        private bool TryClaim(CarRepair repair, TrapKind trap)
        {
            var i = (int)trap;
            var ingredient = repair.GetIngredient(trap);
            if (TrapClaims[i] != null || ingredient == null || ingredient.IsHeld || !repair.IngredientFree(trap) || repair.IsArmed(trap)
                || !StillPossible(repair, trap))
                return false;

            TrapClaims[i] = this;
            _trap = i;
            _trapHolding = false;
            return true;
        }

        // The window is open now; or, for the honey, it is worth taking: off his table to the hiding place, or out of the hiding place
        // once the engine is on the bench (also while he works at it: the carrier waits and the others lure him away).
        private static bool StillPossible(CarRepair repair, TrapKind trap) =>
            trap == TrapKind.Honey
                ? HoneyStash.WorthTaking(repair.WindowOpen(trap), repair.HoneyActOn && repair.HoneyRoutine, repair.HoneyStashed,
                    repair.EngineReadyForHoney)
                : repair.WindowOpen(trap);

        private const float HoneyStashArrive = 0.7f; // How close to the hiding place's point the carrier puts the jar down (m).

        private static RepairSpot SpotFor(CarRepair repair, TrapKind trap) => trap == TrapKind.Honey ? repair.EngineSpot : repair.Exhaust;

        // Walks towards a point; true once close enough to act on it (within <paramref name="arrive"/> m; 1.6 m reaches an item).
        private bool MoveNear(Vector3 point, float now, float dt, float arrive = 1.6f)
        {
            var offset = point - _character.transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude <= arrive * arrive)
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

        // Walks onto a point (the top of the crate step): true once standing on it, at its height.
        private bool MoveOnto(Vector3 point, float now, float dt)
        {
            var offset = point - _character.transform.position;
            var dy = offset.y;
            offset.y = 0f;
            if (offset.sqrMagnitude <= 0.45f * 0.45f && Mathf.Abs(dy) <= 0.3f)
            {
                _navigator.Stop();
                _navigator.ZeroIntent();
                return true;
            }

            // The navigator counts as arrived within its arrive radius (flat), which is beside the step: it aims past the point, so it
            // keeps walking (and hops) until it stands on top.
            var aim = point;
            if (offset.sqrMagnitude > 0.0001f)
                aim += offset.normalized * OntoOvershoot;

            _navigator.SetDestination(aim, false);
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
            _trapCarrying = false;
            _honeyWaitSet = false;
            _honeyThiefReadyAt = -10f;
        }
    }
}
