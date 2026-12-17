using BetterTogether.Interaction;
using BetterTogether.Repair;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// The honey break for the bots (Bryan, 2026-12-17): while the camper bot sits by his honey, one gnome bot gets him off his chair by
    /// throwing something at him (a hit startles him, he looks for who threw it), and the bot that claimed the honey waits out of his way
    /// on the far side of the jar (GnomeBotBrain.Trap) until he is up and clear of it. The thrower then simply runs: its own fear
    /// takes over once he comes. Master-local, nothing networked; the scan for an item runs once per lure, nothing allocates per tick.
    /// </summary>
    public sealed partial class GnomeBotBrain
    {
        private const float LureItemSearch = 14f;      // How far the thrower looks for a loose item to throw (m).
        private const float LureGiveUp = 25f;          // A lure that has not thrown by then ends (seconds).
        private const float LureCooldown = 8f;         // Seconds before the same bot lures again.
        private const float LureThrowMin = 5f;         // From where it throws (m from him): out of his close threat, within a throw.
        private const float LureThrowMax = 9.2f;
        private const float LureStaleSeconds = 2f;     // A lurer that stopped ticking (hiding, caught) frees the role after this.

        private static GnomeBotBrain _honeyLurer;
        private static float _honeyLurerTick;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLureStatics()
        {
            _honeyLurer = null;
            _honeyLurerTick = 0f;
        }

        private Carryable _lureItem;
        private float _lureStart;
        private float _lureNextTry;
        private float _lureCooldownUntil;

        private bool IsHoneyLurer => ReferenceEquals(_honeyLurer, this);

        /// <summary>From the base behaviour, before the trap run: lures the seated camper off his honey. True when it moved the bot.</summary>
        private bool TickHoneyLure(float now, float dt)
        {
            var repair = CarRepair.Current;
            var camper = CampistaBot.Instance;
            var wanted = _trap < 0 && repair != null && repair.IsReady && HoneyNeedsLure(repair, camper);
            if (!IsHoneyLurer)
            {
                if (!wanted || now < _lureCooldownUntil || _interactor == null
                    || (_honeyLurer != null && now - _honeyLurerTick < LureStaleSeconds))
                    return false;

                // Only when another bot waits to steal it (or a human carries out the steal): a throw with nobody to take the chance
                // only angers him.
                var thief = TrapClaims[(int)TrapKind.Honey];
                if (thief == null || thief == this)
                    return false;

                _lureItem = NearestThrowable(repair);
                if (_lureItem == null)
                {
                    _lureCooldownUntil = now + LureCooldown;
                    return false;
                }

                _honeyLurer = this;
                _lureStart = now;
                _lureNextTry = 0f;
            }

            _honeyLurerTick = now;
            if (!wanted || now - _lureStart > LureGiveUp || _lureItem == null || (!_lureItem.IsHeldBy(_interactor) && _lureItem.IsHeld)
                || _lureItem.IsPinned)
            {
                EndLure(now);
                return false;
            }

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

            // Then to a throwing place on the far side from his honey (so his look for the thrower leads him away from it), and throw.
            var target = camper.PresentedPosition + Vector3.up * 0.6f;
            var away = Flat(camper.PresentedPosition - repair.HoneyTablePoint);
            if (away.sqrMagnitude < 0.01f)
                away = Flat(_character.transform.position - camper.PresentedPosition);
            var distance = Mathf.Clamp(BotBalance.Current.closeThreatDistance * BotDifficulty.Current.fearDistanceMultiplier + 0.8f,
                LureThrowMin, LureThrowMax);
            var throwFrom = camper.PresentedPosition + away.normalized * distance;
            var fromHim = Flat(_character.transform.position - camper.PresentedPosition).magnitude;
            if (fromHim < distance - 1.6f || fromHim > distance + 1.6f || Flat(_character.transform.position - throwFrom).magnitude > 2.5f)
            {
                MoveNear(throwFrom, now, dt);
                return true;
            }

            _navigator.Stop();
            _navigator.ZeroIntent();
            var flat = Flat(target - _lureItem.transform.position);
            _navigator.Face(YawOf(flat), dt);
            if (now < _lureNextTry || !_lureItem.CanThrow(_interactor))
                return true;

            _lureNextTry = now + VerbRetry;
            _lureItem.BotRequestThrow(_interactor, ThrowDirection(_lureItem, target));
            EndLure(now);
            return true;
        }

        // The honey break needs a lure: on his table, the camper bot guarding it from his chair.
        private static bool HoneyNeedsLure(CarRepair repair, CampistaBot camper) =>
            camper != null && camper.IsPresentable && camper.PlaysHoneyBreak && repair.HoneyRoutine && repair.HoneyActOn
            && repair.HoneyState == HoneyStage.OnTable && camper.HoneyGuarding && camper.Seated;

        private void EndLure(float now)
        {
            if (IsHoneyLurer)
                _honeyLurer = null;
            _lureItem = null;
            _lureCooldownUntil = now + LureCooldown;
        }

        // The nearest loose item it may throw: not a repair item or an ingredient, not pinned, held or inert. Once per lure.
        private Carryable NearestThrowable(CarRepair repair)
        {
            var from = _character.transform.position;
            Carryable best = null;
            var bestDistance = LureItemSearch * LureItemSearch;
            var items = Carryable.AllItems;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || !item.Throwable || item.IsHeld || item.IsPinned || item.Inert || item.TryGetComponent<RepairItem>(out _))
                    continue;
                var d = (item.transform.position - from).sqrMagnitude;
                if (d < bestDistance && Mathf.Abs(item.transform.position.y - from.y) < ReachableHeight)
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
