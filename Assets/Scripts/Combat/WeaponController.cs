using Spellships.Configs;
using Spellships.Enemies;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Auto-targeting weapon (Vampire-Survivors style): the player never aims.
    /// On the server, it repeatedly picks the nearest enemy in range and fires a
    /// projectile at it on a fixed cooldown.
    /// </summary>
    public class WeaponController : NetworkBehaviour
    {
        [SerializeField] private WeaponConfig config;

        [Tooltip("Side this weapon fights for; it only targets the opposing team.")]
        [SerializeField] private Team team = Team.Friendly;

        [Tooltip("Where projectiles spawn from. Falls back to this transform if unset.")]
        [SerializeField] private Transform muzzle;

        private float cooldownRemaining;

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

            Enemy target = NearestTargetFinder.FindNearest(
                transform.position,
                TargetRegistry.Enemies,
                config.range,
                enemy => enemy.transform.position,
                enemy => enemy.Team.Value != team);

            if (target == null)
            {
                return;
            }

            FireAt(target);
            cooldownRemaining = config.fireCooldown;
        }

        private void FireAt(Enemy target)
        {
            Vector3 origin = muzzle != null ? muzzle.position : transform.position;
            Vector3 direction = (target.transform.position - origin).normalized;

            GameObject projectile = Instantiate(config.projectilePrefab, origin, Quaternion.LookRotation(direction));
            projectile.GetComponent<NetworkObject>().Spawn();
            projectile.GetComponent<Projectile>().Initialize(
                direction, config.projectileSpeed, config.damage, config.projectileLifetime, team);
        }
    }
}
