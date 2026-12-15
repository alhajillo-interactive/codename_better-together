using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// Presentation only (no network): a glint that runs once round a gilded frame, then rests, so the burrow's paintings shine.
    /// It moves its own transform along a closed path in the parent's local space and swells in and out over the run.
    /// </summary>
    public sealed class FrameGlint : MonoBehaviour
    {
        [Tooltip("Closed path round the frame, in the parent's local space.")]
        [SerializeField] private Vector3[] _path;
        [Tooltip("Speed of the glint along the frame, in metres per second.")]
        [SerializeField] private float _speed = 1.6f;
        [Tooltip("Seconds of rest between two runs.")]
        [SerializeField] private float _rest = 3.5f;
        [Tooltip("Seconds added to the clock, so the paintings don't shine all at once.")]
        [SerializeField] private float _offset;

        private float[] _lengths;
        private float _total;

        /// <summary>Editor builder hook.</summary>
        public void Configure(Vector3[] path, float offset)
        {
            _path = path;
            _offset = offset;
            // Parked on the frame and hidden until it runs (the editor and the review sheets don't run Update).
            if (path != null && path.Length > 0)
                transform.localPosition = path[0];
            transform.localScale = Vector3.zero;
        }

        private void Awake()
        {
            if (_path == null || _path.Length < 2)
            {
                enabled = false;
                return;
            }

            _lengths = new float[_path.Length];
            for (var i = 0; i < _path.Length; i++)
            {
                _total += Vector3.Distance(_path[i], _path[(i + 1) % _path.Length]);
                _lengths[i] = _total;
            }
        }

        private void Update()
        {
            var run = _total / _speed;
            var t = Mathf.Repeat(Time.time + _offset, run + _rest);
            if (t > run)
            {
                transform.localScale = Vector3.zero;
                return;
            }

            var along = t * _speed;
            var i = 0;
            while (i < _lengths.Length - 1 && _lengths[i] < along)
                i++;
            var start = i == 0 ? 0f : _lengths[i - 1];
            var segment = _lengths[i] - start;
            var k = segment > 0f ? (along - start) / segment : 0f;
            transform.localPosition = Vector3.Lerp(_path[i], _path[(i + 1) % _path.Length], k);
            transform.localScale = Vector3.one * Mathf.Sin(t / run * Mathf.PI);
        }
    }
}
