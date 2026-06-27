using NUnit.Framework;
using Spellships.Combat;
using Spellships.Session;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    public class TeamColorsTests
    {
        [Test]
        public void ColorFor_EachIndexOnATeam_IsDistinct()
        {
            Color a = TeamColors.ColorFor(Team.Friendly, 0);
            Color b = TeamColors.ColorFor(Team.Friendly, 1);
            Color c = TeamColors.ColorFor(Team.Friendly, 2);

            Assert.AreNotEqual(a, b);
            Assert.AreNotEqual(b, c);
            Assert.AreNotEqual(a, c);
        }

        [Test]
        public void ColorFor_FriendlyAndEnemy_DifferAtEveryIndex()
        {
            for (int i = 0; i < TeamColors.PaletteSize; i++)
            {
                Assert.AreNotEqual(TeamColors.ColorFor(Team.Friendly, i), TeamColors.ColorFor(Team.Enemy, i));
            }
        }

        [Test]
        public void ColorFor_OutOfRangeIndex_ClampsIntoPalette()
        {
            Assert.AreEqual(TeamColors.ColorFor(Team.Enemy, 0), TeamColors.ColorFor(Team.Enemy, -5));
            Assert.AreEqual(
                TeamColors.ColorFor(Team.Enemy, TeamColors.PaletteSize - 1),
                TeamColors.ColorFor(Team.Enemy, 99));
        }
    }
}
