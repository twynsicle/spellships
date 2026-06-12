using Unity.Netcode;
using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Places the local player's ship at the scene's <see cref="PlayerSpawnPoint"/>
    /// when it spawns. The server assigns a compact, reusable spawn slot (see
    /// <see cref="SpawnSlotAllocator"/>) and replicates it, so ships fan out by
    /// join order rather than by NGO's monotonic, never-reused client id. Placement
    /// runs on the owner because ship movement is owner-authoritative; the new pose
    /// replicates like any other movement.
    /// </summary>
    public class ShipSpawnPlacer : NetworkBehaviour
    {
        // Server-assigned (server-write, everyone-read). Set during the server's
        // OnNetworkSpawn, so it's included in the spawn payload the owner reads.
        private readonly NetworkVariable<int> spawnSlot = new NetworkVariable<int>(-1);

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                spawnSlot.Value = SpawnSlotAllocator.Acquire();
            }

            if (!IsOwner)
            {
                return;
            }

            PlayerSpawnPoint spawnPoint = FindFirstObjectByType<PlayerSpawnPoint>();
            if (spawnPoint == null)
            {
                Debug.LogWarning("ShipSpawnPlacer: no PlayerSpawnPoint in the scene; spawning at origin.");
                return;
            }

            spawnPoint.GetSpawnPose(spawnSlot.Value, out Vector3 position, out Quaternion rotation);
            transform.SetPositionAndRotation(position, rotation);
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                SpawnSlotAllocator.Release(spawnSlot.Value);
            }
        }
    }
}
