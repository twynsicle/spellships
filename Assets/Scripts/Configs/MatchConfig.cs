using UnityEngine;

namespace Spellships.Configs
{
    /// <summary>
    /// Tuning for the match lifecycle: how long the Victory/Defeat banner lingers before the server
    /// hands off to the Results screen, and how long a dead ship waits before respawning.
    /// </summary>
    [CreateAssetMenu(fileName = "MatchConfig", menuName = "Spellships/Match Config")]
    public class MatchConfig : ScriptableObject
    {
        [Tooltip("Seconds the Victory/Defeat banner shows before the Results screen loads.")]
        public float restartDelay = 3f;

        [Tooltip("Seconds a dead ship waits before respawning at its team's spawn point.")]
        public float respawnDelay = 10f;
    }
}
