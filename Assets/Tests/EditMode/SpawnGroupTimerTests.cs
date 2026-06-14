using NUnit.Framework;
using Spellships.Enemies;

namespace Spellships.Tests.EditMode
{
    public class SpawnGroupTimerTests
    {
        [Test]
        public void FirstPulse_FiresOnFirstTick()
        {
            var timer = new SpawnGroupTimer(groupSize: 3, pulseInterval: 1f, groupGap: 10f);
            Assert.IsTrue(timer.Tick(0f));
        }

        [Test]
        public void Group_FiresEachPulseAtPulseInterval()
        {
            var timer = new SpawnGroupTimer(3, 1f, 10f);
            Assert.IsTrue(timer.Tick(0f));    // pulse 1
            Assert.IsFalse(timer.Tick(0.5f)); // mid pulse-interval
            Assert.IsTrue(timer.Tick(0.5f));  // pulse 2 at t=1
            Assert.IsTrue(timer.Tick(1f));    // pulse 3 at t=2 (group complete)
        }

        [Test]
        public void AfterGroup_WaitsGroupGapBeforeNextGroup()
        {
            var timer = new SpawnGroupTimer(2, 1f, 10f);
            Assert.IsTrue(timer.Tick(0f));  // pulse 1
            Assert.IsTrue(timer.Tick(1f));  // pulse 2 (group done)
            Assert.IsFalse(timer.Tick(9f)); // 9s into the 10s gap
            Assert.IsTrue(timer.Tick(1f));  // 10s reached -> next group's first pulse
        }

        [Test]
        public void DoesNotFire_BeforePulseInterval()
        {
            var timer = new SpawnGroupTimer(3, 1f, 10f);
            timer.Tick(0f);                   // pulse 1
            Assert.IsFalse(timer.Tick(0.9f)); // before the 1s pulse interval
        }
    }
}
