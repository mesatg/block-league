using BlockLeague.Editor;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class IosPostBuildTests
    {
        private const string Plist =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
            "<plist version=\"1.0\"><dict>" +
            "<key>CFBundleName</key><string>Block League</string>" +
            "<key>Blank</key><string>  </string>" +
            "<key>FIREBASE_ANALYTICS_COLLECTION_ENABLED</key><true/>" +
            "</dict></plist>";

        [Test]
        public void ConsentDefaults_AreWrittenFalse_AndExistingValuesReplaced()
        {
            string xml = IosPostBuild.EditPlistXml(Plist, IosPostBuild.ApplyConsentDefaults);
            StringAssert.IsMatch(@"<key>FIREBASE_ANALYTICS_COLLECTION_ENABLED</key>\s*<false\s*/>", xml);
            StringAssert.DoesNotContain("<true", xml);
            StringAssert.Contains("<key>GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_PERSONALIZATION_SIGNALS</key>", xml);
            StringAssert.Contains("<string>Block League</string>", xml);
            StringAssert.Contains("<string>  </string>", xml, "a whitespace-only value is kept");
            StringAssert.Contains("PropertyList-1.0.dtd\">", xml); // DOCTYPE kept, without an empty "[]" subset
        }

        [Test]
        public void TrackingText_IsAdded()
        {
            string xml = IosPostBuild.EditPlistXml(Plist, d => IosPostBuild.SetString(d, "NSUserTrackingUsageDescription", IosPostBuild.TrackingUsageDescription));
            StringAssert.Contains("<string>" + IosPostBuild.TrackingUsageDescription + "</string>", xml);
        }
    }
}
