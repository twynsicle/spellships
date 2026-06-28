using Spellships.World;
using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Visual-only buoyancy for the ship's art. Lives on the <c>Visual</c> child (the art node
    /// ArtSetup parents under the ship), never the physics root: it animates only the child's
    /// local transform, which is not network-synced, so it runs identically on every peer and
    /// can never affect steering, collision, or replication.
    ///
    /// Heave and tilt are sampled from the HDRP water surface (via <see cref="WaterProbe"/>) at the
    /// ship's world position — the same swell the player sees — so the bob reads as the hull riding
    /// the visible water rather than a detached wobble. Sampling by world position also desyncs
    /// neighbouring ships for free (each sits on a different part of the wave).
    /// </summary>
    public sealed class BobOnWater : MonoBehaviour
    {
        [Tooltip("Fraction of the water's wave height the hull heaves by (1 = ride the full swell).")]
        [SerializeField] private float heaveScale = 0.6f;

        [Tooltip("Fraction of the wave-normal tilt applied as pitch/roll.")]
        [SerializeField] private float tiltScale = 0.5f;

        [Header("Recoil")]
        [Tooltip("How fast a recoil dip recovers (1/s, exponential). Lower = the stern stays down " +
            "longer, so a volley's dips ride on top of each other instead of springing back.")]
        [SerializeField] private float recoilRecovery = 0.7f;

        [Tooltip("Cap on accumulated recoil dip (degrees), so a long volley can't bury the deck.")]
        [SerializeField] private float maxRecoilPitch = 14f;

        private Transform art;
        private Transform shipRoot;
        private Vector3 restPosition;
        private Quaternion restRotation;

        // Recoil is an accumulating stern-down pitch on top of the wave bob: each shot adds a step
        // and it decays slowly (no spring, no bounce), so a 4-shot volley sinks the stern further
        // each shot then eases back. Cosmetic and identical on every peer.
        private float recoilPitch;

        private void Awake()
        {
            art = transform;
            restPosition = art.localPosition;
            restRotation = art.localRotation;

            shipRoot = art.parent;
            if (shipRoot == null)
            {
                // Cosmetic only: a misparented art node should never hard-fault the ship.
                Debug.LogWarning($"{nameof(BobOnWater)} expects to sit on the ship's art child; disabling.", this);
                enabled = false;
            }
        }

        private void Update()
        {
            Vector3 p = shipRoot.position;

            float heave = WaterProbe.SampleDisplacement(p) * heaveScale;

            // Express the world-space wave normal in the (yawed) hull's frame so the bow pitches
            // and the deck rolls correctly whatever way the ship is heading.
            Vector3 nLocal = shipRoot.InverseTransformDirection(WaterProbe.SampleNormal(p));
            float pitch = Mathf.Atan2(nLocal.z, nLocal.y) * Mathf.Rad2Deg * tiltScale;
            float roll = -Mathf.Atan2(nLocal.x, nLocal.y) * Mathf.Rad2Deg * tiltScale;

            // Decay the accumulated recoil dip exponentially (slow, no overshoot), then add it.
            recoilPitch *= Mathf.Exp(-recoilRecovery * Time.deltaTime);

            // Ships only yaw, so local up == world up — heave straight up in local space.
            art.localPosition = restPosition + new Vector3(0f, heave, 0f);
            art.localRotation = restRotation * Quaternion.Euler(pitch + recoilPitch, 0f, roll);
        }

        /// <summary>
        /// Add a step of stern-down recoil pitch that eases back over time. Each artillery shot calls
        /// this, so a volley's dips accumulate. Cosmetic — driven on every peer from the firing event,
        /// never through physics, since the ship's Rigidbody is locked to the water plane.
        /// </summary>
        public void AddRecoilKick(float pitchStep)
        {
            recoilPitch = Mathf.Clamp(recoilPitch + pitchStep, -maxRecoilPitch, maxRecoilPitch);
        }
    }
}
