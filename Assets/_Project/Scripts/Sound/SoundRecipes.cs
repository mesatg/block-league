using System;
using System.Collections.Generic;
using BlockLeague.Core;

namespace BlockLeague.Sound
{
    /// <summary>
    /// One synthesized recipe per <see cref="SoundId"/>: the fallback set the game ships with until approved CC0 files replace some of them.
    /// Everything is soft (rounded attack and release) and normalised to about -3 dBFS, so nothing clips or bites.
    /// </summary>
    public static class SoundRecipes
    {
        private const float SfxPeak = 0.7f;    // about -3 dBFS
        private const float MusicPeak = 0.5f;  // the loop sits under the effects
        private const int LegacyMusicBars = 8;
        private const float LegacyMusicBarSeconds = 2f; // 120 bpm, 4/4

        /// <summary>Every id that has a recipe: all of them except the announcer voice, which only exists once recordings are imported.</summary>
        public static readonly IReadOnlyList<SoundId> All = Array.FindAll((SoundId[])Enum.GetValues(typeof(SoundId)), id => !IsVoice(id));

        /// <summary>True for the announcer-voice ids (no recipe, never synthesized).</summary>
        public static bool IsVoice(SoundId id) => id >= SoundId.VoiceGoal && id <= SoundId.VoiceNewBest;

        /// <summary>Samples in one bar of the legacy music loop.</summary>
        public static int LegacyMusicBarSamples => (int)Math.Round(LegacyMusicBarSeconds * Synth.SampleRate);

        /// <summary>One of the three synthesized music loops: 'A' Stadium Pop, 'B' Funky Arcade, 'C' Sunny Beach, 'D' Stadium Anthem, 'E' Warm-Up Groove (case-insensitive).</summary>
        public static float[] MusicOption(char option) => MusicOptions.Build(option);

        /// <summary>Tempo of a music option in beats per minute.</summary>
        public static int MusicBpm(char option) => MusicOptions.Bpm(option);

        /// <summary>Number of 4/4 bars of a music option.</summary>
        public static int MusicBars(char option)
        {
            MusicOptions.Bpm(option); // validates the option
            return MusicOptions.Bars;
        }

        /// <summary>Samples in one bar of a music option.</summary>
        public static int MusicBarSamples(char option) => (int)Math.Round(240.0 / MusicOptions.Bpm(option) * Synth.SampleRate);

        /// <summary>The music loop the game shipped before the options (a plain 8-bar pluck loop), kept for comparison.</summary>
        public static float[] MusicLegacy() => Synth.Normalize(LegacyMusic(), MusicPeak);

