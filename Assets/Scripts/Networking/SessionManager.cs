using System;
using System.Collections.Generic;
using Spellships.Configs;
using Spellships.Session;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Spellships.Networking
{
    /// <summary>
    /// Persistent, server-authoritative owner of the session. It survives the networked scene
    /// loads that move everyone through the Lobby → Game → Results loop, so the cross-scene state
    /// (later: the player roster and match scores) lives here rather than on the per-scene
    /// <see cref="Spellships.Match.MatchController"/>. Reached through a static <see cref="Instance"/>
    /// like the other scene-spawned singletons, because objects in the loaded scenes can't
    /// serialize a reference to a DontDestroyOnLoad object.
    ///
    /// Authored once in the Bootstrap scene. Only the server drives transitions; the replicated
    /// <see cref="Phase"/> lets every peer's UI follow along.
    /// </summary>
    public sealed class SessionManager : NetworkBehaviour
    {
        [SerializeField] private SessionConfig config;

        public static SessionManager Instance { get; private set; }

        private readonly NetworkVariable<SessionPhase> phase =
            new NetworkVariable<SessionPhase>(SessionPhase.Lobby);

        // Guards against firing a second LoadScene before the current one finishes (NGO rejects
        // overlapping scene events). Cleared on the server when the load completes.
        private bool loading;

        /// <summary>Replicated session phase, readable on every peer.</summary>
        public SessionPhase Phase => phase.Value;

        /// <summary>Raised on every peer whenever the replicated phase changes.</summary>
        public event Action PhaseChanged;

        // Static Instance survives "Enter Play Mode" when domain reload is disabled; clear it as
        // each play session starts (see MatchController / ChannelFieldAuthority for the pattern).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            Instance = null;
        }

        private void Awake()
        {
            // One session persists across every scene load. Move it to DontDestroyOnLoad before
            // networking starts so a LoadSceneMode.Single load can't unload it with the Bootstrap
            // scene. Drop a stray duplicate (e.g. a reloaded scene that mistakenly carried one).
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public override void OnNetworkSpawn()
        {
            phase.OnValueChanged += HandlePhaseReplicated;

            if (!IsServer)
            {
                return;
            }

            if (RequireReference.Missing(this, config))
            {
                return;
            }

            NetworkManager.SceneManager.OnLoadEventCompleted += HandleLoadEventCompleted;
        }

        public override void OnNetworkDespawn()
        {
            phase.OnValueChanged -= HandlePhaseReplicated;

            if (IsServer && NetworkManager != null && NetworkManager.SceneManager != null)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= HandleLoadEventCompleted;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>Server: load the lobby — both the initial entry from Bootstrap and Replay from Results.</summary>
        public void LoadLobby() => Load(SessionPhase.Lobby, config.lobbyScene);

        /// <summary>Server: start a match by loading a fresh Game scene.</summary>
        public void LoadGame() => Load(SessionPhase.InGame, config.gameScene);

        /// <summary>Server: show the post-match results.</summary>
        public void LoadResults() => Load(SessionPhase.Results, config.resultsScene);

        private void Load(SessionPhase next, string sceneName)
        {
            if (!IsServer || loading)
            {
                return;
            }

            loading = true;
            phase.Value = next;

            SceneEventProgressStatus status =
                NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
            {
                loading = false;
                Debug.LogError($"SessionManager: LoadScene('{sceneName}') failed: {status}.");
            }
        }

        private void HandleLoadEventCompleted(
            string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            loading = false;
        }

        private void HandlePhaseReplicated(SessionPhase previous, SessionPhase current)
        {
            PhaseChanged?.Invoke();
        }
    }
}
