using NUnit.Framework;
using Spellships.Combat;

namespace Spellships.Tests.EditMode
{
    public class AbilityTimersTests
    {
        [Test]
        public void Begin_WithActiveDuration_EntersActivePhase()
        {
            AbilityTimer timer = AbilityTimer.Ready().Begin(100d, activeDuration: 5f, cooldown: 10f);

            Assert.AreEqual(AbilityPhase.Active, timer.Phase);
            Assert.AreEqual(105d, timer.PhaseEnd, 0.0001d);
            Assert.AreEqual(5f, timer.Total, 0.0001f);
        }

        [Test]
        public void Begin_WithoutActiveDuration_GoesStraightToCooling()
        {
            AbilityTimer timer = AbilityTimer.Ready().Begin(100d, activeDuration: 0f, cooldown: 15f);

            Assert.AreEqual(AbilityPhase.Cooling, timer.Phase);
            Assert.AreEqual(115d, timer.PhaseEnd, 0.0001d);
        }

        [Test]
        public void Advance_WhileActive_DoesNotChange()
        {
            AbilityTimer timer = AbilityTimer.Ready().Begin(100d, 5f, 10f);

            bool changed = timer.Advance(103d, cooldown: 10f, out AbilityTimer next);

            Assert.IsFalse(changed);
            Assert.AreEqual(AbilityPhase.Active, next.Phase);
        }

        [Test]
        public void Advance_AfterActiveEnds_RollsIntoCooling()
        {
            AbilityTimer timer = AbilityTimer.Ready().Begin(100d, 5f, 10f);

            bool changed = timer.Advance(105d, cooldown: 10f, out AbilityTimer next);

            Assert.IsTrue(changed);
            Assert.AreEqual(AbilityPhase.Cooling, next.Phase);
            // Cooldown chains off the active end (105 + 10), not the sample time.
            Assert.AreEqual(115d, next.PhaseEnd, 0.0001d);
            Assert.AreEqual(10f, next.Total, 0.0001f);
        }

        [Test]
        public void Advance_AfterCoolingEnds_ReturnsToReady()
        {
            AbilityTimer cooling = AbilityTimer.Ready().Begin(100d, 0f, 15f);

            bool changed = cooling.Advance(115d, cooldown: 15f, out AbilityTimer next);

            Assert.IsTrue(changed);
            Assert.AreEqual(AbilityPhase.Ready, next.Phase);
            Assert.IsTrue(next.IsReady);
        }

        [Test]
        public void Advance_WhenReady_DoesNothing()
        {
            AbilityTimer ready = AbilityTimer.Ready();

            bool changed = ready.Advance(200d, 10f, out AbilityTimer next);

            Assert.IsFalse(changed);
            Assert.AreEqual(AbilityPhase.Ready, next.Phase);
        }

        [Test]
        public void Fraction_AndRemaining_TrackMidPhase()
        {
            AbilityTimer timer = AbilityTimer.Ready().Begin(100d, 0f, 10f); // cooling ends at 110

            Assert.AreEqual(4f, timer.Remaining(106d), 0.0001f);
            Assert.AreEqual(0.4f, timer.Fraction(106d), 0.0001f);
        }

        [Test]
        public void Fraction_ClampsToZeroWhenElapsed()
        {
            AbilityTimer timer = AbilityTimer.Ready().Begin(100d, 0f, 10f);

            Assert.AreEqual(0f, timer.Fraction(200d), 0.0001f);
            Assert.AreEqual(0f, timer.Remaining(200d), 0.0001f);
        }
    }
}
