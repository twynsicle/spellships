using Unity.Netcode;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Turns a combatant's instant despawn into a sinking wreck. On death the server flags a replicated
    /// marker and despawns as usual; every peer then, in <see cref="OnNetworkDespawn"/>, detaches the
    /// model node so it outlives the network object and hands it to a <see cref="SinkingHusk"/> to founder
    /// and slip under, plus a one-shot foam burst at the waterline.
    ///
    /// The whole effect is cosmetic and client-local — it mirrors the projectile-impact pattern
    /// (<c>Projectile.OnNetworkDespawn</c> reading a replicated <c>impact</c> set just before despawn), so
    /// it needs no networking of its own. The marker is what tells a real death apart from a plain
    /// teardown despawn (match end / scene unload), which must blink out as before.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class DeathEffect : NetworkBehaviour
    {
        [Tooltip("The model node to set adrift as a wreck. Detached from the combatant on death so it " +
            "survives the despawn; everything else (collider, Health, Combatant) dies with the root.")]
        [SerializeField] private Transform visual;

        [Header("Sink")]
        [Tooltip("Seconds from death until the wreck is fully under and removed. The ease-in plunge keeps " +
            "it near the surface early, then it noses under; match this to the surface effect's shadow so " +
            "the shadow lingers for as long as the hull is sinking.")]
        [SerializeField] private float sinkDuration = 3.5f;

        [Tooltip("How far (metres) the wreck drops below where it died before it is removed. HDRP's water " +
            "hides the submerged hull, so the dark shape you see is the surface effect's shadow, not this.")]
        [SerializeField] private float sinkDepth = 6f;

        [Tooltip("How far the wreck lists to one side (degrees); the side is random per wreck.")]
        [SerializeField] private float listRoll = 35f;

        [Tooltip("How far the bow dips as it founders (degrees).")]
        [SerializeField] private float bowPitch = 18f;

        [Header("Surface effect")]
        [Tooltip("Optional waterline effect spawned where the ship goes down: foam decal + dark shadow " +
            "+ bubbles (the SinkSurfaceFx prefab).")]
        [SerializeField] private GameObject surfaceFxPrefab;

        [Tooltip("World Y of the water surface, where the surface effect is placed.")]
        [SerializeField] private float waterY;

        [Tooltip("Above this many live wrecks the effect is skipped and the unit just vanishes, so a " +
            "wave of deaths can't flood the scene with wrecks.")]
        [SerializeField] private int maxActiveWrecks = 24;

        // Replicated death marker: set by the server in the OnDied handler, the instant before Health
        // despawns this object, so it rides the despawn message out to every peer (as Projectile's
        // impact kind does). Distinguishes a death from a teardown despawn, which leaves it false.
        private readonly NetworkVariable<bool> dying = new NetworkVariable<bool>(false);

        private Health health;

        private void Awake()
        {
            health = GetComponent<Health>();
        }

        public override void OnNetworkSpawn()
        {
            if (RequireReference.Missing(this, visual))
            {
                return;
            }

            if (IsServer)
            {
                health.OnDied += HandleDied;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                health.OnDied -= HandleDied;
            }

            if (dying.Value)
            {
                SpawnWreck();
            }
        }

        private void HandleDied(Health victim, CombatantId killer)
        {
            // Only flag when the death itself despawns the object: SpawnWreck runs from OnNetworkDespawn,
            // so for a non-despawning death the first despawn is teardown — flagging would spawn a wreck
            // into a tearing-down scene.
            if (health.DespawnOnDeath)
            {
                dying.Value = true;
            }
        }

        private void SpawnWreck()
        {
            if (visual == null)
            {
                return;
            }

            Vector3 deathPosition = visual.position;

            // Past the cap, skip the wreck but still mark the waterline: leave the visual attached so it
            // is destroyed with the root.
            if (SinkingHusk.ActiveCount >= maxActiveWrecks)
            {
                SinkLauncher.SpawnSurfaceFx(surfaceFxPrefab, deathPosition, waterY);
                return;
            }

            visual.SetParent(null, worldPositionStays: true);
            SinkLauncher.Launch(visual.gameObject, deathPosition, waterY, surfaceFxPrefab,
                sinkDuration, sinkDepth, listRoll, bowPitch);
        }
    }
}
