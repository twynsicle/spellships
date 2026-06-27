using System.Collections;
using Unity.Multiplayer.PlayMode;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Networking
{
    /// <summary>
    /// Boots networking when the Bootstrap scene loads. The main editor — and any standalone build —
    /// starts the host, then hands off to <see cref="SessionManager"/>, which loads the lobby and drives
    /// the Lobby → Game → Results loop. Additional Multiplayer-Play-Mode instances start as clients and
    /// connect to that host, so several real players can be exercised from one machine. Host mode runs
    /// the server and a local client in one process, so a single player still drives the networked paths.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        // A virtual player can enter play mode a beat before the host editor is listening, so a client
        // retries the connect for a while before giving up.
        private const float ClientRetryInterval = 0.5f;
        private const int ClientMaxAttempts = 20;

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

            // In Multiplayer Play Mode the main editor hosts and the extra virtual players join it as
            // clients. IsMainEditor is also true in a normal build, so a build hosts exactly as before.
            if (CurrentPlayer.IsMainEditor)
            {
                networkManager.OnServerStarted += HandleServerStarted;
                networkManager.StartHost();
            }
            else
            {
                StartCoroutine(ConnectAsClient(networkManager));
            }
        }

        // Once the host is up, hand control to the session, which owns the scene loop and persists across
        // the networked scene loads — so this bootstrap runs only once, in Bootstrap.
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

        // The host drives every scene load; a client just connects and NGO syncs it into the host's
        // current scene. Retry because the host editor may not be listening the instant we start.
        private IEnumerator ConnectAsClient(NetworkManager networkManager)
        {
            WaitForSeconds wait = new WaitForSeconds(ClientRetryInterval);
            for (int attempt = 0; attempt < ClientMaxAttempts; attempt++)
            {
                if (networkManager.IsConnectedClient)
                {
                    yield break;
                }

                if (!networkManager.IsListening)
                {
                    networkManager.StartClient();
                }

                yield return wait;
            }

            if (!networkManager.IsConnectedClient)
            {
                Debug.LogWarning(
                    "GameBootstrap: client couldn't reach the host after retrying; is the main editor playing (hosting)?");
            }
        }
    }
}
