using NUnit.Framework;
using Spellships.UI;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    public class WorldOverlayProjectionTests
    {
        [Test]
        public void IsVisible_BehindCamera_IsFalse()
        {
            // z <= 0 means the world point is behind the camera plane.
            Assert.IsFalse(WorldOverlayProjection.IsVisible(new Vector3(500f, 400f, -1f), 1920f, 1080f, 0f));
        }

        [Test]
        public void IsVisible_OnScreen_IsTrue()
        {
            Assert.IsTrue(WorldOverlayProjection.IsVisible(new Vector3(960f, 540f, 30f), 1920f, 1080f, 0f));
        }

        [Test]
        public void IsVisible_OffScreen_IsFalse()
        {
            Assert.IsFalse(WorldOverlayProjection.IsVisible(new Vector3(-200f, 540f, 30f), 1920f, 1080f, 0f));
        }

        [Test]
        public void IsVisible_JustOffScreenWithinMargin_IsTrue()
        {
            Assert.IsTrue(WorldOverlayProjection.IsVisible(new Vector3(-40f, 540f, 30f), 1920f, 1080f, 64f));
        }

        [Test]
        public void DistanceAlpha_NearIsOpaque()
        {
            Assert.AreEqual(1f, WorldOverlayProjection.DistanceAlpha(50f, 90f, 160f), 0.0001f);
        }

        [Test]
        public void DistanceAlpha_FarIsTransparent()
        {
            Assert.AreEqual(0f, WorldOverlayProjection.DistanceAlpha(200f, 90f, 160f), 0.0001f);
        }

        [Test]
        public void DistanceAlpha_MidLerps()
        {
            // Halfway between 90 and 160 is 125 -> alpha 0.5.
            Assert.AreEqual(0.5f, WorldOverlayProjection.DistanceAlpha(125f, 90f, 160f), 0.0001f);
        }

        [Test]
        public void DistanceAlpha_DegenerateRange_OpaqueBeforeThresholdTransparentAtAndPast()
        {
            // fadeEnd <= fadeStart collapses the range: opaque until fadeEnd, then transparent at/past it.
            Assert.AreEqual(1f, WorldOverlayProjection.DistanceAlpha(120f, 160f, 160f), 0.0001f);
            Assert.AreEqual(0f, WorldOverlayProjection.DistanceAlpha(160f, 160f, 160f), 0.0001f);
            Assert.AreEqual(0f, WorldOverlayProjection.DistanceAlpha(200f, 160f, 160f), 0.0001f);
        }

        [Test]
        public void DistanceScale_NearAndFarEndpoints()
        {
            Assert.AreEqual(1f, WorldOverlayProjection.DistanceScale(50f, 90f, 160f, 1f, 0.7f), 0.0001f);
            Assert.AreEqual(0.7f, WorldOverlayProjection.DistanceScale(200f, 90f, 160f, 1f, 0.7f), 0.0001f);
        }

        [Test]
        public void DistanceScale_DegenerateRange_UsesNearScale()
        {
            Assert.AreEqual(1f, WorldOverlayProjection.DistanceScale(120f, 160f, 160f, 1f, 0.7f), 0.0001f);
        }
    }
}
