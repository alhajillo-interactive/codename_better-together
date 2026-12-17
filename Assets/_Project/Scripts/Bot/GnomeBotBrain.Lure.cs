using BetterTogether.Interaction;
using BetterTogether.Repair;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// The honey break for the bots (Bryan, 2026-12-17): while the camper bot sits by his honey, one gnome bot gets him off his chair by
    /// throwing something at him (a hit startles him, he looks for who threw it), and the bot that claimed the honey waits beside him,
    /// out of his fear (GnomeBotBrain.Trap), until he is up and clear of it. The thrower fetches an item and walks to a point behind his
    /// chair, on the side away from the thief, then throws only once the thief stands ready; after that it simply runs (its own fear
    /// takes over once he comes). With nothing loose to throw within reach (a scene without the throwables), the lurer is the bait
    /// instead: once the thief stands ready it taunts him and walks into his view, on the side away from the thief, so he gets up to chase
    /// it (its own fear takes over as soon as it is in front of him). Master-local, nothing networked; the item scan, the throwing point
    /// and the bait point are worked out once per lure, nothing allocates per tick.
    /// The same lure runs at the engine (Bryan, 2026-12-17): with the honey stolen and the camper working at the bench, the bot carrying
    /// the honey waits at a safe distance (GnomeBotBrain.Trap) and the lurer throws or baits him away from the engine, so the honey
    /// can go on it while he is off.
    /// The first mission ("Hazlo enojar", Bryan 2026-12-17) uses the same thrower: while it is on, one bot fetches a loose item and
    /// throws it at the camper bot from outside his fear, with no thief to wait for. A human gnome may still score it first.
    /// </summary>
    public sealed partial class GnomeBotBrain
    {
        private const float LureItemSearch = 14f;      // How far the thrower looks for a loose item to throw (m).
        private const float FirstHitItemSearch = 30f;  // ...for the first mission, which has nobody waiting on it: farther.
        private const float LureGiveUp = 25f;          // A lure that has not thrown by then ends (seconds).
        private const float LureCooldown = 8f;         // Seconds before the same bot lures again after giving up.
        private const float LureRetry = 4f;            // ...or after a throw (a miss leaves him seated: try again soon).
        private const float LureThrowMin = 5f;         // From where it throws (m from his capsule): past his close fear, within a throw.
        private const float LureThrowMax = 9.7f;
        private const float LureFearMargin = 1.3f;     // The throwing point is this far past his close fear radius...
        private const float LureArrive = 1f;           // ...and the bot stops within this of it (so never inside the radius).
        private const float LureStaleSeconds = 2f;     // A lurer that stopped ticking (hiding, caught) frees the role after this.
        private const float LureAimHeight = 0.6f;      // Aim over his feet (m): the chest of the seated body on a chair 0.4 m high.
        private const float LureBaitSide = 15f;        // The bait walks in this many degrees off where he looks, away from the thief.

        private static GnomeBotBrain _honeyLurer;
        private static float _honeyLurerTick;
        private static bool _lureNoGroundLogged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLureStatics()
        {
            _honeyLurer = null;
            _honeyLurerTick = 0f;
            _lureNoGroundLogged = false;
        }

        private Carryable _lureItem;
        private float _lureStart;
        private float _lureNextTry;
        private float _lureCooldownUntil;
        private Vector3 _lureFrom;
        private Vector3 _lureFromFor;
        private bool _lureFromSet;
        private float _lureFromSide;
        private bool _lureBait;
        private bool _lureSaid;
        private Vector3 _lureBaitPoint;
        private Vector3 _lureBaitFor;
        private bool _lureBaitSet;
        private bool _lureFirstHit; // This lure is the first mission's throw (no thief, no bait).

        private bool IsHoneyLurer => ReferenceEquals(_honeyLurer, this);

        // Someone else holds the role and still ticks it. A lurer from an old session (its character gone, or a clock from before this
        // session's restarted simulation time) does not count.
        private static bool LurerBusy(float now) =>
            _honeyLurer != null && _honeyLurer._character != null && now >= _honeyLurerTick && now - _honeyLurerTick < LureStaleSeconds;

        /// <summary>From the base behaviour, before the trap run: lures the seated camper off his honey. True when it moved the bot.</summary>
        private bool TickHoneyLure(float now, float dt)
        {
            var repair = CarRepair.Current;
            var camper = CampistaBot.Instance;
            var wanted = _trap < 0 && repair != null && repair.IsReady && HoneyNeedsLure(repair, camper);
            // Only for a bot that claimed the honey (a human gnome never claims: a human steals on their own and lures on their own).
            var thief = wanted ? TrapClaims[(int)TrapKind.Honey] : null;
            if (thief == this)
                thief = null;
            var firstHit = _trap < 0 && repair != null && repair.IsReady && FirstHitWanted(repair, camper);
            if (!IsHoneyLurer)
            {
                if (thief == null && !firstHit || now < _lureCooldownUntil || _interactor == null || LurerBusy(now))
                    return false;

                // Nothing to throw: be the bait instead (only for the honey: a bait scores no hit).
                var item = NearestThrowable(camper, thief == null ? FirstHitItemSearch : LureItemSearch);
                if (thief == null && item == null)
                {
                    _lureCooldownUntil = now + LureCooldown;
                    return false;
                }

                _lureItem = item;
                _lureBait = _lureItem == null;
                _lureFirstHit = thief == null;
                if (_lureFirstHit)
                    Say(BotBark.Voy);
                _honeyLurer = this;
                _lureStart = now;
                _lureNextTry = 0f;
                _lureFromSet = false;
                _lureBaitSet = false;
                _lureSaid = false;
            }

            _honeyLurerTick = now;
            if ((_lureFirstHit ? !firstHit : thief == null) || now - _lureStart > LureGiveUp
                || !_lureBait && (_lureItem == null || (!_lureItem.IsHeldBy(_interactor) && _lureItem.IsHeld) || _lureItem.IsPinned))
            {
                EndLure(now, LureCooldown);
                return false;
            }

            if (_lureBait)
                return TickLureBait(repair, camper, thief, now, dt);

            // Fetch the item first.
            if (_interactor.Carried != _lureItem)
            {
                if (_interactor.Carried != null)
                {
                    _interactor.TryRelease();
                    return true;
                }

                if (MoveNear(_lureItem.transform.position, now, dt) && now >= _lureNextTry)
                {
                    _lureNextTry = now + VerbRetry;
                    _interactor.TryInteract(_lureItem);
                }

                return true;
            }

            // Then to the throwing point behind his chair, and hold there until the thief stands ready (the first hit waits for nobody).
            if (!MoveNear(LureThrowPoint(repair, camper, thief != null ? thief._honeyWaitSide : 1f), now, dt, LureArrive))
                return true;

            var target = camper.PresentedPosition + Vector3.up * LureAimHeight;
            _navigator.Stop();
            _navigator.ZeroIntent();
            _navigator.Face(YawOf(Flat(target - _lureItem.transform.position)), dt);
            if (thief != null && !thief.HoneyThiefReady(now) || now < _lureNextTry || !_lureItem.CanThrow(_interactor))
                return true;

            _lureNextTry = now + VerbRetry;
            _lureItem.BotRequestThrow(_interactor, ThrowDirection(_lureItem, target));
            // The human gnomes near it see what the bots are up to (the bubble shows only within sight).
            Say(BotBark.Burla);
            EndLure(now, LureRetry);
            return true;
        }

        // The bait: behind his chair (out of his view) until the thief stands ready, then a taunt and into his view, away from the thief.
        // Seen there he gets up to chase it; the base behaviour's fear then makes it run, and the lure ends once he is off his chair.
        private bool TickLureBait(CarRepair repair, CampistaBot camper, GnomeBotBrain thief, float now, float dt)
        {
            if (!thief.HoneyThiefReady(now))
            {
                MoveNear(LureThrowPoint(repair, camper, thief._honeyWaitSide), now, dt, LureArrive);
                return true;
            }

            if (!_lureSaid)
            {
                _lureSaid = true;
                Say(BotBark.Burla);
            }

            if (!MoveNear(LureBaitPoint(repair, camper, thief), now, dt, LureArrive))
                return true;

            // In place and still not chased: face him and wait there for him to see it.
            _navigator.Stop();
            _navigator.ZeroIntent();
            _navigator.Face(YawOf(Flat(camper.PresentedPosition - _character.transform.position)), dt);
            return true;
        }

        // In front of him (from his capsule, where he looks), turned a little to the side away from the thief, at the throwing distance:
        // inside his view, past his close fear radius. The side first, straight ahead if there is no ground there. Kept while he stays put.
        private Vector3 LureBaitPoint(CarRepair repair, CampistaBot camper, GnomeBotBrain thief)
        {
            var from = camper.transform.position;
            if (_lureBaitSet && Flat(from - _lureBaitFor).sqrMagnitude < 1f)
                return _lureBaitPoint;

            var facing = Flat(camper.transform.forward);
            if (facing.sqrMagnitude < 0.01f)
                facing = Flat(LureAnchor(repair, camper) - from);
            facing = facing.sqrMagnitude > 0.0001f ? facing.normalized : Vector3.forward;
            var distance = Mathf.Clamp(CloseFearRadius + LureFearMargin, LureThrowMin, LureThrowMax);
            _lureBaitFor = from;
            _lureBaitSet = true;
            for (var k = 0; k < 2; k++)
            {
                var degrees = k == 0 ? -LureBaitSide * thief._honeyWaitSide : 0f;
                var point = from + Quaternion.Euler(0f, degrees, 0f) * facing * distance;
                if (_navigator.TrySample(point, 1.5f, out var sampled))
                    return _lureBaitPoint = sampled;
            }

            return _lureBaitPoint = from + facing * distance;
        }

        // The honey act needs a lure: on his table, the camper bot guarding it from his chair; or, with the honey stolen, him working at
        // the engine (the honey cannot go on it while he is there, CampistaBot.EngineWork).
        private static bool HoneyNeedsLure(CarRepair repair, CampistaBot camper) =>
            camper != null && camper.IsPresentable && repair.HoneyActOn
            && (repair.HoneyBreakByBot && repair.HoneyState == HoneyStage.OnTable && camper.HoneyGuarding && camper.Seated
                || camper.WorkingOnEngine && repair.Step == RepairStep.Repair);

        // The first mission: nobody hit the camper bot with a throw yet, and he is out and about (not hidden in his act's cinematic).
        private static bool FirstHitWanted(CarRepair repair, CampistaBot camper) =>
            camper != null && camper.IsPresentable && repair.FirstHitMissionOn;

        // What he guards right now: the engine on the bench while he works at it, else his honey's table.
        private static Vector3 LureAnchor(CarRepair repair, CampistaBot camper) =>
            camper.WorkingOnEngine && repair.Bench != null ? repair.Bench.Position : repair.HoneyTablePoint;

        private void EndLure(float now, float cooldown)
        {
            if (IsHoneyLurer)
                _honeyLurer = null;
            // An item it never threw is put down (not walked around with).
            if (_lureItem != null && _interactor != null && _interactor.Carried == _lureItem)
                _interactor.TryRelease();
            _lureItem = null;
            _lureBait = false;
            _lureFromSet = false;
            _lureBaitSet = false;
            _lureFirstHit = false;
            _lureCooldownUntil = now + cooldown;
        }

        // Behind his chair (his look for the thrower leads him away from the jar), turned 45 degrees to the side away from the thief so
        // the backrest is out of the arc; then the other 45, 90 either side, straight behind: the first with ground under it. Measured
        // from his capsule (what the fear reads), past his close radius. Kept while he stays put.
        private Vector3 LureThrowPoint(CarRepair repair, CampistaBot camper, float side)
        {
            var from = camper.transform.position;
            if (_lureFromSet && side == _lureFromSide && Flat(from - _lureFromFor).sqrMagnitude < 1f)
                return _lureFrom;

            var away = Flat(camper.PresentedPosition - LureAnchor(repair, camper));
            if (away.sqrMagnitude < 0.01f)
                away = -Flat(camper.transform.forward);
            if (away.sqrMagnitude < 0.01f)
                away = Flat(_character.transform.position - from);
            away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.back;
            var distance = Mathf.Clamp(CloseFearRadius + LureFearMargin, LureThrowMin, LureThrowMax);
            _lureFromSide = side;
            _lureFromFor = from;
            _lureFromSet = true;
            for (var k = 0; k < 5; k++)
            {
                var degrees = k switch { 0 => 45f * side, 1 => -45f * side, 2 => 90f * side, 3 => -90f * side, _ => 0f };
                var point = from + Quaternion.Euler(0f, degrees, 0f) * away * distance;
                if (_navigator.TrySample(point, 1.5f, out var sampled))
                    return _lureFrom = sampled;
            }

            if (!_lureNoGroundLogged)
            {
                _lureNoGroundLogged = true;
                Debug.LogWarning("[GnomeBotBrain] No ground to throw from around the camper's chair: the bots cannot lure him off his honey.");
            }

            return _lureFrom = from + Quaternion.Euler(0f, 45f * side, 0f) * away * distance;
        }

        // The nearest loose item it may throw: not a repair item or an ingredient, not pinned, held or inert, and not inside his fear
        // radius (fetching it would send the bot into hiding). Once per lure.
        private Carryable NearestThrowable(CampistaBot camper, float search)
        {
            var from = _character.transform.position;
            var him = camper.transform.position;
            var fear = CloseFearRadius + 1f;
            Carryable best = null;
            var bestDistance = search * search;
            var items = Carryable.AllItems;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || !item.Throwable || item.IsHeld || item.IsPinned || item.Inert || item.TryGetComponent<RepairItem>(out _))
                    continue;
                var position = item.transform.position;
                if (Flat(position - him).sqrMagnitude < fear * fear)
                    continue;
                var d = (position - from).sqrMagnitude;
                if (d < bestDistance && Mathf.Abs(position.y - from.y) < ReachableHeight)
                {
                    bestDistance = d;
                    best = item;
                }
            }

            return best;
        }

        // The aim that lands the item on the target: the throw is the aim times its speed plus a fixed lift (Carryable.ThrowVelocity),
        // so the pitch is searched (a degree at a time, once per throw) for the arc that passes closest to the target's height.
        private static Vector3 ThrowDirection(Carryable item, Vector3 target)
        {
            var origin = item.transform.position;
            var flat = Flat(target - origin);
            var range = flat.magnitude;
            var forward = range > 0.01f ? flat / range : Vector3.forward;
            var rise = target.y - origin.y;
            var gravity = -Physics.gravity.y;
            var bestPitch = 0f;
            var bestError = float.MaxValue;
            for (var degrees = -10; degrees <= 50; degrees++)
            {
                var pitch = degrees * Mathf.Deg2Rad;
                var horizontal = item.ThrowSpeed * Mathf.Cos(pitch);
                if (horizontal < 0.5f)
                    continue;
                var time = range / horizontal;
                var height = (item.ThrowSpeed * Mathf.Sin(pitch) + item.ThrowLift) * time - 0.5f * gravity * time * time;
                var error = Mathf.Abs(height - rise);
                if (error < bestError)
                {
                    bestError = error;
                    bestPitch = pitch;
                }
            }

            return forward * Mathf.Cos(bestPitch) + Vector3.up * Mathf.Sin(bestPitch);
        }
    }
}
