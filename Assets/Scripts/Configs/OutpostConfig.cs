using UnityEngine;

namespace Spellships.Configs
{
    /// <summary>
    /// Tuning values for an outpost that periodically spawns enemy units.
    /// </summary>
    [CreateAssetMenu(fileName = "OutpostConfig", menuName = "Spellships/Outpost Config")]
    public class OutpostConfig : ScriptableObject
    {
        [Tooltip("Enemy prefab to spawn (must have a NetworkObject).")]
        public GameObject enemyPrefab;

        [Tooltip("Seconds between spawn attempts.")]
        public float spawnInterval = 3f;

        [Tooltip("Maximum enemies this outpost keeps alive at once.")]
        public int maxAliveEnemies = 5;

        [Tooltip("Enemies spawn no closer than this to the outpost (keeps them out of the base).")]
        public float minSpawnRadius = 3f;

        [Tooltip("Enemies spawn no farther than this from the outpost.")]
        public float spawnRadius = 7f;
    }
}
