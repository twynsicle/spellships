using System.Collections.Generic;
using Spellships.Combat;
using Spellships.Session;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Server-only. Turns a <see cref="SeatPlanner"/> plan into spawned ships: one per seat, placed at
    /// its team's <see cref="PlayerSpawnPoint"/> and owned by the seat's player — or server-owned and
    /// inert for an AI fill. The pose is set server-side before <c>Spawn()</c> so the owner-authoritative
    /// ClientNetworkTransform starts in place (no origin snap). Ships are tied to the Game scene
    /// (<c>destroyWithScene</c>), so unloading it ends the match cleanly.
    /// </summary>
    public static class ShipSpawnService
    {
        public static void SpawnSeats(GameObject shipPrefab, IReadOnlyList<Seat> seats)
        {
            if (shipPrefab == null)
            {
                Debug.LogError("ShipSpawnService: no ship prefab; cannot spawn the roster.");
                return;
            }

            // A seat's index within its team is its dense spawn slot (the markers fan ships out by it).
            int friendlySlot = 0;
            int enemySlot = 0;
            for (int i = 0; i < seats.Count; i++)
            {
                Seat seat = seats[i];
                int slot = seat.Team == Team.Friendly ? friendlySlot++ : enemySlot++;
                SpawnSeat(shipPrefab, seat, slot);
            }
        }

        /// <summary>Server-only: spawn a single seat's ship at the given dense spawn slot (used for respawns).</summary>
        public static void SpawnSeat(GameObject shipPrefab, Seat seat, int slot)
        {
            PlayerSpawnPoint point = PlayerSpawnPoint.ForTeam(seat.Team);
            Vector3 position;
            Quaternion rotation;
            if (point != null)
            {
                point.GetSpawnPose(slot, out position, out rotation);
            }
            else
            {
                position = Vector3.zero;
                rotation = Quaternion.identity;
                Debug.LogWarning($"ShipSpawnService: no PlayerSpawnPoint for {seat.Team}; spawning at origin.");
            }

            GameObject ship = Object.Instantiate(shipPrefab, position, rotation);

            Combatant combatant = ship.GetComponent<Combatant>();
            if (combatant != null)
            {
                combatant.InitialTeam = seat.Team;
            }

            ShipAgent agent = ship.GetComponent<ShipAgent>();
            if (agent != null)
            {
                agent.StageInitial(seat.ColorIndex, seat.IsAI);
            }
            else
            {
                Debug.LogError("ShipSpawnService: ship prefab has no ShipAgent; AI ships won't be inert.");
            }

            NetworkObject netObj = ship.GetComponent<NetworkObject>();
            if (seat.IsAI)
            {
                netObj.Spawn(destroyWithScene: true);
            }
            else
            {
                netObj.SpawnAsPlayerObject(seat.ClientId, destroyWithScene: true);
            }
        }
    }
}
