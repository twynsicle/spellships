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

        /// <summary>Current health, written by the server and readable by all.</summary>
        public readonly NetworkVariable<float> Current = new NetworkVariable<float>();

        /// <summary>Raised on the server when health reaches zero, before despawn.</summary>
        public event Action<Health> OnDied;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                Current.Value = maxHealth;
            }
        }

        /// <summary>Server-only. Applies damage and despawns this object on death.</summary>
        public void TakeDamage(float amount)
        {
            if (!IsServer || HealthMath.IsDead(Current.Value))
            {
                return;
            }

            Current.Value = HealthMath.ApplyDamage(Current.Value, amount, maxHealth);

            if (HealthMath.IsDead(Current.Value))
            {
                OnDied?.Invoke(this);
                if (NetworkObject.IsSpawned)
                {
                    NetworkObject.Despawn();
                }
            }
        }
    }
}
