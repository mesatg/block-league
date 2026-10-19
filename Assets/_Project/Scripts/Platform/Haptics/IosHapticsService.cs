using BlockLeague.Core;
using BlockLeague.UI;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace BlockLeague.Platform.Haptics
{
    /// <summary>
    /// <see cref="IHapticsService"/> through UIKit feedback generators, reached via the tiny native plugin
    /// Assets/Plugins/iOS/BlockLeagueHaptics.mm (light/medium impact, success notification).
    /// </summary>
    public sealed class IosHapticsService : IHapticsService
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void BlockLeagueHaptics_Light();
        [DllImport("__Internal")] private static extern void BlockLeagueHaptics_Medium();
        [DllImport("__Internal")] private static extern void BlockLeagueHaptics_Success();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterWithFactory()
        {
#if UNITY_IOS && !UNITY_EDITOR
            ServiceFactory.RegisterHaptics(_ => new IosHapticsService());
#endif
        }

        public void Light()
        {
#if UNITY_IOS && !UNITY_EDITOR
            BlockLeagueHaptics_Light();
#endif
        }

        public void Medium()
        {
#if UNITY_IOS && !UNITY_EDITOR
            BlockLeagueHaptics_Medium();
#endif
        }

        public void Success()
        {
#if UNITY_IOS && !UNITY_EDITOR
            BlockLeagueHaptics_Success();
#endif
        }
    }
}
