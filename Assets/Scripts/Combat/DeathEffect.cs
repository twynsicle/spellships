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
            "it near the surface for most of this, so it reads as a darkening shape settling under the " +
            "water (the water's ~2.5m absorption does the shadowing) before it plunges away.")]
        [SerializeField] private float sinkDuration = 3.5f;

        [Tooltip("How far (metres) the wreck drops below where it died before it is removed. Past roughly " +
            "the water's absorption distance it has already faded into the deep, so this overshoots it.")]
        [SerializeField] private float sinkDepth = 6f;

        [Tooltip("How far the wreck lists to one side (degrees); the side is random per wreck.")]
        [SerializeField] private float listRoll = 35f;

        [Tooltip("How far the bow dips as it founders (degrees).")]
        [SerializeField] private float bowPitch = 18f;

        [Header("Foam")]
        [Tooltip("Optional one-shot foam/bubble burst spawned at the waterline as the wreck goes down.")]
        [SerializeField] private GameObject foamPrefab;

        [Tooltip("World Y of the water surface, where the foam burst is placed.")]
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
            dying.Value = true;
        }

        private void SpawnWreck()
        {
            if (visual == null)
            {
                return;
            }

            Vector3 deathPosition = visual.position;
            if (foamPrefab != null)
            {
                Instantiate(foamPrefab, new Vector3(deathPosition.x, waterY, deathPosition.z), Quaternion.identity);
            }

            // Past the cap, skip the wreck: leave the visual attached so it is destroyed with the root.
            if (SinkingHusk.ActiveCount >= maxActiveWrecks)
            {
                return;
            }

            visual.SetParent(null, worldPositionStays: true);
            SinkingHusk husk = visual.gameObject.AddComponent<SinkingHusk>();
            husk.Begin(sinkDuration, sinkDepth, listRoll, bowPitch);
        }
    }
}
