using NUnit.Framework;
using Spellships.UI;

namespace Spellships.Tests.EditMode
{
    public class HealthBarMathTests
    {
        [Test]
        public void Fraction_Half()
        {
            Assert.AreEqual(0.5f, HealthBarMath.Fraction(50f, 100f), 0.0001f);
        }

        [Test]
        public void Fraction_ClampsAboveMax()
        {
            Assert.AreEqual(1f, HealthBarMath.Fraction(120f, 100f), 0.0001f);
        }

        [Test]
        public void Fraction_NonPositiveMax_IsZero()
        {
            Assert.AreEqual(0f, HealthBarMath.Fraction(50f, 0f), 0.0001f);
        }

        [Test]
        public void ShouldHide_AtFullHealth()
        {
            Assert.IsTrue(HealthBarMath.ShouldHide(100f, 100f));
        }

        [Test]
        public void ShouldHide_AtZeroOrBelow()
        {
            Assert.IsTrue(HealthBarMath.ShouldHide(0f, 100f));
            Assert.IsTrue(HealthBarMath.ShouldHide(-5f, 100f));
        }

        [Test]
        public void ShouldHide_WhenPartiallyDamaged_IsFalse()
        {
            Assert.IsFalse(HealthBarMath.ShouldHide(60f, 100f));
        }

        [Test]
        public void ShouldHide_NonPositiveMax_IsTrue()
        {
            Assert.IsTrue(HealthBarMath.ShouldHide(50f, 0f));
        }

        [Test]
        public void SegmentCount_OnePerSegment()
        {
            Assert.AreEqual(4, HealthBarMath.SegmentCount(100f, 25f, 12));
            Assert.AreEqual(8, HealthBarMath.SegmentCount(200f, 25f, 12));
        }

        [Test]
        public void SegmentCount_ClampsToMax()
        {
            Assert.AreEqual(12, HealthBarMath.SegmentCount(1000f, 25f, 12));
        }

        [Test]
        public void SegmentCount_AlwaysAtLeastOne()
        {
            Assert.AreEqual(1, HealthBarMath.SegmentCount(10f, 25f, 12));
            Assert.AreEqual(1, HealthBarMath.SegmentCount(100f, 0f, 12));
        }

        [Test]
        public void EaseGhost_EasesDownTowardTarget()
        {
            // From 0.8 toward 0.4 at 0.6/s over 0.5s = 0.8 - 0.3 = 0.5 (still above target).
            Assert.AreEqual(0.5f, HealthBarMath.EaseGhost(0.8f, 0.4f, 0.5f, 0.6f), 0.0001f);
        }

        [Test]
        public void EaseGhost_DoesNotOvershootTarget()
        {
            // A large step would pass the target; it stops at the target instead.
            Assert.AreEqual(0.4f, HealthBarMath.EaseGhost(0.8f, 0.4f, 2f, 0.6f), 0.0001f);
        }

        [Test]
        public void EaseGhost_SnapsUpwardWithoutTrailing()
        {
            // No healing: a higher target snaps the ghost up immediately rather than lagging.
            Assert.AreEqual(0.9f, HealthBarMath.EaseGhost(0.5f, 0.9f, 0.5f, 0.6f), 0.0001f);
        }
    }
}
