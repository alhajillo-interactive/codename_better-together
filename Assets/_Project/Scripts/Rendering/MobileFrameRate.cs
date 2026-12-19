using UnityEngine;

namespace BetterTogether.Rendering
{
    /// <summary>
    /// Caps the frame rate on phones: a steady 30 keeps the device cool and the battery alive through a whole match. Desktop is untouched.
    /// Purely local: no networked state, so late joiners, master changes and players leaving are unaffected.
    /// </summary>
    public static class MobileFrameRate
    {
        // Phone frame cap. Raise it after measuring with PerfProbe on the target phones.
        private const int MobileTargetFrameRate = 30;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            if (Application.isMobilePlatform)
                Application.targetFrameRate = MobileTargetFrameRate;
        }
    }
}
