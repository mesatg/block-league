namespace BlockLeague.Platform.Haptics
{
    /// <summary>How to vibrate on a given Android API level.</summary>
    public enum HapticsStrategy
    {
        /// <summary>API below 26 has no VibrationEffect: use Vibrator.vibrate(long).</summary>
        LegacyDuration,
        /// <summary>API 26-28: VibrationEffect.createOneShot.</summary>
        OneShot,
        /// <summary>API 29+: VibrationEffect.createPredefined.</summary>
        Predefined,
    }

    public static class HapticsStrategies
    {
        public static HapticsStrategy ForApiLevel(int sdkInt)
        {
            if (sdkInt >= 29) return HapticsStrategy.Predefined;
            if (sdkInt >= 26) return HapticsStrategy.OneShot;
            return HapticsStrategy.LegacyDuration;
        }
    }
}
