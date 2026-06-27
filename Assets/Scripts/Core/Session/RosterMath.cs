using System;
using Spellships.Combat;

namespace Spellships.Session
{
    /// <summary>
    /// Pure roster maths for seating players and filling empty seats with AI. A match seats
    /// <c>perTeam</c> ships per team; any seats a team is short are filled with inert AI ships.
    /// </summary>
    public static class RosterMath
    {
        /// <summary>AI ships needed to bring a team with <paramref name="realOnTeam"/> players up to <paramref name="perTeam"/> (never negative).</summary>
        public static int AiNeededForTeam(int realOnTeam, int perTeam)
        {
            int needed = perTeam - realOnTeam;
            return Math.Max(needed, 0);
        }

        /// <summary>
        /// The team a new player should default to: whichever has fewer players, Friendly on a tie so
        /// the very first player lands on Friendly ("Blue").
        /// </summary>
        public static Team SmallerTeam(int friendlyCount, int enemyCount)
        {
            return enemyCount < friendlyCount ? Team.Enemy : Team.Friendly;
        }

        /// <summary>
        /// True if a team currently holding <paramref name="countOnTeam"/> players can take one more.
        /// Capacity is the colour-palette size — a team can't seat more players than it has distinct
        /// colours — so this also caps a team at three.
        /// </summary>
        public static bool TeamHasRoom(int countOnTeam, int capacity)
        {
            return countOnTeam < capacity;
        }
    }
}
