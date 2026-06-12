using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Scene marker for where player ships start (next to the friendly base).
    /// <see cref="ShipSpawnPlacer"/> looks this up when a ship spawns.
    /// </summary>
    public class PlayerSpawnPoint : MonoBehaviour
    {
        [Tooltip("Sideways spacing between players spawning at the same point.")]
        [SerializeField] private float perPlayerSpacing = 4f;

        /// <summary>
        /// Spawn pose for a given compact spawn slot, fanned out sideways so ships
        /// don't overlap. The caller passes a dense slot (0, 1, 2, …) — not the raw
        /// NGO client id, which is monotonic and never reused (see
        /// <see cref="SpawnSlotAllocator"/>).
        /// </summary>
        public void GetSpawnPose(int slot, out Vector3 position, out Quaternion rotation)
        {
            position = transform.position + transform.right * (perPlayerSpacing * slot);
            rotation = transform.rotation;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, 1f);
            Gizmos.DrawRay(transform.position, transform.forward * 3f);
        }
    }
}
