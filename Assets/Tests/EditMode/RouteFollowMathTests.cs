using NUnit.Framework;
using Spellships.Enemies;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    public class RouteFollowMathTests
    {
        [Test]
        public void Advance_StepsTowardTarget()
        {
            Vector2 next = RouteFollowMath.Advance(Vector2.zero, new Vector2(10f, 0f), 3f, out bool arrived);
            Assert.IsFalse(arrived);
            Assert.AreEqual(3f, next.x, 0.0001f);
            Assert.AreEqual(0f, next.y, 0.0001f);
        }

        [Test]
        public void Advance_SnapsWhenWithinStep()
        {
            Vector2 next = RouteFollowMath.Advance(Vector2.zero, new Vector2(2f, 0f), 3f, out bool arrived);
            Assert.IsTrue(arrived);
            Assert.AreEqual(new Vector2(2f, 0f), next);
        }

        [Test]
        public void StartIndex_DependsOnDirection()
        {
            Assert.AreEqual(0, RouteFollowMath.StartIndex(1, 5));
            Assert.AreEqual(4, RouteFollowMath.StartIndex(-1, 5));
        }

        [Test]
        public void NextIndex_ClampsAtEnds()
        {
            Assert.AreEqual(1, RouteFollowMath.NextIndex(0, 1, 5));
            Assert.AreEqual(4, RouteFollowMath.NextIndex(4, 1, 5));
            Assert.AreEqual(3, RouteFollowMath.NextIndex(4, -1, 5));
            Assert.AreEqual(0, RouteFollowMath.NextIndex(0, -1, 5));
        }

        [Test]
        public void AtEnd_RespectsDirection()
        {
            Assert.IsTrue(RouteFollowMath.AtEnd(4, 1, 5));
            Assert.IsFalse(RouteFollowMath.AtEnd(0, 1, 5));
            Assert.IsTrue(RouteFollowMath.AtEnd(0, -1, 5));
            Assert.IsFalse(RouteFollowMath.AtEnd(4, -1, 5));
        }
    }
}
