using UnityEngine;

namespace Spellships
{
    /// <summary>
    /// Guards required serialized references. A <c>[SerializeField]</c> config or
    /// prefab left unassigned otherwise throws a <see cref="System.NullReferenceException"/>
    /// from <c>Update</c>/<c>FixedUpdate</c> every frame; this reports the
    /// misconfiguration once and disables the offending component so it fails
    /// loudly instead.
    /// </summary>
    public static class RequireReference
    {
        /// <summary>
        /// Returns <c>true</c> — and logs an error then disables
        /// <paramref name="owner"/> — when <paramref name="reference"/> is
        /// unassigned, so callers can early-out:
        /// <c>if (RequireReference.Missing(this, config)) return;</c>
        /// </summary>
        public static bool Missing<T>(Behaviour owner, T reference) where T : Object
        {
            if (reference != null)
            {
                return false;
            }

            Debug.LogError(
                $"{owner.GetType().Name} on '{owner.name}' is missing a required {typeof(T).Name}; disabling.",
                owner);
            owner.enabled = false;
            return true;
        }
    }
}
