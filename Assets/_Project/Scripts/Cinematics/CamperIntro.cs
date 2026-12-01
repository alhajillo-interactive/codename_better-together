using System.Collections;
using BetterTogether.Audio;
using BetterTogether.Diagnostics;
using BetterTogether.Environment;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace BetterTogether.Cinematics
{
    /// <summary>
    /// Alturas intro (Docs/v2/intro-campista.md): the old man drives his motorhome like a maniac through the forest, hits a giant
    /// puffball that catapults him over the canopy (breaking it), crash-lands in the clearing, is shot out of the door and
    /// unpacks the camp in a cartoon montage, then takes a selfie at arm's length. About 25 s, skippable with Space or Esc.
    /// Look-dev scene only, local presentation: no network state, no colliders touched (the design colliders never move). Uses
    /// Cinemachine cameras through a brain that exists only while it plays; afterwards the HeightTestWalker drives the camera
    /// again. Slow motion is the cinematic's own clock (never Time.timeScale).
    /// </summary>
    public class CamperIntro : MonoBehaviour
    {
        [Header("Motorhome (the dressed instance at the camp)")]
        [Tooltip("Motorhome root; it rests at its design position and is moved along the route during the intro.")]
        [SerializeField] private Transform _caravan;
        [Tooltip("Body part (squashes, rocks on the suspension).")]
        [SerializeField] private Transform _body;
        [Tooltip("Door part (bursts open).")]
        [SerializeField] private Transform _door;
        [Tooltip("Satellite dish part (spins on the crash).")]
        [SerializeField] private Transform _dish;
        [Tooltip("Electric awning part (retracted while driving).")]
        [SerializeField] private Transform _awning;
        [Tooltip("Awning poles (hidden until the awning is out).")]
        [SerializeField] private Transform _awningPoles;
        [Tooltip("The four wheels (spin about their local Z).")]
        [SerializeField] private Transform[] _wheels;

        [Header("Cast and props")]
        [Tooltip("Provisional old-man puppet.")]
        [SerializeField] private ViejitoPuppet _puppet;
        [Tooltip("Giant puffball at the launch point.")]
        [SerializeField] private Transform _puffball;
        [Tooltip("Camp props he unpacks, in throwing order (their placed pose is where they land).")]
        [SerializeField] private Transform[] _items;
        [Tooltip("Per item: 0 lands plain, 1 unfolds upwards (table, chairs), 2 pops open (tent).")]
        [SerializeField] private int[] _itemStyle;
        [Tooltip("Terrain height along the drive, from DriveStart to Launch (evenly spaced samples).")]
        [SerializeField] private float[] _driveGround;
        [Tooltip("Terrain height at the launch point.")]
        [SerializeField] private float _launchGround;

        [Header("Opening (road, map, meadow) and the gnomes")]
        [Tooltip("Terrain height along the road, from RoadStart to Curve (evenly spaced samples).")]
        [SerializeField] private float[] _roadGround;
        [Tooltip("Terrain height in the meadow where he lands.")]
        [SerializeField] private float _meadowGround;
        [Tooltip("The giant road map stuck on the windshield (child of the body).")]
        [SerializeField] private Transform _map;
        [Tooltip("Terrain heights on a 1 m grid from (-40, -40) to (40, 40), row by row along X, for placing cameras over the ground.")]
        [SerializeField] private float[] _terrain;
        [Tooltip("Three gnomes in the grass who feel the crash and peek at the motorhome.")]
        [SerializeField] private Transform[] _gnomes;

        [Header("Effects")]
        [Tooltip("Ground dust (emitted by hand).")]
        [SerializeField] private ParticleSystem _dust;
        [Tooltip("Black exhaust smoke.")]
        [SerializeField] private ParticleSystem _smoke;
        [Tooltip("Leaves torn from the canopy.")]
        [SerializeField] private ParticleSystem _leaves;
        [Tooltip("Spores of the puffball.")]
        [SerializeField] private ParticleSystem _spores;
        [Tooltip("Handheld camera noise profile.")]
        [SerializeField] private NoiseSettings _handheld;
        [Tooltip("Font of the comic sound effects and the title.")]
        [SerializeField] private TMP_FontAsset _font;

        [Header("Daylight while the intro plays (restored afterwards)")]
        [Tooltip("Sun intensity during the intro.")]
        [SerializeField] private float _daySun = 1.35f;
        [Tooltip("Sun colour during the intro.")]
        [SerializeField] private Color _daySunColour = new(1f, 0.95f, 0.86f);
        [Tooltip("Sun pitch (degrees) during the intro: high noon reads best.")]
        [SerializeField] private float _daySunPitch = 52f;
        [Tooltip("Flat ambient colour during the intro.")]
        [SerializeField] private Color _dayAmbient = new(0.78f, 0.78f, 0.86f);
        [Tooltip("Fog colour during the intro.")]
        [SerializeField] private Color _dayFog = new(0.86f, 0.84f, 0.92f);

        [Header("Sounds")]
        [SerializeField, Tooltip("Horn.")] private SoundCue _horn;
        [SerializeField, Tooltip("Puffball bounce.")] private SoundCue _boing;
        [SerializeField, Tooltip("Crash landing.")] private SoundCue _crash;
        [SerializeField, Tooltip("Branches snapping.")] private SoundCue _snap;
        [SerializeField, Tooltip("Leaves rustling.")] private SoundCue _rustle;
        [SerializeField, Tooltip("Body hitting the ground.")] private SoundCue _thud;
        [SerializeField, Tooltip("Prop landing / popping open.")] private SoundCue _pop;
        [SerializeField, Tooltip("Phone camera shutter.")] private SoundCue _shutter;
        [SerializeField, Tooltip("Final fanfare.")] private SoundCue _fanfare;

        [Header("Tuning")]
        [Tooltip("Play when the scene starts.")]
        [SerializeField] private bool _playOnStart = true;
        [Tooltip("Flight time of the catapult jump (s of cinematic time, before slow motion).")]
        [SerializeField] private float _flightTime = 3.0f;
        [Tooltip("Apex height of the jump over the canopy (m).")]
        [SerializeField] private float _apex = 12f;
        [Tooltip("Cinematic clock rate during the mid-air close-up.")]
        [SerializeField] private float _slowMotion = 0.4f;

        // Motorhome frame: forward is +X, its centre of mass sits this high over the pivot.
        private static readonly Vector3 CentreOfMass = new(0.6f, 1.3f, 0f);
        // Seated in the cab: his chest at the window sill (1.55 m), only head, shoulders and one arm out of the window.
        private static readonly Vector3 DriverWindow = new(2.25f, 0.18f, 0.82f);
        private static readonly int MovementId = Animator.StringToHash("Movement");

        private Quaternion _mapRest;
        private Vector3 _mapRestPosition;
        private bool _mapFlap;
        private Animator[] _gnomeAnimators;
        private bool[] _gnomeWalks;
        private Vector3[] _gnomeRest;
        private Quaternion[] _gnomeRestRotation;
        private Transform _aimGnomes, _aimMap, _aimSign, _aimPuffball;

        private float _rate = 1f;
        private float Dt => Time.deltaTime * _rate;

        private CinemachineBrain _brain;
        private HeightTestWalker _walker;
        private Camera _camera;
        private CinemachineCamera _live;
        private CinemachineCamera[] _shots;
        private Transform _aimCaravan, _aimSpot, _aimDoor, _flightRig;
        private float[] _shotAmplitude;
        private float _shake;

        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private Vector3 _bodyPosition, _bodyScale, _awningScale, _polesScale, _puffballScale;
        private Quaternion _bodyRotation, _doorRotation, _dishRotation;
        private Quaternion[] _wheelRest;
        private float[] _wheelSign;
        private float _wheelAngle;
        private Vector3[] _itemPosition, _itemScale;
        private Quaternion[] _itemRotation;

        // Plants along the route: knocked once, wobbled by hand, then handed back to their LivingPlant.
        private Transform[] _plants;
        private LivingPlant[] _plantLife;
        private float[] _plantTop, _plantHit;
        private Quaternion[] _plantRest;
        private Vector3[] _plantAxis;
        private int _plantCount;
        private float _nextSnap;

        // Comic sound effects (world text) and the letterbox UI.
        private TextMeshPro[] _words;
        private float[] _wordAge;
        private float[] _wordLife;
        private TextMeshProUGUI[] _wordTexts;
        private Vector3[] _wordAnchor;
        private RectTransform _barTop, _barBottom;
        private TextMeshProUGUI _title, _subtitle, _hint;
        private Image _flash;
        private Coroutine _run;
        private bool _playing;
        private float _smokeTimer;
        private GameObject _gnomeReference;
        private Vector3 _gnomeHome;
        private Quaternion _gnomeHomeRotation;
        private bool _gnomeMoved;
        private Vector3 _gnomeScale;

        // Scenery that would block a shot (tall plants, rocks, props between the lens and the subject) is hidden while it does.
        private Renderer[] _occluders;
        private Bounds[] _occluderBounds;

        // ---------------- lifecycle ----------------

        /// <summary>Editor builder hook: whether the intro plays on its own when the scene starts (the burrow door plays it otherwise).</summary>
        public void SetPlayOnStart(bool value) => _playOnStart = value;

        /// <summary>True while the intro is playing.</summary>
        public bool IsPlaying => _playing;

        private void Start()
        {
            if (_playOnStart)
                Play();
        }

        /// <summary>Plays the intro (once at a time): on start, or when the gnomes open the burrow door.</summary>
        public void Play()
        {
            if (_playing || _caravan == null || _puppet == null)
                return;

            _camera = Camera.main;
            _walker = FindFirstObjectByType<HeightTestWalker>();
            if (_walker != null)
                _walker.enabled = false;

            // The old fox stand-in is replaced by the old man for good; the gnome stand-in waits for its photobomb.
            var camperReference = GameObject.Find("CampistaReferencia");
            if (camperReference != null)
                camperReference.SetActive(false);
            _gnomeReference = GameObject.Find("GnomoReferencia");
            if (_gnomeReference != null)
            {
                _gnomeScale = _gnomeReference.transform.localScale;
                _gnomeReference.SetActive(false);
            }

            Daylight(true);
            CacheRest();
            CacheGnomes();
            CollectPlants();
            CollectOccluders();
            BuildCameras();
            BuildUi();
            BuildWords();
            _playing = true;
            _run = StartCoroutine(Run());
#if UNITY_EDITOR
            // Look-dev review: with the editor pref set, the intro saves a frame every 0.4 s to that folder.
            var folder = UnityEditor.EditorPrefs.GetString("GnoMore.IntroShots", string.Empty);
            if (!string.IsNullOrEmpty(folder))
                StartCoroutine(Record(folder));
#endif
        }

#if UNITY_EDITOR
        private IEnumerator Record(string folder)
        {
            System.IO.Directory.CreateDirectory(folder);
            var target = new RenderTexture(960, 540, 24);
            var pixels = new Texture2D(960, 540, TextureFormat.RGB24, false);
            var frame = 0;
            var wait = new WaitForEndOfFrame();
            for (var next = 0f; _playing || frame == 0; frame++)
            {
                while (Time.time < next)
                    yield return null;
                next = Time.time + 0.4f;
                yield return wait;
                var screen = ScreenCapture.CaptureScreenshotAsTexture();
                Graphics.Blit(screen, target);
                Destroy(screen);
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, $"f{frame:000}_{Time.time:00.0}.png"), pixels.EncodeToPNG());
            }

            target.Release();
        }

