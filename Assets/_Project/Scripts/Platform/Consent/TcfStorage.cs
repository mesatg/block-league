using System;
using BlockLeague.Core;
using UnityEngine;

namespace BlockLeague.Platform.Consent
{
    /// <summary>
    /// Reads the IAB TCF v2 values UMP stores after the consent flow: <c>IABTCF_gdprApplies</c> (int) and
    /// <c>IABTCF_PurposeConsents</c> (string of '0'/'1'). Android: the app's default SharedPreferences
    /// (<c>PreferenceManager.getDefaultSharedPreferences</c>, not Unity PlayerPrefs, which uses its own file). iOS:
    /// <c>NSUserDefaults.standardUserDefaults</c>, which Unity's PlayerPrefs reads directly on iOS. Elsewhere, or on
    /// a platform without TCF storage, the values are missing (<see cref="ConsentDecision.GdprUnknown"/>, null). A
    /// read that fails returns false, and the caller must then deny consent (missing values would mean "GDPR does
    /// not apply").
    /// </summary>
    public static class TcfStorage
    {
        public const string GdprAppliesKey = "IABTCF_gdprApplies";
        public const string PurposeConsentsKey = "IABTCF_PurposeConsents";

        public static bool TryRead(out int gdprApplies, out string purposeConsents)
        {
            gdprApplies = ConsentDecision.GdprUnknown;
            purposeConsents = null;
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var manager = new AndroidJavaClass("android.preference.PreferenceManager"))
                using (var prefs = manager.CallStatic<AndroidJavaObject>("getDefaultSharedPreferences", activity))
                {
                    if (prefs.Call<bool>("contains", GdprAppliesKey))
                    {
                        try { gdprApplies = prefs.Call<int>("getInt", GdprAppliesKey, ConsentDecision.GdprUnknown); }
                        catch (Exception)
                        {
                            // Some CMPs store it as a string; TCF says int.
                            if (int.TryParse(prefs.Call<string>("getString", GdprAppliesKey, ""), out int parsed)) gdprApplies = parsed;
                        }
                    }
                    string purposes = prefs.Call<string>("getString", PurposeConsentsKey, "");
                    purposeConsents = string.IsNullOrEmpty(purposes) ? null : purposes;
                }
#elif UNITY_IOS && !UNITY_EDITOR
                if (PlayerPrefs.HasKey(GdprAppliesKey)) gdprApplies = PlayerPrefs.GetInt(GdprAppliesKey, ConsentDecision.GdprUnknown);
                string purposes = PlayerPrefs.GetString(PurposeConsentsKey, "");
                purposeConsents = string.IsNullOrEmpty(purposes) ? null : purposes;
#endif
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Reading the TCF consent values failed: {e.GetType().Name}: {e.Message}");
                gdprApplies = ConsentDecision.GdprUnknown;
                purposeConsents = null;
                return false;
            }
        }
    }
}
