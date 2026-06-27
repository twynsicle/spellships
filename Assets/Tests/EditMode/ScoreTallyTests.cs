using NUnit.Framework;
using Spellships.Combat;
using Spellships.Session;

namespace Spellships.Tests.EditMode
{
    public class ScoreTallyTests
    {
        [Test]
        public void Categorize_MapsVictimKindToColumn()
        {
            Assert.AreEqual(KillCategory.Player, ScoreTally.Categorize(CombatantKind.Ship));
            Assert.AreEqual(KillCategory.Creep, ScoreTally.Categorize(CombatantKind.Unit));
            Assert.AreEqual(KillCategory.Tower, ScoreTally.Categorize(CombatantKind.Turret));
            Assert.AreEqual(KillCategory.None, ScoreTally.Categorize(CombatantKind.Structure));
        }

        [Test]
        public void Add_IncrementsTheMatchingColumn()
        {
            PlayerScore s = new PlayerScore(0, 0, 0)
                .Add(KillCategory.Player)
                .Add(KillCategory.Player)
                .Add(KillCategory.Creep)
                .Add(KillCategory.Tower);

            Assert.AreEqual(2, s.Players);
            Assert.AreEqual(1, s.Creeps);
            Assert.AreEqual(1, s.Towers);
        }

        [Test]
        public void Add_None_LeavesTheScoreUnchanged()
        {
            PlayerScore s = new PlayerScore(3, 2, 1).Add(KillCategory.None);

            Assert.AreEqual(3, s.Players);
            Assert.AreEqual(2, s.Creeps);
            Assert.AreEqual(1, s.Towers);
        }

        [Test]
        public void CompareShipRank_OrdersByShipsThenTowersThenCreeps()
        {
            // More enemy ships killed ranks first (sorts before), regardless of towers/creeps.
            Assert.Less(ScoreTally.CompareShipRank(3, 0, 0, 1, 9, 9), 0);
            // Tie on ships -> more towers ranks first.
            Assert.Less(ScoreTally.CompareShipRank(2, 5, 0, 2, 1, 9), 0);
            // Tie on ships and towers -> more creeps ranks first.
            Assert.Less(ScoreTally.CompareShipRank(2, 2, 7, 2, 2, 3), 0);
            // Identical ranks tie.
            Assert.AreEqual(0, ScoreTally.CompareShipRank(1, 1, 1, 1, 1, 1));
        }
    }
}
