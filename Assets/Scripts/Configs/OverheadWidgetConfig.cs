using Spellships.Combat;
using UnityEngine;

namespace Spellships.Configs
{
    /// <summary>
    /// Tuning for the overhead widgets that float above each entity — nameplate + health bar — driven
    /// by <see cref="UI.WorldHealthBarsController"/> (and reused for the local player's HUD health bar).
    /// Create via Assets > Create > Spellships > Overhead Widget Config. Data-driven so the muted
    /// palette, sizes, tick density, name offset, and fade range are editable without touching code.
    /// </summary>
    [CreateAssetMenu(fileName = "OverheadWidgetConfig", menuName = "Spellships/Overhead Widget Config")]
    public class OverheadWidgetConfig : ScriptableObject
    {
        [Header("Bar size (screen pixels at near distance)")]
        public float barWidth = 64f;
        public float barHeight = 7f;

        [Header("Height above the entity origin (world units)")]
        [Tooltip("Vertical offset the bar floats at, per combatant kind — above the hull/structure.")]
        public float shipHeight = 2f;
        public float creepHeight = 1.5f;
        public float turretHeight = 4.5f;
        public float outpostHeight = 2.5f;

        [Header("Allegiance-tinted fill (relative to the local player)")]
        [Tooltip("Fill for the local player's own team.")]
        public Color allyFill = new Color(0.62f, 0.80f, 0.95f);
        [Tooltip("Fill for the opposing team.")]
        public Color enemyFill = new Color(0.78f, 0.55f, 0.72f);
        [Tooltip("The drained part of the bar, behind the fill.")]
        public Color emptyColor = new Color(0.18f, 0.13f, 0.24f, 0.85f);
        [Tooltip("The lagging trail that shows damage just taken.")]
        public Color ghostColor = new Color(0.93f, 0.90f, 0.96f, 0.9f);
        [Tooltip("Tick separators dividing the bar into fixed-HP segments.")]
        public Color tickColor = new Color(0.08f, 0.06f, 0.12f, 0.9f);
        [Tooltip("Thin outline around the bar.")]
        public Color borderColor = new Color(0.04f, 0.03f, 0.07f, 0.95f);

        [Header("Tick segments (absolute-health read)")]
        [Tooltip("HP per tick segment; a tougher entity shows more ticks at the same width.")]
        public float hpPerSegment = 25f;
        [Tooltip("Cap on segments so a very high-HP bar doesn't turn to mush.")]
        public int maxSegments = 12;

        [Header("Recent-damage ghost trail")]
        [Tooltip("Seconds the trail holds at the pre-hit value before it starts easing down.")]
        public float ghostHoldSeconds = 0.3f;
        [Tooltip("How fast the trail eases down, in fill-fraction per second.")]
        public float ghostEaseSpeed = 0.6f;

        [Header("Nameplate (all ships except the local player)")]
        public float nameFontSize = 20f;
        [Tooltip("Pixels the nameplate floats above the top of the bar.")]
        public float nameGap = 0f;

        [Header("Always-on health (important structures stay visible even at full)")]
        [Tooltip("Outposts/turrets are high-value and don't clutter the water like ships/creeps, so " +
            "their bar shows even at full health rather than only when damaged.")]
        public bool alwaysShowHealthOnOutposts = true;
        public bool alwaysShowHealthOnTurrets = true;

        [Header("Numeric readout")]
        public bool showNumbersOnOutposts = false;
        public bool showNumbersOnTurrets = false;
        public float numberFontSize = 11f;

        [Header("Distance falloff (camera distance, world units)")]
        public float fadeStartDistance = 90f;
        public float fadeEndDistance = 160f;
        public float nearScale = 1f;
        public float farScale = 0.7f;
        [Tooltip("Extra pixels beyond the screen edge a bar stays visible before it's culled.")]
        public float screenMargin = 64f;

        /// <summary>World-space height the bar floats at for <paramref name="kind"/>.</summary>
        public float HeightFor(CombatantKind kind)
        {
            switch (kind)
            {
                case CombatantKind.Ship: return shipHeight;
                case CombatantKind.Turret: return turretHeight;
                case CombatantKind.Structure: return outpostHeight;
                default: return creepHeight;
            }
        }

        /// <summary>Whether a numeric HP readout is shown for <paramref name="kind"/>.</summary>
        public bool ShowsNumber(CombatantKind kind)
        {
            return (kind == CombatantKind.Structure && showNumbersOnOutposts)
                || (kind == CombatantKind.Turret && showNumbersOnTurrets);
        }

        /// <summary>Whether <paramref name="kind"/> shows its health bar even at full (vs only when damaged).</summary>
        public bool AlwaysShowsHealth(CombatantKind kind)
        {
            return (kind == CombatantKind.Structure && alwaysShowHealthOnOutposts)
                || (kind == CombatantKind.Turret && alwaysShowHealthOnTurrets);
        }
    }
}
