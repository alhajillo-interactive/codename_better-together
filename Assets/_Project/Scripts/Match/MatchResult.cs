namespace BetterTogether.Match
{
    /// <summary>Who won the last match.</summary>
    public enum MatchResult
    {
        None,
        CamperWins,
        GnomesWin,
        /// <summary>Car repair: one act sabotaged, the other clean (ActRules).</summary>
        Draw,
    }
}
