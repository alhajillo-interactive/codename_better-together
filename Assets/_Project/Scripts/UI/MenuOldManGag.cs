using BetterTogether.Cinematics;
using UnityEngine;

namespace BetterTogether.UI
{
    /// <summary>
    /// The camper of the main menu (local presentation, no network): sitting glued to his phone, held at arm's length because
    /// he cannot see it. The <see cref="IntroPuppet"/> has no update of its own and hides the phone when play starts, so this
    /// poses it. Still by default (one frame of the pose at start); with Animate on, he also lowers the phone every few
    /// seconds and looks around suspiciously. Allocation free.
    /// </summary>
    public class MenuOldManGag : MonoBehaviour
    {
        [Tooltip("The camper's puppet (Campista_Intro).")]
        [SerializeField] private IntroPuppet _puppet;
        [Tooltip("Off: a still pose. On: the phone / look-around loop.")]
        [SerializeField] private bool _animate;
        [Tooltip("Time of the phone pose used for the still frame (seconds into the pose).")]
        [SerializeField] private float _stillTime = 1f;
        [Tooltip("Seconds glued to the phone between two looks around.")]
        [Min(0.5f)] [SerializeField] private float _phoneSeconds = 7f;
        [Tooltip("Seconds of the suspicious look around.")]
        [Min(0.5f)] [SerializeField] private float _lookSeconds = 2.4f;
        [Tooltip("How far the head swings left and right while he looks around (degrees).")]
        [SerializeField] private float _lookYaw = 50f;
        [Tooltip("Head tilt while he looks around: chin a little up, peering over the glasses (degrees).")]
        [SerializeField] private float _lookPitch = -6f;
        [Tooltip("How much the phone arm drops while he looks around (degrees).")]
        [SerializeField] private float _armDrop = 35f;

        private float _clock;

        private void Start()
        {
            if (!_animate)
                Pose(_stillTime);
        }

        private void Update()
        {
            if (!_animate)
                return;
            _clock += Time.deltaTime;
            Pose(_clock);
        }

        /// <summary>Poses one frame (the editor builder uses it for the scene's still).</summary>
        public void Preview(float time) => Pose(time);

        private void Pose(float time)
        {
            if (_puppet == null)
                return;

            _puppet.Evaluate(PuppetPose.Phone, time);
            if (!_animate || _puppet.Head == null)
                return;

            var phase = time % (_phoneSeconds + _lookSeconds);
            if (phase < _phoneSeconds)
                return;

            // Ease in and out of the look so it never snaps.
            var u = (phase - _phoneSeconds) / _lookSeconds;
            var weight = Mathf.Sin(u * Mathf.PI);
            var swing = Mathf.Sin(u * Mathf.PI * 2f) * _lookYaw;
            var head = _puppet.Head;
            head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(_lookPitch, swing, 0f), weight);
            var arm = head.parent != null ? head.parent.Find("BrazoD") : null;
            if (arm != null)
                arm.localRotation *= Quaternion.Euler(_armDrop * weight, 0f, 0f);
        }
    }
}
