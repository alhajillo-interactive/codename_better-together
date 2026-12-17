using BetterTogether.Bot.Logic;
using Fusion;
using UnityEngine;
using UnityEngine.AI;

namespace BetterTogether.Bot
{
    /// <summary>
    /// After the honey bursts in his face, the bees come for him (Bryan, 2026-12-17: "le empiezan a seguir y él corre de lado a lado
    /// mientras las abejas le siguen"): he stands with the honey on his face while the bees fly in (shots 1 and 2 of the prank
    /// cinematic), then, as the camera opens up to the wide shot, he runs from side to side across a strip just behind where he stood,
    /// with the swarm after him, and only then goes back to his routine. The strip runs along his right and left as he stood at the
    /// burst, which is the across-the-frame axis of the cinematic's wide shot (PrankCinematic): each peer frames it from the same
    /// replicated pose. Master only for the run; replicated: whether he is fleeing now (<see cref="FleeingBees"/>), read by
    /// <see cref="CampistaBotAnimationV2"/> on every peer. A new master simply ends the run; a late joiner sees the replicated flag.
    /// The timing comes from <see cref="PrankCinematicPlan.ChaseStartSeconds"/>, so the run and the shots stay in step.
    /// </summary>
    public partial class CampistaBot
    {
        [Header("Bees after the honey")]
        [Tooltip("After the honey bursts in his face he runs from the bees (off: he stands there for the reaction).")]
        [SerializeField] private bool _beeFlee = true;
        [Tooltip("Seconds he runs from side to side with the bees after him (starts at PrankCinematicPlan.ChaseStartSeconds).")]
        [SerializeField, Min(0.5f)] private float _beeChaseSeconds = 4.5f;
        [Tooltip("How far (m) to each side of the strip's middle he runs before turning back.")]
        [SerializeField, Min(0.5f)] private float _beeChaseHalfWidth = 2.6f;
        [Tooltip("How far (m) behind where he stood the strip's middle is (away from the engine and the bench).")]
        [SerializeField, Min(0f)] private float _beeChaseBack = 1.8f;
        [Tooltip("Distance (m) to a turning point at which he turns and runs to the other side.")]
        [SerializeField, Min(0.2f)] private float _beeChaseTurn = 0.6f;

        [Networked] private NetworkBool NetBeeFlee { get; set; }

        // Master only: the run's times, its two turning points (right, left) and the leg he is on.
        private float _beeFleeFrom = -1f;
        private float _beeFleeUntil = -1f;
        private readonly Vector3[] _beeChaseEnds = new Vector3[2];
        private int _beeChaseLeg;

        /// <summary>Presentation: he is running from the bees right now (replicated).</summary>
        public bool FleeingBees => _isSpawned && NetBeeFlee;

        /// <summary>Presentation: a honey burst sends him running from the bees (the reaction then has no tantrum of its own).</summary>
        public bool FleesBees => _beeFlee;

        // Authority, when the honey bursts in his face: he will run once the bees have arrived. True when a run was set up.
        private bool StartBeeFlee()
        {
            if (!_beeFlee)
                return false;

            var facing = transform.forward;
            facing.y = 0f;
            facing = facing.sqrMagnitude > 1e-4f ? facing.normalized : Vector3.forward;
            if (!ChaseStrip(transform.position, facing))
                return false;

            _beeChaseLeg = 0;
            _beeFleeFrom = Time.time + PrankCinematicPlan.ChaseStartSeconds;
            _beeFleeUntil = _beeFleeFrom + _beeChaseSeconds;
            StopFor(PrankCinematicPlan.ChaseStartSeconds + _beeChaseSeconds);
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

            // From side to side: at a turning point he turns and runs to the other one.
            var end = _beeChaseEnds[PrankCinematicPlan.ChaseSide(_beeChaseLeg) > 0 ? 0 : 1];
            var flat = end - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude <= _beeChaseTurn * _beeChaseTurn)
            {
                _beeChaseLeg++;
                end = _beeChaseEnds[PrankCinematicPlan.ChaseSide(_beeChaseLeg) > 0 ? 0 : 1];
            }

            GoTo(end, _runSpeed * RageSpeed);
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

        // The strip he runs along: its middle a little behind him, its ends to his right and left, both on the NavMesh. A narrower
        // strip if the ground runs out; if even that fails, he runs straight back and forth behind him.
        private bool ChaseStrip(Vector3 from, Vector3 facing)
        {
            var right = Vector3.Cross(Vector3.up, facing);
            var middle = from - facing * _beeChaseBack;
            if (NavMesh.SamplePosition(middle, out var middleHit, 2f, NavMesh.AllAreas))
                middle = middleHit.position;

            for (var k = 0; k < StripWidths.Length; k++)
            {
                var half = _beeChaseHalfWidth * StripWidths[k];
                if (NavMesh.SamplePosition(middle + right * half, out var a, 0.75f, NavMesh.AllAreas)
                    && NavMesh.SamplePosition(middle - right * half, out var b, 0.75f, NavMesh.AllAreas))
                {
                    _beeChaseEnds[0] = a.position;
                    _beeChaseEnds[1] = b.position;
                    return true;
                }
            }

            // No room to the sides: back and forth between where he stood and behind him.
            if (NavMesh.SamplePosition(from - facing * (_beeChaseBack + _beeChaseHalfWidth), out var back, 2f, NavMesh.AllAreas)
                && NavMesh.SamplePosition(from, out var here, 1f, NavMesh.AllAreas))
            {
                _beeChaseEnds[0] = back.position;
                _beeChaseEnds[1] = here.position;
                return true;
            }

            return false;
        }

        private static readonly float[] StripWidths = { 1f, 0.7f, 0.45f };
    }
}
