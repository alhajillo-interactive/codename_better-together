using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// Makes a big plant look alive: a slow sway and a soft breathing scale, each plant on its own phase, plus a springy reaction
    /// when a <see cref="PlantToucher"/> brushes past (squash and stretch, a lean away and an optional particle burst: spores,
    /// bubbles, leaves). Local presentation only (no network state): every peer animates its own copy.
    /// </summary>
    public class LivingPlant : MonoBehaviour
    {
        [Header("Idle")]
        [Tooltip("Sway amplitude (degrees).")]
        [SerializeField, Min(0f)] private float _swayDegrees = 3f;
        [Tooltip("Sway cycles per second.")]
        [SerializeField, Min(0f)] private float _swaySpeed = 0.35f;
        [Tooltip("Breathing scale amplitude (fraction of the size).")]
        [SerializeField, Min(0f)] private float _breath = 0.025f;
        [Tooltip("Breaths per second.")]
        [SerializeField, Min(0f)] private float _breathSpeed = 0.22f;

        [Header("Reaction")]
        [Tooltip("Horizontal distance (m) at which a toucher makes the plant react. 0 = never.")]
        [SerializeField, Min(0f)] private float _reactRadius = 1.2f;
        [Tooltip("Squash amount of a reaction (fraction of the size).")]
        [SerializeField, Min(0f)] private float _squash = 0.12f;
        [Tooltip("Lean away from the toucher (degrees).")]
        [SerializeField, Min(0f)] private float _lean = 8f;
        [Tooltip("Spring stiffness: higher wobbles faster.")]
        [SerializeField, Min(1f)] private float _stiffness = 120f;
        [Tooltip("Spring damping: higher settles sooner.")]
        [SerializeField, Min(0f)] private float _damping = 7f;
        [Tooltip("Particles emitted on each reaction. Optional.")]
        [SerializeField] private ParticleSystem _burst;
        [Tooltip("How many particles a reaction emits.")]
        [SerializeField, Min(0)] private int _burstCount = 16;
        [Tooltip("Seconds before the plant can react again.")]
        [SerializeField, Min(0f)] private float _cooldown = 0.6f;

        private Quaternion _baseRotation;
        private Vector3 _baseScale;
        private float _phase;

        // Spring state: _wobble drives squash/stretch, _tilt the lean (local axis away from the toucher).
        private float _wobble;
        private float _wobbleVelocity;
        private Vector2 _tilt;
        private Vector2 _tiltVelocity;
        private bool _touched;
        private float _nextReaction;

        private void Awake()
        {
            _baseRotation = transform.localRotation;
            _baseScale = transform.localScale;
            var p = transform.position;
            _phase = Mathf.Repeat(p.x * 0.37f + p.z * 0.61f, 1f) * Mathf.PI * 2f;
        }

        /// <summary>Kicks the spring from outside (a snap, a landing). <paramref name="from"/> is the world point the push comes from.</summary>
        public void Kick(float strength, Vector3 from)
        {
            _wobbleVelocity -= strength * 14f;
            var away = transform.position - from;
            away.y = 0f;
            if (away.sqrMagnitude > 1e-4f)
            {
                away = transform.InverseTransformDirection(away.normalized);
                _tiltVelocity += new Vector2(away.z, -away.x) * strength * 60f;
            }

            if (_burst != null && _burstCount > 0)
                _burst.Emit(Mathf.RoundToInt(_burstCount * Mathf.Clamp(strength, 0.4f, 1.5f)));
        }

        private void LateUpdate()
        {
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            DetectTouch();

            // Damped springs back to rest.
            _wobbleVelocity += (-_stiffness * _wobble - _damping * _wobbleVelocity) * dt;
            _wobble += _wobbleVelocity * dt;
            _tiltVelocity += (-_stiffness * 0.6f * _tilt - _damping * _tiltVelocity) * dt;
            _tilt += _tiltVelocity * dt;

            var t = Time.time;
            var swayX = Mathf.Sin(t * _swaySpeed * Mathf.PI * 2f + _phase) * _swayDegrees + _tilt.x * _lean;
            var swayZ = Mathf.Cos(t * _swaySpeed * Mathf.PI * 1.3f + _phase * 1.7f) * _swayDegrees * 0.6f + _tilt.y * _lean;
            transform.localRotation = _baseRotation * Quaternion.Euler(swayX, 0f, swayZ);

            var breath = 1f + Mathf.Sin(t * _breathSpeed * Mathf.PI * 2f + _phase) * _breath;
            var squash = Mathf.Clamp(_wobble * _squash, -0.4f, 0.4f);
            var wide = breath * (1f - squash * 0.5f);
            var tall = (2f - breath) * (1f + squash);
            transform.localScale = new Vector3(_baseScale.x * wide, _baseScale.y * tall, _baseScale.z * wide);
        }

        private void DetectTouch()
        {
            if (_reactRadius <= 0f)
                return;

            var toucher = PlantToucher.Nearest(transform.position, out var distance);
            var inside = toucher != null && distance < _reactRadius * Mathf.Max(_baseScale.x, 0.5f);
            if (inside && !_touched && Time.time >= _nextReaction)
            {
                // Running through hits harder than tiptoeing.
                Kick(Mathf.Lerp(0.5f, 1.3f, Mathf.InverseLerp(1f, 6f, toucher.Speed)), toucher.Point);
                _nextReaction = Time.time + _cooldown;
            }

            _touched = inside;
        }

#if UNITY_EDITOR
        /// <summary>Editor only: reaction setup for the level builder.</summary>
        public void ConfigureReaction(float radius, float squash, float lean, ParticleSystem burst, int burstCount)
        {
            _reactRadius = radius;
            _squash = squash;
            _lean = lean;
            _burst = burst;
            _burstCount = burstCount;
        }
#endif
    }
}
