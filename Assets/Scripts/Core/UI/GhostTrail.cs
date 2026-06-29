using UnityEngine;

namespace Spellships.UI
{
    /// <summary>
    /// The lagging "ghost" trail state for a health bar: the live fill fraction, the trailing ghost
    /// fraction that lingers after damage, and the countdown before the ghost begins to ease down.
    /// A pure value type with a single <see cref="Step"/> transition so the hold/ease state machine
    /// is unit testable; <see cref="HealthBarElement"/> is the UI glue that renders the result.
    /// </summary>
    public readonly struct GhostTrailState
    {
        /// <summary>The live fill, snapped to the latest target each step.</summary>
        public readonly float Fraction;

        /// <summary>The trailing ghost fill; sits at or above <see cref="Fraction"/> after a hit.</summary>
        public readonly float Ghost;

        /// <summary>Seconds left before the ghost starts easing down toward the fill.</summary>
        public readonly float HoldTimer;

        public GhostTrailState(float fraction, float ghost, float holdTimer)
        {
            Fraction = fraction;
            Ghost = ghost;
            HoldTimer = holdTimer;
        }
    }

    /// <summary>
    /// The hold-then-ease state machine for a health bar's ghost trail. Free of UI/scene types so the
    /// rules are unit testable; <see cref="HealthBarElement"/> calls <see cref="Step"/> each update and
    /// renders the result.
    /// </summary>
    public static class GhostTrail
    {
        /// <summary>
        /// Advances the trail one step toward <paramref name="targetFraction"/>. The fill snaps to the
        /// (clamped) target. On a drop the ghost is left at the higher pre-hit fill and the hold timer is
        /// re-armed to <paramref name="holdSeconds"/>; the ghost only starts easing down at
        /// <paramref name="easeSpeed"/> once that hold has elapsed. A value that rose (no healing today)
        /// snaps the ghost up to the fill, which is why the snap-up is checked before the hold countdown.
        /// </summary>
        public static GhostTrailState Step(GhostTrailState prev, float targetFraction, float dt,
            float holdSeconds, float easeSpeed)
        {
            targetFraction = Mathf.Clamp01(targetFraction);

            float ghost = prev.Ghost;
            float holdTimer = prev.HoldTimer;

            if (targetFraction < prev.Fraction)
            {
                // Took damage: leave the ghost at the (higher) pre-hit fill and start the hold.
                ghost = Mathf.Max(ghost, prev.Fraction);
                holdTimer = holdSeconds;
            }

            float fraction = targetFraction;
            if (ghost < fraction)
            {
                // First show, or a value that rose (no healing today): keep the ghost pinned to the fill.
                ghost = fraction;
            }
            else if (holdTimer > 0f)
            {
                holdTimer -= dt;
            }
            else
            {
                ghost = HealthBarMath.EaseGhost(ghost, fraction, dt, easeSpeed);
            }

            return new GhostTrailState(fraction, ghost, holdTimer);
        }
    }
}
