using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// Marks a point of interest so players can find it from across the clearing: a floating icon that bobs and turns, and a
    /// ground ring that breathes. Local presentation only (no network state); a prank system can call <see cref="SetActive"/>
    /// to light only the current objective.
    /// </summary>
    public class PrankBeacon : MonoBehaviour
    {
        [Tooltip("Floating icon above the spot.")]
        [SerializeField] private Transform _icon;
        [Tooltip("Ring on the ground around the spot.")]
        [SerializeField] private Transform _ring;
        [Tooltip("Light beam, hidden when the beacon is not active.")]
        [SerializeField] private GameObject _beam;
        [Tooltip("Bob height of the icon (m).")]
        [SerializeField, Min(0f)] private float _bob = 0.12f;
        [Tooltip("Icon turns per second.")]
        [SerializeField] private float _spin = 0.35f;

        private Vector3 _iconBase;
        private Vector3 _ringScale;
        private float _phase;

        private void Awake()
        {
            if (_icon != null)
                _iconBase = _icon.localPosition;
            if (_ring != null)
                _ringScale = _ring.localScale;
            _phase = transform.position.x * 0.7f + transform.position.z * 0.3f;
        }

        /// <summary>Shows or hides the whole beacon (for "only the current objective" lighting).</summary>
        public void SetActive(bool active) => gameObject.SetActive(active);

        private void LateUpdate()
        {
            var t = Time.time;
            if (_icon != null)
            {
                _icon.localPosition = _iconBase + Vector3.up * Mathf.Sin(t * 2f + _phase) * _bob;
                _icon.localRotation = Quaternion.Euler(0f, t * _spin * 360f, 0f) * Quaternion.Euler(0f, 0f, 45f);
            }

            if (_ring != null)
            {
                var pulse = 1f + Mathf.Sin(t * 3f + _phase) * 0.08f;
                _ring.localScale = new Vector3(_ringScale.x * pulse, _ringScale.y, _ringScale.z * pulse);
            }
        }

#if UNITY_EDITOR
        /// <summary>Editor only: wiring from the level dressing.</summary>
        public void Configure(Transform icon, Transform ring, GameObject beam)
        {
            _icon = icon;
            _ring = ring;
            _beam = beam;
        }
#endif
    }
}
