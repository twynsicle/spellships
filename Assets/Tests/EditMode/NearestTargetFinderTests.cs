using NUnit.Framework;
using Spellships.Combat;
using System.Collections.Generic;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    public class NearestTargetFinderTests
    {
        // Simple stand-in for a targetable thing, so the test needs no scene.
        private class Target
        {
            public Vector3 Position;
            public Target(float x, float z) { Position = new Vector3(x, 0f, z); }
        }

        private static Vector3 PositionOf(Target t) => t.Position;

        [Test]
        public void ReturnsNull_WhenNoCandidates()
        {
            var result = NearestTargetFinder.FindNearest(Vector3.zero, new List<Target>(), 10f, PositionOf);
            Assert.IsNull(result);
        }

        [Test]
        public void ReturnsNull_WhenAllOutOfRange()
        {
            var candidates = new List<Target> { new Target(100f, 0f), new Target(0f, 50f) };
            var result = NearestTargetFinder.FindNearest(Vector3.zero, candidates, 10f, PositionOf);
            Assert.IsNull(result);
        }

        [Test]
        public void ReturnsNearest_WithinRange()
        {
            var near = new Target(2f, 0f);
            var candidates = new List<Target> { new Target(5f, 0f), near, new Target(8f, 0f) };
            var result = NearestTargetFinder.FindNearest(Vector3.zero, candidates, 10f, PositionOf);
            Assert.AreSame(near, result);
        }

        [Test]
        public void IncludesCandidate_ExactlyAtMaxRange()
        {
            var atRange = new Target(10f, 0f);
            var candidates = new List<Target> { atRange };
            var result = NearestTargetFinder.FindNearest(Vector3.zero, candidates, 10f, PositionOf);
            Assert.AreSame(atRange, result);
        }

        [Test]
        public void Filter_SkipsRejectedCandidates()
        {
            var near = new Target(2f, 0f);
            var far = new Target(5f, 0f);
            var candidates = new List<Target> { near, far };
            // The nearest candidate is rejected by the filter (e.g. same team).
            var result = NearestTargetFinder.FindNearest(Vector3.zero, candidates, 10f, PositionOf, t => t != near);
            Assert.AreSame(far, result);
        }

        [Test]
        public void OnTie_FirstCandidateWins()
        {
            var first = new Target(3f, 0f);
            var second = new Target(-3f, 0f); // same distance from origin
            var candidates = new List<Target> { first, second };
            var result = NearestTargetFinder.FindNearest(Vector3.zero, candidates, 10f, PositionOf);
            Assert.AreSame(first, result);
        }
    }
}
