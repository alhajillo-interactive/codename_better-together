using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace BetterTogether.Voice
{
    /// <summary>
    /// Android only grants the microphone at runtime: ask for it once when the game starts, in the main menu, so it is already granted when
    /// the player's Recorder starts in the lobby. If the player refuses, voice chat still plays the others; only this phone does not transmit.
    /// Purely local: nothing networked depends on it, so late joiners, master changes and players leaving are unaffected.
    /// </summary>
    public static class MicrophonePermission
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Request()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
                Permission.RequestUserPermission(Permission.Microphone);
#endif
        }
    }
}
