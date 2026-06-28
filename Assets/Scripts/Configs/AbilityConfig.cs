using UnityEngine;

namespace Spellships.Configs
{
    /// <summary>
    /// Which behaviour an <see cref="AbilityConfig"/> drives. The server-side
    /// AbilityController switches on this to execute the slot; the HUD uses it only
    /// for display. New ability kinds are added here plus a case in the controller.
    /// </summary>
    public enum AbilityType
    {
        ArcingArtillery,
        SpeedBoost,
        Shield,
        RadialBurst
    }

    /// <summary>
    /// Tuning for one special ability, mirroring the <see cref="WeaponConfig"/>
    /// pattern (data-driven, Inspector-editable, no recompile to tune). A ship's
    /// loadout is an array of these on <see cref="ShipConfig"/>, so abilities can
    /// vary per ship and be swapped/upgraded later by pointing at a different asset.
    ///
    /// The fields are a superset across all <see cref="AbilityType"/>s; each type
    /// reads only the subset relevant to it (documented per header).
    /// </summary>
    [CreateAssetMenu(fileName = "AbilityConfig", menuName = "Spellships/Ability Config")]
    public class AbilityConfig : ScriptableObject
    {
        [Header("Identity")]
        public AbilityType type;

        [Tooltip("Short label shown on the HUD slot when no icon is set, e.g. \"1\".")]
        public string keyLabel;

        [Tooltip("HUD slot icon. When set, the HUD shows this instead of the key label; the cooldown " +
            "sweep darkens it and the countdown draws over it.")]
        public Texture2D icon;

        [Header("Timing")]
        [Tooltip("Seconds before the ability can be used again, measured from when its " +
            "active effect ends (or from cast for instant abilities).")]
        public float cooldown = 5f;

        [Tooltip("Seconds the active effect lasts before cooldown begins. 0 = instant " +
            "(no Active phase). Used by Speed Boost and Shield.")]
        public float activeDuration = 0f;

        [Header("Projectile (artillery + radial burst)")]
        [Tooltip("Prefab spawned per shot. Artillery -> an ArtilleryProjectile; " +
            "radial burst -> the straight Projectile prefab.")]
        public GameObject projectilePrefab;

        [Tooltip("Launch speed for straight projectiles (radial burst).")]
        public float projectileSpeed = 18f;

        [Tooltip("Seconds a straight projectile lives before despawning (radial burst).")]
        public float projectileLifetime = 0.4f;

        [Tooltip("Per-hit damage for straight projectiles (radial burst).")]
        public float damage = 8f;

        [Header("Arcing artillery")]
        [Tooltip("Number of shells lobbed per cast.")]
        public int shotCount = 3;

        [Tooltip("Delay between successive shells, in seconds.")]
        public float shotInterval = 0.5f;

        [Tooltip("Apex height of the arc above the muzzle.")]
        public float arcHeight = 14f;

        [Tooltip("Radius of the area-of-effect blast on impact.")]
        public float aoeRadius = 5f;

        [Tooltip("Damage dealt to every opposing combatant in the blast radius.")]
        public float aoeDamage = 40f;

        [Tooltip("Recoil kick per artillery shot: the angular impulse (deg/s) of a cosmetic stern-dip " +
            "pitch that springs back, to sell the shot. 0 = no kick. Shown on every peer.")]
        public float recoilImpulse = 0f;

        [Header("Radial burst")]
        [Tooltip("How many projectiles fan out around the ship.")]
        public int projectileCount = 30;

        [Tooltip("Upward launch angle (deg) for radial-burst pellets so they arc out and " +
            "splash into the sea instead of flying flat and vanishing. 0 = flat (legacy).")]
        public float radialLaunchPitch = 18f;

        [Header("Self buff")]
        [Tooltip("Speed multiplier while a Speed Boost is active (e.g. 2 = double).")]
        public float speedMultiplier = 2f;

        [Tooltip("Incoming-damage multiplier while a Shield is active (e.g. 0.5 = half).")]
        public float damageMultiplier = 0.5f;
    }
}
