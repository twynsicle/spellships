using Spellships.World;
using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Drives a foam-wake particle system from how fast the ship is actually moving, so a drifting
    /// hull leaves a faint trail and a charging one churns up foam. Reads its own world-position
    /// delta (it rides the ship as a child), so it behaves identically on the owner and on remote
    /// peers that only see the replicated transform — no networking, no physics, no allocations.
    ///
    /// Each frame it pins itself to the water surface (X/Z follow the hull, Y fixed), so the foam
    /// sits on the sea instead of floating up with a hull whose root rides above the waterline.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class ShipWake : MonoBehaviour
    {
        [Tooltip("Speed (units/s) at which the wake reaches its full emission rate.")]
        [SerializeField] private float speedForMax = 6f;

        [Tooltip("Particles per second emitted at (and above) full speed.")]
        [SerializeField] private float maxRate = 30f;

        [Tooltip("Below this speed the wake stops emitting, so a parked ship leaves none.")]
        [SerializeField] private float minSpeed = 0.4f;

        [Tooltip("Small lift above the sampled water surface so the foam sits on top of it, not in it.")]
        [SerializeField] private float surfaceOffset = 0.02f;

        private ParticleSystem wake;
        private Vector3 lastPos;

        private void Awake()
        {
            wake = GetComponent<ParticleSystem>();
            lastPos = PinnedPosition();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            // X/Z follow the hull; Y is pinned to the water so the trail never floats up with it.
            Vector3 pos = PinnedPosition();
            transform.position = pos;

            float speed = (pos - lastPos).magnitude / dt;
            lastPos = pos;

            float rate = speed <= minSpeed ? 0f : Mathf.Min(maxRate, maxRate * (speed / speedForMax));
            ParticleSystem.EmissionModule emission = wake.emission;
            emission.rateOverTime = rate;
        }

        private Vector3 PinnedPosition()
        {
            // Follow the actual HDRP wave height under the hull so the foam rides the swell instead
            // of a fixed plane; falls back to the flat water level when no surface is queryable.
            Vector3 p = transform.position;
            p.y = WaterProbe.SampleHeight(p) + surfaceOffset;
            return p;
        }
    }
}
