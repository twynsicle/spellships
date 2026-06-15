using NUnit.Framework;
using Spellships.Ship;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    public class KeelMathTests
    {
        [Test]
        public void ApplyGrip_ZeroVelocityStaysZero()
        {
            Vector3 result = KeelMath.ApplyGrip(Vector3.zero, Vector3.forward, 8f, 0f, 0.02f);
            Assert.AreEqual(0f, result.magnitude, 0.0001f);
        }

        [Test]
        public void ApplyGrip_DegenerateForwardReturnsInput()
        {
            Vector3 velocity = new Vector3(3f, 0f, 4f);
            Vector3 result = KeelMath.ApplyGrip(velocity, Vector3.zero, 8f, 2f, 0.02f);
            Assert.AreEqual(velocity, result);
        }

        [Test]
        public void ApplyGrip_PreservesForwardWhenNoForwardDrag()
        {
            Vector3 result = KeelMath.ApplyGrip(Vector3.forward * 5f, Vector3.forward, 10f, 0f, 0.02f);
            Assert.AreEqual(5f, result.z, 0.0001f);
            Assert.AreEqual(0f, result.x, 0.0001f);
        }

        [Test]
        public void ApplyGrip_DecaysLateralByExponential()
        {
            // Pure sideways velocity, forward is +Z: lateral retains exp(-grip*dt).
            Vector3 result = KeelMath.ApplyGrip(Vector3.right, Vector3.forward, 10f, 0f, 0.02f);
            Assert.AreEqual(Mathf.Exp(-0.2f), result.x, 0.0001f);
            Assert.AreEqual(0f, result.z, 0.0001f);
        }

        [Test]
        public void ApplyGrip_DampsLateralMoreThanForward()
        {
            // Mixed (1,0,1), forward +Z: forward kept (no drag), lateral shrunk into (0,1).
            Vector3 result = KeelMath.ApplyGrip(new Vector3(1f, 0f, 1f), Vector3.forward, 10f, 0f, 0.02f);
            Assert.AreEqual(1f, result.z, 0.0001f);
            Assert.Less(result.x, 1f);
            Assert.Greater(result.x, 0f);
        }

        [Test]
        public void ApplyGrip_IsFrameRateIndependent()
        {
            Vector3 velocity = new Vector3(2f, 0f, 3f);
            Vector3 oneStep = KeelMath.ApplyGrip(velocity, Vector3.forward, 9f, 1.5f, 0.04f);
            Vector3 twoSteps = KeelMath.ApplyGrip(
                KeelMath.ApplyGrip(velocity, Vector3.forward, 9f, 1.5f, 0.02f),
                Vector3.forward, 9f, 1.5f, 0.02f);
            Assert.AreEqual(twoSteps.x, oneStep.x, 0.0001f);
            Assert.AreEqual(twoSteps.z, oneStep.z, 0.0001f);
        }

        [Test]
        public void ApplyGrip_NegativeGripDoesNotAmplify()
        {
            Vector3 velocity = new Vector3(5f, 0f, 5f);
            Vector3 result = KeelMath.ApplyGrip(velocity, Vector3.forward, -100f, -100f, 0.02f);
            Assert.LessOrEqual(result.magnitude, velocity.magnitude + 0.0001f);
            Assert.AreEqual(velocity.x, result.x, 0.0001f);
            Assert.AreEqual(velocity.z, result.z, 0.0001f);
        }
    }
}
