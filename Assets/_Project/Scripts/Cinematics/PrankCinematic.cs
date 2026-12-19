using System.Collections;
using BetterTogether.Bot;
using BetterTogether.Audio;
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
    /// The in-game mini cinematic of a main prank, rebuilt from scratch on Bryan's brief (2026-12-17, shot list in
    /// Docs/cinematica-miel.md): "un primer plano del rostro de él donde se vea que le salpica la miel a la cara, llegan las abejas en
    /// un plano un poco más abierto, y ahí le empiezan a seguir, se abre un poco más el plano y él corre de lado a lado mientras las
    /// abejas le siguen. Trata de que sea limpio."
    /// <para>Three shots, each wider than the last, all on the same side of him (the cut never flips left and right):
    /// 1. close-up of his face, a slow push-in while the jet of honey flies in and splashes it (one soft bump at the hit);
    /// 2. medium shot (head and shoulders, room above him) with a slow arc while the bees fly in from behind him;
    /// 3. wide shot from a fixed place, panning gently, while he runs from side to side with the swarm after him (CampistaBot.BeeFlee
    ///    runs him across this shot's frame).
    /// Every move is eased in and out (<see cref="PrankCinematicPlan.Progress"/>) and the camera follows smoothed points, never his
    /// head bone frame by frame, so his animation never shakes the shot. It comes in and goes out through a short fade to black,
    /// never flying through the level; between shots it blends with an ease in and out, or dips to black when the blend would pass
    /// through a wall.</para>
    /// <para>Clean frame (PrankCinematic.Stage): each shot's angle is picked once, at its start, among nearby angles with nothing
    /// solid in the way (no pulling in and out frame by frame); gnomes and players that step between the camera and him are hidden
    /// for the rest of the cinematic; the HUD, the medallions, the mission notices, the mission beacon, his rage bar and the aim arc
    /// are hidden and come back afterwards; the local gnome's own body is shown if it is in the shot. The local player's look and
    /// movement are held, and given back at the end.</para>
    /// <para>Who plays it: <see cref="CarRepairView"/> calls <see cref="OnPrankBurst"/> when the replicated burst counter of the car
    /// moves (CarRepair.Bursts), so every peer that saw the prank live plays it at the same moment; a late joiner primes the counter
    /// and gets no replay. Everything here is local presentation: nothing replicated is read beyond the camper's shown pose, nothing
    /// is written, the simulation and the match clock keep running, and the bots keep playing. Space, Enter or the pad's South/Start
    /// skip it once the hit is seen. The honey on his face and the bees stay a while after the camera is back, for everyone.</para>
    /// <para>The component builds itself if the scene has none (defaults); put one in the scene to tune it or give it materials
    /// and sounds. The shot lengths default to <see cref="PrankCinematicPlan"/>'s, which the camper's run is timed on.</para>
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

        [Header("Shot 1: honey in his face (close-up)")]
        [Tooltip("Seconds of the close-up.")]
        [SerializeField, Min(0.2f)] private float _closeSeconds = PrankCinematicPlan.CloseSeconds;
        [Tooltip("Distance (m) from his face at the start and at the end of the slow push-in.")]
        [SerializeField] private Vector2 _closeDistance = new(1.1f, 0.85f);
        [Tooltip("Degrees around him from straight in front, to his right (three-quarter view; the bench in front of him stays out).")]
        [SerializeField, Range(0f, 90f)] private float _closeYaw = 30f;
        [Tooltip("Height (m) of the camera relative to his face (a little low makes him bigger).")]
        [SerializeField] private float _closeHeight = -0.04f;
        [Tooltip("Field of view of the close-up (a long lens: his face fills the frame without the camera in his nose).")]
        [SerializeField, Range(15f, 70f)] private float _closeFov = 30f;
        [Tooltip("Seconds after the start when the honey hits his face. Before it the jet of honey flies from the engine to his face, " +
                 "in the shot (after the fade in).")]
        [SerializeField, Min(0f)] private float _hitAt = 0.6f;
        [Tooltip("Height (m) of the middle of his face above his head bone (the bone sits at the base of the skull).")]
        [SerializeField] private float _faceHeight = 0.08f;
        [Tooltip("One soft bump of the camera when the honey hits (0 = none). Small: on this long lens a bump is magnified, and the " +
                 "zoom kick below already sells the hit without shaking the frame.")]
        [SerializeField, Min(0f)] private float _hitShake = 0.035f;
        [Tooltip("Zoom kick at the hit: degrees the lens narrows for a moment (0 = none). Reads as an impact with no shake.")]
        [SerializeField, Range(0f, 10f)] private float _hitZoom = 3.5f;
        [Tooltip("Seconds the zoom kick takes to go in (x) and to ease back out (y).")]
        [SerializeField] private Vector2 _hitZoomTiming = new(0.05f, 0.45f);
        [Tooltip("Gamepad rumble at the splat (low motor, high motor, seconds). Only on a peer whose camera is in the cinematic.")]
        [SerializeField] private Vector3 _hitRumble = new(0.35f, 0.6f, 0.16f);

        [Header("Shot 2: the bees arrive (medium)")]
        [Tooltip("Seconds of the medium shot.")]
        [SerializeField, Min(0.2f)] private float _mediumSeconds = PrankCinematicPlan.MediumSeconds;
        [Tooltip("Distance (m) from his face.")]
        [SerializeField, Min(0.5f)] private float _mediumDistance = 2f;
        [Tooltip("Degrees around him from straight in front, to his right, at the start and at the end (a slow arc).")]
        [SerializeField] private Vector2 _mediumYaw = new(38f, 50f);
        [Tooltip("Height (m) of the camera relative to his face.")]
        [SerializeField] private float _mediumHeight = 0.12f;
        [Tooltip("Where the camera aims (m) relative to his face: a little below, so his face sits high with room for the bees above.")]
        [SerializeField] private float _mediumAim = -0.18f;
        [Tooltip("Field of view of the medium shot.")]
        [SerializeField, Range(15f, 70f)] private float _mediumFov = 40f;

        [Header("Shot 3: the chase (wide, from a fixed place)")]
        [Tooltip("Seconds of the wide shot.")]
        [SerializeField, Min(0.2f)] private float _wideSeconds = PrankCinematicPlan.WideSeconds;
        [Tooltip("Distance (m) from the middle of the strip he runs along.")]
        [SerializeField, Min(2f)] private float _wideDistance = 7f;
        [Tooltip("Degrees around him from straight in front, to his right. Small: he runs to his right and left, across the frame.")]
        [SerializeField, Range(-45f, 45f)] private float _wideYaw = 18f;
        [Tooltip("Height (m) of the camera above his feet (a little high, over the bench and the car).")]
        [SerializeField] private float _wideHeight = 1.9f;
        [Tooltip("How far (m) behind where he stood the middle of his run is (same as the camper's Bee Chase Back).")]
        [SerializeField, Min(0f)] private float _wideBack = 1.8f;
        [Tooltip("Field of view at the start and end of the wide shot (a very slow push-in).")]
        [SerializeField] private Vector2 _wideFov = new(48f, 44f);
        [Tooltip("How much the camera pans after him (0 = it stays on the middle of his run, 1 = it keeps him centred).")]
        [SerializeField, Range(0f, 1f)] private float _widePan = 0.6f;
        [Tooltip("Seconds the pan lags behind him (higher = calmer).")]
        [SerializeField, Min(0.05f)] private float _wideLag = 0.45f;

        [Header("Comic stamp at the end (honey only)")]
        [Tooltip("A word stamped onto the screen near the end of the chase, before the fade out and the gnomes' win.")]
        [SerializeField] private bool _stamp = true;
        [Tooltip("Text key of the stamp in Resources/Textos.txt.")]
        [SerializeField] private string _stampKey = "cinematica.sello_miel";
        [Tooltip("Seconds before the end of the shots when the stamp slams in.")]
        [SerializeField, Min(0.1f)] private float _stampLead = 1.15f;
        [Tooltip("Seconds of the slam (big to its size, a little past it, settling).")]
        [SerializeField, Min(0.05f)] private float _stampSlam = 0.32f;
        [Tooltip("How big it starts, times its size.")]
        [SerializeField, Min(1f)] private float _stampFrom = 2.4f;
        [Tooltip("Tilt of the stamp (degrees).")]
        [SerializeField, Range(-30f, 30f)] private float _stampTilt = -8f;
        [Tooltip("Font size of the stamp (reference 1080p).")]
        [SerializeField, Min(10f)] private float _stampSize = 150f;
        [Tooltip("Where the stamp sits on the screen (0..1, from the bottom left).")]
        [SerializeField] private Vector2 _stampAnchor = new(0.5f, 0.62f);
        [Tooltip("Sound of the stamp (optional; Resources/PrankCinematicSounds when empty).")]
        [SerializeField] private SoundCue _stampCue;
        [Tooltip("Gamepad rumble when the stamp lands (low motor, high motor, seconds).")]
        [SerializeField] private Vector3 _stampRumble = new(0.4f, 0.2f, 0.12f);

        [Header("Transitions")]
        [Tooltip("Seconds of the fade in from black into the close-up.")]
        [SerializeField, Min(0f)] private float _fadeIn = 0.3f;
        [Tooltip("Seconds of the eased pull back from the close-up to the medium shot.")]
        [SerializeField, Min(0f)] private float _blendToMedium = 0.8f;
        [Tooltip("Seconds of the eased pull back from the medium shot to the wide shot.")]
        [SerializeField, Min(0f)] private float _blendToWide = 1f;
        [Tooltip("Seconds of each half of a dip to black, used instead of a blend that would pass through a wall.")]
        [SerializeField, Min(0.01f)] private float _dipSeconds = 0.18f;
        [Tooltip("Seconds of the fade to black at the end, and of the fade back in on the player's camera.")]
        [SerializeField] private Vector2 _fadeOut = new(0.3f, 0.35f);
        [Tooltip("Seconds of the fade to black and back when skipped.")]
        [SerializeField, Min(0.01f)] private float _skipFade = 0.18f;
        [Tooltip("Seconds before it can be skipped, so the hit itself is always seen.")]
        [SerializeField, Min(0f)] private float _skipAfter = 1.2f;
        [Tooltip("Height of each letterbox bar, as a fraction of the screen.")]
        [SerializeField, Range(0f, 0.2f)] private float _barHeight = 0.09f;
        [Tooltip("Seconds the camera's aim lags behind his face (absorbs his head's animation: no shake).")]
        [SerializeField, Min(0.01f)] private float _aimLag = 0.12f;
        [Tooltip("Seconds the camera's position lags behind him.")]
        [SerializeField, Min(0.01f)] private float _followLag = 0.35f;

        private const int ShotPriority = 1100;
        private static readonly float[] YawTries = { 0f, 12f, 24f, -12f, 36f, -24f, 50f, -36f };

        private CinemachineCamera _close, _medium, _wide;
        private CinemachineImpulseSource _impulse;
        private CinemachineBrain _brain;
        private bool _brainWasEnabled;
        private CinemachineBlendDefinition _savedBlend;
        private Coroutine _running;
        private bool _holding;
        private bool _skipped;

        private RectTransform _barTop, _barBottom;
        private Image _fade;
        private GameObject _overlay;
        private TMP_Text _skipHint;
        private TMP_Text _stampText;
        private float _stampAt = -1f;

        // The shots, chosen once at the start of each (angle and room), and the smoothed points they follow.
        private Vector3 _facing;
        private Vector3 _burstFeet;
        private Vector3 _closeDirection, _mediumDirection, _wideMiddle, _widePosition;
        private float _closeRoom, _mediumRoom;
        private Vector3 _aim, _aimVelocity, _follow, _followVelocity, _wideAim, _wideAimVelocity;
        private bool _closeLive, _mediumLive, _wideLive;

        /// <summary>True while the camera is away from the player.</summary>
        public bool IsPlaying => _running != null;

        /// <summary>
        /// Raised on this peer once a main prank's cinematic is over and the player's camera and control are back (also when it was
        /// skipped or cut short). For a prank whose cinematic cannot play on this peer (turned off, no camper bot, another cinematic
        /// owns the camera, no CinemachineBrain) it is raised at once, so anything waiting on it (the gnomes' victory, say) never
        /// hangs. Local presentation: raised on every peer, never replicated. The prank (Honey, Cone) is passed along.
        /// </summary>
        public static event System.Action<TrapKind> OnPrankCinematicFinished;

        private TrapKind _playing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = null;

        private void OnEnable()
        {
            if (Current == null)
                Current = this;
        }

        /// <summary>
        /// A main prank went off (the replicated burst counter moved, seen live). <paramref name="origin"/> is where it went off
        /// (the engine for the honey): the jet of honey comes from there.
        /// </summary>
        public static void OnPrankBurst(TrapKind prank, Vector3 origin)
        {
            Rumble.Pulse(0.75f, 0.8f, 0.4f);
            var cinematic = Current;
            if (cinematic == null)
                cinematic = new GameObject("PrankCinematic").AddComponent<PrankCinematic>();
            if (!cinematic.Play(prank, origin))
                RaiseFinished(prank);
        }

        private static void RaiseFinished(TrapKind prank)
        {
            var handlers = OnPrankCinematicFinished;
            if (handlers == null)
                return;
            try
            {
                handlers(prank);
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
            }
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
            _playing = prank;
            _running = StartCoroutine(Run(camper, head));
            return true;
        }

        // Built once, on the first play (never per frame).
        private void Build()
        {
            if (_close != null)
                return;

            _close = Shot("Cine_MielPrimerPlano", ShotPriority);
            _medium = Shot("Cine_AbejasPlanoMedio", ShotPriority + 1);
            _wide = Shot("Cine_PersecucionPlanoAbierto", ShotPriority + 2);
            _impulse = gameObject.AddComponent<CinemachineImpulseSource>();
            var definition = _impulse.ImpulseDefinition;
            definition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            definition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            definition.ImpulseDuration = 0.25f;
            BuildOverlay();
        }

        private CinemachineCamera Shot(string shotName, int priority)
        {
            var go = new GameObject(shotName);
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            var cam = go.AddComponent<CinemachineCamera>();
            cam.Priority = priority;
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
            BuildHoneyLens(root); // First, so the bars, the stamp and the fade stay on top of the honey.
            _barTop = Bar("BarraArriba", root, 1f);
            _barBottom = Bar("BarraAbajo", root, 0f);

            _skipHint = BotFeedbackHUD.MakeText(_barBottom, "Saltar", 30f, new Color(1f, 1f, 1f, 0.8f), UiTheme.Safe);
            var hint = _skipHint.rectTransform;
            hint.anchorMin = hint.anchorMax = new Vector2(1f, 0.5f);
            hint.pivot = new Vector2(1f, 0.5f);
            hint.anchoredPosition = new Vector2(-48f, 0f);
            hint.sizeDelta = new Vector2(600f, 60f);
            _skipHint.alignment = TextAlignmentOptions.Right;

            // The comic stamp (under the fade, so it goes out with the shot).
            var theme = UiTheme.Safe;
            _stampText = BotFeedbackHUD.MakeText(root, "Sello", _stampSize, theme.ember, theme);
            var stamp = _stampText.rectTransform;
            stamp.anchorMin = stamp.anchorMax = _stampAnchor;
            stamp.sizeDelta = new Vector2(1600f, 260f);
            _stampText.enabled = false;

            // Full-screen black for the fades in and out and the dips between shots (on top of everything of the cinematic).
            var fade = new GameObject("Fundido", typeof(RectTransform), typeof(Image));
            var fadeRect = (RectTransform)fade.transform;
            fadeRect.SetParent(root, false);
            fadeRect.anchorMin = Vector2.zero;
            fadeRect.anchorMax = Vector2.one;
            fadeRect.offsetMin = fadeRect.offsetMax = Vector2.zero;
            _fade = fade.GetComponent<Image>();
            _fade.color = new Color(0f, 0f, 0f, 0f);
            _fade.raycastTarget = false;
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
            _stampAt = -1f;
            _stampText.enabled = false;
            SetFade(1f);
            SetBars(0f);
            _overlay.SetActive(true);
            HideStage(camper);

            // 1. Close-up, cut to behind the black (never a fly-through from the player's camera).
            _facing = Facing(camper);
            _burstFeet = camper.transform.position;
            var face = FacePointNow(camper, head);
            _aim = _follow = face;
            _aimVelocity = _followVelocity = Vector3.zero;
            _closeDirection = ChooseDirection(face, _facing, _closeYaw, _closeDistance.x, _closeHeight, camper, out _closeRoom);
            // The angle may not be the planned one (something in the way): the honey goes on the side the camera really sees.
            if (_playing == TrapKind.Honey)
                AimHoney(face, _facing, _closeDirection);
            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            _close.gameObject.SetActive(true);
            _closeLive = true;
            PlaceShots(0f, camper, head, 0f);

            var mediumAt = PrankCinematicPlan.ShotStart(PrankShot.Medium, _closeSeconds, _mediumSeconds, _wideSeconds);
            var wideAt = PrankCinematicPlan.ShotStart(PrankShot.Wide, _closeSeconds, _mediumSeconds, _wideSeconds);
            var end = PrankCinematicPlan.Length(_closeSeconds, _mediumSeconds, _wideSeconds);
            var mediumStep = 0; // 0 waiting, 1 chosen (blend or dip decided), 2 on air
            var wideStep = 0;
            var mediumDip = false;
            var wideDip = false;
            var closeOffAt = float.MaxValue;
            var mediumOffAt = float.MaxValue;
            var fadeStart = 0f;
            var fadeSeconds = _fadeIn;
            var fadeFrom = 1f;
            var fadeTo = 0f;
            var hit = false;
            var t = 0f;
            while (true)
            {
                if (camper == null || !camper.IsPresentable)
                {
                    _skipped = true; // He is gone (left, despawned): out quickly.
                    break;
                }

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

                if (t >= end)
                    break;

                // 2. Medium shot: chosen a dip's length before it starts, so a dip to black can begin in time.
                if (mediumStep == 0 && t >= mediumAt - _dipSeconds)
                {
                    mediumStep = 1;
                    var at = FacePointNow(camper, head);
                    _mediumDirection = ChooseDirection(at, _facing, _mediumYaw.x, _mediumDistance, _mediumHeight, camper, out _mediumRoom);
                    mediumDip = !PathClear(_close.transform.position, at + _mediumDirection * _mediumRoom + Vector3.up * _mediumHeight, camper);
                    if (mediumDip)
                        StartFade(t, _dipSeconds, CurrentFade(), 1f, ref fadeStart, ref fadeSeconds, ref fadeFrom, ref fadeTo);
                }
                if (mediumStep == 1 && t >= mediumAt)
                {
                    mediumStep = 2;
                    _brain.DefaultBlend = mediumDip
                        ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f)
                        : new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, _blendToMedium);
                    _medium.gameObject.SetActive(true);
                    _mediumLive = true;
                    closeOffAt = t + (mediumDip ? 0f : _blendToMedium) + 0.1f;
                    if (mediumDip)
                        StartFade(t, _dipSeconds, 1f, 0f, ref fadeStart, ref fadeSeconds, ref fadeFrom, ref fadeTo);
                }

                // 3. Wide shot, from a fixed place over the strip he runs along.
                if (wideStep == 0 && t >= wideAt - _dipSeconds)
                {
                    wideStep = 1;
                    _wideMiddle = _burstFeet - _facing * _wideBack + Vector3.up * 1.1f;
                    var direction = ChooseDirection(_wideMiddle, _facing, _wideYaw, _wideDistance, _wideHeight - 1.1f, camper, out var room);
                    _widePosition = _wideMiddle + direction * Mathf.Max(3f, room) + Vector3.up * (_wideHeight - 1.1f);
                    _wideAim = _wideMiddle;
                    _wideAimVelocity = Vector3.zero;
                    var from = _medium.gameObject.activeSelf ? _medium.transform.position : _close.transform.position;
                    wideDip = !PathClear(from, _widePosition, camper);
                    if (wideDip)
                        StartFade(t, _dipSeconds, CurrentFade(), 1f, ref fadeStart, ref fadeSeconds, ref fadeFrom, ref fadeTo);
                }
                if (wideStep == 1 && t >= wideAt)
                {
                    wideStep = 2;
                    _brain.DefaultBlend = wideDip
                        ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f)
                        : new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, _blendToWide);
                    _wide.gameObject.SetActive(true);
                    _wideLive = true;
                    mediumOffAt = t + (wideDip ? 0f : _blendToWide) + 0.1f;
                    closeOffAt = Mathf.Min(closeOffAt, t);
                    if (wideDip)
                        StartFade(t, _dipSeconds, 1f, 0f, ref fadeStart, ref fadeSeconds, ref fadeFrom, ref fadeTo);
                }

                // A shot that was blended away from stops being evaluated once the blend is done.
                if (_closeLive && t >= closeOffAt)
                {
                    _closeLive = false;
                    _close.gameObject.SetActive(false);
                }
                if (_mediumLive && t >= mediumOffAt)
                {
                    _mediumLive = false;
                    _medium.gameObject.SetActive(false);
                }

                if (!hit && t >= _hitAt)
                {
                    hit = true;
                    if (_hitShake > 0f)
                        _impulse.GenerateImpulseWithVelocity(-_closeDirection * _hitShake);
                }

                // The stamp near the end of the chase, before the fade out and the gnomes' win.
                if (_stampAt < 0f && _stamp && _playing == TrapKind.Honey && t >= end - _stampLead)
                    ShowStamp(t);
                UpdateStamp(t);

                SetBars(PrankCinematicPlan.Progress(t, 0f, 0.35f));
                SetFade(PrankCinematicPlan.Fade(t, fadeStart, fadeSeconds, fadeFrom, fadeTo));
                PlaceShots(t, camper, head, Time.deltaTime);
                UpdateStage(t, camper, head);
                yield return null;
                t += Time.deltaTime;
            }

            // Out: fade to black while the shot keeps playing, cut back to the player behind the black, then fade in on his camera.
            var outSeconds = _skipped ? _skipFade : _fadeOut.x;
            var black = CurrentFade();
            _skipHint.enabled = false;
            for (var o = 0f; o < outSeconds; o += Time.deltaTime)
            {
                SetFade(PrankCinematicPlan.Fade(o, 0f, outSeconds, black, 1f));
                if (camper != null && camper.IsPresentable)
                    PlaceShots(t + o, camper, head, Time.deltaTime);
                yield return null;
            }

            SetFade(1f);
            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            StopShots();
            RestoreStage();
            yield return null; // The brain cuts to the player's camera under the black.

            var inSeconds = _skipped ? _skipFade : _fadeOut.y;
            for (var o = 0f; o < inSeconds; o += Time.deltaTime)
            {
                var k = PrankCinematicPlan.Progress(o, 0f, inSeconds);
                SetFade(1f - k);
                SetBars(1f - k);
                yield return null;
            }

            // Released after the fade, so the key that skipped doesn't also jump.
            Hold(false);
            Finish();
        }

        // Every live shot, placed from the smoothed points: the aim lags a little behind his face, the position a little more.
        private void PlaceShots(float t, CampistaBot camper, Transform head, float dt)
        {
            var face = FacePointNow(camper, head);
            if (dt > 0f)
            {
                _aim = Vector3.SmoothDamp(_aim, face, ref _aimVelocity, _aimLag, Mathf.Infinity, dt);
                _follow = Vector3.SmoothDamp(_follow, face, ref _followVelocity, _followLag, Mathf.Infinity, dt);
            }

            if (_closeLive)
            {
                // A slow push-in over the whole shot and its blend out (eased: it starts and ends at rest).
                var k = PrankCinematicPlan.Progress(t, 0f, _closeSeconds + _blendToMedium);
                var room = _closeRoom / Mathf.Max(0.01f, _closeDistance.x);
                var distance = Mathf.Lerp(_closeDistance.x, _closeDistance.y, k) * Mathf.Min(1f, room);
                var kick = _hitZoom * PrankCinematicPlan.Punch(t - _hitAt, _hitZoomTiming.x, _hitZoomTiming.y);
                Place(_close, _follow + _closeDirection * distance + Vector3.up * _closeHeight, _aim, _closeFov - kick);
            }

            if (_mediumLive)
            {
                // A slow arc around him over the shot and its blend out.
                var mediumAt = PrankCinematicPlan.ShotStart(PrankShot.Medium, _closeSeconds, _mediumSeconds, _wideSeconds);
                var k = PrankCinematicPlan.Progress(t, mediumAt, _mediumSeconds + _blendToWide);
                var direction = Quaternion.AngleAxis((_mediumYaw.y - _mediumYaw.x) * k, Vector3.up) * _mediumDirection;
                Place(_medium, _follow + direction * _mediumRoom + Vector3.up * _mediumHeight, _aim + Vector3.up * _mediumAim, _mediumFov);
            }

            if (_wideLive)
            {
                // The camera stays put; its aim drifts after him, part of the way and with a lag, so the pan stays calm.
                var wideAt = PrankCinematicPlan.ShotStart(PrankShot.Wide, _closeSeconds, _mediumSeconds, _wideSeconds);
                var chest = camper.transform.position + Vector3.up * 1.1f;
                var target = Vector3.Lerp(_wideMiddle, chest, _widePan);
                if (dt > 0f)
                    _wideAim = Vector3.SmoothDamp(_wideAim, target, ref _wideAimVelocity, _wideLag, Mathf.Infinity, dt);
                var k = PrankCinematicPlan.Progress(t, wideAt, _wideSeconds);
                Place(_wide, _widePosition, _wideAim, Mathf.Lerp(_wideFov.x, _wideFov.y, k));
            }
        }

        private void StopShots()
        {
            _closeLive = _mediumLive = _wideLive = false;
            if (_close != null)
                _close.gameObject.SetActive(false);
            if (_medium != null)
                _medium.gameObject.SetActive(false);
            if (_wide != null)
                _wide.gameObject.SetActive(false);
        }

        private static void StartFade(float t, float seconds, float from, float to, ref float start, ref float length, ref float fadeFrom,
            ref float fadeTo)
        {
            start = t;
            length = seconds;
            fadeFrom = from;
            fadeTo = to;
        }

        private static bool SkipPressed()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
                return true;
            var pad = Gamepad.current;
            return pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame);
        }

        private void ShowStamp(float t)
        {
            _stampAt = t;
            var text = Loc.T(_stampKey);
            if (string.IsNullOrEmpty(text) || text == _stampKey)
                return; // No text for it: no stamp (and no sound for nothing).
            _stampText.text = text;
            _stampText.fontSize = _stampSize;
            _stampText.enabled = true;
            var cue = _stampCue != null ? _stampCue : PrankCinematicSounds.Defaults != null ? PrankCinematicSounds.Defaults.Stamp : null;
            if (cue != null)
                cue.Play();
            Rumble.Pulse(_stampRumble.x, _stampRumble.y, _stampRumble.z);
        }

        // Slams in from big with a small overshoot, a little tilted; fades in over the first part of the slam.
        private void UpdateStamp(float t)
        {
            if (_stampAt < 0f || !_stampText.enabled)
                return;
            var k = (t - _stampAt) / _stampSlam;
            var scale = PrankCinematicPlan.StampScale(k, _stampFrom);
            var rect = _stampText.rectTransform;
            rect.localScale = new Vector3(scale, scale, 1f);
            rect.localRotation = Quaternion.Euler(0f, 0f, _stampTilt);
            var color = _stampText.color;
            color.a = Mathf.Clamp01(k * 3f);
            _stampText.color = color;
        }

        private void SetBars(float amount)
        {
            var height = 1080f * _barHeight * Mathf.Clamp01(amount);
            _barTop.sizeDelta = new Vector2(0f, height);
            _barBottom.sizeDelta = new Vector2(0f, height);
        }

        private void SetFade(float alpha)
        {
            var color = _fade.color;
            color.a = Mathf.Clamp01(alpha);
            _fade.color = color;
        }

        private float CurrentFade() => _fade != null ? _fade.color.a : 0f;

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

            if (_stampText != null)
                _stampText.enabled = false;
            _stampAt = -1f;
            EndHoneyMask();
            if (_overlay != null)
                _overlay.SetActive(false);
            var wasRunning = _running != null;
            _running = null;
            if (wasRunning)
                RaiseFinished(_playing);
        }

        // Unloaded or disabled mid-cinematic: give the camera, the HUD and the controls back, and clear the show.
        private void OnDisable()
        {
            var wasRunning = _running != null;
            if (_running != null)
                StopCoroutine(_running);
            StopShots();
            RestoreStage();
            if (wasRunning || _holding)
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
