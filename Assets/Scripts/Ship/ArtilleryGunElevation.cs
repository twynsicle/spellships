using Spellships.Combat;
using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Aims the rear artillery gun while its ability is firing: the barrel swings to face the
    /// target (replicated cast heading) and elevates for a long lobbed arc, so the shot visibly
    /// leaves the muzzle toward the aim point. Driven entirely by the replicated ability-slot phase
    /// and aim direction, so every peer sees the same motion with no networking of its own — and it
    /// leaves the barrel at rest on a ship that isn't casting.
    ///
    /// The aim is solved as a single rotation from the barrel's rest pointing direction to the
    /// desired one (in the parent's frame), so it works regardless of how the gun's own axes were
    /// authored, and stays a local offset so the barrel still bobs with the hull.
    /// </summary>
    public sealed class ArtilleryGunElevation : MonoBehaviour
    {
        [Tooltip("The ship's ability controller. Auto-found in parents if left unset.")]
        [SerializeField] private AbilityController abilities;

        [Tooltip("The barrel transform that swings/elevates to aim.")]
        [SerializeField] private Transform barrel;

        [Tooltip("Empty at the barrel mouth, used to read which way the barrel actually points.")]
        [SerializeField] private Transform muzzle;

        [Tooltip("Ability slot (1-4) whose Active phase aims the gun.")]
        [SerializeField] private int slot = 1;

        [Tooltip("Elevation above the target heading while firing, in degrees (the lob angle).")]
        [SerializeField] private float raisedPitch = 35f;

        [Tooltip("How fast the barrel slews onto the aim and back to rest, in degrees per second.")]
        [SerializeField] private float aimSpeed = 140f;

        private Quaternion restLocal;
        // The barrel's rest pointing direction, expressed in its parent's (the mount's) frame.
        private Vector3 restDirInParent;
        private bool ready;

        private void Awake()
        {
            if (abilities == null)
            {
                abilities = GetComponentInParent<AbilityController>();
            }

            if (barrel != null && barrel.parent != null)
            {
                restLocal = barrel.localRotation;
                Vector3 worldDir = muzzle != null ? muzzle.position - barrel.position : barrel.forward;
                restDirInParent = barrel.parent.InverseTransformDirection(worldDir).normalized;
                ready = restDirInParent.sqrMagnitude > 1e-5f;
            }
        }

        private void LateUpdate()
        {
            if (!ready || abilities == null || !abilities.TimersReady)
            {
                return;
            }

            Quaternion targetLocal = restLocal;
            if (abilities.GetTimer(slot).Phase == AbilityPhase.Active)
            {
                Vector3 aim = abilities.ArtilleryAimDirection;
                aim.y = 0f;
                if (aim.sqrMagnitude > 1e-4f)
                {
                    aim.Normalize();
                    // Tilt the heading up by the lob angle, then solve the barrel rotation that points
                    // its rest direction along the result — all in the mount's local frame.
                    Vector3 pitchAxis = Vector3.Cross(Vector3.up, aim).normalized;
                    Vector3 desiredWorld = Quaternion.AngleAxis(-raisedPitch, pitchAxis) * aim;
                    Vector3 desiredInParent = barrel.parent.InverseTransformDirection(desiredWorld).normalized;
                    targetLocal = Quaternion.FromToRotation(restDirInParent, desiredInParent) * restLocal;
                }
            }

            barrel.localRotation = Quaternion.RotateTowards(barrel.localRotation, targetLocal, aimSpeed * Time.deltaTime);
        }
    }
}
