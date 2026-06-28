using System;
using Spellships.Configs;
using Spellships.Match;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Auto-targeting weapon (Vampire-Survivors style): the player never aims.
    /// The side it fights for comes from the ship's <see cref="Combatant"/>, so it shares one
    /// team identity with damage resolution and the minimap.
    ///
    /// Two modes, chosen by whether <see cref="mounts"/> is populated:
    /// <list type="bullet">
    /// <item>Broadside (player ship): each <see cref="CannonMount"/> tracks the nearest enemy
    /// inside its own firing arc and fires independently on its own cooldown, so a flank of guns
    /// opens up only when the hull is turned to bear. Turrets traverse on every peer for show; the
    /// server alone fires.</item>
    /// <item>Single muzzle (creeps, turrets): the legacy behaviour — one shot at the nearest enemy
    /// in range every cooldown, from <see cref="muzzle"/>.</item>
    /// </list>
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public class WeaponController : NetworkBehaviour
    {
        [SerializeField] private WeaponConfig config;

        [Tooltip("Where projectiles spawn from in single-muzzle mode. Falls back to this transform if unset.")]
        [SerializeField] private Transform muzzle;

        [Tooltip("Broadside cannons. When any are assigned the weapon runs in broadside mode and " +
            "ignores the single muzzle above; leave empty for the legacy single-shot weapon.")]
        [SerializeField] private CannonMount[] mounts;

        [Tooltip("Cap (seconds) on how long a cannon traverses onto a moving target before it fires " +
            "anyway. Keeps guns from chasing a never-quite-aligned target forever.")]
        [SerializeField] private float maxTrackTime = 0.5f;

        [Tooltip("A cannon may fire once its aim error drops within this many degrees (or the track " +
            "cap elapses). The shot itself is aimed at the target; this only gates the swing delay.")]
        [SerializeField] private float aimToleranceDeg = 6f;

        private Combatant combatant;
        private float cooldownRemaining;

        // Per-mount firing state (broadside mode, server only).
        private float[] mountCooldown;
        private float[] mountTrack;

        // Cached so the per-frame target scan doesn't allocate a new closure each call.
        private Func<Combatant, Vector3> positionOf;
        private Func<Combatant, bool> isHostile;
        private Func<Combatant, bool> isHostileInArc;
        // The mount the arc filter is currently scanning for (set just before each scan so the
        // cached delegate above stays allocation-free).
        private CannonMount arcMount;

        /// <summary>The full reload time this weapon resets to (for the HUD, slot 0).</summary>
        public float Cooldown => config != null ? config.fireCooldown : 0f;

        /// <summary>Raised on the server the moment a shot is fired, so the HUD's
        /// auto-attack slot can stamp its cooldown from the shot itself.</summary>
        public event Action OnFired;

        private bool Broadside => mounts != null && mounts.Length > 0;

        private void Awake()
        {
            combatant = GetComponent<Combatant>();
            positionOf = c => c.transform.position;
            // Opposing team, and — when this weapon can't hit towers (creeps) — never a turret.
            isHostile = c => c.Team.Value != combatant.Team.Value
                && (config == null || config.targetTurrets || c.Kind != CombatantKind.Turret);
            isHostileInArc = c => isHostile(c) && arcMount != null && arcMount.InArc(c.transform.position);
        }

        public override void OnNetworkSpawn()
        {
            // Fail loud once if the prefab's weapon config is unassigned, instead
            // of throwing a NullReferenceException from the per-frame scan below.
            if (RequireReference.Missing(this, config))
            {
                return;
            }

            if (Broadside)
            {
                mountCooldown = new float[mounts.Length];
                mountTrack = new float[mounts.Length];
                foreach (CannonMount mount in mounts)
                {
                    if (mount != null)
                    {
                        mount.SnapToRest();
                    }
                }
            }
        }

        private void Update()
        {
            if (config == null)
            {
                return;
            }

            if (Broadside)
            {
                UpdateBroadside(Time.deltaTime, IsServer);
                return;
            }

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

            Vector3 origin = muzzle != null ? muzzle.position : transform.position;
            FireShot(origin, target.transform.position - origin);
            cooldownRemaining = config.fireCooldown;
            OnFired?.Invoke();
        }

        // Each mount tracks the nearest enemy in its arc on every peer (so turrets swing for
        // remote players); the server additionally runs the per-mount cooldown and fires.
        private void UpdateBroadside(float dt, bool server)
        {
            for (int i = 0; i < mounts.Length; i++)
            {
                CannonMount mount = mounts[i];
                if (mount == null)
                {
                    continue;
                }

                Combatant target = FindTargetInArc(mount);
                if (target != null)
                {
                    float aimError = mount.TrackToward(target.transform.position, dt);
                    if (server)
                    {
                        mountCooldown[i] -= dt;
                        mountTrack[i] += dt;
                        bool aimed = aimError <= aimToleranceDeg || mountTrack[i] >= maxTrackTime;
                        if (mountCooldown[i] <= 0f && aimed)
                        {
                            // Fire down the barrel (the lever direction), so the shot and flash leave
                            // the visible muzzle rather than snapping onto a perfectly-aimed vector.
                            Vector3 origin = mount.MuzzlePosition;
                            FireShot(origin, mount.MuzzleDirection);
                            mountCooldown[i] = config.fireCooldown;
                            mountTrack[i] = 0f;
                            OnFired?.Invoke();
                        }
                    }
                }
                else
                {
                    mount.ReturnToRest(dt);
                    if (server)
                    {
                        mountCooldown[i] -= dt;
                        mountTrack[i] = 0f;
                    }
                }
            }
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

        private Combatant FindTargetInArc(CannonMount mount)
        {
            arcMount = mount;
            return NearestTargetFinder.FindNearest(
                mount.MuzzlePosition,
                MatchController.Combatants,
                config.range,
                positionOf,
                isHostileInArc);
        }

        private void FireShot(Vector3 origin, Vector3 direction)
        {
            Vector3 dir = direction.sqrMagnitude > 1e-6f ? direction.normalized : transform.forward;

            GameObject projectile = Instantiate(config.projectilePrefab, origin, Quaternion.LookRotation(dir));
            projectile.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
            projectile.GetComponent<Projectile>().Initialize(
                dir, config.projectileSpeed, config.damage, config.projectileLifetime,
                combatant.Team.Value, combatant.CombatantId, !config.targetTurrets);

            PlayMuzzleFlashRpc(origin, dir, 1f);
        }

        // Cosmetic, on every peer: the smoke/flash/sparks at the barrel as a shot leaves. A per-shot
        // RPC is fine here — broadside fire is a few shots a second, not a 30-pellet burst.
        [Rpc(SendTo.Everyone)]
        private void PlayMuzzleFlashRpc(Vector3 position, Vector3 direction, float scale)
        {
            ImpactVfxPool.Instance?.PlayMuzzle(position, direction, scale);
        }
    }
}
