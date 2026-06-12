using NUnit.Framework;
using Spellships.Combat;

namespace Spellships.Tests.EditMode
{
    public class ShieldMathTests
    {
        [Test]
        public void Reduce_HalvesDamage()
        {
            Assert.AreEqual(20f, ShieldMath.Reduce(40f, 0.5f), 0.0001f);
        }

        [Test]
        public void Reduce_IdentityAtOne()
        {
            Assert.AreEqual(40f, ShieldMath.Reduce(40f, 1f), 0.0001f);
        }

        [Test]
        public void Reduce_ClampsNegativeMultiplierToZero()
        {
            // A negative multiplier must not flip damage into healing.
            Assert.AreEqual(0f, ShieldMath.Reduce(40f, -2f), 0.0001f);
        }
    }
}
