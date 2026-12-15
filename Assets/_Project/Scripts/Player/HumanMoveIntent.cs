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

        public HumanMoveIntent(PlayerMovement movement, InputAction move, InputAction sprint, InputAction crouch, InputAction dance)
        {
            _movement = movement;
            _move = move;
            _sprint = sprint;
            _crouch = crouch;
            _dance = dance;
        }

        public void Read(ref MoveIntent intent)
        {
            var camera = FirstPersonCamera.Instance;
            intent.Yaw = camera != null && !_movement.IsFrozen ? camera.Yaw : _movement.transform.eulerAngles.y;
            intent.Move = _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;
            intent.Sprint = _sprint != null && _sprint.IsPressed();
            intent.Crouch = _crouch != null && _crouch.IsPressed();
            // Walking stops a dance picked on the emote wheel; holding the dance key still dances as before.
            if (intent.Move.sqrMagnitude > 0.04f)
                _movement.DanceLatched = false;
            intent.Dance = (_dance != null && _dance.IsPressed()) || _movement.DanceLatched;
        }
    }
}
