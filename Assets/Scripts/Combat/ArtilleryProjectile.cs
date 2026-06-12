using Unity.Netcode;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// A server-spawned artillery shell that flies a gravity arc to a target point
    /// and detonates into an area-of-effect blast on impact — either when it touches
    /// an opposing-team combatant or when it descends back to the target ground
    /// level. All logic runs on the server; clients see the replicated arc.
    ///
    /// Pulse/burst projectiles reuse the straight <see cref="Projectile"/> instead;
    /// this type exists for the arc + blast that the straight projectile can't do.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ArtilleryProjectile : NetworkBehaviour
    {
        [Tooltip("Safety despawn if the shell never reaches the ground or a target.")]
        [SerializeField] private float maxLifetime = 8f;

        private Rigidbody body;
        private Team firedBy;
        private float aoeRadius;
        private float aoeDamage;
        private float groundY;
        private float age;
        private bool detonated;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
        }

        /// <summary>Server-only. Launches the shell on its arc. Call after Spawn().</summary>
        public void Initialize(Vector3 velocity, Team team, float blastRadius, float blastDamage, float groundLevel)
        {
            firedBy = team;
            aoeRadius = blastRadius;
            aoeDamage = blastDamage;
            groundY = groundLevel;
            body.useGravity = true;
            body.linearVelocity = velocity;
        }

        private void Update()
        {
            if (!IsServer || detonated)
            {
                return;
            }

            age += Time.deltaTime;
            if (age >= maxLifetime)
            {
                Detonate();
                return;
            }

            // Once descending, detonate as it reaches the aim plane.
            if (body.linearVelocity.y < 0f && transform.position.y <= groundY)
            {
                Detonate();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsServer || detonated)
            {
                return;
            }

            // Sail over allies; detonate on the first opposing combatant or scenery.
            Combatant combatant = other.GetComponentInParent<Combatant>();
            if (combatant != null && combatant.Team.Value == firedBy)
            {
                return;
            }

            Detonate();
        }

        private void Detonate()
        {
            detonated = true;
            DamageResolver.ApplyAreaDamage(transform.position, aoeRadius, firedBy, aoeDamage);

            if (NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn();
            }
        }
    }
}
