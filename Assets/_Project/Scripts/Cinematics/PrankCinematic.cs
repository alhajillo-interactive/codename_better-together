using System.Collections;
using BetterTogether.Bot;
using BetterTogether.Bot.Logic;
using BetterTogether.Localization;
using BetterTogether.Player;
using BetterTogether.Repair;
using BetterTogether.UI;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BetterTogether.Cinematics
{
    /// <summary>
    /// The in-game mini cinematic of a main prank (Bryan 2026-12-17: "cuando le explote el motor en la cara ... una mini cinemática
    /// in game donde veamos cómo le explota la cara, se le llena de miel y le siguen abejas"). Reusable for every main prank; the
    /// honey on the engine is the first one with its own show.
    /// <para>Who plays it: <see cref="CarRepairView"/> calls <see cref="OnPrankBurst"/> when the replicated burst counter of the car
    /// moves (CarRepair.Bursts), so every peer that saw the prank live plays it at the same moment; a late joiner primes the counter
    /// and gets no replay. Everything here is local presentation: nothing replicated is read beyond the camper's shown pose, nothing
    /// is written, the simulation and the match clock keep running, and the bots keep playing.</para>
    /// <para>Two shots with the gameplay camera taken over by Cinemachine (as in <see cref="BurrowDoorCinematic"/>): a three-quarter
    /// close-up of his face as a jet of honey flies from the engine and splashes all over it, then a wider shot following him while
    /// the bees fly in and chase him as he runs (CampistaBot.BeeFlee); then a blend back. Letterbox bars and a skip hint; Space, Enter or the pad's South/Start skip it once the hit is
    /// seen. The honey on his face and the bees stay a while after the camera is back, for everyone.</para>
    /// <para>The component builds itself if the scene has none (defaults); put one in the scene to tune it or give it materials
    /// and sounds.</para>
    /// </summary>
    public sealed partial class PrankCinematic : MonoBehaviour
    {
        /// <summary>The scene's cinematic, if one exists yet.</summary>
        public static PrankCinematic Current { get; private set; }

        [Header("Which pranks")]
        [Tooltip("Plays when the honey on the engine blows up in the camper's face.")]
        [SerializeField] private bool _onHoney = true;
        [Tooltip("Plays when the plugged exhaust blows up (camera only: no honey, no bees).")]
        [SerializeField] private bool _onCone = true;

        [Header("Shot 1: the hit, close on his face")]
        [Tooltip("Seconds of the close-up.")]
        [SerializeField, Min(0.2f)] private float _impactSeconds = 2f;
        [Tooltip("Distance (m) from his face at the start and at the end of the push-in.")]
        [SerializeField] private Vector2 _impactDistance = new(1.6f, 0.85f);
        [Tooltip("Degrees around him from straight in front (to his right), so the bench in front of him is not in the way.")]
        [SerializeField, Range(0f, 120f)] private float _impactYaw = 50f;
        [Tooltip("Height (m) of the camera relative to his face (a little low makes him bigger).")]
        [SerializeField] private float _impactHeight = -0.05f;
        [Tooltip("Field of view at the start and end of the close-up.")]
        [SerializeField] private Vector2 _impactFov = new(50f, 36f);
        [Tooltip("Seconds after the start when the honey hits his face (FOV kick, shake, splat). Before it the jet of honey flies from " +
                 "the engine to his face, in the shot.")]
        [SerializeField, Min(0f)] private float _hitAt = 0.45f;
        [Tooltip("Height (m) of the middle of his face above his head bone (the bone sits at the base of the skull).")]
        [SerializeField] private float _faceHeight = 0.08f;
        [Tooltip("Degrees the close-up's field of view kicks wider when the honey hits.")]
        [SerializeField] private float _hitFovKick = 9f;
        [Tooltip("Impulse force of the hit.")]
        [SerializeField, Min(0f)] private float _hitShake = 0.35f;

        [Header("Shot 2: the aftermath, circling him")]
        [Tooltip("Seconds of the wide shot.")]
        [SerializeField, Min(0f)] private float _aftermathSeconds = 2.6f;
        [Tooltip("Distance (m) from him (he runs from the bees during this shot: a little wider keeps him and the swarm in frame).")]
        [SerializeField, Min(0.3f)] private float _aftermathDistance = 2.6f;
        [Tooltip("Height (m) relative to his face.")]
        [SerializeField] private float _aftermathHeight = 0.45f;
        [Tooltip("Degrees the camera circles around him during the shot.")]
        [SerializeField] private float _aftermathOrbit = 55f;
        [Tooltip("Field of view of the wide shot (start, end).")]
        [SerializeField] private Vector2 _aftermathFov = new(50f, 56f);

        [Header("Timing and skipping")]
        [Tooltip("Seconds of the cut into the first shot (short: it should feel like a punch).")]
        [SerializeField, Min(0f)] private float _blendIn = 0.2f;
        [Tooltip("Seconds of the blend between the two shots.")]
        [SerializeField, Min(0f)] private float _blendBetween = 0.45f;
        [Tooltip("Seconds of the blend back to the player's camera.")]
        [SerializeField, Min(0f)] private float _blendOut = 0.7f;
        [Tooltip("Seconds of the blend back when skipped.")]
        [SerializeField, Min(0f)] private float _skipBlend = 0.3f;
        [Tooltip("Seconds before it can be skipped, so the hit itself is always seen.")]
        [SerializeField, Min(0f)] private float _skipAfter = 0.8f;
        [Tooltip("Height of each letterbox bar, as a fraction of the screen.")]
        [SerializeField, Range(0f, 0.2f)] private float _barHeight = 0.09f;

        [Header("Camera safety")]
        [Tooltip("Layers that push the camera closer when they stand between him and the shot (walls, the bench, the car).")]
        [SerializeField] private LayerMask _blockers = Physics.DefaultRaycastLayers;
        [Tooltip("Radius (m) of the camera when checking for blockers.")]
        [SerializeField, Min(0.01f)] private float _cameraRadius = 0.15f;

        private const int ShotPriority = 1100;

        private CinemachineCamera _impact, _aftermath;
        private CinemachineImpulseSource _impulse;
        private CinemachineBrain _brain;
        private bool _brainWasEnabled;
        private CinemachineBlendDefinition _savedBlend;
        private Coroutine _running;
        private bool _holding;
        private bool _skipped;

        private RectTransform _barTop, _barBottom;
        private GameObject _overlay;
        private TMP_Text _skipHint;

        /// <summary>True while the camera is away from the player.</summary>
        public bool IsPlaying => _running != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = null;

        private void OnEnable()
        {
            if (Current == null)
                Current = this;
        }

        /// <summary>
        /// A main prank went off (the replicated burst counter moved, seen live). <paramref name="origin"/> is where it went off
        /// (the engine for the honey): the bees come out of there.
        /// </summary>
        public static void OnPrankBurst(TrapKind prank, Vector3 origin)
        {
            Rumble.Pulse(0.75f, 0.8f, 0.4f);
            var cinematic = Current;
            if (cinematic == null)
                cinematic = new GameObject("PrankCinematic").AddComponent<PrankCinematic>();
            cinematic.Play(prank, origin);
        }

        /// <summary>Plays the cinematic of <paramref name="prank"/> if it has one. Returns true when the camera is taken.</summary>
        public bool Play(TrapKind prank, Vector3 origin)
        {
            var honey = prank == TrapKind.Honey;
            var enabledForPrank = honey ? _onHoney : prank == TrapKind.Cone && _onCone;
            if (!isActiveAndEnabled || !enabledForPrank)
                return false;

            var camper = CampistaBot.Instance;
            if (camper == null || !camper.IsPresentable)
            {
                Debug.LogWarning("[PrankCinematic] Cannot show " + prank + ": no spawned camper bot is available.", this);
                return false;
            }

            // The honey and the bees are the world's: they happen even when this peer's camera can't be taken.
            var face = FacePoint(camper, out var head);
            var facing = Facing(camper);
            if (honey)
                StartHoneyShow(camper, head, face, facing, origin);

            var otherCinematic = _running != null || FirstPersonCamera.CinematicHolds > 0;
            if (!PrankCinematicPlan.ShouldPlay(true, true, otherCinematic))
                return false;

            var main = Camera.main;
            _brain = main != null ? main.GetComponent<CinemachineBrain>() : null;
            if (_brain == null)
            {
                Debug.LogWarning("[PrankCinematic] Cannot show " + prank + ": the active MainCamera needs a CinemachineBrain.", this);
                return false;
            }

            Build();
            _running = StartCoroutine(Run(camper, head));
            return true;
        }

        // Built once, on the first play (never per frame).
        private void Build()
        {
            if (_impact != null)
                return;

            _impact = Shot("Cine_TravesuraGolpe");
            _aftermath = Shot("Cine_TravesuraDespues");
            _impulse = gameObject.AddComponent<CinemachineImpulseSource>();
            var definition = _impulse.ImpulseDefinition;
            definition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            definition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            definition.ImpulseDuration = 0.3f;
            BuildOverlay();
        }

        private CinemachineCamera Shot(string shotName)
        {
            var go = new GameObject(shotName);
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            var cam = go.AddComponent<CinemachineCamera>();
            cam.Priority = ShotPriority;
            cam.Lens.NearClipPlane = 0.03f;
            go.AddComponent<CinemachineImpulseListener>();
            return cam;
        }

        private void BuildOverlay()
        {
            _overlay = new GameObject("CinematicaTravesura", typeof(RectTransform));
            _overlay.transform.SetParent(transform, false);
            var canvas = _overlay.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = _overlay.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var root = (RectTransform)_overlay.transform;
            _barTop = Bar("BarraArriba", root, 1f);
            _barBottom = Bar("BarraAbajo", root, 0f);

            _skipHint = BotFeedbackHUD.MakeText(_barBottom, "Saltar", 30f, new Color(1f, 1f, 1f, 0.8f), UiTheme.Safe);
            var hint = _skipHint.rectTransform;
            hint.anchorMin = hint.anchorMax = new Vector2(1f, 0.5f);
            hint.pivot = new Vector2(1f, 0.5f);
            hint.anchoredPosition = new Vector2(-48f, 0f);
            hint.sizeDelta = new Vector2(600f, 60f);
            _skipHint.alignment = TextAlignmentOptions.Right;
            _overlay.SetActive(false);
        }

        private static RectTransform Bar(string barName, RectTransform parent, float y)
        {
            var go = new GameObject(barName, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, y);
            rect.anchorMax = new Vector2(1f, y);
            rect.pivot = new Vector2(0.5f, y);
            var image = go.GetComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;
            return rect;
        }

        private IEnumerator Run(CampistaBot camper, Transform head)
        {
            Hold(true);
            _skipped = false;
            _brainWasEnabled = _brain.enabled;
            _brain.enabled = true;
            _savedBlend = _brain.DefaultBlend;
            _skipHint.text = Loc.T("cinematica.saltar");
            _skipHint.enabled = false;
            _overlay.SetActive(true);

            // 1. The hit: a three-quarter close-up of his face, pushing in, with a kick and a shake when the honey lands.
            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseOut, _blendIn);
            var face = FacePointNow(camper, head);
            var facing = Facing(camper);
            var impactDirection = Quaternion.AngleAxis(_impactYaw, Vector3.up) * facing;
            Place(_impact, ShotPosition(face, impactDirection, _impactDistance.x, _impactHeight), face, _impactFov.x);
            _impact.gameObject.SetActive(true);

            var length = PrankCinematicPlan.Length(_impactSeconds, _aftermathSeconds);
            var hit = false;
            var aftermathOn = false;
            var aftermathStartDirection = Quaternion.AngleAxis(_impactYaw * 0.5f, Vector3.up) * facing;
            for (var t = 0f; t < length; t += Time.deltaTime)
            {
                if (t < 0.3f)
                    SetBars(Mathf.Clamp01(t / 0.25f));
                if (PrankCinematicPlan.CanSkip(t, _skipAfter))
                {
                    if (!_skipHint.enabled)
                        _skipHint.enabled = true;
                    if (SkipPressed())
                    {
                        _skipped = true;
                        break;
                    }
                }

                face = FacePointNow(camper, head);
                var shot = PrankCinematicPlan.ShotAt(t, _impactSeconds, _aftermathSeconds);

                // The close-up keeps pushing in under the blend to the wide shot, so it never freezes mid-blend: slow while the jet
                // flies, then a quick push onto his face once it lands (ease out).
                var push = Mathf.Clamp01(t / (_impactSeconds + _blendBetween));
                var k = 1f - (1f - push) * (1f - push) * (1f - push);
                var kick = hit ? _hitFovKick * Mathf.Exp(-(t - _hitAt) * 7f) : 0f;
                if (shot == PrankShot.Impact || t < _impactSeconds + _blendBetween)
                    Place(_impact, ShotPosition(face, impactDirection, Mathf.Lerp(_impactDistance.x, _impactDistance.y, k), _impactHeight),
                        face, Mathf.Lerp(_impactFov.x, _impactFov.y, k) + kick);

                if (!hit && t >= _hitAt)
                {
                    hit = true;
                    _impulse.GenerateImpulseWithVelocity(-impactDirection * _hitShake);
                }

                if (shot == PrankShot.Aftermath)
                {
                    if (!aftermathOn)
                    {
                        aftermathOn = true;
                        _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, _blendBetween);
                        _aftermath.gameObject.SetActive(true);
                    }

                    // 2. The aftermath: wider, a little higher, circling him while the bees come for him and he runs.
                    var a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - _impactSeconds) / Mathf.Max(0.01f, _aftermathSeconds)));
                    var direction = Quaternion.AngleAxis(_aftermathOrbit * a, Vector3.up) * aftermathStartDirection;
                    Place(_aftermath, ShotPosition(face, direction, _aftermathDistance, _aftermathHeight), face + Vector3.up * 0.1f,
                        Mathf.Lerp(_aftermathFov.x, _aftermathFov.y, a));
                }

                yield return null;
            }

            // 3. Back to the player.
            var back = _skipped ? _skipBlend : _blendOut;
            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, back);
            _impact.gameObject.SetActive(false);
            _aftermath.gameObject.SetActive(false);
            _skipHint.enabled = false;
            for (var t = 0f; t < back; t += Time.deltaTime)
            {
                SetBars(1f - t / Mathf.Max(0.01f, back));
                yield return null;
            }

            // Released after the blend, so the key that skipped doesn't also jump.
            Hold(false);
            Finish();
        }

        private static bool SkipPressed()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
                return true;
            var pad = Gamepad.current;
            return pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame);
        }

        private void SetBars(float amount)
        {
            var height = 1080f * _barHeight * Mathf.SmoothStep(0f, 1f, amount);
            _barTop.sizeDelta = new Vector2(0f, height);
            _barBottom.sizeDelta = new Vector2(0f, height);
        }

        // The camera at distance d from his face, along a horizontal direction, pulled in if something stands in between.
        private Vector3 ShotPosition(Vector3 face, Vector3 direction, float distance, float height)
        {
            var wanted = face + direction * distance + Vector3.up * height;
            var ray = wanted - face;
            var length = ray.magnitude;
            if (length < 1e-3f)
                return wanted;
            // The cast starts inside his own capsule, which casts ignore; anything else in the way brings the camera in front of it.
            if (Physics.SphereCast(face, _cameraRadius, ray / length, out var blocker, length, _blockers, QueryTriggerInteraction.Ignore))
                return face + ray / length * Mathf.Max(0.35f, blocker.distance);
            return wanted;
        }

        private static void Place(CinemachineCamera cam, Vector3 position, Vector3 lookAt, float fov)
        {
            var direction = lookAt - position;
            cam.transform.SetPositionAndRotation(position,
                direction.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(direction, Vector3.up) : cam.transform.rotation);
            cam.Lens.FieldOfView = fov;
        }

        // His head bone (humanoid), else where he looks from.
        private Vector3 FacePoint(CampistaBot camper, out Transform head)
        {
            head = null;
            var view = camper.GetComponentInChildren<CampistaV2Animator>();
            var animator = view != null ? view.Animator : null;
            if (animator != null && animator.isHuman)
                head = animator.GetBoneTransform(HumanBodyBones.Head);
            return FacePointNow(camper, head);
        }

        private Vector3 FacePointNow(CampistaBot camper, Transform head) =>
            head != null ? head.position + Vector3.up * _faceHeight : camper.Eye.position;

        // Where his body faces, flattened.
        private static Vector3 Facing(CampistaBot camper)
        {
            var forward = camper.transform.forward;
            forward.y = 0f;
            return forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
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

            if (_overlay != null)
                _overlay.SetActive(false);
            _running = null;
        }

        // Unloaded or disabled mid-cinematic: give the camera and the controls back, and clear the show.
        private void OnDisable()
        {
            if (_running != null)
                StopCoroutine(_running);
            if (_impact != null)
                _impact.gameObject.SetActive(false);
            if (_aftermath != null)
                _aftermath.gameObject.SetActive(false);
            if (_running != null || _holding)
            {
                Hold(false);
                Finish();
            }

            StopHoneyShow();
            if (Current == this)
                Current = null;
        }

        private void OnDestroy() => DestroyShowAssets();
    }
}
