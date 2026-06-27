using System;
using System.Collections.Generic;
using Spellships.Combat;
using Spellships.Configs;
using Spellships.Networking;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Match
{
    /// <summary>
    /// Server-authoritative match lifecycle and the session-scoped owner of the live-combatant
    /// registry. A scene-placed NetworkObject reached through a static <see cref="Instance"/>:
    /// combatants spawn from prefabs and so can't serialize a scene reference to it, the same reason
    /// <see cref="World.ChannelFieldAuthority"/> uses a static instance. The registry lives here so its
    /// lifetime is the match's — a fresh match (a fresh Game scene) starts with a fresh registry.
    ///
    /// The match runs while both bases (the outposts) stand. Every combatant death is reported to the
    /// <see cref="SessionManager"/> score table, attributed to the killing player. When a base falls the
    /// other team wins, the phase replicates to every peer for the HUD banner, and after
    /// <see cref="MatchConfig.restartDelay"/> the server hands off to the session to load the Results
    /// screen. There is no in-place restart — a rematch is a fresh Game scene load.
    /// </summary>
    public sealed class MatchController : NetworkBehaviour
    {
        [SerializeField] private MatchConfig config;

        public static MatchController Instance { get; private set; }

        /// <summary>Live combatants for the current match. Owned by this instance, not static.</summary>
        public CombatantRegistry Registry { get; } = new CombatantRegistry();

        /// <summary>
        /// Live combatants for the current match, or an empty list when no match is active. A
        /// read-only convenience over <see cref="Instance"/>.<see cref="Registry"/> for the per-frame
        /// readers (weapon targeting, the minimap, the spawn cap).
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

        // Every combatant whose OnDied we're subscribed to, so we can attribute its kill (and end the
        // match when a base falls). Kept so we can unsubscribe cleanly on despawn.
        private readonly List<Health> tracked = new List<Health>();

        // Seconds the end banner lingers before the server loads Results; guarded so we hand off once.
        private float endCountdown;
        private bool resultsRequested;

        // Static Instance survives "Enter Play Mode" when domain reload is disabled, so clear it as each
        // play session starts (see ChannelFieldAuthority for the same pattern).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            Instance = null;
        }

        private void Awake()
        {
            // Set before any combatant spawns so Combatant.OnNetworkSpawn can register with us; a scene
            // object's Awake runs at scene load, ahead of every networked spawn.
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

            // Track deaths regardless of spawn order: catch any already registered, then keep watching
            // for stragglers (in-scene NetworkObjects spawn in an unspecified order).
            IReadOnlyList<Combatant> existing = Registry.Combatants;
            for (int i = 0; i < existing.Count; i++)
            {
                TrackCombatant(existing[i]);
            }

            Registry.Registered += TrackCombatant;
            Registry.Unregistered += UntrackCombatant;

            BeginMatch();
        }

        public override void OnNetworkDespawn()
        {
            phase.OnValueChanged -= HandlePhaseReplicated;

            if (!IsServer)
            {
                return;
            }

            Registry.Registered -= TrackCombatant;
            Registry.Unregistered -= UntrackCombatant;
            for (int i = 0; i < tracked.Count; i++)
            {
                if (tracked[i] != null)
                {
                    tracked[i].OnDied -= HandleDeath;
                }
            }

            tracked.Clear();
        }

        public override void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            base.OnDestroy();
        }

        private void Update()
        {
            if (!IsServer || phase.Value != MatchPhase.Ended || resultsRequested)
            {
                return;
            }

            endCountdown -= Time.deltaTime;
            if (endCountdown <= 0f)
            {
                resultsRequested = true;
                SessionManager.Instance?.OnMatchEnded(winner.Value);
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

        private void TrackCombatant(Combatant combatant)
        {
            if (combatant == null || combatant.Health == null || tracked.Contains(combatant.Health))
            {
                return;
            }

            combatant.Health.OnDied += HandleDeath;
            tracked.Add(combatant.Health);
        }

        private void UntrackCombatant(Combatant combatant)
        {
            if (combatant != null && combatant.Health != null && tracked.Remove(combatant.Health))
            {
                combatant.Health.OnDied -= HandleDeath;
            }
        }

        // Every death while the match runs: credit the killer's score, and end the match if a base fell.
        private void HandleDeath(Health health, CombatantId killer)
        {
            if (phase.Value != MatchPhase.InProgress)
            {
                return;
            }

            Combatant victim = health.GetComponent<Combatant>();
            if (victim == null)
            {
                return;
            }

            SessionManager.Instance?.CreditKill(killer, victim.Kind);

            if (victim.Kind == CombatantKind.Structure)
            {
                winner.Value = MatchRules.WinnerWhenBaseFalls(victim.Team.Value);
                phase.Value = MatchPhase.Ended;
                endCountdown = config.restartDelay;
                resultsRequested = false;
            }
        }
    }
}
