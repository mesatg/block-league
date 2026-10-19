using NUnit.Framework;

namespace BlockLeague.Art.Tests
{
    public class PngTests
    {
        static RgbaCanvas Sample()
        {
            var c = new RgbaCanvas(37, 23);
            c.FillVerticalGradient(0, 0, 37, 23, ArtColor.FromHex("#102030"), ArtColor.FromHex("#E0D0C0"));
            c.FillCircle(18, 11, 8, ArtColor.FromHex("#FF000080"));
            return c;
        }

        [Test]
        public void Png_RoundTrips()
        {
            var c = Sample();
            var rgba = PngTestDecoder.Decode(PngEncoder.Encode(c), out int w, out int h);
            Assert.AreEqual(37, w);
            Assert.AreEqual(23, h);
            CollectionAssert.AreEqual(c.ToRgbaTopDown(), rgba);
        }

        [Test]
        public void Png_StartsWithSignatureAndIhdr()
        {
            var png = PngEncoder.Encode(Sample());
            var sig = new byte[8];
            System.Array.Copy(png, sig, 8);
            CollectionAssert.AreEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, sig);
            Assert.AreEqual("IHDR", System.Text.Encoding.ASCII.GetString(png, 12, 4));
            Assert.AreEqual(8, png[24]);  // bit depth
            Assert.AreEqual(6, png[25]);  // colour type RGBA
        }

        [Test]
        public void Encode_Twice_IdenticalBytes()
        {
            CollectionAssert.AreEqual(PngEncoder.Encode(Sample()), PngEncoder.Encode(Sample()));
        }
    }
}
