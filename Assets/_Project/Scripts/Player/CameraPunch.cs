using Unity.Cinemachine;
using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// Short additive kicks on the scene camera's field of view and roll, decaying with an ease-out.
    /// A new punch replaces the running one only if it is stronger than what is left of it.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    [DefaultExecutionOrder(-150)]
    public class CameraPunch : MonoBehaviour
    {
        private struct Punch
        {
            public float Amplitude;
            public float Duration;
            public float Elapsed;

            public float Value
            {
                get
                {
                    if (Duration <= 0f || Elapsed >= Duration)
                        return 0f;

                    var remaining = 1f - Elapsed / Duration;
                    return Amplitude * remaining * remaining;
                }
            }

            public void Start(float amplitude, float duration)
            {
                if (Mathf.Abs(amplitude) < Mathf.Abs(Value))
                    return;

                Amplitude = amplitude;
                Duration = duration;
                Elapsed = 0f;
            }
        }

        // Every camera rig that is loaded. The outside world is loaded behind the lobby house with its own rig switched off,
        // so the enabled rig is returned first.
        private static readonly System.Collections.Generic.List<CameraPunch> Rigs = new();
        public static CameraPunch Instance
        {
            get
            {
                for (var i = Rigs.Count - 1; i >= 0; i--)
                    if (Rigs[i] != null && Rigs[i].isActiveAndEnabled) return Rigs[i];
                return Rigs.Count > 0 ? Rigs[Rigs.Count - 1] : null;
            }
        }

        /// <summary>Field of view the punches add to; <see cref="CameraFocus"/> moves it for the focus zoom.</summary>
        public float BaseFieldOfView { get; set; }

        private CinemachineCamera _camera;
        private float _baseDutch;
        private Punch _fov;
        private Punch _roll;

        private void Awake()
        {
            Rigs.Remove(this);
            Rigs.Add(this);
            _camera = GetComponent<CinemachineCamera>();
            BaseFieldOfView = _camera.Lens.FieldOfView;
            _baseDutch = _camera.Lens.Dutch;
        }

        private void OnDestroy()
        {
            Rigs.Remove(this);
        }

        /// <summary>Widens (positive) or narrows the field of view by <paramref name="degrees"/>, easing back to normal.</summary>
        public void PunchFov(float degrees, float duration) => _fov.Start(degrees, duration);

        /// <summary>Tilts the camera by <paramref name="degrees"/> (sign picks the side), easing back to level.</summary>
        public void PunchRoll(float degrees, float duration) => _roll.Start(degrees, duration);

        private void LateUpdate()
        {
            _fov.Elapsed += Time.deltaTime;
            _roll.Elapsed += Time.deltaTime;
            _camera.Lens.FieldOfView = BaseFieldOfView + _fov.Value;
            _camera.Lens.Dutch = _baseDutch + _roll.Value;
        }
    }
}
