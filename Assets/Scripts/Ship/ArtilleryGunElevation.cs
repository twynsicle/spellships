using Spellships.Combat;
using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Cosmetically elevates the rear artillery gun's barrel while its ability is firing, so the
    /// piece visibly rears back for a long lobbed arc and the shot's delay reads as "winding up".
    /// Driven entirely by the replicated ability-slot phase, so every peer sees the same motion
    /// with no networking of its own — and it never touches the barrel on a ship that isn't casting.
    ///
    /// The tilt is applied about the hull's athwartship (port-starboard) axis, captured in the
    /// barrel's local space at spawn, so the muzzle rises regardless of how the gun's own axes were
    /// authored — and it stays a local-space offset, so the barrel still bobs with the hull.
    /// </summary>
    public sealed class ArtilleryGunElevation : MonoBehaviour
    {
        [Tooltip("The ship's ability controller. Auto-found in parents if left unset.")]
        [SerializeField] private AbilityController abilities;

        [Tooltip("The barrel transform to pitch up while firing.")]
        [SerializeField] private Transform barrel;

        [Tooltip("Ability slot (1-4) whose Active phase raises the barrel.")]
        [SerializeField] private int slot = 1;

        [Tooltip("How far the muzzle rises while firing, in degrees. Flip the sign if it dips instead.")]
        [SerializeField] private float raisedPitch = 35f;

        [Tooltip("How fast the barrel raises and lowers, in degrees per second.")]
        [SerializeField] private float tiltSpeed = 70f;

        private Quaternion restLocal;
        private Vector3 localPitchAxis;
        private bool ready;

        private void Awake()
        {
            if (abilities == null)
            {
                abilities = GetComponentInParent<AbilityController>();
            }

            if (barrel != null)
            {
                Transform shipRoot = GetComponentInParent<Combatant>() != null
                    ? GetComponentInParent<Combatant>().transform
                    : barrel.root;

                restLocal = barrel.localRotation;
                // Athwartship axis (the hull's right) expressed in the barrel's local frame, so the
                // pitch always tilts the muzzle up/down no matter the barrel's authored orientation.
                localPitchAxis = barrel.InverseTransformDirection(shipRoot.right).normalized;
                ready = true;
            }
        }

        private void LateUpdate()
        {
            if (!ready || abilities == null || !abilities.TimersReady)
            {
                return;
            }

            bool firing = abilities.GetTimer(slot).Phase == AbilityPhase.Active;
            Quaternion target = firing
                ? restLocal * Quaternion.AngleAxis(raisedPitch, localPitchAxis)
                : restLocal;
            barrel.localRotation = Quaternion.RotateTowards(barrel.localRotation, target, tiltSpeed * Time.deltaTime);
        }
    }
}
