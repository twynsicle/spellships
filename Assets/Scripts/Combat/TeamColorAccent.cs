using Spellships.Session;
using Spellships.Ship;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Tints a combatant's team-accent surfaces (a boat's sail, a building's roof or flags) via a
    /// per-material-slot <see cref="MaterialPropertyBlock"/>, so the rest of the model keeps its own
    /// colours. Accent slots are matched by material-name substring (<see cref="accentMaterials"/>); an
    /// empty list tints the whole model. A ship carries a <see cref="ShipAgent"/>, so it wears its
    /// per-player palette colour (unique within the team); everything else (creeps, turrets, outposts)
    /// wears the flat team tint. Driven by the replicated <see cref="Combatant.Team"/> — and, for ships,
    /// the replicated colour index — so it reacts on every peer.
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public sealed class TeamColorAccent : NetworkBehaviour
    {
        [Tooltip("Accent colour for the Friendly team. Used by non-ship combatants; ships use their per-player colour.")]
        [SerializeField] private Color friendlyTint = TeamPalette.Friendly;

        [Tooltip("Accent colour for the Enemy team. Used by non-ship combatants.")]
        [SerializeField] private Color enemyTint = TeamPalette.Enemy;

        [Tooltip("Material-name substrings to tint (e.g. 'Sail', 'Main'). Empty = tint the whole model.")]
        [SerializeField] private string[] accentMaterials;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private Combatant combatant;

        // Optional: present on ships (drives the per-player colour), absent on creeps/turrets/outposts.
        private ShipAgent shipAgent;
        private Renderer[] renderers;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            combatant = GetComponent<Combatant>();
            shipAgent = GetComponent<ShipAgent>();
            renderers = GetComponentsInChildren<Renderer>(true);
            block = new MaterialPropertyBlock();
        }

        public override void OnNetworkSpawn()
        {
            ApplyCurrent();
            combatant.Team.OnValueChanged += HandleTeamChanged;
            if (shipAgent != null)
            {
                shipAgent.ColorIndexVar.OnValueChanged += HandleColorChanged;
            }
        }

        public override void OnNetworkDespawn()
        {
            combatant.Team.OnValueChanged -= HandleTeamChanged;
            if (shipAgent != null)
            {
                shipAgent.ColorIndexVar.OnValueChanged -= HandleColorChanged;
            }
        }

        private void HandleTeamChanged(Team previous, Team current) => ApplyCurrent();

        private void HandleColorChanged(int previous, int current) => ApplyCurrent();

        private void ApplyCurrent()
        {
            Color tint = shipAgent != null
                ? TeamColors.ColorFor(combatant.Team.Value, shipAgent.ColorIndex)
                : (combatant.Team.Value == Team.Friendly ? friendlyTint : enemyTint);

            block.SetColor(BaseColor, tint);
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
