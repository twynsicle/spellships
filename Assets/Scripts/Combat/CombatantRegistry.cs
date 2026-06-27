using System;
using System.Collections.Generic;

namespace Spellships.Combat
{
    /// <summary>
    /// Registry of live <see cref="Combatant"/>s (ships, AD units, outposts), owned by the match
    /// (see <c>Match.MatchController</c>) so its lifetime is the match's — a fresh match starts
    /// with a fresh registry, with no static state to carry destroyed combatants into the next
    /// play session. Each combatant adds and removes itself as it spawns/despawns, so weapons can
    /// scan targets without an expensive per-frame <c>FindObjectsByType</c>, and the HUD minimap
    /// can enumerate everything to draw blips.
    ///
    /// Combatants register on <em>every</em> peer (server and clients), not just the server: the
    /// server needs the list for authoritative targeting, while each client needs it locally for
    /// its minimap. Team filtering happens at query time, so the registry stays a single flat list.
    /// </summary>
    public sealed class CombatantRegistry
    {
        private readonly List<Combatant> combatants = new List<Combatant>();

        /// <summary>Raised after a combatant joins (the match watches this to find the bases).</summary>
        public event Action<Combatant> Registered;

        /// <summary>Raised after a combatant leaves.</summary>
        public event Action<Combatant> Unregistered;

        /// <summary>All currently registered combatants.</summary>
        public IReadOnlyList<Combatant> Combatants => combatants;

        public void Register(Combatant combatant)
        {
            if (combatant != null && !combatants.Contains(combatant))
            {
                combatants.Add(combatant);
                Registered?.Invoke(combatant);
            }
        }

        public void Unregister(Combatant combatant)
        {
            if (combatants.Remove(combatant))
            {
                Unregistered?.Invoke(combatant);
            }
        }
    }
}
