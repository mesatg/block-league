using System;
using BlockLeague.Core;
using BlockLeague.UI;
using UnityEngine;

namespace BlockLeague.Platform.Haptics
{
    /// <summary>
    /// <see cref="IHapticsService"/> through the Android Vibrator. API 29+ uses the predefined tick/click/heavy-click
    /// effects, 26-28 a 10/20/40 ms one-shot, and API 25 (no VibrationEffect) the legacy vibrate(long). Any failure disables haptics silently.
    /// </summary>
    public sealed class AndroidHapticsService : IHapticsService
    {
        private const int EffectTick = 2, EffectClick = 0, EffectHeavyClick = 5;
        private const int DefaultAmplitude = -1;

#pragma warning disable CS0649, CS0414
        private AndroidJavaObject _vibrator;
        private int _sdk;
        private bool _broken;
#pragma warning restore CS0649, CS0414

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterWithFactory()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            ServiceFactory.RegisterHaptics(_ => new AndroidHapticsService());
#endif
        }

        public void Light() => Vibrate(EffectTick, 10);
        public void Medium() => Vibrate(EffectClick, 20);
        public void Success() => Vibrate(EffectHeavyClick, 40);

        private void Vibrate(int predefinedEffect, long fallbackMs)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_broken) return;
            try
            {
                if (_vibrator == null) Init();
                var strategy = HapticsStrategies.ForApiLevel(_sdk);
                if (strategy == HapticsStrategy.LegacyDuration)
                {
                    _vibrator.Call("vibrate", fallbackMs);
                    return;
                }
                using (var effects = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var effect = strategy == HapticsStrategy.Predefined
                    ? effects.CallStatic<AndroidJavaObject>("createPredefined", predefinedEffect)
                    : effects.CallStatic<AndroidJavaObject>("createOneShot", fallbackMs, DefaultAmplitude))
                {
                    _vibrator.Call("vibrate", effect);
                }
            }
            catch (Exception e)
            {
                _broken = true;
                Debug.LogWarning($"Haptics disabled ({e.GetType().Name}: {e.Message}).");
            }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void Init()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                _sdk = version.GetStatic<int>("SDK_INT");
                _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (_vibrator == null) throw new InvalidOperationException("No vibrator service");
            }
        }
#endif
    }
}
