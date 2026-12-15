using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace BetterTogether.UI
{
    /// <summary>
    /// Tracks the last locally used device for prompts. Observes existing input without changing actions or bindings.
    /// </summary>
    public static class InputDeviceWatcher
    {
        /// <summary>True when the last input came from a gamepad or joystick.</summary>
        public static bool UsingGamepad { get; private set; }
        public static InputDevice Device { get; private set; }

        /// <summary>Raised when the device changes, including switching between two gamepads.</summary>
        public static event Action<bool> Changed;

        private static IDisposable _subscription;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _subscription?.Dispose();
            _subscription = null;
            InputSystem.onActionChange -= OnActionChange;
            InputSystem.onDeviceChange -= OnDeviceChange;
            Changed = null;
            UsingGamepad = false;
            Device = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            // Start on the gamepad only when there is one and no keyboard (a console or a Steam Deck in game mode).
            Use(Gamepad.current != null && Keyboard.current == null ? (InputDevice)Gamepad.current : Keyboard.current ?? (InputDevice)Mouse.current);
            _subscription = InputSystem.onAnyButtonPress.Call(OnPress);
            InputSystem.onActionChange += OnActionChange;
            InputSystem.onDeviceChange += OnDeviceChange;
        }

        private static void OnPress(InputControl control) => Use(control.device);

        private static void OnActionChange(object source, InputActionChange change)
        {
            if (change != InputActionChange.ActionPerformed || source is not InputAction action || action.activeControl == null) return;
            var control = action.activeControl;
            // Ignore resting sticks and tiny mouse motion while a controller is being used.
            var threshold = control.device is Mouse ? 2f : 0.25f;
            if (control.EvaluateMagnitude() >= threshold) Use(control.device);
        }

        private static void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device != Device || change is not (InputDeviceChange.Removed or InputDeviceChange.Disconnected or InputDeviceChange.Disabled)) return;
            Use(Keyboard.current ?? (InputDevice)Mouse.current ?? Gamepad.current);
        }

        private static void Use(InputDevice device)
        {
            if (device != null && device is not (Keyboard or Mouse or Gamepad or Joystick)) return;
            if (device == Device) return;
            var wasGamepad = UsingGamepad;
            var hadDevice = Device != null;
            Device = device;
            UsingGamepad = device is Gamepad or Joystick;
            // Keyboard and mouse share one set of prompts; moving both must not rebuild the UI every frame.
            if (!hadDevice || wasGamepad || UsingGamepad) Changed?.Invoke(UsingGamepad);
        }
    }
}
