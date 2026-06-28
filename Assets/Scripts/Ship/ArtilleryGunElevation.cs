using Spellships.Combat;
using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Cosmetically elevates the rear artillery gun's barrel while its ability is firing, so the
    /// piece visibly rears back for a long lobbed arc and the shot's delay reads as "winding up".
    /// Driven entirely by the replicated ability-slot phase, so every peer sees the same motion
    /// with no networking of its own — and it never touches the barrel on a ship that isn't casting.
    /// </summary>
    public sealed class ArtilleryGunElevation : MonoBehaviour
    {
        [Tooltip("The ship's ability controller. Auto-found in parents if left unset.")]
        [SerializeField] private AbilityController abilities;

        [Tooltip("The barrel transform to pitch up while firing.")]
        [SerializeField] private Transform barrel;

        [Tooltip("Ability slot (1-4) whose Active phase raises the barrel.")]
        [SerializeField] private int slot = 1;

        [Tooltip("Pitch (deg) about the barrel's right axis while firing. Sign depends on the model; " +
            "tune so the muzzle rises.")]
        [SerializeField] private float raisedPitch = -35f;

        [Tooltip("How fast the barrel raises and lowers, in degrees per second.")]
        [SerializeField] private float tiltSpeed = 160f;

        private Quaternion restLocal;
        private bool ready;

        private void Awake()
        {
            if (abilities == null)
            {
                abilities = GetComponentInParent<AbilityController>();
            }

            if (barrel != null)
            {
                restLocal = barrel.localRotation;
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
            Quaternion target = firing ? restLocal * Quaternion.Euler(raisedPitch, 0f, 0f) : restLocal;
            barrel.localRotation = Quaternion.RotateTowards(barrel.localRotation, target, tiltSpeed * Time.deltaTime);
        }
    }
}
