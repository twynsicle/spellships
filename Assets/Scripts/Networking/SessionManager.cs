using System;
using System.Collections.Generic;
using Spellships.Combat;
using Spellships.Configs;
using Spellships.Session;
using Spellships.Ship;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Spellships.Networking
{
    /// <summary>
    /// Persistent, server-authoritative owner of the session. It survives the networked scene loads
    /// that move everyone through the Lobby → Game → Results loop, so the cross-scene state — the
    /// lobby <see cref="Roster"/> and the match <see cref="Scores"/> — live here rather than on the
    /// per-scene <see cref="Spellships.Match.MatchController"/>. Reached through a static
    /// <see cref="Instance"/> like the other scene-spawned singletons, because objects in the loaded
    /// scenes can't serialize a reference to a DontDestroyOnLoad object.
    ///
    /// Authored once in the Bootstrap scene. Only the server mutates the roster and drives scene
    /// transitions; the replicated <see cref="Phase"/> and <see cref="Roster"/> let every peer's UI
    /// follow along. Players ask to change their own seat via the Request*Rpc methods; the server
    /// validates them (notably resolving per-team colour uniqueness).
    /// </summary>
    public sealed class SessionManager : NetworkBehaviour
    {
        [SerializeField] private SessionConfig config;

        [Tooltip("Ship prefab the server spawns for every seat (real players and AI fill).")]
        [SerializeField] private GameObject shipPrefab;

        public static SessionManager Instance { get; private set; }

        private readonly NetworkVariable<SessionPhase> phase =
            new NetworkVariable<SessionPhase>(SessionPhase.Lobby);

        private readonly NetworkList<PlayerSlot> roster = new NetworkList<PlayerSlot>();

        // The match scoreboard: one row per ship (real player or AI fill) plus a creeps and a towers
        // row per team, so every kill and ship death is attributed. Re-seeded on each Game load.
        private readonly NetworkList<ScoreEntry> scores = new NetworkList<ScoreEntry>();

        // The seat plan for the current match (server-only), kept so a dead ship respawns into its seat.
        private readonly List<Seat> currentSeats = new List<Seat>();

        // The team that won the match just played; read by the Results screen (the per-Game
        // MatchController is already gone by the time Results loads).
        private readonly NetworkVariable<Team> matchWinner = new NetworkVariable<Team>();

        // Reused by the colour-resolution helpers so an RPC doesn't allocate a list each call.
        private readonly List<int> takenScratch = new List<int>();

        // Guards against firing a second LoadScene before the current one finishes (NGO rejects
        // overlapping scene events). Cleared on the server when the load completes.
        private bool loading;

        // The content scene (Lobby/Game/Results) currently loaded additively over Bootstrap; it is
        // unloaded once the next one finishes loading. Bootstrap (NetworkManager + Session) is never
        // unloaded, so a scene transition can't tear down the persistent objects — a LoadSceneMode.
        // Single transition does, intermittently, even for DontDestroyOnLoad NetworkObjects.
        private string currentContentScene;

        /// <summary>Replicated session phase, readable on every peer.</summary>
        public SessionPhase Phase => phase.Value;

        /// <summary>The lobby roster — one entry per real player (AI fill seats are computed at match start, not stored here).</summary>
        public NetworkList<PlayerSlot> Roster => roster;

        /// <summary>The match scoreboard (players/creeps/towers destroyed): a row per real player plus per-team creeps/towers.</summary>
        public NetworkList<ScoreEntry> Scores => scores;

        /// <summary>The team that won the match just played, for the Results screen.</summary>
        public Team MatchWinner => matchWinner.Value;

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
            // One session persists for the whole app run; DontDestroyOnLoad keeps it (and its
            // NetworkObject) alive regardless of which content scene is loaded. Drop a stray
            // duplicate (e.g. a reloaded scene that mistakenly carried one).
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
            NetworkManager.OnClientConnectedCallback += HandleClientConnected;
            NetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;

            // Seat anyone already connected — notably the host's own client, which may connect
            // before this in-scene object spawns.
            foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
            {
                AddSlotForClient(clientId);
            }
        }

        public override void OnNetworkDespawn()
        {
            phase.OnValueChanged -= HandlePhaseReplicated;

            if (!IsServer)
            {
                return;
            }

            if (NetworkManager != null)
            {
                if (NetworkManager.SceneManager != null)
                {
                    NetworkManager.SceneManager.OnLoadEventCompleted -= HandleLoadEventCompleted;
                }

                NetworkManager.OnClientConnectedCallback -= HandleClientConnected;
                NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }

        public override void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            base.OnDestroy();
        }

        // --- Scene flow (server) ---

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

            // Additive, not Single: Bootstrap (and the persistent NetworkManager + Session) stays
            // loaded; the previous content scene is unloaded once this one is up (see below).
            SceneEventProgressStatus status =
                NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (status != SceneEventProgressStatus.Started)
            {
                loading = false;
                Debug.LogError($"SessionManager: LoadScene('{sceneName}') failed: {status}.");
            }
        }

        private void HandleLoadEventCompleted(
            string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            // Make the freshly loaded content scene active so spawns and lighting default to it.
            Scene loaded = SceneManager.GetSceneByName(sceneName);
            if (loaded.IsValid())
            {
                SceneManager.SetActiveScene(loaded);
            }

            // Drop the previous content scene now that the new one is up. This despawns its
            // NetworkObjects — which is exactly what makes each Game load a fresh match.
            if (!string.IsNullOrEmpty(currentContentScene) && currentContentScene != sceneName)
            {
                Scene previous = SceneManager.GetSceneByName(currentContentScene);
                if (previous.IsValid() && previous.isLoaded)
                {
                    NetworkManager.SceneManager.UnloadScene(previous);
                }
            }

            currentContentScene = sceneName;
            loading = false;

            // With the Game scene active and its in-scene objects (spawn markers, Match) up, fill the
            // match from the roster: one ship per seat, empty seats filled with inert AI.
            if (sceneName == config.gameScene)
            {
                SpawnRosterShips();
            }
        }

        private void HandlePhaseReplicated(SessionPhase previous, SessionPhase current)
        {
            PhaseChanged?.Invoke();
        }

        // --- Match spawning (server) ---

        private void SpawnRosterShips()
        {
            if (shipPrefab == null)
            {
                Debug.LogError("SessionManager: no ship prefab assigned; cannot spawn the match.");
                return;
            }

            List<RosterEntry> realPlayers = new List<RosterEntry>(roster.Count);
            for (int i = 0; i < roster.Count; i++)
            {
                PlayerSlot slot = roster[i];
                realPlayers.Add(new RosterEntry(slot.Team, slot.ColorIndex, slot.ClientId));
            }

            List<Seat> seats = SeatPlanner.Plan(realPlayers, config.playersPerTeam);

            // Keep the plan so a dead ship can be respawned into its exact seat (team + colour + slot).
            currentSeats.Clear();
            currentSeats.AddRange(seats);

            ResetScores(seats);
            ShipSpawnService.SpawnSeats(shipPrefab, seats);
        }

        // --- Scoring (server) ---

        // Fresh, zeroed scoreboard for a new match: a row per ship seat (real player or AI fill) plus a
        // creeps and a towers row for each team, so every kill and ship death has a row to land in.
        private void ResetScores(IReadOnlyList<Seat> seats)
        {
            scores.Clear();
            for (int i = 0; i < seats.Count; i++)
            {
                Seat seat = seats[i];
                scores.Add(new ScoreEntry
                {
                    Actor = seat.IsAI ? ScoreActor.AiShip : ScoreActor.Player,
                    ClientId = seat.ClientId,
                    Team = seat.Team,
                    ColorIndex = seat.ColorIndex,
                });
            }

            AddTeamActorRow(Team.Friendly, ScoreActor.Creeps);
            AddTeamActorRow(Team.Friendly, ScoreActor.Towers);
            AddTeamActorRow(Team.Enemy, ScoreActor.Creeps);
            AddTeamActorRow(Team.Enemy, ScoreActor.Towers);
        }

        private void AddTeamActorRow(Team team, ScoreActor actor)
        {
            scores.Add(new ScoreEntry { Actor = actor, Team = team });
        }

        /// <summary>
        /// Server: credit a kill to whoever dealt it — a player's own row, or their team's creeps/towers
        /// row. Inert AI ships pass an invalid <see cref="CombatantId"/> and credit nobody; a fallen base
        /// scores nothing (it's the win, not a tallied kill).
        /// </summary>
        public void CreditKill(CombatantId killer, CombatantKind victimKind)
        {
            if (!IsServer || !killer.IsValid)
            {
                return;
            }

            KillCategory category = ScoreTally.Categorize(victimKind);
            if (category == KillCategory.None)
            {
                return;
            }

            int index = FindScoreRow(killer);
            if (index < 0)
            {
                return;
            }

            ScoreEntry entry = scores[index];
            PlayerScore updated = new PlayerScore(entry.Players, entry.Creeps, entry.Towers).Add(category);
            entry.Players = updated.Players;
            entry.Creeps = updated.Creeps;
            entry.Towers = updated.Towers;
            scores[index] = entry;
        }

        // The scoreboard row a killer's kills count toward: a player's own row, or their team's
        // creeps/towers aggregate row. Returns -1 if no row matches (e.g. a kill by an unseated client).
        private int FindScoreRow(CombatantId killer)
        {
            for (int i = 0; i < scores.Count; i++)
            {
                ScoreEntry entry = scores[i];
                switch (killer.Kind)
                {
                    case AttackerKind.Player:
                        if (entry.Actor == ScoreActor.Player && entry.ClientId == killer.ClientId)
                        {
                            return i;
                        }
                        break;
                    case AttackerKind.Creep:
                        if (entry.Actor == ScoreActor.Creeps && entry.Team == killer.Team)
                        {
                            return i;
                        }
                        break;
                    case AttackerKind.Tower:
                        if (entry.Actor == ScoreActor.Towers && entry.Team == killer.Team)
                        {
                            return i;
                        }
                        break;
                }
            }

            return -1;
        }

        /// <summary>Server: record that a ship died, incrementing its scoreboard row's death count.</summary>
        public void CreditShipDeath(Team team, bool isAi, ulong clientId, int colorIndex)
        {
            if (!IsServer)
            {
                return;
            }

            for (int i = 0; i < scores.Count; i++)
            {
                ScoreEntry entry = scores[i];
                bool match = isAi
                    ? entry.Actor == ScoreActor.AiShip && entry.Team == team && entry.ColorIndex == colorIndex
                    : entry.Actor == ScoreActor.Player && entry.ClientId == clientId;
                if (match)
                {
                    entry.Deaths++;
                    scores[i] = entry;
                    return;
                }
            }
        }

        /// <summary>
        /// Server: respawn the ship for a seat (team + colour) at its team's spawn point. Called by the
        /// match controller after the respawn delay; reuses the stored seat plan for the spawn slot.
        /// </summary>
        public void RespawnSeat(Team team, int colorIndex)
        {
            if (!IsServer || shipPrefab == null)
            {
                return;
            }

            // A seat's index within its team is its dense spawn slot (matches ShipSpawnService).
            int slot = 0;
            for (int i = 0; i < currentSeats.Count; i++)
            {
                Seat seat = currentSeats[i];
                if (seat.Team != team)
                {
                    continue;
                }

                if (seat.ColorIndex == colorIndex)
                {
                    ShipSpawnService.SpawnSeat(shipPrefab, seat, slot);
                    return;
                }

                slot++;
            }
        }

        /// <summary>Server: the per-Game match controller calls this when a match ends, to show Results.</summary>
        public void OnMatchEnded(Team winner)
        {
            if (!IsServer)
            {
                return;
            }

            matchWinner.Value = winner;
            LoadResults();
        }

        // --- Roster (server) ---

        private void HandleClientConnected(ulong clientId) => AddSlotForClient(clientId);

        private void HandleClientDisconnected(ulong clientId) => RemoveSlotForClient(clientId);

        private void AddSlotForClient(ulong clientId)
        {
            if (FindSlotIndex(clientId) >= 0)
            {
                return;
            }

            Team team = RosterMath.SmallerTeam(CountTeam(Team.Friendly), CountTeam(Team.Enemy));
            if (!RosterMath.TeamHasRoom(CountTeam(team), TeamColors.PaletteSize))
            {
                team = Opposite(team);
            }

            int color = FreeColorOnTeam(team, clientId);
            if (color < 0)
            {
                // Both teams are full — more players than the lobby's two-team capacity. Beyond the
                // supported 3v3 envelope; seat them with a duplicate colour so they still appear, but
                // make the overflow loud rather than silent.
                Debug.LogWarning(
                    $"SessionManager: both teams full; seating client {clientId} beyond the "
                    + $"{TeamColors.PaletteSize}-per-team cap.");
                color = 0;
            }

            roster.Add(new PlayerSlot
            {
                ClientId = clientId,
                DisplayName = config.defaultName,
                Team = team,
                ColorIndex = color,
                IsReady = false,
                IsAI = false,
            });
        }

        private void RemoveSlotForClient(ulong clientId)
        {
            int index = FindSlotIndex(clientId);
            if (index >= 0)
            {
                roster.RemoveAt(index);
            }
        }

        // --- Per-player change requests (server-validated) ---

        [Rpc(SendTo.Server)]
        public void RequestNameRpc(FixedString32Bytes name, RpcParams rpcParams = default)
        {
            int index = FindSlotIndex(rpcParams.Receive.SenderClientId);
            if (index < 0)
            {
                return;
            }

            // Reject a blank name so a player can never end up nameless; they keep their current one.
            string clean = PlayerName.Sanitize(name.ToString());
            if (string.IsNullOrEmpty(clean))
            {
                return;
            }

            PlayerSlot slot = roster[index];
            slot.DisplayName = clean;
            roster[index] = slot;
        }

        [Rpc(SendTo.Server)]
        public void RequestTeamRpc(Team team, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            int index = FindSlotIndex(sender);
            if (index < 0)
            {
                return;
            }

            PlayerSlot slot = roster[index];
            if (slot.Team == team)
            {
                return;
            }

            // A team seats at most one player per palette colour; don't let a join overflow it. This
            // is also what overrides a persisted team choice when that team is already full — the
            // player keeps the seat they were auto-assigned on connect.
            if (!RosterMath.TeamHasRoom(CountTeam(team), TeamColors.PaletteSize))
            {
                return;
            }

            slot.Team = team;
            // Re-resolve colour against the destination team so the move never collides.
            slot.ColorIndex = ResolveColorOnTeam(slot.ColorIndex, team, sender);
            roster[index] = slot;
        }

        [Rpc(SendTo.Server)]
        public void RequestColorRpc(int colorIndex, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            int index = FindSlotIndex(sender);
            if (index < 0)
            {
                return;
            }

            PlayerSlot slot = roster[index];
            slot.ColorIndex = ResolveColorOnTeam(colorIndex, slot.Team, sender);
            roster[index] = slot;
        }

        [Rpc(SendTo.Server)]
        public void RequestReadyRpc(bool ready, RpcParams rpcParams = default)
        {
            int index = FindSlotIndex(rpcParams.Receive.SenderClientId);
            if (index < 0)
            {
                return;
            }

            PlayerSlot slot = roster[index];
            slot.IsReady = ready;
            roster[index] = slot;
        }

        [Rpc(SendTo.Server)]
        public void StartGameRpc(RpcParams rpcParams = default)
        {
            // Host only, and only from the lobby.
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId
                || phase.Value != SessionPhase.Lobby)
            {
                return;
            }

            LoadGame();
        }

        [Rpc(SendTo.Server)]
        public void RequestReplayRpc(RpcParams rpcParams = default)
        {
            // Host only, and only from the Results screen → back to the lobby (roster kept).
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId
                || phase.Value != SessionPhase.Results)
            {
                return;
            }

            LoadLobby();
        }

        // --- Roster helpers (server) ---

        private int FindSlotIndex(ulong clientId)
        {
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i].ClientId == clientId)
                {
                    return i;
                }
            }

            return -1;
        }

        private int CountTeam(Team team)
        {
            int count = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i].Team == team)
                {
                    count++;
                }
            }

            return count;
        }

        private int FreeColorOnTeam(Team team, ulong exceptClientId)
        {
            CollectTakenColors(team, exceptClientId);
            return ColorAssignment.FirstFreeColor(takenScratch, TeamColors.PaletteSize);
        }

        private int ResolveColorOnTeam(int requested, Team team, ulong exceptClientId)
        {
            CollectTakenColors(team, exceptClientId);
            return ColorAssignment.ResolveUniqueColor(requested, takenScratch, TeamColors.PaletteSize);
        }

        private void CollectTakenColors(Team team, ulong exceptClientId)
        {
            takenScratch.Clear();
            for (int i = 0; i < roster.Count; i++)
            {
                PlayerSlot slot = roster[i];
                if (slot.Team == team && slot.ClientId != exceptClientId)
                {
                    takenScratch.Add(slot.ColorIndex);
                }
            }
        }

        private static Team Opposite(Team team) => team == Team.Friendly ? Team.Enemy : Team.Friendly;
    }
}
