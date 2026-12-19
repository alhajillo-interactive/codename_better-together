using BetterTogether.Audio;
using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// Jaws of a giant flytrap. Alone it pants and now and then snaps at nothing. When a <see cref="PlantToucher"/> comes near
    /// it stalks: the head follows the toucher, the jaws open wider and tremble (anticipation) and, if the toucher stays in reach,
    /// it lunges and bites, then shakes its head and slowly reopens. Local presentation only (no network state); gameplay that
    /// catches players will need a replicated trigger from the master.
    /// </summary>
    public class CarnivoreTrap : MonoBehaviour
    {
        [Tooltip("Upper jaw, hinged on its local X axis.")]
        [SerializeField] private Transform _upperJaw;
        [Tooltip("Lower jaw, hinged on its local X axis.")]
        [SerializeField] private Transform _lowerJaw;
        [Tooltip("Head that turns toward its target and lunges when it snaps. Optional.")]
        [SerializeField] private Transform _head;
        [Tooltip("Spatial cue of each snap of the jaws (a bite or a snap at nothing). May be empty.")]
        [SerializeField] private SoundCue _biteSfx;
        [Tooltip("Optional. 3D source on the head with the sound designer's whole bite take (a stalking growl, then the bite). It " +
                 "growls while the trap stalks someone and jumps to the bite on each snap, so the bite lands with the jaws. " +
                 "When set, Bite Sfx is not used.")]
        [SerializeField] private AudioSource _voice;
        [Tooltip("Second of the take where the stalking growl starts.")]
        [SerializeField, Min(0f)] private float _growlFrom = 1f;
        [Tooltip("Second of the take where the jaws close (the bite).")]
        [SerializeField, Min(0f)] private float _biteAt = 3.15f;
        [Tooltip("Volume of the take.")]
        [SerializeField, Range(0f, 1f)] private float _voiceVolume = 1f;
        [Tooltip("How far the head can turn to follow (degrees each side).")]
        [SerializeField, Min(0f)] private float _trackDegrees = 60f;
        [Tooltip("How fast the head follows (1/s).")]
        [SerializeField, Min(0f)] private float _trackSpeed = 2.2f;
        [Tooltip("Extra forward pitch of the head while the jaws are shut (degrees).")]
        [SerializeField] private float _lungeDegrees = 26f;
        [Tooltip("Opening of the upper jaw when relaxed (degrees).")]
        [SerializeField] private float _openDegrees = 38f;
        [Tooltip("Opening while stalking, as a multiple of the relaxed one.")]
        [SerializeField, Min(1f)] private float _stalkOpen = 1.4f;
        [Tooltip("Panting amplitude while open (degrees).")]
        [SerializeField, Min(0f)] private float _pantDegrees = 5f;
        [Tooltip("Distance (m, at scale 1) at which it starts stalking a toucher.")]
        [SerializeField, Min(0f)] private float _stalkRange = 6f;
        [Tooltip("Distance (m, at scale 1) at which it bites.")]
        [SerializeField, Min(0f)] private float _biteRange = 3.2f;
        [Tooltip("Seconds of trembling anticipation before a bite.")]
        [SerializeField, Min(0f)] private float _windup = 0.45f;
        [Tooltip("Seconds between idle snaps at nothing (random in this range).")]
        [SerializeField] private Vector2 _snapInterval = new(7f, 14f);
        [Tooltip("Seconds the jaws take to close in a snap.")]
        [SerializeField, Min(0.01f)] private float _snapTime = 0.09f;
        [Tooltip("Seconds the jaws stay shut (head shaking).")]
        [SerializeField, Min(0.01f)] private float _holdTime = 0.7f;
        [Tooltip("Seconds to reopen after a snap.")]
        [SerializeField, Min(0.01f)] private float _reopenTime = 1.4f;

        private Quaternion _upperBase;
        private Quaternion _lowerBase;
        private Quaternion _headBase;
        private Camera _camera;
        private LivingPlant _body;
        private float _yaw;
        private float _nextSnap;
        private float _snapStart = -100f;
        private float _stalkBlend;
        private float _windupStart = -1f;
        private bool _voiceBiting;

        private float Scale => Mathf.Max(transform.lossyScale.x, 0.1f);

        private void Awake()
        {
            if (_upperJaw != null)
                _upperBase = _upperJaw.localRotation;
            if (_lowerJaw != null)
                _lowerBase = _lowerJaw.localRotation;
            if (_head != null)
                _headBase = _head.localRotation;
            _body = GetComponent<LivingPlant>();
            _nextSnap = Time.time + Random.Range(_snapInterval.x, _snapInterval.y);
        }

        private void LateUpdate()
        {
            var now = Time.time;
            var since = now - _snapStart;
            var busy = since < _snapTime + _holdTime + _reopenTime;

            var target = PlantToucher.Nearest(transform.position, out var distance);
            var stalking = target != null && distance < _stalkRange * Scale;
            _stalkBlend = Mathf.MoveTowards(_stalkBlend, stalking && !busy ? 1f : 0f, Time.deltaTime * 2.5f);
            UpdateGrowl(stalking && !busy);

            if (!busy)
            {
                if (target != null && distance < _biteRange * Scale)
                {
                    if (_windupStart < 0f)
                        _windupStart = now;
                    else if (now - _windupStart >= _windup)
                        Snap(now, target.Point);
                }
                else
                {
                    _windupStart = -1f;
                    if (now >= _nextSnap)
                        Snap(now, transform.position + transform.forward * 2f);
                }
            }

            // 1 = relaxed open, 0 = shut.
            since = now - _snapStart;
            float open;
            if (since < _snapTime)
                open = 1f - since / _snapTime;
            else if (since < _snapTime + _holdTime)
                open = 0f;
            else
                open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((since - _snapTime - _holdTime) / _reopenTime));

            var windingUp = _windupStart >= 0f && !busy;
            var tremble = windingUp ? Mathf.Sin(now * 55f) * 3f : 0f;
            var pant = Mathf.Sin(now * (2.4f + _stalkBlend * 3f) + transform.position.x) * _pantDegrees * open;
            var angle = _openDegrees * open * Mathf.Lerp(1f, _stalkOpen, _stalkBlend) + pant + tremble;
            if (_upperJaw != null)
                _upperJaw.localRotation = _upperBase * Quaternion.Euler(-angle, 0f, 0f);
            if (_lowerJaw != null)
                _lowerJaw.localRotation = _lowerBase * Quaternion.Euler(angle * 0.35f, 0f, 0f);

            // While shut, the head shakes like a dog with a toy.
            var shake = since > _snapTime && since < _snapTime + _holdTime ? Mathf.Sin(since * 38f) * 9f * (1f - (since - _snapTime) / _holdTime) : 0f;
            // Idle heads point at the current prank (the forest is the gnomes' accomplice); a nearby player still wins.
            var focus = PrankFocus.Current != null && PrankFocus.Current.Target != null ? PrankFocus.Current.Target.position : (Vector3?)null;
            MoveHead(stalking ? target.Point : focus, open, windingUp, shake);
        }

        private void Snap(float now, Vector3 at)
        {
            _snapStart = now;
            if (_voice != null)
            {
                // Straight to the bite of the take, so it lands with the jaws (from the growl if it was playing).
                if (!_voice.isPlaying)
                    _voice.Play();
                _voice.time = Mathf.Max(0f, _biteAt - 0.05f);
                _voice.volume = _voiceVolume;
                _voiceBiting = true;
            }
            else
            {
                _biteSfx.PlayAt(_head != null ? _head.position : transform.position);
            }
            _windupStart = -1f;
            _nextSnap = now + _snapTime + _holdTime + _reopenTime + Random.Range(_snapInterval.x, _snapInterval.y);
            if (_body != null)
                _body.Kick(0.9f, at);
        }

        // The take's growl while stalking: it fades in from the growl, loops back before reaching the bite (only a snap plays the
        // bite) and fades out when nobody is near. A bite plays to its end.
        private void UpdateGrowl(bool stalking)
        {
            if (_voice == null)
                return;

            if (_voiceBiting)
            {
                if (_voice.isPlaying)
                    return;
                _voiceBiting = false;
            }

            if (stalking && !_voice.isPlaying)
            {
                _voice.volume = 0f;
                _voice.Play();
                _voice.time = _growlFrom;
            }

            if (!_voice.isPlaying)
                return;

            if (_voice.time >= _biteAt - 0.15f)
                _voice.time = _growlFrom;
            _voice.volume = Mathf.MoveTowards(_voice.volume, stalking ? _voiceVolume : 0f, Time.deltaTime * 3f);
            if (!stalking && _voice.volume <= 0f)
                _voice.Stop();
        }

        // The head follows its target (or the viewer when idle), rears back while winding up and throws itself forward on a bite.
        private void MoveHead(Vector3? target, float open, bool windingUp, float shake)
        {
            if (_head == null)
                return;
            if (_camera == null)
                _camera = Camera.main;

            var targetYaw = 0f;
            var look = target ?? (_camera != null ? _camera.transform.position : (Vector3?)null);
            if (look.HasValue && _head.parent != null)
            {
                var local = _head.parent.InverseTransformPoint(look.Value);
                targetYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -_trackDegrees, _trackDegrees);
            }

            _yaw = Mathf.LerpAngle(_yaw, targetYaw, 1f - Mathf.Exp(-_trackSpeed * Time.deltaTime));
            var pitch = _lungeDegrees * (1f - open) - (windingUp ? 14f : 0f);
            _head.localRotation = Quaternion.Euler(0f, _yaw + shake, 0f) * _headBase * Quaternion.Euler(pitch, 0f, 0f);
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
