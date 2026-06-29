using Spellships.Ship;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Cosmetic-only wreck animator. Lives on a model node that <see cref="DeathEffect"/> has detached
    /// from a dying combatant (so it outlives the network object's despawn), and drives it down and over
    /// via <see cref="SinkMath"/> until it is well beneath the water, then destroys it. Never networked:
    /// every peer spawns and runs its own husk off the replicated death, identically.
    ///
    /// The node keeps its renderers but carries no <see cref="Combatant"/>/<see cref="Health"/>/collider
    /// (those stayed on the destroyed root), so the wreck is inert — untargetable and unable to collide.
    /// </summary>
    public sealed class SinkingHusk : MonoBehaviour
    {
        private float duration;
        private float sinkDepth;
        private float listRoll;
        private float bowPitch;

        private Vector3 startPosition;
        private Quaternion startRotation;
        private float elapsed;

        // Guards against wrecks piling up when many units die at once (a creep wave wiping). Static
        // mutable state survives a domain-reload-disabled Play session, so it is reset on load.
        private static int activeCount;

        /// <summary>Live wrecks across the scene, so a spawner can decline to add another past a cap.</summary>
        public static int ActiveCount => activeCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => activeCount = 0;

        /// <summary>
        /// Begin sinking from the node's current world pose. <paramref name="listRoll"/> is the
        /// unsigned list magnitude; the side is chosen at random so a cluster of wrecks doesn't all
        /// capsize the same way.
        /// </summary>
        public void Begin(float duration, float sinkDepth, float listRoll, float bowPitch)
        {
            this.duration = duration;
            this.sinkDepth = sinkDepth;
            this.listRoll = Random.value < 0.5f ? -listRoll : listRoll;
            this.bowPitch = bowPitch;

            startPosition = transform.position;
            startRotation = transform.rotation;
            elapsed = 0f;

            // The hull's buoyancy bob animates this node's local transform relative to the (now
            // doomed) combatant root and reads that root's position every frame — once the root is
            // destroyed it would fault, and in any case the wreck should founder, not keep bobbing.
            foreach (BobOnWater bob in GetComponentsInChildren<BobOnWater>(true))
            {
                bob.enabled = false;
            }
        }

        private void OnEnable() => activeCount++;

        private void OnDestroy() => activeCount--;

        private void Update()
        {
            elapsed += Time.deltaTime;

            SinkPose pose = SinkMath.Evaluate(elapsed, duration, sinkDepth, listRoll, bowPitch);
            transform.position = startPosition + Vector3.up * pose.VerticalOffset;
            transform.rotation = startRotation * Quaternion.Euler(pose.Pitch, 0f, pose.Roll);

            if (elapsed >= duration)
            {
                Destroy(gameObject);
            }
        }
    }
}
