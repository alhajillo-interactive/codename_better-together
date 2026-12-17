using BetterTogether.Match;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.Player
{
    /// <summary>
    /// Movement intent of the local person: reads the Input System actions and the first-person camera yaw.
    /// Jump is left false on purpose: PlayerMovement buffers the key press in Update so a press between ticks is not lost.
    /// </summary>
    public sealed class HumanMoveIntent : IMoveIntentSource
    {
        private readonly PlayerMovement _movement;
        private readonly InputAction _move;
        private readonly InputAction _sprint;
        private readonly InputAction _crouch;
        private readonly InputAction _dance;
        private bool _sprintLatched;
        private int _lastInputFrame = -1;

        public HumanMoveIntent(PlayerMovement movement, InputAction move, InputAction sprint, InputAction crouch, InputAction dance)
        {
            _movement = movement;
            _move = move;
            _sprint = sprint;
            _crouch = crouch;
            _dance = dance;
        }

        /// <summary>Sample once per rendered frame so a short sprint press cannot be missed between network ticks.</summary>
        public void UpdateInput()
        {
            if (_lastInputFrame == Time.frameCount)
                return;
            _lastInputFrame = Time.frameCount;

            var move = _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;
            if (move.sqrMagnitude <= 0.04f || Cursor.lockState != CursorLockMode.Locked || FirstPersonCamera.IsTyping ||
                _movement.IsFrozen || _movement.IsStunned || _movement.IsCaptured || _movement.IsRiding || !MatchManager.AllowsMovement)
            {
                _sprintLatched = false;
                return;
            }

            if (!GnomePing.WheelBusy && _sprint != null && _sprint.WasPressedThisFrame())
                _sprintLatched = !_sprintLatched;
        }

        public void Read(ref MoveIntent intent)
        {
            UpdateInput();
            var camera = FirstPersonCamera.Instance;
            intent.Yaw = camera != null && !_movement.IsFrozen ? camera.Yaw : _movement.transform.eulerAngles.y;
            intent.Move = _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;
            intent.Sprint = _sprintLatched;
            // Walking stops a dance or a statue picked on the emote wheel; holding the dance key still dances as before.
            if (intent.Move.sqrMagnitude > 0.04f)
            {
                _movement.DanceLatched = false;
                _movement.StatueLatched = false;
            }

            // The statue is a crouch held for the player: GardenDisguise turns a still, crouched gnome into an ornament.
            intent.Crouch = (_crouch != null && _crouch.IsPressed()) || _movement.StatueLatched;
            intent.Dance = (_dance != null && _dance.IsPressed()) || _movement.DanceLatched;
        }
    }
}
