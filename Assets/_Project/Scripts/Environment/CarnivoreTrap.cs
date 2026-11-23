using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// Jaws of a giant flytrap: they pant open and, every few seconds, snap shut and slowly reopen. Local presentation only
    /// (no network state); gameplay that reacts to players will need a replicated trigger from the master.
    /// </summary>
    public class CarnivoreTrap : MonoBehaviour
    {
        [Tooltip("Upper jaw, hinged on its local X axis.")]
        [SerializeField] private Transform _upperJaw;
        [Tooltip("Lower jaw, hinged on its local X axis.")]
        [SerializeField] private Transform _lowerJaw;
        [Tooltip("Head that turns toward the local camera and lunges when it snaps. Optional.")]
        [SerializeField] private Transform _head;
        [Tooltip("How far the head can turn to follow (degrees each side).")]
        [SerializeField, Min(0f)] private float _trackDegrees = 55f;
        [Tooltip("How fast the head follows (1/s).")]
        [SerializeField, Min(0f)] private float _trackSpeed = 1.6f;
        [Tooltip("Extra forward pitch of the head while the jaws are shut (degrees).")]
        [SerializeField] private float _lungeDegrees = 22f;
        [Tooltip("Opening of the upper jaw when relaxed (degrees).")]
        [SerializeField] private float _openDegrees = 38f;
        [Tooltip("Panting amplitude while open (degrees).")]
        [SerializeField, Min(0f)] private float _pantDegrees = 5f;
        [Tooltip("Seconds between snaps (random in this range).")]
        [SerializeField] private Vector2 _snapInterval = new(4f, 9f);
        [Tooltip("Seconds the jaws take to close in a snap.")]
        [SerializeField, Min(0.01f)] private float _snapTime = 0.12f;
        [Tooltip("Seconds the jaws stay shut, then take again to reopen.")]
        [SerializeField, Min(0.01f)] private float _holdTime = 0.6f;
        [Tooltip("Seconds to reopen after a snap.")]
        [SerializeField, Min(0.01f)] private float _reopenTime = 1.6f;

        private Quaternion _upperBase;
        private Quaternion _lowerBase;
        private Quaternion _headBase;
        private Camera _camera;
        private float _yaw;
        private float _nextSnap;
        private float _snapStart = -100f;

        private void Awake()
        {
            if (_upperJaw != null)
                _upperBase = _upperJaw.localRotation;
            if (_lowerJaw != null)
                _lowerBase = _lowerJaw.localRotation;
            if (_head != null)
                _headBase = _head.localRotation;
            _nextSnap = Time.time + Random.Range(_snapInterval.x, _snapInterval.y);
        }

        private void LateUpdate()
        {
            var now = Time.time;
            if (now >= _nextSnap)
            {
                _snapStart = now;
                _nextSnap = now + _snapTime + _holdTime + _reopenTime + Random.Range(_snapInterval.x, _snapInterval.y);
            }

            // 1 = relaxed open, 0 = shut.
            var since = now - _snapStart;
            float open;
            if (since < _snapTime)
                open = 1f - since / _snapTime;
            else if (since < _snapTime + _holdTime)
                open = 0f;
            else
                open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((since - _snapTime - _holdTime) / _reopenTime));

            var pant = Mathf.Sin(now * 2.4f + transform.position.x) * _pantDegrees * open;
            var angle = _openDegrees * open + pant;
            if (_upperJaw != null)
                _upperJaw.localRotation = _upperBase * Quaternion.Euler(-angle, 0f, 0f);
            if (_lowerJaw != null)
                _lowerJaw.localRotation = _lowerBase * Quaternion.Euler(angle * 0.35f, 0f, 0f);
            TrackAndLunge(open);
        }

        // The head turns toward the viewer (it feels watched back) and throws itself forward on each snap.
        private void TrackAndLunge(float open)
        {
            if (_head == null)
                return;
            if (_camera == null)
                _camera = Camera.main;

            var targetYaw = 0f;
            if (_camera != null && _head.parent != null)
            {
                var local = _head.parent.InverseTransformPoint(_camera.transform.position);
                targetYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -_trackDegrees, _trackDegrees);
            }

            _yaw = Mathf.LerpAngle(_yaw, targetYaw, 1f - Mathf.Exp(-_trackSpeed * Time.deltaTime));
            _head.localRotation = Quaternion.Euler(0f, _yaw, 0f) * _headBase * Quaternion.Euler(_lungeDegrees * (1f - open), 0f, 0f);
        }

#if UNITY_EDITOR
        /// <summary>Editor only: wires the jaws the level builder creates.</summary>
        public void Configure(Transform upperJaw, Transform lowerJaw, Transform head, float openDegrees)
        {
            _upperJaw = upperJaw;
            _lowerJaw = lowerJaw;
            _head = head;
            _openDegrees = openDegrees;
        }
#endif
    }
}
