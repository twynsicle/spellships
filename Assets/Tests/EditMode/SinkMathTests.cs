using NUnit.Framework;
using Spellships.Combat;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    public class SinkMathTests
    {
        private const float Depth = 6f;
        private const float Roll = 30f;
        private const float Pitch = 20f;

        [Test]
        public void Evaluate_AtStartIsUndisturbed()
        {
            SinkPose pose = SinkMath.Evaluate(0f, 3f, Depth, Roll, Pitch);
            Assert.AreEqual(0f, pose.VerticalOffset, 0.0001f);
            Assert.AreEqual(0f, pose.Roll, 0.0001f);
            Assert.AreEqual(0f, pose.Pitch, 0.0001f);
        }

        [Test]
        public void Evaluate_BeforeStartClampsToUndisturbed()
        {
            SinkPose pose = SinkMath.Evaluate(-1f, 3f, Depth, Roll, Pitch);
            Assert.AreEqual(0f, pose.VerticalOffset, 0.0001f);
            Assert.AreEqual(0f, pose.Roll, 0.0001f);
        }

        [Test]
        public void Evaluate_AtEndReachesFullPose()
        {
            SinkPose pose = SinkMath.Evaluate(3f, 3f, Depth, Roll, Pitch);
            Assert.AreEqual(-Depth, pose.VerticalOffset, 0.0001f);
            Assert.AreEqual(Roll, pose.Roll, 0.0001f);
            Assert.AreEqual(Pitch, pose.Pitch, 0.0001f);
        }

        [Test]
        public void Evaluate_PastEndHoldsFullPose()
        {
            SinkPose pose = SinkMath.Evaluate(10f, 3f, Depth, Roll, Pitch);
            Assert.AreEqual(-Depth, pose.VerticalOffset, 0.0001f);
            Assert.AreEqual(Roll, pose.Roll, 0.0001f);
            Assert.AreEqual(Pitch, pose.Pitch, 0.0001f);
        }

        [Test]
        public void Evaluate_OnlyEverSinks()
        {
            // Vertical offset is non-positive and grows downward monotonically.
            float previous = 0f;
            for (float t = 0f; t <= 3f; t += 0.25f)
            {
                float y = SinkMath.Evaluate(t, 3f, Depth, Roll, Pitch).VerticalOffset;
                Assert.LessOrEqual(y, 0.0001f);
                Assert.LessOrEqual(y, previous + 0.0001f);
                previous = y;
            }
        }

        [Test]
        public void Evaluate_RollKeepsRequestedSign()
        {
            SinkPose right = SinkMath.Evaluate(1.5f, 3f, Depth, Roll, Pitch);
            SinkPose left = SinkMath.Evaluate(1.5f, 3f, Depth, -Roll, Pitch);
            Assert.Greater(right.Roll, 0f);
            Assert.Less(left.Roll, 0f);
            Assert.AreEqual(right.Roll, -left.Roll, 0.0001f);
        }

        [Test]
        public void Evaluate_ListsAheadOfThePlunge()
        {
            // Ease-out roll vs ease-in plunge: at the midpoint the wreck has listed past half its
            // final roll while it has dropped less than half its final depth.
            SinkPose mid = SinkMath.Evaluate(1.5f, 3f, Depth, Roll, Pitch);
            Assert.Greater(mid.Roll, Roll * 0.5f);
            Assert.Less(-mid.VerticalOffset, Depth * 0.5f);
        }

        [Test]
        public void Progress_NonPositiveDurationReadsAsSunk()
        {
            Assert.AreEqual(1f, SinkMath.Progress(0f, 0f), 0.0001f);
            Assert.AreEqual(1f, SinkMath.Progress(5f, -2f), 0.0001f);
        }
    }
}
