using NUnit.Framework;
using Spellships.Enemies;

namespace Spellships.Tests.EditMode
{
    public class SpawnTimerTests
    {
        [Test]
        public void DoesNotFire_BeforeInterval()
        {
            var timer = new SpawnTimer(1f);
            Assert.IsFalse(timer.Tick(0.5f));
        }

        [Test]
        public void Fires_WhenIntervalReached()
        {
            var timer = new SpawnTimer(1f);
            Assert.IsTrue(timer.Tick(1f));
        }

        [Test]
        public void AccumulatesAcrossTicks()
        {
            var timer = new SpawnTimer(1f);
            Assert.IsFalse(timer.Tick(0.6f));
            Assert.IsTrue(timer.Tick(0.6f)); // 1.2 total crosses the interval
        }

        [Test]
        public void CarriesRemainder_AfterFiring()
        {
            var timer = new SpawnTimer(1f);
            timer.Tick(1.2f);          // fires, leaves 0.2 banked
            Assert.IsFalse(timer.Tick(0.5f)); // 0.7 < 1
            Assert.IsTrue(timer.Tick(0.5f));  // 1.2 again -> fires
        }

        [Test]
        public void FiresAtMostOncePerTick_OnLargeDelta()
        {
            var timer = new SpawnTimer(1f);
            Assert.IsTrue(timer.Tick(5f)); // single true, not five
        }
    }
}