#endif

        private void Update()
        {
            if (_puppet != null)
                _puppet.Tick(Dt);
            if (!_playing)
                return;

            if (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame))
            {
                Skip();
                return;
            }

            UpdatePlants();
            KeepCameraAboveGround();
            UpdateOcclusion();
            if (_mapFlap && _map != null)
            {
                var t = Time.time;
                _map.localRotation = _mapRest * Quaternion.Euler(Mathf.Sin(t * 23f) * 3f, Mathf.Sin(t * 17f) * 2f, Mathf.Sin(t * 29f) * 1.5f);
                _map.localPosition = _mapRestPosition + new Vector3(0f, Mathf.Sin(t * 31f) * 0.015f, 0f);
            }
            UpdateWords();
            UpdateShake();
        }

        // ---------------- the script ----------------

        private IEnumerator Run()
        {
            PrepareStart();
            StartCoroutine(Letterbox(true, 0.5f));

            // 0a. The road: the motorhome comes up the road with a giant map stuck over the windshield.
            Cut(10);
            yield return DriveRoad(0f, 0.6f, 2.3f);

            // 0b. Close: the old man leans out of the window, nose to the map, tracing the route with a finger.
            Cut(11);
            Word("?", _puppet.Head.position + Vector3.up * 0.5f, Color.white, 3.2f, 1.5f);
            yield return DriveRoad(0.6f, 1f, 1.6f);

            // 0c. The bend: the road turns left, he goes straight on, off the road and through the air into the meadow.
            Cut(15);
            yield return Wait(0.7f);
            Cut(12);
            yield return HopToMeadow();

            // 1. Arrival: low by the track, the motorhome tears past the lens honking.
            Cut(0);
            StartCoroutine(After(0.5f, () => { Play(_horn); Word("HONK!", _caravan.position + Vector3.up * 3.4f, new Color(1f, 0.77f, 0f), 2.6f, 1.1f); }));
            yield return Drive(0f, 0.6f, 2.4f);

            // 2. Cab: the old man leaning out of the window, screaming at the forest.
            Cut(1);
            yield return Drive(0.6f, 0.78f, 0.85f);

            // 3a. Wide: the giant puffball dead ahead, and him heading straight for it.
            Cut(2);
            yield return Drive(0.78f, 0.93f, 0.7f);
            Cut(16);
            yield return Drive(0.93f, 1f, 0.45f);

            // 3. Trampoline: straight into the giant puffball.
            yield return Catapult();

            // 4-6. Flight over the canopy, a barrel roll in slow motion, then the crash in the clearing.
            yield return Fly();
            yield return Land();

            // 6b. The gnomes in the grass feel the crash, look at each other and peek at the motorhome.
            yield return Gnomes();

            // 7. The door: a pause, then he is fired out of it.
            Blend(6, 0.6f);
            yield return Wait(0.9f);
            yield return Ejected();

            // 8. On the ground, glasses crooked, sees nothing.
            Cut(7);
            yield return GetUp();

            // 9. Unpacking montage.
            Blend(8, 1.2f);
            StartCoroutine(Orbit(8, 6.4f));
            yield return Unpack();

            // 10. Selfie and title.
            Blend(9, 1.4f);
            yield return Finale();
            Finish();
        }

        private void PrepareStart()
        {
            foreach (var item in _items)
                if (item != null)
                    item.gameObject.SetActive(false);
            if (_awning != null)
                _awning.localScale = new Vector3(_awningScale.x, _awningScale.y, _awningScale.z * 0.03f);
            if (_awningPoles != null)
                _awningPoles.gameObject.SetActive(false);

            // The old man rides in the driver's window, leaning out; his legs are inside the cab.
            _puppet.transform.SetParent(_body, false);
            _puppet.transform.localPosition = DriverWindow;
            _puppet.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, 9f);
            _puppet.ShowLegs(false);
            _puppet.Pose = PuppetPose.ReadMap;
            if (_map != null)
            {
                _map.gameObject.SetActive(true);
                _mapRest = _map.localRotation;
                _mapRestPosition = _map.localPosition;
                _mapFlap = true;
            }

            if (_gnomes != null)
                for (var i = 0; i < _gnomes.Length; i++)
                    if (_gnomes[i] != null)
                        _gnomes[i].gameObject.SetActive(true);
        }

        // ---------------- motorhome ----------------

        private Vector3 DriveDirection => (CamperIntroPath.Launch - CamperIntroPath.DriveStart).normalized;

        private static Quaternion Heading(Vector3 direction) =>
            Quaternion.LookRotation(new Vector3(direction.x, 0f, direction.z)) * Quaternion.Euler(0f, -90f, 0f);

        private float GroundAt(float f)
        {
            if (_driveGround == null || _driveGround.Length == 0)
                return 0f;
            var x = Mathf.Clamp01(f) * (_driveGround.Length - 1);
            var i = Mathf.Min((int)x, _driveGround.Length - 2);
            return i < 0 ? _driveGround[0] : Mathf.Lerp(_driveGround[i], _driveGround[i + 1], x - i);
        }

        private IEnumerator Drive(float from, float to, float duration)
        {
            var direction = DriveDirection;
            var side = Vector3.Cross(Vector3.up, direction);
            var length = Vector3.Distance(CamperIntroPath.DriveStart, CamperIntroPath.Launch);
            for (var t = 0f; t < duration; t += Dt)
            {
                var f = Mathf.Lerp(from, to, t / duration);
                // Zigzag that calms down as he lines up with the puffball, hopping over every bump.
                var weave = Mathf.Sin(f * Mathf.PI * 3.2f) * 1.3f * (1f - f * 0.8f);
                var weaveSlope = Mathf.Cos(f * Mathf.PI * 3.2f) * 1.3f * Mathf.PI * 3.2f / length;
                var hop = Mathf.Abs(Mathf.Sin(f * 46f)) * 0.16f;
                var p = Vector3.Lerp(CamperIntroPath.DriveStart, CamperIntroPath.Launch, f) + side * weave;
                p.y = GroundAt(f) + hop;
                var heading = Heading(direction + side * weaveSlope * 1.6f);
                _caravan.SetPositionAndRotation(p, heading);
                Suspension(Mathf.Sin(f * 46f) * 3.5f, Mathf.Sin(f * 31f) * 3f, 0f);
                SpinWheels(length / Mathf.Max(duration, 0.01f) * (to - from));
                Exhaust(0.04f);
                if (Mathf.Repeat(t, 0.12f) < Dt)
                    Puff(_dust, _caravan.position + side * 1.2f, 3);
                KnockPlants(direction);
                yield return null;
            }
        }

        // ---------------- opening: road, map, meadow ----------------

        private Vector3 RoadDirection => (CamperIntroPath.Curve - CamperIntroPath.RoadStart).normalized;

        private float RoadGroundAt(float f)
        {
            if (_roadGround == null || _roadGround.Length < 2)
                return 0f;
            var x = Mathf.Clamp01(f) * (_roadGround.Length - 1);
            var i = Mathf.Min((int)x, _roadGround.Length - 2);
            return Mathf.Lerp(_roadGround[i], _roadGround[i + 1], x - i);
        }

        /// <summary>Terrain height at a world point (bilinear on the baked 1 m grid).</summary>
        private float TerrainAt(float x, float z)
        {
            const int size = 81;
            if (_terrain == null || _terrain.Length != size * size)
                return 0f;
            var gx = Mathf.Clamp(x + 40f, 0f, size - 1.001f);
            var gz = Mathf.Clamp(z + 40f, 0f, size - 1.001f);
            int ix = (int)gx, iz = (int)gz;
            float fx = gx - ix, fz = gz - iz;
            var a = Mathf.Lerp(_terrain[iz * size + ix], _terrain[iz * size + ix + 1], fx);
            var b = Mathf.Lerp(_terrain[(iz + 1) * size + ix], _terrain[(iz + 1) * size + ix + 1], fx);
            return Mathf.Lerp(a, b, fz);
        }

        private static Vector3 Flatten(Vector3 p) => new(p.x, 0f, p.z);

        /// <summary>A camera spot this high over the terrain.</summary>
        private Vector3 OverGround(Vector3 p, float height) => new(p.x, TerrainAt(p.x, p.z) + height, p.z);

        private Vector3 RoadCamera()
        {
            var p = Vector3.Lerp(CamperIntroPath.RoadStart, CamperIntroPath.Curve, 0.85f) + new Vector3(-4.8f, 0f, 2.5f);
            return OverGround(p, 1.3f);
        }

        // Low, beyond the puffball and a little to the side: it fills the foreground and he charges straight at it.
        private Vector3 PuffballCamera() => OverGround(_puffball.position + DriveDirection * 3f - Vector3.Cross(Vector3.up, DriveDirection) * 7.5f, 1.6f);

        private Vector3 SignCamera() => OverGround(CamperIntroPath.Curve + new Vector3(1.8f, 0f, -3.2f), 1.6f);

        private Vector3 CurveCamera()
        {
            var p = CamperIntroPath.Curve + new Vector3(6.5f, 0f, 4f);
            return OverGround(p, 2.4f);
        }

        private IEnumerator DriveRoad(float from, float to, float duration)
        {
            // Fast and dead straight down the middle: he cannot see a thing past the map.
            var direction = RoadDirection;
            var length = Vector3.Distance(CamperIntroPath.RoadStart, CamperIntroPath.Curve);
            for (var t = 0f; t < duration; t += Dt)
            {
                var f = Mathf.Lerp(from, to, t / duration);
                var p = Vector3.Lerp(CamperIntroPath.RoadStart, CamperIntroPath.Curve, f);
                p.y = RoadGroundAt(f) + Mathf.Abs(Mathf.Sin(f * 30f)) * 0.06f;
                _caravan.SetPositionAndRotation(p, Heading(direction));
                Suspension(Mathf.Sin(f * 30f) * 1.5f, Mathf.Sin(f * 21f) * 1.5f, 0f);
                SpinWheels(length / Mathf.Max(duration, 0.01f) * (to - from));
                Exhaust(0.05f);
                yield return null;
            }
        }

        private IEnumerator HopToMeadow()
        {
            // Straight on at the bend: off the road, a hop through the air, the map torn away by the wind, into the meadow.
            var start = _caravan.position;
            var startYaw = _caravan.rotation.eulerAngles.y;
            var end = CamperIntroPath.DriveStart;
            end.y = _meadowGround;
            var endYaw = Heading(DriveDirection).eulerAngles.y;
            // Straight into the puffball at the bend: it squashes and kicks the motorhome up.
            var bump = transform.Find("BejinCurva");
            if (bump != null)
            {
                var rest = bump.localScale;
                var heading = _caravan.rotation;
                for (var t = 0f; t < 0.3f; t += Dt)
                {
                    var k = t / 0.3f;
                    var squash = Mathf.Sin(k * Mathf.PI);
                    bump.localScale = new Vector3(rest.x * (1f + squash * 0.5f), rest.y * (1f - squash * 0.65f), rest.z * (1f + squash * 0.5f));
                    _caravan.SetPositionAndRotation(start + (end - start).normalized * (k * 1.6f), heading * Quaternion.Euler(0f, 0f, -squash * 10f));
                    SpinWheels(14f);
                    yield return null;
                }

                Play(_boing);
                Word("BOING!", bump.position + Vector3.up * 2.2f, new Color(0.4f, 1f, 0.9f), 2.4f, 1f);
                _spores.transform.position = bump.position + Vector3.up;
                _spores.Emit(50);
                StartCoroutine(Spring(bump, rest, 0.5f));
                start = _caravan.position;
            }

            _puppet.Pose = PuppetPose.Flail;
            // After the BOING, so the two never pile up.
            StartCoroutine(After(0.45f, () => Word("!?", _puppet.Head.position + Vector3.up * 0.9f, Color.white, 2.4f, 0.9f)));
            StartCoroutine(MapBlowsAway());
            const float duration = 1.15f;
            for (var t = 0f; t < duration; t += Dt)
            {
                var k = t / duration;
                var yaw = Mathf.LerpAngle(startYaw, endYaw, Mathf.SmoothStep(0f, 1f, k));
                var pitch = Mathf.Lerp(16f, -14f, k);
                _caravan.SetPositionAndRotation(Vector3.Lerp(start, end, k) + Vector3.up * (4f * 3.2f * k * (1f - k)),
                    Quaternion.Euler(0f, yaw, 0f) * Quaternion.AngleAxis(pitch, Vector3.forward) * Quaternion.AngleAxis(Mathf.Sin(k * Mathf.PI) * 12f, Vector3.right));
                SpinWheels(9f);
                Exhaust(0.06f);
                yield return null;
            }

            _caravan.SetPositionAndRotation(end, Quaternion.Euler(0f, endYaw, 0f));
            Impact(0.6f);
            Play(_thud);
            Word("BOOM!", end + Vector3.up * 3f, new Color(1f, 0.77f, 0f), 2.2f, 0.9f);
            SetBodySquash(0.7f);
            StartCoroutine(Unsquash());
            _puppet.Pose = PuppetPose.Drive;
        }

        private IEnumerator MapBlowsAway()
        {
            if (_map == null)
                yield break;
            _mapFlap = false;
            var map = _map;
            map.SetParent(transform, true);
            var velocity = -RoadDirection * 3f + Vector3.up * 6f;
            var spin = new Vector3(420f, 260f, 180f);
            for (var t = 0f; t < 1.8f; t += Dt)
            {
                velocity += (Vector3.down * 4f - velocity * 0.6f) * Dt;
                map.position += velocity * Dt;
                map.rotation = Quaternion.Euler(spin * Dt) * map.rotation;
                yield return null;
            }

            map.gameObject.SetActive(false);
        }

        // ---------------- the gnomes ----------------

        private void CacheGnomes()
        {
            var count = _gnomes != null ? _gnomes.Length : 0;
            _gnomeAnimators = new Animator[count];
            _gnomeWalks = new bool[count];
            _gnomeRest = new Vector3[count];
            _gnomeRestRotation = new Quaternion[count];
            for (var i = 0; i < count; i++)
            {
                if (_gnomes[i] == null)
                    continue;
                _gnomeRest[i] = _gnomes[i].position;
                _gnomeRestRotation[i] = _gnomes[i].rotation;
                _gnomeAnimators[i] = _gnomes[i].GetComponentInChildren<Animator>();
                if (_gnomeAnimators[i] != null)
                    foreach (var parameter in _gnomeAnimators[i].parameters)
                        if (parameter.nameHash == MovementId && parameter.type == AnimatorControllerParameterType.Float)
                            _gnomeWalks[i] = true;
            }
        }

        private void GnomeMove(int i, float amount)
        {
            if (_gnomeAnimators[i] != null && _gnomeWalks[i])
                _gnomeAnimators[i].SetFloat(MovementId, amount);
        }

        private IEnumerator Gnomes()
        {
            if (_gnomes == null || _gnomes.Length == 0)
                yield break;

            // The aftershock: the ground jumps under them.
            Cut(13);
            Shake(2.4f);
            for (var t = 0f; t < 0.75f; t += Dt)
            {
                var decay = 1f - t / 0.75f;
                for (var i = 0; i < _gnomes.Length; i++)
                    if (_gnomes[i] != null)
                        _gnomes[i].position = _gnomeRest[i] + new Vector3(Mathf.Sin(t * 70f + i) * 0.03f, Mathf.Abs(Mathf.Sin(t * 22f + i * 1.3f)) * 0.12f, Mathf.Sin(t * 53f + i * 2f) * 0.03f) * decay;
                yield return null;
            }

            for (var i = 0; i < _gnomes.Length; i++)
                if (_gnomes[i] != null)
                    _gnomes[i].position = _gnomeRest[i];
            yield return Wait(0.25f);

            // "What was that?": a question mark each, and they look at one another.
            for (var i = 0; i < _gnomes.Length; i++)
            {
                if (_gnomes[i] == null)
                    continue;
                Word("?", _gnomes[i].position + Vector3.up * 0.85f, Color.white, 1.8f, 1.6f);
                var other = _gnomes[(i + 1) % _gnomes.Length];
                var look = other.position - _gnomes[i].position;
                look.y = 0f;
                StartCoroutine(Turn(_gnomes[i], Quaternion.LookRotation(look), 0.2f));
                yield return Wait(0.28f);
            }

            yield return Wait(0.55f);

            // They turn to the camp and creep forward through the grass to peek.
            Cut(14);
            for (var i = 0; i < _gnomes.Length; i++)
            {
                StartCoroutine(Turn(_gnomes[i], _gnomeRestRotation[i], 0.15f));
                GnomeMove(i, 0.5f);
            }

            for (var t = 0f; t < 0.9f; t += Dt)
            {
                for (var i = 0; i < _gnomes.Length; i++)
                    _gnomes[i].position = _gnomeRest[i] + _gnomeRestRotation[i] * Vector3.forward * (0.7f * t / 0.9f);
                yield return null;
            }

            for (var i = 0; i < _gnomes.Length; i++)
            {
                GnomeMove(i, 0f);
                Word("!", _gnomes[i].position + Vector3.up * 0.85f, new Color(1f, 0.77f, 0f), 2.2f, 1.2f);
                yield return Wait(0.1f);
            }

            yield return Wait(1.0f);
        }

        private IEnumerator Turn(Transform target, Quaternion to, float duration)
        {
            var from = target.rotation;
            for (var t = 0f; t < duration; t += Dt)
            {
                target.rotation = Quaternion.Slerp(from, to, t / duration);
                yield return null;
            }

            target.rotation = to;
        }

        private IEnumerator Catapult()
        {
            // The puffball swallows the nose, flattens and spits the motorhome into the sky.
            var start = _caravan.position;
            var heading = _caravan.rotation;
            Play(_boing);
            Word("BOING!", _puffball.position + Vector3.up * 3f, new Color(0.4f, 1f, 0.9f), 3.2f, 1.2f);
            _spores.transform.position = _puffball.position + Vector3.up * 1.2f;
            _spores.Emit(90);
            for (var t = 0f; t < 0.32f; t += Dt)
            {
                var k = t / 0.32f;
                var squash = Mathf.Sin(k * Mathf.PI);
                _puffball.localScale = new Vector3(_puffballScale.x * (1f + squash * 0.45f), _puffballScale.y * (1f - squash * 0.6f), _puffballScale.z * (1f + squash * 0.45f));
                _caravan.SetPositionAndRotation(start + DriveDirection * (k * 0.8f) + Vector3.up * (squash * -0.3f), heading * Quaternion.Euler(0f, 0f, -squash * 12f));
                Suspension(0f, 0f, squash);
                yield return null;
            }

            StartCoroutine(Spring(_puffball, _puffballScale, 0.5f));
            SetBodySquash(0f);
        }

        private IEnumerator Fly()
        {
            _puppet.Pose = PuppetPose.Flail;
            var launchHeading = _caravan.rotation;
            var launchYaw = launchHeading.eulerAngles.y;
            var from = _caravan.position + launchHeading * CentreOfMass;
            var to = CamperIntroPath.Touchdown + CentreOfMass;
            var blendedLow = false;
            var slowShot = false;
            var landingShot = false;
            for (var s = 0f; s < 1f; s += Dt / _flightTime)
            {
                // Slow motion around the barrel roll's middle.
                _rate = Mathf.Lerp(1f, _slowMotion, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.36f, 0.44f, s)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.68f, s))));
                if (!blendedLow && s > 0.12f) { Blend(3, 0.5f); blendedLow = true; }
                if (!slowShot && s > 0.42f) { Cut(4); slowShot = true; }
                if (!landingShot && s > 0.74f) { Cut(5); _rate = 1f; landingShot = true; }

                var com = Vector3.Lerp(from, to, s) + Vector3.up * (4f * _apex * s * (1f - s));
                var yaw = Mathf.LerpAngle(launchYaw, 0f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.9f, s)));
                var roll = 360f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.26f, 0.7f, s));
                var pitch = Mathf.Lerp(28f, -22f, s) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.86f, 1f, s)));
                var rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.AngleAxis(pitch, Vector3.forward) * Quaternion.AngleAxis(roll, Vector3.right);
                _caravan.SetPositionAndRotation(com - rotation * CentreOfMass, rotation);
                _flightRig.position = com;
                SpinWheels(14f * (1f - s * 0.5f));
                Exhaust(0.06f);
                KnockPlants(new Vector3(to.x - from.x, 0f, to.z - from.z).normalized);
                yield return null;
            }

            _rate = 1f;
            _caravan.SetPositionAndRotation(CamperIntroPath.Touchdown, _restRotation);
        }

        private IEnumerator Land()
        {
            Impact(1f);
            Play(_crash);
            Word("CRAAASH!", CamperIntroPath.Touchdown + new Vector3(0.5f, 3.6f, -1.5f), new Color(1f, 0.37f, 0f), 4.2f, 1.6f);
            StartCoroutine(SpinDish());
            _puppet.gameObject.SetActive(false);

            // Two bounces down to the design position, the body squashing on each, then the suspension settles.
            yield return Hop(CamperIntroPath.Touchdown, Vector3.Lerp(CamperIntroPath.Touchdown, _restPosition, 0.6f), 1.5f, 0.55f, 0.9f);
            Impact(0.55f);
            Play(_thud);
            yield return Hop(_caravan.position, _restPosition, 0.45f, 0.32f, 0.5f);
            Impact(0.3f);
            for (var t = 0f; t < 1.1f; t += Dt)
            {
                var decay = Mathf.Exp(-4f * t);
                Suspension(Mathf.Sin(t * 16f) * 7f * decay, Mathf.Sin(t * 11f) * 3f * decay, 0f);
                SpinWheels(4f * decay);
                yield return null;
            }

            Suspension(0f, 0f, 0f);
            _caravan.SetPositionAndRotation(_restPosition, _restRotation);
        }

        private IEnumerator Hop(Vector3 from, Vector3 to, float height, float duration, float squash)
        {
            for (var t = 0f; t < duration; t += Dt)
            {
                var k = t / duration;
                _caravan.position = Vector3.Lerp(from, to, k) + Vector3.up * (4f * height * k * (1f - k));
                Suspension(Mathf.Sin(k * Mathf.PI) * -6f, 0f, k < 0.25f ? (1f - k / 0.25f) * squash : 0f);
                SpinWheels(3f);
                yield return null;
            }

            _caravan.position = to;
            SetBodySquash(squash);
            StartCoroutine(Unsquash());
        }

        private IEnumerator Unsquash()
        {
            for (var t = 0f; t < 0.45f; t += Dt)
            {
                var k = t / 0.45f;
                SetBodySquash(Mathf.Exp(-6f * k) * Mathf.Cos(k * 14f) * 0.8f);
                yield return null;
            }

            SetBodySquash(0f);
        }

        // ---------------- the old man ----------------

        private IEnumerator Ejected()
        {
            // The door bursts open and he flies out like a cork, arms and legs in a star, and lands on his face.
            StartCoroutine(SwingDoor());
            Play(_thud);
            var puppet = _puppet.transform;
            puppet.SetParent(transform, true);
            puppet.gameObject.SetActive(true);
            _puppet.ShowLegs(true);
            _puppet.Pose = PuppetPose.Starfish;
            _puppet.Crooked = 1f;
            var from = _restPosition + new Vector3(0.3f, 0.45f, -1.35f);
            var to = new Vector3(0.9f, 0.12f, 1.6f);
            const float duration = 0.62f;
            for (var t = 0f; t < duration; t += Dt)
            {
                var k = t / duration;
                puppet.position = Vector3.Lerp(from, to, k) + Vector3.up * (4f * 0.6f * k * (1f - k));
                puppet.rotation = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(Mathf.Lerp(-40f, 450f, k), 0f, 0f);
                yield return null;
            }

            puppet.SetPositionAndRotation(to, Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(90f, 0f, 0f));
            _puppet.Pose = PuppetPose.Lying;
            Play(_thud);
            Word("SPLAT!", to + new Vector3(0f, 1.1f, 0f), Color.white, 1.6f, 0.9f);
            Puff(_dust, to, 18);
            Shake(1.2f);
            // A short slide on the face.
            var slideFrom = puppet.position;
            for (var t = 0f; t < 0.3f; t += Dt)
            {
                puppet.position = slideFrom + new Vector3(0f, 0f, -0.35f) * Mathf.Sin(t / 0.3f * Mathf.PI * 0.5f);
                yield return null;
            }
        }

        private IEnumerator GetUp()
        {
            var puppet = _puppet.transform;
            yield return Wait(0.8f);
            // Pops up like a spring, then looks around without seeing a thing.
            var lying = puppet.rotation;
            var standing = Quaternion.Euler(0f, 200f, 0f);
            var start = puppet.position;
            var ground = new Vector3(start.x, 0f, start.z);
            _puppet.Pose = PuppetPose.Starfish;
            for (var t = 0f; t < 0.4f; t += Dt)
            {
                var k = t / 0.4f;
                puppet.SetPositionAndRotation(Vector3.Lerp(start, ground, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.6f), Quaternion.Slerp(lying, standing, Mathf.SmoothStep(0f, 1f, k)));
                yield return null;
            }

            puppet.SetPositionAndRotation(ground, standing);
            _puppet.Pose = PuppetPose.LookAround;
            yield return Wait(1.1f);
            _puppet.Pose = PuppetPose.FixGlasses;
            for (var t = 0f; t < 0.35f; t += Dt)
            {
                _puppet.Crooked = 1f - t / 0.35f;
                yield return null;
            }

            _puppet.Crooked = 0f;
            Icon(WordIcon.Wifi, "?", puppet.position + Vector3.up * 2.2f, 2.6f, 1.8f);
            _puppet.Pose = PuppetPose.Idle;
            yield return Wait(1.0f);
        }

        private IEnumerator Unpack()
        {
            var puppet = _puppet.transform;
            var door = _restPosition + new Vector3(0.3f, 0f, -1.75f);
            yield return WalkTo(door, 0.75f);
            puppet.rotation = Quaternion.LookRotation(Vector3.forward);

            // The electric awning rolls out on its own, buzzing.
            StartCoroutine(Awning());

            // Absurdly big things out of a small door, over his head, each to its spot.
            _puppet.Pose = PuppetPose.Throw;
            var exit = _restPosition + new Vector3(0.3f, 1.4f, -1.3f);
            for (var i = 0; i < _items.Length; i++)
            {
                if (_items[i] == null)
                    continue;
                StartCoroutine(Throw(i, exit));
                yield return Wait(0.42f);
            }

            yield return Wait(0.9f);
            _puppet.Pose = PuppetPose.Idle;
        }

        private IEnumerator Throw(int i, Vector3 exit)
        {
            var item = _items[i];
            var style = _itemStyle != null && i < _itemStyle.Length ? _itemStyle[i] : 0;
            item.gameObject.SetActive(true);
            var target = _itemPosition[i];
            var distance = Vector3.Distance(exit, target);
            var duration = Mathf.Lerp(0.55f, 1.0f, Mathf.InverseLerp(2f, 9f, distance));
            var height = Mathf.Lerp(1.8f, 4.5f, Mathf.InverseLerp(2f, 9f, distance));
            var spin = Quaternion.Euler(0f, 360f * (i % 2 == 0 ? 1f : -1f), 0f);
            var small = style == 2 ? 0.12f : 0.5f;
            for (var t = 0f; t < duration; t += Dt)
            {
                var k = t / duration;
                item.position = Vector3.Lerp(exit, target, k) + Vector3.up * (4f * height * k * (1f - k));
                item.rotation = Quaternion.Slerp(spin, Quaternion.identity, k) * _itemRotation[i] * Quaternion.Euler(Mathf.Sin(k * Mathf.PI) * 25f, 0f, 0f);
                var grow = Mathf.Lerp(small, style == 2 ? 0.12f : 1f, Mathf.SmoothStep(0f, 1f, k));
                item.localScale = style == 1 ? Vector3.Scale(_itemScale[i], new Vector3(grow, grow * 0.25f, grow)) : _itemScale[i] * grow;
                yield return null;
            }

            item.SetPositionAndRotation(target, _itemRotation[i]);
            Play(_pop);
            Puff(_dust, target, 8);
            if (style == 2)
                Word("POP!", target + Vector3.up * 2f, new Color(1f, 0.77f, 0f), 1.8f, 0.9f);

            // Land: unfold, pop or squash, with an overshoot.
            var startScale = item.localScale;
            for (var t = 0f; t < 0.5f; t += Dt)
            {
                var k = t / 0.5f;
                var overshoot = 1f + Mathf.Sin(k * Mathf.PI * 2.5f) * Mathf.Exp(-4f * k) * 0.25f;
                var settled = Vector3.Scale(_itemScale[i], new Vector3(1f / overshoot, overshoot, 1f / overshoot));
                item.localScale = Vector3.Lerp(startScale, settled, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 3f)));
                yield return null;
            }

            item.localScale = _itemScale[i];
        }

        private IEnumerator Finale()
        {
            // Walks to his director's chair, drops into it and takes a selfie with the phone as far away as his arm goes.
            var puppet = _puppet.transform;
            var chair = FindChair();
            var seat = chair != null ? chair.position : new Vector3(-1.3f, 0f, 1f);
            var facing = chair != null ? Quaternion.LookRotation(chair.forward) : Quaternion.identity;
            yield return WalkTo(seat + facing * new Vector3(0f, 0f, 0.55f), 1.0f);
            puppet.rotation = facing;
            _puppet.Pose = PuppetPose.Sit;
            var from = puppet.position;
            var to = seat + Vector3.up * (0.44f - _puppet.HipHeight) + facing * new Vector3(0f, 0f, -0.02f);
            for (var t = 0f; t < 0.25f; t += Dt)
            {
                puppet.position = Vector3.Lerp(from, to, t / 0.25f) + Vector3.up * Mathf.Sin(t / 0.25f * Mathf.PI) * 0.25f;
                yield return null;
            }

            puppet.position = to;
            if (chair != null)
                StartCoroutine(Spring(chair, chair.localScale, 0.35f));
            Play(_thud);
            yield return Wait(0.5f);
            _puppet.Pose = PuppetPose.Phone;
            yield return Wait(0.7f);
            // He cannot see it, but the gnome on the table pops into his selfie.
            StartCoroutine(Photobomb());
            yield return Wait(0.45f);
            Play(_shutter);
            StartCoroutine(Flash());
            StartCoroutine(After(1.0f, () => Icon(WordIcon.Squirrel, string.Empty, _puppet.Head.position + Vector3.up * 0.42f + _camera.transform.right * 0.38f, 1.1f, 2.4f)));
            yield return Wait(0.35f);
            Play(_fanfare);
            StartCoroutine(Title());
            yield return Wait(3.0f);
        }

        private IEnumerator Photobomb()
        {
            if (_gnomeReference == null)
                yield break;
            var gnome = _gnomeReference.transform;
            _gnomeHome = gnome.position;
            _gnomeHomeRotation = gnome.rotation;
            _gnomeMoved = true;
            var chair = FindChair();
            if (chair != null)
            {
                // Pops up right behind his shoulder, facing his phone.
                var side = Vector3.Cross(Vector3.up, chair.forward);
                gnome.SetPositionAndRotation(chair.position + side * 0.34f - chair.forward * 0.28f + Vector3.up * 0.86f, Quaternion.LookRotation(chair.forward));
            }

            _gnomeReference.SetActive(true);
            for (var t = 0f; t < 0.35f; t += Dt)
            {
                var k = t / 0.35f;
                gnome.localScale = _gnomeScale * (Mathf.Sin(k * Mathf.PI * 0.75f) * 1.3f + 0.01f);
                yield return null;
            }

            gnome.localScale = _gnomeScale;
        }

        private Transform FindChair()
        {
            Transform best = null;
            foreach (var item in _items)
                if (item != null && item.name.Contains("Silla") && (best == null || item.position.x < best.position.x))
                    best = item;
            return best;
        }

        private IEnumerator WalkTo(Vector3 target, float duration)
        {
            var puppet = _puppet.transform;
            var from = puppet.position;
            target.y = 0f;
            var direction = target - from;
            direction.y = 0f;
            if (direction.sqrMagnitude > 1e-4f)
                puppet.rotation = Quaternion.LookRotation(direction);
            _puppet.Pose = PuppetPose.Walk;
            for (var t = 0f; t < duration; t += Dt)
            {
                puppet.position = Vector3.Lerp(from, target, t / duration);
                yield return null;
            }

            puppet.position = target;
            _puppet.Pose = PuppetPose.Idle;
        }

        // ---------------- motorhome parts ----------------

        private void CacheRest()
        {
            _restPosition = _caravan.position;
            _restRotation = _caravan.rotation;
            _bodyPosition = _body.localPosition;
            _bodyRotation = _body.localRotation;
            _bodyScale = _body.localScale;
            _doorRotation = _door != null ? _door.localRotation : Quaternion.identity;
            _dishRotation = _dish != null ? _dish.localRotation : Quaternion.identity;
            _awningScale = _awning != null ? _awning.localScale : Vector3.one;
            _polesScale = _awningPoles != null ? _awningPoles.localScale : Vector3.one;
            _puffballScale = _puffball != null ? _puffball.localScale : Vector3.one;

            _wheelRest = new Quaternion[_wheels.Length];
            _wheelSign = new float[_wheels.Length];
            for (var i = 0; i < _wheels.Length; i++)
            {
                _wheelRest[i] = _wheels[i].localRotation;
                _wheelSign[i] = Vector3.Dot(_wheelRest[i] * Vector3.forward, Vector3.forward) > 0f ? -1f : 1f;
            }

            _itemPosition = new Vector3[_items.Length];
            _itemRotation = new Quaternion[_items.Length];
            _itemScale = new Vector3[_items.Length];
            for (var i = 0; i < _items.Length; i++)
            {
                if (_items[i] == null)
                    continue;
                _itemPosition[i] = _items[i].position;
                _itemRotation[i] = _items[i].rotation;
                _itemScale[i] = _items[i].localScale;
            }
        }

        /// <summary>Body pitch/roll on the suspension (degrees) and a squash (0 none, 1 flat).</summary>
        private void Suspension(float pitch, float roll, float squash)
        {
            _body.localRotation = _bodyRotation * Quaternion.Euler(roll, 0f, pitch);
            SetBodySquash(squash);
        }

        private void SetBodySquash(float squash)
        {
            _body.localScale = new Vector3(_bodyScale.x * (1f + squash * 0.18f), _bodyScale.y * (1f - squash * 0.3f), _bodyScale.z * (1f + squash * 0.18f));
        }

        private void SpinWheels(float speed)
        {
            _wheelAngle += speed / 0.56f * Mathf.Rad2Deg * Dt;
            for (var i = 0; i < _wheels.Length; i++)
                _wheels[i].localRotation = _wheelRest[i] * Quaternion.Euler(0f, 0f, _wheelSign[i] * _wheelAngle);
        }

        private void Exhaust(float interval)
        {
            _smokeTimer += Dt;
            if (_smokeTimer < interval)
                return;
            _smokeTimer = 0f;
            Puff(_smoke, _caravan.TransformPoint(new Vector3(-3f, 0.55f, 0.62f)), 2);
        }

        private IEnumerator SwingDoor()
        {
            if (_door == null)
                yield break;
            for (var t = 0f; t < 1.2f; t += Dt)
            {
                var angle = 112f * (1f - Mathf.Exp(-14f * t) * Mathf.Cos(t * 18f));
                _door.localRotation = _doorRotation * Quaternion.Euler(0f, angle, 0f);
                yield return null;
            }
        }

        private IEnumerator SpinDish()
        {
            if (_dish == null)
                yield break;
            var angle = 0f;
            for (var t = 0f; t < 2.2f; t += Dt)
            {
                angle += 1400f * Mathf.Exp(-1.6f * t) * Dt;
                _dish.localRotation = _dishRotation * Quaternion.Euler(0f, angle, 0f);
                yield return null;
            }
        }

        private IEnumerator Awning()
        {
            if (_awning == null)
                yield break;
            for (var t = 0f; t < 0.8f; t += Dt)
            {
                var k = Mathf.SmoothStep(0f, 1f, t / 0.8f);
                _awning.localScale = new Vector3(_awningScale.x, _awningScale.y, _awningScale.z * Mathf.Lerp(0.03f, 1f, k));
                yield return null;
            }

            _awning.localScale = _awningScale;
            if (_awningPoles == null)
                yield break;
            _awningPoles.gameObject.SetActive(true);
            for (var t = 0f; t < 0.3f; t += Dt)
            {
                _awningPoles.localScale = new Vector3(_polesScale.x, _polesScale.y * (t / 0.3f), _polesScale.z);
                yield return null;
            }

            _awningPoles.localScale = _polesScale;
        }

        private IEnumerator Spring(Transform target, Vector3 rest, float strength)
        {
            for (var t = 0f; t < 0.7f; t += Dt)
            {
                var wobble = Mathf.Exp(-6f * t) * Mathf.Sin(t * 22f) * strength;
                target.localScale = new Vector3(rest.x * (1f + wobble * 0.5f), rest.y * (1f - wobble), rest.z * (1f + wobble * 0.5f));
                yield return null;
            }

            target.localScale = rest;
        }

        private void Impact(float strength)
        {
            Shake(3f * strength);
            Puff(_dust, _caravan.position + Vector3.up * 0.2f, Mathf.RoundToInt(60 * strength));
            var centre = _caravan.position;
            for (var i = 0; i < _plantCount; i++)
            {
                if (_plantHit[i] >= 0f)
                    continue;
                var d = _plants[i].position - centre;
                d.y = 0f;
                if (d.sqrMagnitude < 36f)
                    Hit(i, d.normalized, false);
            }
        }

        // ---------------- plants on the route ----------------

        private void CollectPlants()
        {
            var all = FindObjectsByType<LivingPlant>(FindObjectsSortMode.None);
            var count = 0;
            foreach (var plant in all)
                if (Near(plant.transform.position))
                    count++;
            _plants = new Transform[count];
            _plantLife = new LivingPlant[count];
            _plantTop = new float[count];
            _plantHit = new float[count];
            _plantRest = new Quaternion[count];
            _plantAxis = new Vector3[count];
            foreach (var plant in all)
            {
                if (!Near(plant.transform.position))
                    continue;
                var top = plant.transform.position.y;
                foreach (var renderer in plant.GetComponentsInChildren<Renderer>())
                    top = Mathf.Max(top, renderer.bounds.max.y);
                _plants[_plantCount] = plant.transform;
                _plantLife[_plantCount] = plant;
                _plantTop[_plantCount] = top;
                _plantHit[_plantCount] = -1f;
                _plantCount++;
            }

            bool Near(Vector3 p) => CamperIntroPath.Distance(new Vector2(p.x, p.z)) < CamperIntroPath.Corridor + 1.5f ||
                                    Vector3.Distance(p, CamperIntroPath.Rest) < 6.5f;
        }

        private void KnockPlants(Vector3 travel)
        {
            var centre = _caravan.position + _caravan.rotation * CentreOfMass;
            for (var i = 0; i < _plantCount; i++)
            {
                if (_plantHit[i] >= 0f)
                    continue;
                var p = _plants[i].position;
                var flat = new Vector2(p.x - centre.x, p.z - centre.z);
                if (flat.sqrMagnitude > 3.2f * 3.2f || centre.y - 1.6f > _plantTop[i])
                    continue;
                Hit(i, travel, true);
            }
        }

        private void Hit(int i, Vector3 push, bool leaves)
        {
            var plant = _plants[i];
            _plantLife[i].enabled = false;
            _plantRest[i] = plant.localRotation;
            _plantAxis[i] = Vector3.Cross(Vector3.up, push.sqrMagnitude > 1e-4f ? push.normalized : Vector3.right);
            _plantHit[i] = Time.time;
            if (leaves)
            {
                _leaves.transform.position = new Vector3(plant.position.x, Mathf.Max(plant.position.y + 0.5f, _plantTop[i] - 1f), plant.position.z);
                _leaves.Emit(28);
            }

            if (Time.time >= _nextSnap)
            {
                Play(leaves ? _snap : _rustle);
                _nextSnap = Time.time + 0.12f;
            }
        }

        private void UpdatePlants()
        {
            for (var i = 0; i < _plantCount; i++)
            {
                var hit = _plantHit[i];
                if (hit < 0f || float.IsPositiveInfinity(hit))
                    continue;
                var age = Time.time - hit;
                var plant = _plants[i];
                if (age > 2.4f)
                {
                    plant.localRotation = _plantRest[i];
                    _plantLife[i].enabled = true;
                    _plantHit[i] = float.PositiveInfinity;
                    continue;
                }

                var angle = 38f * Mathf.Exp(-3.2f * age) * Mathf.Cos(age * 11f);
                var parentRotation = plant.parent != null ? plant.parent.rotation : Quaternion.identity;
                plant.rotation = Quaternion.AngleAxis(angle, _plantAxis[i]) * parentRotation * _plantRest[i];
            }
        }

        // ---------------- daylight ----------------

        private Light _sun;
        private float _sunIntensity;
        private Color _sunColour, _ambient, _fog;
        private Quaternion _sunRotation;

        private void Daylight(bool on)
        {
            if (on)
            {
                foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.type == LightType.Directional && light.enabled)
                        _sun = light;
                _ambient = RenderSettings.ambientLight;
                _fog = RenderSettings.fogColor;
                if (_sun != null)
                {
                    _sunIntensity = _sun.intensity;
                    _sunColour = _sun.color;
                    _sunRotation = _sun.transform.rotation;
                    _sun.intensity = _daySun;
                    _sun.color = _daySunColour;
                    _sun.transform.rotation = Quaternion.Euler(_daySunPitch, _sunRotation.eulerAngles.y, 0f);
                }

                RenderSettings.ambientLight = _dayAmbient;
                RenderSettings.fogColor = _dayFog;
                DayGrade();
                return;
            }

            if (_sun != null)
            {
                _sun.intensity = _sunIntensity;
                _sun.color = _sunColour;
                _sun.transform.rotation = _sunRotation;
            }

            RenderSettings.ambientLight = _ambient;
            RenderSettings.fogColor = _fog;
            if (_dayVolume != null)
                StartCoroutine(FadeDayGrade());
        }

        private Volume _dayVolume;

        /// <summary>A daylight grade above the level's dusk grade (priority 20), only while the intro plays.</summary>
        private void DayGrade()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var adjust = profile.Add<ColorAdjustments>(true);
            adjust.postExposure.Override(-0.25f);
            adjust.colorFilter.Override(new Color(1f, 0.98f, 0.95f));
            adjust.saturation.Override(22f);
            adjust.contrast.Override(10f);
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.5f, 0.5f, 0.62f));
            split.highlights.Override(new Color(1f, 0.86f, 0.7f));
            split.balance.Override(10f);
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(1f, 1f, 1f, 0f));
            var go = new GameObject("GradoDia");
            go.transform.SetParent(transform, false);
            _dayVolume = go.AddComponent<Volume>();
            _dayVolume.isGlobal = true;
            _dayVolume.priority = 40f;
            _dayVolume.sharedProfile = profile;
            _dayVolume.weight = 1f;
        }

        private IEnumerator FadeDayGrade()
        {
            for (var t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                _dayVolume.weight = 1f - t / 1.2f;
                yield return null;
            }

            _dayVolume.weight = 0f;
        }

        /// <summary>No shot ever goes under a hill: the live camera stays at least 0.9 m over the terrain.</summary>
        private void KeepCameraAboveGround()
        {
            if (_live == null)
                return;
            var cam = _live.transform;
            var p = cam.position;
            var floor = TerrainAt(p.x, p.z) + 0.9f;
            if (p.y < floor)
                cam.position = new Vector3(p.x, floor, p.z);
        }

        // ---------------- occlusion ----------------

        private void CollectOccluders()
        {
            var all = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            var keep = new System.Collections.Generic.List<Renderer>(all.Length);
            foreach (var renderer in all)
            {
                var size = renderer.bounds.size;
                // Tall, local things only: grass fields are low and merged forest chunks are wide, both stay.
                if (!renderer.enabled || size.y < 0.25f || size.x > 14f || size.z > 14f || renderer.name.StartsWith("Cesped") || renderer.name.StartsWith("Alturas") || Owned(renderer.transform))
                    continue;
                var p = renderer.bounds.center;
                if (Vector3.Distance(p, CamperIntroPath.Rest) > 30f && CamperIntroPath.Distance(new Vector2(p.x, p.z)) > 22f)
                    continue;
                keep.Add(renderer);
            }

            _occluders = keep.ToArray();
            _occluderBounds = new Bounds[_occluders.Length];
            for (var i = 0; i < _occluders.Length; i++)
            {
                var bounds = _occluders[i].bounds;
                bounds.Expand(0.3f);
                _occluderBounds[i] = bounds;
            }
        }

        private bool Owned(Transform t)
        {
            if (t.IsChildOf(_caravan) || t.IsChildOf(_puppet.transform) || t.IsChildOf(transform))
                return true;
            foreach (var item in _items)
                if (item != null && t.IsChildOf(item))
                    return true;
            if (_gnomes != null)
                foreach (var gnome in _gnomes)
                    if (gnome != null && t.IsChildOf(gnome))
                        return true;
            return _gnomeReference != null && t.IsChildOf(_gnomeReference.transform);
        }

        private void UpdateOcclusion()
        {
            if (_live == null || _live.LookAt == null)
                return;
            var lens = _camera.transform.position;
            var subject = _live.LookAt.position - lens;
            var length = subject.magnitude;
            var ray = new Ray(lens, subject / Mathf.Max(length, 0.001f));
            var low = _live.LookAt.position + Vector3.down * 1.2f - lens;
            var lowRay = new Ray(lens, low.normalized);
            for (var i = 0; i < _occluders.Length; i++)
            {
                var bounds = _occluderBounds[i];
                var near = bounds;
                near.Expand(1.6f);
                var hide = near.Contains(lens) || (bounds.IntersectRay(ray, out var distance) && distance < length - 0.8f) ||
                           (bounds.IntersectRay(lowRay, out var lowDistance) && lowDistance < low.magnitude - 0.8f);
                if (_occluders[i] != null && _occluders[i].forceRenderingOff != hide)
                    _occluders[i].forceRenderingOff = hide;
            }
        }

        private void ShowOccluders()
        {
            if (_occluders == null)
                return;
            foreach (var renderer in _occluders)
                if (renderer != null)
                    renderer.forceRenderingOff = false;
        }

        // ---------------- cameras ----------------

        private void BuildCameras()
        {
            _brain = _camera.GetComponent<CinemachineBrain>();
            if (_brain == null)
                _brain = _camera.gameObject.AddComponent<CinemachineBrain>();
            _brain.enabled = true;

            _aimCaravan = new GameObject("Mira_Caravana").transform;
            _aimCaravan.SetParent(_caravan, false);
            _aimCaravan.localPosition = new Vector3(0.6f, 1.3f, 0f);
            _aimSpot = new GameObject("Mira_Campamento").transform;
            _aimSpot.SetParent(transform, false);
            _aimSpot.position = new Vector3(-1f, 1.1f, 4.2f);
            _aimDoor = new GameObject("Mira_Puerta").transform;
            _aimDoor.SetParent(transform, false);
            _aimDoor.position = new Vector3(0.5f, 0.9f, 2.6f);
            // The sign at the bend, and a camera on the road looking at it with the motorhome coming behind.
            _aimSign = new GameObject("Mira_Senal").transform;
            _aimSign.SetParent(transform, false);
            _aimSign.position = OverGround(CamperIntroPath.Curve + new Vector3(3.2f, 0f, 2.2f), 1.9f);
            // Between the puffball and the oncoming motorhome, so both read in one frame.
            _aimPuffball = new GameObject("Mira_Bejin").transform;
            _aimPuffball.SetParent(transform, false);
            _aimPuffball.position = _puffball.position - DriveDirection * 3f + Vector3.up * 1.6f;
            _aimMap = new GameObject("Mira_Mapa").transform;
            _aimMap.SetParent(_body, false);
            _aimMap.localPosition = new Vector3(2.6f, 1.85f, 0.6f);
            _aimGnomes = new GameObject("Mira_Gnomos").transform;
            _aimGnomes.SetParent(transform, false);
            _aimGnomes.position = new Vector3(5.3f, 0.32f, -5.4f);
            _flightRig = new GameObject("Rig_Vuelo").transform;
            _flightRig.SetParent(transform, false);

            var direction = DriveDirection;
            var side = Vector3.Cross(Vector3.up, direction);
            var arrival = OverGround(Vector3.Lerp(CamperIntroPath.DriveStart, CamperIntroPath.Launch, 0.6f) - side * 6.5f, 0.9f);
            // Square side-on to the puffball, far enough to frame its whole height and the jump.
            var trampoline = new Vector3(0f, _launchGround + 4f, 0f) + Flatten(CamperIntroPath.Launch - direction * 10f + side * 2f);
            var head = _puppet.Head;

            _shots = new[]
            {
                Shot("Plano_Llegada", null, arrival, _aimCaravan, 36f, 0.9f),
                Shot("Plano_Cabina", _body, new Vector3(4.4f, 2.1f, 3.3f), head, 34f, 1.8f),
                Shot("Plano_Trampolin", null, trampoline, _aimCaravan, 46f, 0.5f),
                Shot("Plano_VueloBajo", _flightRig, new Vector3(4f, -6f, -10f), _aimCaravan, 58f, 0.6f),
                Shot("Plano_CaraVuelo", _body, new Vector3(3.6f, 2.0f, 2.8f), head, 26f, 0.5f),
                Shot("Plano_Aterrizaje", null, new Vector3(3.6f, 6.8f, -7.2f), _aimSpot, 48f, 0.4f),
                Shot("Plano_Puerta", null, new Vector3(3.6f, 1.5f, -0.6f), _aimDoor, 50f, 0.4f),
                Shot("Plano_Suelo", null, new Vector3(2.6f, 0.4f, -0.4f), head, 34f, 0.5f),
                Shot("Plano_Desembalaje", null, new Vector3(5f, 3.4f, -4f), _aimSpot, 46f, 0.35f),
                Shot("Plano_Final", null, Vector3.zero, head, 34f, 0.25f),
                Shot("Plano_Carretera", null, RoadCamera(), _aimCaravan, 40f, 0.5f),
                Shot("Plano_Mapa", _body, new Vector3(7.4f, 2.05f, 1.5f), _aimMap, 40f, 1.1f),
                Shot("Plano_Curva", null, CurveCamera(), _aimCaravan, 52f, 0.45f),
                Shot("Plano_Gnomos", null, new Vector3(4.55f, 0.36f, -3.9f), _aimGnomes, 44f, 0.7f),
                Shot("Plano_GnomosHombro", null, new Vector3(6.6f, 0.55f, -7.5f), _aimSpot, 40f, 0.45f),
                Shot("Plano_Senal", null, SignCamera(), _aimSign, 34f, 0.3f),
                Shot("Plano_Bejin", null, PuffballCamera(), _aimPuffball, 50f, 0.5f),
            };
            _shotAmplitude = new[] { 0.9f, 1.8f, 0.5f, 0.6f, 0.5f, 0.4f, 0.4f, 0.5f, 0.35f, 0.25f, 0.5f, 1.2f, 0.45f, 0.7f, 0.45f, 0.3f, 0.5f };
        }

        private CinemachineCamera Shot(string name, Transform parent, Vector3 position, Transform lookAt, float fov, float handheld)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : transform, false);
            if (parent != null)
                go.transform.localPosition = position;
            else
                go.transform.position = position;
            go.SetActive(false);
            var cam = go.AddComponent<CinemachineCamera>();
            cam.LookAt = lookAt;
            cam.Lens.FieldOfView = fov;
            cam.Lens.NearClipPlane = 0.05f;
            var aim = go.AddComponent<CinemachineRotationComposer>();
            aim.Damping = new Vector2(0.25f, 0.25f);
            if (_handheld != null)
            {
                var noise = go.AddComponent<CinemachineBasicMultiChannelPerlin>();
                noise.NoiseProfile = _handheld;
                noise.AmplitudeGain = handheld;
                noise.FrequencyGain = 1f;
            }

            return cam;
        }

        private void Cut(int shot)
        {
            if (_wordRects != null)
                foreach (var word in _wordRects)
                    word.gameObject.SetActive(false);
            Activate(shot, new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f));
        }

        private void Blend(int shot, float seconds) => Activate(shot, new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, seconds));

        private void Activate(int shot, CinemachineBlendDefinition blend)
        {
            _brain.DefaultBlend = blend;
            var next = _shots[shot];
            if (shot == 9)
                PlaceFinalCamera(next.transform);
            next.gameObject.SetActive(true);
            if (_live != null && _live != next)
                StartCoroutine(Deactivate(_live, blend.Time + 0.05f));
            _live = next;
        }

        private IEnumerator Deactivate(CinemachineCamera cam, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (cam != _live)
                cam.gameObject.SetActive(false);
        }

        private void PlaceFinalCamera(Transform cam)
        {
            var chair = FindChair();
            var seat = chair != null ? chair.position : new Vector3(-1.3f, 0f, 1f);
            var forward = chair != null ? chair.forward : Vector3.forward;
            cam.position = seat + forward * 2.5f + Vector3.up * 1.15f + Vector3.Cross(Vector3.up, forward) * 0.15f;
            StartCoroutine(PushIn(cam.GetComponent<CinemachineCamera>(), forward));
        }

        private IEnumerator PushIn(CinemachineCamera cam, Vector3 forward)
        {
            var start = cam.transform.position;
            for (var t = 0f; t < 4f; t += Dt)
            {
                var k = Mathf.SmoothStep(0f, 1f, t / 4f);
                cam.transform.position = start - forward * (0.6f * k);
                cam.Lens.FieldOfView = Mathf.Lerp(40f, 34f, k);
                yield return null;
            }
        }

        private IEnumerator Orbit(int shot, float duration)
        {
            var cam = _shots[shot].transform;
            var centre = new Vector3(-1.5f, 0f, 1.8f);
            for (var t = 0f; t < duration; t += Dt)
            {
                var a = Mathf.Lerp(-35f, 70f, Mathf.SmoothStep(0f, 1f, t / duration)) * Mathf.Deg2Rad;
                cam.position = centre + new Vector3(Mathf.Sin(a) * 7.2f, 3.3f - t * 0.15f, -Mathf.Cos(a) * 7.2f);
                yield return null;
            }
        }

        private void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

        private void UpdateShake()
        {
            if (_live == null)
                return;
            _shake = Mathf.MoveTowards(_shake, 0f, Time.deltaTime * 4f);
            var index = System.Array.IndexOf(_shots, _live);
            if (index < 0 || !_live.TryGetComponent<CinemachineBasicMultiChannelPerlin>(out var noise))
                return;
            noise.AmplitudeGain = _shotAmplitude[index] + _shake;
            noise.FrequencyGain = 1f + _shake * 2.5f;
        }

        // ---------------- comic words, letterbox, title ----------------
        // Comic lettering is screen-space UI: an anchor in the world is projected every frame and pushed inside a safe frame,
        // so nothing is ever cut by an edge or hidden behind scenery. No dialogue: only onomatopoeias and symbols (the trailer
        // is for every language), plus drawn icons (the wifi he asks for, the squirrel he thinks he sees).

        private enum WordIcon { None, Wifi, Squirrel }

        private RectTransform[] _wordRects;
        private Image[] _wordIcons;
        private Sprite _wifiSprite, _squirrelSprite;

        private void BuildWords()
        {
            const int count = 6;
            var canvas = _barTop.parent;
            _words = new TextMeshPro[0];
            _wordRects = new RectTransform[count];
            _wordTexts = new TextMeshProUGUI[count];
            _wordIcons = new Image[count];
            _wordAge = new float[count];
            _wordLife = new float[count];
            _wordAnchor = new Vector3[count];
            _wifiSprite = MakeSprite(Wifi, 128);
            _squirrelSprite = MakeSprite(SquirrelBubble, 256);
            for (var i = 0; i < count; i++)
            {
                var go = new GameObject("Onomatopeya");
                var rect = go.AddComponent<RectTransform>();
                rect.SetParent(canvas, false);
                rect.anchorMin = rect.anchorMax = Vector2.zero;
                rect.sizeDelta = new Vector2(10f, 10f);
                var textGo = new GameObject("Texto");
                textGo.transform.SetParent(rect, false);
                var text = textGo.AddComponent<TextMeshProUGUI>();
                if (_font != null)
                    text.font = _font;
                text.alignment = TextAlignmentOptions.Center;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.outlineWidth = 0.3f;
                text.outlineColor = new Color32(30, 31, 34, 255);
                text.raycastTarget = false;
                text.rectTransform.sizeDelta = new Vector2(900f, 260f);
                var iconGo = new GameObject("Icono");
                iconGo.transform.SetParent(rect, false);
                var icon = iconGo.AddComponent<Image>();
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                go.SetActive(false);
                _wordRects[i] = rect;
                _wordTexts[i] = text;
                _wordIcons[i] = icon;
            }
        }

        private void Word(string text, Vector3 position, Color colour, float size, float life) => Show(text, WordIcon.None, position, colour, size, life);

        private void Icon(WordIcon icon, string text, Vector3 position, float size, float life) => Show(text, icon, position, Color.white, size, life);

        private void Show(string text, WordIcon icon, Vector3 position, Color colour, float size, float life)
        {
            var slot = 0;
            for (var i = 1; i < _wordRects.Length; i++)
                if (!_wordRects[i].gameObject.activeSelf || (_wordRects[slot].gameObject.activeSelf && _wordAge[i] > _wordAge[slot]))
                    slot = i;
            var px = Mathf.Clamp(size * 62f, 60f, 230f);
            var label = _wordTexts[slot];
            label.text = text;
            label.color = colour;
            label.fontSize = px;
            var image = _wordIcons[slot];
            image.gameObject.SetActive(icon != WordIcon.None);
            if (icon != WordIcon.None)
            {
                image.sprite = icon == WordIcon.Wifi ? _wifiSprite : _squirrelSprite;
                var side = icon == WordIcon.Wifi ? px * 1.6f : px * 3.2f;
                image.rectTransform.sizeDelta = new Vector2(side, side);
                image.rectTransform.anchoredPosition = Vector2.zero;
                // The symbol sits to the right of the icon ("wifi ?").
                label.rectTransform.anchoredPosition = string.IsNullOrEmpty(text) ? Vector2.zero : new Vector2(side * 0.62f, side * 0.12f);
            }
            else
            {
                label.rectTransform.anchoredPosition = Vector2.zero;
            }

            _wordAnchor[slot] = position;
            _wordAge[slot] = 0f;
            _wordLife[slot] = life;
            _wordRects[slot].gameObject.SetActive(true);
            PlaceWord(slot);
        }

        private void PlaceWord(int i)
        {
            var rect = _wordRects[i];
            var canvas = (RectTransform)rect.parent;
            var view = _camera.WorldToViewportPoint(_wordAnchor[i]);
            if (view.z < 0.2f)
                view = new Vector3(0.5f, 0.7f, 1f);
            // Half the lettering's size in viewport units, then clamp inside the frame (clear of the letterbox bars).
            var text = _wordTexts[i];
            var width = Mathf.Max(text.preferredWidth, _wordIcons[i].gameObject.activeSelf ? _wordIcons[i].rectTransform.sizeDelta.x * 1.6f : 0f);
            var height = Mathf.Max(text.preferredHeight, _wordIcons[i].gameObject.activeSelf ? _wordIcons[i].rectTransform.sizeDelta.y : 0f);
            var halfX = Mathf.Min(0.45f, width * 0.5f / Mathf.Max(canvas.rect.width, 1f));
            var halfY = Mathf.Min(0.3f, height * 0.5f / Mathf.Max(canvas.rect.height, 1f));
            view.x = Mathf.Clamp(view.x, 0.05f + halfX, 0.95f - halfX);
            view.y = Mathf.Clamp(view.y, 0.16f + halfY, 0.86f - halfY);
            rect.anchoredPosition = new Vector2(view.x * canvas.rect.width, view.y * canvas.rect.height);
        }

        private void UpdateWords()
        {
            for (var i = 0; i < _wordRects.Length; i++)
            {
                var rect = _wordRects[i];
                if (!rect.gameObject.activeSelf)
                    continue;
                _wordAge[i] += Time.deltaTime;
                var age = _wordAge[i];
                if (age > _wordLife[i] + 0.2f)
                {
                    rect.gameObject.SetActive(false);
                    continue;
                }

                var pop = age < 0.2f ? Mathf.Sin(age / 0.2f * Mathf.PI * 0.75f) * 1.35f : 1f + Mathf.Sin(age * 9f) * 0.04f;
                var fade = age > _wordLife[i] ? 1f - (age - _wordLife[i]) / 0.2f : 1f;
                rect.localScale = Vector3.one * Mathf.Max(0.01f, pop * fade);
                rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(i * 1.7f) * 7f);
                PlaceWord(i);
            }
        }

        // ---------------- drawn icons ----------------

        private static Sprite MakeSprite(System.Func<Vector2, Color> paint, int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                pixels[y * size + x] = paint(new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f));
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static readonly Color Ink = new(0.12f, 0.12f, 0.14f, 1f);

        /// <summary>White fill where the signed distance is inside, a dark ink outline around it, transparent outside.</summary>
        private static Color Shade(float distance, Color fill, float outline)
        {
            if (distance < 0f)
                return fill;
            return distance < outline ? Ink : Color.clear;
        }

        // The wifi symbol: three arcs over a dot.
        private static Color Wifi(Vector2 p)
        {
            var q = p + new Vector2(0f, 0.62f);
            var r = q.magnitude;
            var angle = Mathf.Abs(Mathf.Atan2(q.x, q.y)) * Mathf.Rad2Deg;
            var d = q.magnitude - 0.16f;
            if (angle < 46f)
                foreach (var radius in new[] { 0.52f, 0.9f, 1.28f })
                    d = Mathf.Min(d, Mathf.Abs(r - radius) - 0.11f);
            return Shade(d, Color.white, 0.07f);
        }

        // A thought bubble with a squirrel in it: what he thinks the gnome is.
        private static Color SquirrelBubble(Vector2 p)
        {
            var bubble = new Vector2(p.x * 1.05f, (p.y - 0.12f) * 1.2f).magnitude - 0.78f;
            var puffs = Mathf.Min((p - new Vector2(-0.62f, -0.78f)).magnitude - 0.1f, (p - new Vector2(-0.82f, -0.95f)).magnitude - 0.06f);
            var outer = Mathf.Min(bubble, puffs);
            // Squirrel, facing right: body, head, ear, and a big curled tail behind it.
            var s = (p - new Vector2(0.02f, 0.06f)) * 1.25f;
            var body = new Vector2((s.x - 0.05f) / 0.34f, (s.y + 0.18f) / 0.42f).magnitude - 1f;
            var head = (s - new Vector2(0.3f, 0.3f)).magnitude - 0.2f;
            var ear = (s - new Vector2(0.3f, 0.53f)).magnitude - 0.08f;
            var tailCentre = new Vector2(-0.33f, 0.18f);
            var tail = Mathf.Max((s - tailCentre).magnitude - 0.42f, -((s - new Vector2(-0.12f, 0.02f)).magnitude - 0.2f));
            var squirrel = Mathf.Min(Mathf.Min(body, head * 3f), Mathf.Min(ear * 3f, tail * 2.5f));
            var eye = (s - new Vector2(0.38f, 0.33f)).magnitude - 0.035f;
            if (outer > 0f)
                return outer < 0.06f ? Ink : Color.clear;
            if (eye < 0f)
                return Ink;
            if (squirrel < 0f)
                return new Color(0.88f, 0.47f, 0.18f, 1f);
            return squirrel < 0.05f ? Ink : Color.white;
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject("IntroUI");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            _barTop = Bar(canvasGo.transform, "BandaArriba", 1f);
            _barBottom = Bar(canvasGo.transform, "BandaAbajo", 0f);

            var flashGo = new GameObject("Flash");
            flashGo.transform.SetParent(canvasGo.transform, false);
            _flash = flashGo.AddComponent<Image>();
            _flash.color = new Color(1f, 1f, 1f, 0f);
            _flash.raycastTarget = false;
            Stretch(_flash.rectTransform);

            _title = Label(canvasGo.transform, "Titulo", "GnoMore Campers", 130f, new Vector2(0.5f, 0.24f));
            _title.color = new Color(1f, 0.37f, 0f);
            _subtitle = Label(canvasGo.transform, "Subtitulo", string.Empty, 52f, new Vector2(0.5f, 0.16f));
            _subtitle.color = Color.white;
            _title.gameObject.SetActive(false);
            _subtitle.gameObject.SetActive(false);
            _hint = Label(canvasGo.transform, "Saltar", "[SPACE] >>", 28f, new Vector2(0.92f, 0.04f));
            _hint.color = new Color(1f, 1f, 1f, 0.7f);
        }

        private static RectTransform Bar(Transform parent, string name, float anchorY)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = new Color(0.07f, 0.07f, 0.08f, 1f);
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(0f, anchorY);
            rect.anchorMax = new Vector2(1f, anchorY);
            rect.pivot = new Vector2(0.5f, anchorY);
            rect.sizeDelta = new Vector2(0f, 0f);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private TextMeshProUGUI Label(Transform parent, string name, string text, float size, Vector2 anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var label = go.AddComponent<TextMeshProUGUI>();
            if (_font != null)
                label.font = _font;
            label.text = text;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.outlineWidth = 0.22f;
            label.outlineColor = new Color32(30, 31, 34, 255);
            label.raycastTarget = false;
            var rect = label.rectTransform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.sizeDelta = new Vector2(1800f, size * 1.4f);
            return label;
        }

        private IEnumerator Letterbox(bool show, float duration)
        {
            const float height = 130f;
            for (var t = 0f; t <= duration; t += Time.deltaTime)
            {
                var k = Mathf.SmoothStep(0f, 1f, t / duration);
                var h = show ? k * height : (1f - k) * height;
                _barTop.sizeDelta = new Vector2(0f, h);
                _barBottom.sizeDelta = new Vector2(0f, h);
                yield return null;
            }

            _barTop.sizeDelta = new Vector2(0f, show ? height : 0f);
            _barBottom.sizeDelta = new Vector2(0f, show ? height : 0f);
        }

        private IEnumerator Flash()
        {
            for (var t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                _flash.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.95f, 0f, t / 0.45f));
                yield return null;
            }

            _flash.color = new Color(1f, 1f, 1f, 0f);
        }

        private IEnumerator Title()
        {
            _title.gameObject.SetActive(true);
            _subtitle.gameObject.SetActive(true);
            for (var t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                var k = t / 0.5f;
                var pop = 1f + Mathf.Sin(k * Mathf.PI * 2.2f) * Mathf.Exp(-4f * k) * 0.35f;
                _title.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, Mathf.Min(1f, k * 3f)) * pop;
                _title.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-12f, -3f, k));
                _subtitle.alpha = Mathf.Clamp01(k * 2f - 0.5f);
                yield return null;
            }

            _title.transform.localScale = Vector3.one;
        }

        // ---------------- helpers ----------------

        private IEnumerator Wait(float seconds)
        {
            for (var t = 0f; t < seconds; t += Dt)
                yield return null;
        }

        private IEnumerator After(float seconds, System.Action action)
        {
            yield return Wait(seconds);
            action();
        }

        private void Puff(ParticleSystem system, Vector3 position, int count)
        {
            if (system == null || count <= 0)
                return;
            system.transform.position = position;
            system.Emit(count);
        }

        private static void Play(SoundCue cue)
        {
            if (cue != null)
                AudioManager.PlaySfx(cue, null);
        }

        // ---------------- end and skip ----------------

        private void Skip()
        {
            StopAllCoroutines();
            _rate = 1f;
            _caravan.SetPositionAndRotation(_restPosition, _restRotation);
            Suspension(0f, 0f, 0f);
            if (_door != null) _door.localRotation = _doorRotation * Quaternion.Euler(0f, 105f, 0f);
            if (_dish != null) _dish.localRotation = _dishRotation;
            if (_awning != null) _awning.localScale = _awningScale;
            if (_awningPoles != null)
            {
                _awningPoles.gameObject.SetActive(true);
                _awningPoles.localScale = _polesScale;
            }

            if (_puffball != null) _puffball.localScale = _puffballScale;
            for (var i = 0; i < _items.Length; i++)
            {
                if (_items[i] == null)
                    continue;
                _items[i].gameObject.SetActive(true);
                _items[i].SetPositionAndRotation(_itemPosition[i], _itemRotation[i]);
                _items[i].localScale = _itemScale[i];
            }

            var puppet = _puppet.transform;
            puppet.SetParent(transform, true);
            puppet.gameObject.SetActive(true);
            _puppet.ShowLegs(true);
            _puppet.Crooked = 0f;
            var chair = FindChair();
            if (chair != null)
                puppet.SetPositionAndRotation(chair.position + Vector3.up * (0.44f - _puppet.HipHeight), Quaternion.LookRotation(chair.forward));
            _puppet.Pose = PuppetPose.Phone;
            for (var i = 0; i < _plantCount; i++)
            {
                if (_plantHit[i] < 0f || float.IsPositiveInfinity(_plantHit[i]))
                    continue;
                _plants[i].localRotation = _plantRest[i];
                _plantLife[i].enabled = true;
                _plantHit[i] = float.PositiveInfinity;
            }

            foreach (var word in _wordRects)
                word.gameObject.SetActive(false);
            _title.gameObject.SetActive(false);
            _subtitle.gameObject.SetActive(false);
            _flash.color = new Color(1f, 1f, 1f, 0f);
            Finish();
        }

        private void Finish()
        {
            _playing = false;
            Daylight(false);
            _mapFlap = false;
            if (_map != null)
                _map.gameObject.SetActive(false);
            if (_gnomes != null)
                foreach (var gnome in _gnomes)
                    if (gnome != null)
                        gnome.gameObject.SetActive(false);
            ShowOccluders();
            if (_gnomeReference != null)
            {
                _gnomeReference.SetActive(true);
                if (_gnomeMoved)
                    _gnomeReference.transform.SetPositionAndRotation(_gnomeHome, _gnomeHomeRotation);
                _gnomeReference.transform.localScale = _gnomeScale;
            }
            _hint.gameObject.SetActive(false);
            StartCoroutine(Letterbox(false, 0.6f));
            StartCoroutine(FadeTitle());
            foreach (var shot in _shots)
                shot.gameObject.SetActive(false);
            _live = null;
            _brain.enabled = false;
            if (_walker != null)
                _walker.enabled = true;
        }

        private IEnumerator FadeTitle()
        {
            if (!_title.gameObject.activeSelf)
                yield break;
            for (var t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                _title.alpha = 1f - t / 0.6f;
                _subtitle.alpha = 1f - t / 0.6f;
                yield return null;
            }

            _title.gameObject.SetActive(false);
            _subtitle.gameObject.SetActive(false);
        }

