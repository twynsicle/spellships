using Spellships.Combat;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Per-ship identity the lobby/spawner assigns: the player's <see cref="ColorIndex"/> (for the
    /// ship's tint) and whether this is an inert AI fill seat. The server stages both before
    /// <c>Spawn()</c>; they then replicate so every peer agrees. An AI ship is made inert here — its
    /// server-driven weapon and abilities are switched off. Movement and the camera need no undoing:
    /// <see cref="ShipMovementController"/> only drives a ship that is locally owned and not AI (the
    /// host "owns" server-spawned AI ships, so ownership alone isn't enough to tell them apart).
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public class ShipAgent : NetworkBehaviour
    {
        private readonly NetworkVariable<bool> isAi = new NetworkVariable<bool>();
        private readonly NetworkVariable<int> colorIndex = new NetworkVariable<int>();

        // Staged on the server before Spawn(); copied into the NetworkVariables on spawn.
        private bool initialIsAi;
        private int initialColorIndex;

        /// <summary>
        /// Whether this is an inert AI ship. Reads the staged value on the server (valid from before
        /// Spawn, regardless of component spawn order) and the replicated value elsewhere (applied
        /// before OnNetworkSpawn), so it's safe to consult from any component's OnNetworkSpawn.
        /// </summary>
        public bool IsAi => IsServer ? initialIsAi : isAi.Value;

        /// <summary>This ship's colour index within its team palette (used for tinting).</summary>
        public int ColorIndex => IsServer ? initialColorIndex : colorIndex.Value;

        /// <summary>The replicated colour, for components that want to react to it changing.</summary>
        public NetworkVariable<int> ColorIndexVar => colorIndex;

        /// <summary>Server: stage the seat's colour and AI flag before <c>Spawn()</c>.</summary>
        public void StageInitial(int color, bool ai)
        {
            initialColorIndex = color;
            initialIsAi = ai;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                isAi.Value = initialIsAi;
                colorIndex.Value = initialColorIndex;
                // Credit this ship's kills to its owning player (with its team for the scoreboard);
                // an AI seat scores nobody.
                Combatant combatant = GetComponent<Combatant>();
                combatant.CombatantId = initialIsAi
                    ? CombatantId.None
                    : CombatantId.Player(OwnerClientId, combatant.InitialTeam);
            }

            if (!IsAi)
            {
                return;
            }

            // AI does nothing: silence the server-driven auto-attack, abilities, and the channel
            // pushback. Their per-frame logic lives in Update/FixedUpdate, which never run once
            // disabled, so the order this runs relative to those components' OnNetworkSpawn is moot.
            // (Movement and the camera need no undoing — ShipMovementController only drives a ship that
            // is locally owned and not AI.)
            WeaponController weapon = GetComponent<WeaponController>();
            if (weapon != null)
            {
                weapon.enabled = false;
            }

            AbilityController abilities = GetComponent<AbilityController>();
            if (abilities != null)
            {
                abilities.enabled = false;
            }

            ChannelPushback pushback = GetComponent<ChannelPushback>();
            if (pushback != null)
            {
                pushback.enabled = false;
            }
        }
    }
}
