using Unity.Netcode;
using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Moves the local player's ship to the scene's <see cref="PlayerSpawnPoint"/>
    /// when it spawns. Runs on the owner because ship movement is
    /// owner-authoritative; the new pose replicates like any other movement.
    /// </summary>
    public class ShipSpawnPlacer : NetworkBehaviour
    {
        public override void OnNetworkSpawn()
        {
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

            spawnPoint.GetSpawnPose(OwnerClientId, out Vector3 position, out Quaternion rotation);
            transform.SetPositionAndRotation(position, rotation);
        }
    }
}
