using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// Makes a big plant look alive: a slow sway around its base and a soft breathing scale, each plant on its own phase.
    /// Local presentation only (no network state): every peer animates its own copy.
    /// </summary>
    public class LivingPlant : MonoBehaviour
    {
        [Tooltip("Sway amplitude (degrees).")]
        [SerializeField, Min(0f)] private float _swayDegrees = 3f;
        [Tooltip("Sway cycles per second.")]
        [SerializeField, Min(0f)] private float _swaySpeed = 0.35f;
        [Tooltip("Breathing scale amplitude (fraction of the size).")]
        [SerializeField, Min(0f)] private float _breath = 0.025f;
        [Tooltip("Breaths per second.")]
        [SerializeField, Min(0f)] private float _breathSpeed = 0.22f;

        private Quaternion _baseRotation;
        private Vector3 _baseScale;
        private float _phase;

        private void Awake()
        {
            _baseRotation = transform.localRotation;
            _baseScale = transform.localScale;
            var p = transform.position;
            _phase = Mathf.Repeat(p.x * 0.37f + p.z * 0.61f, 1f) * Mathf.PI * 2f;
        }

        private void LateUpdate()
        {
            var t = Time.time;
            var swayX = Mathf.Sin(t * _swaySpeed * Mathf.PI * 2f + _phase) * _swayDegrees;
            var swayZ = Mathf.Cos(t * _swaySpeed * Mathf.PI * 1.3f + _phase * 1.7f) * _swayDegrees * 0.6f;
            transform.localRotation = _baseRotation * Quaternion.Euler(swayX, 0f, swayZ);
            var breath = 1f + Mathf.Sin(t * _breathSpeed * Mathf.PI * 2f + _phase) * _breath;
            transform.localScale = new Vector3(_baseScale.x * breath, _baseScale.y * (2f - breath), _baseScale.z * breath);
        }
    }
}
