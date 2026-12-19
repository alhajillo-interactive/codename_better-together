#if UNITY_EDITOR
using BetterTogether.Player;
using Unity.Cinemachine;
using UnityEngine;

namespace BetterTogether.Diagnostics
{
    /// <summary>
    /// Editor only, for the pitch video: a director camera that frames the camper and the nearest gnome, cutting between a few shots
    /// every few seconds. Its priority sits above the player's camera and below the cinematics (1000+), so they still take over.
    /// Started and stopped from the CLI (<see cref="Begin"/>, <see cref="End"/>); nothing networked, nothing in builds.
    /// </summary>
    public sealed class RecordingDirector : MonoBehaviour
    {
        private const int Priority = 900;

        private struct Shot
        {
            public Vector3 Offset;
            public float Fov;
            public Shot(Vector3 offset, float fov) { Offset = offset; Fov = fov; }
        }

        private static readonly Shot[] Shots =
        {
            new(new Vector3(0f, 3.2f, -9f), 45f),     // wide, a little above
            new(new Vector3(0f, 1.7f, -5.5f), 42f),   // medium, behind
            new(new Vector3(3.5f, 1.0f, -4.5f), 40f), // low, three-quarter
            new(new Vector3(-6.5f, 2f, 2f), 45f),     // side
            new(new Vector3(0f, 0.6f, -4f), 50f),     // gnome height
        };

        private static RecordingDirector _instance;

        [Tooltip("Seconds between two cuts (min, max).")]
        [SerializeField] private Vector2 _cutEvery = new(7f, 12f);
        [Tooltip("Farthest a gnome can be from the camper to share the frame (m).")]
        [SerializeField, Min(0f)] private float _pairDistance = 12f;

        private CinemachineCamera _cam;
        private CinemachineFollow _follow;
        private CinemachineTargetGroup _group;
        private Transform _camper;
        private Transform _gnome;
        private float _nextCut;
        private float _nextLook;
        private int _shot;

        public static string Begin()
        {
            if (_instance == null)
                _instance = new GameObject("RecordingDirector").AddComponent<RecordingDirector>();
            return "on";
        }

        public static string End()
        {
            if (_instance != null)
                Destroy(_instance.gameObject);
            _instance = null;
            return "off";
        }

        private void Awake()
        {
            _group = new GameObject("RecordingGroup").AddComponent<CinemachineTargetGroup>();
            _group.transform.SetParent(transform);

            var camGo = new GameObject("RecordingCam");
            camGo.transform.SetParent(transform);
            _cam = camGo.AddComponent<CinemachineCamera>();
            _cam.Priority = Priority;
            _follow = camGo.AddComponent<CinemachineFollow>();
            _follow.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.LazyFollow;
            _follow.TrackerSettings.PositionDamping = new Vector3(1.2f, 1.2f, 1.2f);
            var composer = camGo.AddComponent<CinemachineRotationComposer>();
            composer.TargetOffset = new Vector3(0f, 0.6f, 0f);
            composer.Damping = new Vector2(0.8f, 0.8f);
            var deoccluder = camGo.AddComponent<CinemachineDeoccluder>();
            // Everything solid but the characters and what they carry: the awning, the tent and the caravan block the view too.
            deoccluder.CollideAgainst = ~LayerMask.GetMask("Player", "Gnome", "Item", "Ignore Raycast", "UI", "Water", "Trigger",
                "GnomeOnly", "NoCollision", "Silhouette", "TransparentFX");
            deoccluder.MinimumDistanceFromTarget = 0.6f;
            deoccluder.AvoidObstacles.Enabled = true;
            deoccluder.AvoidObstacles.DistanceLimit = 0f;
            deoccluder.AvoidObstacles.Strategy = CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward;
            _cam.Follow = _group.transform;
            _cam.LookAt = _group.transform;
            Cut(0);
        }

        private void Update()
        {
            if (_camper == null && Time.time >= _nextLook)
            {
                _nextLook = Time.time + 1f;
                _camper = FindCamper();
            }
            if (_camper == null)
                return;

            var gnome = NearestGnome(_camper.position);
            if (gnome != _gnome || _group.Targets.Count == 0)
            {
                _gnome = gnome;
                _group.Targets.Clear();
                _group.AddMember(_camper, 1f, 1.2f);
                if (_gnome != null)
                    _group.AddMember(_gnome, 0.7f, 0.6f);
            }

            if (Time.time >= _nextCut)
                Cut((_shot + 1 + Random.Range(0, Shots.Length - 1)) % Shots.Length);
        }

        private void Cut(int shot)
        {
            _shot = shot;
            _follow.FollowOffset = Shots[shot].Offset;
            _cam.Lens.FieldOfView = Shots[shot].Fov;
            _cam.PreviousStateIsValid = false; // a hard cut, not a slide
            _nextCut = Time.time + Random.Range(_cutEvery.x, _cutEvery.y);
        }

        private static Transform FindCamper()
        {
            foreach (var p in PlayerCharacter.All)
                if (p != null && p.Role == PlayerRole.Camper)
                    return p.transform;
            var bot = FindFirstObjectByType<BetterTogether.Bot.CampistaBot>();
            return bot != null ? bot.transform : null;
        }

        private Transform NearestGnome(Vector3 from)
        {
            Transform best = null;
            var bestSq = _pairDistance * _pairDistance;
            foreach (var p in PlayerCharacter.All)
            {
                if (p == null || p.Role != PlayerRole.Gnome || p == PlayerCharacter.Local)
                    continue;
                var sq = (p.transform.position - from).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = p.transform;
                }
            }
            return best;
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }
    }
}
#endif
