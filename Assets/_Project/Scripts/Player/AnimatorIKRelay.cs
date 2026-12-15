using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// Unity only calls OnAnimatorIK on the Animator's own GameObject. This relay sits there (added at runtime) and forwards the
    /// call to a component elsewhere in the character, so the prefab's visual model needs no component of its own.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AnimatorIKRelay : MonoBehaviour
    {
        /// <summary>Called with the layer index of every Animator layer that has its IK pass enabled.</summary>
        public System.Action<int> OnIK;

        private void OnAnimatorIK(int layerIndex) => OnIK?.Invoke(layerIndex);
    }
}
