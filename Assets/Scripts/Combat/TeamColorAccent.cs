using Unity.Netcode;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Tints a combatant's team-accent surfaces (a boat's sail, a building's roof or flags) green
    /// for Friendly / red for Enemy via a per-material-slot <see cref="MaterialPropertyBlock"/>, so
    /// the rest of the model keeps its own colours. Accent slots are matched by material-name
    /// substring (<see cref="accentMaterials"/>); an empty list tints the whole model. Driven by the
    /// replicated <see cref="Combatant.Team"/>, so it reacts on every peer.
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public sealed class TeamColorAccent : NetworkBehaviour
    {
        [Tooltip("Accent colour for the Friendly team (replaces the slot's flat colour / tints its texture).")]
        [SerializeField] private Color friendlyTint = TeamPalette.Friendly;

        [Tooltip("Accent colour for the Enemy team.")]
        [SerializeField] private Color enemyTint = TeamPalette.Enemy;

        [Tooltip("Material-name substrings to tint (e.g. 'Sail', 'Main'). Empty = tint the whole model.")]
        [SerializeField] private string[] accentMaterials;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private Combatant combatant;
        private Renderer[] renderers;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            combatant = GetComponent<Combatant>();
            renderers = GetComponentsInChildren<Renderer>(true);
            block = new MaterialPropertyBlock();
        }

        public override void OnNetworkSpawn()
        {
            Apply(combatant.Team.Value);
            combatant.Team.OnValueChanged += HandleTeamChanged;
        }

        public override void OnNetworkDespawn()
        {
            combatant.Team.OnValueChanged -= HandleTeamChanged;
        }

        private void HandleTeamChanged(Team previous, Team current)
        {
            Apply(current);
        }

        private void Apply(Team team)
        {
            block.SetColor(BaseColor, team == Team.Friendly ? friendlyTint : enemyTint);
            foreach (Renderer renderer in renderers)
            {
                Material[] mats = renderer.sharedMaterials;
                for (int slot = 0; slot < mats.Length; slot++)
                {
                    if (IsAccent(mats[slot]))
                    {
                        renderer.SetPropertyBlock(block, slot);
                    }
                }
            }
        }

        private bool IsAccent(Material material)
        {
            if (accentMaterials == null || accentMaterials.Length == 0)
            {
                return true;
            }

            if (material == null)
            {
                return false;
            }

            foreach (string accent in accentMaterials)
            {
                if (!string.IsNullOrEmpty(accent) && material.name.Contains(accent))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
