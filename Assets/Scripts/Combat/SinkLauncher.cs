using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// The shared wreck-launch sequence: drop the waterline surface effect, then set the supplied visual
    /// adrift as a <see cref="SinkingHusk"/>. Centralising it keeps the live-death path
    /// (<see cref="DeathEffect"/>) and the sandbox preview (<c>SinkPreview</c>) in step structurally
    /// rather than by hand-mirrored comments. The caller resolves which GameObject to sink — a detached
    /// live node on a real death, a clone in the sandbox — so this owns only the launch, not that choice.
    /// </summary>
    internal static class SinkLauncher
    {
        /// <summary>
        /// Spawn the optional waterline surface effect at the death point (skipped when the prefab is null).
        /// Split from the husk so a caller can still mark the waterline when it declines to add a wreck
        /// (e.g. past a wreck cap).
        /// </summary>
        public static void SpawnSurfaceFx(GameObject surfaceFxPrefab, Vector3 worldPos, float waterY)
        {
            if (surfaceFxPrefab != null)
            {
                Object.Instantiate(surfaceFxPrefab,
                    new Vector3(worldPos.x, waterY, worldPos.z), Quaternion.identity);
            }
        }

        /// <summary>
        /// Run the full sequence: surface effect, then set <paramref name="visualToSink"/> adrift as a husk.
        /// </summary>
        public static SinkingHusk Launch(GameObject visualToSink, Vector3 worldPos, float waterY,
            GameObject surfaceFxPrefab, float duration, float sinkDepth, float listRoll, float bowPitch)
        {
            SpawnSurfaceFx(surfaceFxPrefab, worldPos, waterY);

            SinkingHusk husk = visualToSink.AddComponent<SinkingHusk>();
            husk.Begin(duration, sinkDepth, listRoll, bowPitch);
            return husk;
        }
    }
}
