using UnityEngine;

namespace Spellships.Configs
{
    /// <summary>
    /// Tuning values for an auto-targeting weapon. The weapon fires at the
    /// nearest enemy within <see cref="range"/> every <see cref="fireCooldown"/> seconds.
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponConfig", menuName = "Spellships/Weapon Config")]
    public class WeaponConfig : ScriptableObject
    {
        [Header("Targeting")]
        [Tooltip("Maximum distance at which an enemy can be targeted.")]
        public float range = 12f;

        [Tooltip("Seconds between shots.")]
        public float fireCooldown = 1f;

        [Tooltip("Damage dealt by a single projectile.")]
        public float damage = 10f;

        [Tooltip("If false, this weapon never targets (or damages) turrets — creeps " +
            "ignore towers. Ships and turrets leave this on.")]
        public bool targetTurrets = true;

        [Header("Projectile")]
        [Tooltip("Projectile prefab spawned on fire (must have a NetworkObject).")]
        public GameObject projectilePrefab;

        [Tooltip("Projectile travel speed.")]
        public float projectileSpeed = 18f;

        [Tooltip("Seconds before an unspent projectile despawns itself.")]
        public float projectileLifetime = 3f;
    }
}
