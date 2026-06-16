using System;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Networked health. The server owns the value and is the only side that may
    /// apply damage; everyone reads the synchronized <see cref="Current"/> value.
    /// </summary>
    public class Health : NetworkBehaviour
    {
        [Tooltip("Maximum (and starting) health.")]
        [SerializeField] private float maxHealth = 100f;

        [Tooltip("If false, this object survives reaching zero health — it still raises OnDied " +
            "but isn't despawned, so the match can revive it on rematch. Bases set this false.")]
        [SerializeField] private bool despawnOnDeath = true;

        /// <summary>Current health, written by the server and readable by all.</summary>
        public readonly NetworkVariable<float> Current = new NetworkVariable<float>();

        /// <summary>Raised on the server when health reaches zero, before despawn.</summary>
        public event Action<Health> OnDied;

        // Server-only incoming-damage multiplier (1 = normal). The shield ability
        // sets this below 1 while active; see AbilityController.
        private float damageMultiplier = 1f;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                Current.Value = maxHealth;
            }
        }

        /// <summary>
        /// Server-only. Scales incoming damage (e.g. 0.5 while shielded). The single
        /// place mitigation is applied, so every damage source benefits without
        /// re-implementing the rule.
        /// </summary>
        public void SetDamageMultiplier(float value)
        {
            if (IsServer)
            {
                damageMultiplier = Mathf.Max(0f, value);
            }
        }

        /// <summary>Server-only. Applies damage and despawns this object on death.</summary>
        public void TakeDamage(float amount)
        {
            if (!IsServer || HealthMath.IsDead(Current.Value))
            {
                return;
            }

            float mitigated = ShieldMath.Reduce(amount, damageMultiplier);
            Current.Value = HealthMath.ApplyDamage(Current.Value, mitigated, maxHealth);

            if (HealthMath.IsDead(Current.Value))
            {
                OnDied?.Invoke(this);
                if (despawnOnDeath && NetworkObject.IsSpawned)
                {
                    NetworkObject.Despawn();
                }
            }
        }

        /// <summary>Server-only. Restores full health (used to revive a base for a rematch).</summary>
        public void ResetToFull()
        {
            if (IsServer)
            {
                Current.Value = maxHealth;
            }
        }
    }
}
