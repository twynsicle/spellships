using Spellships.Session;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Networking
{
    /// <summary>
    /// Temporary host-only scaffold for the parts of the loop that don't have real UI yet: stepping
    /// Game → Results and Results → Lobby. The Lobby drives its own Start button (see LobbyController),
    /// so no Lobby control here. Removed once the Results screen lands.
    /// </summary>
    public sealed class SessionDebugControls : MonoBehaviour
    {
        private void OnGUI()
        {
            SessionManager session = SessionManager.Instance;
            NetworkManager networkManager = NetworkManager.Singleton;
            if (session == null || networkManager == null || !networkManager.IsServer)
            {
                return;
            }

            if (session.Phase == SessionPhase.Lobby)
            {
                return;
            }

            GUILayout.BeginArea(new Rect(12f, 12f, 220f, 70f), GUI.skin.box);
            GUILayout.Label($"Session: {session.Phase}");
            switch (session.Phase)
            {
                case SessionPhase.InGame:
                    if (GUILayout.Button("End → Results"))
                    {
                        session.LoadResults();
                    }

                    break;
                case SessionPhase.Results:
                    if (GUILayout.Button("Replay → Lobby"))
                    {
                        session.LoadLobby();
                    }

                    break;
            }

            GUILayout.EndArea();
        }
    }
}
