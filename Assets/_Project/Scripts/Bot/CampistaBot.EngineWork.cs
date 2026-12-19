using BetterTogether.Bot.Logic;
using BetterTogether.Player;
using BetterTogether.Repair;
using Fusion;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Act 1, after the honey break (Bryan, 2026-12-17): he spends up to three and a half minutes at the bench trying to repair the engine. Only the
    /// time he works at it counts (a throw, a gnome in sight or anything else that takes him away stops the clock). While he works at it
    /// nobody can pour the honey on it (<see cref="CarRepair.WindowOpen"/>): the gnomes have to lure him away first. Honey on the engine
    /// when he comes back: the usual short repair, and it blows. His time up with no honey on it: the engine is repaired and the honey
    /// prank is lost. Only while the honey prank can still happen (<see cref="EngineWork.IsLong"/>); otherwise the usual hold.
    /// Master-simulated; the clock and whether he works now are networked, so a new master goes on and every peer shows the countdown.
    /// </summary>
    public partial class CampistaBot
    {
        [Header("Engine work (Act 1)")]
        [Tooltip("After the honey break he works at the bench up to Engine Work Seconds before the engine is repaired, and the gnomes " +
                 "must lure him away to pour the honey on it. Off: the usual short repair hold.")]
        [SerializeField] private bool _engineWork = true;
        [Tooltip("Longest he works on the engine at the bench (counted only while he works there). Past it the engine is repaired and the " +
                 "gnomes lose the honey prank.")]
        [SerializeField, Min(5f)] private float _engineWorkSeconds = 210f;
        [Tooltip("Seconds of work left when he says the engine is nearly done (the gnomes' warning).")]
        [SerializeField, Min(0f)] private float _engineWarnSeconds = 30f;

        [Networked] private float EngineWorkBase { get; set; }
        [Networked] private int EngineWorkSinceTick { get; set; }
        [Networked] private NetworkBool NetEngineWork { get; set; }

        // Master only, written each tick by the work at the bench: he works on the engine this tick (published as NetEngineWork).
        private bool _workingNow;

        /// <summary>Presentation: he works on the engine at the bench right now (the honey cannot go on it). False before Spawned.</summary>
        public bool WorkingOnEngine => _isSpawned && NetEngineWork;

        /// <summary>Presentation: he has worked on the engine this match (the long work is under way).</summary>
        public bool EngineWorkStarted => _isSpawned && EngineWorked > 0f;

        /// <summary>Presentation: seconds of work left before the engine is repaired (only runs while he works). An estimate on proxies.</summary>
        public float EngineWorkLeft => _isSpawned ? Mathf.Max(0f, _engineWorkSeconds - EngineWorked) : _engineWorkSeconds;

        /// <summary>Presentation: the work clock runs (he is at the bench). False while something has him away.</summary>
        public bool EngineClockRunning => _isSpawned && EngineWorkSinceTick != 0;

        // The same clock as the honey wait: the base plus the finished ticks since he started this stretch of work.
        private float EngineWorked => EngineWorkSinceTick == 0 ? EngineWorkBase
            : EngineWorkBase + Mathf.Max(0, Runner.Tick.Raw - EngineWorkSinceTick) * Runner.DeltaTime;

        private void FoldEngineClock(bool keepRunning)
        {
            if (EngineWorkSinceTick == 0)
                return;
            EngineWorkBase = EngineWorked;
            EngineWorkSinceTick = keepRunning ? Mathf.Max(1, Runner.Tick.Raw) : 0;
        }

        private void StopEngineClock() => FoldEngineClock(false);

        // Authority: a match reset.
        private void ResetEngineWork()
        {
            if (_isSpawned && HasStateAuthority)
            {
                EngineWorkBase = 0f;
                EngineWorkSinceTick = 0;
                NetEngineWork = false;
            }
            _workingNow = false;
        }

        // A new master: the old master's clock stopped when it left (the gap is not work).
        private void AdoptEngineWork()
        {
            if (_isSpawned && EngineWorkSinceTick != 0)
                EngineWorkSinceTick = 0;
            _workingNow = false;
        }

        // Authority, from Publish: what this tick did is what everyone sees; a tick away from the bench stops the clock and the loop.
        private void PublishEngineWork()
        {
            if (!_workingNow)
            {
                StopEngineClock();
                if (NetEngineWork && _performUntil < 0f && NetAction == CampistaAccion.Reparar)
                    Animate(CampistaAccion.Ninguna);
            }
            NetEngineWork = _workingNow;
        }

        // Whether the repair at this spot is the long work: the repair itself (not a trap he removes), empty-handed, honey prank on.
        private bool LongEngineWork(RepairSpot spot, bool sees) =>
            spot == _repair.Bench && _held == null && _repair.IsRepairAction(spot, null, sees)
            && EngineWork.IsLong(_engineWork, _repair.HoneyActOn, _repair.IsArmed(TrapKind.Honey));

        // At the bench, stopped and facing it (UseSpot checked he can): one tick of work. Done once his time is up.
        private void WorkOnEngine(RepairSpot spot, bool sees)
        {
            if (NetAction != CampistaAccion.Reparar)
                Animate(CampistaAccion.Reparar);
            _workingNow = true;
            // The clock starts on this tick (0 means stopped, so never 0); a fold about once a second, as the honey's.
            if (EngineWorkSinceTick == 0)
                EngineWorkSinceTick = Mathf.Max(1, Runner.Tick.Raw);
            else if ((Runner.Tick.Raw - EngineWorkSinceTick) * Runner.DeltaTime >= 1f)
                FoldEngineClock(true);

            var worked = EngineWorked;
            if (HoneyWait.WarnNow(worked, Runner.DeltaTime, _engineWorkSeconds, _engineWarnSeconds))
                Say(CampistaLinea.CasiMotor);
            if (!HoneyWait.TimeUp(worked, _engineWorkSeconds))
                return;

            // His time is up with no honey on it: the engine is repaired, the honey prank is lost.
            _workingNow = false;
            StopEngineClock();
            Animate(CampistaAccion.Ninguna);
            if (_repair.BotAct(transform.position, _held, spot, sees))
                Say(CampistaLinea.MotorListo);
        }
    }
}
