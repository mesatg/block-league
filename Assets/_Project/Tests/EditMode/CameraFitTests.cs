using BlockLeague.Game;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class CameraFitTests
    {
        [Test]
        public void OrthoSize_PortraitPhone_WidthBound()
        {
            float aspect = 9f / 19.5f;
            Assert.AreEqual(8f / 0.9f / aspect / 2f, CameraFit.OrthoSize(aspect, 8f, 0.9f, 14f), 1e-4);
        }

        [Test]
        public void OrthoSize_Tablet_HeightBound()
        {
            Assert.AreEqual(7f, CameraFit.OrthoSize(3f / 4f, 8f, 0.9f, 14f), 1e-4);
        }
    }
}
