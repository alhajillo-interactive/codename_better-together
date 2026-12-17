using BetterTogether.Repair;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// With the honey already on the engine the prank is done, so he drops everything and goes straight to work on the engine until it
    /// blows (Bryan, 2026-12-17: "cuando alguien ya le pone la miel al motor, el campista debe dejar todo lo que está haciendo, ya no
    /// ataca los gnomos, va directo a reparar el motor para que le explote"). While it lasts he lets go of a gnome he carries, puts down
    /// what he holds, chases nobody (no kick, grab or photo), drops a patrol or an alert, skips his trousers and his honey break, and
    /// never wipes the honey. A tantrum or a hit still stops him for a moment (CampistaBot.Rage); then he goes on to the bench. It ends
    /// with the burst (the honey is no longer armed) or when the step is no longer the repair. Master only, not replicated: a new
    /// master sees the armed honey on its first tick and starts it again.
    /// </summary>
    public partial class CampistaBot
    {
        [Header("Honey rush")]
        [Tooltip("With the honey on the engine he drops everything (gnomes included) and goes straight to repair it, so it blows.")]
        [SerializeField] private bool _honeyRush = true;

        private bool _honeyRushing;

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

        // The repair step without anything before it: the oil and the tools to the bench if they are not there yet (act 1 leaves them
        // there), then the repair, empty-handed. The honey he does not see stays, so the repair blows it.
        private void RushToEngine()
        {
            SetWorkBranch(WorkStep + (int)RepairStep.Repair);
            if (!_repair.OilOnBench)
            {
                var oil = _repair.OilItem;
                if (oil != null)
                {
                    KeepOnly(oil);
                    Deliver(oil, _repair.Bench);
                }
            }
            else if (!_repair.ToolsOnBench)
            {
                var tools = _repair.ToolsItem;
                if (tools != null && (_held == tools || FindTools()))
                {
                    KeepOnly(tools);
                    Deliver(tools, _repair.Bench);
                }
            }
            else
            {
                UseSpotEmptyHanded(_repair.Bench);
            }
        }

        // The burst (or a reset): the brain decides again on the next tick, from scratch.
        private void EndHoneyRush()
        {
            _honeyRushing = false;
            _nextDecide = 0f;
        }
    }
}
