using Unity.Netcode;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// A server-spawned projectile that flies in a straight line, damages the
    /// first opposing-team combatant it touches (ship, AD unit, or outpost), and
    /// despawns on hit or after its lifetime. All logic runs on the server; clients
    /// only see the replicated movement.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Projectile : NetworkBehaviour
    {
        private float damage;
        private float lifetime;
        private float age;
        private Team firedBy;
        private bool ignoreTurrets;
        private Rigidbody body;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
        }

        /// <summary>Server-only. Sets the projectile in motion. Call after Spawn().</summary>
        /// <param name="passThroughTurrets">When true (creep fire) the shell sails through
        /// turrets without harming them — creeps can't attack towers.</param>
        public void Initialize(Vector3 direction, float speed, float damageAmount, float lifetimeSeconds, Team team, bool passThroughTurrets = false)
        {
            damage = damageAmount;
            lifetime = lifetimeSeconds;
            firedBy = team;
            ignoreTurrets = passThroughTurrets;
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

            if (ignoreTurrets)
            {
                Combatant hit = other.GetComponentInParent<Combatant>();
                if (hit != null && hit.Kind == CombatantKind.Turret)
                {
                    return; // creep shells sail through towers, leaving them unharmed
                }
            }

            if (!DamageResolver.TryDamage(other, firedBy, damage))
            {
                return; // pass through allies and non-combatants
            }

            if (NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn();
            }
        }
    }
}
