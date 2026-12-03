using System.Collections;
using BetterTogether.Player;
using Unity.Cinemachine;
using UnityEngine;

namespace BetterTogether.Cinematics
{
    /// <summary>
    /// The short cinematic of the burrow's big door opening (Bryan 2026-12-02: "una cinemática de puerta abriéndose chévere").
    /// Local presentation only, played by <see cref="Environment.BurrowDoor"/> on every peer that sees the door open live (a late
    /// joiner gets the door already open and no cinematic). Three beats, with the gameplay camera taken over by Cinemachine:
    /// 1. a low, slow push-in on the closed door while the key turns (a thud of camera shake when it unlocks),
    /// 2. the door swings out (shake and a FOV kick when it slams open),
    /// 3. a dolly through the doorway towards the dusk outside, then a blend back to the player.
    /// The local player's look and movement are held meanwhile. Nothing replicated is read or written.
    /// </summary>
    public sealed class BurrowDoorCinematic : MonoBehaviour
    {
        [Header("Who sees it")]
        [Tooltip("Only a local player closer than this (m) to the door watches the cinematic; further away it just opens.")]
        [SerializeField, Min(0f)] private float _watchRadius = 14f;

        [Header("Shot 1: push-in on the door")]
        [Tooltip("Distance (m) in front of the door (into the room) where the first shot starts.")]
        [SerializeField] private float _pushStartDistance = 2.8f;
        [Tooltip("Distance (m) in front of the door where the push-in ends.")]
        [SerializeField] private float _pushEndDistance = 2.1f;
        [Tooltip("Height (m) of the camera relative to the door's centre (negative = low angle, looking up).")]
        [SerializeField] private float _pushHeight = -0.35f;
        [Tooltip("Sideways offset (m) of the camera, so the door is seen a little from the side as it swings.")]
        [SerializeField] private float _pushSide = 0.7f;
        [Tooltip("Field of view at the start and end of the push-in.")]
        [SerializeField] private Vector2 _pushFov = new(52f, 42f);

        [Header("Shot 2: through the doorway")]
        [Tooltip("Distance (m) in front of the door where the dolly starts, and past the door (outside) where it ends.")]
        [SerializeField] private Vector2 _dollyFromTo = new(1.3f, 1.2f);
        [Tooltip("Height (m) of the dolly relative to the door's centre.")]
        [SerializeField] private float _dollyHeight = 0.05f;
        [Tooltip("Seconds of the dolly.")]
        [SerializeField, Min(0.1f)] private float _dollySeconds = 1.5f;
        [Tooltip("Field of view of the dolly (start, end): it widens as the clearing opens up.")]
        [SerializeField] private Vector2 _dollyFov = new(44f, 58f);

        [Header("Timing and feel")]
        [Tooltip("Seconds of the blend from the player's camera into the first shot.")]
        [SerializeField, Min(0f)] private float _blendIn = 0.6f;
        [Tooltip("Seconds of the blend from the push-in to the dolly.")]
        [SerializeField, Min(0f)] private float _blendBetween = 0.7f;
        [Tooltip("Seconds of the blend back to the player's camera.")]
        [SerializeField, Min(0f)] private float _blendOut = 0.8f;
        [Tooltip("Fraction of the door swing after which the dolly starts.")]
        [SerializeField, Range(0f, 1f)] private float _dollyAtSwing = 0.55f;
        [Tooltip("Impulse force of the unlock thud.")]
        [SerializeField, Min(0f)] private float _unlockShake = 0.25f;
        [Tooltip("Impulse force when the door slams open.")]
        [SerializeField, Min(0f)] private float _slamShake = 0.45f;
        [Tooltip("Degrees the push-in's field of view kicks wider when the door slams open.")]
        [SerializeField] private float _slamFovKick = 6f;

        private const int ShotPriority = 1000;

        private CinemachineCamera _push, _dolly;
        private CinemachineImpulseSource _impulse;
        private Coroutine _running;
        private bool _holding;
        private CinemachineBrain _brain;
        private bool _brainWasEnabled;
        private CinemachineBlendDefinition _savedBlend;

        /// <summary>Seconds from the call to the end of the blend back (0 when it does not play).</summary>
        public float Duration(float openDelay, float openSeconds) =>
            openDelay + openSeconds * _dollyAtSwing + _dollySeconds + _blendOut;

        /// <summary>
        /// Plays the cinematic if the local player is near enough. <paramref name="centre"/> is the door's centre and
        /// <paramref name="outward"/> points out of the burrow. Returns true when it plays.
        /// </summary>
        public bool Play(Vector3 centre, Vector3 outward, float openDelay, float openSeconds)
        {
            if (_running != null || !isActiveAndEnabled)
                return false;

            var main = Camera.main;
            if (main == null)
                return false;

            var view = FirstPersonCamera.Instance;
            var watcher = view != null && view.TargetMovement != null ? view.TargetMovement.transform.position : main.transform.position;
            if ((watcher - centre).sqrMagnitude > _watchRadius * _watchRadius)
                return false;

            _brain = main.GetComponent<CinemachineBrain>();
            if (_brain == null)
                return false;

            Build();
            _running = StartCoroutine(Run(centre, outward.normalized, openDelay, openSeconds));
            return true;
        }

        // Built once, on the first play (never per frame).
        private void Build()
        {
            if (_push != null)
                return;

            _push = Shot("Cine_PuertaEmpuje");
            _dolly = Shot("Cine_PuertaTravelling");
            _impulse = gameObject.AddComponent<CinemachineImpulseSource>();
            var definition = _impulse.ImpulseDefinition;
            definition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            definition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            definition.ImpulseDuration = 0.25f;
        }

