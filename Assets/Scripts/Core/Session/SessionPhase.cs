namespace Spellships.Session
{
    /// <summary>
    /// Where the session sits in the Lobby → Game → Results loop, replicated to every peer by
    /// <c>SessionManager</c> and read by the screen controllers. Append-only: the values are
    /// replicated by index, so new phases go on the end.
    /// </summary>
    public enum SessionPhase
    {
        Lobby,
        InGame,
        Results
    }
}
