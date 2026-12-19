using BetterTogether.Gaze;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Audio
{
    /// <summary>
    /// Plays a footstep every time the character has walked a stride's distance on the ground. Runs on every client
    /// (local and remote players alike, and the bot camper, which has no PlayerMovement) from how far the transform actually moved,
    /// so it needs no networking. Running steps can have their own cue; a gnome's running steps are not played for the other gnomes
    /// (see <see cref="HearingRules"/>). Walking picks the cue of the ground (<see cref="GroundSurface"/>): grass or anything else;
    /// the local player also hears a brushing loop in tall grass. With a walk or run loop set, the sound designer's
    /// step loops play instead of the single steps of that gait, the same on every ground, faded in and out with the movement.
    /// </summary>
    public class Footsteps : MonoBehaviour
    {
        [Tooltip("Played at the character's feet. Usually a cue with several variations. On grass when the surface cues below are set.")]
        [SerializeField] private SoundCue _stepSfx;
        [Tooltip("Optional. Walking on anything that is not grass (dirt, sand paths, rocks, wood). Empty = Step Sfx.")]
        [SerializeField] private SoundCue _generalStepSfx;
        [Tooltip("Optional. Looping source (2D) of brushing through tall grass; only this player hears it, while it moves in the tall grass.")]
        [SerializeField] private AudioSource _tallGrassLoop;
        [Tooltip("Volume of the tall grass brushing at full speed.")]
        [SerializeField, Range(0f, 1f)] private float _tallGrassVolume = 0.5f;
        [Tooltip("Optional. Played instead of Step Sfx while moving at or above Run Speed. Empty = always Step Sfx.")]
        [SerializeField] private SoundCue _runStepSfx;
        [Tooltip("Without PlayerMovement (the bot camper): horizontal speed (m/s) from which a step counts as a running step. Players run when their replicated locomotion sprints.")]
        [SerializeField, Min(0.1f)] private float _runSpeed = 2.8f;
        [Tooltip("Off: a gnome's running steps are not heard by the other gnomes (they talk over voice chat); the camper always hears them.")]
        [SerializeField] private bool _alliesHearRunning;
        [Tooltip("Metres walked between two steps.")]
        [SerializeField, Min(0.1f)] private float _strideLength = 0.5f;
        [Tooltip("Metres between two running steps. 0 = Stride Length.")]
        [SerializeField, Min(0f)] private float _runStrideLength;
        [Tooltip("Seconds over which the measured speed is smoothed: frames are not tick-aligned, so the raw per-frame speed jumps " +
                 "between 0 and twice the real one and a walk would be taken for a run.")]
        [SerializeField, Min(0.01f)] private float _speedSmoothing = 0.1f;
        [Tooltip("Below this horizontal speed (m/s) nothing is heard, so drifting or settling stays quiet.")]
        [SerializeField, Min(0f)] private float _minSpeed = 0.5f;
        [Tooltip("A single-frame move longer than this (m) is a teleport and does not count.")]
        [SerializeField, Min(0f)] private float _teleportDistance = 2f;

        [Header("Loops (instead of single steps)")]
        [Tooltip("Optional. 3D looping source on this character with the walking steps, the same on every ground. When set, it " +
                 "replaces the single walking steps above.")]
        [SerializeField] private AudioSource _walkLoop;
        [Tooltip("Optional. 3D looping source on this character with the running steps; when set, it replaces the single running steps.")]
        [SerializeField] private AudioSource _runLoop;
        [Tooltip("Volume of the walking loop.")]
        [SerializeField, Range(0f, 1f)] private float _walkLoopVolume = 0.5f;
        [Tooltip("Volume of the running loop.")]
        [SerializeField, Range(0f, 1f)] private float _runLoopVolume = 0.55f;
        [Tooltip("Seconds a loop takes to fade in or out (starting, stopping, walk to run).")]
        [SerializeField, Min(0.01f)] private float _loopFade = 0.08f;

        // Matches the gnome's default float depth: a gnome deeper than this swims instead of stepping.
        private const float FloatingDepth = 0.3f;

        private PlayerMovement _movement;
        private GnomeStack _stack;
        private PlayerCharacter _character;
        private bool _isGnome;
        private Vector3 _lastPosition;
        private float _distance;
        private float _speed;
        private bool _inTallGrass;
        private float _nextSurfaceCheck;

        private void Awake()
        {
            TryGetComponent(out _movement);
            TryGetComponent(out _stack);
            TryGetComponent(out _character);
            _isGnome = TryGetComponent<Petrifiable>(out _);
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            _distance = 0f;
            _speed = 0f;
        }

        private void Update()
        {
            var position = transform.position;
            var delta = position - _lastPosition;
            _lastPosition = position;
            delta.y = 0f;

            var moved = delta.magnitude;
            var dt = Time.deltaTime;
            if (moved > _teleportDistance)
            {
                // Teleporting: the next step starts a fresh stride.
                _distance = 0f;
                _speed = 0f;
                return;
            }

            if (dt > 0f)
                _speed = Mathf.Lerp(_speed, moved / dt, 1f - Mathf.Exp(-dt / _speedSmoothing));
            var running = IsRunning();
            UpdateLoops(running, dt);
            UpdateTallGrass();
            if (!CanStep())
            {
                // In the air or riding: the next step starts a fresh stride.
                _distance = 0f;
                return;
            }

            if (dt <= 0f || _speed < _minSpeed)
                return;

            // A gait with its own loop plays no single steps.
            if (running ? _runLoop != null : _walkLoop != null)
            {
                _distance = 0f;
                return;
            }

            _distance += moved;
            if (_distance < (running && _runStrideLength > 0f ? _runStrideLength : _strideLength))
                return;

            _distance = 0f;
            if (running && !_alliesHearRunning && _isGnome && HearingRules.IsAllyGnome(_character))
                return;

            if (running && _runStepSfx != null)
                _runStepSfx.PlayAt(position);
            else if (_generalStepSfx != null && GroundSurface.At(position) == Surface.General)
                _generalStepSfx.PlayAt(position);
            else
                _stepSfx.PlayAt(position);
        }

        // A player runs when its replicated locomotion says so (the sprint key, the same on every peer); the bot camper, without
        // PlayerMovement, from its measured speed.
        private bool IsRunning() => _movement != null ? _movement.PresentsSprint : _speed >= _runSpeed;

        // Loops, when set: the one of the current gait fades in from its start (so the first step comes at once), the other fades
        // out; standing still, in the air or riding, both fade out.
        private void UpdateLoops(bool running, float dt)
        {
            if (_walkLoop == null && _runLoop == null)
                return;

            var moving = dt > 0f && _speed >= _minSpeed && CanStep();
            var heardRun = _alliesHearRunning || !_isGnome || !HearingRules.IsAllyGnome(_character);
            FadeLoop(_walkLoop, moving && !running ? _walkLoopVolume : 0f, dt);
            FadeLoop(_runLoop, moving && running && heardRun ? _runLoopVolume : 0f, dt);
        }

        private void FadeLoop(AudioSource source, float target, float dt)
        {
            if (source == null)
                return;

            if (target > 0f && !source.isPlaying)
            {
                source.volume = 0f;
                source.time = 0f;
                source.Play();
            }

            source.volume = Mathf.MoveTowards(source.volume, target, dt / _loopFade);
            if (source.volume <= 0f && target <= 0f && source.isPlaying)
                source.Stop();
        }

        // The local player alone: a brushing loop while it moves through tall grass (checked a few times a second).
        private void UpdateTallGrass()
        {
            if (_tallGrassLoop == null)
                return;

            var dt = Time.deltaTime;
            if (Time.time >= _nextSurfaceCheck)
            {
                _nextSurfaceCheck = Time.time + 0.2f;
                _inTallGrass = HearingRules.IsLocal(_character) && CanStep() && GroundSurface.At(transform.position) == Surface.TallGrass;
            }

            var target = _inTallGrass && _speed >= _minSpeed ? _tallGrassVolume * Mathf.Clamp01(_speed / _runSpeed) : 0f;
            _tallGrassLoop.volume = Mathf.MoveTowards(_tallGrassLoop.volume, target, dt * 2f);
            if (_tallGrassLoop.volume > 0f)
            {
                if (!_tallGrassLoop.isPlaying)
                    _tallGrassLoop.Play();
            }
            else if (_tallGrassLoop.isPlaying)
            {
                _tallGrassLoop.Stop();
            }
        }

        // A crouching gnome is silent; IsCrouching is replicated, so every peer agrees.
        // Without PlayerMovement (the bot camper walks on the NavMesh) it is always on the ground.
        private bool CanStep() => _movement == null || !_movement.IsAirborne && (_stack == null || !_stack.IsRiding) &&
            !(_isGnome && _movement.IsCrouching) && !(_isGnome && _movement.WaterDepthUnderFeet > FloatingDepth);
    }
}
