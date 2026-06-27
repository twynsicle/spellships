using NUnit.Framework;
using Spellships.Combat;
using Spellships.Match;

namespace Spellships.Tests.EditMode
{
    public class MatchRulesTests
    {
        [Test]
        public void WinnerWhenBaseFalls_IsTheOtherTeam()
        {
            Assert.AreEqual(Team.Enemy, MatchRules.WinnerWhenBaseFalls(Team.Friendly));
            Assert.AreEqual(Team.Friendly, MatchRules.WinnerWhenBaseFalls(Team.Enemy));
        }
    }
}
