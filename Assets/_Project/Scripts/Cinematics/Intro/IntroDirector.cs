using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BetterTogether.Cinematics.Intro
{
    /// <summary>
    /// Plays the intro Timeline of the IntroCampista scene (Docs/v2/intro-guion-v5.md) and handles the player's keys: holding
    /// Space, Esc or the gamepad's South/Start button skips to the end. Review keys while the slate is on: S toggles the slate, P pauses, Left/Right jump to the previous/next
    /// shot, R replays. When it ends it loads the next scene (if any). Local presentation only: no network state, so every
    /// client plays its own copy and nothing changes for late joiners, master migration or players leaving.
    /// </summary>
    [RequireComponent(typeof(PlayableDirector))]
    public class IntroDirector : MonoBehaviour
    {
        [Tooltip("The intro's 2D layer.")]
        [SerializeField] private IntroScreen _screen;
        [Tooltip("Scene loaded when the intro ends or is skipped (empty = stay on the last frame).")]
        [SerializeField] private string _nextScene;
        [Tooltip("Show the animatic slate (shot number, framing, action, sound). Off for the final cut.")]
        [SerializeField] private bool _showSlate = true;
        [Tooltip("Start time of every shot (s), for the review keys. Filled by the scene builder.")]
        [SerializeField] private float[] _shotStarts;

        [Header("Skip")]
        [Tooltip("Seconds the skip button (Space, Esc, gamepad South or Start) must be held to skip, so a stray press never skips.")]
        [SerializeField] private float _skipHold = 0.8f;
        [Tooltip("Radial fill that shows how long the skip button has been held (hidden while nothing is held).")]
        [SerializeField] private Image _skipFill;
        [Tooltip("Hint shown next to the fill while the skip button is held.")]
        [SerializeField] private GameObject _skipHint;

        private PlayableDirector _director;
        private bool _finished;
        private float _held;

        private void Awake()
        {
            _director = GetComponent<PlayableDirector>();
            if (_screen != null)
                _screen.SlateVisible = _showSlate;
            ShowSkip(0f);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            var holding = keyboard != null && (keyboard.spaceKey.isPressed || keyboard.escapeKey.isPressed) ||
                          gamepad != null && (gamepad.buttonSouth.isPressed || gamepad.startButton.isPressed);
            Skip(holding);
            if (keyboard != null)
                Keys(keyboard);

            if (!_finished && _director.time >= _director.duration - 0.0001)
                Finish();
        }

        /// <summary>Hold to skip: the fill grows while the button is held and the intro skips when it is full.</summary>
        private void Skip(bool holding)
        {
            if (_finished)
            {
                ShowSkip(0f);
                return;
            }

            _held = holding ? _held + Time.unscaledDeltaTime : 0f;
            var progress = _skipHold > 0f ? Mathf.Clamp01(_held / _skipHold) : 1f;
            ShowSkip(holding ? progress : 0f);
            if (!holding || progress < 1f)
                return;
            _held = 0f;
            Jump(_director.duration);
            Finish();
        }

        private void ShowSkip(float progress)
        {
            if (_skipFill != null)
            {
                _skipFill.gameObject.SetActive(progress > 0f);
                _skipFill.fillAmount = progress;
            }

            if (_skipHint != null)
                _skipHint.SetActive(progress > 0f);
        }

        private void Keys(Keyboard keyboard)
        {
            if (!_showSlate)
                return;
            if (keyboard.sKey.wasPressedThisFrame && _screen != null)
                _screen.SlateVisible = !_screen.SlateVisible;
            if (keyboard.pKey.wasPressedThisFrame)
            {
                if (_director.state == PlayState.Playing) _director.Pause();
                else _director.Resume();
            }

            if (keyboard.rKey.wasPressedThisFrame)
            {
                _finished = false;
                Jump(0.0);
                _director.Play();
            }

            if (keyboard.rightArrowKey.wasPressedThisFrame)
                Jump(Shot(+1));
            if (keyboard.leftArrowKey.wasPressedThisFrame)
                Jump(Shot(-1));
        }

        /// <summary>Start of the next (+1) or previous (-1) shot from the current time.</summary>
        private double Shot(int direction)
        {
            if (_shotStarts == null || _shotStarts.Length == 0)
                return _director.time;
            var now = _director.time;
            var current = 0;
            for (var i = 0; i < _shotStarts.Length; i++)
                if (_shotStarts[i] <= now + 0.01)
                    current = i;
            var target = Mathf.Clamp(current + direction, 0, _shotStarts.Length - 1);
            // Left inside a shot goes back to its own start first.
            if (direction < 0 && now - _shotStarts[current] > 0.3)
                target = current;
            return _shotStarts[target];
        }

        private void Jump(double time)
        {
            _director.time = time;
            _director.Evaluate();
        }

        private void Finish()
        {
            _finished = true;
            if (!string.IsNullOrEmpty(_nextScene))
                SceneManager.LoadScene(_nextScene);
            else
                _director.Pause();
        }

#if UNITY_EDITOR
        /// <summary>Editor only: wiring from the intro scene builder.</summary>
        public void Configure(IntroScreen screen, float[] shotStarts, Image skipFill, GameObject skipHint)
        {
            _screen = screen;
            _shotStarts = shotStarts;
            _skipFill = skipFill;
            _skipHint = skipHint;
        }
#endif
    }
}
