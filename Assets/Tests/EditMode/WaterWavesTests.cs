using NUnit.Framework;
using Spellships.World;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    public class WaterWavesTests
    {
        [Test]
        public void SampleHeight_StaysWithinTotalAmplitude()
        {
            for (int i = 0; i < 50; i++)
            {
                float x = i * 3.1f, z = -i * 2.3f, t = i * 0.37f;
                float h = WaterWaves.SampleHeight(x, z, t);
                Assert.LessOrEqual(Mathf.Abs(h), WaterWaves.MaxHeight + 1e-4f);
            }
        }

        [Test]
        public void SampleNormal_IsUnitAndPointsUp()
        {
            for (int i = 0; i < 50; i++)
            {
                Vector3 n = WaterWaves.SampleNormal(i * 4.2f, i * 1.7f, i * 0.21f);
                Assert.AreEqual(1f, n.magnitude, 1e-3f);
                Assert.Greater(n.y, 0f);
            }
        }

        [Test]
        public void SampleHeight_IsDeterministic()
        {
            Assert.AreEqual(WaterWaves.SampleHeight(5f, 7f, 2f), WaterWaves.SampleHeight(5f, 7f, 2f), 1e-6f);
        }

        [Test]
        public void SampleHeight_VariesOverTime()
        {
            float a = WaterWaves.SampleHeight(0f, 0f, 0f);
            float b = WaterWaves.SampleHeight(0f, 0f, 2.5f);
            Assert.AreNotEqual(a, b);
        }
    }
}
