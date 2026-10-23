using BlockLeague.Core;
using UnityEngine;

namespace BlockLeague.Data
{
    /// <summary>Designer-tunable copy of the feedback numbers. Defaults must match FeelConfig.</summary>
    [CreateAssetMenu(menuName = "Block League/Feel Config", fileName = "FeelConfig")]
    public sealed class FeelConfigAsset : ScriptableObject
    {
        [Header("Shake")]
        [Tooltip("Strength by cleared lines (index = lines, 4+ uses the last entry).")]
        public float[] shakeByLines = { 0f, 0f, 0.25f, 0.45f, 0.7f };
        public float perfectShake = 1f;

        [Header("Limits")]
        public int maxComboSteps = 8;
        public int scoreFlyMinPoints = 100;
        public int maxParticles = 300;
        public int maxVoices = 12;

        [Header("Audio")]
        [Range(0f, 1f)] public float musicDuck = 0.4f;

        [Header("Timing (seconds)")]
        public float waveDelay = 0.05f;
        public float textDelay = 0.15f;
        public float celebrationDelay = 0.1f;

        public FeelConfig ToFeel() => new FeelConfig
        {
            ShakeByLines = (float[])shakeByLines.Clone(),
            PerfectShake = perfectShake,
            MaxComboSteps = maxComboSteps,
            ScoreFlyMinPoints = scoreFlyMinPoints,
            MaxParticles = maxParticles,
            MaxVoices = maxVoices,
            MusicDuck = musicDuck,
            WaveDelay = waveDelay,
            TextDelay = textDelay,
            CelebrationDelay = celebrationDelay,
        };
    }
}
