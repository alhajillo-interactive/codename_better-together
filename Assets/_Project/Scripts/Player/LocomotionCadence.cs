using System;
using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// Presentation only (every peer, from the rendered position): plays the camper's locomotion blend tree at the speed the
    /// body really moves, so a planted foot stays planted instead of skating. The tree's clips each have a natural ground speed
    /// (how fast a planted foot travels backwards); the Animator's "PasoVelocidad" parameter (the Locomocion state's speed
    /// multiplier) becomes real speed / natural speed of the blend at the current Movement. Bees, missing trousers, carrying or a
    /// wall in front all slow the legs down with the body. Allocation free; no network state.
    /// </summary>
    [Serializable]
    public struct LocomotionCadence
    {
        public static readonly int SpeedParameter = Animator.StringToHash("PasoVelocidad");

        [Tooltip("Movement value of the walk clip in the locomotion tree (CampistaFinalAnimationBuilder).")]
        [SerializeField] private float _walkMovement;
        [Tooltip("Ground speed (m/s) of the walk clip: how fast its planted foot travels back, measured on the camper.")]
        [SerializeField] private float _walkSpeed;
        [Tooltip("Movement value of the jog clip in the locomotion tree.")]
        [SerializeField] private float _jogMovement;
        [Tooltip("Ground speed (m/s) of the jog clip.")]
        [SerializeField] private float _jogSpeed;
        [Tooltip("Ground speed (m/s) of the run clip (Movement 1).")]
        [SerializeField] private float _runSpeed;
        [Tooltip("Slowest and fastest the legs may play (x natural speed).")]
        [SerializeField] private Vector2 _range;

        private Vector3 _lastPosition;
        private float _speed;
        private bool _hasLast;

        public static LocomotionCadence Default => new()
        {
            _walkMovement = 0.2f,
            // Measured by CampistaFinalAnimationBuilder (median backward speed of the supporting foot, log line
            // "velocidad natural", 60 Hz, after Stride): walk 0.555, jog 2.435, run 3.281 m/s (2026-12-15).
            _walkSpeed = 0.56f,
            _jogMovement = 0.5f,
            _jogSpeed = 2.44f,
            _runSpeed = 3.28f,
            _range = new Vector2(0.35f, 1.9f),
        };

        /// <summary>Feeds the Animator; call in Render/LateUpdate after setting Movement. No-op if the parameter is missing.</summary>
        public void Present(Animator animator, bool hasParameter, Vector3 position, float movement, float dt)
        {
            if (dt <= 0f)
                return;

            var delta = position - _lastPosition;
            delta.y = 0f;
            var speed = _hasLast ? delta.magnitude / dt : 0f;
            _lastPosition = position;
            _hasLast = true;
            // A short smoothing: proxies move in interpolation steps.
            _speed = Mathf.Lerp(_speed, Mathf.Min(speed, 12f), 1f - Mathf.Exp(-dt * 12f));

            if (!hasParameter)
                return;

            var natural = NaturalSpeed(movement);
            var multiplier = movement < 0.05f || natural <= 0.01f ? 1f : Mathf.Clamp(_speed / natural, _range.x, _range.y);
            animator.SetFloat(SpeedParameter, multiplier, 0.08f, dt);
        }

        private float NaturalSpeed(float movement)
        {
            if (movement <= _walkMovement)
                return _walkSpeed;
            if (movement <= _jogMovement)
                return Mathf.Lerp(_walkSpeed, _jogSpeed, (movement - _walkMovement) / Mathf.Max(0.001f, _jogMovement - _walkMovement));
            return Mathf.Lerp(_jogSpeed, _runSpeed, (movement - _jogMovement) / Mathf.Max(0.001f, 1f - _jogMovement));
        }
    }
}
