using System;

namespace BlockLeague.Sound
{
    /// <summary>
    /// Three synthesized music loops to choose from. Each is 16 bars: an 8-bar A section and a fuller 8-bar B section.
    /// Notes whose tails run past the last bar wrap to the start, and the loop ends in a short fade, so the seam never clicks.
    /// </summary>
    internal static partial class MusicOptions
    {
        public const float Peak = 0.5f;
        public const int Bars = 16;

        public static int Bpm(char option)
        {
            switch (char.ToUpperInvariant(option))
            {
                case 'A': return 124;
                case 'B': return 108;
                case 'C': return 100;
                case 'D': return 120;
                case 'E': return 106;
                default: throw new ArgumentOutOfRangeException(nameof(option), option, "music option must be A, B, C, D or E");
            }
        }

        public static float[] Build(char option)
        {
            switch (char.ToUpperInvariant(option))
            {
                case 'A': return StadiumPop();
                case 'B': return FunkyArcade();
                case 'C': return SunnyBeach();
                case 'D': return StadiumAnthem();
                case 'E': return WarmUpGroove();
                default: throw new ArgumentOutOfRangeException(nameof(option), option, "music option must be A, B, C, D or E");
            }
        }

        // ---- shared helpers ------------------------------------------------------------------------------------------------

        private sealed class Loop
        {
            public readonly float[] Buf;
            public readonly int BarSamples;
            public readonly float BeatSeconds;
            private readonly float[] _wrap; // tails that run past the last bar, when the loop start must stay untouched

            // keepStart: tails past the end are faded in over a few milliseconds instead of fading the whole start, so the first
            // hit of the loop keeps its attack.
            public Loop(int bpm, bool keepStart = false)
            {
                if (keepStart) _wrap = new float[(int)Math.Round(240.0 / bpm * Synth.SampleRate) * Bars];
                BarSamples = (int)Math.Round(240.0 / bpm * Synth.SampleRate);
                BeatSeconds = 60f / bpm;
                Buf = new float[BarSamples * Bars];
            }

            public void Put(int bar, double beat, float[] part, float gain)
            {
                int offset = bar * BarSamples + (int)Math.Round(beat / 4.0 * BarSamples);
                if (_wrap == null) { Synth.AddWrapped(Buf, part, offset, gain); return; }
                for (int i = 0; i < part.Length; i++)
                {
                    int at = offset + i;
                    if (at < Buf.Length) Buf[at] += part[i] * gain;
                    else _wrap[(at - Buf.Length) % _wrap.Length] += part[i] * gain;
                }
            }

            // Notes as {beat, midi, lengthInBeats} triples; the voice renders (hz, seconds).
            public void Notes(int bar, float[] triples, Func<float, float, float[]> voice, float gain, int transpose = 0)
            {
                for (int i = 0; i + 2 < triples.Length; i += 3)
                {
                    float hz = Hz((int)triples[i + 1] + transpose);
                    Put(bar, triples[i], voice(hz, Math.Max(0.04f, triples[i + 2] * BeatSeconds)), gain);
                }
            }

            public float[] Finish(float drive, float peak = Peak)
            {
                if (_wrap == null) Synth.FadeEnds(Buf, 0.004f);
                else
                {
                    int n = Synth.Samples(0.004f);
                    for (int i = 0; i < n; i++) Buf[Buf.Length - 1 - i] *= i / (float)n;   // the end dips to zero just before the loop restarts
                    for (int i = 0; i < _wrap.Length; i++) Buf[i] += _wrap[i] * (i < n ? i / (float)n : 1f);
                    for (int i = 0; i < 16; i++) Buf[i] *= i / 16f; // a 0.4 ms ramp starts the loop at zero without dulling the first kick
                }
                return Synth.Normalize(Synth.SoftClip(Buf, drive), peak);
            }
        }

        private static float Hz(int midi) => 440f * (float)Math.Pow(2.0, (midi - 69) / 12.0);

        // {sixteenthSlot, midi or semitone offset, lengthInSixteenths} triples to {beat, value, lengthInBeats}.
        private static float[] Slots(params int[] t)
        {
            var r = new float[t.Length];
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                r[i] = t[i] / 4f;
                r[i + 1] = t[i + 1];
                r[i + 2] = t[i + 2] / 4f;
            }
            return r;
        }

