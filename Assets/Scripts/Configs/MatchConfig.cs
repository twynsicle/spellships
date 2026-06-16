using UnityEngine;

namespace Spellships.Configs
{
    /// <summary>
    /// Tuning for the match lifecycle — currently just how long the end screen lingers
    /// before the next match auto-starts.
    /// </summary>
    [CreateAssetMenu(fileName = "MatchConfig", menuName = "Spellships/Match Config")]
    public class MatchConfig : ScriptableObject
    {
        [Tooltip("Seconds the Victory/Defeat banner shows before the match auto-restarts.")]
        public float restartDelay = 6f;
    }
}
