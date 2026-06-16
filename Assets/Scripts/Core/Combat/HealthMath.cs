using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Pure health arithmetic, separated from the networked <c>Health</c> component
    /// so the clamping and death rules can be unit tested without a network.
    /// </summary>
    public static class HealthMath
    {
        /// <summary>Subtracts <paramref name="amount"/> and clamps the result to [0, max].</summary>
        public static float ApplyDamage(float current, float amount, float max)
        {
            return Mathf.Clamp(current - amount, 0f, max);
        }

        /// <summary>True once health has been depleted.</summary>
        public static bool IsDead(float current)
        {
            return current <= 0f;
        }
    }
}
