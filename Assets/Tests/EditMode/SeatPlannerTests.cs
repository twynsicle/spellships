using System.Collections.Generic;
using NUnit.Framework;
using Spellships.Combat;
using Spellships.Session;

namespace Spellships.Tests.EditMode
{
    public class SeatPlannerTests
    {
        private const int PerTeam = 3;

        private static int CountTeam(List<Seat> seats, Team team, bool ai)
        {
            int n = 0;
            foreach (Seat s in seats)
            {
                if (s.Team == team && s.IsAI == ai)
                {
                    n++;
                }
            }

            return n;
        }

        private static void AssertUniqueColours(List<Seat> seats, Team team)
        {
            HashSet<int> seen = new HashSet<int>();
            foreach (Seat s in seats)
            {
                if (s.Team != team)
                {
                    continue;
                }

                Assert.IsTrue(seen.Add(s.ColorIndex), $"duplicate colour {s.ColorIndex} on {team}");
            }
        }

        [Test]
        public void Plan_NoRealPlayers_FillsBothTeamsWithAi()
        {
            List<Seat> seats = SeatPlanner.Plan(new List<RosterEntry>(), PerTeam);

            Assert.AreEqual(PerTeam * 2, seats.Count);
            Assert.AreEqual(PerTeam, CountTeam(seats, Team.Friendly, ai: true));
            Assert.AreEqual(PerTeam, CountTeam(seats, Team.Enemy, ai: true));
            AssertUniqueColours(seats, Team.Friendly);
            AssertUniqueColours(seats, Team.Enemy);
        }

        [Test]
        public void Plan_FullRoster_HasNoAi_AndKeepsColours()
        {
            List<RosterEntry> roster = new List<RosterEntry>
            {
                new RosterEntry(Team.Friendly, 2, 10),
                new RosterEntry(Team.Friendly, 0, 11),
                new RosterEntry(Team.Friendly, 1, 12),
                new RosterEntry(Team.Enemy, 1, 20),
                new RosterEntry(Team.Enemy, 2, 21),
                new RosterEntry(Team.Enemy, 0, 22),
            };

            List<Seat> seats = SeatPlanner.Plan(roster, PerTeam);

            Assert.AreEqual(6, seats.Count);
            Assert.AreEqual(0, CountTeam(seats, Team.Friendly, ai: true));
            Assert.AreEqual(0, CountTeam(seats, Team.Enemy, ai: true));
            Seat first = seats.Find(s => s.ClientId == 10);
            Assert.AreEqual(2, first.ColorIndex);
            Assert.IsFalse(first.IsAI);
        }

        [Test]
        public void Plan_UnevenTeams_FillsEachTeamToPerTeam()
        {
            List<RosterEntry> roster = new List<RosterEntry>
            {
                new RosterEntry(Team.Friendly, 0, 10),
                new RosterEntry(Team.Friendly, 1, 11),
                new RosterEntry(Team.Enemy, 0, 20),
            };

            List<Seat> seats = SeatPlanner.Plan(roster, PerTeam);

            Assert.AreEqual(2, CountTeam(seats, Team.Friendly, ai: false));
            Assert.AreEqual(1, CountTeam(seats, Team.Friendly, ai: true));
            Assert.AreEqual(1, CountTeam(seats, Team.Enemy, ai: false));
            Assert.AreEqual(2, CountTeam(seats, Team.Enemy, ai: true));
            AssertUniqueColours(seats, Team.Friendly);
            AssertUniqueColours(seats, Team.Enemy);
        }

        [Test]
        public void Plan_ColourCollisionOnTeam_ResolvesToFree()
        {
            List<RosterEntry> roster = new List<RosterEntry>
            {
                new RosterEntry(Team.Friendly, 1, 10),
                new RosterEntry(Team.Friendly, 1, 11), // same colour as 10 — must be reassigned
            };

            List<Seat> seats = SeatPlanner.Plan(roster, PerTeam);

            AssertUniqueColours(seats, Team.Friendly);
            Seat keeper = seats.Find(s => s.ClientId == 10);
            Seat moved = seats.Find(s => s.ClientId == 11);
            Assert.AreEqual(1, keeper.ColorIndex);
            Assert.AreNotEqual(1, moved.ColorIndex);
        }

        [Test]
        public void Plan_RealPlayersSeatedBeforeAi_WithinATeam()
        {
            List<RosterEntry> roster = new List<RosterEntry>
            {
                new RosterEntry(Team.Friendly, 0, 10),
            };

            List<Seat> seats = SeatPlanner.Plan(roster, PerTeam);

            List<Seat> friendly = seats.FindAll(s => s.Team == Team.Friendly);
            Assert.AreEqual(PerTeam, friendly.Count);
            Assert.IsFalse(friendly[0].IsAI);
            Assert.AreEqual(10ul, friendly[0].ClientId);
            for (int i = 1; i < friendly.Count; i++)
            {
                Assert.IsTrue(friendly[i].IsAI);
            }
        }
    }
}
