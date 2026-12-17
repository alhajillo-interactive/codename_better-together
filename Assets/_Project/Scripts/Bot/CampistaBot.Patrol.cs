using BetterTogether.Bot.Logic;
using UnityEngine;
using UnityEngine.AI;

namespace BetterTogether.Bot
{
    /// <summary>
    /// After a thrown fruit hits him he patrols a little before going back to work (Bryan, 2026-12-17: "si le lanzamos una fruta, debería
    /// patrullar un poquito antes de regresar a su lugar"). He first walks to where it was thrown from (<see cref="HitByThrow"/>); there
    /// he stops to look around and then checks a few stops around that place (<see cref="ThrowPatrol"/>), still alerted, so a gnome he
    /// sees on the way is chased as usual. Each stop has its own short alert, so one he cannot reach never keeps him from his job.
    /// Master only, not replicated: a new master simply sends him back to work.
    /// </summary>
    public partial class CampistaBot
    {
        [Header("Patrol after a thrown hit")]
        [Tooltip("After walking to where a thrown item came from he patrols around that place before going back to work.")]
        [SerializeField] private bool _throwPatrol = true;
        [Tooltip("Stops he checks around the place it was thrown from.")]
        [SerializeField, Range(1, 6)] private int _throwPatrolStops = 3;
        [Tooltip("How far (m) from that place the stops are.")]
        [SerializeField, Min(1f)] private float _throwPatrolRadius = 4.5f;
        [Tooltip("Seconds he stands and looks around at each stop (and where it came from).")]
        [SerializeField, Min(0f)] private float _throwPatrolLookSeconds = 1.2f;
        [Tooltip("Seconds he may take to reach each stop before he gives up on it and goes on.")]
        [SerializeField, Min(1f)] private float _throwPatrolStopSeconds = 7f;

        // Master only: the patrol around the place a thrown item came from.
        private Vector3 _patrolOrigin;
        private float _patrolStartDegrees;
        private int _patrolStopsLeft;

        // Authority, when a thrown item hits him: once he reaches where it came from he will patrol around it.
        private void StartThrowPatrol(Vector3 from)
        {
            // With the honey on the engine he does not patrol: he goes straight to the bench (CampistaBot.HoneyRush).
            if (!_throwPatrol || HoneyRushNow)
            {
                _patrolStopsLeft = 0;
                return;
            }

            _patrolOrigin = from;
            _patrolStartDegrees = Random.Range(0f, 360f);
            _patrolStopsLeft = _throwPatrolStops;
        }

        private void CancelThrowPatrol() => _patrolStopsLeft = 0;

        // Authority, from DoInvestigate when he reaches the place he was looking at: the next stop of the patrol, if one is left. He
        // stands and looks around first, then walks there still alerted. False when the patrol is over (he goes back to work).
        private bool NextPatrolStop()
        {
            while (_patrolStopsLeft > 0)
            {
                var index = _throwPatrolStops - _patrolStopsLeft;
                _patrolStopsLeft--;
                ThrowPatrol.Offset(index, _throwPatrolStops, _throwPatrolRadius, _patrolStartDegrees, out var x, out var z);
                var probe = _patrolOrigin + new Vector3(x, 0f, z);
                if (!NavMesh.SamplePosition(probe, out var hit, 2f, NavMesh.AllAreas))
                    continue;

                _hasInvestigatePoint = false;
                SetInvestigatePoint(hit.position);
                _alertUntil = Time.time + _throwPatrolLookSeconds + _throwPatrolStopSeconds;
                StopFor(_throwPatrolLookSeconds);
                return true;
            }

            return false;
        }
    }
}
