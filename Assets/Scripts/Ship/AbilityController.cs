using System.Collections.Generic;
using Spellships.Combat;
using Spellships.Configs;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spellships.Ship
{
    /// <summary>
    /// Server-authoritative special abilities on keys 1-4 (slot 0 is the auto-attack
    /// weapon, mirrored here so the HUD reads one source). The owning client reads
    /// the keys, resolves the crosshair to a ground aim point, and asks the server
    /// to cast; the server validates the slot's cooldown/phase and executes. Per-slot
    /// timers are replicated so the HUD can draw cooldown and active-effect sweeps.
    ///
    /// Behaviours are data-driven via <see cref="AbilityConfig"/> and dispatched with
    /// a single switch, so abilities can vary per ship and be upgraded by swapping
    /// the config assets on <see cref="ShipConfig.abilities"/> — no code change.
    ///
    /// Input note: keys are read directly from <see cref="Keyboard"/> (the new Input
    /// System) rather than through generated input actions, so the loadout needs no
    /// changes to the input asset.
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    [RequireComponent(typeof(Health))]
    public class AbilityController : NetworkBehaviour
    {
        /// <summary>Slot 0 = auto-attack, slots 1-4 = abilities.</summary>
        public const int SlotCount = 5;

        [SerializeField] private ShipConfig config;

        [Tooltip("Where ability projectiles spawn from. Falls back to this transform.")]
        [SerializeField] private Transform muzzle;

        [Tooltip("Cap on how far ahead a ground-aimed ability can target, so a " +
            "near-horizon crosshair doesn't lob shells to absurd distances.")]
        [SerializeField] private float maxAimRange = 120f;

        // Replicated per-slot timer state (server writes, owner reads for the HUD).
        private readonly NetworkList<AbilityTimer> slots = new NetworkList<AbilityTimer>();

        // The horizontal direction of the last artillery cast (server writes, every peer reads), so the
        // rear gun can swing to face the target while it fires instead of lobbing over its shoulder.
        private readonly NetworkVariable<Vector3> artilleryAim = new NetworkVariable<Vector3>(Vector3.forward);

        /// <summary>World-space horizontal heading the rear artillery gun should point while firing.</summary>
        public Vector3 ArtilleryAimDirection => artilleryAim.Value;

        // The artillery flash is the broadside one scaled up — a bigger gun, a bigger plume.
        private const float ArtilleryMuzzleScale = 3.5f;

        private Combatant combatant;
        private WeaponController weapon;
        private Health health;
        private BobOnWater bob;
        private AbilityConfig[] abilities;

        // Slot index (1-4) whose ability is a Speed Boost, or -1 if the loadout has none.
        private int speedSlot = -1;

        // Server-side queue of artillery shells still waiting on their stagger delay.
        private readonly List<PendingShot> pendingShots = new List<PendingShot>();

        private struct PendingShot
        {
            public double Time;
            public Vector3 Aim;
            public AbilityConfig Config;
        }

        public override void OnNetworkSpawn()
        {
            combatant = GetComponent<Combatant>();
            weapon = GetComponent<WeaponController>();
            health = GetComponent<Health>();
            bob = GetComponentInChildren<BobOnWater>();

            if (RequireReference.Missing(this, config))
            {
                return;
            }

            abilities = config.abilities;
            speedSlot = FindSpeedSlot(abilities);

            if (IsServer)
            {
                for (int i = 0; i < SlotCount; i++)
                {
                    slots.Add(AbilityTimer.Ready());
                }

                if (weapon != null)
                {
                    weapon.OnFired += HandleWeaponFired;
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            if (weapon != null)
            {
                weapon.OnFired -= HandleWeaponFired;
            }
        }

        private void Update()
        {
            if (IsOwner)
            {
                HandleInput();
            }

            if (!IsServer || slots.Count != SlotCount)
            {
                return;
            }

            double now = NetworkManager.ServerTime.Time;
            TickAutoAttackSlot(now);
            for (int slot = 1; slot < SlotCount; slot++)
            {
                TickAbilitySlot(slot, now);
            }

            ProcessPendingArtillery(now);
        }

        // --- HUD accessors (read on the owner client) ---

        /// <summary>True once the replicated slot timers are available to read.</summary>
        public bool TimersReady => slots.Count == SlotCount;

        public AbilityTimer GetTimer(int slot) => slots[slot];

        public AbilityConfig GetConfig(int slot)
        {
            if (slot <= 0 || abilities == null || slot - 1 >= abilities.Length)
            {
                return null; // slot 0 (auto-attack) and empty slots have no config
            }

            return abilities[slot - 1];
        }

        /// <summary>
        /// Speed multiplier the owner's movement applies, derived from the Speed Boost
        /// slot's replicated Active phase. The boost is decided on the server but
        /// applied in the owner's physics step, so it must flow through replicated
        /// state like this rather than a server-only field.
        /// </summary>
        public float CurrentSpeedMultiplier
        {
            get
            {
                if (speedSlot < 1 || slots.Count != SlotCount)
                {
                    return 1f;
                }

                AbilityConfig cfg = abilities[speedSlot - 1];
                if (cfg == null)
                {
                    return 1f;
                }

                return slots[speedSlot].Phase == AbilityPhase.Active ? cfg.speedMultiplier : 1f;
            }
        }

        // --- Owner input ---

        private void HandleInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.digit1Key.wasPressedThisFrame) TryCast(1);
            if (keyboard.digit2Key.wasPressedThisFrame) TryCast(2);
            if (keyboard.digit3Key.wasPressedThisFrame) TryCast(3);
            if (keyboard.digit4Key.wasPressedThisFrame) TryCast(4);
        }

        private void TryCast(int slot)
        {
            // Client-side gate to avoid spamming the server when visibly on cooldown;
            // the server still re-validates authoritatively.
            if (slots.Count == SlotCount && !slots[slot].IsReady)
            {
                return;
            }

            AbilityConfig cfg = abilities != null && slot - 1 < abilities.Length ? abilities[slot - 1] : null;
            bool hasGroundAim = ResolveAim(out Vector3 aim);

            // Ground-targeted abilities (the arcing artillery) only fire when the
            // crosshair is actually on the water — aiming at the sky does nothing,
            // and no cooldown is spent, so the player can just re-aim and retry.
            if (cfg != null && RequiresGroundAim(cfg.type) && !hasGroundAim)
            {
                return;
            }

            RequestAbilityRpc(slot, aim);
        }

        private static bool RequiresGroundAim(AbilityType type)
        {
            return type == AbilityType.ArcingArtillery;
        }

        // Returns true when the crosshair meets the water plane, clamping very long
        // (near-horizon) shots to maxAimRange. Otherwise outputs a forward fallback
        // and returns false (the aim is above the water).
        private bool ResolveAim(out Vector3 point)
        {
            Camera camera = Camera.main;
            if (camera != null && AimResolver.ScreenCenterToGround(camera, out point))
            {
                Vector3 origin = new Vector3(transform.position.x, point.y, transform.position.z);
                Vector3 offset = point - origin;
                if (offset.magnitude > maxAimRange)
                {
                    point = origin + offset.normalized * maxAimRange;
                }

                return true;
            }

            point = transform.position + transform.forward * 12f;
            return false;
        }

        // --- Server execution ---

        [Rpc(SendTo.Server)]
        private void RequestAbilityRpc(int slot, Vector3 aimPoint)
        {
            if (slot < 1 || slot >= SlotCount || abilities == null || slot - 1 >= abilities.Length)
            {
                return;
            }

            AbilityConfig cfg = abilities[slot - 1];
            if (cfg == null)
            {
                return;
            }

            AbilityTimer timer = slots[slot];
            if (timer.Phase != AbilityPhase.Ready)
            {
                return; // server-authoritative cooldown gate
            }

            double now = NetworkManager.ServerTime.Time;
            Execute(cfg, aimPoint, now);
            slots[slot] = timer.Begin(now, cfg.activeDuration, cfg.cooldown);
        }

        private void Execute(AbilityConfig cfg, Vector3 aimPoint, double now)
        {
            switch (cfg.type)
            {
                case AbilityType.ArcingArtillery:
                    // Point the rear gun at the target for the duration of the volley.
                    Vector3 aimDir = aimPoint - transform.position;
                    aimDir.y = 0f;
                    if (aimDir.sqrMagnitude > 1e-4f)
                    {
                        artilleryAim.Value = aimDir.normalized;
                    }

                    for (int i = 0; i < cfg.shotCount; i++)
                    {
                        pendingShots.Add(new PendingShot
                        {
                            Time = now + i * cfg.shotInterval,
                            Aim = aimPoint,
                            Config = cfg
                        });
                    }
                    break;

                case AbilityType.SpeedBoost:
                    // No spawn; movement reads CurrentSpeedMultiplier from the Active phase.
                    break;

                case AbilityType.Shield:
                    // The Active phase owns the mitigation; TickAbilitySlot clears it
                    // when that phase ends. A shield with no active duration has no
                    // Active phase to clear it, so applying it would shield forever.
                    if (cfg.activeDuration > 0f)
                    {
                        health.SetDamageMultiplier(cfg.damageMultiplier);
                    }
                    break;

                case AbilityType.RadialBurst:
                    FireRadialBurst(cfg);
                    break;
            }
        }

        // The auto-attack slot mirrors the weapon's reload as HUD slot 0. The weapon
        // raises OnFired the instant it shoots, so the Cooling phase is stamped from
        // the shot itself rather than inferred from the remaining-cooldown readout.
        private void HandleWeaponFired()
        {
            if (slots.Count != SlotCount || weapon == null)
            {
                return;
            }

            // A broadside fires several guns within one reload window; restamp only when the pip
            // has recharged, so slot 0 shows one representative gun's cadence instead of snapping
            // back to full on every shot (and we avoid a NetworkList write per gun). For a
            // single-muzzle weapon the slot is already Ready when it fires, so this is a no-op.
            if (slots[0].Phase == AbilityPhase.Cooling)
            {
                return;
            }

            double now = NetworkManager.ServerTime.Time;
            slots[0] = new AbilityTimer
            {
                Phase = AbilityPhase.Cooling,
                PhaseEnd = now + weapon.Cooldown,
                Total = weapon.Cooldown
            };
        }

        private void TickAutoAttackSlot(double now)
        {
            AbilityTimer timer = slots[0];
            if (timer.Phase == AbilityPhase.Cooling && now >= timer.PhaseEnd)
            {
                slots[0] = AbilityTimer.Ready();
            }
        }

        private void TickAbilitySlot(int slot, double now)
        {
            AbilityConfig cfg = slot - 1 < abilities.Length ? abilities[slot - 1] : null;
            if (cfg == null)
            {
                return;
            }

            AbilityTimer timer = slots[slot];
            if (timer.Advance(now, cfg.cooldown, out AbilityTimer next))
            {
                // Active phase just ended — drop the shield's mitigation.
                if (timer.Phase == AbilityPhase.Active && cfg.type == AbilityType.Shield)
                {
                    health.SetDamageMultiplier(1f);
                }

                slots[slot] = next;
            }
        }

        private void ProcessPendingArtillery(double now)
        {
            for (int i = pendingShots.Count - 1; i >= 0; i--)
            {
                if (pendingShots[i].Time <= now)
                {
                    FireArtilleryShot(pendingShots[i].Config, pendingShots[i].Aim);
                    pendingShots.RemoveAt(i);
                }
            }
        }

        private void FireArtilleryShot(AbilityConfig cfg, Vector3 aimPoint)
        {
            if (cfg.projectilePrefab == null)
            {
                return;
            }

            Vector3 origin = muzzle != null ? muzzle.position : transform.position;
            Vector3 velocity = ArcMath.LaunchVelocity(origin, aimPoint, cfg.arcHeight, Physics.gravity.magnitude);

            GameObject shell = Instantiate(cfg.projectilePrefab, origin, Quaternion.identity);
            shell.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
            shell.GetComponent<ArtilleryProjectile>().Initialize(
                velocity, combatant.Team.Value, combatant.CombatantId, cfg.aoeRadius, cfg.aoeDamage, aimPoint.y);

            // A big flash up the barrel, and a stern kick on the owner to sell the recoil.
            PlayMuzzleFlashRpc(origin, velocity.normalized, ArtilleryMuzzleScale);
            if (cfg.recoilImpulse > 0f)
            {
                ApplyRecoilRpc(cfg.recoilImpulse);
            }
        }

        [Rpc(SendTo.Everyone)]
        private void PlayMuzzleFlashRpc(Vector3 position, Vector3 direction, float scale)
        {
            ImpactVfxPool.Instance?.PlayMuzzle(position, direction, scale);
        }

        // Cosmetic recoil kick on every peer (the offset lives on the un-networked Visual, so a
        // server-only or owner-only kick wouldn't be seen elsewhere).
        [Rpc(SendTo.Everyone)]
        private void ApplyRecoilRpc(float pitchImpulse)
        {
            bob?.AddRecoilKick(pitchImpulse);
        }

        private void FireRadialBurst(AbilityConfig cfg)
        {
            if (cfg.projectilePrefab == null || cfg.projectileCount <= 0)
            {
                return;
            }

            Vector3 origin = muzzle != null ? muzzle.position : transform.position;
            float step = 360f / cfg.projectileCount;
            float pitchRad = cfg.radialLaunchPitch * Mathf.Deg2Rad;

            for (int i = 0; i < cfg.projectileCount; i++)
            {
                Vector3 flat = Quaternion.AngleAxis(step * i, Vector3.up) * transform.forward;
                flat.y = 0f;
                flat.Normalize();

                // Tilt the shot up so gravity arcs it out and drops it into the sea.
                Vector3 direction = flat * Mathf.Cos(pitchRad) + Vector3.up * Mathf.Sin(pitchRad);

                GameObject pellet = Instantiate(cfg.projectilePrefab, origin + flat, Quaternion.LookRotation(direction));
                pellet.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
                // Splash plane is the water surface (y=0) — the same plane ability aim assumes.
                pellet.GetComponent<Projectile>().Initialize(
                    direction, cfg.projectileSpeed, cfg.damage, cfg.projectileLifetime,
                    combatant.Team.Value, combatant.CombatantId, passThroughTurrets: false, useGravity: true, splashPlaneY: 0f);
            }
        }

        private static int FindSpeedSlot(AbilityConfig[] abilities)
        {
            if (abilities == null)
            {
                return -1;
            }

            int limit = Mathf.Min(abilities.Length, SlotCount - 1);
            for (int i = 0; i < limit; i++)
            {
                if (abilities[i] != null && abilities[i].type == AbilityType.SpeedBoost)
                {
                    return i + 1;
                }
            }

            return -1;
        }
    }
}
