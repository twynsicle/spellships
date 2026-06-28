using UnityEngine;

namespace Spellships.UI
{
    /// <summary>
    /// Pure maths for the floating health bars: the fill fraction, whether a bar should be
    /// hidden, how many tick segments it carries, and the lagging "ghost" trail easing.
    /// Free of UI/scene types so the rules are unit testable; <see cref="WorldHealthBarsController"/>
    /// is the Transform/UI glue over it.
    /// </summary>
    public static class HealthBarMath
    {
        // Floating-point slack so health that is full save for rounding still reads as full.
        private const float Epsilon = 0.0001f;

        /// <summary>Fill fraction in [0,1]; 0 when <paramref name="max"/> is non-positive.</summary>
        public static float Fraction(float current, float max)
        {
            if (max <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp01(current / max);
        }

        /// <summary>
        /// Whether the bar should be hidden. Bars show only for a partially-damaged, living
        /// entity: hidden at full health (to cut clutter) and at/below zero. The zero case also
        /// suppresses the one-frame flash before a freshly seen combatant's replicated
        /// <c>Current</c> arrives — it reads 0 until the first sync.
        /// </summary>
        public static bool ShouldHide(float current, float max)
        {
            if (max <= 0f)
            {
                return true;
            }

            return current <= 0f || current >= max - Epsilon;
        }

        /// <summary>
        /// Number of equal tick segments for an entity with <paramref name="max"/> health, one per
        /// <paramref name="hpPerSegment"/> HP — so a tougher entity shows more ticks at the same bar
        /// width, which is the absolute-health read. Clamped to [1, <paramref name="maxSegments"/>]
        /// so a very high-HP bar doesn't turn to mush.
        /// </summary>
        public static int SegmentCount(float max, float hpPerSegment, int maxSegments)
        {
            if (hpPerSegment <= 0f || max <= 0f)
            {
                return 1;
            }

            int count = Mathf.RoundToInt(max / hpPerSegment);
            return Mathf.Clamp(count, 1, Mathf.Max(1, maxSegments));
        }

        /// <summary>
        /// Eases the lagging ghost fraction toward <paramref name="target"/> at
        /// <paramref name="speed"/> fraction-units per second, but only downward: there is no
        /// healing, so when the bar would rise (target >= ghost) the ghost snaps to it rather than
        /// trailing upward. <paramref name="dt"/> is seconds since the last step.
        /// </summary>
        public static float EaseGhost(float ghost, float target, float dt, float speed)
        {
            target = Mathf.Clamp01(target);
            ghost = Mathf.Clamp01(ghost);
            if (target >= ghost || speed <= 0f || dt <= 0f)
            {
                return target;
            }

            return Mathf.Max(target, ghost - speed * dt);
        }
    }
}
