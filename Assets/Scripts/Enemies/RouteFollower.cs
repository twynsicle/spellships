using Spellships.Combat;
using Spellships.Configs;
using Spellships.Match;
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

        [Header("Anti-stacking")]
        [Tooltip("Radius (m) within which nearby boats (either team) push apart, so a column fans " +
            "into a loose formation instead of marching single-file and overlapping.")]
        [SerializeField] private float separationRadius = 3.5f;

        [Tooltip("How fast (m/s) crowded boats push apart, in any direction.")]
        [SerializeField] private float separationStrength = 4f;

        private WeaponController weapon;
        private Combatant self;
        private Vector2[] route;
        private int direction = 1;
        private int targetIndex;
        private float travelY;
        private float laneOffset;

        /// <summary>
        /// Staged by the spawner before <c>Spawn()</c>: the lane centerline to walk, the
        /// direction along it (+1 friendly, -1 enemy), the Y to ride at (the water), and a fixed
        /// sideways slot (m) to hold off the centerline. The offset keeps the unit on its own
        /// parallel path so a wave fans across the lane instead of funnelling single-file onto the
        /// centerline; its sign is the unit's travel-perpendicular, so the two teams ride opposite
        /// sides and meet down the middle rather than piling head-on.
        /// </summary>
        public void AssignRoute(Vector2[] waypoints, int travelDirection, float y, float lateralOffset)
        {
            route = waypoints;
            direction = travelDirection >= 0 ? 1 : -1;
            travelY = y;
            laneOffset = lateralOffset;
        }

        private void Awake()
        {
            weapon = GetComponent<WeaponController>();
            self = GetComponent<Combatant>();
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

            Vector3 position = transform.position;
            Vector2 here = new Vector2(position.x, position.z);

            // Stable lane forward (the current segment's direction), used for facing and the
            // lateral spread axis — taken from the lane, not the unit's jittering position, so
            // separation can never flip its heading or stall its progress.
            Vector2 laneDir = LaneDirection(here);

            // Forward progress toward the next waypoint, unless halted to fight. Reusing the
            // weapon's own target test means "stop to attack" matches "open fire" exactly — the
            // unit stops only for things it can hit, and never for towers.
            // The unit tracks the lane offset sideways by laneOffset, travelling its own parallel
            // sub-lane. Seeking the bare centreline waypoint makes Advance land every unit exactly
            // on the centre at each one, collapsing a whole wave into a single-file line; the
            // offset target instead holds each unit in its lateral slot the length of the lane.
            Vector2 perp = new Vector2(-laneDir.y, laneDir.x);

            Vector2 moved = here;
            if (weapon == null || !weapon.HasTargetInRange())
            {
                Vector2 target = route[targetIndex] + perp * laneOffset;
                moved = RouteFollowMath.Advance(here, target, config.moveSpeed * Time.deltaTime, out bool arrived);

                // Advance the waypoint on along-lane progress past it (projection onto the bare
                // centreline), independent of the lateral offset: an off-centre unit draws level
                // with the waypoint out to its side, so a proximity test to the point alone could
                // be missed and leave it circling.
                bool passed = Vector2.Dot(moved - route[targetIndex], laneDir) >= 0f;
                if ((arrived || passed) && !RouteFollowMath.AtEnd(targetIndex, direction, route.Length))
                {
                    targetIndex = RouteFollowMath.NextIndex(targetIndex, direction, route.Length);
                }
            }

            // Nudge apart from nearby boats (either team) so units sharing a sub-lane keep a
            // nose-to-tail gap rather than stacking. Capped and lighter than the offset seeking,
            // so it spaces the column without knocking units out of their lateral slots.
            Vector2 sep = Vector2.ClampMagnitude(SeparationPush(here), 1f);
            moved += sep * (separationStrength * Time.deltaTime);

            transform.position = new Vector3(moved.x, travelY, moved.y);

            if (laneDir.sqrMagnitude > 1e-6f)
            {
                transform.rotation = Quaternion.LookRotation(new Vector3(laneDir.x, 0f, laneDir.y), Vector3.up);
            }
        }

        // Direction of the lane segment the unit is on (the waypoint behind it -> its current
        // target), so the facing stays steady even as separation nudges it off the centreline.
        private Vector2 LaneDirection(Vector2 here)
        {
            int prevIndex = targetIndex - direction;
            if (prevIndex >= 0 && prevIndex < route.Length)
            {
                Vector2 seg = route[targetIndex] - route[prevIndex];
                if (seg.sqrMagnitude > 1e-6f)
                {
                    return seg.normalized;
                }
            }

            Vector2 toTarget = route[targetIndex] - here;
            return toTarget.sqrMagnitude > 1e-6f ? toTarget.normalized : Vector2.up;
        }

        // Inverse-distance shove away from nearby units of any team (closer = stronger), summed
        // allocation-free over the registry. Units past separationRadius contribute nothing, so a
        // spread group settles roughly a body apart.
        private Vector2 SeparationPush(Vector2 here)
        {
            Vector2 push = Vector2.zero;
            float r2 = separationRadius * separationRadius;

            System.Collections.Generic.IReadOnlyList<Combatant> combatants = MatchController.Combatants;
            for (int i = 0; i < combatants.Count; i++)
            {
                Combatant other = combatants[i];
                if (other == null || other == self || other.Kind != CombatantKind.Unit)
                {
                    continue;
                }

                Vector3 op = other.transform.position;
                Vector2 d = here - new Vector2(op.x, op.z);
                float sq = d.sqrMagnitude;
                if (sq > 1e-4f && sq < r2)
                {
                    push += d / sq;
                }
            }

            return push;
        }
    }
}
