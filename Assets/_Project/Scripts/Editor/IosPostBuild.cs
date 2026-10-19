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
    }
}
