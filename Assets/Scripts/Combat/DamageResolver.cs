using System.Collections.Generic;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Shared server-side hit resolution: given a collider a projectile or blast
    /// touched, damage it only if it belongs to a <see cref="Combatant"/> on an
    /// opposing team. Centralizing this lets straight projectiles, arcing AoE, and
    /// the radial pulse all damage ships, AD units, and outposts uniformly (PvP),
    /// instead of each one re-implementing the opposing-team test.
    /// </summary>
    public static class DamageResolver
    {
        /// <summary>
        /// Server-only. Applies <paramref name="amount"/> to the combatant owning
        /// <paramref name="hit"/> when it is on a team other than
        /// <paramref name="firedBy"/>. Returns true when an opposing combatant was
        /// hit (whether or not it had health to lose) so callers can despawn a
        /// single-hit projectile; returns false for allies and non-combatants so
        /// they pass through.
        /// </summary>
        public static bool TryDamage(Collider hit, Team firedBy, float amount, CombatantId attacker)
        {
            // GetComponentInParent returns a Combatant (a UnityEngine.Object), so
            // the == null check uses the overloaded fake-null — destroyed objects
            // read as null here, unlike a comparison through a generic parameter.
            Combatant combatant = hit.GetComponentInParent<Combatant>();
            if (combatant == null || combatant.Team.Value == firedBy)
            {
                return false; // non-combatant terrain, or an ally — pass through
            }

            if (combatant.Health != null)
            {
                combatant.Health.TakeDamage(amount, attacker);
            }

            return true;
        }

        // Reused across area-damage calls so a blast doesn't allocate. Sized for a
        // generous blast; extra overlaps beyond this are simply ignored.
        private static readonly Collider[] overlapBuffer = new Collider[64];

        // Dedupes multi-collider combatants within a single blast (cleared each call).
        private static readonly HashSet<Combatant> blastHits = new HashSet<Combatant>();

        /// <summary>
        /// Server-only. Damages every opposing-team combatant whose collider overlaps
        /// the sphere at <paramref name="center"/>, each hit once. Returns the number
        /// of combatants damaged. Used by the artillery blast and any future AoE.
        /// </summary>
        public static int ApplyAreaDamage(Vector3 center, float radius, Team firedBy, float amount, CombatantId attacker)
        {
            int overlaps = Physics.OverlapSphereNonAlloc(center, radius, overlapBuffer);
            blastHits.Clear();
            int damaged = 0;

            for (int i = 0; i < overlaps; i++)
            {
                Combatant combatant = overlapBuffer[i].GetComponentInParent<Combatant>();
                if (combatant == null || combatant.Team.Value == firedBy || !blastHits.Add(combatant))
                {
                    continue;
                }

                if (combatant.Health != null)
                {
                    combatant.Health.TakeDamage(amount, attacker);
                }

                damaged++;
            }

            return damaged;
        }
    }
}