        private sealed class Chord
        {
            public readonly int Root;      // bass note (midi)
            public readonly int[] Tones;   // voicing for stabs, chops, pads and arpeggios (midi)
            public Chord(int root, params int[] tones) { Root = root; Tones = tones; }
        }

        // ---- A: Stadium Pop -----------------------------------------------------------------------------------------------
        // 124 bpm in C. Four-on-the-floor kick, snare + clap on 2 and 4, off-beat hats, octave-pumping saw bass, brass-like stabs,
        // a soft low lead in the B section only (short call-and-response phrases), a crash at the start of each section and a snare fill on the last beat of bars 8 and 16.

        private static float[] StadiumPop()
        {
            var loop = new Loop(124, keepStart: true);
            var C = new Chord(36, 64, 67, 72);
            var G = new Chord(43, 62, 67, 71);
            var Am = new Chord(45, 64, 69, 72);
            var F = new Chord(41, 65, 69, 72);
            Chord[] prog =
            {
                C, G, Am, F, C, G, F, G,      // A section
                Am, F, C, G, Am, F, G, G,     // B section: the chorus
            };
            // Lead phrases per chord, {sixteenth, midi, length}, written for the B section. The lead sits an octave lower than it used to and
            // plays call-and-response: even bars play the first half of the phrase, odd bars the second half, so there are rests.
            float[][] leadB =
            {
                Slots(0, 79, 2, 2, 79, 2, 4, 84, 4, 8, 83, 2, 10, 79, 2, 12, 76, 4),    // over C
                Slots(0, 83, 2, 2, 83, 2, 4, 79, 4, 8, 83, 2, 10, 79, 2, 12, 74, 4),    // over G
                Slots(0, 81, 2, 2, 81, 2, 4, 84, 4, 8, 81, 2, 10, 79, 2, 12, 76, 4),    // over Am
                Slots(0, 81, 2, 2, 81, 2, 4, 84, 4, 8, 81, 2, 10, 77, 2, 12, 81, 4),    // over F
            };
            Func<Chord, int> kind = c => c == C ? 0 : c == G ? 1 : c == Am ? 2 : 3;
            // Warm and round: triangle with a little sine, low-passed, a soft attack and a short decay (no buzzy square/saw).
            Func<float, float, float[]> lead = (hz, sec) => Synth.LowPass(Synth.Mix(
                Synth.Tone(Wave.Triangle, hz, hz, sec, new Envelope(0.03f, 0.12f, 0.3f, 0.08f), 0.7f),
                Synth.Tone(Wave.Sine, hz, hz, sec, new Envelope(0.03f, 0.12f, 0.3f, 0.08f), 0.4f)), 2400f);

            var kick = Synth.Kick();
            var snare = Synth.Snare(1f, 0.2f, 0x5A4Eu);
            var clap = Synth.Clap();
            var hat = Synth.Hat(false, 1f, 0x4A7u);
            var ghostHat = Synth.Hat(false, 1f, 0x4A8u);
            var crash = Synth.Crash();

            for (int b = 0; b < Bars; b++)
            {
                bool chorus = b >= 8;
                bool fill = b % 8 == 7;
                var chord = prog[b];

                for (int beat = 0; beat < 4; beat++) loop.Put(b, beat, kick, 0.8f);
                loop.Put(b, 1, snare, 0.55f); loop.Put(b, 1, clap, 0.5f);
                loop.Put(b, 3, snare, fill ? 0.3f : 0.55f); loop.Put(b, 3, clap, fill ? 0.2f : 0.5f);
                for (int i = 0; i < 4; i++)
                {
                    if (fill && i == 3) continue; // the fill takes over the last off-beat
                    loop.Put(b, i + 0.5, hat, 0.22f);
                }
                if (chorus) for (int i = 0; i < 8; i++) loop.Put(b, i * 0.5 + 0.25, ghostHat, 0.08f);
                if (b % 8 == 0) loop.Put(b, 0, crash, chorus ? 0.35f : 0.28f);
                if (fill)
                {
                    float[] g = { 0.35f, 0.45f, 0.6f, 0.8f };
                    for (int i = 0; i < 4; i++) loop.Put(b, 3 + i * 0.25, snare, g[i]);
                }

                // Bass: root on the beat, octave up on the off-beat, a punchy saw over a sine.
                for (int i = 0; i < 8; i++)
                {
                    int midi = chord.Root + (i % 2 == 1 ? 12 : 0);
                    float hz = Hz(midi);
                    float sec = 0.42f * loop.BeatSeconds * 1.2f;
                    var note = Synth.Mix(
                        Synth.LowPass(Synth.Tone(Wave.Saw, hz, hz, sec, new Envelope(0.004f, sec * 0.7f, 0.15f, 0.02f), 0.8f), 700f),
                        Synth.Tone(Wave.Sine, hz, hz, sec, new Envelope(0.004f, sec * 0.8f, 0.2f, 0.02f), 0.55f));
                    loop.Put(b, i * 0.5, note, 0.5f);
                }

                // Stabs: brass-like saw stacks, sparse in the A section and busier in the B section.
                double[] stabs = chorus ? new[] { 0.0, 1.5, 2.5 } : new[] { 0.0, 2.5 };
                foreach (double at in stabs)
                    foreach (int m in chord.Tones)
                        loop.Put(b, at, Synth.SawStack(Hz(m), 0.2f, new Envelope(0.006f, 0.08f, 0.5f, 0.05f), 1f, 14f, 3200f), 0.2f);

                // Lead: only in the B section, as short phrases with rests. Level about 9 dB under the earlier version.
                if (chorus)
                {
                    var phrase = leadB[kind(chord)];
                    var half = new System.Collections.Generic.List<float>();
                    for (int i = 0; i + 2 < phrase.Length; i += 3)
                        if ((phrase[i] < 2f) == (b % 2 == 0)) { half.Add(phrase[i]); half.Add(phrase[i + 1]); half.Add(phrase[i + 2]); }
                    loop.Notes(b, half.ToArray(), lead, 0.14f, -12);
                }
            }
            return loop.Finish(1.4f);
        }

