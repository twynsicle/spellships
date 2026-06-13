using System.Collections.Generic;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Registry of live <see cref="Combatant"/>s (ships, AD units, outposts). Each
    /// combatant adds and removes itself as it spawns/despawns, so weapons can scan
    /// targets without an expensive per-frame <c>FindObjectsByType</c>, and the HUD
    /// minimap can enumerate everything to draw blips.
    ///
    /// Combatants register on <em>every</em> peer (server and clients), not just the
    /// server: the server needs the list for authoritative targeting, while each
    /// client needs it locally for its minimap. Team filtering happens at query
    /// time, so the registry stays a single flat list.
    /// </summary>
    public static class CombatantRegistry
    {
        private static readonly List<Combatant> combatants = new List<Combatant>();

        // Static state survives "Enter Play Mode" when domain reload is disabled
        // (a common fast-iteration setting), which would otherwise carry destroyed
        // combatants from the previous session into the next. Scanning those throws
        // a MissingReferenceException, so clear it as each play session starts.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            combatants.Clear();
        }

        /// <summary>All currently registered combatants.</summary>
        public static IReadOnlyList<Combatant> Combatants => combatants;

        public static void Register(Combatant combatant)
        {
            if (combatant != null && !combatants.Contains(combatant))
            {
                combatants.Add(combatant);
            }
        }

        public static void Unregister(Combatant combatant)
        {
            combatants.Remove(combatant);
        }
    }
}
