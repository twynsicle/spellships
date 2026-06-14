using NUnit.Framework;
using Spellships.Ship;

namespace Spellships.Tests.EditMode
{
    public class PushbackMathTests
    {
        [Test]
        public void Force_ZeroWhileInsideStartDistance()
        {
            Assert.AreEqual(0f, PushbackMath.Force(-5f, 0.5f, 40f, 60f), 0.0001f);
            Assert.AreEqual(0f, PushbackMath.Force(0.5f, 0.5f, 40f, 60f), 0.0001f);
        }

        [Test]
        public void Force_RampsWithIntrusion()
        {
            // intrusion = 1.5 - 0.5 = 1 metre -> 1 * forceGain(40)
            Assert.AreEqual(40f, PushbackMath.Force(1.5f, 0.5f, 40f, 60f), 0.0001f);
        }

        [Test]
        public void Force_SaturatesAtMax()
        {
            Assert.AreEqual(60f, PushbackMath.Force(100f, 0.5f, 40f, 60f), 0.0001f);
        }
    }
}
