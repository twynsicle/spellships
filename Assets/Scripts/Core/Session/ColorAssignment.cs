using System.Collections.Generic;

namespace Spellships.Session
{
    /// <summary>
    /// Resolves unique ship colours within a team: each colour index (0..paletteSize-1) may be used by
    /// at most one player on a team, so the lobby can grey out taken swatches and the server can seat
    /// joiners on a free colour. Pure so the rules are unit-testable; callers pass the colours already
    /// taken by the *other* players on the team.
    /// </summary>
    public static class ColorAssignment
    {
        /// <summary>True if <paramref name="index"/> is already used by someone on the team.</summary>
        public static bool IsColorTaken(int index, IReadOnlyList<int> takenOnTeam)
        {
            for (int i = 0; i < takenOnTeam.Count; i++)
            {
                if (takenOnTeam[i] == index)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The lowest free colour index, or -1 if every colour on the team is taken.</summary>
        public static int FirstFreeColor(IReadOnlyList<int> takenOnTeam, int paletteSize)
        {
            for (int index = 0; index < paletteSize; index++)
            {
                if (!IsColorTaken(index, takenOnTeam))
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>
        /// The colour to assign for a request: the requested index if free, else the lowest free one,
        /// else (team already full) the requested index clamped into range. Never returns -1, so a seat
        /// always ends up with some colour even in the degenerate over-full case.
        /// </summary>
        public static int ResolveUniqueColor(int requested, IReadOnlyList<int> takenOnTeam, int paletteSize)
        {
            int clamped = requested < 0 ? 0 : (requested >= paletteSize ? paletteSize - 1 : requested);
            if (!IsColorTaken(clamped, takenOnTeam))
            {
                return clamped;
            }

            int free = FirstFreeColor(takenOnTeam, paletteSize);
            return free >= 0 ? free : clamped;
        }
    }
}
