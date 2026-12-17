using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.UI
{
    /// <summary>
    /// Short gamepad vibration for local feedback (throw, hit, minigame press). Only the gamepad the local player is using
    /// (<see cref="InputDeviceWatcher"/>) shakes; with mouse and keyboard nothing happens. Overlapping pulses keep the strongest
    /// motor speed and the latest end. A hidden runner stops the motors when the pulse ends, when the window loses focus and when
    /// the game quits, so a gamepad never stays buzzing. Presentation only, local, nothing networked; no allocation per pulse.
    /// </summary>
    public static class Rumble
    {
        /// <summary>Turn off to silence every pulse (e.g. a settings toggle).</summary>
        public static bool Enabled = true;

        private static Gamepad _pad;
        private static float _low;
        private static float _high;
        private static float _until;
        private static Runner _runner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Enabled = true;
            _pad = null;
            _low = _high = 0f;
            _until = 0f;
            _runner = null;
        }

        /// <summary>
        /// Vibrates the local gamepad: <paramref name="low"/> (left, heavy motor) and <paramref name="high"/> (right, light motor),
        /// 0 to 1, for <paramref name="seconds"/> (unscaled).
        /// </summary>
        public static void Pulse(float low, float high, float seconds)
        {
            if (!Enabled || seconds <= 0f || !InputDeviceWatcher.UsingGamepad || InputDeviceWatcher.Device is not Gamepad pad)
                return;

            var now = Time.unscaledTime;
            if (_pad != pad || now >= _until)
            {
                Stop();
                _pad = pad;
                _low = 0f;
                _high = 0f;
            }

            _low = Mathf.Max(_low, Mathf.Clamp01(low));
            _high = Mathf.Max(_high, Mathf.Clamp01(high));
            _until = Mathf.Max(_until, now + seconds);
            _pad.SetMotorSpeeds(_low, _high);
            EnsureRunner();
        }

        /// <summary>Stops any pulse at once.</summary>
        public static void Stop()
        {
            if (_pad != null && _pad.added)
                _pad.SetMotorSpeeds(0f, 0f);
            _pad = null;
            _low = _high = 0f;
            _until = 0f;
        }

        private static void EnsureRunner()
        {
            if (_runner != null)
                return;

            var go = new GameObject("Rumble") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }

        private sealed class Runner : MonoBehaviour
        {
            private void Update()
            {
                if (_pad != null && Time.unscaledTime >= _until)
                    Stop();
            }

            private void OnApplicationFocus(bool focus)
            {
                if (!focus)
                    Stop();
            }

            private void OnApplicationQuit() => Stop();

            private void OnDestroy()
            {
                Stop();
                if (_runner == this)
                    _runner = null;
            }
        }
    }
}
