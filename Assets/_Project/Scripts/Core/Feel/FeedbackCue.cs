using System.Collections.Generic;

namespace BlockLeague.Core
{
    /// <summary>One thing the view should do for a game moment, after Delay seconds.</summary>
    public readonly struct FeedbackCue
    {
        public readonly CueKind Kind;
        public readonly float Delay;
        public readonly SoundId Sound;
        public readonly HapticKind Haptic;
        public readonly ParticleKind Particles;
        /// <summary>Core sport index, -1 when none.</summary>
        public readonly int Sport;
        /// <summary>0..1.</summary>
        public readonly float Strength;
        public readonly string Text;
        public readonly int Value;
        public readonly IReadOnlyList<Line> Lines;

        private FeedbackCue(CueKind kind, float delay, SoundId sound = default, HapticKind haptic = default,
            ParticleKind particles = default, int sport = -1, float strength = 0f, string text = null,
            int value = 0, IReadOnlyList<Line> lines = null)
        {
            Kind = kind;
            Delay = delay;
            Sound = sound;
            Haptic = haptic;
            Particles = particles;
            Sport = sport;
            Strength = strength;
            Text = text;
            Value = value;
            Lines = lines;
        }

        public const int FlashWhite = 0, FlashGold = 1;
        /// <summary>Flash strengths (0..1, scales the peak and the length): the big moments tint the screen only briefly so their text stays readable.</summary>
        public const float PerfectFlashStrength = 0.5f, CleanSheetFlashStrength = 0.35f;

        /// <summary>Value is the note step for SoundId.Combo.</summary>
        public static FeedbackCue Play(SoundId sound, float delay = 0f, int value = 0) => new FeedbackCue(CueKind.Sound, delay, sound: sound, value: value);
        public static FeedbackCue Buzz(HapticKind haptic, float delay = 0f) => new FeedbackCue(CueKind.Haptic, delay, haptic: haptic);
        public static FeedbackCue Burst(ParticleKind kind, float strength, IReadOnlyList<Line> lines, int sport, float delay) =>
            new FeedbackCue(CueKind.Particles, delay, particles: kind, sport: sport, strength: strength, lines: lines);
        public static FeedbackCue ShakeOf(float strength, float delay) => new FeedbackCue(CueKind.Shake, delay, strength: strength);
        /// <summary>Value is <see cref="FlashWhite"/> or <see cref="FlashGold"/>.</summary>
        public static FeedbackCue FlashOf(float delay, int tint = FlashWhite, float strength = 1f) => new FeedbackCue(CueKind.Flash, delay, strength: strength, value: tint);
        public static FeedbackCue Big(string text, int sport, float delay) => new FeedbackCue(CueKind.BigText, delay, sport: sport, text: text);
        public static FeedbackCue Small(string text, float delay) => new FeedbackCue(CueKind.SmallText, delay, text: text);
        public static FeedbackCue ComboOf(int combo, float delay) => new FeedbackCue(CueKind.ComboText, delay, value: combo);
        /// <summary>Value is 1 for a perfect celebration, else 0.</summary>
        public static FeedbackCue Celebrate(int sport, bool perfect, float delay) => new FeedbackCue(CueKind.SportCelebration, delay, sport: sport, strength: perfect ? 1f : 0.5f, value: perfect ? 1 : 0);
        public static FeedbackCue ScoreFlyOf(int points, float delay) => new FeedbackCue(CueKind.ScoreFly, delay, value: points);
        public static FeedbackCue CoinFlyOf(int coins, float delay) => new FeedbackCue(CueKind.CoinFly, delay, value: coins);
        public static FeedbackCue Bounce(float delay) => new FeedbackCue(CueKind.PlaceBounce, delay);
        public static FeedbackCue Wave(IReadOnlyList<Line> lines, float delay) => new FeedbackCue(CueKind.BoardWave, delay, lines: lines);
    }
}