        public static float[] Build(SoundId id)
        {
            switch (id)
            {
                // Tap: a short dry "tick" of a sine dropping a little.
                case SoundId.Tap: return Sfx(Synth.Tone(Wave.Sine, 900f, 650f, 0.06f, Envelope.Hit(0.05f), 1f));
                // ButtonDown: a soft low press, pitch falling.
                case SoundId.ButtonDown: return Sfx(Synth.Tone(Wave.Triangle, 520f, 380f, 0.07f, Envelope.Hit(0.06f), 1f));
                // ButtonUp: the matching release, pitch rising.
                case SoundId.ButtonUp: return Sfx(Synth.Tone(Wave.Triangle, 400f, 560f, 0.07f, Envelope.Hit(0.06f), 1f));
                // PopupOpen: a gentle upward whoosh with a bright overtone.
                case SoundId.PopupOpen:
                    return Sfx(Synth.Mix(
                        Synth.Tone(Wave.Sine, 380f, 760f, 0.18f, Envelope.Note(0.1f), 1f),
                        Synth.Tone(Wave.Sine, 760f, 1520f, 0.18f, Envelope.Note(0.1f), 0.3f)));
                // PopupClose: the same whoosh going down.
                case SoundId.PopupClose:
                    return Sfx(Synth.Mix(
                        Synth.Tone(Wave.Sine, 700f, 350f, 0.15f, Envelope.Note(0.09f), 1f),
                        Synth.Tone(Wave.Sine, 1400f, 700f, 0.15f, Envelope.Note(0.09f), 0.25f)));
                // Coins: two bright metallic pings, the second higher.
                case SoundId.Coins:
                {
                    var a = Ping(1320f, 0.14f);
                    var b = Ping(1760f, 0.3f);
                    var s = new float[Synth.Samples(0.45f)];
                    Synth.AddAt(s, a, 0);
                    Synth.AddAt(s, b, Synth.Samples(0.08f));
                    return Sfx(s);
                }
                // Fanfare: a quick C major arpeggio ending on a held chord, triumphant but short.
                case SoundId.Fanfare:
                {
                    int[] notes = { 72, 76, 79, 84 };
                    var s = new float[Synth.Samples(1.4f)];
                    for (int i = 0; i < notes.Length; i++)
                        Synth.AddAt(s, Bell(Hz(notes[i]), 0.22f, 0.7f), Synth.Samples(0.1f * i));
                    int chord = Synth.Samples(0.1f * notes.Length);
                    foreach (int m in new[] { 72, 76, 79, 84 })
                        Synth.AddAt(s, Bell(Hz(m), 0.9f, 0.5f), chord);
                    return Sfx(s);
                }
                // PickUp: a light "lift" as the piece leaves the tray.
                case SoundId.PickUp: return Sfx(Synth.Tone(Wave.Sine, 480f, 760f, 0.08f, Envelope.Note(0.05f), 1f));
                // Place: a soft wooden thud (low sine drop plus a little muffled noise).
                case SoundId.Place:
                    return Sfx(Synth.Mix(
                        Synth.Tone(Wave.Sine, 190f, 95f, 0.13f, Envelope.Hit(0.12f), 1f),
                        Synth.Noise(0.05f, Envelope.Hit(0.04f), 900f, 0.5f)));
                // Invalid: two low soft notes stepping down, a polite "no".
                case SoundId.Invalid:
                    return Sfx(Synth.Concat(
                        Synth.Tone(Wave.Triangle, 240f, 230f, 0.08f, Envelope.Note(0.04f), 1f),
                        Synth.Tone(Wave.Triangle, 190f, 180f, 0.12f, Envelope.Note(0.07f), 1f)));
                // Clear1..4: a rising "pop" whose pitch and sparkle grow with the number of lines.
                case SoundId.Clear1: return Sfx(ClearPop(500f, 0.20f, 0));
                case SoundId.Clear2: return Sfx(ClearPop(600f, 0.24f, 1));
                case SoundId.Clear3: return Sfx(ClearPop(720f, 0.28f, 2));
                case SoundId.Clear4: return Sfx(ClearPop(860f, 0.34f, 3));
                // Combo: the first note of the combo scale (the game plays ComboNote(step) instead).
                case SoundId.Combo: return ComboNote(1);
                // Praise: three quick rising notes, a cheerful "ta-da".
                case SoundId.Praise:
                {
                    var s = new float[Synth.Samples(0.5f)];
                    Synth.AddAt(s, Bell(Hz(76), 0.18f, 0.8f), 0);
                    Synth.AddAt(s, Bell(Hz(79), 0.18f, 0.8f), Synth.Samples(0.1f));
                    Synth.AddAt(s, Bell(Hz(84), 0.3f, 0.9f), Synth.Samples(0.2f));
                    return Sfx(s);
                }
                // NoSpace: two descending soft notes, a sympathetic "aww".
                case SoundId.NoSpace:
                    return Sfx(Synth.Concat(
                        Synth.Tone(Wave.Triangle, 330f, 320f, 0.2f, Envelope.Note(0.1f), 1f),
                        Synth.Tone(Wave.Triangle, 247f, 200f, 0.4f, Envelope.Note(0.2f), 1f)));
                // Revive: a rising shimmer with a bright sparkle on top.
                case SoundId.Revive:
                    return Sfx(Synth.Mix(
                        Synth.Tone(Wave.Sine, 300f, 900f, 0.6f, Envelope.Swell(0.05f, 0.25f), 1f),
                        Synth.Tone(Wave.Sine, 600f, 1800f, 0.6f, Envelope.Swell(0.08f, 0.25f), 0.35f),
                        Synth.Tone(Wave.Sine, 1200f, 3600f, 0.6f, Envelope.Swell(0.1f, 0.25f), 0.12f)));
                // Whistle: a referee pea whistle, a bright 2.8 kHz tone with a fast wobble and a little breath.
                case SoundId.Whistle:
                    return Sfx(Synth.Mix(
                        Synth.Tremolo(Synth.Tone(Wave.Sine, 2800f, 2900f, 0.5f, new Envelope(0.02f, 0.05f, 0.9f, 0.1f), 1f), 36f, 0.45f),
                        Synth.Noise(0.5f, new Envelope(0.02f, 0.05f, 0.9f, 0.1f), 6000f, 0.12f)));
                // CrowdShort: a cheering murmur that swells and fades, about a second.
                case SoundId.CrowdShort: return Sfx(Crowd(1.0f));
                // CrowdLong: the same cheer held longer for big moments.
                case SoundId.CrowdLong: return Sfx(Crowd(2.4f));
                // Swish: air through a net, filtered noise with a soft rise and fall.
                case SoundId.Swish:
                    return Sfx(Synth.Mix(
                        Synth.Noise(0.32f, new Envelope(0.1f, 0.05f, 0.7f, 0.18f), 4500f, 1f),
                        Synth.Tone(Wave.Sine, 900f, 400f, 0.2f, Envelope.Note(0.1f), 0.12f)));
                // Racket: a rounded "pock" of strings on a ball.
                case SoundId.Racket:
                    return Sfx(Synth.Mix(
                        Synth.Tone(Wave.Sine, 720f, 320f, 0.09f, Envelope.Hit(0.08f), 1f),
                        Synth.Noise(0.03f, Envelope.Hit(0.025f), 3500f, 0.5f)));
                // Spike: a heavy palm hit on a volleyball, noise burst on a low thump.
                case SoundId.Spike:
                    return Sfx(Synth.Mix(
                        Synth.Noise(0.12f, Envelope.Hit(0.1f), 1800f, 0.8f),
                        Synth.Tone(Wave.Sine, 230f, 90f, 0.18f, Envelope.Hit(0.16f), 1f)));
                // BatCrack: a wooden crack, a short bright noise snap on a hollow knock.
                case SoundId.BatCrack:
                    return Sfx(Synth.Mix(
                        Synth.Noise(0.06f, Envelope.Hit(0.045f), 7000f, 0.9f),
                        Synth.Tone(Wave.Triangle, 1100f, 560f, 0.1f, Envelope.Hit(0.09f), 0.7f),
                        Synth.Tone(Wave.Sine, 260f, 150f, 0.12f, Envelope.Hit(0.1f), 0.5f)));
                // Music: the default loop is option D, Stadium Anthem. Switching to A, B or C is a one-letter change here.
                case SoundId.Music: return MusicOption('D');
                // MusicGame: the in-game loop, option E, Warm-Up Groove.
                case SoundId.MusicGame: return MusicOption('E');
                default: throw new ArgumentOutOfRangeException(nameof(id), id, null);
            }
        }

