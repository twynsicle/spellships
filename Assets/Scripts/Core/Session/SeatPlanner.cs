using System.Collections.Generic;
using Spellships.Combat;

namespace Spellships.Session
{
    /// <summary>
    /// A real player to be seated, distilled from the lobby roster (Core can't see the NetworkList's
    /// PlayerSlot). The colour is the player's lobby choice; the planner re-resolves it for uniqueness
    /// defensively.
    /// </summary>
    public readonly struct RosterEntry
    {
        public readonly Team Team;
        public readonly int ColorIndex;
        public readonly ulong ClientId;

        public RosterEntry(Team team, int colorIndex, ulong clientId)
        {
            Team = team;
            ColorIndex = colorIndex;
            ClientId = clientId;
        }
    }

    /// <summary>
    /// One ship a match spawns: its team, its unique-within-team colour, and either the owning player
    /// (<see cref="ClientId"/>, when <see cref="IsAI"/> is false) or an inert AI fill seat.
    /// </summary>
    public readonly struct Seat
    {
        public readonly Team Team;
        public readonly int ColorIndex;
        public readonly ulong ClientId;
        public readonly bool IsAI;

        public Seat(Team team, int colorIndex, ulong clientId, bool isAI)
        {
            Team = team;
            ColorIndex = colorIndex;
            ClientId = clientId;
            IsAI = isAI;
        }
    }

    /// <summary>
    /// Turns the lobby roster into the exact set of ships a match spawns: <paramref name="perTeam"/>
    /// ships on each team, real players first (keeping their chosen colour where it's free), the rest
    /// filled with inert AI on the lowest free colours. Colours stay unique within a team (reusing
    /// <see cref="ColorAssignment"/>). Pure so the seating is unit-testable; the server turns each
    /// <see cref="Seat"/> into a spawned ship. Seats are grouped by team (Friendly first), real before
    /// AI, so a seat's index within its team is a dense spawn slot.
    /// </summary>
    public static class SeatPlanner
    {
        private static readonly Team[] Teams = { Team.Friendly, Team.Enemy };

        public static List<Seat> Plan(IReadOnlyList<RosterEntry> realPlayers, int perTeam)
        {
            List<Seat> seats = new List<Seat>(perTeam * Teams.Length);
            List<int> taken = new List<int>();

            foreach (Team team in Teams)
            {
                taken.Clear();
                int seated = 0;

                for (int i = 0; i < realPlayers.Count && seated < perTeam; i++)
                {
                    RosterEntry entry = realPlayers[i];
                    if (entry.Team != team)
                    {
                        continue;
                    }

                    int color = ColorAssignment.ResolveUniqueColor(entry.ColorIndex, taken, TeamColors.PaletteSize);
                    taken.Add(color);
                    seats.Add(new Seat(team, color, entry.ClientId, false));
                    seated++;
                }

                while (seated < perTeam)
                {
                    int color = ColorAssignment.FirstFreeColor(taken, TeamColors.PaletteSize);
                    if (color < 0)
                    {
                        break; // perTeam exceeds the palette; no unique colour left to give
                    }

                    taken.Add(color);
                    seats.Add(new Seat(team, color, 0, true));
                    seated++;
                }
            }

            return seats;
        }
    }
}
