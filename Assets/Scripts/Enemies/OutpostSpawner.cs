using System.Collections.Generic;
using Spellships.Combat;
using Spellships.Configs;
using Spellships.Match;
using Spellships.World;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Enemies
{
    /// <summary>
    /// Server-authoritative outpost that spawns enemies on a timer, keeping at
    /// most <see cref="OutpostConfig.maxAliveEnemies"/> alive at once. Each spawn
    /// tick releases one unit at the head of <em>every</em> lane, so all lanes push
    /// simultaneously. The cap is counted per team (see <see cref="CountAlive"/>),
    /// which assumes one outpost per team — the current design; two same-team
    /// outposts would share the cap.
    /// </summary>
    public class OutpostSpawner : NetworkBehaviour
    {
        [SerializeField] private OutpostConfig config;

        [Tooltip("Side this outpost fights for; spawned units inherit it.")]
        [SerializeField] private Team team;

        [Tooltip("Map layout whose lanes spawned units march along. Without it, units " +
            "fall back to the legacy ring spawn around the outpost.")]
        [SerializeField] private MapLayout map;

        // How far down the lane (from its mouth) a freshly spawned unit is placed, so it starts
        // on the centerline heading the right way — and the three lanes, which share the base
        // waypoint, begin at distinct points instead of stacked on top of each other.
        private const float SpawnInset = 8f;

        // Each unit holds a fixed sideways slot in [MinLaneOffset, MaxLaneOffset] off the lane
        // centreline, on its own team's side (the side falls out of the travel-direction
        // perpendicular). This fans a wave into a band the width of the lane instead of a
        // single-file line down the centre, where the two teams would otherwise pile head-on.
        // The spawner sets the spawn position and the unit's RouteFollower offset from the one
        // value, so the unit starts already in its slot with no sideways snap as it sets off.
        private const float MinLaneOffset = 0.5f;
        private const float MaxLaneOffset = 6f;

        private SpawnGroupTimer schedule;

        public override void OnNetworkSpawn()
        {
            // Spawning is the server's job; disable this component on clients.
            if (!IsServer)
            {
                enabled = false;
                return;
            }

            if (RequireReference.Missing(this, config))
            {
                return;
            }

            schedule = new SpawnGroupTimer(config.groupSize, config.pulseInterval, config.groupGap);
        }

        private void Update()
        {
            // Guard against running before OnNetworkSpawn (in-scene objects tick
            // from scene load) and on any non-server instance.
            if (!IsServer || schedule == null)
            {
                return;
            }

            // Creeps only push while a match is actually running.
            MatchController match = MatchController.Instance;
            if (match == null || match.Phase != MatchPhase.InProgress)
            {
                return;
            }

            if (!schedule.Tick(Time.deltaTime) || CountAlive() >= config.maxAliveEnemies)
            {
                return;
            }

            SpawnWave();
        }

        /// <summary>
        /// Releases one unit at the head of every lane at once so all lanes push together.
        /// Falls back to the legacy ring spawn for scenes without a <see cref="MapLayout"/>.
        /// </summary>
        private void SpawnWave()
        {
            if (map == null || map.lanes == null || map.lanes.Length == 0)
            {
                SpawnRingUnit();
                return;
            }

            for (int lane = 0; lane < map.lanes.Length; lane++)
            {
                SpawnLaneUnit(lane);
            }
        }

        /// <summary>
        /// Spawns a unit onto the given lane at this team's end of it and hands it the
        /// route to march: friendly units walk the lane forward, enemy units in reverse.
        /// </summary>
        private void SpawnLaneUnit(int lane)
        {
            Vector2[] route = map.lanes[lane].waypoints;
            if (route == null || route.Length < 2)
            {
                return; // skip a malformed lane rather than spawn a directionless unit
            }

            int direction = team == Team.Friendly ? 1 : -1;
            int startIndex = RouteFollowMath.StartIndex(direction, route.Length);
            int nextIndex = RouteFollowMath.NextIndex(startIndex, direction, route.Length);
            Vector2 start = route[startIndex];
            Vector2 heading = route[nextIndex] - start;

            float lateralOffset = Random.Range(MinLaneOffset, MaxLaneOffset);
            Vector2 spot = start;
            if (heading.sqrMagnitude > 1e-4f)
            {
                Vector2 forward = heading.normalized;
                Vector2 side = new Vector2(-forward.y, forward.x);
                spot = start + forward * SpawnInset + side * lateralOffset;
            }
            Vector3 position = new Vector3(spot.x, map.waterY, spot.y);

            GameObject enemy = Instantiate(config.enemyPrefab, position, Quaternion.identity);
            enemy.GetComponent<Combatant>().InitialTeam = team; // staged; copied to the NetworkVariable on spawn
            enemy.GetComponent<RouteFollower>().AssignRoute(route, direction, map.waterY, lateralOffset);
            enemy.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
        }

        /// <summary>Legacy ring spawn around the outpost, for scenes without a MapLayout.</summary>
        private void SpawnRingUnit()
        {
            Vector3 position = transform.position + RandomSpawnOffset();
            GameObject enemy = Instantiate(config.enemyPrefab, position, Quaternion.identity);
            enemy.GetComponent<Combatant>().InitialTeam = team; // staged; copied to the NetworkVariable on spawn
            enemy.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
        }

        /// <summary>
        /// Live AD units on this outpost's team, counted from the authoritative
        /// <see cref="CombatantRegistry"/>. Only <see cref="CombatantKind.Unit"/>s
        /// count toward the cap, so the outpost itself and player ships (also
        /// combatants) are excluded. Deriving the cap from the registry (which
        /// every combatant adds/removes itself from on spawn/despawn) rather than a
        /// hand-tracked counter means it can't leak: every removal path — death,
        /// despawn, or scene teardown — is reflected automatically, so the outpost
        /// never stalls with a count stuck above the real number alive.
        /// </summary>
        private int CountAlive()
        {
            IReadOnlyList<Combatant> combatants = MatchController.Combatants;
            int count = 0;
            for (int i = 0; i < combatants.Count; i++)
            {
                Combatant combatant = combatants[i];
                if (combatant != null && combatant.Kind == CombatantKind.Unit && combatant.Team.Value == team)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// A spawn position in a ring that clears the outpost footprint and is
        /// biased toward the map centre, so units never appear inside the base or
        /// on top of the player spawn behind it.
        /// </summary>
        private Vector3 RandomSpawnOffset()
        {
            Vector3 towardCentre = Vector3.ProjectOnPlane(-transform.position, Vector3.up);
            Vector3 forward = towardCentre.sqrMagnitude > 0.001f ? towardCentre.normalized : transform.forward;
            Vector3 direction = Quaternion.AngleAxis(Random.Range(-90f, 90f), Vector3.up) * forward;
            float distance = Random.Range(config.minSpawnRadius, config.spawnRadius);
            return direction * distance;
        }
    }
}
