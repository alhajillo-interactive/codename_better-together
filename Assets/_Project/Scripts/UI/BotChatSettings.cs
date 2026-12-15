using BetterTogether.Localization;
using UnityEngine;

namespace BetterTogether.UI
{
    /// <summary>How much the bots talk (B2.5), a local option of the settings panel saved in PlayerPrefs.</summary>
    public enum BotChatMode : byte
    {
        /// <summary>Every line of every bot.</summary>
        Normal,
        /// <summary>Only the answers to the player's orders and the requests of the bots.</summary>
        Poca,
        /// <summary>No speech bubbles and no arrows. The answer still shows on the marker of the ping and the raised hand stays in the teammates row.</summary>
        Nada,
    }

    /// <summary>Local option "Charla de bots: Normal / Poca / Nada" (PlayerPrefs <see cref="PrefsKey"/>, Normal by default). Nobody else is affected.</summary>
    public static class BotChatSettings
    {
        public const string PrefsKey = "botChat";

        private static int _cached = -1;

        /// <summary>The chosen mode. Cached: cheap to read every frame.</summary>
        public static BotChatMode Mode
        {
            get
            {
                if (_cached < 0)
                    _cached = Mathf.Clamp(PlayerPrefs.GetInt(PrefsKey, (int)BotChatMode.Normal), 0, (int)BotChatMode.Nada);

                return (BotChatMode)_cached;
            }
            set
            {
                _cached = (int)value;
                PlayerPrefs.SetInt(PrefsKey, _cached);
            }
        }

        /// <summary>Next mode in the cycle Normal, Poca, Nada, Normal.</summary>
        public static void Next() => Mode = (BotChatMode)(((int)Mode + 1) % 3);

        /// <summary>The label of the mode for the settings panel.</summary>
        public static string Label(BotChatMode mode) => Loc.T(mode == BotChatMode.Normal ? "ajustes.charla_normal" : mode == BotChatMode.Poca ? "ajustes.charla_poca" : "ajustes.charla_nada");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _cached = -1;
    }
}
