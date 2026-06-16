using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Pure keel model for <see cref="ShipMovementController"/>: bleeds the sideways
    /// (lateral) component of a hull's velocity far faster than the forward component, so
    /// the ship tracks its heading instead of skidding sideways like a puck. Separated so
    /// the curve can be unit tested without a Rigidbody or a running scene.
    /// </summary>
    public static class KeelMath
    {
        /// <summary>
        /// Returns <paramref name="velocity"/> with its lateral component damped by
        /// <paramref name="lateralGrip"/> and its forward component by <paramref name="forwardDrag"/>
        /// (both in 1/seconds), integrated over <paramref name="dt"/>. The decay is
        /// exponential so the result is frame-rate independent: halving <paramref name="dt"/>
        /// and applying twice yields the same velocity. <paramref name="forward"/> is the
        /// hull's heading; a degenerate (near-zero) heading returns the velocity unchanged.
        ///
        /// Operates on the full 3D velocity. Any vertical residual lands in the lateral
        /// component and is harmless to damp: the ship has no vertical drive, and the visual
        /// bob is applied to the art child, outside this velocity.
        /// </summary>
        public static Vector3 ApplyGrip(Vector3 velocity, Vector3 forward, float lateralGrip, float forwardDrag, float dt)
        {
            if (forward.sqrMagnitude < 1e-6f)
            {
                return velocity;
            }

            forward.Normalize();
            lateralGrip = Mathf.Max(0f, lateralGrip);
            forwardDrag = Mathf.Max(0f, forwardDrag);

            Vector3 forwardComponent = forward * Vector3.Dot(velocity, forward);
            Vector3 lateralComponent = velocity - forwardComponent;

            return forwardComponent * Mathf.Exp(-forwardDrag * dt) + lateralComponent * Mathf.Exp(-lateralGrip * dt);
        }
    }
}
