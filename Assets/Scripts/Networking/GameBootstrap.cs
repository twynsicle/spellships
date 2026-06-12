using Unity.Netcode;
using UnityEngine;

namespace Spellships.Networking
{
    /// <summary>
    /// Starts networking automatically when the scene loads, so solo testing
    /// needs no lobby: press Play and you are immediately hosting a session in
    /// which your ship spawns.
    ///
    /// Host mode runs the server and a local client in one process, so a single
    /// player behaves like single-player while still exercising the networked
    /// code paths.
    ///
    /// TODO(mppm): for Multiplayer Play Mode testing, branch here on the current
    /// player's tags so the main editor hosts and tagged virtual players join as
    /// clients. Added once compilation can be validated against the MPPM API.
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

            networkManager.StartHost();
        }
    }
}
