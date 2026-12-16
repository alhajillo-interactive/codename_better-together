using Unity.Cinemachine;
using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// Local focus zoom for the camper: while focusing, the field of view narrows and mouse look slows down.
    /// It moves <see cref="CameraPunch.BaseFieldOfView"/>, so punches still add on top.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera), typeof(CameraPunch))]
    [DefaultExecutionOrder(-160)]
    public class CameraFocus : MonoBehaviour
    {
        [Tooltip("Field of view while focusing; the normal one is the camera lens.")]
        [SerializeField] private float _focusFov = 35f;
        [Tooltip("Seconds to ease between normal and focused.")]
        [SerializeField] private float _transitionTime = 0.2f;
        [Tooltip("Mouse sensitivity multiplier while focusing.")]
        [Range(0.1f, 1f)]
        [SerializeField] private float _focusSensitivity = 0.3f;

        private CameraPunch _punch;
        private float _normalFov;
        private float _blend;
        private bool _focused;

        // Every camera rig that is loaded. The outside world is loaded behind the lobby house with its own rig switched off,
        // so the enabled rig is returned first.
        private static readonly System.Collections.Generic.List<CameraFocus> Rigs = new();
        public static CameraFocus Instance
        {
            get
            {
                for (var i = Rigs.Count - 1; i >= 0; i--)
                    if (Rigs[i] != null && Rigs[i].isActiveAndEnabled) return Rigs[i];
                return Rigs.Count > 0 ? Rigs[Rigs.Count - 1] : null;
            }
        }

        /// <summary>0..1 eased focus amount (0 normal, 1 fully focused), for HUD effects.</summary>
        public float Amount { get; private set; }

        private void Awake()
        {
            Rigs.Remove(this);
            Rigs.Add(this);
            _punch = GetComponent<CameraPunch>();
            _normalFov = GetComponent<CinemachineCamera>().Lens.FieldOfView;
        }

        private void OnDestroy()
        {
            Rigs.Remove(this);
        }

        /// <summary>Starts or ends the focus zoom; call it every frame with the current state.</summary>
        public void SetFocused(bool focused) => _focused = focused;

        private void LateUpdate()
        {
            var wanted = _focused ? 1f : 0f;
            _blend = _transitionTime > 0f ? Mathf.MoveTowards(_blend, wanted, Time.deltaTime / _transitionTime) : wanted;

            var eased = 1f - (1f - _blend) * (1f - _blend);
            Amount = eased;
            _punch.BaseFieldOfView = Mathf.Lerp(_normalFov, _focusFov, eased);
            if (FirstPersonCamera.Instance != null)
                FirstPersonCamera.Instance.SensitivityScale = Mathf.Lerp(1f, _focusSensitivity, eased);
        }
    }
}
