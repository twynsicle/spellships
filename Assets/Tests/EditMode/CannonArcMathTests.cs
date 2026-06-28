using NUnit.Framework;
using Spellships.Combat;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    public class CannonArcMathTests
    {
        private const float Tolerance = 1e-3f;

        [Test]
        public void SideSign_IsStarboard_WhenOffsetAlongRight()
        {
            // Mount offset to the ship's right => starboard (+1).
            Assert.AreEqual(1f, CannonArcMath.SideSign(Vector3.right * 2f, Vector3.right));
        }

        [Test]
        public void SideSign_IsPort_WhenOffsetAgainstRight()
        {
            Assert.AreEqual(-1f, CannonArcMath.SideSign(Vector3.left * 2f, Vector3.right));
        }

        [Test]
        public void BeamCenter_FacesRight_ForStarboard()
        {
            Vector3 beam = CannonArcMath.BeamCenter(Vector3.right, 1f);
            Assert.That(Vector3.Distance(beam, Vector3.right), Is.LessThan(Tolerance));
        }

        [Test]
        public void BeamCenter_FacesLeft_ForPort()
        {
            Vector3 beam = CannonArcMath.BeamCenter(Vector3.right, -1f);
            Assert.That(Vector3.Distance(beam, Vector3.left), Is.LessThan(Tolerance));
        }

        [Test]
        public void BeamCenter_IsHorizontalAndNormalized_FromASlopedRight()
        {
            Vector3 beam = CannonArcMath.BeamCenter(new Vector3(1f, 5f, 0f), 1f);
            Assert.AreEqual(0f, beam.y, Tolerance);
            Assert.AreEqual(1f, beam.magnitude, Tolerance);
        }

        [Test]
        public void InArc_True_OnTheBeam()
        {
            Assert.IsTrue(CannonArcMath.InArc(Vector3.right, Vector3.right * 10f, 65f));
        }

        [Test]
        public void InArc_True_JustInsideTheEdge()
        {
            Vector3 toTarget = Quaternion.AngleAxis(64f, Vector3.up) * Vector3.right;
            Assert.IsTrue(CannonArcMath.InArc(Vector3.right, toTarget, 65f));
        }

        [Test]
        public void InArc_False_JustOutsideTheEdge()
        {
            Vector3 toTarget = Quaternion.AngleAxis(66f, Vector3.up) * Vector3.right;
            Assert.IsFalse(CannonArcMath.InArc(Vector3.right, toTarget, 65f));
        }

        [Test]
        public void InArc_False_OverTheBowAndStern()
        {
            // A starboard gun (beam = +x) can't bear dead ahead (+z) or astern (-z).
            Assert.IsFalse(CannonArcMath.InArc(Vector3.right, Vector3.forward, 65f));
            Assert.IsFalse(CannonArcMath.InArc(Vector3.right, Vector3.back, 65f));
        }

        [Test]
        public void InArc_False_ForDegenerateDirection()
        {
            Assert.IsFalse(CannonArcMath.InArc(Vector3.right, Vector3.zero, 65f));
            Assert.IsFalse(CannonArcMath.InArc(Vector3.right, Vector3.up, 65f));
        }

        [Test]
        public void InArc_IgnoresVerticalComponent()
        {
            // A target above the beam line is still in-arc once flattened.
            Vector3 toTarget = new Vector3(10f, 50f, 0f);
            Assert.IsTrue(CannonArcMath.InArc(Vector3.right, toTarget, 65f));
        }

        [Test]
        public void ClampToArc_LeavesAnInArcHeadingUnchanged()
        {
            Vector3 desired = (Quaternion.AngleAxis(30f, Vector3.up) * Vector3.right).normalized;
            Vector3 clamped = CannonArcMath.ClampToArc(Vector3.right, desired, 65f);
            Assert.That(Vector3.Distance(clamped, desired), Is.LessThan(Tolerance));
        }

        [Test]
        public void ClampToArc_ClampsAnOutOfArcHeadingToTheEdge()
        {
            Vector3 desired = Quaternion.AngleAxis(120f, Vector3.up) * Vector3.right;
            Vector3 clamped = CannonArcMath.ClampToArc(Vector3.right, desired, 65f);
            Vector3 edge = Quaternion.AngleAxis(65f, Vector3.up) * Vector3.right;
            Assert.That(Vector3.Distance(clamped, edge), Is.LessThan(Tolerance));
        }

        [Test]
        public void ClampToArc_ClampsToTheNearEdge_OnEitherSide()
        {
            Vector3 desired = Quaternion.AngleAxis(-120f, Vector3.up) * Vector3.right;
            Vector3 clamped = CannonArcMath.ClampToArc(Vector3.right, desired, 65f);
            Vector3 edge = Quaternion.AngleAxis(-65f, Vector3.up) * Vector3.right;
            Assert.That(Vector3.Distance(clamped, edge), Is.LessThan(Tolerance));
        }

        [Test]
        public void YawStep_ReachesTarget_WhenStepExceedsError()
        {
            Vector3 desired = Quaternion.AngleAxis(10f, Vector3.up) * Vector3.right;
            float step = CannonArcMath.YawStep(Vector3.right, desired, 90f, out float remaining);
            Assert.AreEqual(10f, step, Tolerance);
            Assert.AreEqual(0f, remaining, Tolerance);
        }

        [Test]
        public void YawStep_CapsTheStep_AndReportsRemainingError()
        {
            Vector3 desired = Quaternion.AngleAxis(40f, Vector3.up) * Vector3.right;
            float step = CannonArcMath.YawStep(Vector3.right, desired, 15f, out float remaining);
            Assert.AreEqual(15f, step, Tolerance);
            Assert.AreEqual(25f, remaining, Tolerance);
        }

        [Test]
        public void YawStep_StepsTheRightWay_ForANegativeError()
        {
            Vector3 desired = Quaternion.AngleAxis(-40f, Vector3.up) * Vector3.right;
            float step = CannonArcMath.YawStep(Vector3.right, desired, 15f, out float remaining);
            Assert.AreEqual(-15f, step, Tolerance);
            Assert.AreEqual(25f, remaining, Tolerance);
        }
    }
}