#if UNITY_EDITOR
        /// <summary>Editor only: wiring of the opening (road, map, meadow) and the gnomes from the level dresser.</summary>
        public void ConfigureOpening(float[] roadGround, float meadowGround, Transform map, Transform[] gnomes, float[] terrain)
        {
            _terrain = terrain;
            _roadGround = roadGround;
            _meadowGround = meadowGround;
            _map = map;
            _gnomes = gnomes;
        }

        /// <summary>Editor only: wiring from the level dresser.</summary>
        public void Configure(Transform caravan, Transform body, Transform door, Transform dish, Transform awning, Transform awningPoles, Transform[] wheels,
            ViejitoPuppet puppet, Transform puffball, Transform[] items, int[] itemStyle, float[] driveGround, float launchGround,
            ParticleSystem dust, ParticleSystem smoke, ParticleSystem leaves, ParticleSystem spores, NoiseSettings handheld, TMP_FontAsset font,
            SoundCue[] sounds)
        {
            _caravan = caravan;
            _body = body;
            _door = door;
            _dish = dish;
            _awning = awning;
            _awningPoles = awningPoles;
            _wheels = wheels;
            _puppet = puppet;
            _puffball = puffball;
            _items = items;
            _itemStyle = itemStyle;
            _driveGround = driveGround;
            _launchGround = launchGround;
            _dust = dust;
            _smoke = smoke;
            _leaves = leaves;
            _spores = spores;
            _handheld = handheld;
            _font = font;
            _horn = sounds[0];
            _boing = sounds[1];
            _crash = sounds[2];
            _snap = sounds[3];
            _rustle = sounds[4];
            _thud = sounds[5];
            _pop = sounds[6];
            _shutter = sounds[7];
            _fanfare = sounds[8];
        }
#endif
    }
}
