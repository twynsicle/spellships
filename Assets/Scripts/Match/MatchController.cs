using System;
using System.Collections.Generic;
using Spellships.Combat;
using Spellships.Configs;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Match
{
    /// <summary>
    /// Server-authoritative match lifecycle and the session-scoped owner of the live-combatant
    /// registry. It is a scene-placed NetworkObject reached through a static <see cref="Instance"/>:
    /// combatants spawn from prefabs and so can't serialize a scene reference to it, the same reason
    /// <see cref="World.ChannelFieldAuthority"/> uses a static instance. The registry lives here so
    /// its lifetime is the match's — a fresh match starts with a fresh registry, with no static
    /// mutable list to carry destroyed combatants into the next play session.
    ///
    /// The match runs while both bases (the outposts) stand; when one falls (via the existing
    /// <see cref="Health.OnDied"/>) the other team wins, the phase replicates to every peer for the
    /// HUD, and after a delay the server auto-restarts: it revives the bases, clears the creeps, and
    /// returns to <see cref="MatchPhase.InProgress"/>.
    /// </summary>
    public sealed class MatchController : NetworkBehaviour
    {
        [SerializeField] private MatchConfig config;

        public static MatchController Instance { get; private set; }

        /// <summary>Live combatants for the current match. Owned by this instance, not static.</summary>
        public CombatantRegistry Registry { get; } = new CombatantRegistry();

        /// <summary>
        /// Live combatants for the current match, or an empty list when no match is active. A
        /// read-only convenience over <see cref="Instance"/>.<see cref="Registry"/> for the
        /// per-frame readers (weapon targeting, the minimap, the spawn cap).
        /// </summary>
        public static IReadOnlyList<Combatant> Combatants =>
            Instance != null ? Instance.Registry.Combatants : Array.Empty<Combatant>();

        private readonly NetworkVariable<MatchPhase> phase =
            new NetworkVariable<MatchPhase>(MatchPhase.WaitingForPlayers);
        private readonly NetworkVariable<Team> winner = new NetworkVariable<Team>();

        /// <summary>Replicated match phase, readable on every peer.</summary>
        public MatchPhase Phase => phase.Value;

        /// <summary>Replicated winning team; only meaningful while <see cref="Phase"/> is Ended.</summary>
        public Team Winner => winner.Value;

        /// <summary>Raised on every peer whenever the replicated phase changes (drives the HUD banner).</summary>
        public event Action PhaseChanged;

        private readonly List<Health> trackedBases = new List<Health>();
        private readonly List<Combatant> despawnScratch = new List<Combatant>();
        private float restartCountdown;

        // Static Instance survives "Enter Play Mode" when domain reload is disabled, so clear it
        // as each play session starts (see ChannelFieldAuthority for the same pattern).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            Instance = null;
        }

        private void Awake()
        {
            // Set before any combatant spawns so Combatant.OnNetworkSpawn can register with us; a
            // scene object's Awake runs at scene load, ahead of every networked spawn.
            Instance = this;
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

            // Track bases regardless of spawn order: catch any already registered, then keep
            // watching for stragglers (in-scene NetworkObjects spawn in an unspecified order).
            IReadOnlyList<Combatant> existing = Registry.Combatants;
            for (int i = 0; i < existing.Count; i++)
            {
                TryTrackBase(existing[i]);
            }

            Registry.Registered += TryTrackBase;
            Registry.Unregistered += UntrackBase;

            BeginMatch();
        }

        public override void OnNetworkDespawn()
        {
            phase.OnValueChanged -= HandlePhaseReplicated;

            if (!IsServer)
            {
                return;
            }

            Registry.Registered -= TryTrackBase;
            Registry.Unregistered -= UntrackBase;
            for (int i = 0; i < trackedBases.Count; i++)
            {
                if (trackedBases[i] != null)
                {
                    trackedBases[i].OnDied -= HandleBaseDied;
                }
            }

            trackedBases.Clear();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!IsServer || phase.Value != MatchPhase.Ended)
            {
                return;
            }

            restartCountdown -= Time.deltaTime;
            if (restartCountdown <= 0f)
            {
                Restart();
            }
        }

        private void HandlePhaseReplicated(MatchPhase previous, MatchPhase current)
        {
            PhaseChanged?.Invoke();
        }

        private void BeginMatch()
        {
            winner.Value = default;
            phase.Value = MatchPhase.InProgress;
        }

        private void TryTrackBase(Combatant combatant)
        {
            if (combatant == null || combatant.Kind != CombatantKind.Structure || combatant.Health == null
                || trackedBases.Contains(combatant.Health))
            {
                return;
            }

            combatant.Health.OnDied += HandleBaseDied;
            trackedBases.Add(combatant.Health);
        }

        private void UntrackBase(Combatant combatant)
        {
            if (combatant != null && combatant.Health != null && trackedBases.Remove(combatant.Health))
            {
                combatant.Health.OnDied -= HandleBaseDied;
            }
        }

        private void HandleBaseDied(Health baseHealth)
        {
            if (phase.Value != MatchPhase.InProgress)
            {
                return;
            }

            Combatant fallen = baseHealth.GetComponent<Combatant>();
            winner.Value = MatchRules.WinnerWhenBaseFalls(fallen != null ? fallen.Team.Value : Team.Friendly);
            phase.Value = MatchPhase.Ended;
            restartCountdown = config.restartDelay;
        }

        private void Restart()
        {
            DespawnCreeps();
            for (int i = 0; i < trackedBases.Count; i++)
            {
                if (trackedBases[i] != null)
                {
                    trackedBases[i].ResetToFull();
                }
            }

            ResetShipHealth();
            BeginMatch();
        }

        // Snapshot first: despawning a creep unregisters it mid-call, so iterating the live
        // registry while despawning would skip entries.
        private void DespawnCreeps()
        {
            despawnScratch.Clear();
            IReadOnlyList<Combatant> combatants = Registry.Combatants;
            for (int i = 0; i < combatants.Count; i++)
            {
                Combatant combatant = combatants[i];
                if (combatant != null && combatant.Kind == CombatantKind.Unit)
                {
                    despawnScratch.Add(combatant);
                }
            }

            for (int i = 0; i < despawnScratch.Count; i++)
            {
                NetworkObject networkObject = despawnScratch[i].GetComponent<NetworkObject>();
                if (networkObject != null && networkObject.IsSpawned)
                {
                    networkObject.Despawn();
                }
            }

            despawnScratch.Clear();
        }

        private void ResetShipHealth()
        {
            IReadOnlyList<Combatant> combatants = Registry.Combatants;
            for (int i = 0; i < combatants.Count; i++)
            {
                Combatant combatant = combatants[i];
                if (combatant != null && combatant.Kind == CombatantKind.Ship && combatant.Health != null)
                {
                    combatant.Health.ResetToFull();
                }
            }
        }
    }
}
