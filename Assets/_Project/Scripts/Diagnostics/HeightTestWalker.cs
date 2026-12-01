using BetterTogether.Environment;
using BetterTogether.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.Diagnostics
{
    /// <summary>
    /// Look-dev only (Scenes/V2/Alturas): one person tests the height blockout as a gnome or the camper, with real jumps and keys
    /// that fake the cooperative moves (tower, boost, throw) at their design heights. Not networked, not used in matches.
    /// WASD move, Shift run, Space jump, 1 tower-of-2 jump, 2 tower-of-3 jump, F boost, G thrown, Tab gnome/camper; camera: RMB drag
    /// orbits freely (yaw and pitch), wheel zooms, Q/E turn.
    /// Reactions (gnome): K kicked (dizzy 2.5 s), X stone on/off, L laugh; skid, dash, fidget and landing weight come by themselves.
    /// Gesture preview (gnome): H boost a partner, J throw the rider, B taunt, T stand on a tower, Y carry someone (T/Y toggle).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class HeightTestWalker : MonoBehaviour
    {
        private const float Gravity = 20f;

        [System.Serializable]
        private struct Profile
        {
            [Tooltip("Visual model for this role.")] public GameObject Body;
            [Tooltip("Capsule height (m).")] public float Height;
            [Tooltip("Capsule radius (m).")] public float Radius;
            [Tooltip("Walk speed (m/s).")] public float Walk;
            [Tooltip("Run speed (m/s).")] public float Run;
            [Tooltip("Jump height (m).")] public float Jump;
            [Tooltip("Camera distance (m).")] public float CameraDistance;
            [Tooltip("Contact skin (m). Unity's default 0.08 lifts a 0.5 m gnome visibly off the ground.")] public float Skin;
        }

        [Tooltip("Gnome role (design: jump 0.5 m, run 3.5 m/s).")]
        [SerializeField] private Profile _gnome;
        [Tooltip("Camper role (design: jump 1 m, run 5 m/s).")]
        [SerializeField] private Profile _camper;
        [Tooltip("Jump from the top of a tower of 2 reaches this height above the ground (m).")]
        [SerializeField] private float _tower2 = 0.85f + 0.08f;
        [Tooltip("Jump from the top of a tower of 3 (m).")]
        [SerializeField] private float _tower3 = 1.25f + 0.08f;
        [Tooltip("Boost: a partner pushes you up this high (m).")]
        [SerializeField] private float _boost = 1.2f + 0.08f;
        [Tooltip("Throw: apex height (m).")]
        [SerializeField] private float _throwHeight = 2.5f;
        [Tooltip("Throw: horizontal distance (m).")]
        [SerializeField] private float _throwDistance = 4f;

        [Header("Camera")]
        [Tooltip("Mouse orbit speed while holding the right button (degrees per pixel).")]
        [SerializeField] private float _mouseSensitivity = 0.2f;
        [Tooltip("Pitch when the scene starts (degrees above the horizon; 24 matches the old fixed view).")]
        [SerializeField] private float _startPitch = 24f;
        [Tooltip("Lowest pitch (degrees): negative looks up at the character from below its head.")]
        [SerializeField] private float _minPitch = -20f;
        [Tooltip("Highest pitch (degrees): near 90 is a top-down view.")]
        [SerializeField] private float _maxPitch = 80f;
        [Tooltip("Mouse wheel zoom step (fraction of the role's camera distance per notch).")]
        [SerializeField] private float _zoomStep = 0.1f;
        [Tooltip("Closest zoom (fraction of the role's camera distance).")]
        [SerializeField] private float _minZoom = 0.35f;
        [Tooltip("Farthest zoom (fraction of the role's camera distance).")]
        [SerializeField] private float _maxZoom = 3f;
        [Tooltip("Lowest the camera may get above the ground under it (m).")]
        [SerializeField] private float _groundClearance = 0.15f;
        [Tooltip("A wall between the character and the camera never pulls it closer than this fraction of the wanted distance; " +
                 "past that the camera goes through (backfaces are culled, so the wall vanishes instead of filling the screen).")]
        [Range(0f, 1f)] [SerializeField] private float _minPullIn = 0.65f;
        [Tooltip("Solid props whose largest size is below this (m) never pull the camera in (stones, mushrooms, decoration).")]
        [SerializeField] private float _ignoreSmallerThan = 0.8f;
        [Tooltip("How fast the camera distance follows when pulled in by a wall (1/s); lower is softer.")]
        [SerializeField] private float _pullInSpeed = 4f;
        [Tooltip("How fast the camera distance recovers when the wall is gone (1/s).")]
        [SerializeField] private float _pullOutSpeed = 2f;
        [Tooltip("Low framing starts below this pitch (degrees) and is full at the lowest pitch.")]
        [SerializeField] private float _lowFramingFrom = 10f;
        [Tooltip("At the lowest pitch the camera looks this many character heights above the focus, so the character sits low in the frame.")]
        [SerializeField] private float _lowLookUp = 1f;
        [Tooltip("At the lowest pitch the camera distance is multiplied by this.")]
        [Range(0.3f, 1f)] [SerializeField] private float _lowDistance = 0.9f;
        [Tooltip("At the lowest pitch the field of view opens by this many degrees.")]
        [SerializeField] private float _lowFovBoost = 10f;

        private static readonly int MovementId = Animator.StringToHash("Movement");
        private static readonly int JumpId = Animator.StringToHash("IsJump");
        private static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");
        private static readonly int BoostId = Animator.StringToHash("Boost");
        private static readonly int ThrowId = Animator.StringToHash("Throw");
        private static readonly int ThrownId = Animator.StringToHash("Thrown");
        private static readonly int TowerBaseId = Animator.StringToHash("TowerBase");
        private static readonly int TowerTopId = Animator.StringToHash("TowerTop");
        private static readonly int TauntId = Animator.StringToHash("Taunt");
        private static readonly int StunId = Animator.StringToHash("IsStun");
        private static readonly int StatueId = Animator.StringToHash("IsStatue");
        private static readonly int TowerLoadId = Animator.StringToHash("TowerLoad");
        private GnomeCartoonCues _cues;
        private float _stunUntil;
        private bool _stone;
        private int _towerLoad;

        private CharacterController _controller;
        private Animator _gnomeAnimator;
        private Animator _camperAnimator;
        private float _lastY;
        private float _airTime;
        private readonly RaycastHit[] _cameraHits = new RaycastHit[16];
        private Camera _camera;
        private bool _isCamper;
        private float _verticalSpeed;
        private Vector3 _airVelocity;
        private Vector3 _velocity;
        private float _orbit;
        private float _pitch;
        private float _zoom = 1f;
        private float _cameraDistance = -1f;
        private float _baseFov;
        private float _bestHeight;
        private bool _towerTop;
        private bool _towerBase;

        private Profile Current => _isCamper ? _camper : _gnome;

        /// <summary>True while testing as the camper.</summary>
        public bool IsCamper => _isCamper;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (_gnome.Body != null)
            {
                _gnomeAnimator = _gnome.Body.GetComponentInChildren<Animator>(true);
                if (!_gnome.Body.TryGetComponent(out _cues))
                    _cues = _gnome.Body.AddComponent<GnomeCartoonCues>();
#if UNITY_EDITOR
                GnomeCartoonFx.ShowGnomeWordsToEveryone = true; // look-dev: no network roles here
                if (!_gnome.Body.TryGetComponent<GnomeCartoonFx>(out _))
                {
                    static Material Load(string name) => UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/V2/{name}.mat");
                    _gnome.Body.AddComponent<GnomeCartoonFx>().UseAssets(Load("M2_FxPolvo"), Load("M2_FxGota"), Load("M2_FxImpacto"), Load("M2_FxEstela"),
                        UnityEditor.AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/_Project/Fonts/LilitaOne/LilitaOne-Regular SDF.asset"),
                        UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Fonts/LilitaOne/LilitaOne-Regular SDF Outline.mat"));
                    if (!_gnome.Body.TryGetComponent<GnomeSecondaryRig>(out _))
                        _gnome.Body.AddComponent<GnomeSecondaryRig>().UseData(
                            UnityEditor.AssetDatabase.LoadAssetAtPath<GnomeRigData>("Assets/_Project/Models/GnomoAnimation/V2/Rig/GnomoHuesosSecundarios.asset"));
                    _gnome.Body.GetComponent<GnomeCartoonFx>().UseExtraAssets(Load("M2_FxNota"), Load("M2_FxEsfuerzo"), Load("M2_FxEstrellita"), Load("M2_FxRaya"));
                }
#endif
            }
            if (_camper.Body != null)
                _camperAnimator = _camper.Body.GetComponentInChildren<Animator>(true);
            _lastY = transform.position.y;
            _camera = Camera.main;
            if (_camera != null)
                _baseFov = _camera.fieldOfView;
            _pitch = _startPitch;
            ApplyProfile();
        }

        private void ApplyProfile()
        {
            var p = Current;
            // Fit the capsule to the model: as tall as the model. A grounded controller rests its capsule one skin width above the
            // surface, so the capsule is raised by that width over the pivot and the model's feet (at the pivot) touch the ground.
            _controller.skinWidth = Mathf.Max(p.Skin, 0.005f);
            _controller.height = p.Height;
            _controller.radius = p.Radius;
            _controller.center = new Vector3(0f, p.Height * 0.5f + _controller.skinWidth, 0f);
            _controller.stepOffset = Mathf.Min(0.2f, p.Height * 0.3f);
            if (TryGetComponent<PlantToucher>(out var toucher))
                toucher.SetSize(_isCamper ? 0.6f : 0.3f, _isCamper ? 0.45f : 0.18f);
            if (_gnome.Body != null)
                _gnome.Body.SetActive(!_isCamper);
            if (_camper.Body != null)
                _camper.Body.SetActive(_isCamper);
        }

        private static float JumpSpeed(float height) => Mathf.Sqrt(2f * Gravity * Mathf.Max(height, 0f));

        private void Update()
        {
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            var p = Current;
            var grounded = _controller.isGrounded;

            var input = Vector2.zero;
            var run = false;
            if (keyboard != null)
            {
                input = new Vector2((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0), (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
                run = keyboard.leftShiftKey.isPressed;
                _orbit += ((keyboard.eKey.isPressed ? 1 : 0) - (keyboard.qKey.isPressed ? 1 : 0)) * 90f * dt;
                if (keyboard.tabKey.wasPressedThisFrame)
                {
                    _isCamper = !_isCamper;
                    ApplyProfile();
                }

                if (grounded)
                {
                    if (keyboard.spaceKey.wasPressedThisFrame)
                        Launch(p.Jump, Vector3.zero);
                    else if (!_isCamper && keyboard.digit1Key.wasPressedThisFrame)
                        Launch(_tower2, Vector3.zero);
                    else if (!_isCamper && keyboard.digit2Key.wasPressedThisFrame)
                        Launch(_tower3, Vector3.zero);
                    else if (!_isCamper && keyboard.fKey.wasPressedThisFrame)
                        Launch(_boost, Vector3.zero);
                    else if (!_isCamper && keyboard.gKey.wasPressedThisFrame)
                    {
                        Launch(_throwHeight, transform.forward * (_throwDistance / (2f * JumpSpeed(_throwHeight) / Gravity)));
                        Gesture(ThrownId);
                    }
                }

                if (!_isCamper)
                {
                    if (keyboard.hKey.wasPressedThisFrame)
                        Gesture(BoostId);
                    else if (keyboard.jKey.wasPressedThisFrame)
                        Gesture(ThrowId);
                    else if (keyboard.bKey.wasPressedThisFrame)
                        Gesture(TauntId);
                    if (keyboard.tKey.wasPressedThisFrame)
                        _towerTop = !_towerTop;
                    if (keyboard.yKey.wasPressedThisFrame)
                    {
                        _towerLoad = (_towerLoad + 1) % 3;
                        _towerBase = _towerLoad > 0;
                    }
                    if (keyboard.kKey.wasPressedThisFrame)
                        _stunUntil = Time.time + 2.5f;
                    if (keyboard.xKey.wasPressedThisFrame)
                        _stone = !_stone;
                    if (keyboard.lKey.wasPressedThisFrame && _cues != null)
                        _cues.QueueLaugh(0f);
                }
            }

            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    var look = mouse.delta.ReadValue() * _mouseSensitivity;
                    _orbit += look.x;
                    _pitch = Mathf.Clamp(_pitch - look.y, _minPitch, _maxPitch);
                }

                // One wheel notch reads 120 on Windows and 1 elsewhere: only the sign counts.
                var wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0f)
                    _zoom = Mathf.Clamp(_zoom * (1f - Mathf.Sign(wheel) * _zoomStep), _minZoom, _maxZoom);
            }

            var yaw = Quaternion.Euler(0f, _orbit, 0f);
            var wish = input.sqrMagnitude > 0f ? yaw * new Vector3(input.x, 0f, input.y).normalized * (run ? p.Run : p.Walk) : Vector3.zero;
            _velocity = Vector3.MoveTowards(_velocity, wish, (grounded ? 20f : 6f) * dt);
            if (wish.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(wish), 1f - Mathf.Exp(-12f * dt));

            if (grounded && _verticalSpeed < 0f)
            {
                _verticalSpeed = -2f;
                _airVelocity = Vector3.zero;
            }

            _verticalSpeed -= Gravity * dt;
            _controller.Move((_velocity + _airVelocity + Vector3.up * _verticalSpeed) * dt);
            _bestHeight = grounded ? transform.position.y : Mathf.Max(_bestHeight, transform.position.y);
            Animate(dt, run);
        }

        // Same parameters and scale as PlayerMovement: the gnome's tree ends at 0.5 (walk 0.25, run 0.5); the camper walks at
        // 0.5 and sprints at 1. Airborne drives the jump / fall / land states through IsJump and VerticalSpeed.
        private void Animate(float dt, bool run)
        {
            var animator = _isCamper ? _camperAnimator : _gnomeAnimator;
            if (animator == null || !animator.isActiveAndEnabled)
                return;

            var p = Current;
            var planar = new Vector3(_velocity.x, 0f, _velocity.z).magnitude;
            var scale = _isCamper ? (run ? 1f : 0.5f) : (run ? 0.5f : 0.25f);
            var movement = Mathf.Clamp01(planar / Mathf.Max(run ? p.Run : p.Walk, 0.01f)) * scale;
            animator.SetFloat(MovementId, movement, 0.1f, dt);
            var verticalSpeed = dt > 0f ? (transform.position.y - _lastY) / dt : 0f;
            _lastY = transform.position.y;
            // A few frames off the ground (a step, a bump) are not a jump: only count as airborne after a short grace time.
            _airTime = _controller.isGrounded ? 0f : _airTime + dt;
            animator.SetBool(JumpId, _airTime > 0.08f);
            animator.SetFloat(VerticalSpeedId, verticalSpeed);
            if (!_isCamper)
            {
                animator.SetBool(TowerBaseId, _towerBase);
                animator.SetBool(TowerTopId, _towerTop && !_towerBase);
                animator.SetFloat(TowerLoadId, Mathf.Max(_towerLoad, 1));
                animator.SetBool(StunId, Time.time < _stunUntil);
                animator.SetBool(StatueId, _stone);
            }
        }

        private void Gesture(int trigger)
        {
            if (_gnomeAnimator == null || !_gnomeAnimator.isActiveAndEnabled)
                return;
            _gnomeAnimator.ResetTrigger(trigger);
            _gnomeAnimator.SetTrigger(trigger);
        }

        /// <summary>Starts a jump that peaks <paramref name="height"/> above the feet, with an optional horizontal push.</summary>
        public void Launch(float height, Vector3 push)
        {
            _verticalSpeed = JumpSpeed(height);
            _airVelocity = push;
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            // Landing on a launch pad (puffball, leaf see-saw, pitcher) throws you up.
            if (hit.normal.y > 0.5f && _verticalSpeed <= 0f && hit.collider.TryGetComponent<LaunchPad>(out var pad))
            {
                Launch(pad.Height, pad.Push);
                pad.Pop();
            }
        }

        private void LateUpdate()
        {
            if (_camera == null)
                return;

            Frame(_pitch, _orbit, _zoom, false, true, out var wanted, out var lookAt, out var fovBoost);
            var camera = _camera.transform;
            camera.position = Vector3.Lerp(camera.position, wanted, 1f - Mathf.Exp(-8f * Time.deltaTime));
            camera.rotation = Quaternion.LookRotation(lookAt - camera.position);
            _camera.fieldOfView = _baseFov + fovBoost;
        }

        /// <summary>
        /// Where the camera wants to be for this orbit: position, the point it looks at and the extra field of view. Low angles
        /// (pitch below <see cref="_lowFramingFrom"/>) come closer, look higher and open the lens, so looking up shows what is
        /// above the character instead of its back filling the screen.
        /// </summary>
        private void Frame(float pitch, float yaw, float zoom, bool snap, bool lowFraming, out Vector3 wanted, out Vector3 lookAt, out float fovBoost)
        {
            var p = Current;
            var focus = transform.position + Vector3.up * (p.Height * 0.8f);
            var low = lowFraming ? Mathf.InverseLerp(_lowFramingFrom, _minPitch, pitch) : 0f;
            low = low * low * (3f - 2f * low); // smoothstep: no visible kink when crossing into the low range
            lookAt = focus + Vector3.up * (p.Height * _lowLookUp * low);
            fovBoost = _lowFovBoost * low;
            // Free orbit: yaw and pitch around the focus. The 1.1 keeps the old framing (back d, up 0.45 d) at zoom 1.
            var orbit = Quaternion.Euler(pitch, yaw, 0f);
            wanted = focus - orbit * Vector3.forward * (p.CameraDistance * 1.1f * zoom * Mathf.Lerp(1f, _lowDistance, low));
            var toCamera = wanted - focus;
            // Pull in only for solid scenery: vegetation (anything with LivingPlant) is ignored, the camera looks through it.
            var count = Physics.SphereCastNonAlloc(focus, 0.2f, toCamera.normalized, _cameraHits, toCamera.magnitude, ~0, QueryTriggerInteraction.Ignore);
            var nearest = toCamera.magnitude;
            for (var i = 0; i < count; i++)
            {
                var other = _cameraHits[i].collider;
                if (other == _controller || other.GetComponentInParent<LivingPlant>() != null)
                    continue;
                var size = other.bounds.size;
                if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < _ignoreSmallerThan)
                    continue;
                nearest = Mathf.Min(nearest, _cameraHits[i].distance);
            }

            // Pull in for solid scenery, but never closer than a fraction of the wanted distance, and smoothly: in a tight burrow
            // the camera passes through the wall rather than jamming against the character's head.
            var full = toCamera.magnitude;
            var target = Mathf.Clamp(nearest - 0.1f, Mathf.Max(full * _minPullIn, 0.4f), full);
            if (_cameraDistance < 0f || snap)
                _cameraDistance = target;
            var speed = target < _cameraDistance ? _pullInSpeed : _pullOutSpeed;
            _cameraDistance = Mathf.Lerp(_cameraDistance, target, 1f - Mathf.Exp(-speed * Time.deltaTime));
            var direction = toCamera.normalized;
            wanted = focus + direction * _cameraDistance;
            // Never below the ground: when looking up from low, keep a small clearance over the surface under the camera.
            var probe = wanted + Vector3.up * 50f;
            count = Physics.RaycastNonAlloc(probe, Vector3.down, _cameraHits, 50f + _groundClearance, ~0, QueryTriggerInteraction.Ignore);
            var floor = float.NegativeInfinity;
            for (var i = 0; i < count; i++)
            {
                var other = _cameraHits[i].collider;
                if (other == _controller || _cameraHits[i].point.y > focus.y || other.GetComponentInParent<LivingPlant>() != null)
                    continue;
                floor = Mathf.Max(floor, _cameraHits[i].point.y);
            }

            // Never below the ground. Sliding in along the orbit line instead was tried: for a 0.4 m gnome it ends under its
            // chin and the body fills the screen, so the camera is lifted and the raised look-at does the low framing.
            wanted.y = Mathf.Max(wanted.y, floor + _groundClearance);
        }

