using NUnit.Framework;
using Spellships.Ship;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    public class ShipInputTests
    {
        [Test]
        public void MapsMoveVectorToThrottleAndTurn()
        {
            // Move.x -> Turn (A/D), Move.y -> Throttle (W/S).
            var state = ShipInput.FromMove(new Vector2(0.3f, 0.7f));
            Assert.AreEqual(0.3f, state.Turn, 0.0001f);
            Assert.AreEqual(0.7f, state.Throttle, 0.0001f);
        }

        [Test]
        public void ZeroInput_ProducesZeroState()
        {
            var state = ShipInput.FromMove(Vector2.zero);
            Assert.AreEqual(0f, state.Turn, 0.0001f);
            Assert.AreEqual(0f, state.Throttle, 0.0001f);
        }

        [Test]
        public void ReverseAndLeft_AreNegative()
        {
            var state = ShipInput.FromMove(new Vector2(-1f, -1f));
            Assert.AreEqual(-1f, state.Turn, 0.0001f);
            Assert.AreEqual(-1f, state.Throttle, 0.0001f);
        }
    }
}
