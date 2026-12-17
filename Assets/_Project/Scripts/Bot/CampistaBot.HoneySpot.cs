using BetterTogether.Interaction;
using BetterTogether.Repair;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// He does not know where the gnomes left his stolen honey: he only finds it when he walks right by it and sees it (Bryan,
    /// 2026-12-17: "no debe saber dónde está la miel a menos de que pase de verdad cerca", unos 3 metros). Then he picks it up and carries
    /// it back to his side table as on his break, and sits by it again. So the gnomes have to hide it somewhere he does not pass or
    /// cannot see (behind something, or in their hiding place), not just drop it. Only while the honey act is on, only on his work
    /// or while he investigates (never in a chase, with a gnome in his hands or the engine in his arms). Master only, not replicated.
    /// </summary>
    public partial class CampistaBot
    {
        [Header("Stolen honey he comes across")]
        [Tooltip("He picks up his stolen honey if he walks right by it and sees it, and takes it back to his side table.")]
        [SerializeField] private bool _reclaimSeenHoney = true;
        [Tooltip("How close (m, on the ground) he has to pass by the stolen honey to notice it. He never looks for it on purpose.")]
        [SerializeField, Min(0f)] private float _honeySpotRadius = 3f;
        [Tooltip("Seconds he keeps going for a jar he saw before giving up (a gnome got there first, or it is out of reach).")]
        [SerializeField, Min(1f)] private float _honeyReclaimSeconds = 10f;

        private bool _reclaimingHoney;
        private float _reclaimSince = -1f;
        private float _reclaimBlockedUntil = -1f;

        // Authority, from Tick in place of the brain's act: true while he goes for the jar he just saw.
        private bool TickHoneyReclaim()
        {
            var honey = ReclaimableHoney();
            if (honey == null)
            {
                _reclaimingHoney = false;
                return false;
            }

            if (!_reclaimingHoney)
            {
                if (Time.time < _reclaimBlockedUntil || _held != null && IsRepairItem(_held) || !SeesHoney(honey))
                    return false;

                _reclaimingHoney = true;
                _reclaimSince = Time.time;
                CancelPerform();
                Say(CampistaLinea.MiMiel);
            }
            else if (Time.time - _reclaimSince > _honeyReclaimSeconds)
            {
                _reclaimingHoney = false;
                _reclaimBlockedUntil = Time.time + _honeyReclaimSeconds;
                return false;
            }

            KeepOnly(honey);
            Take(honey);
            if (_held != honey)
                return true;

            // In his hands: his break carries it back to the side table (CampistaBot.Routine), as when he took it out of the caravan.
            _reclaimingHoney = false;
            if (!_repair.BotReclaimHoney(honey))
            {
                DropHeld();
                return false;
            }

            CancelThrowPatrol();
            _hasInvestigatePoint = false;
            _alertUntil = 0f;
            _nextDecide = 0f;
            return false;
        }

        // His stolen jar, lying loose and not in the gnomes' hiding place, while the act is on and he is free to go for it; else null.
        private Carryable ReclaimableHoney()
        {
            if (!_reclaimSeenHoney || !_honeyBreak || _repair == null || !_repair.IsReady || !_repair.HoneyRoutine || !_repair.HoneyActOn
                || _repair.HoneyState != HoneyStage.Taken || _repair.HoneyStashed || _carrier.IsCarrying || Time.time < _stunUntil
                || _brain.Goal is not (BotGoal.Cook or BotGoal.Investigate))
                return null;

            var honey = _repair.GetIngredient(TrapKind.Honey);
            if (honey == null || honey.IsPinned || honey.IsHeld || honey.Inert)
                return null;
            return honey;
        }

        // He walks right by it (within _honeySpotRadius on the ground) and nothing stands between his eyes and the jar.
        private bool SeesHoney(Carryable honey)
        {
            var to = honey.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > _honeySpotRadius * _honeySpotRadius)
                return false;

            var eye = Eye.position;
            var target = honey.transform.position + Vector3.up * 0.1f;
            if (!Physics.Linecast(eye, target, out var hit, _sightMask, QueryTriggerInteraction.Ignore))
                return true;
            return hit.transform == honey.transform || hit.transform.IsChildOf(honey.transform);
        }

        private void ResetHoneyReclaim()
        {
            _reclaimingHoney = false;
            _reclaimSince = -1f;
            _reclaimBlockedUntil = -1f;
        }
    }
}
