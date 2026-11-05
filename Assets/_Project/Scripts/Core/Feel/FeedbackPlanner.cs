using System;
using System.Collections.Generic;

namespace BlockLeague.Core
{
    /// <summary>Decides which sounds, particles, shakes, texts and haptics play for each game moment.</summary>
    public static class FeedbackPlanner
    {
        /// <summary>Seconds into the baseball motion at which the bat meets the ball (the crack plays then).</summary>
        public const float BatContactSeconds = 0.2f;
        /// <summary>Seconds into the volleyball motion at which the spiked ball hits the board (the spike plays then).</summary>
        public const float SpikeImpactSeconds = 0.43f;

        public static IReadOnlyList<FeedbackCue> ForMove(PlaceOutcome outcome, FeelConfig config, IReadOnlyList<string> sportCelebrations)
        {
            var cues = new List<FeedbackCue>(24);
            cues.Add(FeedbackCue.Bounce(0f));
            cues.Add(FeedbackCue.Play(SoundId.Place));
            cues.Add(FeedbackCue.Buzz(HapticKind.Light));

            var infos = outcome.Clear?.Lines;
            int n = infos?.Count ?? 0;
            var lines = new List<Line>(n);
            for (int i = 0; i < n; i++) lines.Add(infos[i].Line);

            if (n >= 1)
            {
                cues.Add(FeedbackCue.Wave(lines, config.WaveDelay));
                cues.Add(FeedbackCue.Play((SoundId)((int)SoundId.Clear1 + Math.Min(n, 4) - 1)));
                cues.Add(FeedbackCue.Burst(ParticleKind.Burst, Math.Min(1f, n / 4f), lines, DominantSport(infos), 0f));
                cues.Add(FeedbackCue.Buzz(HapticKind.Medium));
            }

            bool cleanSheet = outcome.Score.CleanSheetPoints > 0;

            if (n >= 2)
            {
                cues.Add(FeedbackCue.ShakeOf(config.ShakeFor(Math.Min(n, 4)), 0f));
                if (!cleanSheet) cues.Add(FeedbackCue.Play(SoundId.Praise, config.TextDelay));
            }

            if (outcome.Combo >= 2)
            {
                cues.Add(FeedbackCue.ComboOf(outcome.Combo, config.TextDelay));
                cues.Add(FeedbackCue.Play(SoundId.Combo, config.TextDelay, Math.Min(outcome.Combo - 1, config.MaxComboSteps)));
            }

            // Texts in priority order: sport celebration, Clean Sheet, praise. The first is big, the rest small.
            var texts = new List<(string text, int sport)>(3);
            SoundId? voice = null; // the announcer says what the big text says: one voice per move

            var bonus = PickBonus(outcome.Score.Bonuses);
            if (bonus.HasValue)
            {
                var b = bonus.Value;
                float d = config.CelebrationDelay;
                cues.Add(FeedbackCue.Celebrate(b.Sport, b.Perfect, d));
                string name = b.Sport >= 0 && sportCelebrations != null && b.Sport < sportCelebrations.Count ? sportCelebrations[b.Sport] : string.Empty;
                if (!string.IsNullOrEmpty(name))
                {
                    texts.Add((b.Perfect ? "PERFECT " + name : name, b.Sport));
                    if (b.Perfect) voice = SoundId.VoicePerfect;
                    else if (b.Sport >= 0 && b.Sport <= 4) voice = (SoundId)((int)SoundId.VoiceGoal + b.Sport);
                }
                cues.Add(FeedbackCue.Burst(b.Perfect ? ParticleKind.GoldConfetti : ParticleKind.Confetti, 1f, new[] { b.Line }, b.Sport, d));
                AddSportSounds(cues, b.Sport, b.Perfect, d);
                cues.Add(FeedbackCue.Buzz(HapticKind.Success, d));
                if (b.Perfect)
                {
                    cues.Add(FeedbackCue.FlashOf(d, FeedbackCue.FlashGold, FeedbackCue.PerfectFlashStrength));
                    cues.Add(FeedbackCue.ShakeOf(config.PerfectShake, d));
                }
            }

            if (cleanSheet)
            {
                cues.Add(FeedbackCue.FlashOf(config.TextDelay, FeedbackCue.FlashWhite, FeedbackCue.CleanSheetFlashStrength));
                texts.Add((PraiseTable.CleanSheet, -1));
                if (!voice.HasValue) voice = SoundId.VoiceCleanSheet;
                cues.Add(FeedbackCue.Play(SoundId.Fanfare, config.TextDelay));
                if (!bonus.HasValue) cues.Add(FeedbackCue.Buzz(HapticKind.Success, config.TextDelay)); // one Success per move
            }
            else if (n >= 2)
            {
                texts.Add((PraiseTable.ForLines(n), -1));
                if (!voice.HasValue) voice = n == 2 ? SoundId.VoiceNicePlay : n == 3 ? SoundId.VoiceGreatShot : SoundId.VoiceUnstoppable;
            }

            if (voice.HasValue) cues.Add(FeedbackCue.Play(voice.Value, config.TextDelay));

            for (int i = 0; i < texts.Count; i++)
            {
                cues.Add(i == 0
                    ? FeedbackCue.Big(texts[i].text, texts[i].sport, config.TextDelay)
                    : FeedbackCue.Small(texts[i].text, config.TextDelay));
            }

            int total = outcome.Score.Total;
            // On a Clean Sheet move the total already includes the bonus, so one fly covers it.
            if (cleanSheet || total >= config.ScoreFlyMinPoints)
                cues.Add(FeedbackCue.ScoreFlyOf(total, config.TextDelay));

            SortStable(cues);
            return cues;
        }

