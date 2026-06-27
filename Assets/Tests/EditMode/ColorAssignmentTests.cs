using NUnit.Framework;
using Spellships.Session;

namespace Spellships.Tests.EditMode
{
    public class ColorAssignmentTests
    {
        private const int Palette = 3;

        [Test]
        public void IsColorTaken_ReflectsTheTakenList()
        {
            int[] taken = { 0, 2 };
            Assert.IsTrue(ColorAssignment.IsColorTaken(0, taken));
            Assert.IsFalse(ColorAssignment.IsColorTaken(1, taken));
            Assert.IsTrue(ColorAssignment.IsColorTaken(2, taken));
        }

        [Test]
        public void FirstFreeColor_ReturnsLowestFree_OrMinusOneWhenFull()
        {
            Assert.AreEqual(0, ColorAssignment.FirstFreeColor(new int[0], Palette));
            Assert.AreEqual(1, ColorAssignment.FirstFreeColor(new[] { 0 }, Palette));
            Assert.AreEqual(2, ColorAssignment.FirstFreeColor(new[] { 1, 0 }, Palette));
            Assert.AreEqual(-1, ColorAssignment.FirstFreeColor(new[] { 0, 1, 2 }, Palette));
        }

        [Test]
        public void ResolveUniqueColor_KeepsRequestedWhenFree()
        {
            Assert.AreEqual(2, ColorAssignment.ResolveUniqueColor(2, new[] { 0 }, Palette));
        }

        [Test]
        public void ResolveUniqueColor_FallsBackToLowestFreeWhenRequestedTaken()
        {
            Assert.AreEqual(1, ColorAssignment.ResolveUniqueColor(0, new[] { 0, 2 }, Palette));
        }

        [Test]
        public void ResolveUniqueColor_ClampsRequestThenResolves()
        {
            // Requested 99 clamps to 2; 2 is free here, so it stays.
            Assert.AreEqual(2, ColorAssignment.ResolveUniqueColor(99, new[] { 0 }, Palette));
        }

        [Test]
        public void ResolveUniqueColor_WhenFull_ReturnsClampedRequestNotMinusOne()
        {
            Assert.AreEqual(1, ColorAssignment.ResolveUniqueColor(1, new[] { 0, 1, 2 }, Palette));
        }

        [Test]
        public void ResolveUniqueColor_PersistedColourCollides_SwitchesToAvailable()
        {
            // A returning player's saved colour (1) is already used by a team-mate, but the team has
            // room: they get the lowest free colour instead of a duplicate.
            Assert.AreEqual(0, ColorAssignment.ResolveUniqueColor(1, new[] { 1 }, Palette));
        }
    }
}
