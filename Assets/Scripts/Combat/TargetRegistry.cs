using System.Collections.Generic;
using Spellships.Enemies;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Server-side list of live enemies. Each <see cref="Enemy"/> adds and removes
    /// itself as it spawns/despawns, so weapons can scan targets without an
    /// expensive per-frame <c>FindObjectsByType</c> call.
    /// </summary>
    public static class TargetRegistry
    {
        private static readonly List<Enemy> enemies = new List<Enemy>();

        // Static state survives "Enter Play Mode" when domain reload is disabled
        // (a common fast-iteration setting), which would otherwise leave destroyed
        // enemies from the previous session in the list. Scanning those throws a
        // MissingReferenceException, so clear it as each play session starts.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            enemies.Clear();
        }

        /// <summary>All currently registered enemies.</summary>
        public static IReadOnlyList<Enemy> Enemies => enemies;

        public static void Register(Enemy enemy)
        {
            if (enemy != null && !enemies.Contains(enemy))
            {
                enemies.Add(enemy);
            }
        }

        public static void Unregister(Enemy enemy)
        {
            enemies.Remove(enemy);
        }
    }
}
