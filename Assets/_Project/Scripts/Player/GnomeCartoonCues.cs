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
    /// - BigFall (once per airborne phase, ground more than GnomeAnimationTimings.BigFallHeight below while falling): the
    ///   cartoon hang. FallHeight (from the top of the arc): splat or soft landing. Both from heights, which survive the
    ///   interpolation of proxies better than speeds.
    /// - Kick prediction: the camper's client shows the take at the very instant of its kick so the hit stop freezes it.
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
        private static readonly int FallHeightId = Animator.StringToHash("FallHeight");
        private static readonly int BigFallId = Animator.StringToHash("BigFall");
        private static readonly int KickedStateId = Animator.StringToHash("StunInit");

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
        [SerializeField, Min(0f)] private float _dashRest = 0.5f;
        [Tooltip("A dash must reach running Movement this soon (s) after leaving rest; walking off never dashes.")]
        [SerializeField, Min(0.05f)] private float _dashWindow = 0.15f;
        [Tooltip("Ground layers the big-fall probe looks for (everything solid by default).")]
        [SerializeField] private LayerMask _groundMask = ~0;
        [Tooltip("Gulp before turning to stone (s).")]
        [SerializeField, Min(0f)] private float _gulpTime = 0.08f;
        [Tooltip("How much the body squashes in the gulp.")]
        [SerializeField, Range(0f, 0.5f)] private float _gulpSquash = 0.2f;

        private PlayerMovement _movementSource;
        private bool _ready;
        private bool _wasStun, _wasStone, _wasAirborne;
        private float _lastY, _peakY;
        private bool _bigFallFired;
        private float _leftRestAt = -1f;
        private float _predictedKickAt = -10f;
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
            TryGetComponent(out _movementSource);
            if (_animator == null && _movementSource != null)
                _animator = _movementSource.VisualAnimator;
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
                if (parameter.nameHash == KickedId || parameter.nameHash == FallHeightId || parameter.nameHash == UnfreezeId)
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

        /// <summary>
        /// Called on the kicker's client the instant its kick lands (with the hit stop): snaps this gnome into the first frame
        /// of the take so the freeze holds the take, not the walk. The replicated stun that follows does not fire it twice.
        /// If the authority rejects the kick, the take still played on that one screen: a near miss, presentation only.
        /// </summary>
        public void PredictKick(Vector3 push)
        {
            // A stone gnome stays stone: kicking it must not snap the statue into the take.
            if (!_ready || _animator == null || !_animator.isActiveAndEnabled || _animator.GetBool(StatueId))
                return;

            _predictedKickAt = Time.time;
            PredictedPush = Vector3.ProjectOnPlane(push, Vector3.up);
            _animator.Play(KickedStateId, 0, 0f);
            _animator.Update(0f);
        }

        /// <summary>Direction of the predicted kick on the kicker's screen (zero when none); the push hasn't replicated yet.</summary>
        public Vector3 PredictedPush { get; private set; }

        /// <summary>True for a short while after a predicted kick, while its direction is still the best guess.</summary>
        public bool HasPredictedPush => PredictedPush.sqrMagnitude > 0.0001f && Time.time - _predictedKickAt < 1f;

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
                // Already showing the predicted take: don't start it again. Anything else (no prediction, or it was left) fires.
                var showingTake = Time.time - _predictedKickAt < 0.5f && _animator.GetCurrentAnimatorStateInfo(0).shortNameHash == KickedStateId;
                if (!showingTake)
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

            // Skid: running, then stopped within the window. Read from the undamped target (when there is one), so the skid
            // starts the frame the player lets go instead of after the blend tree has already eased back through the walk.
            var stopMovement = _movementSource != null ? Mathf.Min(movement, _movementSource.MovementTarget) : movement;
            _sinceRunning = movement > _runMovement ? 0f : _sinceRunning + dt;
            if (movement > _runMovement)
                _skidArmed = true;
            if (_skidArmed && grounded && !towering && stopMovement < _stopMovement && _sinceRunning < _skidWindow)
            {
                _skidArmed = false;
                Fire(SkidId, 0.2f);
            }
            else if (_sinceRunning >= _skidWindow)
            {
                _skidArmed = false;
            }

            // Dash: from a real rest straight into a run (Movement past running within the window). Walking off never dashes.
            if (_lastMovement < 0.03f && movement >= 0.03f)
                _leftRestAt = _restTime > _dashRest ? Time.time : -1f;
            if (_leftRestAt >= 0f && movement > _runMovement)
            {
                if (Time.time - _leftRestAt <= _dashWindow && grounded && !towering)
                    Fire(DashId, 0.2f);
                _leftRestAt = -1f;
            }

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

        // Height fallen from the top of this airborne phase (the Animator compares it at touchdown: splat or soft landing), and
        // the one-off BigFall when falling with no ground within BigFallHeight below.
        private void UpdateFall(bool airborne, float dt)
        {
            var y = transform.position.y;
            if (airborne)
            {
                // Going up more than half a metre in one frame is a teleport or a correction, not a jump: start over. (Falling
                // that fast is real at low frame rates, so downward steps never reset.)
                if (!_wasAirborne || y - _lastY > 0.5f)
                {
                    _peakY = y;
                    _bigFallFired = false;
                }

                _peakY = Mathf.Max(_peakY, y);
                _animator.SetFloat(FallHeightId, _peakY - y);
                var falling = y < _lastY - 0.0001f;
                if (falling && !_bigFallFired)
                {
                    var origin = transform.position + Vector3.up * 0.05f;
                    if (!Physics.Raycast(origin, Vector3.down, GnomeAnimationTimings.BigFallHeight + 0.05f, _groundMask, QueryTriggerInteraction.Ignore))
                    {
                        _bigFallFired = true;
                        Fire(BigFallId, 0.3f);
                    }
                }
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
