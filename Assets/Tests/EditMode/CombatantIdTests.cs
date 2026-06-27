using NUnit.Framework;
using Spellships.Combat;

namespace Spellships.Tests.EditMode
{
    public class CombatantIdTests
    {
        [Test]
        public void None_CreditsNobody()
        {
            Assert.IsFalse(CombatantId.None.IsValid);
            Assert.AreEqual(AttackerKind.None, CombatantId.None.Kind);
        }

        [Test]
        public void Player_CarriesClientIdAndTeam()
        {
            CombatantId id = CombatantId.Player(7, Team.Enemy);

            Assert.IsTrue(id.IsValid);
            Assert.AreEqual(AttackerKind.Player, id.Kind);
            Assert.AreEqual(7ul, id.ClientId);
            Assert.AreEqual(Team.Enemy, id.Team);
        }

        [Test]
        public void CreepAndTower_CarryTeamAndCreditByTeam()
        {
            CombatantId creep = CombatantId.Creep(Team.Friendly);
            CombatantId tower = CombatantId.Tower(Team.Enemy);

            Assert.IsTrue(creep.IsValid);
            Assert.AreEqual(AttackerKind.Creep, creep.Kind);
            Assert.AreEqual(Team.Friendly, creep.Team);

            Assert.IsTrue(tower.IsValid);
            Assert.AreEqual(AttackerKind.Tower, tower.Kind);
            Assert.AreEqual(Team.Enemy, tower.Team);
        }

        [Test]
        public void Equals_DistinguishesKindTeamAndClientId()
        {
            Assert.AreEqual(CombatantId.Player(1, Team.Friendly), CombatantId.Player(1, Team.Friendly));

            // Different client id, team, or actor kind are all distinct.
            Assert.AreNotEqual(CombatantId.Player(1, Team.Friendly), CombatantId.Player(2, Team.Friendly));
            Assert.AreNotEqual(CombatantId.Player(1, Team.Friendly), CombatantId.Player(1, Team.Enemy));
            Assert.AreNotEqual(CombatantId.Creep(Team.Friendly), CombatantId.Tower(Team.Friendly));
            Assert.AreNotEqual(CombatantId.Creep(Team.Friendly), CombatantId.Creep(Team.Enemy));
        }
    }
}
