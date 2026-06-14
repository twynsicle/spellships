using NUnit.Framework;
using Spellships.Enemies;

namespace Spellships.Tests.EditMode
{
    public class LaneAssignmentTests
    {
        [Test]
        public void Next_WrapsAroundLaneCount()
        {
            Assert.AreEqual(1, LaneCursor.Next(0, 3));
            Assert.AreEqual(2, LaneCursor.Next(1, 3));
            Assert.AreEqual(0, LaneCursor.Next(2, 3));
        }

        [Test]
        public void Next_HandlesNoLanes()
        {
            Assert.AreEqual(0, LaneCursor.Next(0, 0));
        }
    }
}
