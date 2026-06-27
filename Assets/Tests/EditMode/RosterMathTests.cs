using NUnit.Framework;
using Spellships.Combat;
using Spellships.Session;

namespace Spellships.Tests.EditMode
{
    public class RosterMathTests
    {
        [Test]
        public void AiNeededForTeam_FillsUpToPerTeam()
        {
            Assert.AreEqual(3, RosterMath.AiNeededForTeam(0, 3));
            Assert.AreEqual(2, RosterMath.AiNeededForTeam(1, 3));
            Assert.AreEqual(0, RosterMath.AiNeededForTeam(3, 3));
        }

        [Test]
        public void AiNeededForTeam_NeverNegative_WhenOverFull()
        {
            Assert.AreEqual(0, RosterMath.AiNeededForTeam(5, 3));
        }

        [Test]
        public void SmallerTeam_PrefersFewerPlayers_FriendlyOnTie()
        {
            Assert.AreEqual(Team.Friendly, RosterMath.SmallerTeam(0, 0));
            Assert.AreEqual(Team.Friendly, RosterMath.SmallerTeam(1, 1));
            Assert.AreEqual(Team.Enemy, RosterMath.SmallerTeam(1, 0));
            Assert.AreEqual(Team.Friendly, RosterMath.SmallerTeam(0, 1));
            Assert.AreEqual(Team.Enemy, RosterMath.SmallerTeam(2, 1));
        }

        [Test]
        public void TeamHasRoom_TrueBelowCapacity_FalseAtOrAbove()
        {
            Assert.IsTrue(RosterMath.TeamHasRoom(0, 3));
            Assert.IsTrue(RosterMath.TeamHasRoom(2, 3));
            Assert.IsFalse(RosterMath.TeamHasRoom(3, 3));
            Assert.IsFalse(RosterMath.TeamHasRoom(4, 3));
        }
    }
}
