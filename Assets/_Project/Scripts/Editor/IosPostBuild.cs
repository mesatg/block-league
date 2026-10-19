using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace BlockLeague.Editor
{
    /// <summary>iOS post-build edits to the exported Xcode project's Info.plist.</summary>
    public static class IosPostBuild
    {
        public const string TrackingUsageDescription = "Your data is used to show you more relevant ads.";

        /// <summary>
        /// Writes <c>NSUserTrackingUsageDescription</c> (shown in the ATT prompt). Runs late so it wins over the
        /// Google Mobile Ads post-processor, which writes its own configurable text.
        /// </summary>
        [PostProcessBuild(10000)]
        public static void AddTrackingUsageDescription(BuildTarget target, string pathToBuiltProject)
        {
            if (target != BuildTarget.iOS) return;
            var plistPath = Path.Combine(pathToBuiltProject, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("NSUserTrackingUsageDescription", TrackingUsageDescription);
            plist.WriteToFile(plistPath);
        }

        /// <summary>
        /// Keeps Firebase Analytics off until the consent flow turns it on at runtime
        /// (<c>FIREBASE_ANALYTICS_COLLECTION_ENABLED</c>, not the one-way DEACTIVATED key), and defaults Google's
        /// consent-mode signals to denied.
        /// </summary>
        [PostProcessBuild(10001)]
        public static void DisableFirebaseCollectionUntilConsent(BuildTarget target, string pathToBuiltProject)
        {
            if (target != BuildTarget.iOS) return;
            var plistPath = Path.Combine(pathToBuiltProject, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetBoolean("FIREBASE_ANALYTICS_COLLECTION_ENABLED", false);
            plist.root.SetBoolean("GOOGLE_ANALYTICS_DEFAULT_ALLOW_ANALYTICS_STORAGE", false);
            plist.root.SetBoolean("GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_STORAGE", false);
            plist.root.SetBoolean("GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_USER_DATA", false);
            plist.root.SetBoolean("GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_PERSONALIZATION_SIGNALS", false);
            plist.WriteToFile(plistPath);
        }
    }
}
