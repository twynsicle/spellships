using System.Collections.Generic;
using Spellships.Combat;
using Spellships.Configs;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Enemies
{
    /// <summary>
    /// Server-authoritative outpost that spawns enemies on a timer, keeping at
    /// most <see cref="OutpostConfig.maxAliveEnemies"/> alive at once. The cap is
    /// counted per team (see <see cref="CountAlive"/>), which assumes one outpost
    /// per team — the current design; two same-team outposts would share the cap.
    /// </summary>
    public class OutpostSpawner : NetworkBehaviour
    {
        [SerializeField] private OutpostConfig config;

        [Tooltip("Side this outpost fights for; spawned units inherit it.")]
        [SerializeField] private Team team;

        private SpawnTimer timer;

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

            timer = new SpawnTimer(config.spawnInterval);
        }

        private void Update()
        {
            // Guard against running before OnNetworkSpawn (in-scene objects tick
            // from scene load) and on any non-server instance.
            if (!IsServer || timer == null)
            {
                return;
            }

            if (!timer.Tick(Time.deltaTime) || CountAlive() >= config.maxAliveEnemies)
            {
                return;
            }

            SpawnEnemy();
        }

        private void SpawnEnemy()
        {
            Vector3 position = transform.position + RandomSpawnOffset();

            GameObject enemy = Instantiate(config.enemyPrefab, position, Quaternion.identity);
            enemy.GetComponent<Combatant>().InitialTeam = team; // staged; copied to the NetworkVariable on spawn
            enemy.GetComponent<NetworkObject>().Spawn();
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
            IReadOnlyList<Combatant> combatants = CombatantRegistry.Combatants;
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
