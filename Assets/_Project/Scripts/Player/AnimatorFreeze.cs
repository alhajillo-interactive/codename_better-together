using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// Single owner of Animator.speed for presentation freezes. Several systems freeze a player's Animator for their own
    /// reasons (kick hit stop, garden disguise, turning to stone); each one holds or releases its own reason here and the
    /// Animator only runs again when no reason is left, so one system ending never unfreezes another's pose.
    /// </summary>
    public static class AnimatorFreeze
    {
        public enum Reason { HitStop = 1, Disguise = 2, Statue = 4 }

        private static readonly Dictionary<Animator, int> _holds = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _holds.Clear();

        /// <summary>Holds (<paramref name="frozen"/> true) or releases one reason to keep <paramref name="animator"/> frozen.</summary>
        public static void Set(Animator animator, Reason reason, bool frozen)
        {
            if (animator == null)
                return;

            _holds.TryGetValue(animator, out var mask);
            mask = frozen ? mask | (int)reason : mask & ~(int)reason;
            if (mask == 0)
                _holds.Remove(animator);
            else
                _holds[animator] = mask;
            animator.speed = mask == 0 ? 1f : 0f;
        }

        /// <summary>True while <paramref name="reason"/> holds the Animator frozen.</summary>
        public static bool IsHeld(Animator animator, Reason reason) =>
            animator != null && _holds.TryGetValue(animator, out var mask) && (mask & (int)reason) != 0;
    }
}
