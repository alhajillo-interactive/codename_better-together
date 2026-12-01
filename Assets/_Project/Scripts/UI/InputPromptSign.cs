using UnityEngine;

namespace BetterTogether.UI
{
    /// <summary>
    /// A diegetic sign with two key badges built by the editor (one for keyboard and mouse, one for a gamepad, both read from
    /// the project's input actions): shows the one that matches the device the player last used. Local presentation only.
    /// </summary>
    public sealed class InputPromptSign : MonoBehaviour
    {
        [Tooltip("Badge shown while the player uses keyboard and mouse.")]
        [SerializeField] private GameObject _keyboard;
        [Tooltip("Badge shown while the player uses a gamepad.")]
        [SerializeField] private GameObject _gamepad;

        /// <summary>Editor builder hook: the two badges.</summary>
        public void Configure(GameObject keyboard, GameObject gamepad)
        {
            _keyboard = keyboard;
            _gamepad = gamepad;
            Apply(false);
        }

        private void OnEnable()
        {
            InputDeviceWatcher.Changed += Apply;
            Apply(InputDeviceWatcher.UsingGamepad);
        }

        private void OnDisable() => InputDeviceWatcher.Changed -= Apply;

        private void Apply(bool gamepad)
        {
            if (_keyboard != null)
                _keyboard.SetActive(!gamepad);
            if (_gamepad != null)
                _gamepad.SetActive(gamepad);
        }
    }
}
