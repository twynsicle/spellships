namespace Spellships.Session
{
    /// <summary>
    /// Validates a player's chosen display name. A name is trimmed and capped at <see cref="MaxLength"/>;
    /// a blank entry is rejected (returns empty) so the caller can keep the existing/default name rather
    /// than seat a nameless player. Pure so the rule is unit-testable and shared by the lobby UI (which
    /// caps as you type) and the server (which has the final say).
    /// </summary>
    public static class PlayerName
    {
        /// <summary>Max characters kept; stays well within a FixedString32Bytes once UTF-8 encoded.</summary>
        public const int MaxLength = 16;

        /// <summary>
        /// The cleaned name: trimmed of surrounding whitespace and truncated to <see cref="MaxLength"/>.
        /// Returns <see cref="string.Empty"/> for a null/blank entry — callers treat that as "no change".
        /// </summary>
        public static string Sanitize(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            string trimmed = raw.Trim();
            return trimmed.Length > MaxLength ? trimmed.Substring(0, MaxLength) : trimmed;
        }
    }
}
