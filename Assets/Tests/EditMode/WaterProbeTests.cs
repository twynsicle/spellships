using NUnit.Framework;
using Spellships.World;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    // WaterProbe's live path wraps HDRP's WaterSurface (not unit-testable headless), but its
    // fallback contract — used whenever no surface is present — is pure and worth pinning, since
    // every consumer (bob, wake, splash) relies on it to degrade to a flat, still sheet.
    public class WaterProbeTests
    {
        [Test]
        public void SampleHeight_NoSurface_ReturnsFallbackLevel()
        {
            WaterProbe.FallbackLevel = 2.5f;
            Assert.AreEqual(2.5f, WaterProbe.SampleHeight(new Vector3(10f, 99f, -4f)), 1e-4f);
        }

        [Test]
        public void SampleDisplacement_NoSurface_IsZero()
        {
            WaterProbe.FallbackLevel = 2.5f;
            Assert.AreEqual(0f, WaterProbe.SampleDisplacement(new Vector3(3f, 0f, 7f)), 1e-4f);
        }

        [Test]
        public void SampleNormal_NoSurface_PointsStraightUp()
        {
            WaterProbe.FallbackLevel = 1f;
            Vector3 n = WaterProbe.SampleNormal(new Vector3(5f, 0f, 5f));
            Assert.AreEqual(0f, n.x, 1e-4f);
            Assert.AreEqual(1f, n.y, 1e-4f);
            Assert.AreEqual(0f, n.z, 1e-4f);
        }
    }
}
