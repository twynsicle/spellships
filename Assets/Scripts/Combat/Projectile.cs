using Spellships.Enemies;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// A server-spawned projectile that flies in a straight line, damages the
    /// first enemy it touches, and despawns on hit or after its lifetime. All
    /// logic runs on the server; clients only see the replicated movement.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Projectile : NetworkBehaviour
    {
        private float damage;
        private float lifetime;
        private float age;
        private Team firedBy;
        private Rigidbody body;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
        }

        /// <summary>Server-only. Sets the projectile in motion. Call after Spawn().</summary>
        public void Initialize(Vector3 direction, float speed, float damageAmount, float lifetimeSeconds, Team team)
        {
            damage = damageAmount;
            lifetime = lifetimeSeconds;
            firedBy = team;
            body.linearVelocity = direction.normalized * speed;
        }

        private void Update()
        {
            if (!IsServer)
            {
                return;
            }

            age += Time.deltaTime;
            if (age >= lifetime && NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsServer)
            {
                return;
            }

            Enemy enemy = other.GetComponentInParent<Enemy>();
            if (enemy == null || enemy.Team.Value == firedBy)
            {
                return; // pass through allies
            }

            if (enemy.TryGetComponent(out Health health))
            {
                health.TakeDamage(damage);
            }

            if (NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn();
            }
        }
    }
}
