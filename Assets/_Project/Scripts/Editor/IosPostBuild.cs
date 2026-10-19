using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Callbacks;

namespace BlockLeague.Editor
{
    /// <summary>
    /// iOS post-build edits to the exported Xcode project's Info.plist. The plist XML is edited directly instead of
    /// through <c>UnityEditor.iOS.Xcode</c>: that API exists only with the iOS Build Support module, and an
    /// <c>#if UNITY_IOS</c> guard is not enough because <c>BuildTools.IosXcodeProject</c> switches to iOS inside a
    /// session that compiled for another target, so guarded callbacks would silently not run.
    /// </summary>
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
            EditPlist(pathToBuiltProject, dict => SetString(dict, "NSUserTrackingUsageDescription", TrackingUsageDescription));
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
            EditPlist(pathToBuiltProject, ApplyConsentDefaults);
        }

        /// <summary>The Firebase and consent-mode keys, all false.</summary>
        public static void ApplyConsentDefaults(XElement dict)
        {
            SetBoolean(dict, "FIREBASE_ANALYTICS_COLLECTION_ENABLED", false);
            SetBoolean(dict, "GOOGLE_ANALYTICS_DEFAULT_ALLOW_ANALYTICS_STORAGE", false);
            SetBoolean(dict, "GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_STORAGE", false);
            SetBoolean(dict, "GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_USER_DATA", false);
            SetBoolean(dict, "GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_PERSONALIZATION_SIGNALS", false);
        }

        private static void EditPlist(string pathToBuiltProject, System.Action<XElement> edit)
        {
            var plistPath = Path.Combine(pathToBuiltProject, "Info.plist");
            File.WriteAllText(plistPath, EditPlistXml(File.ReadAllText(plistPath), edit));
        }

        /// <summary>Applies <paramref name="edit"/> to the root dict of a plist document and returns the new XML.</summary>
        public static string EditPlistXml(string xml, System.Action<XElement> edit)
        {
            // Keep the DOCTYPE but never fetch Apple's DTD.
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null };
            XDocument doc;
            using (var reader = XmlReader.Create(new StringReader(xml), settings)) doc = XDocument.Load(reader);
            // Drop the layout whitespace between elements so the saved file is indented evenly, but never touch a
            // value: a <string> that holds only whitespace keeps it.
            foreach (var text in doc.DescendantNodes().OfType<XText>().Where(t => string.IsNullOrWhiteSpace(t.Value) && t.Parent?.Name != "string").ToList())
                text.Remove();
            if (doc.DocumentType != null && string.IsNullOrEmpty(doc.DocumentType.InternalSubset)) doc.DocumentType.InternalSubset = null; // no "[]"
            var dict = doc.Root?.Element("dict") ?? throw new InvalidDataException("Info.plist has no root dict.");
            edit(dict);
            using (var writer = new Utf8StringWriter())
            {
                doc.Save(writer);
                return writer.ToString();
            }
        }

        public static void SetString(XElement dict, string key, string value) => SetValue(dict, key, new XElement("string", value));

        public static void SetBoolean(XElement dict, string key, bool value) => SetValue(dict, key, new XElement(value ? "true" : "false"));

        /// <summary>Replaces the value after an existing <c>&lt;key&gt;</c>, or appends the key and value.</summary>
        private static void SetValue(XElement dict, string key, XElement value)
        {
            var existing = dict.Elements("key").FirstOrDefault(k => k.Value == key);
            if (existing == null)
            {
                dict.Add(new XElement("key", key), value);
                return;
            }
            var old = existing.ElementsAfterSelf().FirstOrDefault();
            if (old != null) old.ReplaceWith(value);
            else existing.AddAfterSelf(value);
        }

        private sealed class Utf8StringWriter : StringWriter
        {
            public override System.Text.Encoding Encoding => new System.Text.UTF8Encoding(false);
        }
    }
}
