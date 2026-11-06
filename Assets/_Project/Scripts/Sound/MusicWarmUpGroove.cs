using System;

namespace BlockLeague.Sound
{
    internal static partial class MusicOptions
    {
        // ---- E: Warm-Up Groove --------------------------------------------------------------------------------------------
        // The in-game track: the sound world of D (drumline, hands, crowd, organ, brass) turned down. 106 bpm in C, 16 bars (36.2 s),
        // no intro, no stomp-stomp-clap, no roars. Peak 0.32, so it sits under the effects.
        //   Bars 1-8   A section: rim clicks on 2 and 4, a soft bass drum, ghost snare taps, three hands clapping on 2 and 4 at a whisper,
        //              warm sine bass, organ pad and electric-piano comping on C Am F G (twice), a distant crowd bed.
        //   Bars 9-16  B section: F G Em Am F G C C; adds brushed snare 8ths, louder hands, a light tom at the end of every 4th bar and a
        //              sparse electric-piano motif (mid register, every other bar). A muted brass swell leads into bar 9 and into bar 1.

        private const float WarmUpPeak = 0.32f;

        private static float[] WarmUpGroove()
        {
            var loop = new Loop(106, keepStart: true);
            // 0 C, 1 Am, 2 F, 3 G, 4 Em
            int[] bassRoot = { 48, 45, 41, 43, 40 };
            int[][] pad = { new[] { 55, 60, 64 }, new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 59, 62 }, new[] { 55, 59, 64 } };
            int[][] comp = { new[] { 64, 67, 72 }, new[] { 64, 69, 72 }, new[] { 65, 69, 72 }, new[] { 62, 67, 71 }, new[] { 64, 67, 71 } };
            int[][] motif = { new[] { 79, 76, 72 }, new[] { 76, 72, 69 }, new[] { 77, 72, 69 }, new[] { 74, 71, 67 }, new[] { 76, 71, 67 } };
            int[] chordOf = { 0, 1, 2, 3, 0, 1, 2, 3, 2, 3, 4, 1, 2, 3, 0, 0 };
            float barSeconds = loop.BarSamples / (float)Synth.SampleRate;

            float[] level = { 0.40f, 0.42f, 0.44f, 0.42f, 0.40f, 0.42f, 0.44f, 0.46f, 0.50f, 0.50f, 0.50f, 0.50f, 0.50f, 0.50f, 0.46f, 0.42f };
            loop.Put(0, 0, Synth.CrowdBed(barSeconds * Bars, level, 0xC21Eu), 0.12f);

            var bassDrum = Synth.MarchBass(1f);
            var rim = Synth.Rim();
            var snare = Synth.Snare(1f, 0.1f, 0x5A60u);
            var snareB = Synth.Snare(1f, 0.1f, 0x5A61u);
            var clapA = Synth.CrowdClap(1f, 0xC60u, 3);
            var clapB = Synth.CrowdClap(1f, 0xC61u, 3);

            for (int b = 0; b < Bars; b++)
            {
                bool second = b >= 8;
                int c = chordOf[b];

                // Drums, all at low velocity.
                loop.Put(b, 0, bassDrum, 0.22f);
                loop.Put(b, 2, bassDrum, 0.17f);
                if (second) loop.Put(b, 3.5, bassDrum, 0.1f);
                loop.Put(b, 1, rim, 0.38f);
                loop.Put(b, 3, rim, 0.38f);
                foreach (int slot in new[] { 7, 10, 15 }) loop.Put(b, slot / 4.0, slot == 10 ? snareB : snare, 0.1f);
                if (second)
                    foreach (int slot in new[] { 2, 6, 10, 14 }) loop.Put(b, slot / 4.0, snareB, 0.045f);
                loop.Put(b, 1, b % 2 == 0 ? clapA : clapB, second ? 0.6f : 0.4f);
                loop.Put(b, 3, b % 2 == 0 ? clapB : clapA, second ? 0.6f : 0.4f);
                if (b % 4 == 3)
                {
                    loop.Put(b, 3.5, Synth.Tom(110f, 1f), 0.22f);
                    loop.Put(b, 3.75, Synth.Tom(90f, 1f), 0.22f);
                }

                // Warm round bass: root, a fifth on the way, the root again.
                float beat = loop.BeatSeconds;
                float[] bass = { 0f, 0f, 1.5f, 1.5f, 7f, 0.5f, 2f, 0f, 1.5f, 3.5f, 7f, 0.5f };
                for (int i = 0; i < bass.Length; i += 3)
                {
                    float hz = Hz(bassRoot[c] + (int)bass[i + 1]);
                    float sec = bass[i + 2] * beat;
                    var note = Synth.Mix(
                        Synth.Tone(Wave.Sine, hz, hz, sec, new Envelope(0.012f, sec * 0.6f, 0.45f, 0.06f), 0.45f),
                        Synth.Tone(Wave.Sine, hz * 2f, hz * 2f, sec, new Envelope(0.012f, sec * 0.5f, 0.3f, 0.06f), 0.7f));
                    loop.Put(b, bass[i], note, 0.3f);
                }

                // Organ pad under the whole bar, softly low-passed.
                foreach (int m in pad[c])
                    loop.Put(b, 0, Synth.LowPass(Synth.Organ(Hz(m), barSeconds * 0.98f, 1f), 1400f), 0.06f);

                // Electric-piano comping: the chord on the downbeat (a touch rolled), two upper notes on the "and" of 3.
                for (int i = 0; i < comp[c].Length; i++)
                    loop.Put(b, 0 + i * 0.03, Synth.FmBell(Hz(comp[c][i]), 0.9f, 1f, 1f, 1.1f, 0.3f), second ? 0.12f : 0.1f);
                for (int i = 1; i < comp[c].Length; i++)
                    loop.Put(b, 2.5, Synth.FmBell(Hz(comp[c][i]), 0.6f, 1f, 1f, 1.0f, 0.3f), 0.07f);

                // A sparse, soft motif in the B section, every other bar.
                if (second && b % 2 == 0)
                {
                    float[] notes = { 0.5f, motif[c][0], 1f, 1.5f, motif[c][1], 1f, 2.5f, motif[c][2], 1.5f };
                    loop.Notes(b, notes, (hz, sec) => Synth.FmBell(hz, Math.Max(sec, 0.6f), 1f, 1f, 0.8f, 0.4f), 0.09f);
                }
            }

            // Crowd swells at the section change (gentle, no roars) and a muted brass swell leading into bar 9 and bar 1.
            loop.Put(6, 3.76, Synth.Roar(3.0f, 0.9f, 2.4f, 0.5f, 0x5B1u), 0.16f);
            loop.Put(14, 3.76, Synth.Roar(3.0f, 0.9f, 2.4f, 0.5f, 0x5B2u), 0.12f);
            foreach (int m in new[] { 53, 57, 60, 65 })
                loop.Put(6, 3.76, Synth.LowPass(Synth.SawStack(Hz(m), 2.9f, Envelope.Swell(2.3f, 0.5f), 1f, 10f, 1100f), 1100f), 0.12f);
            foreach (int m in new[] { 48, 55, 60, 64 })
                loop.Put(14, 3.76, Synth.LowPass(Synth.SawStack(Hz(m), 2.9f, Envelope.Swell(2.3f, 0.5f), 1f, 10f, 1100f), 1100f), 0.1f);

            return loop.Finish(1.0f, WarmUpPeak);
        }
    }
}
