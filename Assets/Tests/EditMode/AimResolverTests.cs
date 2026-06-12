using NUnit.Framework;
using Spellships.Combat;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    public class AimResolverTests
    {
        [Test]
        public void RayToGround_StraightDown_HitsBelowOrigin()
        {
            var ray = new Ray(new Vector3(3f, 10f, 7f), Vector3.down);

            bool hit = AimResolver.RayToGround(ray, groundY: 0f, out Vector3 point);

            Assert.IsTrue(hit);
            Assert.AreEqual(3f, point.x, 0.0001f);
            Assert.AreEqual(0f, point.y, 0.0001f);
            Assert.AreEqual(7f, point.z, 0.0001f);
        }

        [Test]
        public void RayToGround_AngledDown_IntersectsForward()
        {
            // From 10 up, heading down at 45 degrees in +Z: travels 10 in Z to reach y=0.
            var ray = new Ray(new Vector3(0f, 10f, 0f), new Vector3(0f, -1f, 1f).normalized);

            bool hit = AimResolver.RayToGround(ray, 0f, out Vector3 point);

            Assert.IsTrue(hit);
            Assert.AreEqual(0f, point.y, 0.0001f);
            Assert.AreEqual(10f, point.z, 0.001f);
        }

        [Test]
        public void RayToGround_PointingUp_Misses()
        {
            var ray = new Ray(new Vector3(0f, 10f, 0f), Vector3.up);

            Assert.IsFalse(AimResolver.RayToGround(ray, 0f, out _));
        }

        [Test]
        public void RayToGround_ParallelToPlane_Misses()
        {
            var ray = new Ray(new Vector3(0f, 10f, 0f), Vector3.forward);

            Assert.IsFalse(AimResolver.RayToGround(ray, 0f, out _));
        }
    }
}
