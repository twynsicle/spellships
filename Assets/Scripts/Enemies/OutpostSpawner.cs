using Spellships.Combat;
using Spellships.Configs;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Enemies
{
    /// <summary>
    /// Server-authoritative outpost that spawns enemies on a timer, keeping at
    /// most <see cref="OutpostConfig.maxAliveEnemies"/> alive at once.
    /// </summary>
    public class OutpostSpawner : NetworkBehaviour
    {
        [SerializeField] private OutpostConfig config;

        [Tooltip("Side this outpost fights for; spawned units inherit it.")]
        [SerializeField] private Team team;

        private SpawnTimer timer;
        private int aliveCount;

        public override void OnNetworkSpawn()
        {
            // Spawning is the server's job; disable this component on clients.
            if (!IsServer)
            {
                enabled = false;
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

            if (!timer.Tick(Time.deltaTime) || aliveCount >= config.maxAliveEnemies)
            {
                return;
            }

            SpawnEnemy();
        }

        private void SpawnEnemy()
        {
            Vector3 position = transform.position + RandomSpawnOffset();

            GameObject enemy = Instantiate(config.enemyPrefab, position, Quaternion.identity);
            enemy.GetComponent<Enemy>().InitialTeam = team; // plain field; copied to the NetworkVariable on spawn
            enemy.GetComponent<NetworkObject>().Spawn();
            aliveCount++;

            if (enemy.TryGetComponent(out Health health))
            {
                health.OnDied += HandleEnemyDied;
            }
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

        private void HandleEnemyDied(Health health)
        {
            health.OnDied -= HandleEnemyDied;
            aliveCount = Mathf.Max(0, aliveCount - 1);
        }
    }
}
