namespace BetterTogether.Bot.Logic
{
    /// <summary>
    /// The big pranks the game can tie to a barrier of the anger meter or to the gnomes' win (Bryan, 2026-12-17: "que la miel sea la
    /// primera barrera y el motor la segunda, pero que esto después lo podamos cambiar"). Stored by value in the Inspector: add new
    /// ones at the end.
    /// </summary>
    public enum BigPrank : byte
    {
        /// <summary>The gnomes took his honey and he found it gone.</summary>
        HoneyStolen,
        /// <summary>The honey on the engine blew up in his face.</summary>
        HoneyOnEngine,
        /// <summary>The pine cone in the exhaust blew up.</summary>
        ConeInExhaust,
    }
}