        public static IReadOnlyList<FeedbackCue> ForPickUp() => new[]
        {
            FeedbackCue.Play(SoundId.PickUp), FeedbackCue.Buzz(HapticKind.Light),
        };

        public static IReadOnlyList<FeedbackCue> ForInvalidDrop() => new[] { FeedbackCue.Play(SoundId.Invalid) };

        public static IReadOnlyList<FeedbackCue> ForNoSpace() => new[]
        {
            FeedbackCue.Play(SoundId.NoSpace), FeedbackCue.Buzz(HapticKind.Medium), FeedbackCue.ShakeOf(0.2f, 0f),
        };

        public static IReadOnlyList<FeedbackCue> ForRevive(IReadOnlyList<Line> clearedLines) => new[]
        {
            FeedbackCue.Wave(clearedLines, 0f),
            FeedbackCue.Burst(ParticleKind.Sparkle, 1f, clearedLines, -1, 0f),
            FeedbackCue.Play(SoundId.Revive),
            FeedbackCue.Buzz(HapticKind.Success),
        };

        /// <summary>Seconds after the fanfare starts at which the announcer says "New best".</summary>
        public const float NewBestVoiceDelay = 0.2f;

        public static IReadOnlyList<FeedbackCue> ForNewBest() => new[]
        {
            FeedbackCue.Burst(ParticleKind.GoldConfetti, 1f, null, -1, 0f),
            FeedbackCue.Play(SoundId.Fanfare),
            FeedbackCue.Play(SoundId.VoiceNewBest, NewBestVoiceDelay),
            FeedbackCue.Buzz(HapticKind.Success),
        };

        public static IReadOnlyList<FeedbackCue> ForCoins(int amount)
        {
            if (amount <= 0) return Array.Empty<FeedbackCue>();
            return new[]
            {
                FeedbackCue.CoinFlyOf(amount, 0f), FeedbackCue.Play(SoundId.Coins), FeedbackCue.Buzz(HapticKind.Light),
            };
        }

        private static SportBonus? PickBonus(IReadOnlyList<SportBonus> bonuses)
        {
            if (bonuses == null || bonuses.Count == 0) return null;
            for (int i = 0; i < bonuses.Count; i++) if (bonuses[i].Perfect) return bonuses[i];
            return bonuses[0];
        }

        private static int DominantSport(IReadOnlyList<LineInfo> infos)
        {
            int best = -1, bestCount = -1;
            for (int i = 0; i < infos.Count; i++)
            {
                if (infos[i].DominantCount > bestCount) { bestCount = infos[i].DominantCount; best = infos[i].DominantSport; }
            }
            return best;
        }

        private static void AddSportSounds(List<FeedbackCue> cues, int sport, bool perfect, float delay)
        {
            switch (sport)
            {
                case 0: cues.Add(FeedbackCue.Play(SoundId.Whistle, delay)); cues.Add(FeedbackCue.Play(SoundId.CrowdShort, delay)); break;
                case 1: cues.Add(FeedbackCue.Play(SoundId.Swish, delay)); break;
                case 2: cues.Add(FeedbackCue.Play(SoundId.Racket, delay)); break;
                case 3: cues.Add(FeedbackCue.Play(SoundId.Spike, delay + SpikeImpactSeconds)); break;
                case 4:
                    cues.Add(FeedbackCue.Play(SoundId.BatCrack, delay + BatContactSeconds));
                    cues.Add(FeedbackCue.Play(SoundId.CrowdShort, delay + BatContactSeconds));
                    break;
            }
            if (perfect) cues.Add(FeedbackCue.Play(SoundId.CrowdLong, delay));
        }

        // Insertion sort by delay: stable, and the lists are tiny.
        private static void SortStable(List<FeedbackCue> cues)
        {
            for (int i = 1; i < cues.Count; i++)
            {
                var c = cues[i];
                int j = i - 1;
                while (j >= 0 && cues[j].Delay > c.Delay) { cues[j + 1] = cues[j]; j--; }
                cues[j + 1] = c;
            }
        }
    }
}
