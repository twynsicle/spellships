using UnityEngine;

namespace Spellships.World
{
    /// <summary>One straight piece of a lane centerline plus the channel's half-width.</summary>
    public readonly struct ChannelSegment
    {
        public readonly Vector2 A;
        public readonly Vector2 B;
        public readonly float HalfWidth;

        public ChannelSegment(Vector2 a, Vector2 b, float halfWidth)
        {
            A = a;
            B = b;
            HalfWidth = halfWidth;
        }
    }

    /// <summary>
    /// Pure geometry for the channel signed-distance field and the relief height
    /// profile. Kept free of MonoBehaviour/scene state so it can be unit tested and
    /// shared identically between the edit-time terrain bake and the runtime ship
    /// push-back (so the visible shoreline and the physics can never disagree).
    /// </summary>
    public static class ChannelFieldMath
    {
        /// <summary>Closest point to <paramref name="p"/> on segment [a,b], clamped to its ends.</summary>
        public static Vector2 ClosestPointOnSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lengthSqr = ab.sqrMagnitude;
            if (lengthSqr < 1e-6f)
            {
                return a;
            }

            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSqr);
            return a + t * ab;
        }

        /// <summary>
        /// Signed distance to the nearest channel: negative inside the water, positive
        /// out over the bank/land (in metres past the water's edge). <paramref name="towardCenter"/>
        /// is the unit direction from <paramref name="p"/> back toward the nearest
        /// centerline (used to push a beached ship back), or zero when on the line.
        /// </summary>
        public static float SignedDistance(Vector2 p, ChannelSegment[] segments, out Vector2 towardCenter)
        {
            towardCenter = Vector2.zero;
            if (segments == null || segments.Length == 0)
            {
                return float.PositiveInfinity;
            }

            float best = float.PositiveInfinity;
            for (int i = 0; i < segments.Length; i++)
            {
                ChannelSegment segment = segments[i];
                Vector2 delta = ClosestPointOnSegment(p, segment.A, segment.B) - p;
                float signed = delta.magnitude - segment.HalfWidth;
                if (signed < best)
                {
                    best = signed;
                    float length = delta.magnitude;
                    towardCenter = length > 1e-5f ? delta / length : Vector2.zero;
                }
            }

            return best;
        }

        /// <summary>
        /// Terrain height for a point a given signed distance from the nearest channel:
        /// the channel floor below water, a smooth sloped bank, then the flat plateau.
        /// </summary>
        public static float Height(float signedDistance, float waterY, float channelDepth, float landHeight, float bankWidth)
        {
            if (signedDistance <= 0f)
            {
                return waterY - channelDepth;
            }

            if (signedDistance >= bankWidth)
            {
                return waterY + landHeight;
            }

            float t = Mathf.SmoothStep(0f, 1f, signedDistance / bankWidth);
            return Mathf.Lerp(waterY - channelDepth, waterY + landHeight, t);
        }

        /// <summary>
        /// Additive rolling-hill elevation layered on top of <see cref="Height"/> so the
        /// plateau is not a dead-flat slab. Always &gt;= 0 (hills only rise, never dip)
        /// so inland terrain can't fall back into the sand-colour band and paint a stray
        /// beach. An inland envelope keeps it exactly 0 until <paramref name="hillRampStart"/>
        /// metres inland, so the bank/beach stays clean and the hills roll only on the
        /// plateau. Pure and deterministic (fixed-permutation Perlin), so the edit-time
        /// terrain bake reproduces the same surface every run.
        /// </summary>
        /// <param name="offsetX">Large fractional shift so the sampled domain clears Perlin's
        /// mirror-symmetry about x=0/z=0 — without it a ridge appears through the world origin.</param>
        public static float HillElevation(float x, float z, float signedDistance,
            float hillHeight, float hillFrequency, float hillRampStart, float hillRampWidth,
            float offsetX, float offsetZ)
        {
            if (hillHeight <= 0f || signedDistance <= hillRampStart)
            {
                return 0f;
            }

            float env = Mathf.SmoothStep(0f, 1f, (signedDistance - hillRampStart) / Mathf.Max(1e-4f, hillRampWidth));

            float o1 = Mathf.PerlinNoise(x * hillFrequency + offsetX, z * hillFrequency + offsetZ);
            float o2 = Mathf.PerlinNoise(x * 2f * hillFrequency + offsetX, z * 2f * hillFrequency + offsetZ);
            // PerlinNoise can stray a hair outside [0,1]; clamp so the result is provably in [0, hillHeight].
            float n = Mathf.Clamp01((o1 + 0.5f * o2) / 1.5f);

            return n * hillHeight * env;
        }
    }
}
