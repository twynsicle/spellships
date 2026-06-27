namespace Spellships.Match
{
    /// <summary>
    /// Lifecycle of a single match, replicated to every peer by <c>MatchController</c> and
    /// read by the HUD. Append-only: the values are replicated by index, so new phases go
    /// on the end.
    /// </summary>
    public enum MatchPhase
    {
        WaitingForPlayers,
        InProgress,
        Ended
    }
}
