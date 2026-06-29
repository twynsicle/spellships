using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// The pose a sinking wreck holds at a given moment of its death throes: how far it has
    /// dropped below where it died, and how far it has rolled and pitched as it founders.
    /// </summary>
    public readonly struct SinkPose
    {
        /// <summary>Vertical displacement from the death position; non-positive (the wreck only ever sinks).</summary>
        public readonly float VerticalOffset;

        /// <summary>Roll (list to one side) in degrees; carries the sign of the requested list.</summary>
        public readonly float Roll;

        /// <summary>Pitch (bow/stern dip) in degrees.</summary>
        public readonly float Pitch;

        public SinkPose(float verticalOffset, float roll, float pitch)
        {
            VerticalOffset = verticalOffset;
            Roll = roll;
            Pitch = pitch;
        }
    }

    /// <summary>
    /// Pure motion curve for a sinking wreck (see <c>SinkingHusk</c>): given how long it has been
    /// foundering, returns how far it has dropped, listed, and pitched. Separated from the
    /// Transform glue so the easing and its boundary behaviour can be unit tested without a scene.
    ///
    /// The three channels deliberately use different curves so the motion reads as a ship taking on
    /// water rather than a rigid slab dropping: it <em>lists quickly</em> to one side (roll eases out),
    /// then the bow <em>noses under with gathering speed</em> as it floods (vertical and pitch ease in).
    /// </summary>
    public static class SinkMath
    {
        /// <summary>Normalised 0..1 progress through the sink, clamped. A non-positive duration reads as already sunk.</summary>
        public static float Progress(float elapsed, float duration)
        {
            if (duration <= 0f)
            {
                return 1f;
            }

            return Mathf.Clamp01(elapsed / duration);
        }

        /// <summary>
        /// The wreck's pose at <paramref name="elapsed"/> seconds into a sink lasting
        /// <paramref name="duration"/> seconds. <paramref name="sinkDepth"/> is how far (metres, positive)
        /// it ends up below its death point; <paramref name="listRoll"/> and <paramref name="bowPitch"/>
        /// are the final list and dip in degrees (<paramref name="listRoll"/> signed for the list side).
        /// </summary>
        public static SinkPose Evaluate(float elapsed, float duration, float sinkDepth, float listRoll, float bowPitch)
        {
            float p = Progress(elapsed, duration);

            // Accelerating plunge: slow as it first floods, then drops away faster.
            float plunge = EaseInQuad(p);
            // Lists onto its side early, then holds the list as it goes under.
            float list = EaseOutCubic(p);

            return new SinkPose(-sinkDepth * plunge, listRoll * list, bowPitch * plunge);
        }

        private static float EaseInQuad(float p) => p * p;

        private static float EaseOutCubic(float p)
        {
            float inv = 1f - p;
            return 1f - inv * inv * inv;
        }
    }
}
