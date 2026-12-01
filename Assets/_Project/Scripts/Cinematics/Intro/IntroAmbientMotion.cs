using UnityEngine;

namespace BetterTogether.Cinematics.Intro
{
    /// <summary>
    /// Small life for the intro's sets: a grazing head that bobs, wings that flap, a bird or condor that circles, a cloud or
    /// smoke that drifts. Pure presentation driven by its own time and a phase, no allocations per frame, no network.
    /// </summary>
    public class IntroAmbientMotion : MonoBehaviour
    {
        public enum Kind
        {
            /// <summary>Rocks around the local X axis (grazing heads, nodding).</summary>
            Bob,
            /// <summary>Rocks around the local Z axis (wings, tails).</summary>
            Flap,
            /// <summary>Circles around its start point in the horizontal plane, facing where it goes (birds, condor).</summary>
            Orbit,
            /// <summary>Slides back and forth along local X (clouds, smoke, a wandering butterfly).</summary>
            Drift,
        }

        [Tooltip("What kind of motion.")]
        [SerializeField] private Kind _kind = Kind.Bob;
        [Tooltip("Angle (degrees) for Bob and Flap; radius (m) for Orbit; distance (m) for Drift.")]
        [SerializeField] private float _amount = 10f;
        [Tooltip("Cycles per second (Orbit: laps per second).")]
        [SerializeField] private float _speed = 0.5f;
        [Tooltip("Phase offset (0..1) so neighbours do not move in step.")]
        [SerializeField] private float _phase;
        [Tooltip("Gentle up-and-down (m) added while orbiting or drifting.")]
        [SerializeField] private float _bounce;

        private Vector3 _position;
        private Quaternion _rotation;
        private bool _captured;

        private void OnEnable()
        {
            if (_captured)
                return;
            _captured = true;
            _position = transform.localPosition;
            _rotation = transform.localRotation;
        }

        private void Update()
        {
            var t = (Time.time * _speed + _phase) * Mathf.PI * 2f;
            switch (_kind)
            {
                case Kind.Bob:
                    // Mostly down (grazing), a quick look up now and then.
                    var nod = Mathf.Sin(t) * 0.5f + 0.5f;
                    transform.localRotation = _rotation * Quaternion.Euler(_amount * nod * nod, 0f, 0f);
                    break;
                case Kind.Flap:
                    transform.localRotation = _rotation * Quaternion.Euler(0f, 0f, Mathf.Sin(t) * _amount);
                    break;
                case Kind.Orbit:
                {
                    var offset = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)) * _amount;
                    transform.localPosition = _position + offset + Vector3.up * (Mathf.Sin(t * 2.3f) * _bounce);
                    var heading = new Vector3(-Mathf.Sin(t), 0f, Mathf.Cos(t)) * Mathf.Sign(_speed == 0f ? 1f : _speed);
                    transform.localRotation = Quaternion.LookRotation(heading, Vector3.up) * Quaternion.Euler(0f, 0f, -12f);
                    break;
                }
                case Kind.Drift:
                    transform.localPosition = _position + transform.localRotation * Vector3.right * (Mathf.Sin(t) * _amount)
                                              + Vector3.up * (Mathf.Sin(t * 1.7f) * _bounce);
                    break;
            }
        }

#if UNITY_EDITOR
        /// <summary>Editor only: wiring from the intro scene builder.</summary>
        public void Configure(Kind kind, float amount, float speed, float phase, float bounce = 0f)
        {
            _kind = kind;
            _amount = amount;
            _speed = speed;
            _phase = phase;
            _bounce = bounce;
        }
#endif
    }
}
