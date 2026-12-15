using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// A living gate of the maze: a wall of carnivorous vine that sinks into the ground and rises again on a fixed cycle, so the
    /// layout changes on its own. Gates in different groups are out of phase. Blockout version: the cycle runs on local time;
    /// in a match the master will drive it with a replicated TickTimer so every peer sees the same maze.
    /// </summary>
    public class MazeGate : MonoBehaviour
    {
        [Tooltip("Gates of group 0 are open while group 1 is closed, and the other way round.")]
        [SerializeField, Min(0)] private int _group;
        [Tooltip("Seconds each phase (closed, then open) lasts.")]
        [SerializeField, Min(1f)] private float _phaseSeconds = 15f;
        [Tooltip("Seconds the gate takes to sink or rise.")]
        [SerializeField, Min(0.1f)] private float _moveSeconds = 1.5f;
        [Tooltip("Metres the gate sinks when open (its height, so it ends flush with the ground).")]
        [SerializeField, Min(0.1f)] private float _sink = 3f;
        [Tooltip("Seconds of warning shake before it moves.")]
        [SerializeField, Min(0f)] private float _warnSeconds = 1.2f;

        private Vector3 _closedPosition;

        /// <summary>True while the passage is free.</summary>
        public bool IsOpen { get; private set; }

        private void Awake() => _closedPosition = transform.localPosition;

        private void Update()
        {
            var cycle = _phaseSeconds * 2f;
            var t = Mathf.Repeat(Time.time + _group * _phaseSeconds, cycle);

            // 0..phase closed, phase..2*phase open; each change eases over _moveSeconds.
            float openAmount;
            if (t < _phaseSeconds)
                openAmount = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / _moveSeconds));
            else
                openAmount = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - _phaseSeconds) / _moveSeconds));
            IsOpen = openAmount > 0.95f;

            // Shake before every change so players can read it coming.
            var toChange = (t < _phaseSeconds ? _phaseSeconds : cycle) - t;
            var shake = toChange < _warnSeconds ? Mathf.Sin(Time.time * 40f) * 0.06f * (1f - toChange / _warnSeconds) : 0f;

            transform.localPosition = _closedPosition + new Vector3(shake, -openAmount * _sink, 0f);
        }

#if UNITY_EDITOR
        /// <summary>Editor only: set by the maze builder.</summary>
        public void Configure(int group, float sink)
        {
            _group = group;
            _sink = sink;
        }
#endif
    }
}
