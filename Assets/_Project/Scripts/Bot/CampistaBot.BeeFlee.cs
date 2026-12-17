using BetterTogether.Repair;
using Fusion;
using UnityEngine;
using UnityEngine.AI;

namespace BetterTogether.Bot
{
    /// <summary>
    /// After the honey bursts in his face, the bees come for him (Bryan, 2026-12-17: "llegan abejas a perseguirlo"): he stands with the
    /// honey on his face for a moment, then runs away from the engine with the swarm behind him (the prank cinematic follows him), and
    /// only then goes back to his routine. Master only for the run; replicated: whether he is fleeing now (<see cref="FleeingBees"/>),
    /// read by <see cref="CampistaBotAnimationV2"/> and the cinematic on every peer. A new master simply ends the run (he walks back
    /// to work); a late joiner sees the replicated flag.
    /// </summary>
    public partial class CampistaBot
    {
        [Header("Bees after the honey")]
        [Tooltip("After the honey bursts in his face he runs from the bees (off: he stands there for the reaction, as before).")]
        [SerializeField] private bool _beeFlee = true;
        [Tooltip("Seconds he stands with the honey on his face before he runs.")]
        [SerializeField, Min(0f)] private float _beeFleeDelay = 1.4f;
        [Tooltip("Seconds he runs from the bees.")]
        [SerializeField, Min(0.5f)] private float _beeFleeSeconds = 3.5f;
        [Tooltip("How far (m) from the engine he runs.")]
        [SerializeField, Min(2f)] private float _beeFleeDistance = 7f;

        [Networked] private NetworkBool NetBeeFlee { get; set; }

        // Master only: the run's times and where to.
        private float _beeFleeFrom = -1f;
        private float _beeFleeUntil = -1f;
        private Vector3 _beeFleeTarget;

        /// <summary>Presentation: he is running from the bees right now (replicated).</summary>
        public bool FleeingBees => _isSpawned && NetBeeFlee;

        /// <summary>Presentation: a honey burst sends him running from the bees (the reaction then has no tantrum of its own).</summary>
        public bool FleesBees => _beeFlee;

        // Authority, when the honey bursts in his face: he will run once the splash has played. True when a run was set up.
        private bool StartBeeFlee()
        {
            if (!_beeFlee || _repair == null)
                return false;

            var from = _repair.EngineItem != null ? _repair.EngineItem.transform.position : transform.position - transform.forward;
            if (!FleePoint(from, out _beeFleeTarget))
                return false;

            _beeFleeFrom = Time.time + _beeFleeDelay;
            _beeFleeUntil = _beeFleeFrom + _beeFleeSeconds;
            StopFor(_beeFleeDelay + _beeFleeSeconds);
            return true;
        }

        // Authority, every tick he is stopped: true while he runs from the bees (he moved this tick), false while he still stands
        // there or once it is over.
        private bool TickBeeFlee()
        {
            if (_beeFleeUntil < 0f)
                return false;

            var now = Time.time;
            if (now >= _beeFleeUntil)
            {
                EndBeeFlee();
                return false;
            }
            if (now < _beeFleeFrom)
                return false;

            if (!NetBeeFlee)
                NetBeeFlee = true;
            GoTo(_beeFleeTarget, _runSpeed * RageSpeed);
            return true;
        }

        // Authority: the run is over (or was never started, on a reset or a new master).
        private void EndBeeFlee()
        {
            _beeFleeFrom = -1f;
            _beeFleeUntil = -1f;
            if (_isSpawned && HasStateAuthority && NetBeeFlee)
                NetBeeFlee = false;
        }

        // Away from the engine, on the NavMesh: straight away first, then turned to either side if that is off the ground.
        private bool FleePoint(Vector3 engine, out Vector3 point)
        {
            var away = transform.position - engine;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f)
                away = -transform.forward;
            away.y = 0f;
            away.Normalize();
            for (var k = 0; k < FleeAngles.Length; k++)
            {
                var probe = transform.position + Quaternion.Euler(0f, FleeAngles[k], 0f) * away * _beeFleeDistance;
                if (NavMesh.SamplePosition(probe, out var hit, 3f, NavMesh.AllAreas))
                {
                    point = hit.position;
                    return true;
                }
            }

            point = transform.position;
            return false;
        }

        private static readonly float[] FleeAngles = { 0f, 50f, -50f, 100f, -100f };
    }
}
