using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// Cartoon reactions of a gnome, derived on every peer from the Animator parameters that PlayerMovement already drives
    /// from replicated state (IsStun, IsStatue, IsJump, Movement…). Local presentation only: no networked state, no RPC.
    /// - Kicked: fires the extreme take when IsStun rises; nearby gnomes burst out laughing.
    /// - Statue: a gulp, then the Animator freezes in whatever pose the gnome was caught in; a double take when it thaws.
    /// - Skid when a run stops dead, dash when it starts from rest, fidget after standing still a while.
    /// - FallSpeed: how fast the gnome came down, so the Animator picks a splat or a soft landing.
    /// Late joiners: a gnome already stunned or stone plays the take / freeze on its first frame, which reads fine.
    /// </summary>
    public class GnomeCartoonCues : MonoBehaviour
    {
        private static readonly List<GnomeCartoonCues> _all = new();
        private static float _lastTauntTime = -100f;
        private static Vector3 _lastTauntPosition;

        private static readonly int StunId = Animator.StringToHash("IsStun");
        private static readonly int StatueId = Animator.StringToHash("IsStatue");
        private static readonly int JumpId = Animator.StringToHash("IsJump");
        private static readonly int DancingId = Animator.StringToHash("IsDancing");
        private static readonly int MovementId = Animator.StringToHash("Movement");
        private static readonly int TowerBaseId = Animator.StringToHash("TowerBase");
        private static readonly int TowerTopId = Animator.StringToHash("TowerTop");
        private static readonly int KickedId = Animator.StringToHash("Kicked");
        private static readonly int UnfreezeId = Animator.StringToHash("Unfreeze");
        private static readonly int SkidId = Animator.StringToHash("Skid");
        private static readonly int DashId = Animator.StringToHash("Dash");
        private static readonly int FidgetId = Animator.StringToHash("Fidget");
        private static readonly int LaughId = Animator.StringToHash("Laugh");
        private static readonly int FallSpeedId = Animator.StringToHash("FallSpeed");

        [Tooltip("Animator of the visual model. Empty: the first child Animator with a controller.")]
        [SerializeField] private Animator _animator;
        [Tooltip("Seconds standing still before the gnome gets impatient (first time).")]
        [SerializeField, Min(0.5f)] private float _fidgetDelay = 3.5f;
        [Tooltip("Random wait (s) between later fidgets while still standing.")]
        [SerializeField] private Vector2 _fidgetRepeat = new(4f, 7f);
        [Tooltip("Gnomes closer than this (m) laugh when one of them gets kicked.")]
        [SerializeField, Min(0f)] private float _laughRadius = 6f;
        [Tooltip("Movement value that counts as running (gnome tree: walk 0.25, run 0.5).")]
        [SerializeField, Range(0f, 1f)] private float _runMovement = 0.35f;
        [Tooltip("A run that drops below this Movement within the skid window skids.")]
        [SerializeField, Range(0f, 1f)] private float _stopMovement = 0.08f;
        [Tooltip("Seconds from running to stopped that still count as a sudden stop.")]
        [SerializeField, Min(0.05f)] private float _skidWindow = 0.35f;
        [Tooltip("Seconds at rest before a start counts as a dash.")]
        [SerializeField, Min(0f)] private float _dashRest = 0.3f;
        [Tooltip("Gulp before turning to stone (s).")]
        [SerializeField, Min(0f)] private float _gulpTime = 0.08f;
        [Tooltip("How much the body squashes in the gulp.")]
        [SerializeField, Range(0f, 0.5f)] private float _gulpSquash = 0.2f;

        private bool _ready;
        private bool _wasStun, _wasStone, _wasAirborne;
        private float _lastY, _peakFall;
        private float _sinceRunning = 100f, _restTime, _idleTime, _nextFidget;
        private float _lastMovement;
        private bool _skidArmed;
        private float _gulpUntil = -1f;
        private Vector3 _restScale;
        private int _upAxis = 1;
        private float _laughAt = -1f;
        private readonly int[] _pendingTrigger = new int[8];
        private readonly float[] _pendingUntil = new float[8];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _all.Clear();
            _lastTauntTime = -100f;
        }

        /// <summary>
        /// A taunt within 1 s of another one close by answers it mirrored and a beat late. Same decision on every peer as long
        /// as the taunt RPCs arrive in the same order (presentation only).
        /// </summary>
        public static bool TakeEchoTaunt(Vector3 position)
        {
            // Closer than 0.3 m is the same gnome seen by another runner in this process (multi-peer tests), not a second one.
            var distance = (position - _lastTauntPosition).sqrMagnitude;
            var echo = Time.time - _lastTauntTime < 1f && distance > 0.09f && distance < 36f;
            _lastTauntTime = Time.time;
            _lastTauntPosition = position;
            return echo;
        }

        // Start, not Awake: PlayerMovement picks the active model's Animator in its own Awake, and this follows that choice.
        private void Start()
        {
            if (_animator == null && TryGetComponent<PlayerMovement>(out var movement))
                _animator = movement.VisualAnimator;
            if (_animator == null)
            {
                foreach (var candidate in GetComponentsInChildren<Animator>())
                {
                    if (candidate.runtimeAnimatorController != null)
                    {
                        _animator = candidate;
                        break;
                    }
                }
            }

            if (_animator == null)
                return;

            // Only controllers that carry the cartoon parameters (the V2 GnomeController).
            var found = 0;
            foreach (var parameter in _animator.parameters)
            {
                if (parameter.nameHash == KickedId || parameter.nameHash == FallSpeedId || parameter.nameHash == UnfreezeId)
                    found++;
            }

            _ready = found == 3;
            _restScale = _animator.transform.localScale;
            var localUp = Quaternion.Inverse(_animator.transform.rotation) * Vector3.up;
            _upAxis = Mathf.Abs(localUp.x) > Mathf.Abs(localUp.y) ? (Mathf.Abs(localUp.x) > Mathf.Abs(localUp.z) ? 0 : 2) : (Mathf.Abs(localUp.y) > Mathf.Abs(localUp.z) ? 1 : 2);
            _nextFidget = _fidgetDelay;
        }

        private void OnEnable()
        {
            _all.Add(this);
            _lastY = transform.position.y;
        }

        private void OnDisable()
        {
            _all.Remove(this);
            Thaw(false);
        }

        /// <summary>Someone nearby was kicked: laugh after a short, slightly random delay.</summary>
        public void QueueLaugh(float delay)
        {
            if (_laughAt < 0f)
                _laughAt = Time.time + delay;
        }

        private void LateUpdate()
        {
            if (!_ready || _animator == null || !_animator.isActiveAndEnabled)
                return;

            var dt = Time.deltaTime;
            var stun = _animator.GetBool(StunId);
            var stone = _animator.GetBool(StatueId);
            var airborne = _animator.GetBool(JumpId);
            var movement = _animator.GetFloat(MovementId);
            ExpireTriggers();

            if (stun && !_wasStun)
            {
                Fire(KickedId, 0.5f);
                for (var i = 0; i < _all.Count; i++)
                {
                    var other = _all[i];
                    if (other != this && (other.transform.position - transform.position).sqrMagnitude < _laughRadius * _laughRadius)
                        other.QueueLaugh(0.12f + 0.1f * i);
                }
            }

            UpdateStone(stone);
            UpdateFall(airborne, dt);
            if (stone)
            {
                Remember(stun, stone, airborne, movement);
                return;
            }

            var grounded = !airborne && !stun;
            var towering = _animator.GetBool(TowerBaseId) || _animator.GetBool(TowerTopId);

            // Skid: running, then stopped within the window.
            _sinceRunning = movement > _runMovement ? 0f : _sinceRunning + dt;
            if (movement > _runMovement)
                _skidArmed = true;
            if (_skidArmed && grounded && !towering && movement < _stopMovement && _sinceRunning < _skidWindow)
            {
                _skidArmed = false;
                Fire(SkidId, 0.2f);
            }
            else if (_sinceRunning >= _skidWindow)
            {
                _skidArmed = false;
            }

            // Dash: from rest straight into movement.
            if (_lastMovement < 0.15f && movement >= 0.15f && _restTime > _dashRest && grounded && !towering)
                Fire(DashId, 0.2f);
            _restTime = movement < 0.03f ? _restTime + dt : 0f;

            // Fidget: standing around doing nothing.
            var idle = grounded && !towering && movement < 0.02f && !_animator.GetBool(DancingId);
            _idleTime = idle ? _idleTime + dt : 0f;
            if (_idleTime > _nextFidget)
            {
                _idleTime = 0f;
                _nextFidget = Random.Range(_fidgetRepeat.x, _fidgetRepeat.y);
                Fire(FidgetId, 0.25f);
            }

            if (_laughAt >= 0f && Time.time >= _laughAt)
            {
                _laughAt = -1f;
                if (grounded && !towering && movement < 0.1f)
                    Fire(LaughId, 0.25f);
            }

            Remember(stun, stone, airborne, movement);
        }

        private void Remember(bool stun, bool stone, bool airborne, float movement)
        {
            _wasStun = stun;
            _wasStone = stone;
            _wasAirborne = airborne;
            _lastMovement = movement;
        }

        // Statue: gulp (a quick squash), then freeze the Animator mid-pose; thaw with a double take.
        private void UpdateStone(bool stone)
        {
            if (stone && !_wasStone)
                _gulpUntil = Time.time + _gulpTime;

            if (stone && _gulpUntil >= 0f)
            {
                if (Time.time < _gulpUntil)
                {
                    var t = 1f - (_gulpUntil - Time.time) / Mathf.Max(_gulpTime, 0.001f);
                    SetSquash(_gulpSquash * Mathf.Sin(t * Mathf.PI));
                }
                else
                {
                    _gulpUntil = -1f;
                    SetSquash(0f);
                    AnimatorFreeze.Set(_animator, AnimatorFreeze.Reason.Statue, true);
                }
            }

            if (!stone && _wasStone)
                Thaw(true);
        }

        private void Thaw(bool doubleTake)
        {
            _gulpUntil = -1f;
            if (_animator == null)
                return;

            SetSquash(0f);
            AnimatorFreeze.Set(_animator, AnimatorFreeze.Reason.Statue, false);

            if (doubleTake)
                Fire(UnfreezeId, 0.3f);
        }

        private void SetSquash(float amount)
        {
            var scale = Vector3.one * (1f + amount * 0.5f);
            scale[_upAxis] = 1f - amount;
            _animator.transform.localScale = Vector3.Scale(_restScale, scale);
        }

        // Peak falling speed of this airborne phase; the Animator compares it at touchdown (splat or soft landing).
        private void UpdateFall(bool airborne, float dt)
        {
            var y = transform.position.y;
            if (airborne)
            {
                if (!_wasAirborne)
                    _peakFall = 0f;
                if (dt > 0f)
                    _peakFall = Mathf.Max(_peakFall, (_lastY - y) / dt);
                _animator.SetFloat(FallSpeedId, _peakFall);
            }

            _lastY = y;
        }

        // Triggers that only fire from Locomotion are cleared shortly after, so a stale one never plays later.
        private void Fire(int trigger, float lifetime)
        {
            _animator.ResetTrigger(trigger);
            _animator.SetTrigger(trigger);
            for (var i = 0; i < _pendingTrigger.Length; i++)
            {
                if (_pendingTrigger[i] == 0 || _pendingTrigger[i] == trigger)
                {
                    _pendingTrigger[i] = trigger;
                    _pendingUntil[i] = Time.time + lifetime;
                    return;
                }
            }
        }

        private void ExpireTriggers()
        {
            for (var i = 0; i < _pendingTrigger.Length; i++)
            {
                if (_pendingTrigger[i] != 0 && Time.time >= _pendingUntil[i])
                {
                    _animator.ResetTrigger(_pendingTrigger[i]);
                    _pendingTrigger[i] = 0;
                }
            }
        }
    }
}
