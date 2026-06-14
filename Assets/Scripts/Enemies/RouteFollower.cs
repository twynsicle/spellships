using System;
using Spellships.Combat;
using Spellships.Configs;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Enemies
{
    /// <summary>
    /// Marches an AD unit along its assigned lane on the server, halting to fight only
    /// when an enemy <em>ship</em> is within <see cref="UnitConfig.haltRange"/> (its
    /// <see cref="WeaponController"/> keeps firing at whatever is nearest regardless).
    /// Server-only and transform-driven: the unit has no Rigidbody, and its server-
    /// authoritative NetworkTransform replicates the movement to clients. On reaching
    /// the far end it simply stops, so its weapon engages the enemy outpost there.
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public sealed class RouteFollower : NetworkBehaviour
    {
        [SerializeField] private UnitConfig config;

        private Combatant combatant;
        private Vector2[] route;
        private int direction = 1;
        private int targetIndex;
        private float travelY;

        // Cached once so the per-frame ship scan never allocates a closure.
        private Func<Combatant, Vector3> positionOf;
        private Func<Combatant, bool> isHostileShip;

        /// <summary>
        /// Staged by the spawner before <c>Spawn()</c>: the lane centerline to walk, the
        /// direction along it (+1 friendly, -1 enemy), and the Y to ride at (the water).
        /// </summary>
        public void AssignRoute(Vector2[] waypoints, int travelDirection, float y)
        {
            route = waypoints;
            direction = travelDirection >= 0 ? 1 : -1;
            travelY = y;
        }

        private void Awake()
        {
            combatant = GetComponent<Combatant>();
            positionOf = c => c.transform.position;
            isHostileShip = c => c.Kind == CombatantKind.Ship && c.Team.Value != combatant.Team.Value;
        }

        public override void OnNetworkSpawn()
        {
            // Movement is the server's job; clients just receive the replicated transform.
            if (!IsServer)
            {
                enabled = false;
                return;
            }

            if (RequireReference.Missing(this, config))
            {
                return;
            }

            if (route == null || route.Length < 2)
            {
                // No usable route (e.g. spawned outside the lane system): hold position.
                enabled = false;
                return;
            }

            // The unit spawns at its start waypoint, so aim at the next one.
            int start = RouteFollowMath.StartIndex(direction, route.Length);
            targetIndex = RouteFollowMath.NextIndex(start, direction, route.Length);
        }

        private void Update()
        {
            if (!IsServer || route == null)
            {
                return;
            }

            // Stop to fight only for enemy ships; the weapon handles the actual firing.
            Combatant ship = NearestTargetFinder.FindNearest(
                transform.position, CombatantRegistry.Combatants, config.haltRange, positionOf, isHostileShip);
            if (ship != null)
            {
                return;
            }

            Vector3 position = transform.position;
            Vector2 here = new Vector2(position.x, position.z);
            Vector2 next = RouteFollowMath.Advance(here, route[targetIndex], config.moveSpeed * Time.deltaTime, out bool arrived);
            transform.position = new Vector3(next.x, travelY, next.y);

            if (arrived && !RouteFollowMath.AtEnd(targetIndex, direction, route.Length))
            {
                targetIndex = RouteFollowMath.NextIndex(targetIndex, direction, route.Length);
            }
        }
    }
}
