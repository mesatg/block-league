using System;

namespace BlockLeague.Sound
{
    internal static partial class MusicOptions
    {
        // ---- D: Stadium Anthem --------------------------------------------------------------------------------------------
        // 120 bpm in G, no chiptune voices. A marching drumline (snare cadence, toms, bass drum), the "stomp, stomp, clap" pulse with a
        // crowd of hands, a continuous stadium crowd with swells and roars, an additive organ and short brass hits.
        //   Bars 1-4   intro: drumline and crowd building; stomps from bar 3; snare roll into bar 5.
        //   Bars 5-12  main: crowd claps, organ pickup riffs answered by organ stabs (call and response with the claps), tom runs, "whoa".
        //   Bars 13-16 chorus: big roar on the downbeat, brass hits, organ on every bar, crowd at full level.

        private static float[] StadiumAnthem()
        {
            var loop = new Loop(120, keepStart: true);
            int[][] stab = { new[] { 55, 59, 62, 67 }, new[] { 55, 60, 64, 67 }, new[] { 57, 62, 66, 69 } };   // organ chords: G, C, D
            int[][] brass = { new[] { 62, 67, 71, 74 }, new[] { 64, 67, 72, 76 }, new[] { 62, 66, 69, 74 } };
            int[][] riff = { new[] { 62, 67, 71 }, new[] { 64, 67, 72 }, new[] { 66, 69, 74 } };              // the rising pickup, one per chord
            int[] chordOf = { 0, 0, 0, 0, 0, 0, 1, 1, 2, 2, 0, 0, 1, 2, 0, 2 };
            float barSeconds = loop.BarSamples / (float)Synth.SampleRate;

            float[] level = { 0.30f, 0.34f, 0.40f, 0.46f, 0.42f, 0.42f, 0.42f, 0.42f, 0.42f, 0.42f, 0.42f, 0.46f, 0.58f, 0.58f, 0.58f, 0.58f };
            loop.Put(0, 0, Synth.CrowdBed(barSeconds * Bars, level), 0.32f);

            var march = Synth.MarchBass(1f);
            var stomp = Synth.Stomp(1f);
            var snareA = Synth.Snare(1f, 0.13f, 0x5A4Eu);
            var snareB = Synth.Snare(1f, 0.13f, 0x5A4Fu);
            var clapA = Synth.CrowdClap(1f, 0xC40u);
            var clapB = Synth.CrowdClap(1f, 0xC50u);
            var crash = Synth.Crash(1f, 1.6f, 0xC2A5u);
            var hat = Synth.Hat(false, 1f, 0x4A7u);
            float[] tomHz = { 150f, 125f, 105f, 90f };
            int[] cadenceX = { 0, 3, 4, 7, 8, 10, 12, 14, 15 };
            int[] cadenceY = { 0, 2, 4, 6, 7, 8, 10, 11, 12, 14, 15 };

            for (int b = 0; b < Bars; b++)
            {
                bool intro = b < 4, chorus = b >= 12;
                bool fill = b == 3 || b == 11 || b == 15;
                int c = chordOf[b];

                // Bass drum and the stomp, stomp pulse.
                loop.Put(b, 0, march, intro ? 0.55f : 0.8f);
                loop.Put(b, 2, march, intro ? 0.45f : 0.7f);
                if (chorus && !fill) loop.Put(b, 3.5, march, 0.5f);
                if (b >= 2)
                {
                    loop.Put(b, 0, stomp, intro ? 0.5f : 0.75f);
                    loop.Put(b, 1, stomp, intro ? 0.5f : 0.75f);
                }

                // Snare cadence, louder and denser as the song grows; the last beat of a fill bar becomes a roll.
                var snare = b % 2 == 0 ? snareA : snareB;
                int[] cadence = b % 2 == 0 ? cadenceX : cadenceY;
                float body = intro ? 0.22f + 0.07f * b : chorus ? 0.42f : 0.36f;
                foreach (int slot in cadence)
                {
                    if (fill && slot >= 12) continue;
                    loop.Put(b, slot / 4.0, snare, slot % 4 == 0 ? body * 1.5f : body * 0.7f);
                }
                if (fill)
                {
                    for (int i = 0; i < 8; i++)
                        loop.Put(b, 3 + i * 0.125, i % 2 == 0 ? snareA : snareB, 0.25f + 0.55f * i / 7f);
                }
                if (b == 4 || b == 12)
                {
                    loop.Put(b, 0, crash, b == 12 ? 0.55f : 0.35f);
                    loop.Put(b, 0.04, snareA, 0.35f); // a flam on the crash
                }

                // Hands: from the main section on, a crowd claps on beat 3 (and a second clap in odd and chorus bars).
                if (!intro)
                {
                    loop.Put(b, 2, clapA, 1f);
                    if (b % 2 == 1 || chorus) loop.Put(b, 3, clapB, 0.8f);
                }

                // Tom runs in odd main bars and a short one in the chorus.
                if (!intro && !chorus && b % 2 == 1 && !fill)
                    for (int i = 0; i < 4; i++) loop.Put(b, 3 + i * 0.25, Synth.Tom(tomHz[i], 1f), 0.5f);
                if (chorus && !fill)
                {
                    loop.Put(b, 2.5, Synth.Tom(tomHz[1], 1f), 0.4f);
                    loop.Put(b, 2.75, Synth.Tom(tomHz[3], 1f), 0.45f);
                    for (int i = 0; i < 7; i++) loop.Put(b, i * 0.5 + 0.5, hat, 0.08f);
                }

                // Organ: a rising three-note pickup in the last beat of even main bars and of chorus bars, answered by a stab on the next downbeat.
                if (!intro)
                {
                    bool pickup = (!chorus && b % 2 == 0) || (chorus && b < 15);
                    if (pickup)
                    {
                        float[] notes =
                        {
                            3.0f, riff[c][0], 0.5f,
                            3.5f, riff[c][1], 0.25f,
                            3.75f, riff[c][2], 0.25f,
                        };
                        loop.Notes(b, notes, (hz, sec) => Synth.Organ(hz, sec, 1f), 0.2f);
                    }
                    if (chorus || b % 2 == 1)
                        foreach (int m in stab[c])
                            loop.Put(b, 0, Synth.Organ(Hz(m), chorus ? 0.4f : 0.5f, 1f), 0.15f);
                }

                // Brass hits on the accents of the chorus.
                if (chorus && !fill)
                {
                    foreach (double at in new[] { 0.0, 2.0 })
                        foreach (int m in brass[c])
                            loop.Put(b, at, Synth.Brass(Hz(m), at == 0.0 ? 0.26f : 0.22f, 1f), 0.26f);
                }
            }

            // Crowd swells into the main section and the chorus, roars on their downbeats, "whoa" textures between.
            loop.Put(2, 2, Synth.Roar(3.0f, 0.9f, 2.7f, 0.1f, 0x5A1u), 0.5f);
            loop.Put(10, 2, Synth.Roar(3.0f, 0.9f, 2.7f, 0.1f, 0x5A2u), 0.6f);
            loop.Put(4, 0, Synth.Roar(2.0f, 0.9f, 0.08f, 0.5f, 0x20A3u), 0.5f);
            loop.Put(12, 0, Synth.Roar(2.8f, 1f, 0.1f, 0.8f, 0x20A4u), 0.85f);
            loop.Put(14, 0, Synth.Roar(1.6f, 0.9f, 0.1f, 0.4f, 0x20A5u), 0.45f);
            loop.Put(7, 0.5, Synth.Whoa(2.4f, 1f, 0x40Au), 0.3f);
            loop.Put(13, 0.5, Synth.Whoa(2.0f, 1f, 0x40Bu), 0.3f);

            return loop.Finish(1.35f);
        }
    }
}
