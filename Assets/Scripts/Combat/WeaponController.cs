using System;
using Spellships.Configs;
using Spellships.Match;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Auto-targeting weapon (Vampire-Survivors style): the player never aims.
    /// On the server, it repeatedly picks the nearest opposing-team combatant in
    /// range and fires a projectile at it on a fixed cooldown. The side it fights
    /// for comes from the ship's <see cref="Combatant"/>, so it shares one team
    /// identity with damage resolution and the minimap.
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public class WeaponController : NetworkBehaviour
    {
        [SerializeField] private WeaponConfig config;

        [Tooltip("Where projectiles spawn from. Falls back to this transform if unset.")]
        [SerializeField] private Transform muzzle;

        private Combatant combatant;
        private float cooldownRemaining;

        // Cached once so the per-frame target scan doesn't allocate a new closure
        // each call (the hostile filter captures this weapon's combatant).
        private Func<Combatant, Vector3> positionOf;
        private Func<Combatant, bool> isHostile;

        /// <summary>The full reload time this weapon resets to (for the HUD, slot 0).</summary>
        public float Cooldown => config != null ? config.fireCooldown : 0f;

        /// <summary>Raised on the server the moment a shot is fired, so the HUD's
        /// auto-attack slot can stamp its cooldown from the shot itself.</summary>
        public event Action OnFired;

        private void Awake()
        {
            combatant = GetComponent<Combatant>();
            positionOf = c => c.transform.position;
            // Opposing team, and — when this weapon can't hit towers (creeps) — never a turret.
            isHostile = c => c.Team.Value != combatant.Team.Value
                && (config == null || config.targetTurrets || c.Kind != CombatantKind.Turret);
        }

        public override void OnNetworkSpawn()
        {
            // Fail loud once if the prefab's weapon config is unassigned, instead
            // of throwing a NullReferenceException from the per-frame scan below.
            RequireReference.Missing(this, config);
        }

        private void Update()
        {
            if (!IsServer)
            {
                return;
            }

            cooldownRemaining -= Time.deltaTime;
            if (cooldownRemaining > 0f)
            {
                return;
            }

            Combatant target = FindTarget();
            if (target == null)
            {
                return;
            }

            FireAt(target);
            cooldownRemaining = config.fireCooldown;
            OnFired?.Invoke();
        }

        /// <summary>
        /// Server-side: is there a valid target (in range, opposing team, and not a
        /// turret when this weapon skips them) right now? A creep's route-follower halts
        /// while this is true, so "stop to fight" and "open fire" share one rule.
        /// </summary>
        public bool HasTargetInRange()
        {
            return config != null && FindTarget() != null;
        }

        private Combatant FindTarget()
        {
            return NearestTargetFinder.FindNearest(
                transform.position,
                MatchController.Combatants,
                config.range,
                positionOf,
                isHostile);
        }

        private void FireAt(Combatant target)
        {
            Vector3 origin = muzzle != null ? muzzle.position : transform.position;
            Vector3 direction = (target.transform.position - origin).normalized;

            GameObject projectile = Instantiate(config.projectilePrefab, origin, Quaternion.LookRotation(direction));
            projectile.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
            projectile.GetComponent<Projectile>().Initialize(
                direction, config.projectileSpeed, config.damage, config.projectileLifetime,
                combatant.Team.Value, combatant.CombatantId, !config.targetTurrets);
        }
    }
}