        // ---- B: Funky Arcade ----------------------------------------------------------------------------------------------
        // 108 bpm in A minor. Syncopated funk drums with ghost snares and an open hat, a plucky slap-style bass, muted guitar chops,
        // a marimba-like FM bell riff (bars 5-8, then higher in the B section) and, in the B section, a chiptune arpeggio on top.

        private static float[] FunkyArcade()
        {
            var loop = new Loop(108);
            var Am7 = new Chord(45, 57, 60, 64, 67);
            var D7 = new Chord(38, 57, 60, 62, 66);
            var Dm7 = new Chord(38, 57, 60, 62, 65);
            var E7 = new Chord(40, 56, 59, 62, 64);
            var Fmaj7 = new Chord(41, 57, 60, 64, 65);
            var G7 = new Chord(43, 59, 62, 65, 67);
            Chord[] prog =
            {
                Am7, Am7, D7, D7, Am7, Am7, Dm7, E7,        // A section
                Fmaj7, G7, Am7, Am7, Fmaj7, G7, Am7, E7,    // B section
            };
            // Bell riffs, {sixteenth, midi, length}.
            float[] riffAm7 = Slots(0, 76, 2, 3, 79, 1, 4, 76, 2, 7, 74, 1, 8, 72, 2, 10, 74, 2, 12, 76, 4);
            float[] riffD7 = Slots(0, 74, 2, 3, 78, 1, 4, 74, 2, 7, 72, 1, 8, 69, 2, 10, 72, 2, 12, 74, 4);
            float[] riffDm7 = Slots(0, 74, 2, 3, 77, 1, 4, 74, 2, 7, 72, 1, 8, 69, 2, 10, 72, 2, 12, 74, 4);
            float[] riffE7 = Slots(0, 76, 2, 3, 80, 1, 4, 83, 2, 6, 80, 2, 8, 76, 4, 12, 74, 2, 14, 71, 2);
            float[] hiFmaj7 = Slots(0, 81, 2, 2, 84, 2, 4, 81, 2, 6, 77, 2, 8, 76, 2, 10, 81, 2, 12, 84, 4);
            float[] hiG7 = Slots(0, 83, 2, 2, 79, 2, 4, 83, 2, 6, 86, 2, 8, 83, 4, 12, 79, 2, 14, 77, 2);
            float[] hiAm7 = Slots(0, 81, 2, 2, 84, 2, 4, 88, 4, 8, 84, 2, 10, 81, 2, 12, 76, 4);
            float[] hiE7 = Slots(0, 83, 2, 2, 80, 2, 4, 83, 2, 6, 88, 2, 8, 86, 4, 12, 83, 2, 14, 80, 2);
            float[][] riffs = { riffAm7, riffAm7, riffD7, riffD7, riffAm7, riffAm7, riffDm7, riffE7, hiFmaj7, hiG7, hiAm7, hiAm7, hiFmaj7, hiG7, hiAm7, hiE7 };

            float[] bassA = Slots(0, 0, 2, 3, 0, 1, 6, 12, 1, 7, 10, 1, 10, 0, 2, 12, 7, 1, 14, 10, 1, 15, 12, 1);
            float[] bassB = Slots(0, 0, 2, 2, 12, 1, 3, 0, 1, 6, 7, 1, 8, 0, 2, 10, 12, 1, 11, 10, 1, 12, 7, 2, 14, 5, 1, 15, 7, 1);
            int[] kicksA = { 0, 3, 10 };
            int[] kicksB = { 0, 3, 6, 10, 13 };
            int[] chopsA = { 2, 6, 7, 10, 14 };
            int[] chopsB = { 2, 3, 6, 7, 10, 11, 14 };

            var kick = Synth.Kick(0.9f, 0.24f);
            var snare = Synth.Snare(1f, 0.18f, 0x5A4Eu);
            var ghost = Synth.Snare(1f, 0.1f, 0x6B5Fu);
            var hatA = Synth.Hat(false, 1f, 0x4A7u);
            var hatB = Synth.Hat(false, 1f, 0x4B9u);
            var open = Synth.Hat(true, 1f, 0x4C1u);
            Func<float, float, float[]> bell = (hz, sec) => Synth.FmBell(hz, Math.Max(sec, 0.35f), 1f, 3.5f, 2.2f, 0.32f);
            Func<float, float, float[]> bellHi = (hz, sec) => Synth.FmBell(hz, Math.Max(sec, 0.35f), 1f, 3.5f, 1.6f, 0.4f);

            for (int b = 0; b < Bars; b++)
            {
                bool chorus = b >= 8;
                var chord = prog[b];
                foreach (int slot in chorus ? kicksB : kicksA) loop.Put(b, slot / 4.0, kick, 0.85f);
                loop.Put(b, 1, snare, 0.65f);
                loop.Put(b, 3, snare, 0.65f);
                foreach (int slot in new[] { 7, 9, 15 }) loop.Put(b, slot / 4.0, ghost, 0.17f);
                for (int slot = 0; slot < 16; slot++)
                {
                    if (slot == 14) continue;
                    loop.Put(b, slot / 4.0, slot % 2 == 0 ? hatA : hatB, slot % 4 == 2 ? 0.2f : (slot % 2 == 0 ? 0.14f : (chorus ? 0.1f : 0.07f)));
                }
                loop.Put(b, 14 / 4.0, open, 0.22f);
                if (b % 4 == 3) loop.Put(b, 6 / 4.0, open, 0.14f);

                // Slap bass: a plucky body that drops in pitch, with a bright snap on the high notes.
                var pattern = chorus ? bassB : bassA;
                for (int i = 0; i + 2 < pattern.Length; i += 3)
                {
                    int midi = chord.Root + (int)pattern[i + 1];
                    float hz = Hz(midi);
                    float sec = Math.Max(0.09f, pattern[i + 2] * loop.BeatSeconds * 1.1f);
                    var body = Synth.LowPass(Synth.Tone(Wave.Saw, hz * 1.1f, hz, sec, new Envelope(0.003f, sec * 0.6f, 0.1f, 0.02f), 0.8f), 1100f);
                    var sub = Synth.Tone(Wave.Sine, hz, hz, sec, new Envelope(0.003f, sec * 0.7f, 0.15f, 0.02f), 0.6f);
                    var parts = pattern[i + 1] >= 10f
                        ? Synth.Mix(body, sub, Synth.LowPass(Synth.Tone(Wave.Square, hz * 3f, hz * 2f, 0.04f, Envelope.Hit(0.035f), 0.35f), 2800f))
                        : Synth.Mix(body, sub);
                    loop.Put(b, pattern[i], parts, 0.55f);
                }

                // Muted guitar chops: short filtered square plucks of the whole chord.
                foreach (int slot in chorus ? chopsB : chopsA)
                {
                    float g = (slot == 7 || slot == 3) ? 0.09f : 0.16f;
                    var chop = new float[Synth.Samples(0.08f)];
                    foreach (int m in chord.Tones)
                        Synth.AddAt(chop, Synth.Tone(Wave.Square, Hz(m), Hz(m), 0.08f, Envelope.Hit(0.06f), 0.4f), 0);
                    chop = Synth.HighPass(Synth.LowPass(chop, 1900f), 280f);
                    loop.Put(b, slot / 4.0, chop, g);
                }

                // Bell riff: silent in the first half of the A section.
                if (b >= 4 && b < 8) loop.Notes(b, riffs[b], bell, 0.3f);
                else if (chorus) loop.Notes(b, riffs[b], bellHi, 0.28f);

                // Chiptune arpeggio over the B section.
                if (chorus)
                {
                    for (int slot = 0; slot < 16; slot++)
                    {
                        int m = chord.Tones[slot % chord.Tones.Length] + 12 + (slot % 8 >= 4 ? 12 : 0);
                        loop.Put(b, slot / 4.0, Synth.LowPass(Synth.Tone(Wave.Square, Hz(m), Hz(m), 0.09f, Envelope.Hit(0.08f), 0.5f), 4200f), 0.12f);
                    }
                }
            }
            return loop.Finish(1.5f);
        }

