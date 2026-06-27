using Unity.Netcode;
using UnityEngine;

namespace Spellships.Networking
{
    /// <summary>
    /// Boots networking when the Bootstrap scene loads: it starts the host, then hands off to
    /// <see cref="SessionManager"/>, which loads the lobby and drives the Lobby → Game → Results
    /// loop. Host mode runs the server and a local client in one process, so a single player still
    /// exercises the networked code paths.
    ///
    /// TODO(mppm): for Multiplayer Play Mode testing, branch here on the current player's tags so
    /// the main editor hosts and tagged virtual players join as clients. Added once compilation can
    /// be validated against the MPPM API.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        private void Start()
        {
            NetworkManager networkManager = NetworkManager.Singleton;
            if (networkManager == null)
            {
                Debug.LogError("GameBootstrap: no NetworkManager found in the scene.");
                return;
            }

            if (networkManager.IsListening)
            {
                return;
            }

            networkManager.OnServerStarted += HandleServerStarted;
            networkManager.StartHost();
        }

        // Once the host is up, hand control to the session, which owns the scene loop and persists
        // across the networked scene loads — so this bootstrap runs only once, in Bootstrap.
        private void HandleServerStarted()
        {
            NetworkManager networkManager = NetworkManager.Singleton;
            if (networkManager != null)
            {
                networkManager.OnServerStarted -= HandleServerStarted;
            }

            if (SessionManager.Instance != null)
            {
                SessionManager.Instance.LoadLobby();
            }
            else
            {
                Debug.LogError("GameBootstrap: no SessionManager in the Bootstrap scene; cannot load the lobby.");
            }
        }
    }
}
