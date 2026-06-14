using Spellships.Combat;
using Spellships.Configs;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Enemies
{
    /// <summary>
    /// Marches an AD unit along its assigned lane on the server, halting to fight whenever its
    /// <see cref="WeaponController"/> has a valid target in range — an enemy creep, ship, or the
    /// enemy outpost — and resuming once none remain. It marches straight past <em>turrets</em>:
    /// the weapon skips them (creeps can't attack towers), so a tower never stalls a lane push.
    /// Server-only and transform-driven: the unit has no Rigidbody, and its server-authoritative
    /// NetworkTransform replicates the movement to clients. On reaching the far end it stops, so
    /// its weapon engages the enemy outpost there.
    /// </summary>
    [RequireComponent(typeof(WeaponController))]
    public sealed class RouteFollower : NetworkBehaviour
    {
        [SerializeField] private UnitConfig config;

        private WeaponController weapon;
        private Vector2[] route;
        private int direction = 1;
        private int targetIndex;
        private float travelY;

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
            weapon = GetComponent<WeaponController>();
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

            // Halt while the weapon has something it could fire on, and resume once it doesn't.
            // Reusing the weapon's own target test means "stop to attack" matches "open fire"
            // exactly — the unit stops only for things it can hit, and never for towers.
            if (weapon != null && weapon.HasTargetInRange())
            {
                return;
            }

            Vector3 position = transform.position;
            Vector2 here = new Vector2(position.x, position.z);
            Vector2 next = RouteFollowMath.Advance(here, route[targetIndex], config.moveSpeed * Time.deltaTime, out bool arrived);
            transform.position = new Vector3(next.x, travelY, next.y);

            // Face the way we're heading so the bow leads. Enemy units walk the lane in reverse,
            // so without this they'd keep their spawn heading and sail backwards down the lane.
            Vector2 heading = route[targetIndex] - here;
            if (heading.sqrMagnitude > 1e-6f)
            {
                transform.rotation = Quaternion.LookRotation(new Vector3(heading.x, 0f, heading.y), Vector3.up);
            }

            if (arrived && !RouteFollowMath.AtEnd(targetIndex, direction, route.Length))
            {
                targetIndex = RouteFollowMath.NextIndex(targetIndex, direction, route.Length);
            }
        }
    }
}
