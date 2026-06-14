using NUnit.Framework;
using Spellships.UI;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    public class MinimapProjectionTests
    {
        private static readonly Vector2 Square50 = new Vector2(50f, 50f);

        [Test]
        public void Project_Center_MapsToMiddle()
        {
            bool inside = MinimapProjection.TryProject(
                Vector3.zero, Vector2.zero, Square50, out Vector2 normalized);

            Assert.IsTrue(inside);
            Assert.AreEqual(0.5f, normalized.x, 0.0001f);
            Assert.AreEqual(0.5f, normalized.y, 0.0001f);
        }

        [Test]
        public void Project_TopRightCorner_MapsToOne()
        {
            bool inside = MinimapProjection.TryProject(
                new Vector3(50f, 0f, 50f), Vector2.zero, Square50, out Vector2 normalized);

            Assert.IsTrue(inside);
            Assert.AreEqual(1f, normalized.x, 0.0001f);
            Assert.AreEqual(1f, normalized.y, 0.0001f);
        }

        [Test]
        public void Project_BottomLeftCorner_MapsToZero()
        {
            bool inside = MinimapProjection.TryProject(
                new Vector3(-50f, 0f, -50f), Vector2.zero, Square50, out Vector2 normalized);

            Assert.IsTrue(inside);
            Assert.AreEqual(0f, normalized.x, 0.0001f);
            Assert.AreEqual(0f, normalized.y, 0.0001f);
        }

        [Test]
        public void Project_OutsideExtent_ReturnsFalse()
        {
            bool inside = MinimapProjection.TryProject(
                new Vector3(60f, 0f, 0f), Vector2.zero, Square50, out _);

            Assert.IsFalse(inside);
        }

        [Test]
        public void Project_NonPositiveExtent_ReturnsFalse()
        {
            Assert.IsFalse(MinimapProjection.TryProject(Vector3.zero, Vector2.zero, Vector2.zero, out _));
        }

        [Test]
        public void Project_RespectsMapCenterOffset()
        {
            // Center the map on (100, 100); a world point there is the middle.
            bool inside = MinimapProjection.TryProject(
                new Vector3(100f, 0f, 100f), new Vector2(100f, 100f), Square50, out Vector2 normalized);

            Assert.IsTrue(inside);
            Assert.AreEqual(0.5f, normalized.x, 0.0001f);
            Assert.AreEqual(0.5f, normalized.y, 0.0001f);
        }

        [Test]
        public void Project_NonSquareExtent_UsesPerAxisHalfExtents()
        {
            // X half-extent 100, Z half-extent 50 — a map wider than it is tall.
            bool inside = MinimapProjection.TryProject(
                new Vector3(50f, 0f, 25f), Vector2.zero, new Vector2(100f, 50f), out Vector2 normalized);

            Assert.IsTrue(inside);
            Assert.AreEqual(0.75f, normalized.x, 0.0001f); // 50 / 200 + 0.5
            Assert.AreEqual(0.75f, normalized.y, 0.0001f); // 25 / 100 + 0.5
        }
    }
}
