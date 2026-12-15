using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// The shafts of light that rise over the burrow's paintings: each ray sways a little around its foot and breathes in width,
    /// out of step with the others, so the light feels alive. Local presentation only (no network state), no allocations per frame.
    /// </summary>
    public sealed class LightShaftSway : MonoBehaviour
    {
        [Tooltip("The rays (children), each pivoting at its foot.")]
        [SerializeField] private Transform[] _rays;
        [Tooltip("Sway of each ray around its foot (degrees).")]
        [SerializeField] private float _swayDegrees = 2.5f;
        [Tooltip("Width breathing of each ray (fraction of its width).")]
        [SerializeField] private float _breath = 0.18f;
        [Tooltip("Base speed of the sway (radians per second); each ray runs a little faster or slower.")]
        [SerializeField] private float _speed = 0.7f;

        private Quaternion[] _baseRotation;
        private Vector3[] _baseScale;

        /// <summary>Editor builder hook.</summary>
        public void Configure(Transform[] rays, float swayDegrees, float breath, float speed)
        {
            _rays = rays;
            _swayDegrees = swayDegrees;
            _breath = breath;
            _speed = speed;
        }

        private void Awake()
        {
            if (_rays == null)
                return;
            _baseRotation = new Quaternion[_rays.Length];
            _baseScale = new Vector3[_rays.Length];
            for (var i = 0; i < _rays.Length; i++)
            {
                if (_rays[i] == null)
                    continue;
                _baseRotation[i] = _rays[i].localRotation;
                _baseScale[i] = _rays[i].localScale;
            }
        }

        private void Update()
        {
            if (_rays == null || _baseRotation == null)
                return;
            var t = Time.time;
            for (var i = 0; i < _rays.Length; i++)
            {
                var ray = _rays[i];
                if (ray == null)
                    continue;
                var phase = i * 1.93f;
                var speed = _speed * (0.8f + 0.13f * i);
                ray.localRotation = _baseRotation[i] * Quaternion.Euler(0f, 0f, Mathf.Sin(t * speed + phase) * _swayDegrees);
                var s = _baseScale[i];
                ray.localScale = new Vector3(s.x * (1f + _breath * Mathf.Sin(t * speed * 1.7f + phase * 0.6f)), s.y, s.z);
            }
        }
    }
}
