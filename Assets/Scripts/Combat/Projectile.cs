using Unity.Netcode;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// A server-spawned projectile that flies in a straight line, damages the
    /// first opposing-team combatant it touches (ship, AD unit, or outpost), and
    /// despawns on hit or after its lifetime. All logic runs on the server; clients
    /// only see the replicated movement.
    ///
    /// Optionally (radial burst) it arcs under gravity and despawns when it descends to
    /// the water plane, so its pellets drop into the sea instead of vanishing in mid-air.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Projectile : NetworkBehaviour
    {
        private float damage;
        private float lifetime;
        private float age;
        private Team firedBy;
        private CombatantId attacker;
        private bool ignoreTurrets;
        private bool dropEnabled;
        private float splashY;
        private Rigidbody body;

        // What this shell hit (server-decided), read on every peer to play the matching effect.
        private readonly NetworkVariable<ImpactKind> impact = new NetworkVariable<ImpactKind>(ImpactKind.None);

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
        }

        /// <summary>Server-only. Sets the projectile in motion. Call after Spawn().</summary>
        /// <param name="passThroughTurrets">When true (creep fire) the shell sails through
        /// turrets without harming them — creeps can't attack towers.</param>
        /// <param name="useGravity">When true the shell arcs under gravity and despawns as it
        /// descends past <paramref name="splashPlaneY"/>, so the radial burst's pellets drop
        /// into the sea instead of flying flat and vanishing.</param>
        /// <param name="splashPlaneY">World Y the descending shell despawns at (the water
        /// surface). Only used when <paramref name="useGravity"/> is true.</param>
        public void Initialize(Vector3 direction, float speed, float damageAmount, float lifetimeSeconds, Team team, CombatantId firedByCombatant, bool passThroughTurrets = false, bool useGravity = false, float splashPlaneY = 0f)
        {
            damage = damageAmount;
            lifetime = lifetimeSeconds;
            firedBy = team;
            attacker = firedByCombatant;
            ignoreTurrets = passThroughTurrets;
            dropEnabled = useGravity;
            splashY = splashPlaneY;
            body.useGravity = useGravity;

            Vector3 dir = direction.sqrMagnitude > 1e-6f ? direction.normalized : transform.forward;
            body.linearVelocity = dir * speed;
            // Face the way we're travelling so transform.forward gives the impact direction
            // (used to fire wood splinters on along the shot) on every peer via the synced rotation.
            transform.rotation = Quaternion.LookRotation(dir);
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
                return;
            }

            // A gravity (radial-burst) pellet ends its arc in the sea: despawn as it descends
            // past the water plane. OnNetworkDespawn plays the splash on every peer.
            if (dropEnabled && body.linearVelocity.y < 0f && transform.position.y <= splashY && NetworkObject.IsSpawned)
            {
                impact.Value = ImpactKind.Water;
                NetworkObject.Despawn();
            }
        }

        public override void OnNetworkDespawn()
        {
            // Cosmetic, on every peer: play the effect for whatever the server decided this shell
            // hit — a water spurt, wood splinters, or nothing for a shell spent in the air. The
            // server sets impact just before despawning, so the host reads it synchronously here.
            ImpactVfxPool.Instance?.Play(impact.Value, transform.position, transform.forward);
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

            if (!DamageResolver.TryDamage(other, firedBy, damage, attacker))
            {
                return; // pass through allies and non-combatants
            }

            impact.Value = ImpactKind.Wood;
            if (NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn();
            }
        }
    }
}
