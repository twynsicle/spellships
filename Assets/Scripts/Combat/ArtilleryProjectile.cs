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
        private CombatantId attacker;
        private float aoeRadius;
        private float aoeDamage;
        private float groundY;
        private float age;
        private bool detonated;

        // What this shell detonated on (server-decided), read on every peer for the right effect.
        private readonly NetworkVariable<ImpactKind> impact = new NetworkVariable<ImpactKind>(ImpactKind.None);

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
        }

        /// <summary>Server-only. Launches the shell on its arc. Call after Spawn().</summary>
        public void Initialize(Vector3 velocity, Team team, CombatantId firedByCombatant, float blastRadius, float blastDamage, float groundLevel)
        {
            firedBy = team;
            attacker = firedByCombatant;
            aoeRadius = blastRadius;
            aoeDamage = blastDamage;
            groundY = groundLevel;
            body.useGravity = true;
            body.linearVelocity = velocity;
        }

        public override void OnNetworkDespawn()
        {
            // Cosmetic, on every peer: a water plume when the shell ends on the sea, wood
            // splinters when it detonates on a hull. The server tags it just before despawn.
            ImpactVfxPool.Instance?.Play(impact.Value, transform.position, transform.forward);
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
                impact.Value = ImpactKind.Water;
                Detonate();
                return;
            }

            // Once descending, detonate as it reaches the aim plane (the water surface).
            if (body.linearVelocity.y < 0f && transform.position.y <= groundY)
            {
                impact.Value = ImpactKind.Water;
                Detonate();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsServer || detonated)
            {
                return;
            }

            // Only an enemy combatant ends the shell early; it sails through scenery (including
            // the seabed/terrain collider under the water) so the descend check lands it on the
            // water surface rather than detonating it underground out of sight.
            Combatant combatant = other.GetComponentInParent<Combatant>();
            if (combatant == null || combatant.Team.Value == firedBy)
            {
                return;
            }

            impact.Value = ImpactKind.Wood;
            Detonate();
        }

        private void Detonate()
        {
            detonated = true;
            DamageResolver.ApplyAreaDamage(transform.position, aoeRadius, firedBy, aoeDamage, attacker);

            if (NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn();
            }
        }
    }
}
