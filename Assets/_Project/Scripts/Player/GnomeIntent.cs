using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>Continuous movement intent for one network tick. A value type, so reading it never allocates.</summary>
    public struct MoveIntent
    {
        /// <summary>Planar input: x = strafe, y = forward, magnitude up to 1.</summary>
        public Vector2 Move;
        /// <summary>World yaw (degrees) the body faces and the input is relative to.</summary>
        public float Yaw;
        /// <summary>Edge, not a level: true on the tick a jump is requested. PlayerMovement consumes it into its jump buffer.</summary>
        public bool Jump;
        public bool Sprint;
        public bool Crouch;
        public bool Dance;
    }

    /// <summary>Where a character's movement intent comes from: the keyboard for a person, a brain for a bot.</summary>
    public interface IMoveIntentSource
    {
        /// <summary>Fills <paramref name="intent"/>. Fields the source does not set keep the value the caller pre-filled (Yaw = current yaw).</summary>
        void Read(ref MoveIntent intent);
    }
}
