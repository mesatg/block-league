using BlockLeague.Platform.Haptics;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class HapticsStrategyTests
    {
        [TestCase(25, HapticsStrategy.LegacyDuration)]
        [TestCase(26, HapticsStrategy.OneShot)]
        [TestCase(28, HapticsStrategy.OneShot)]
        [TestCase(29, HapticsStrategy.Predefined)]
        [TestCase(34, HapticsStrategy.Predefined)]
        public void ForApiLevel_PicksStrategy(int api, HapticsStrategy expected)
        {
            Assert.AreEqual(expected, HapticsStrategies.ForApiLevel(api));
        }
    }
}
