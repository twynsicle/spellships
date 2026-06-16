using Spellships.Combat;

namespace Spellships.Match
{
    /// <summary>
    /// Pure match-outcome rules, free of scene/network state so they can be unit tested.
    /// </summary>
    public static class MatchRules
    {
        /// <summary>
        /// The winner when a base falls: the side whose base still stands. With one base per
        /// team, destroying a team's base hands the match to the other team.
        /// </summary>
        public static Team WinnerWhenBaseFalls(Team fallenBaseTeam)
        {
            return fallenBaseTeam == Team.Friendly ? Team.Enemy : Team.Friendly;
        }
    }
}
