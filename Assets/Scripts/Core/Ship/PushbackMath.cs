using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Pure force curve for <see cref="ChannelPushback"/>: maps how far a ship has
    /// strayed over the bank to a restoring acceleration. Separated so the curve can be
    /// unit tested without a Rigidbody or a running scene.
    /// </summary>
    public static class PushbackMath
    {
        /// <summary>
        /// Restoring acceleration magnitude for a ship whose signed distance from the
        /// nearest channel is <paramref name="signedDistance"/> (negative = in water).
        /// Zero until the ship is more than <paramref name="startDistance"/> onto the
        /// bank, then ramps by <paramref name="forceGain"/> per metre up to <paramref name="maxForce"/>.
        /// </summary>
        public static float Force(float signedDistance, float startDistance, float forceGain, float maxForce)
        {
            float intrusion = signedDistance - startDistance;
            if (intrusion <= 0f)
            {
                return 0f;
            }

            return Mathf.Min(maxForce, intrusion * forceGain);
        }
    }
}
