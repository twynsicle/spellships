using Spellships.Session;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Canonical team-identity colours (one blue, one red), shared by the minimap blips
    /// (<c>UI.HudController</c>) and the non-ship team accents (<see cref="TeamColorAccent"/>) so the
    /// two never drift. Sourced from <see cref="TeamColors"/> (the per-player palettes) so colours live
    /// in one place. These are absolute team colours; which team counts as "us" is the HUD's call per
    /// the local player's actual team, not an assumption that the local player is Friendly.
    /// </summary>
    public static class TeamPalette
    {
        /// <summary>The Friendly team's identity colour (a representative blue from the shared palette).</summary>
        public static readonly Color Friendly = TeamColors.ColorFor(Team.Friendly, 1);

        /// <summary>The Enemy team's identity colour (a representative red from the shared palette).</summary>
        public static readonly Color Enemy = TeamColors.ColorFor(Team.Enemy, 2);
    }
}
