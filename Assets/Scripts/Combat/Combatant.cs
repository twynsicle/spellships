using Unity.Netcode;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// How a combatant participates in the battle. Drives minimap blip styling and
    /// the outpost's per-team unit cap (which counts only <see cref="Unit"/>s).
    /// </summary>
    public enum CombatantKind
    {
        Ship,
        Unit,
        Structure
    }

    /// <summary>
    /// The single source of team identity for anything that can fight or be damaged
    /// — player ships, AD units, and outposts. Replaces the per-type team fields
    /// that used to live on <see cref="Enemies.Enemy"/> and the weapon/outpost, so
    /// one component answers "what side is this on?" for targeting, damage
    /// resolution (<see cref="DamageResolver"/>), and the minimap.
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
            CombatantRegistry.Register(this);
        }

        public override void OnNetworkDespawn()
        {
            CombatantRegistry.Unregister(this);
        }
    }
}
