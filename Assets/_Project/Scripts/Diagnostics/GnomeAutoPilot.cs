#if UNITY_EDITOR
using BetterTogether.Bot;
using BetterTogether.Interaction;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Diagnostics
{
    /// <summary>
    /// Editor only, for the pitch video: plays the local gnome like a person would, so a match can be recorded from the player's own
    /// view with the HUD. It follows a bot gnome, picks up loose things and throws them at the camper, dances to mock him from a safe
    /// distance and runs when he comes close. It only replaces the movement intent of the local gnome and turns its camera; every
    /// action goes through the same requests a person's input makes (the authority still validates). Started and stopped from the CLI.
    /// </summary>
    public sealed class GnomeAutoPilot : MonoBehaviour, IMoveIntentSource
    {
        private enum Mode { Follow, Fetch, Throw, Taunt, Flee }

        [Tooltip("Distance the gnome keeps from the bot it follows (m).")]
        [SerializeField] private float _followDistance = 2.5f;
        [Tooltip("Camper closer than this: run away (m).")]
        [SerializeField] private float _fleeDistance = 4.5f;
        [Tooltip("Seconds between two throws (min, max).")]
        [SerializeField] private Vector2 _throwEvery = new(14f, 24f);
        [Tooltip("Seconds between two taunts (min, max).")]
        [SerializeField] private Vector2 _tauntEvery = new(18f, 30f);
        [Tooltip("Degrees per second the view turns.")]
        [SerializeField] private float _turnSpeed = 200f;

        private static GnomeAutoPilot _instance;

        private PlayerCharacter _me;
        private PlayerMovement _movement;
        private PlayerInteractor _interactor;
        private IMoveIntentSource _previous;
        private Mode _mode;
        private float _modeUntil;
        private float _nextThrow;
        private float _nextTaunt;
        private float _nextFollowSwap;
        private PlayerCharacter _follow;
        private Carryable _item;
        private Carryable[] _items = new Carryable[0];
        private float _nextItemScan;
        private Vector2 _move;
        private bool _sprint;
        private bool _dance;
        private bool _jump;
        private float _yaw;
        private Vector3 _lastPos;
        private float _stuckSince = -1f;

        public static string Begin()
        {
            if (_instance != null)
                return "already on";
            var me = PlayerCharacter.Local;
            if (me == null)
                return "no local player";
            _instance = me.gameObject.AddComponent<GnomeAutoPilot>();
            return "on";
        }

        public static string End()
        {
            if (_instance != null)
                Destroy(_instance);
            return "off";
        }

        /// <summary>While set, the gnome only walks there (e.g. the lobby door); cleared from the CLI.</summary>
        public static Vector3? Goal { get; set; }

        public static string State => _instance == null ? "off" : _instance._mode + (_instance._item != null ? " item=" + _instance._item.name : "");

        private void Start()
        {
            _me = GetComponent<PlayerCharacter>();
            _movement = GetComponent<PlayerMovement>();
            _interactor = GetComponent<PlayerInteractor>();
            _previous = _movement.IntentSource;
            _movement.IntentSource = this;
            _yaw = transform.eulerAngles.y;
            _nextThrow = Time.time + 6f;
            _nextTaunt = Time.time + 10f;
        }

        private void OnDestroy()
        {
            if (_movement != null && ReferenceEquals(_movement.IntentSource, this))
                _movement.IntentSource = _previous;
            if (_instance == this)
                _instance = null;
        }

        public void Read(ref MoveIntent intent)
        {
            intent.Yaw = _yaw;
            intent.Move = _move;
            intent.Sprint = _sprint;
            intent.Dance = _dance;
            intent.Crouch = false;
            intent.Jump = _jump;
            _jump = false;
        }

        private void Update()
        {
            var now = Time.time;
            var camper = CampistaBot.Instance;
            _move = Vector2.zero;
            _sprint = false;
            _dance = false;
            if (_me == null || (camper == null && !Goal.HasValue))
                return;

            var here = transform.position;
            if (Goal.HasValue)
            {
                if (Flat(Goal.Value - here).magnitude > 0.4f)
                    WalkTo(Goal.Value, here, false);
                CheckStuck(here, now);
                if (FirstPersonCamera.Instance != null)
                    FirstPersonCamera.Instance.SetYaw(_yaw);
                return;
            }

            var camperAt = camper.PresentedPosition;
            var toCamper = Flat(camperAt - here);

            if (toCamper.magnitude < _fleeDistance && _mode != Mode.Throw)
                SetMode(Mode.Flee, now + 2.5f);
            else if (_mode == Mode.Follow && now >= _nextThrow && _interactor.Carried == null && TryPickItem(here, now))
                SetMode(Mode.Fetch, now + 15f);
            else if (_mode == Mode.Follow && now >= _nextTaunt && toCamper.magnitude < 14f && toCamper.magnitude > 6f)
                SetMode(Mode.Taunt, now + 3.5f);

            switch (_mode)
            {
                case Mode.Flee:
                    WalkTo(here - toCamper.normalized * 6f, here, true);
                    if (now >= _modeUntil)
                        SetMode(Mode.Follow, 0f);
                    break;

                case Mode.Fetch:
                    if (_item == null || now >= _modeUntil || (_item.IsHeld && _interactor.Carried != _item))
                    {
                        _nextThrow = now + 5f;
                        SetMode(Mode.Follow, 0f);
                        break;
                    }

                    if (_interactor.Carried == _item)
                    {
                        SetMode(Mode.Throw, now + 12f);
                        break;
                    }

                    if (Flat(_item.transform.position - here).magnitude > 1.3f)
                        WalkTo(_item.transform.position, here, false);
                    else
                        _interactor.TryInteract(_item);
                    break;

                case Mode.Throw:
                    if (_interactor.Carried == null || now >= _modeUntil)
                    {
                        _nextThrow = now + Random.Range(_throwEvery.x, _throwEvery.y);
                        _item = null;
                        if (_interactor.Carried != null)
                            _interactor.TryRelease();
                        SetMode(Mode.Follow, 0f);
                        break;
                    }

                    if (toCamper.magnitude > 8f)
                    {
                        WalkTo(camperAt, here, false);
                        break;
                    }

                    Face(toCamper);
                    var carried = _interactor.Carried;
                    if (Mathf.Abs(Mathf.DeltaAngle(_yaw, Yaw(toCamper))) < 8f && carried.CanThrow(_interactor))
                    {
                        var aim = (camperAt + Vector3.up * 0.9f - carried.transform.position).normalized;
                        carried.RequestThrow(_interactor, aim);
                        _modeUntil = now + 0.6f;
                    }
                    break;

                case Mode.Taunt:
                    Face(toCamper);
                    _dance = true;
                    if (now >= _modeUntil)
                    {
                        _nextTaunt = now + Random.Range(_tauntEvery.x, _tauntEvery.y);
                        SetMode(Mode.Follow, 0f);
                    }
                    break;

                default:
                    if (_follow == null || now >= _nextFollowSwap)
                    {
                        _follow = PickBot(_follow);
                        _nextFollowSwap = now + 25f;
                    }

                    if (_follow != null)
                    {
                        var to = Flat(_follow.transform.position - here);
                        if (to.magnitude > _followDistance)
                            WalkTo(_follow.transform.position, here, to.magnitude > 8f);
                        else
                            Face(toCamper);
                    }
                    break;
            }

            CheckStuck(here, now);
            var view = FirstPersonCamera.Instance;
            if (view != null)
                view.SetYaw(_yaw);
        }

        private void SetMode(Mode mode, float until)
        {
            _mode = mode;
            _modeUntil = until;
        }

        private void WalkTo(Vector3 target, Vector3 here, bool sprint)
        {
            var to = Flat(target - here);
            if (to.sqrMagnitude < 0.01f)
                return;
            Face(to);
            // Walk once roughly facing it, so the view does not slide sideways.
            if (Mathf.Abs(Mathf.DeltaAngle(_yaw, Yaw(to))) < 50f)
                _move = Vector2.up;
            _sprint = sprint;
        }

        private void Face(Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.001f)
                return;
            _yaw = Mathf.MoveTowardsAngle(_yaw, Yaw(direction), _turnSpeed * Time.deltaTime);
        }

        private void CheckStuck(Vector3 here, float now)
        {
            if (_move == Vector2.zero || (here - _lastPos).sqrMagnitude > 0.0004f)
            {
                _stuckSince = -1f;
                _lastPos = here;
                return;
            }

            if (_stuckSince < 0f)
                _stuckSince = now;
            else if (now - _stuckSince > 0.6f)
            {
                _jump = true;
                _yaw += Random.Range(-60f, 60f);
                _stuckSince = -1f;
            }
        }

        private bool TryPickItem(Vector3 here, float now)
        {
            if (now >= _nextItemScan)
            {
                _items = FindObjectsByType<Carryable>(FindObjectsSortMode.None);
                _nextItemScan = now + 10f;
            }

            Carryable best = null;
            var bestSq = 14f * 14f;
            foreach (var item in _items)
            {
                if (item == null || !item.Throwable || item.IsHeld || item.IsPinned)
                    continue;
                var sq = Flat(item.transform.position - here).sqrMagnitude;
                if (sq < bestSq && Mathf.Abs(item.transform.position.y - here.y) < 1f)
                {
                    bestSq = sq;
                    best = item;
                }
            }

            _item = best;
            if (best == null)
                _nextThrow = now + 6f;
            return best != null;
        }

        private PlayerCharacter PickBot(PlayerCharacter current)
        {
            PlayerCharacter first = null;
            var takeNext = current == null;
            foreach (var p in PlayerCharacter.All)
            {
                if (p == null || !p.IsBot || p.Role != PlayerRole.Gnome)
                    continue;
                first ??= p;
                if (takeNext)
                    return p;
                if (p == current)
                    takeNext = true;
            }
            return first;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
        private static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
    }
}
#endif