        /// <summary>One combo note, steps 1..8 climb a C major scale from C5 to C6 (out-of-range steps clamp).</summary>
        public static float[] ComboNote(int step)
        {
            int[] scale = { 72, 74, 76, 77, 79, 81, 83, 84 };
            int i = Math.Max(1, Math.Min(8, step)) - 1;
            // Sine plus a soft octave: one zero crossing per cycle, so the pitch reads clearly.
            return Sfx(Synth.Mix(
                Synth.Tone(Wave.Sine, Hz(scale[i]), Hz(scale[i]), 0.32f, new Envelope(0.005f, 0.2f, 0.15f, 0.1f), 1f),
                Synth.Tone(Wave.Sine, Hz(scale[i]) * 2f, Hz(scale[i]) * 2f, 0.32f, new Envelope(0.005f, 0.12f, 0.05f, 0.1f), 0.25f)));
        }

        private static float[] Sfx(float[] s) => Synth.Normalize(s, SfxPeak);

        private static float Hz(int midi) => 440f * (float)Math.Pow(2.0, (midi - 69) / 12.0);

        // A bright decaying ping: fundamental plus a quiet inharmonic partial.
        private static float[] Ping(float hz, float seconds) =>
            Synth.Mix(
                Synth.Tone(Wave.Sine, hz, hz, seconds, Envelope.Hit(seconds * 0.8f), 1f),
                Synth.Tone(Wave.Sine, hz * 2.76f, hz * 2.76f, seconds, Envelope.Hit(seconds * 0.4f), 0.25f));

