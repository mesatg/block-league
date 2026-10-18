using UnityEngine;

namespace BlockLeague.Data
{
    /// <summary>
    /// Store-facing keys and ad unit ids per platform. Shipped empty: the owner fills them in before release
    /// (never commit real keys). Empty ad keys make the app run with ads reported as unavailable.
    /// </summary>
    [CreateAssetMenu(menuName = "Block League/Platform Config", fileName = "PlatformConfig")]
    public sealed class PlatformConfig : ScriptableObject
    {
        [Header("LevelPlay")]
        public string levelPlayAppKeyAndroid = "";
        public string levelPlayAppKeyIos = "";
        public string rewardedAdUnitAndroid = "";
        public string rewardedAdUnitIos = "";
        public string interstitialAdUnitAndroid = "";
        public string interstitialAdUnitIos = "";

        [Header("Testing")]
        [Tooltip("Use fake services even on a device build (for smoke-testing builds without live SDKs).")]
        public bool forceFakesOnDevice;

        public string AppKey(RuntimePlatform p) => Pick(p, levelPlayAppKeyAndroid, levelPlayAppKeyIos);
        public string RewardedUnit(RuntimePlatform p) => Pick(p, rewardedAdUnitAndroid, rewardedAdUnitIos);
        public string InterstitialUnit(RuntimePlatform p) => Pick(p, interstitialAdUnitAndroid, interstitialAdUnitIos);

        /// <summary>True when the app key and both ad unit ids are set for the platform.</summary>
        public bool HasAdKeys(RuntimePlatform p) =>
            !string.IsNullOrWhiteSpace(AppKey(p))
            && !string.IsNullOrWhiteSpace(RewardedUnit(p))
            && !string.IsNullOrWhiteSpace(InterstitialUnit(p));

        private static string Pick(RuntimePlatform p, string android, string ios) =>
            p == RuntimePlatform.Android ? android : p == RuntimePlatform.IPhonePlayer ? ios : "";
    }
}
