using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Canonical per-team display colours, shared by the in-world team accents
    /// (<see cref="TeamColorAccent"/>) and the minimap blips (<c>UI.HudController</c>) so the two
    /// never drift apart. The local player is always on the <see cref="Team.Friendly"/> team, so
    /// "friendly" is the player's own colour.
    /// </summary>
    public static class TeamPalette
    {
        /// <summary>The local player's team (blue).</summary>
        public static readonly Color Friendly = new Color(0.24f, 0.52f, 0.92f);

        /// <summary>The opposing team (red).</summary>
        public static readonly Color Enemy = new Color(0.86f, 0.27f, 0.24f);
    }
}
