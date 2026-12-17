using BetterTogether.Repair;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// With the honey already on the engine the prank is done, so he drops everything and goes straight to work on the engine until it
    /// blows (Bryan, 2026-12-17: "cuando alguien ya le pone la miel al motor, el campista debe dejar todo lo que está haciendo, ya no
    /// ataca los gnomos, va directo a reparar el motor para que le explote"). While it lasts he lets go of a gnome he carries, puts down
    /// what he holds, chases nobody (no kick, grab or photo), drops a patrol or an alert, skips his trousers and his honey break, and
    /// never wipes the honey. He runs to the bench, a tantrum or a hit does not stop him (_honeyRushNoStops), and at the bench he grabs the engine
    /// and it blows at once (CarRepair._holdRepairHoney: "coge el motor y explota"). Only a statue's blast still knocks him down. It ends
    /// with the burst (the honey is no longer armed) or when the step is no longer the repair. Master only, not replicated: a new
    /// master sees the armed honey on its first tick and starts it again.
    /// </summary>
    public partial class CampistaBot
    {
        [Header("Honey rush")]
        [Tooltip("With the honey on the engine he drops everything (gnomes included) and goes straight to repair it, so it blows.")]
        [SerializeField] private bool _honeyRush = true;
        [Tooltip("On his way to the honeyed engine a tantrum or a hit does not stop him: he goes straight there and it blows at once.")]
        [SerializeField] private bool _honeyRushNoStops = true;
        [Tooltip("He runs to the honeyed engine instead of walking.")]
        [SerializeField] private bool _honeyRushRuns = true;

        private bool _honeyRushing;

        // The rush ignores the stops of the rage (tantrums, startles): Bryan, 2026-12-17: "no hay que esperar mucho".
        private bool RushIgnoresStops => _honeyRushNoStops && HoneyRushNow;

        // The honey is on the engine during the repair: the gnomes' prank is done, only the burst is left.
        private bool HoneyRushNow =>
            _honeyRush && _repair != null && _repair.IsReady && _repair.Step == RepairStep.Repair && _repair.IsArmed(TrapKind.Honey);

        // Authority, from Tick after the rage: true while he rushes to the engine (the brain is not asked). Each tick he keeps his hands
        // free of gnomes and his head free of chases and patrols, so a hit or a sighting in between never pulls him away.
        private bool TickHoneyRush()
        {
            if (!HoneyRushNow)
            {
                if (_honeyRushing)
                    EndHoneyRush();
                return false;
            }

            if (!_honeyRushing)
            {
                _honeyRushing = true;
                _lastGoal = BotGoal.Cook;
                _stepStarted = Time.time;
                CancelPerform();
            }

            if (_carrier.IsCarrying)
                _carrier.DropNow();
            _target = null;
            _raiseStarted = -1f;
            _kickAt = -1f;
            _kickTarget = null;
            _hasInvestigatePoint = false;
            _alertUntil = 0f;
            CancelThrowPatrol();
            ResetEscapeWindow();
            if (_honeyRushNoStops)
                _tantrumUntil = -1f;

            // Thrown in the air by a statue: he gets up first, as always.
            if (Time.time < _stunUntil)
            {
                Stop();
                return true;
            }

            if (!Unstick())
                RushToEngine();
            return true;
        }

        // The repair step without anything before it: to the bench, empty-handed, and the engine blows as he grabs it.
        private void RushToEngine()
        {
            SetWorkBranch(WorkStep + (int)RepairStep.Repair);
            // Straight to the bench, whatever he holds (UseSpotEmptyHanded puts it down): he grabs the engine and it blows. The oil and
            // the tools do not matter with the honey on it (CarRepair.BenchActionFor). Running there; UseSpot takes over once he
            // stands there (or stops getting closer).
            var stand = _repair.Bench.StandPosition;
            if (_honeyRushRuns && _held == null && _performUntil < 0f && !NetEngineWork && !Near(stand, _standArrive))
            {
                GoTo(stand, _runSpeed);
                if (_movingNow && Approaching(stand))
                    return;
            }

            UseSpotEmptyHanded(_repair.Bench);
        }

        // The burst (or a reset): the brain decides again on the next tick, from scratch.
        private void EndHoneyRush()
        {
            _honeyRushing = false;
            _nextDecide = 0f;
        }
    }
}
