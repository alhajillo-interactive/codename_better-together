using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Movement intent of a bot. The brain writes the public fields; with nothing written it is all zero, so the bot
    /// stands still (gravity still applies) and keeps the yaw it has.
    /// </summary>
    public sealed class BotMoveIntent : IMoveIntentSource
    {
        public Vector2 Move;
        public bool Sprint;
        public bool Crouch;
        public bool Dance;
        /// <summary>When false the bot keeps its current yaw.</summary>
        public bool HasYaw;
        public float Yaw;
        /// <summary>Request a jump; consumed (cleared) by the next Read.</summary>
        public bool JumpRequested;

        public void Read(ref MoveIntent intent)
        {
            intent.Move = Move;
            intent.Sprint = Sprint;
            intent.Crouch = Crouch;
            intent.Dance = Dance;
            if (HasYaw)
                intent.Yaw = Yaw;
            intent.Jump = JumpRequested;
            JumpRequested = false;
        }
    }
}
