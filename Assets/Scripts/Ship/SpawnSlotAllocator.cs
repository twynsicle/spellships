using System.Collections.Generic;
using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Server-side pool of compact spawn slots (0, 1, 2, …). NGO hands out client
    /// ids monotonically and never reuses them, so keying spawn placement on the
    /// raw client id drifts unbounded across join/leave churn. Each player ship
    /// acquires the lowest free slot on spawn and releases it on despawn, so
    /// placement stays dense no matter how many clients have connected over time.
    /// </summary>
    public static class SpawnSlotAllocator
    {
        // index = slot, value = whether that slot is currently taken.
        private static readonly List<bool> taken = new List<bool>();

        // Static state survives "Enter Play Mode" when domain reload is disabled,
        // so reset the pool at the start of each play session (see ChannelFieldAuthority).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            taken.Clear();
        }

        /// <summary>Reserves and returns the lowest free slot.</summary>
        public static int Acquire()
        {
            for (int i = 0; i < taken.Count; i++)
            {
                if (!taken[i])
                {
                    taken[i] = true;
                    return i;
                }
            }

            taken.Add(true);
            return taken.Count - 1;
        }

        /// <summary>Returns a slot to the pool so a later join can reuse it.</summary>
        public static void Release(int slot)
        {
            if (slot >= 0 && slot < taken.Count)
            {
                taken[slot] = false;
            }
        }
    }
}
