using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class SmokeTests
    {
        [Test]
        public void Core_assembly_is_loadable()
        {
            Assert.That(typeof(BlockLeague.Core.CoreAssemblyMarker).Assembly, Is.Not.Null);
        }
    }
}
