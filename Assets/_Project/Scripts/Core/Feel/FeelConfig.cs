namespace BlockLeague.Core
{
    /// <summary>Tunable numbers of the feedback layer. Defaults must match FeelConfigAsset.</summary>
    public sealed class FeelConfig
    {
        /// <summary>Shake strength by cleared lines; 4 or more lines use the last entry.</summary>
        public float[] ShakeByLines = { 0f, 0f, 0.25f, 0.45f, 0.7f };
        public float PerfectShake = 1f;
        public int MaxComboSteps = 8;
        public int ScoreFlyMinPoints = 100;
        public int MaxParticles = 300;
        public int MaxVoices = 12;
        public float MusicDuck = 0.4f;
        public float WaveDelay = 0.05f;
        public float TextDelay = 0.15f;
        public float CelebrationDelay = 0.1f;

        public float ShakeFor(int lines)
        {
            if (lines < 0 || ShakeByLines == null || ShakeByLines.Length == 0) return 0f;
            return ShakeByLines[lines < ShakeByLines.Length ? lines : ShakeByLines.Length - 1];
        }
    }
}
