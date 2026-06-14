using UnityEngine;

namespace Spellships.Configs
{
    /// <summary>
    /// Tuning values for an outpost that spawns enemy units in periodic waves.
    /// </summary>
    [CreateAssetMenu(fileName = "OutpostConfig", menuName = "Spellships/Outpost Config")]
    public class OutpostConfig : ScriptableObject
    {
        [Tooltip("Enemy prefab to spawn (must have a NetworkObject).")]
        public GameObject enemyPrefab;

        [Header("Wave cadence")]
        [Tooltip("Pulses per group; each pulse spawns one unit on every lane.")]
        public int groupSize = 5;

        [Tooltip("Seconds between pulses within a group.")]
        public float pulseInterval = 1f;

        [Tooltip("Seconds to wait after a group finishes before the next group begins.")]
        public float groupGap = 10f;

        [Tooltip("Maximum live units kept on this outpost's team at once — a safety ceiling; " +
            "the wave cadence is the real rate control. Counted per team across the whole map, " +
            "so it assumes one outpost per team (the current design).")]
        public int maxAliveEnemies = 30;

        [Header("Fallback ring spawn (scenes with no MapLayout)")]
        [Tooltip("Enemies spawn no closer than this to the outpost.")]
        public float minSpawnRadius = 3f;

        [Tooltip("Enemies spawn no farther than this from the outpost.")]
        public float spawnRadius = 7f;
    }
}
