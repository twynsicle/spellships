using Spellships.Match;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// How a combatant participates in the battle. Drives minimap blip styling, the
    /// outpost's per-team unit cap (which counts only <see cref="Unit"/>s), and target
    /// selection — creeps deliberately skip <see cref="Turret"/>s, so a tower is its own
    /// kind, distinct from the outpost <see cref="Structure"/>. Append-only: the values
    /// are serialized by index on prefabs/scene objects.
    /// </summary>
    public enum CombatantKind
    {
        Ship,
        Unit,
        Structure,
        Turret
    }

    /// <summary>
    /// The single source of team identity for anything that can fight or be damaged
    /// — player ships, AD units, and outposts. One component answers "what side is
    /// this on?" for targeting, damage resolution (<see cref="DamageResolver"/>), and
    /// the minimap, so those systems can never disagree about a combatant's side.
    ///
    /// Requires a <see cref="Health"/> alongside it so damage has somewhere to land.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class Combatant : NetworkBehaviour
    {
        [Tooltip("Side this combatant fights for. For scene-placed objects (outposts) " +
            "set it here; runtime spawners set it via InitialTeam before Spawn(). " +
            "Defaults to Friendly (the first enum value).")]
        [SerializeField] private Team initialTeam;

        [Tooltip("What kind of combatant this is; drives minimap styling and the " +
            "outpost unit cap.")]
        [SerializeField] private CombatantKind kind = CombatantKind.Unit;

        /// <summary>This combatant's side, written by the server on spawn.</summary>
        public readonly NetworkVariable<Team> Team = new NetworkVariable<Team>();

        /// <summary>What kind of combatant this is (ship/unit/structure).</summary>
        public CombatantKind Kind => kind;

        /// <summary>The health this combatant's damage lands on (cached in Awake).</summary>
        public Health Health { get; private set; }

        /// <summary>
        /// Side to use on spawn. Runtime spawners set this before <c>Spawn()</c>;
        /// scene-placed objects just keep their serialized value. Writing the
        /// NetworkVariable directly before spawn warns, so the value is staged here.
        /// </summary>
        public Team InitialTeam
        {
            get => initialTeam;
            set => initialTeam = value;
        }

        private void Awake()
        {
            Health = GetComponent<Health>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                Team.Value = initialTeam;
            }

            // Register on every peer: the server scans this for targeting, each
            // client scans it for the minimap.
            MatchController.Instance?.Registry.Register(this);
        }

        public override void OnNetworkDespawn()
        {
            MatchController.Instance?.Registry.Unregister(this);
        }
    }
}
