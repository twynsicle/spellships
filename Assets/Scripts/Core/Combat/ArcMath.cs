using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Pure ballistic helper for the arcing artillery shot. Computes the launch
    /// velocity that lobs a projectile from an origin to a target under gravity,
    /// peaking a configurable height above the higher endpoint. Free of
    /// MonoBehaviour state so the trajectory can be unit tested.
    /// </summary>
    public static class ArcMath
    {
        /// <summary>
        /// Velocity to launch from <paramref name="origin"/> so the projectile lands
        /// at <paramref name="target"/>, reaching <paramref name="arcHeight"/> above
        /// the origin at apex, under downward <paramref name="gravity"/> (magnitude).
        /// The returned vector combines the vertical impulse and the horizontal
        /// velocity needed to cover the ground distance in the flight time.
        /// </summary>
        public static Vector3 LaunchVelocity(Vector3 origin, Vector3 target, float arcHeight, float gravity)
        {
            gravity = Mathf.Abs(gravity);
            if (gravity < 1e-4f)
            {
                gravity = 9.81f;
            }

            float displacementY = target.y - origin.y;
            Vector3 displacementXZ = new Vector3(target.x - origin.x, 0f, target.z - origin.z);

            // Apex must clear both endpoints: at least arcHeight above the origin,
            // and above the target too if it sits higher than origin + arcHeight.
            float peak = Mathf.Max(arcHeight, displacementY + 0.01f);

            float ascentSpeed = Mathf.Sqrt(2f * gravity * peak);
            float timeUp = ascentSpeed / gravity;
            float timeDown = Mathf.Sqrt(2f * Mathf.Max(0.01f, peak - displacementY) / gravity);
            float flightTime = timeUp + timeDown;

            Vector3 horizontal = displacementXZ / flightTime;
            Vector3 vertical = Vector3.up * ascentSpeed;
            return horizontal + vertical;
        }
    }
}
