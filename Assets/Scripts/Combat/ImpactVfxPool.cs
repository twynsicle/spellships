using Spellships.World;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>What a projectile struck at the end of its flight, picked by the server and read
    /// on every peer to play the matching cosmetic effect.</summary>
    public enum ImpactKind : byte
    {
        None = 0,
        Water = 1,
        Wood = 2,
    }

    /// <summary>
    /// Client-local pools of cosmetic impact effects, played off a projectile's already-replicated
    /// despawn (see <see cref="Projectile"/> / <see cref="ArtilleryProjectile"/>). Two kinds: a
    /// water spurt where a shell lands in the sea, and a brown wood-splinter burst where it hits a
    /// hull. Purely cosmetic — no NetworkObject per effect, no RPC. A domain-reload-safe singleton
    /// on WorldRoot. Each kind is a pre-instantiated ring buffer sized past a full radial burst, so
    /// a 30-shot volley never allocates and never runs out of slots mid-burst.
    /// </summary>
    public sealed class ImpactVfxPool : MonoBehaviour
    {
        [Header("Water spurt")]
        [SerializeField] private GameObject waterSplashPrefab;
        [SerializeField] private int waterPoolSize = 40;

        [Header("Wood hit")]
        [SerializeField] private GameObject woodHitPrefab;
        [SerializeField] private int woodPoolSize = 24;

        [Header("Muzzle flash")]
        [SerializeField] private GameObject muzzleFlashPrefab;
        [SerializeField] private int muzzlePoolSize = 24;

        public static ImpactVfxPool Instance { get; private set; }

        private ParticleSystem[] waterPool;
        private ParticleSystem[] woodPool;
        private ParticleSystem[] muzzlePool;
        private int waterCursor;
        private int woodCursor;
        private int muzzleCursor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => Instance = null;

        private void Awake()
        {
            Instance = this;
            waterPool = Build(waterSplashPrefab, waterPoolSize, "water");
            woodPool = Build(woodHitPrefab, woodPoolSize, "wood");
            muzzlePool = Build(muzzleFlashPrefab, muzzlePoolSize, "muzzle");
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private ParticleSystem[] Build(GameObject prefab, int size, string label)
        {
            if (prefab == null)
            {
                Debug.LogWarning($"{nameof(ImpactVfxPool)}: no {label} prefab assigned; those impacts are disabled.", this);
                return null;
            }

            var pool = new ParticleSystem[Mathf.Max(1, size)];
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i] = Instantiate(prefab, transform).GetComponentInChildren<ParticleSystem>();
            }

            return pool;
        }

        /// <summary>Plays the effect for <paramref name="kind"/> at <paramref name="position"/>.
        /// A no-op for <see cref="ImpactKind.None"/> or a missing pool, so callers can fire it on
        /// every despawn without branching.</summary>
        public void Play(ImpactKind kind, Vector3 position, Vector3 direction)
        {
            switch (kind)
            {
                case ImpactKind.Water:
                    // Spurt straight up from the wave surface (sampled at the impact XZ) regardless
                    // of the shell's heading.
                    Vector3 surfacePos = new Vector3(position.x, WaterProbe.SampleHeight(position), position.z);
                    Emit(waterPool, ref waterCursor, surfacePos, Quaternion.identity);
                    break;
                case ImpactKind.Wood:
                    // Fire the splinters on along the cannonball's travel direction.
                    Quaternion rot = direction.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(direction) : Quaternion.identity;
                    Emit(woodPool, ref woodCursor, position, rot);
                    break;
            }
        }

        /// <summary>Plays a cannon muzzle flash at <paramref name="position"/> pointing along
        /// <paramref name="direction"/>, scaled by <paramref name="scale"/> (1 = a broadside gun,
        /// larger for the artillery piece). Fired on every peer from the shot itself.</summary>
        public void PlayMuzzle(Vector3 position, Vector3 direction, float scale)
        {
            Quaternion rot = direction.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(direction) : Quaternion.identity;
            Emit(muzzlePool, ref muzzleCursor, position, rot, scale);
        }

        private static void Emit(ParticleSystem[] pool, ref int cursor, Vector3 position, Quaternion rotation, float scale = 1f)
        {
            if (pool == null)
            {
                return;
            }

            ParticleSystem ps = pool[cursor];
            cursor = (cursor + 1) % pool.Length;
            if (ps == null)
            {
                return;
            }

            ps.transform.SetPositionAndRotation(position, rotation);
            ps.transform.localScale = Vector3.one * scale;
            ps.Play();
        }
    }
}