#if UNITY_EDITOR
        /// <summary>Editor only: puts <paramref name="camera"/> where the play camera would settle, for still captures.</summary>
        public void PreviewFrame(Camera camera, float pitch, float yaw, bool lowFraming)
        {
            _controller = GetComponent<CharacterController>();
            if (_baseFov <= 0f)
                _baseFov = camera.fieldOfView;
            Frame(pitch, yaw, 1f, true, lowFraming, out var wanted, out var lookAt, out var fovBoost);
            camera.transform.SetPositionAndRotation(wanted, Quaternion.LookRotation(lookAt - wanted));
            camera.fieldOfView = _baseFov + fovBoost;
        }
#endif

        private void OnGUI()
        {
            GUI.Label(new Rect(16, 12, 900, 22), $"{(_isCamper ? "CAMPISTA" : "GNOMO")}  ·  pies a {transform.position.y:0.00} m  ·  máximo del salto {_bestHeight:0.00} m");
            GUI.Label(new Rect(16, 32, 1100, 22), _isCamper
                ? "WASD · Shift correr · Espacio saltar (1 m) · Tab cambiar a gnomo · cámara: clic derecho y arrastrar, rueda zoom, Q/E girar"
                : "WASD · Shift · Espacio (0,45 m) · 1 torre de 2 (0,85) · 2 torre de 3 (1,25) · F aupar (1,2) · G lanzado (2,5) · Tab campista · clic derecho + rueda: cámara");
            if (!_isCamper)
                GUI.Label(new Rect(16, 52, 1100, 22), $"Gestos: H aupar a otro · J lanzar al de arriba · B burla · T de pie en la torre ({(_towerTop ? "sí" : "no")}) · Y cargando a alguien ({(_towerLoad == 0 ? "no" : _towerLoad == 1 ? "uno" : "dos")})");
            if (!_isCamper)
                GUI.Label(new Rect(16, 72, 1100, 22), $"Reacciones: K patada · X estatua ({(_stone ? "sí" : "no")}) · L carcajada · derrape, arranque, impaciencia y aterrizaje salen solos");
        }

#if UNITY_EDITOR
        /// <summary>Editor only: wiring from the blockout builder.</summary>
        public void Configure(GameObject gnomeBody, GameObject camperBody)
        {
            _gnome = new Profile { Body = gnomeBody, Height = 0.38f, Radius = 0.13f, Walk = 2f, Run = 3.5f, Jump = 0.5f, CameraDistance = 2.6f, Skin = 0.01f };
            _camper = new Profile { Body = camperBody, Height = 1.8f, Radius = 0.3f, Walk = 3f, Run = 5f, Jump = 1f, CameraDistance = 4.5f, Skin = 0.03f };
        }

        /// <summary>Editor/test only: switch role from a script.</summary>
        public void SetCamper(bool camper)
        {
            _isCamper = camper;
            ApplyProfile();
        }
#endif
    }
}
