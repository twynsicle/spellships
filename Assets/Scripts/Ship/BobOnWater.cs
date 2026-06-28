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

        [Header("Recoil kick")]
        [Tooltip("Spring stiffness pulling a recoil kick back to rest. Higher = snappier settle.")]
        [SerializeField] private float recoilStiffness = 90f;

        [Tooltip("Spring damping on the recoil kick. Higher = less overshoot/bounce.")]
        [SerializeField] private float recoilDamping = 10f;

        private Transform art;
        private Transform shipRoot;
        private Vector3 restPosition;
        private Quaternion restRotation;

        // Recoil is a damped-spring pitch overlay (stern dips, bow rears) on top of the wave bob,
        // kicked by an impulse and decaying back to zero. Cosmetic and identical on every peer.
        private float recoilPitch;
        private float recoilPitchVelocity;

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

            // Damped-spring integrate the recoil kick back toward rest, then add it to the pitch.
            float dt = Time.deltaTime;
            recoilPitchVelocity += (-recoilStiffness * recoilPitch - recoilDamping * recoilPitchVelocity) * dt;
            recoilPitch += recoilPitchVelocity * dt;

            // Ships only yaw, so local up == world up — heave straight up in local space.
            art.localPosition = restPosition + new Vector3(0f, heave, 0f);
            art.localRotation = restRotation * Quaternion.Euler(pitch + recoilPitch, 0f, roll);
        }

        /// <summary>
        /// Kick the hull into a recoil pitch (stern dips, bow rears) that springs back to rest.
        /// Cosmetic — driven on every peer from the firing event, never through physics, since the
        /// ship's Rigidbody is locked to the water plane and can't pitch.
        /// </summary>
        public void AddRecoilKick(float pitchImpulse)
        {
            recoilPitchVelocity += pitchImpulse;
        }
    }
}
