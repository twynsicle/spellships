using Spellships.Combat;
using UnityEngine;

namespace Spellships.Session
{
    /// <summary>
    /// Per-team ship colour palettes. Each team has <see cref="PaletteSize"/> distinct colours that
    /// keep the team's identity (Blue = Friendly cools, Red = Enemy warms) while letting every player
    /// on a team look different. Pure data so colour choices stay unit-testable and the lobby UI, the
    /// spawner, and the ship tint all read the same source.
    /// </summary>
    public static class TeamColors
    {
        /// <summary>Colours available per team (also the max players per team).</summary>
        public const int PaletteSize = 3;

        // Friendly ("Blue"): turquoise, medium blue, dark blue.
        private static readonly Color[] friendly =
        {
            new Color(0.20f, 0.80f, 0.78f),
            new Color(0.24f, 0.52f, 0.92f),
            new Color(0.13f, 0.24f, 0.60f),
        };

        // Enemy ("Red"): yellow, orange, red.
        private static readonly Color[] enemy =
        {
            new Color(0.95f, 0.82f, 0.25f),
            new Color(0.95f, 0.55f, 0.18f),
            new Color(0.86f, 0.27f, 0.24f),
        };

        // Display names for each palette slot, parallel to the colour arrays above (e.g. AI ship rows
        // are labelled "[AI] Orange").
        private static readonly string[] friendlyNames = { "Turquoise", "Blue", "Navy" };
        private static readonly string[] enemyNames = { "Yellow", "Orange", "Red" };

        /// <summary>The colour for <paramref name="index"/> (0..<see cref="PaletteSize"/>-1) on the team, clamped into range.</summary>
        public static Color ColorFor(Team team, int index)
        {
            Color[] palette = team == Team.Friendly ? friendly : enemy;
            return palette[Mathf.Clamp(index, 0, palette.Length - 1)];
        }

        /// <summary>The display name for the colour at <paramref name="index"/> on the team (e.g. "Orange"), clamped into range.</summary>
        public static string NameFor(Team team, int index)
        {
            string[] names = team == Team.Friendly ? friendlyNames : enemyNames;
            return names[Mathf.Clamp(index, 0, names.Length - 1)];
        }

        /// <summary>
        /// The display name for an AI fill ship — its colour name prefixed with "[AI] " (e.g.
        /// "[AI] Orange"). AI seats have no roster entry, so this colour-derived name is their single
        /// canonical label, shared by the scoreboard and the overhead nameplate.
        /// </summary>
        public static string AiName(Team team, int index) => "[AI] " + NameFor(team, index);
    }
}
