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
    }
}
