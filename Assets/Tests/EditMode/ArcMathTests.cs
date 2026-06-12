using System;
using NUnit.Framework;
using Spellships.Combat;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    public class ArcMathTests
    {
        private const float Gravity = 9.81f;

        [Test]
        public void LaunchVelocity_LaunchesUpward()
        {
            Vector3 velocity = ArcMath.LaunchVelocity(Vector3.zero, new Vector3(20f, 0f, 0f), 12f, Gravity);

            Assert.Greater(velocity.y, 0f);
        }

        [Test]
        public void LaunchVelocity_HorizontalPointsAtTarget()
        {
            Vector3 velocity = ArcMath.LaunchVelocity(Vector3.zero, new Vector3(15f, 0f, -10f), 12f, Gravity);

            // Horizontal velocity should share the sign of the ground displacement.
            Assert.Greater(velocity.x, 0f);
            Assert.Less(velocity.z, 0f);
        }

        [Test]
        public void LaunchVelocity_LandsOnTarget_LevelGround()
        {
            AssertLandsNearTarget(new Vector3(0f, 0f, 0f), new Vector3(30f, 0f, 0f), arcHeight: 10f);
        }

        [Test]
        public void LaunchVelocity_LandsOnTarget_UnevenGround()
        {
            AssertLandsNearTarget(new Vector3(0f, 2f, 0f), new Vector3(20f, 0f, 8f), arcHeight: 14f);
        }

        private static void AssertLandsNearTarget(Vector3 origin, Vector3 target, float arcHeight)
        {
            Vector3 velocity = ArcMath.LaunchVelocity(origin, target, arcHeight, Gravity);

            // Solve for the time the shell falls back to the target height (larger root).
            float a = -0.5f * Gravity;
            float b = velocity.y;
            float c = origin.y - target.y;
            float discriminant = b * b - 4f * a * c;
            Assert.GreaterOrEqual(discriminant, 0f, "trajectory never reaches target height");

            float root = Mathf.Sqrt(discriminant);
            float landingTime = Mathf.Max((-b + root) / (2f * a), (-b - root) / (2f * a));

            Vector3 landing = origin + velocity * landingTime;
            landing.y += a * landingTime * landingTime; // apply -0.5 g t^2 to the vertical

            Assert.AreEqual(target.x, landing.x, 0.1f);
            Assert.AreEqual(target.z, landing.z, 0.1f);
            Assert.AreEqual(target.y, landing.y, 0.1f);
        }
    }
}
