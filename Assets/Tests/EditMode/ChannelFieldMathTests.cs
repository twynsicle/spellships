using NUnit.Framework;
using Spellships.World;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    public class ChannelFieldMathTests
    {
        private static ChannelSegment[] OneSegment(Vector2 a, Vector2 b, float halfWidth)
        {
            return new[] { new ChannelSegment(a, b, halfWidth) };
        }

        [Test]
        public void ClosestPoint_ClampsToEndpoints()
        {
            Vector2 a = new Vector2(0f, 0f);
            Vector2 b = new Vector2(10f, 0f);
            Assert.AreEqual(a, ChannelFieldMath.ClosestPointOnSegment(new Vector2(-5f, 3f), a, b));
            Assert.AreEqual(b, ChannelFieldMath.ClosestPointOnSegment(new Vector2(15f, -3f), a, b));
        }

        [Test]
        public void SignedDistance_InsideChannel_IsNegative()
        {
            ChannelSegment[] segments = OneSegment(new Vector2(0f, -10f), new Vector2(0f, 10f), 5f);
            float distance = ChannelFieldMath.SignedDistance(new Vector2(2f, 0f), segments, out _);
            Assert.AreEqual(-3f, distance, 0.0001f); // 2 from centerline, half-width 5
        }

        [Test]
        public void SignedDistance_OverBank_IsPositive_AndPointsBackToCenter()
        {
            ChannelSegment[] segments = OneSegment(new Vector2(0f, -10f), new Vector2(0f, 10f), 5f);
            float distance = ChannelFieldMath.SignedDistance(new Vector2(8f, 0f), segments, out Vector2 toward);
            Assert.AreEqual(3f, distance, 0.0001f); // 8 from centerline, half-width 5
            Assert.Less(toward.x, 0f);              // ship is on +X side, push toward -X
            Assert.AreEqual(0f, toward.y, 0.0001f);
            Assert.AreEqual(1f, toward.magnitude, 0.001f);
        }

        [Test]
        public void SignedDistance_PicksNearestSegment()
        {
            ChannelSegment[] segments =
            {
                new ChannelSegment(new Vector2(-50f, 0f), new Vector2(-40f, 0f), 2f),
                new ChannelSegment(new Vector2(0f, -10f), new Vector2(0f, 10f), 4f),
            };
            float distance = ChannelFieldMath.SignedDistance(new Vector2(6f, 0f), segments, out _);
            Assert.AreEqual(2f, distance, 0.0001f); // nearest is the second segment: 6 - 4
        }

        [Test]
        public void SignedDistance_NoSegments_IsInfinite()
        {
            float distance = ChannelFieldMath.SignedDistance(Vector2.zero, new ChannelSegment[0], out Vector2 toward);
            Assert.AreEqual(float.PositiveInfinity, distance);
            Assert.AreEqual(Vector2.zero, toward);
        }

        [Test]
        public void Height_FloorThenBankThenPlateau()
        {
            Assert.AreEqual(-1f, ChannelFieldMath.Height(-2f, 0f, 1f, 6f, 8f), 0.0001f); // channel floor
            Assert.AreEqual(6f, ChannelFieldMath.Height(20f, 0f, 1f, 6f, 8f), 0.0001f);  // plateau

            float bank = ChannelFieldMath.Height(4f, 0f, 1f, 6f, 8f);
            Assert.Greater(bank, -1f);
            Assert.Less(bank, 6f);
        }

        [Test]
        public void HillElevation_ZeroAtOrBeforeRampStart()
        {
            // At and below the ramp start the beach/bank stays flat (no hills bleed onto the shore).
            Assert.AreEqual(0f, ChannelFieldMath.HillElevation(37f, 19f, 14f, 1.5f, 0.03f, 14f, 25f, 1000.37f, 1000.37f), 0f);
            Assert.AreEqual(0f, ChannelFieldMath.HillElevation(37f, 19f, 5f, 1.5f, 0.03f, 14f, 25f, 1000.37f, 1000.37f), 0f);
        }

        [Test]
        public void HillElevation_StaysWithinZeroToHillHeight()
        {
            // Sweep well inland (envelope saturates) across the map; upward-only hills must never
            // exceed hillHeight nor go negative (else inland terrain could dip into the sand band).
            const float hillHeight = 1.5f;
            for (float x = -150f; x <= 150f; x += 11f)
            {
                for (float z = -180f; z <= 180f; z += 13f)
                {
                    float h = ChannelFieldMath.HillElevation(x, z, 60f, hillHeight, 0.03f, 14f, 25f, 1000.37f, 1000.37f);
                    Assert.GreaterOrEqual(h, 0f);
                    Assert.LessOrEqual(h, hillHeight + 1e-4f);
                }
            }
        }

        [Test]
        public void HillElevation_IsDeterministic()
        {
            float a = ChannelFieldMath.HillElevation(42f, -73f, 50f, 1.5f, 0.03f, 14f, 25f, 1000.37f, 1000.37f);
            float b = ChannelFieldMath.HillElevation(42f, -73f, 50f, 1.5f, 0.03f, 14f, 25f, 1000.37f, 1000.37f);
            Assert.AreEqual(a, b, 0f);
        }

        [Test]
        public void HillElevation_ZeroHeightIsFlat()
        {
            Assert.AreEqual(0f, ChannelFieldMath.HillElevation(42f, -73f, 50f, 0f, 0.03f, 14f, 25f, 1000.37f, 1000.37f), 0f);
        }

        // --- Enclosing mountain ring (RimElevation) --- play half-extents 150 x 180, like the real map.
        private const float RimHalfX = 150f;
        private const float RimHalfZ = 180f;

        private static float Rim(float x, float z, float rimHeight = 58f, float jitter = 0.5f)
        {
            return ChannelFieldMath.RimElevation(x, z, 0f, 0f, RimHalfX, RimHalfZ,
                8f, 150f, rimHeight, 0.011f, jitter, 1000.37f, 1000.37f);
        }

        [Test]
        public void RimElevation_ZeroInsidePlayArea()
        {
            Assert.AreEqual(0f, Rim(0f, 0f), 0f);          // centre
            Assert.AreEqual(0f, Rim(140f, 170f), 0f);      // inside, near a corner
            Assert.AreEqual(0f, Rim(RimHalfX + 5f, 0f), 0f); // still within rimStart of the edge
        }

        [Test]
        public void RimElevation_RisesOutsideAndStaysWithinZeroToRimHeight()
        {
            const float rimHeight = 58f;
            bool sawPositive = false;
            for (float x = -480f; x <= 480f; x += 23f)
            {
                for (float z = -520f; z <= 520f; z += 29f)
                {
                    float h = Rim(x, z, rimHeight);
                    Assert.GreaterOrEqual(h, 0f);
                    Assert.LessOrEqual(h, rimHeight + 1e-3f);
                    if (h > 0f)
                    {
                        sawPositive = true;
                    }
                }
            }

            Assert.IsTrue(sawPositive, "Expected the rim to rise somewhere outside the play area.");
        }

        [Test]
        public void RimElevation_FarOutside_StaysAboveTheOcclusionFloor()
        {
            // Past rimStart + rimRamp the envelope saturates, so even the ridge noise's troughs must keep
            // a floor of rimHeight * (1 - jitter) so the ring always occludes the horizon.
            const float rimHeight = 58f;
            const float jitter = 0.5f;
            for (float z = -400f; z <= 400f; z += 17f)
            {
                float h = Rim(500f, z, rimHeight, jitter);
                Assert.GreaterOrEqual(h, rimHeight * (1f - jitter) - 1e-3f);
                Assert.LessOrEqual(h, rimHeight + 1e-3f);
            }
        }

        [Test]
        public void RimElevation_IsDeterministic()
        {
            Assert.AreEqual(Rim(300f, -220f), Rim(300f, -220f), 0f);
        }

        [Test]
        public void RimElevation_ZeroHeightIsFlat()
        {
            Assert.AreEqual(0f, Rim(500f, 500f, 0f), 0f);
        }
    }
}
