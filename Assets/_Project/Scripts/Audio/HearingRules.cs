using BetterTogether.Player;

namespace BetterTogether.Audio
{
    /// <summary>
    /// Who hears a player's own noises. Gnomes play together and talk over voice chat, so the noises an ally makes while it
    /// moves (running steps) are left out for the other gnomes: they would only cover the voices. The camper hears them all,
    /// it is how he finds the gnomes. Role is serialized on the character, so this is safe before it is spawned.
    /// </summary>
    public static class HearingRules
    {
        /// <summary>True when the local player is a gnome and <paramref name="source"/> is another gnome.</summary>
        public static bool IsAllyGnome(PlayerCharacter source)
        {
            var local = PlayerCharacter.Local;
            return local != null && source != null && local != source
                   && local.Role == PlayerRole.Gnome && source.Role == PlayerRole.Gnome;
        }

        /// <summary>True when <paramref name="source"/> is the local player.</summary>
        public static bool IsLocal(PlayerCharacter source) => source != null && PlayerCharacter.Local == source;
    }
}
