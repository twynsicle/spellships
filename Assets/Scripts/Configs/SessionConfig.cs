using UnityEngine;

namespace Spellships.Configs
{
    /// <summary>
    /// Names of the scenes the session loads as it moves through the Lobby → Game → Results loop.
    /// Kept as data so the wiring is editable without recompiling and is shared by the
    /// <c>SessionManager</c> (which loads them by name) and the Build Session setup command. The
    /// names must match scenes registered in the build settings. More session tuning (players per
    /// team, colour palettes) is added to this asset in later steps.
    /// </summary>
    [CreateAssetMenu(fileName = "SessionConfig", menuName = "Spellships/Session Config")]
    public class SessionConfig : ScriptableObject
    {
        public string lobbyScene = "Lobby";
        public string gameScene = "Game";
        public string resultsScene = "Results";

        [Tooltip("Default display name a player gets on join, before they pick one.")]
        public string defaultName = "Player";

        [Tooltip("Ships per team in a match; empty seats fill with AI. Matches the colour palette size (3).")]
        public int playersPerTeam = 3;
    }
}
