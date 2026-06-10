using Spellships.Combat;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Enemies
{
    /// <summary>
    /// A spawned enemy unit ("add"). Registers with the server-side
    /// <see cref="TargetRegistry"/> so ship weapons can target it, and tints its
    /// renderer by team (green = friendly, red = enemy). Stationary for now;
    /// seek/drift behaviour can be added here later.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class Enemy : NetworkBehaviour
    {
        [Tooltip("Material used when this unit is on the Friendly team.")]
        [SerializeField] private Material friendlyMaterial;

        [Tooltip("Material used when this unit is on the Enemy team.")]
        [SerializeField] private Material enemyMaterial;

        /// <summary>
        /// Set by the spawner before <c>Spawn()</c>; copied into <see cref="Team"/>
        /// in <see cref="OnNetworkSpawn"/>. Writing the NetworkVariable directly
        /// before spawn warns, so we stage the value in this plain field instead.
        /// </summary>
        [System.NonSerialized] public Team InitialTeam;

        /// <summary>This unit's side, written by the server on spawn.</summary>
        public readonly NetworkVariable<Team> Team = new NetworkVariable<Team>();

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                Team.Value = InitialTeam;
                TargetRegistry.Register(this);
            }

            ApplyTeamMaterial(Team.Value);
            Team.OnValueChanged += HandleTeamChanged;
        }

        public override void OnNetworkDespawn()
        {
            Team.OnValueChanged -= HandleTeamChanged;

            if (IsServer)
            {
                TargetRegistry.Unregister(this);
            }
        }

        private void HandleTeamChanged(Team previous, Team current)
        {
            ApplyTeamMaterial(current);
        }

        private void ApplyTeamMaterial(Team team)
        {
            Material material = team == Combat.Team.Friendly ? friendlyMaterial : enemyMaterial;
            if (material != null && TryGetComponent(out MeshRenderer meshRenderer))
            {
                meshRenderer.sharedMaterial = material;
            }
        }
    }
}
