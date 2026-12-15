using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.Diagnostics
{
    /// <summary>
    /// Look-dev only (Scenes/V2/StyleTest): walks a character model through the set so the reactive vegetation can be felt
    /// without the network stack. WASD to move, Shift to run, Space to hop, right mouse or Q/E to orbit. With autopilot on it
    /// loops through waypoints until a movement key is pressed. Flat ground; collides with walls when a CharacterController is
    /// present. Not used in matches.
    /// </summary>
    public class StyleTestWalker : MonoBehaviour
    {
        [Tooltip("Visual model; it bobs, leans and squashes, the root only moves.")]
        [SerializeField] private Transform _body;
        [Tooltip("Walk speed (m/s).")]
        [SerializeField, Min(0f)] private float _walkSpeed = 3.2f;
        [Tooltip("Run speed (m/s).")]
        [SerializeField, Min(0f)] private float _runSpeed = 6.5f;
        [Tooltip("Hop take-off speed (m/s).")]
        [SerializeField, Min(0f)] private float _hopSpeed = 4.5f;
        [Tooltip("Camera distance behind the character (m).")]
        [SerializeField, Min(1f)] private float _cameraDistance = 5.5f;
        [Tooltip("Camera height above the character (m).")]
        [SerializeField] private float _cameraHeight = 2.3f;
        [Tooltip("Drive the main camera. Off for fixed look-dev shots.")]
        [SerializeField] private bool _controlCamera = true;
        [Tooltip("Walk the waypoints on its own until a key is pressed.")]
        [SerializeField] private bool _autopilot;
        [Tooltip("Autopilot route, looped.")]
        [SerializeField] private Vector3[] _waypoints = System.Array.Empty<Vector3>();

        private Camera _camera;
        private CharacterController _controller;
        private Vector3 _velocity;
        private float _height;
        private float _verticalSpeed;
        private float _orbit;
        private float _stride;
        private float _squash;
        private float _squashVelocity;
        private int _waypoint;
        private Quaternion _bodyBase;
        private Vector3 _bodyScale;
        private Vector3 _bodyOffset;

        public bool ControlCamera
        {
            get => _controlCamera;
            set => _controlCamera = value;
        }

        public bool Autopilot
        {
            get => _autopilot;
            set => _autopilot = value;
        }

        private void Awake()
        {
            _camera = Camera.main;
            _controller = GetComponent<CharacterController>();
            if (_body != null)
            {
                _bodyBase = _body.localRotation;
                _bodyScale = _body.localScale;
                _bodyOffset = _body.localPosition;
            }

            if (_camera != null)
                _orbit = _camera.transform.eulerAngles.y;
        }

        private void Update()
        {
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;

            var input = Vector2.zero;
            var run = false;
            if (keyboard != null)
            {
                input = new Vector2((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0), (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
                run = keyboard.leftShiftKey.isPressed;
                _orbit += ((keyboard.eKey.isPressed ? 1 : 0) - (keyboard.qKey.isPressed ? 1 : 0)) * 90f * dt;
                if (keyboard.spaceKey.wasPressedThisFrame && _height <= 0f)
                    _verticalSpeed = _hopSpeed;
            }

            if (mouse != null && mouse.rightButton.isPressed)
                _orbit += mouse.delta.ReadValue().x * 0.2f;

            var wish = Vector3.zero;
            if (input.sqrMagnitude > 0f)
            {
                _autopilot = false;
                var yaw = Quaternion.Euler(0f, _orbit, 0f);
                wish = yaw * new Vector3(input.x, 0f, input.y).normalized * (run ? _runSpeed : _walkSpeed);
            }
            else if (_autopilot && _waypoints.Length > 0)
            {
                var to = _waypoints[_waypoint] - transform.position;
                to.y = 0f;
                if (to.magnitude < 0.4f)
                    _waypoint = (_waypoint + 1) % _waypoints.Length;
                wish = to.normalized * _walkSpeed * 1.2f;
            }

            _velocity = Vector3.MoveTowards(_velocity, wish, 18f * dt);
            if (_controller != null)
            {
                _controller.Move(_velocity * dt + Vector3.down * 2f * dt);
                _velocity = new Vector3(_controller.velocity.x, 0f, _controller.velocity.z).magnitude < _velocity.magnitude * 0.3f ? _velocity * 0.5f : _velocity;
            }
            else
            {
                transform.position += _velocity * dt;
            }

            // Hop: plain ballistic arc on flat ground; landing squashes the body.
            if (_height > 0f || _verticalSpeed > 0f)
            {
                _verticalSpeed -= 14f * dt;
                _height += _verticalSpeed * dt;
                if (_height <= 0f)
                {
                    _height = 0f;
                    _squashVelocity -= Mathf.Abs(_verticalSpeed) * 0.9f;
                    _verticalSpeed = 0f;
                }
            }

            AnimateBody(dt);
        }

        private void AnimateBody(float dt)
        {
            if (_body == null)
                return;

            var speed = new Vector3(_velocity.x, 0f, _velocity.z).magnitude;
            if (speed > 0.1f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_velocity.normalized), 1f - Mathf.Exp(-12f * dt));

            // Stride bob and squash spring: alive even without an animator.
            _stride += speed * dt * 2.6f;
            var moving = Mathf.Clamp01(speed / _walkSpeed);
            var bob = Mathf.Abs(Mathf.Sin(_stride)) * 0.09f * moving;
            _squashVelocity += (-160f * _squash - 10f * _squashVelocity) * dt;
            _squash += _squashVelocity * dt;
            var stretch = 1f + Mathf.Clamp(_squash, -0.3f, 0.3f) + Mathf.Clamp(_verticalSpeed * 0.02f, -0.1f, 0.12f) - (bob < 0.02f ? 0.04f * moving : 0f);
            var wide = 1f / Mathf.Sqrt(Mathf.Max(stretch, 0.5f));
            _body.localScale = new Vector3(_bodyScale.x * wide, _bodyScale.y * stretch, _bodyScale.z * wide);
            _body.localPosition = _bodyOffset + Vector3.up * (_height + bob);
            var lean = Mathf.Clamp(speed * 2.2f, 0f, 14f);
            var waddle = Mathf.Sin(_stride) * 6f * moving;
            _body.localRotation = Quaternion.Euler(lean, 0f, waddle) * _bodyBase;
        }

        private void LateUpdate()
        {
            if (!_controlCamera || _camera == null)
                return;

            var yaw = Quaternion.Euler(0f, _orbit, 0f);
            var focus = transform.position + Vector3.up * 1.1f;
            var wanted = focus - yaw * Vector3.forward * _cameraDistance + Vector3.up * (_cameraHeight - 1.1f);
            // Keep the camera out of walls: pull it in front of whatever is between it and the character.
            var toCamera = wanted - focus;
            if (Physics.SphereCast(focus, 0.25f, toCamera.normalized, out var hit, toCamera.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && (_controller == null || hit.collider != _controller))
                wanted = focus + toCamera.normalized * Mathf.Max(hit.distance - 0.1f, 0.5f);
            var camera = _camera.transform;
            camera.position = Vector3.Lerp(camera.position, wanted, 1f - Mathf.Exp(-6f * Time.deltaTime));
            camera.rotation = Quaternion.LookRotation(focus - camera.position);
        }

#if UNITY_EDITOR
        /// <summary>Editor only: wiring from the style test builder.</summary>
        public void Configure(Transform body, Vector3[] waypoints, bool autopilot)
        {
            _body = body;
            _waypoints = waypoints;
            _autopilot = autopilot;
        }
#endif
    }
}
