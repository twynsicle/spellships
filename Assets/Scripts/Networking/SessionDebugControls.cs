using Spellships.Session;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Networking
{
    /// <summary>
    /// Temporary host-only scaffold for stepping the session through Lobby → Game → Results → Lobby
    /// before the real Lobby and Results UI exist. Lives on the persistent session object so its
    /// button shows in every scene. Removed once LobbyController and ResultsController drive the
    /// transitions.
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

            GUILayout.BeginArea(new Rect(12f, 12f, 220f, 90f), GUI.skin.box);
            GUILayout.Label($"Session: {session.Phase}");
            switch (session.Phase)
            {
                case SessionPhase.Lobby:
                    if (GUILayout.Button("Start Game"))
                    {
                        session.LoadGame();
                    }

                    break;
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
