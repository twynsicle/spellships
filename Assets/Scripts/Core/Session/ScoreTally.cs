using Spellships.Combat;

namespace Spellships.Session
{
    /// <summary>Which scoreboard column a kill counts toward.</summary>
    public enum KillCategory
    {
        None,
        Player,
        Creep,
        Tower
    }

    /// <summary>Which scoreboard row a kill or death belongs to.</summary>
    public enum ScoreActor
    {
        Player,
        AiShip,
        Creeps,
        Towers
    }

    /// <summary>A running per-player kill tally: players / creeps / towers destroyed.</summary>
    public readonly struct PlayerScore
    {
        public readonly int Players;
        public readonly int Creeps;
        public readonly int Towers;

        public PlayerScore(int players, int creeps, int towers)
        {
            Players = players;
            Creeps = creeps;
            Towers = towers;
        }

        /// <summary>Returns a copy with the given category's counter incremented (None is a no-op).</summary>
        public PlayerScore Add(KillCategory category)
        {
            switch (category)
            {
                case KillCategory.Player: return new PlayerScore(Players + 1, Creeps, Towers);
                case KillCategory.Creep: return new PlayerScore(Players, Creeps + 1, Towers);
                case KillCategory.Tower: return new PlayerScore(Players, Creeps, Towers + 1);
                default: return this;
            }
        }
    }

    /// <summary>
    /// Pure post-match scoring rules: which scoreboard column a kill counts toward. Kept Core so the
    /// rules are unit-testable; the server applies them to the replicated score table.
    /// </summary>
    public static class ScoreTally
    {
        public static KillCategory Categorize(CombatantKind victimKind)
        {
            switch (victimKind)
            {
                case CombatantKind.Ship: return KillCategory.Player;
                case CombatantKind.Unit: return KillCategory.Creep;
                case CombatantKind.Turret: return KillCategory.Tower;
                default: return KillCategory.None; // a structure (base) falling is the win, not a tallied kill
            }
        }

        /// <summary>
        /// Results ranking comparator for two ship rows: most enemy ships killed first, ties broken by
        /// turret kills then creep kills. Returns negative when A outranks B (so A sorts before it).
        /// </summary>
        public static int CompareShipRank(int aPlayers, int aTowers, int aCreeps, int bPlayers, int bTowers, int bCreeps)
        {
            if (aPlayers != bPlayers) return bPlayers - aPlayers;
            if (aTowers != bTowers) return bTowers - aTowers;
            return bCreeps - aCreeps;
        }
    }
}