        private CinemachineCamera Shot(string shotName)
        {
            var go = new GameObject(shotName);
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            var cam = go.AddComponent<CinemachineCamera>();
            cam.Priority = ShotPriority;
            cam.Lens.NearClipPlane = 0.05f;
            go.AddComponent<CinemachineImpulseListener>();
            return cam;
        }

        private IEnumerator Run(Vector3 centre, Vector3 outward, float openDelay, float openSeconds)
        {
            var side = Vector3.Cross(Vector3.up, outward).normalized;
            var inward = -outward;

            Hold(true);
            _brainWasEnabled = _brain.enabled;
            _brain.enabled = true;
            _savedBlend = _brain.DefaultBlend;

            // 1. Low push-in on the closed door, slightly from the side the leaf swings away from.
            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, _blendIn);
            var pushStart = centre + inward * _pushStartDistance + Vector3.up * _pushHeight + side * _pushSide;
            var pushEnd = centre + inward * _pushEndDistance + Vector3.up * _pushHeight + side * (_pushSide * 0.6f);
            var lookAt = centre + Vector3.up * 0.1f;
            Place(_push, pushStart, lookAt, _pushFov.x);
            _push.gameObject.SetActive(true);

            var dollyAt = openDelay + openSeconds * _dollyAtSwing;
            var slamAt = openDelay + openSeconds * 0.7f;
            var pushLength = dollyAt + _blendBetween;
            var unlocked = false;
            var slammed = false;
            for (var t = 0f; t < dollyAt; t += Time.deltaTime)
            {
                var k = Mathf.SmoothStep(0f, 1f, t / pushLength);
                var kick = slammed ? _slamFovKick * Mathf.Exp(-(t - slamAt) * 6f) : 0f;
                Place(_push, Vector3.Lerp(pushStart, pushEnd, k), lookAt, Mathf.Lerp(_pushFov.x, _pushFov.y, k) + kick);

                if (!unlocked && t >= openDelay)
                {
                    unlocked = true;
                    _impulse.GenerateImpulseWithVelocity(Vector3.down * _unlockShake);
                }

                if (!slammed && t >= slamAt)
                {
                    slammed = true;
                    _impulse.GenerateImpulseWithVelocity(outward * _slamShake);
                }

                yield return null;
            }

            // 2. Dolly through the doorway towards the dusk; the push-in keeps drifting under the blend.
            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, _blendBetween);
            var dollyStart = centre + inward * _dollyFromTo.x + Vector3.up * _dollyHeight;
            var dollyEnd = centre + outward * _dollyFromTo.y + Vector3.up * _dollyHeight;
            var outside = centre + outward * 6f + Vector3.up * 0.4f;
            Place(_dolly, dollyStart, outside, _dollyFov.x);
            _dolly.gameObject.SetActive(true);
            for (var t = 0f; t < _dollySeconds; t += Time.deltaTime)
            {
                var k = Mathf.SmoothStep(0f, 1f, t / _dollySeconds);
                Place(_dolly, Vector3.Lerp(dollyStart, dollyEnd, k), outside, Mathf.Lerp(_dollyFov.x, _dollyFov.y, k));
                if (t < _blendBetween)
                {
                    var p = Mathf.SmoothStep(0f, 1f, (dollyAt + t) / pushLength);
                    Place(_push, Vector3.Lerp(pushStart, pushEnd, p), lookAt, Mathf.Lerp(_pushFov.x, _pushFov.y, p));
                }

                if (!slammed && dollyAt + t >= slamAt)
                {
                    slammed = true;
                    _impulse.GenerateImpulseWithVelocity(outward * _slamShake);
                }

                yield return null;
            }

            // 3. Back to the player.
            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, _blendOut);
            _push.gameObject.SetActive(false);
            _dolly.gameObject.SetActive(false);
            Hold(false);
            yield return new WaitForSeconds(_blendOut);
            Finish();
        }

        private static void Place(CinemachineCamera cam, Vector3 position, Vector3 lookAt, float fov)
        {
            var direction = lookAt - position;
            cam.transform.SetPositionAndRotation(position,
                direction.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(direction, Vector3.up) : cam.transform.rotation);
            cam.Lens.FieldOfView = fov;
        }

        // The local player neither looks around nor walks while the camera is away.
        private void Hold(bool hold)
        {
            if (_holding == hold)
                return;
            _holding = hold;
            var view = FirstPersonCamera.Instance;
            if (hold)
            {
                FirstPersonCamera.CinematicHolds++;
                if (view != null)
                    view.LockLook();
            }
            else
            {
                FirstPersonCamera.CinematicHolds = Mathf.Max(0, FirstPersonCamera.CinematicHolds - 1);
                if (view != null)
                    view.UnlockLook();
            }
        }

        private void Finish()
        {
            if (_brain != null)
            {
                _brain.DefaultBlend = _savedBlend;
                _brain.enabled = _brainWasEnabled;
            }

            _running = null;
        }

        // Unloaded or disabled mid-cinematic: give the camera and the controls back.
        private void OnDisable()
        {
            if (_running == null && !_holding)
                return;
            if (_running != null)
                StopCoroutine(_running);
            if (_push != null)
                _push.gameObject.SetActive(false);
            if (_dolly != null)
                _dolly.gameObject.SetActive(false);
            Hold(false);
            Finish();
        }
    }
}
