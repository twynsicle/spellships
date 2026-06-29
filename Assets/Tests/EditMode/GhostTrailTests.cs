using NUnit.Framework;
using Spellships.UI;

namespace Spellships.Tests.EditMode
{
    public class GhostTrailTests
    {
        private const float Tol = 0.0001f;

        [Test]
        public void Step_Damage_ArmsHoldAndPinsGhostToPreHitFill()
        {
            // Full bar takes a hit: fill snaps down, ghost stays at the pre-hit fill, hold is armed
            // (then counted down once by dt this same step), and no easing happens yet.
            var prev = new GhostTrailState(1f, 1f, 0f);
            GhostTrailState next = GhostTrail.Step(prev, 0.6f, 0.1f, 1.5f, 0.6f);

            Assert.AreEqual(0.6f, next.Fraction, Tol);
            Assert.AreEqual(1f, next.Ghost, Tol);
            Assert.AreEqual(1.4f, next.HoldTimer, Tol);
        }

        [Test]
        public void Step_DuringHold_GhostStaysAndTimerCountsDown()
        {
            // While the hold is still positive the ghost does not move; only the timer ticks down.
            var prev = new GhostTrailState(0.6f, 1f, 0.5f);
            GhostTrailState next = GhostTrail.Step(prev, 0.6f, 0.2f, 1.5f, 0.6f);

            Assert.AreEqual(1f, next.Ghost, Tol);
            Assert.AreEqual(0.3f, next.HoldTimer, Tol);
        }

        [Test]
        public void Step_AfterHoldExpires_GhostEasesDown()
        {
            // Hold has elapsed (timer 0): the ghost eases toward the fill at easeSpeed.
            // EaseGhost(1.0, 0.6, dt=0.5, speed=0.6) = max(0.6, 1.0 - 0.3) = 0.7.
            var prev = new GhostTrailState(0.6f, 1f, 0f);
            GhostTrailState next = GhostTrail.Step(prev, 0.6f, 0.5f, 1.5f, 0.6f);

            Assert.AreEqual(0.7f, next.Ghost, Tol);
            Assert.AreEqual(0f, next.HoldTimer, Tol);
        }

        [Test]
        public void Step_RiseMidHold_SnapsGhostUpToFill()
        {
            // A heal mid-hold (target above the current fill) snaps the ghost up to the new fill
            // rather than trailing; the hold timer is left untouched.
            var prev = new GhostTrailState(0.5f, 0.5f, 0.8f);
            GhostTrailState next = GhostTrail.Step(prev, 0.9f, 0.1f, 1.5f, 0.6f);

            Assert.AreEqual(0.9f, next.Fraction, Tol);
            Assert.AreEqual(0.9f, next.Ghost, Tol);
            Assert.AreEqual(0.8f, next.HoldTimer, Tol);
        }

        [Test]
        public void Step_DtLargerThanHold_RollsIntoEaseWithoutNegativeArtifacts()
        {
            // A dt larger than the remaining hold drives the timer non-positive on one step (ghost
            // still held), and the next step eases. The ghost never drops below the fill.
            var armed = new GhostTrailState(0.4f, 0.8f, 0.05f);
            GhostTrailState rolled = GhostTrail.Step(armed, 0.4f, 0.2f, 1.5f, 0.6f);

            Assert.AreEqual(0.8f, rolled.Ghost, Tol, "ghost held the step the hold expired");
            Assert.LessOrEqual(rolled.HoldTimer, 0f);

            GhostTrailState eased = GhostTrail.Step(rolled, 0.4f, 0.2f, 1.5f, 0.6f);

            // EaseGhost(0.8, 0.4, dt=0.2, speed=0.6) = max(0.4, 0.8 - 0.12) = 0.68.
            Assert.AreEqual(0.68f, eased.Ghost, Tol);
            Assert.GreaterOrEqual(eased.Ghost, eased.Fraction, "ghost never eases below the fill");
        }

        [Test]
        public void Step_LargeEaseStep_StopsAtFillWithoutOvershoot()
        {
            // A huge dt past the hold would carry the ghost below the fill; it stops at the fill.
            var prev = new GhostTrailState(0.4f, 0.8f, 0f);
            GhostTrailState next = GhostTrail.Step(prev, 0.4f, 5f, 1.5f, 0.6f);

            Assert.AreEqual(0.4f, next.Ghost, Tol);
        }
    }
}
