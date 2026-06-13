using System;
using Unity.Netcode;

namespace Spellships.Combat
{
    /// <summary>
    /// Lifecycle phase of an ability slot. Abilities with an active effect
    /// (speed boost, shield) pass through <see cref="Active"/> before
    /// <see cref="Cooling"/>; instant abilities go straight to <see cref="Cooling"/>.
    /// Stored as a byte so the struct stays blittable for NetworkList replication.
    /// </summary>
    public enum AbilityPhase : byte
    {
        Ready,
        Active,
        Cooling
    }

    /// <summary>
    /// Server-authoritative timer for one ability slot, replicated to the owner so
    /// the HUD can draw the cooldown/effect sweep. Time is expressed as an absolute
    /// network time (<see cref="PhaseEnd"/>) rather than a per-frame countdown, so
    /// it replicates only on phase changes and clients can interpolate the
    /// remaining time locally against the synchronized server clock.
    ///
    /// Kept blittable (enum + double + float, no references) and tagged
    /// <see cref="INetworkSerializeByMemcpy"/> so NGO can replicate it directly in a
    /// <c>NetworkList&lt;AbilityTimer&gt;</c>; <see cref="IEquatable{T}"/> lets the
    /// list detect changes. All transition logic is pure (driven by an injected
    /// <c>now</c>) so it is unit-testable without a running network or clock.
    /// </summary>
    public struct AbilityTimer : IEquatable<AbilityTimer>, INetworkSerializeByMemcpy
    {
        public AbilityPhase Phase;

        /// <summary>Network time at which the current phase ends.</summary>
        public double PhaseEnd;

        /// <summary>Duration of the current phase, for the HUD fill fraction.</summary>
        public float Total;

        public static AbilityTimer Ready()
        {
            return new AbilityTimer { Phase = AbilityPhase.Ready, PhaseEnd = 0d, Total = 0f };
        }

        public bool IsReady => Phase == AbilityPhase.Ready;

        /// <summary>
        /// Begin a cast at <paramref name="now"/>: enter <see cref="AbilityPhase.Active"/>
        /// for <paramref name="activeDuration"/> when there is an active effect,
        /// otherwise go straight to <see cref="AbilityPhase.Cooling"/>.
        /// </summary>
        public AbilityTimer Begin(double now, float activeDuration, float cooldown)
        {
            if (activeDuration > 0f)
            {
                return new AbilityTimer
                {
                    Phase = AbilityPhase.Active,
                    PhaseEnd = now + activeDuration,
                    Total = activeDuration
                };
            }

            return new AbilityTimer
            {
                Phase = AbilityPhase.Cooling,
                PhaseEnd = now + cooldown,
                Total = cooldown
            };
        }

        /// <summary>
        /// Advance the timer to <paramref name="now"/>. Returns true and outputs the
        /// next state when the current phase has elapsed: Active rolls into a
        /// <paramref name="cooldown"/>-long Cooling phase, Cooling returns to Ready.
        /// Returns false (no change) while the phase is still running or already Ready.
        /// </summary>
        public bool Advance(double now, float cooldown, out AbilityTimer next)
        {
            next = this;
            if (Phase == AbilityPhase.Ready || now < PhaseEnd)
            {
                return false;
            }

            if (Phase == AbilityPhase.Active)
            {
                // Chain the cooldown off the active end so any overshoot carries over.
                next = new AbilityTimer
                {
                    Phase = AbilityPhase.Cooling,
                    PhaseEnd = PhaseEnd + cooldown,
                    Total = cooldown
                };
                return true;
            }

            next = Ready();
            return true;
        }

        /// <summary>Seconds left in the current phase at <paramref name="now"/> (0 when Ready).</summary>
        public float Remaining(double now)
        {
            return (float)Math.Max(0d, PhaseEnd - now);
        }

        /// <summary>Fraction of the current phase still remaining, in [0, 1].</summary>
        public float Fraction(double now)
        {
            if (Total <= 0f)
            {
                return 0f;
            }

            float fraction = (float)((PhaseEnd - now) / Total);
            return fraction < 0f ? 0f : (fraction > 1f ? 1f : fraction);
        }

        public bool Equals(AbilityTimer other)
        {
            return Phase == other.Phase && PhaseEnd.Equals(other.PhaseEnd) && Total.Equals(other.Total);
        }

        public override bool Equals(object obj)
        {
            return obj is AbilityTimer other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine((byte)Phase, PhaseEnd, Total);
        }
    }
}
