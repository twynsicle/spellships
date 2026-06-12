using NUnit.Framework;
using Spellships.Combat;

namespace Spellships.Tests.EditMode
{
    public class HealthMathTests
    {
        [Test]
        public void ApplyDamage_SubtractsAmount()
        {
            Assert.AreEqual(70f, HealthMath.ApplyDamage(100f, 30f, 100f), 0.0001f);
        }

        [Test]
        public void ApplyDamage_FloorsAtZero()
        {
            Assert.AreEqual(0f, HealthMath.ApplyDamage(10f, 30f, 100f), 0.0001f);
        }

        [Test]
        public void ApplyDamage_NeverExceedsMax()
        {
            // Negative damage (e.g. a heal) must not push health above the cap.
            Assert.AreEqual(100f, HealthMath.ApplyDamage(100f, -50f, 100f), 0.0001f);
        }

        [Test]
        public void IsDead_TrueAtZero()
        {
            Assert.IsTrue(HealthMath.IsDead(0f));
        }

        [Test]
        public void IsDead_FalseWhenPositive()
        {
            Assert.IsFalse(HealthMath.IsDead(1f));
        }
    }
}
