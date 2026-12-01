using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace BetterTogether.UI
{
    /// <summary>
    /// Local, presentation-only tracker of the device the player last used (keyboard and mouse, or a gamepad), so diegetic
    /// prompts can show the matching glyph. It listens to Input System button presses (noise-filtered by the Input System), so
    /// it never polls and never allocates per frame. Nothing here is networked: every client decides for its own screen.
    /// </summary>
    public static class InputDeviceWatcher
    {
        /// <summary>True when the last button press came from a gamepad or joystick.</summary>
        public static bool UsingGamepad { get; private set; }

        /// <summary>Raised when <see cref="UsingGamepad"/> flips (argument: the new value).</summary>
        public static event Action<bool> Changed;

        private static IDisposable _subscription;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _subscription?.Dispose();
            _subscription = null;
            Changed = null;
            UsingGamepad = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            // Start on the gamepad only when there is one and no keyboard (a console or a Steam Deck in game mode).
            UsingGamepad = Gamepad.current != null && Keyboard.current == null;
            _subscription = InputSystem.onAnyButtonPress.Call(OnPress);
        }

        private static void OnPress(InputControl control)
        {
            var pad = control.device is Gamepad || control.device is Joystick;
            if (pad == UsingGamepad)
                return;
            UsingGamepad = pad;
            Changed?.Invoke(pad);
        }
    }
}
