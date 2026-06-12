using Spellships.Combat;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Enemies
{
    /// <summary>
    /// A spawned enemy unit ("add"). Team identity and target registration now live
    /// on the required <see cref="Combatant"/>; this component is purely
    /// presentation — it tints its renderer by the combatant's team (green =
    /// friendly, red = enemy). Stationary for now; seek/drift behaviour can be
    /// added here later.
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public class Enemy : NetworkBehaviour
    {
        [Tooltip("Material used when this unit is on the Friendly team.")]
        [SerializeField] private Material friendlyMaterial;

        [Tooltip("Material used when this unit is on the Enemy team.")]
        [SerializeField] private Material enemyMaterial;

        private Combatant combatant;

        private void Awake()
        {
            combatant = GetComponent<Combatant>();
        }

        public override void OnNetworkSpawn()
        {
            ApplyTeamMaterial(combatant.Team.Value);
            combatant.Team.OnValueChanged += HandleTeamChanged;
        }

        public override void OnNetworkDespawn()
        {
            combatant.Team.OnValueChanged -= HandleTeamChanged;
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
