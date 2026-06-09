using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Spellships.Tests.PlayMode
{
    // Smoke test proving the PlayMode test assembly compiles and runs (yields one frame).
    // Safe to delete once real PlayMode tests exist.
    public class ExamplePlayModeTest
    {
        [UnityTest]
        public IEnumerator WaitsOneFrame_ThenPasses()
        {
            yield return null;
            Assert.Pass();
        }
    }
}