        // ---- C: Sunny Beach -----------------------------------------------------------------------------------------------
        // 100 bpm in G. A light shuffle (swung eighths) with shaker and rim clicks, a warm round bass, marimba chord arpeggios, kalimba
        // sparkle and a soft pad, with a whistly flute melody (bars 5-8, then a brighter line in the B section).

        private static float[] SunnyBeach()
        {
            var loop = new Loop(100);
            var G = new Chord(43, 62, 67, 71, 74);
            var Em = new Chord(40, 64, 67, 71, 76);
            var C = new Chord(36, 64, 67, 72, 76);
            var D = new Chord(38, 62, 66, 69, 74);
            var Am = new Chord(45, 64, 69, 72, 76);
            Chord[] prog =
            {
                G, Em, C, D, G, Em, C, D,       // A section
                C, G, D, Em, C, G, Am, D,       // B section
            };
            // Flute phrases in beats, {beat, midi, length}. Swung off-beats sit at two thirds of a beat.
            const float s = 0.667f;
            float[] fluteG = { 0, 83, 1 + s, 1 + s, 81, 1 - s, 2, 79, 1, 3, 81, s, 3 + s, 83, 1 - s };
            float[] fluteEm = { 0, 83, 1 + s, 1 + s, 79, 1 - s, 2, 76, 1, 3, 79, 1 };
            float[] fluteC = { 0, 84, 1 + s, 1 + s, 83, 1 - s, 2, 79, 1, 3, 76, s, 3 + s, 79, 1 - s };
            float[] fluteD = { 0, 81, 1, 1, 78, s, 1 + s, 81, 1 - s, 2, 86, 2 };
            float[] hiC = { 0, 88, s, s, 86, 1 - s, 1, 84, 1, 2, 79, s, 2 + s, 84, 1 - s, 3, 88, 1 };
            float[] hiG = { 0, 86, 1, 1, 83, s, 1 + s, 86, 1 - s, 2, 83, 2 };
            float[] hiD = { 0, 90, 1, 1, 86, s, 1 + s, 81, 1 - s, 2, 86, 2 };
            float[] hiEm = { 0, 88, 1 + s, 1 + s, 86, 1 - s, 2, 83, 1, 3, 79, 1 };
            float[] hiAm = { 0, 88, 1, 1, 84, s, 1 + s, 81, 1 - s, 2, 84, 2 };
            float[][] flutes = { fluteG, fluteEm, fluteC, fluteD, fluteG, fluteEm, fluteC, fluteD, hiC, hiG, hiD, hiEm, hiC, hiG, hiAm, hiD };

            double[] swung = { 0, s, 1, 1 + s, 2, 2 + s, 3, 3 + s };
            int[] arp = { 0, 1, 2, 3, 2, 1, 2, 1 };

            var kick = Synth.Kick(0.7f, 0.3f);
            var rim = Synth.Rim();
            var shakerOn = Synth.Shaker(1f, 0x5AEu);
            var shakerOff = Synth.Shaker(1f, 0x5AFu);
            Func<float, float, float[]> flute = (hz, sec) => Synth.Flute(hz, sec, 1f);

            for (int b = 0; b < Bars; b++)
            {
                bool chorus = b >= 8;
                var chord = prog[b];

                loop.Put(b, 0, kick, 0.8f);
                loop.Put(b, 2, kick, 0.65f);
                if (chorus) loop.Put(b, 2 + s, kick, 0.4f);
                loop.Put(b, 1, rim, 0.38f);
                loop.Put(b, 3, rim, 0.38f);
                if (chorus) loop.Put(b, 3 + s, rim, 0.14f);
                for (int i = 0; i < 8; i++) loop.Put(b, swung[i], i % 2 == 0 ? shakerOn : shakerOff, i % 2 == 0 ? 0.2f : 0.13f);

                // Warm round bass: root, fifth pick-up, root, fifth.
                float[] bass = { 0, 0, 1.5f, 1 + s, 7, 0.4f, 2, 0, 1.4f, 3 + s, 7, 0.34f };
                for (int i = 0; i < bass.Length; i += 3)
                {
                    int midi = chord.Root + (int)bass[i + 1];
                    float hz = Hz(midi);
                    float sec = bass[i + 2] * loop.BeatSeconds;
                    var note = Synth.Mix(
                        Synth.Tone(Wave.Sine, hz, hz, sec, new Envelope(0.01f, sec * 0.6f, 0.4f, 0.06f), 0.8f),
                        Synth.Tone(Wave.Triangle, hz * 2f, hz * 2f, sec, new Envelope(0.01f, sec * 0.5f, 0.2f, 0.06f), 0.25f));
                    loop.Put(b, bass[i], note, 0.55f);
                }

                // Marimba chord arpeggio on the swung eighths.
                for (int i = 0; i < 8; i++)
                {
                    int m = chord.Tones[arp[i]];
                    loop.Put(b, swung[i], Synth.FmBell(Hz(m), 0.45f, 1f, 4f, 1.1f, 0.24f), i % 2 == 0 ? 0.3f : 0.2f);
                }
                // Kalimba sparkle on the off-beats of the B section.
                if (chorus)
                {
                    int[] pick = { 3, 2, 3, 1 };
                    for (int i = 0; i < 4; i++)
                    {
                        int m = chord.Tones[pick[i]] + 12;
                        var tine = Synth.Mix(
                            Synth.Tone(Wave.Sine, Hz(m), Hz(m), 0.5f, Envelope.Hit(0.4f), 1f),
                            Synth.Tone(Wave.Sine, Hz(m) * 5.4f, Hz(m) * 5.4f, 0.2f, Envelope.Hit(0.08f), 0.18f));
                        loop.Put(b, (i + 1) * 1.0 - (1 - s), tine, 0.17f);
                    }
                }

                // Soft pad: a slow-swelling chord over the whole bar, a little fuller in the B section.
                float padSeconds = loop.BarSamples / (float)Synth.SampleRate + 0.5f;
                foreach (int m in chord.Tones)
                {
                    var pad = Synth.Mix(
                        Synth.Tone(Wave.Triangle, Hz(m - 12), Hz(m - 12), padSeconds, new Envelope(0.35f, 0.1f, 0.8f, 0.5f), 0.6f),
                        Synth.Tone(Wave.Sine, Hz(m - 12) * 1.003f, Hz(m - 12) * 1.003f, padSeconds, new Envelope(0.35f, 0.1f, 0.8f, 0.5f), 0.4f));
                    loop.Put(b, 0, pad, chorus ? 0.1f : 0.075f);
                }

                // Flute: rests for the first half of the A section.
                if (b >= 4) loop.Notes(b, flutes[b], flute, chorus ? 0.34f : 0.3f);
            }
            return loop.Finish(1.3f);
        }
    }
}
