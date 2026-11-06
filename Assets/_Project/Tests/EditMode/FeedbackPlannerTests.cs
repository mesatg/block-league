using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class FeedbackPlannerTests
    {
        private static readonly string[] Celebrations = { "GOAL!", "SWISH!", "ACE!", "SPIKE!", "HOME RUN!" };
        private readonly FeelConfig _cfg = new FeelConfig();

        private static PlaceOutcome Outcome(int lines = 0, int combo = 1, int total = 0, int cleanSheet = 0, params SportBonus[] bonuses)
        {
            var infos = new List<LineInfo>();
            for (int i = 0; i < lines; i++) infos.Add(new LineInfo(new Line(true, i), 0, 6, 8));
            var clear = lines == 0 ? ClearResult.None : new ClearResult(infos, lines * 8);
            int rest = total - cleanSheet;
            var score = new MoveScore(0, rest, cleanSheet, bonuses);
            var piece = new Piece(PieceShapeLibrary.ById("1x1"), 0);
            return new PlaceOutcome(piece, new CellPos(0, 0), clear, score, combo, false, false);
        }

        private IReadOnlyList<FeedbackCue> Move(PlaceOutcome o) => FeedbackPlanner.ForMove(o, _cfg, Celebrations);
        private static List<FeedbackCue> Of(IReadOnlyList<FeedbackCue> cues, CueKind kind) => cues.Where(c => c.Kind == kind).ToList();
        private static List<SoundId> Sounds(IReadOnlyList<FeedbackCue> cues) => Of(cues, CueKind.Sound).Select(c => c.Sound).ToList();

        [Test]
        public void ForMove_NoClear_BounceAndPlaceOnly()
        {
            var cues = Move(Outcome());
            Assert.AreEqual(3, cues.Count);
            Assert.AreEqual(1, Of(cues, CueKind.PlaceBounce).Count);
            CollectionAssert.AreEqual(new[] { SoundId.Place }, Sounds(cues));
            Assert.AreEqual(HapticKind.Light, Of(cues, CueKind.Haptic).Single().Haptic);
        }

        [Test]
        public void ForMove_OneLine_WaveClearBurstNoPraiseNoShake()
        {
            var cues = Move(Outcome(lines: 1, total: 20));
            Assert.AreEqual(1, Of(cues, CueKind.BoardWave).Count);
            CollectionAssert.Contains(Sounds(cues), SoundId.Clear1);
            CollectionAssert.DoesNotContain(Sounds(cues), SoundId.Praise);
            Assert.AreEqual(1, Of(cues, CueKind.Particles).Count);
            Assert.AreEqual(0, Of(cues, CueKind.Shake).Count);
            Assert.AreEqual(0, Of(cues, CueKind.BigText).Count);
            Assert.AreEqual(0, Of(cues, CueKind.SmallText).Count);
            CollectionAssert.Contains(Of(cues, CueKind.Haptic).Select(c => c.Haptic).ToList(), HapticKind.Medium);
        }

        [TestCase(2, "NICE PLAY!", 0.25f, SoundId.Clear2)]
        [TestCase(3, "GREAT SHOT!", 0.45f, SoundId.Clear3)]
        [TestCase(4, "UNSTOPPABLE!", 0.7f, SoundId.Clear4)]
        [TestCase(5, "UNSTOPPABLE!", 0.7f, SoundId.Clear4)]
        public void ForMove_MultiLine_PraiseShakeAndClearSound(int lines, string praise, float shake, SoundId clear)
        {
            var cues = Move(Outcome(lines: lines, total: 50));
            Assert.AreEqual(praise, Of(cues, CueKind.BigText).Single().Text);
            Assert.AreEqual(shake, Of(cues, CueKind.Shake).Single().Strength, 1e-5f);
            CollectionAssert.Contains(Sounds(cues), clear);
            CollectionAssert.Contains(Sounds(cues), SoundId.Praise);
        }

        [Test]
        public void ForMove_Combo3_ComboTextAndNoteStep2()
        {
            var cues = Move(Outcome(lines: 1, combo: 3, total: 30));
            Assert.AreEqual(3, Of(cues, CueKind.ComboText).Single().Value);
            Assert.AreEqual(2, Of(cues, CueKind.Sound).Single(c => c.Sound == SoundId.Combo).Value);
        }

        [Test]
        public void ForMove_Combo15_NoteCappedAt8()
        {
            var cues = Move(Outcome(lines: 1, combo: 15, total: 30));
            Assert.AreEqual(8, Of(cues, CueKind.Sound).Single(c => c.Sound == SoundId.Combo).Value);
        }

        [Test]
        public void ForMove_Combo1_NoComboCues()
        {
            var cues = Move(Outcome(lines: 1, combo: 1, total: 30));
            Assert.AreEqual(0, Of(cues, CueKind.ComboText).Count);
            CollectionAssert.DoesNotContain(Sounds(cues), SoundId.Combo);
        }

        [Test]
        public void ForMove_SportBonus_CelebrationIsBigText_PraiseIsSmall()
        {
            var bonus = new SportBonus(new Line(true, 0), 0, false);
            var cues = Move(Outcome(lines: 2, total: 60, bonuses: bonus));
            var big = Of(cues, CueKind.BigText).Single();
            Assert.AreEqual("GOAL!", big.Text);
            Assert.AreEqual(0, big.Sport);
            Assert.AreEqual("NICE PLAY!", Of(cues, CueKind.SmallText).Single().Text);
            CollectionAssert.IsSupersetOf(Sounds(cues), new[] { SoundId.Whistle, SoundId.CrowdShort });
            var celebrate = Of(cues, CueKind.SportCelebration).Single();
            Assert.AreEqual(0, celebrate.Sport);
            Assert.AreEqual(0, celebrate.Value);
            Assert.AreEqual(ParticleKind.Confetti, Of(cues, CueKind.Particles).Last().Particles);
            CollectionAssert.Contains(Of(cues, CueKind.Haptic).Select(c => c.Haptic).ToList(), HapticKind.Success);
            Assert.AreEqual(0, Of(cues, CueKind.Flash).Count);
        }

        [Test]
        public void ForMove_Perfect_FlashShakeGoldConfettiCrowdLong()
        {
            var bonus = new SportBonus(new Line(true, 0), 1, true);
            var cues = Move(Outcome(lines: 1, total: 60, bonuses: bonus));
            Assert.AreEqual("PERFECT SWISH!", Of(cues, CueKind.BigText).Single().Text);
            Assert.AreEqual(1, Of(cues, CueKind.Flash).Count);
            Assert.AreEqual(1f, Of(cues, CueKind.Shake).Single().Strength);
            Assert.AreEqual(ParticleKind.GoldConfetti, Of(cues, CueKind.Particles).Last().Particles);
            CollectionAssert.Contains(Sounds(cues), SoundId.CrowdLong);
            Assert.AreEqual(1, Of(cues, CueKind.SportCelebration).Single().Value);
        }

        [Test]
        public void ForMove_PerfectBonusPreferredOverFirst()
        {
            var plain = new SportBonus(new Line(true, 0), 0, false);
            var perfect = new SportBonus(new Line(true, 1), 2, true);
            var cues = Move(Outcome(lines: 2, total: 60, bonuses: new[] { plain, perfect }));
            Assert.AreEqual("PERFECT ACE!", Of(cues, CueKind.BigText).Single().Text);
        }

        [TestCase(0, new[] { SoundId.Whistle, SoundId.CrowdShort })]
        [TestCase(1, new[] { SoundId.Swish })]
        [TestCase(2, new[] { SoundId.Racket })]
        [TestCase(3, new[] { SoundId.Spike })]
        [TestCase(4, new[] { SoundId.BatCrack, SoundId.CrowdShort })]
        public void ForMove_EachSportsSounds(int sport, SoundId[] expected)
        {
            var bonus = new SportBonus(new Line(true, 0), sport, false);
            var cues = Move(Outcome(lines: 1, total: 60, bonuses: bonus));
            var sounds = Sounds(cues);
            foreach (var s in expected) CollectionAssert.Contains(sounds, s);
            CollectionAssert.DoesNotContain(sounds, SoundId.CrowdLong);
        }

        [Test]
        public void ForMove_BatCrackAndSpike_PlayAtTheMotionsContactMoment()
        {
            var config = new FeelConfig();
            var bat = Move(Outcome(lines: 1, total: 60, bonuses: new SportBonus(new Line(true, 0), 4, false)));
            var crack = bat.Single(c => c.Kind == CueKind.Sound && c.Sound == SoundId.BatCrack);
            var celebrate = Of(bat, CueKind.SportCelebration).Single();
            Assert.AreEqual(1, bat.Count(c => c.Kind == CueKind.Sound && c.Sound == SoundId.BatCrack), "one crack, no second play");
            Assert.AreEqual(celebrate.Delay + FeedbackPlanner.BatContactSeconds, crack.Delay, 1e-4f);

            var volley = Move(Outcome(lines: 1, total: 60, bonuses: new SportBonus(new Line(true, 0), 3, false)));
            var spike = volley.Single(c => c.Kind == CueKind.Sound && c.Sound == SoundId.Spike);
            Assert.AreEqual(Of(volley, CueKind.SportCelebration).Single().Delay + FeedbackPlanner.SpikeImpactSeconds, spike.Delay, 1e-4f);
        }

        [Test]
        public void ForMove_PerfectFlashIsGold_CleanSheetFlashIsWhite()
        {
            var perfect = Move(Outcome(lines: 1, total: 60, bonuses: new SportBonus(new Line(true, 0), 1, true)));
            Assert.AreEqual(FeedbackCue.FlashGold, Of(perfect, CueKind.Flash).Single().Value);
            Assert.AreEqual(FeedbackCue.PerfectFlashStrength, Of(perfect, CueKind.Flash).Single().Strength, 1e-4f);
            var sheet = Move(Outcome(lines: 2, total: 302, cleanSheet: 300));
            Assert.AreEqual(FeedbackCue.FlashWhite, Of(sheet, CueKind.Flash).Single().Value);
            Assert.AreEqual(FeedbackCue.CleanSheetFlashStrength, Of(sheet, CueKind.Flash).Single().Strength, 1e-4f);
            Assert.Less(FeedbackCue.CleanSheetFlashStrength, 0.4f, "short and low: the rainbow text must stay readable");
            Assert.Less(FeedbackCue.PerfectFlashStrength, 0.6f);
        }

        [Test]
        public void ForMove_BonusAndCleanSheet_OneSuccessHaptic()
        {
            var bonus = new SportBonus(new Line(true, 0), 0, true);
            var cues = Move(Outcome(lines: 1, total: 400, cleanSheet: 300, bonuses: bonus));
            Assert.AreEqual(1, Of(cues, CueKind.Haptic).Count(c => c.Haptic == HapticKind.Success));
            Assert.AreEqual(1, Of(Move(Outcome(lines: 2, total: 302, cleanSheet: 300)), CueKind.Haptic).Count(c => c.Haptic == HapticKind.Success),
                "a Clean Sheet without a bonus still buzzes once");
        }

        [Test]
        public void ForMove_CleanSheet_ReplacesPraise_FliesTotalOnce()
        {
            var cues = Move(Outcome(lines: 2, total: 302, cleanSheet: 300));
            Assert.AreEqual("CLEAN SHEET!", Of(cues, CueKind.BigText).Single().Text);
            Assert.AreEqual(0, Of(cues, CueKind.SmallText).Count);
            Assert.AreEqual(1, Of(cues, CueKind.Flash).Count);
            var fly = Of(cues, CueKind.ScoreFly).Single();
            Assert.AreEqual(302, fly.Value);
            CollectionAssert.Contains(Sounds(cues), SoundId.Fanfare);
            CollectionAssert.DoesNotContain(Sounds(cues), SoundId.Praise);
            CollectionAssert.Contains(Of(cues, CueKind.Haptic).Select(c => c.Haptic).ToList(), HapticKind.Success);
        }

        [Test]
        public void ForMove_CleanSheetWithOtherPoints_SingleScoreFly()
        {
            var cues = Move(Outcome(lines: 4, combo: 3, total: 900, cleanSheet: 300));
            var fly = Of(cues, CueKind.ScoreFly).Single();
            Assert.AreEqual(900, fly.Value);
        }

        [Test]
        public void ForMove_ScoreFly_OnlyFrom100()
        {
            Assert.AreEqual(0, Of(Move(Outcome(lines: 1, total: 99)), CueKind.ScoreFly).Count);
            var fly = Of(Move(Outcome(lines: 1, total: 100)), CueKind.ScoreFly).Single();
            Assert.AreEqual(100, fly.Value);
        }

        [Test]
        public void ForMove_EverythingAtOnce_OneBigTextAndCaps()
        {
            var bonus = new SportBonus(new Line(true, 0), 4, true);
            var cues = Move(Outcome(lines: 4, combo: 15, total: 900, cleanSheet: 300, bonuses: bonus));
            var big = Of(cues, CueKind.BigText).Single();
            Assert.AreEqual("PERFECT HOME RUN!", big.Text);
            var small = Of(cues, CueKind.SmallText).Select(c => c.Text).ToList();
            CollectionAssert.AreEqual(new[] { "CLEAN SHEET!" }, small);
            Assert.AreEqual(8, Of(cues, CueKind.Sound).Single(c => c.Sound == SoundId.Combo).Value);
            Assert.AreEqual(1, Of(cues, CueKind.ComboText).Count);
        }

        [Test]
        public void ForMove_CleanSheetAndPraise_PraiseDropped()
        {
            var cues = Move(Outcome(lines: 3, total: 700, cleanSheet: 300));
            Assert.AreEqual("CLEAN SHEET!", Of(cues, CueKind.BigText).Single().Text);
            Assert.IsFalse(cues.Any(c => c.Text == "GREAT SHOT!"));
        }

        [Test]
        public void ForMove_CueOrder_TextAfterWave()
        {
            var bonus = new SportBonus(new Line(true, 0), 0, true);
            var cues = Move(Outcome(lines: 3, combo: 3, total: 400, cleanSheet: 300, bonuses: bonus));
            float wave = Of(cues, CueKind.BoardWave).Single().Delay;
            foreach (var c in cues.Where(c => c.Kind == CueKind.BigText || c.Kind == CueKind.SmallText))
                Assert.GreaterOrEqual(c.Delay, wave);
            foreach (var kind in cues.Select(c => c.Kind).Distinct())
            {
                var delays = Of(cues, kind).Select(c => c.Delay).ToList();
                for (int i = 1; i < delays.Count; i++) Assert.GreaterOrEqual(delays[i], delays[i - 1], kind.ToString());
            }
            Assert.AreEqual(0f, cues[0].Delay);
        }

        [Test]
        public void ForMove_ShakeStrengthsComeFromConfig()
        {
            _cfg.ShakeByLines = new[] { 0f, 0f, 0.1f, 0.2f, 0.3f };
            Assert.AreEqual(0.2f, Of(Move(Outcome(lines: 3, total: 10)), CueKind.Shake).Single().Strength, 1e-5f);
        }

        [Test]
        public void ForMove_BurstCarriesLinesAndDominantSport()
        {
            var cues = Move(Outcome(lines: 2, total: 10));
            var burst = Of(cues, CueKind.Particles).Single();
            Assert.AreEqual(2, burst.Lines.Count);
            Assert.AreEqual(0, burst.Sport);
            Assert.AreEqual(0.5f, burst.Strength, 1e-5f);
        }

        [Test]
        public void ForCoins_Zero_Empty()
        {
            Assert.AreEqual(0, FeedbackPlanner.ForCoins(0).Count);
            Assert.AreEqual(0, FeedbackPlanner.ForCoins(-3).Count);
            var cues = FeedbackPlanner.ForCoins(25);
            Assert.AreEqual(25, Of(cues, CueKind.CoinFly).Single().Value);
            CollectionAssert.Contains(Sounds(cues), SoundId.Coins);
        }

        [Test]
        public void ForRevive_WavesTheGivenLines()
        {
            var lines = new[] { new Line(true, 3), new Line(false, 5) };
            var cues = FeedbackPlanner.ForRevive(lines);
            Assert.AreSame(lines, Of(cues, CueKind.BoardWave).Single().Lines);
            Assert.AreEqual(ParticleKind.Sparkle, Of(cues, CueKind.Particles).Single().Particles);
            CollectionAssert.Contains(Sounds(cues), SoundId.Revive);
            Assert.AreEqual(HapticKind.Success, Of(cues, CueKind.Haptic).Single().Haptic);
        }

        [Test]
        public void SimpleMoments_HaveTheirCues()
        {
            var pick = FeedbackPlanner.ForPickUp();
            CollectionAssert.AreEqual(new[] { SoundId.PickUp }, Sounds(pick));
            Assert.AreEqual(HapticKind.Light, Of(pick, CueKind.Haptic).Single().Haptic);

            CollectionAssert.AreEqual(new[] { SoundId.Invalid }, Sounds(FeedbackPlanner.ForInvalidDrop()));

            var none = FeedbackPlanner.ForNoSpace();
            CollectionAssert.AreEqual(new[] { SoundId.NoSpace }, Sounds(none));
            Assert.AreEqual(0.2f, Of(none, CueKind.Shake).Single().Strength, 1e-5f);
            Assert.AreEqual(HapticKind.Medium, Of(none, CueKind.Haptic).Single().Haptic);

            var best = FeedbackPlanner.ForNewBest();
            Assert.AreEqual(ParticleKind.GoldConfetti, Of(best, CueKind.Particles).Single().Particles);
            CollectionAssert.AreEqual(new[] { SoundId.Fanfare, SoundId.VoiceNewBest }, Sounds(best));
            Assert.AreEqual(HapticKind.Success, Of(best, CueKind.Haptic).Single().Haptic);
        }

        private static List<SoundId> Voices(IReadOnlyList<FeedbackCue> cues) => Sounds(cues).Where(id => id >= SoundId.VoiceGoal && id <= SoundId.VoiceNewBest).ToList();

        [TestCase(0, SoundId.VoiceGoal)]
        [TestCase(1, SoundId.VoiceSwish)]
        [TestCase(2, SoundId.VoiceAce)]
        [TestCase(3, SoundId.VoiceSpike)]
        [TestCase(4, SoundId.VoiceHomeRun)]
        public void ForMove_SportBonus_SaysItsSportWord(int sport, SoundId voice)
        {
            var cues = Move(Outcome(lines: 1, total: 60, bonuses: new SportBonus(new Line(true, 0), sport, false)));
            CollectionAssert.AreEqual(new[] { voice }, Voices(cues));
            Assert.AreEqual(_cfg.TextDelay, cues.Single(c => c.Kind == CueKind.Sound && c.Sound == voice).Delay, 1e-5f, "timed with the big text");
        }

        [Test]
        public void ForMove_PerfectBonus_SaysPerfectNotTheSportWord()
        {
            var cues = Move(Outcome(lines: 1, total: 60, bonuses: new SportBonus(new Line(true, 0), 1, true)));
            CollectionAssert.AreEqual(new[] { SoundId.VoicePerfect }, Voices(cues));
        }

        [Test]
        public void ForMove_CleanSheet_SaysCleanSheet()
        {
            var cues = Move(Outcome(lines: 3, total: 400, cleanSheet: 300));
            CollectionAssert.AreEqual(new[] { SoundId.VoiceCleanSheet }, Voices(cues));
        }

        [TestCase(2, SoundId.VoiceNicePlay)]
        [TestCase(3, SoundId.VoiceGreatShot)]
        [TestCase(4, SoundId.VoiceUnstoppable)]
        [TestCase(6, SoundId.VoiceUnstoppable)]
        public void ForMove_Praise_SaysThePraise(int lines, SoundId voice)
        {
            var cues = Move(Outcome(lines: lines, total: 80));
            CollectionAssert.AreEqual(new[] { voice }, Voices(cues));
        }

        [Test]
        public void ForMove_NoBigText_NoVoice()
        {
            Assert.AreEqual(0, Voices(Move(Outcome())).Count);
            Assert.AreEqual(0, Voices(Move(Outcome(lines: 1, total: 20))).Count, "one line has no praise");
        }

        [Test]
        public void ForMove_EverythingAtOnce_OneVoiceFollowingTheBigText()
        {
            var bonus = new SportBonus(new Line(true, 0), 4, true);
            var cues = Move(Outcome(lines: 4, combo: 15, total: 900, cleanSheet: 300, bonuses: bonus));
            CollectionAssert.AreEqual(new[] { SoundId.VoicePerfect }, Voices(cues));
            var bonusNoName = FeedbackPlanner.ForMove(Outcome(lines: 4, total: 900, cleanSheet: 300, bonuses: bonus), _cfg, new string[] { "", "", "", "", "" });
            CollectionAssert.AreEqual(new[] { SoundId.VoiceCleanSheet }, Voices(bonusNoName), "no sport text: the Clean Sheet is the big text");
        }

        [Test]
        public void ForNewBest_AddsTheVoice()
        {
            CollectionAssert.Contains(Sounds(FeedbackPlanner.ForNewBest()), SoundId.VoiceNewBest);
        }

        [Test]
        public void VoiceIds_AreAppendedAtTheEnd()
        {
            Assert.AreEqual(26, (int)SoundId.VoiceGoal, "Music stays 25, so serialized ids keep their values");
            Assert.AreEqual(25, (int)SoundId.Music);
            Assert.AreEqual((int)SoundId.VoiceGoal + 10, (int)SoundId.VoiceNewBest);
            Assert.AreEqual((int)SoundId.VoiceNewBest + 1, (int)SoundId.MusicGame, "the game music is appended after the voices");
        }

        [Test]
        public void PraiseTable_Copy()
        {
            Assert.AreEqual(string.Empty, PraiseTable.ForLines(0));
            Assert.AreEqual(string.Empty, PraiseTable.ForLines(1));
            Assert.AreEqual("NICE PLAY!", PraiseTable.ForLines(2));
            Assert.AreEqual("GREAT SHOT!", PraiseTable.ForLines(3));
            Assert.AreEqual("UNSTOPPABLE!", PraiseTable.ForLines(4));
            Assert.AreEqual("UNSTOPPABLE!", PraiseTable.ForLines(7));
            Assert.AreEqual("CLEAN SHEET!", PraiseTable.CleanSheet);
        }

        [Test]
        public void FeelConfig_Defaults()
        {
            var c = new FeelConfig();
            CollectionAssert.AreEqual(new[] { 0f, 0f, 0.25f, 0.45f, 0.7f }, c.ShakeByLines);
            Assert.AreEqual(1f, c.PerfectShake);
            Assert.AreEqual(8, c.MaxComboSteps);
            Assert.AreEqual(100, c.ScoreFlyMinPoints);
            Assert.AreEqual(300, c.MaxParticles);
            Assert.AreEqual(12, c.MaxVoices);
            Assert.AreEqual(0.4f, c.MusicDuck);
        }
    }
}