        // A soft bell-like note: sine and a quiet octave, long decay.
        private static float[] Bell(float hz, float seconds, float volume) =>
            Synth.Mix(
                Synth.Tone(Wave.Sine, hz, hz, seconds, new Envelope(0.005f, seconds * 0.8f, 0f, 0.02f), volume),
                Synth.Tone(Wave.Triangle, hz * 2f, hz * 2f, seconds, new Envelope(0.005f, seconds * 0.4f, 0f, 0.02f), volume * 0.2f));

        // Rising pop: a sweep up 1.6x, with `sparkle` extra high pings after it. The octave layer shares the sweep so the pitch stays clean.
        private static float[] ClearPop(float hz, float seconds, int sparkle)
        {
            var s = new float[Synth.Samples(seconds)];
            Synth.AddAt(s, Synth.Mix(
                Synth.Tone(Wave.Sine, hz, hz * 1.6f, seconds * 0.7f, Envelope.Note(0.08f), 1f),
                Synth.Tone(Wave.Sine, hz * 2f, hz * 3.2f, seconds * 0.7f, Envelope.Note(0.08f), 0.25f)), 0);
            for (int i = 0; i < sparkle; i++)
                Synth.AddAt(s, Ping(hz * 2.5f + 300f * i, 0.1f), Synth.Samples(seconds * 0.45f + 0.04f * i));
            return s;
        }

        // Cheering crowd: broad noise bodies layered, wobbling slowly like many voices.
        private static float[] Crowd(float seconds)
        {
            var env = Envelope.Swell(seconds * 0.3f, seconds * 0.4f);
            return Synth.Mix(
                Synth.Tremolo(Synth.Noise(seconds, env, 2200f, 0.8f, 0x1111u), 6.5f, 0.35f),
                Synth.Tremolo(Synth.Noise(seconds, env, 900f, 0.8f, 0x2222u), 4.2f, 0.3f),
                Synth.Tremolo(Synth.Noise(seconds, env, 3800f, 0.35f, 0x3333u), 9f, 0.4f));
        }

        // A light 8-bar loop at 120 bpm in C: C - Am - F - G twice. A triangle pluck arpeggio, a soft sine bass on beats 1 and 3
        // and a quiet hi-hat on the off-beats. Every note decays inside its slot, so the loop ends in silence and joins without a click.
        private static float[] LegacyMusic()
        {
            int bar = LegacyMusicBarSamples;
            var s = new float[bar * LegacyMusicBars];
            int[][] chords =
            {
                new[] { 60, 64, 67 }, new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 59, 62 },
                new[] { 60, 64, 67 }, new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 59, 62 },
            };
            int[] pattern = { 0, 1, 2, 3, 2, 1, 2, 1 };
            float eighth = LegacyMusicBarSeconds / 8f;
            for (int b = 0; b < LegacyMusicBars; b++)
            {
                var c = chords[b];
                int start = b * bar;
                for (int i = 0; i < 8; i++)
                {
                    int midi = pattern[i] == 3 ? c[0] + 12 : c[pattern[i]];
                    var pluck = Synth.Tone(Wave.Triangle, Hz(midi), Hz(midi), eighth, new Envelope(0.004f, eighth * 0.7f, 0f, 0.01f), 0.5f);
                    Synth.AddAt(s, pluck, start + (int)Math.Round(i * eighth * Synth.SampleRate));
                    if (i % 2 == 1)
                    {
                        var hat = Synth.Noise(0.05f, Envelope.Hit(0.04f), 7500f, 0.06f, 0x777u + (uint)(b * 8 + i));
                        Synth.AddAt(s, hat, start + (int)Math.Round(i * eighth * Synth.SampleRate));
                    }
                }
                foreach (int beat in new[] { 0, 2 })
                {
                    var bass = Synth.Tone(Wave.Sine, Hz(c[0] - 12), Hz(c[0] - 12), 0.9f, new Envelope(0.01f, 0.5f, 0.2f, 0.15f), 0.45f);
                    Synth.AddAt(s, bass, start + beat * (bar / 4));
                }
            }
            return s;
        }
    }
}
