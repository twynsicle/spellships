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
    }
}
