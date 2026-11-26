using BetterTogether.Diagnostics;
using BetterTogether.Gaze;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Read-only view of a gnome bot brain for the debug overlay (B1.3), plus the CPU measurement of its tick.
    /// Nothing here changes behaviour; the measurement only exists in the editor and development builds.
    /// </summary>
    public sealed partial class GnomeBotBrain
    {
        private const float CpuSmoothing = 0.05f; // Weight of each new tick in the moving average.

        private double _cpuTotalMs;
        private int _cpuTicks;
        private float _cpuAverageMs;
        private float _cpuMaxMs;

        /// <summary>Seat (1..3) of the bot.</summary>
        public int Seat => _seat;

        /// <summary>Cached Petrifiable of this bot (may be null).</summary>
        public Petrifiable Stone => _stone;

        /// <summary>Navigator, to read the route and the stuck counters.</summary>
        public BotNavigator Navigator => _navigator;

        /// <summary>Last threat to this bot, 0..1 (computed at 5 Hz).</summary>
        public float LastThreat => _lastThreat;

        /// <summary>Name of the current state, for the overlay (constants, no allocation).</summary>
        public string StateLabel
        {
            get
            {
                if (_stone != null && _stone.IsStone)
                    return "Petrificado";

                switch (_state)
                {
                    case State.Escort: return "Escolta";
                    case State.Wander: return "Merodeo";
                    case State.Flee: return "Amenaza (huye)";
                    case State.HideStill: return "Amenaza (quieto)";
                    case State.Rescue: return "Rescate";
                    case State.Job: return "Trabajo";
                    case State.Carry: return "Carga";
                    case State.Order: return "Orden";
                    default: return "?";
                }
            }
        }

        /// <summary>The point this bot is heading to (rescue site or goal); false when it has none.</summary>
        public bool TryGetDestination(out Vector3 destination)
        {
            if (_state == State.Carry)
            {
                destination = _carry != null && _carry.Kind == CarryJob.CarryKind.BotPair && _carryRole == CarryRole.Leader && _cPhase == PhaseCarry ? _carry.Destination : _cTarget;
                return _carry != null && (_cHasTarget || _cPhase == PhaseCarry);
            }

            destination = _state == State.Rescue && _rescue != RescueKind.None ? _rescueSite : _goal;
            return _state == State.Rescue ? _rescue != RescueKind.None : _hasGoal;
        }

        /// <summary>The bot is holding the interact key on a target (cage or stone).</summary>
        public bool IsHolding => _interactor != null && _interactor.IsBotHolding;

        /// <summary>Progress 0..1 of the hold, 0 when not holding.</summary>
        public float HoldProgress => IsHolding ? _interactor.BotHoldProgress : 0f;

        /// <summary>Moving average of the CPU time of one tick, in ms (0 in release builds).</summary>
        public float CpuAverageMs => _cpuAverageMs;

        /// <summary>Whether this bot can go to a rescue now: escorting or wandering, not hiding, rescuing, stone, captured or cooling down.</summary>
        /// <summary>True while this bot goes to (or holds at) a rescue whose gnome is within 3 m of <paramref name="site"/>.</summary>
        public bool IsRescuingNear(Vector3 site)
        {
            if (_state != State.Rescue || _rescue == RescueKind.None)
                return false;

            var target = _rescue == RescueKind.Cage && _rescueCage != null ? _rescueCage.transform.position
                : _rescue == RescueKind.Stone && _rescueStone != null ? _rescueStone.transform.position
                : _rescueSite;
            var offset = target - site;
            offset.y = 0f;
            return offset.sqrMagnitude <= 9f;
        }

        public bool CanTakeRescue(float now)
        {
            if (_rescue != RescueKind.None || _hiding || now < _rescueCooldownUntil)
                return false;

            if (_state != State.Escort && _state != State.Wander)
                return false;

            if (_stone != null && _stone.IsStone)
                return false;

            return _capture == null || !_capture.IsCaptured;
        }

        private void ResetCpuStats()
        {
            _cpuTotalMs = 0d;
            _cpuTicks = 0;
            _cpuAverageMs = 0f;
            _cpuMaxMs = 0f;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void RecordCpu(long elapsedTicks)
        {
            var ms = (float)(elapsedTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
            _cpuTotalMs += ms;
            _cpuTicks++;
            _cpuAverageMs = _cpuTicks == 1 ? ms : Mathf.Lerp(_cpuAverageMs, ms, CpuSmoothing);
            if (ms > _cpuMaxMs)
                _cpuMaxMs = ms;
        }
#endif

        // One row per bot and match with the mean cost of its tick (when the brain is released at the end of the play, or on a handover).
        private void FlushCpuTelemetry()
        {
            if (_cpuTicks > 0 && Telemetry.Enabled)
            {
                Telemetry.Begin("bot_cpu", _character)
                    .Int("seat", _seat)
                    .Float("avg_ms", (float)(_cpuTotalMs / _cpuTicks))
                    .Float("max_ms", _cpuMaxMs)
                    .Int("ticks", _cpuTicks)
                    .Int("teleports", _navigator.Teleports)
                    .Int("stuck", _navigator.StuckEvents)
                    .Send();
            }

            ResetCpuStats();
        }
    }
}
