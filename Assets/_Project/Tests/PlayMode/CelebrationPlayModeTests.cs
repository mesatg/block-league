using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BlockLeague.Core;
using BlockLeague.Services;
using BlockLeague.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BlockLeague.Game.Tests
{
    /// <summary>The CelebrationPlayer: texts, combo, sport motions, flying score and coins (Plan 5B Task 7).</summary>
    public class CelebrationPlayModeTests
    {
        private string _saveDir;
        private AppRoot _app;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "bl-celebrate-" + Guid.NewGuid().ToString("N"));
            PlayerProfile.SaveDirectoryOverride = _saveDir;
            AppRoot.ServicesOverride = new AppServices
            {
                Ads = new FakeAdsService(), Iap = new FakeIapService(), Consent = new FakeConsentService(),
                Analytics = new FakeAnalyticsService(), Haptics = new FakeHapticsService(), Clock = new TestClock(),
            };
            AppRoot.SkipSplash = true;
        }

        [TearDown]
        public void TearDown()
        {
            Tween.KillEverything();
            AppRoot.ServicesOverride = null;
            AppRoot.SkipSplash = false;
            PlayerProfile.SaveDirectoryOverride = null;
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private IEnumerator Launch()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = UnityEngine.Object.FindFirstObjectByType<AppRoot>();
            Assert.IsNotNull(_app);
            Assert.IsNotNull(_app.Celebrations, "the AppRoot builds the celebration player");
            Assert.AreSame(_app.Celebrations, _app.Feel.Celebrations);
        }

        private static PlaceOutcome Move(int lines, int combo, int total, params SportBonus[] bonuses)
        {
            var infos = new List<LineInfo>();
            for (int i = 0; i < lines; i++) infos.Add(new LineInfo(new Line(true, i), 0, 8, 8));
            var piece = new Piece(PieceShapeLibrary.ById("1x1"), 0);
            var score = new MoveScore(10, total - 10, 0, new List<SportBonus>(bonuses));
            return new PlaceOutcome(piece, new CellPos(0, 0), new ClearResult(infos, lines * 8), score, combo, false, false);
        }

        private string[] CelebrationNames()
        {
            var sports = _app.Game.mode.sports;
            var names = new string[sports.Length];
            for (int i = 0; i < names.Length; i++) names[i] = sports[i].celebration;
            return names;
        }

        private static int ActiveTexts(Transform root, string name)
        {
            int n = 0;
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(false))
                if (t.name == name) n++;
            return n;
        }

        [Test]
        public void Tween_KillAll_SkipsTargetsThatWereDestroyed()
        {
            var doomed = new GameObject("doomed");
            var keeper = new GameObject("keeper");
            Tween.Scale(doomed.transform, Vector3.zero, 1f, Ease.Linear);
            Tween.Scale(keeper.transform, Vector3.zero, 1f, Ease.Linear);
            UnityEngine.Object.DestroyImmediate(doomed);
            int active = Tween.Active;

            Assert.DoesNotThrow(() => Tween.KillAll(keeper.transform));
            Assert.AreEqual(active - 2, Tween.Active, "the destroyed target's tween is dropped along with the keeper's");
            UnityEngine.Object.DestroyImmediate(keeper);
        }

        // ---- texts ----

        [UnityTest]
        public IEnumerator SportBonusWithoutVoiceClips_PlaysEverythingElse_NoWarning()
        {
            yield return Launch();
            Assert.IsNull(_app.sounds.Pick(SoundId.VoiceGoal), "no announcer recordings are imported");
            int warnings = 0;
            void Count(string text, string stack, LogType type) { if (type == LogType.Warning && text.Contains("Voice")) warnings++; }
            Application.logMessageReceived += Count;
            try
            {
                int whistle = _app.Audio.AcceptedCount(SoundId.Whistle);
                int praise = _app.Audio.AcceptedCount(SoundId.Praise);
                var bonus = new SportBonus(new Line(true, 0), 0, false);
                _app.Feel.Play(FeedbackPlanner.ForMove(Move(2, 1, 220, bonus), new FeelConfig(), CelebrationNames()));
                yield return new WaitForSecondsRealtime(0.4f);

                Assert.AreEqual("GOAL!", _app.Celebrations.CurrentBigText);
                Assert.AreEqual(whistle + 1, _app.Audio.AcceptedCount(SoundId.Whistle));
                Assert.AreEqual(praise + 1, _app.Audio.AcceptedCount(SoundId.Praise));
                Assert.AreEqual(1, _app.Audio.AcceptedCount(SoundId.VoiceGoal), "the voice cue reached the audio controller");
            }
            finally { Application.logMessageReceived -= Count; }
            Assert.AreEqual(0, warnings, "a missing voice is skipped silently");
        }

        [UnityTest]
        public IEnumerator SportBonus_ShowsCelebrationAsBigText_PraiseSmall()
        {
            yield return Launch();
            var bonus = new SportBonus(new Line(true, 0), 0, false);
            var cues = FeedbackPlanner.ForMove(Move(2, 1, 220, bonus), new FeelConfig(), CelebrationNames());
            _app.Feel.Play(cues);
            Assert.IsFalse(_app.Celebrations.HasBigText, "the texts wait for the text delay");

            yield return new WaitForSecondsRealtime(0.35f);
            Assert.IsTrue(_app.Celebrations.HasBigText);
            Assert.AreEqual("GOAL!", _app.Celebrations.CurrentBigText);
            Assert.IsTrue(_app.Celebrations.HasSmallText);
            Assert.AreEqual("NICE PLAY!", _app.Celebrations.CurrentSmallText);
            Assert.AreEqual(1, ActiveTexts(_app.Hud.transform, "BigText"));
        }

        [UnityTest]
        public IEnumerator OnlyOneBigTextAtATime()
        {
            yield return Launch();
            var c = _app.Celebrations;
            c.BigText("GOAL!", 0);
            c.SmallText("NICE PLAY!");
            c.BigText("SWISH!", 1);

            Assert.AreEqual("SWISH!", c.CurrentBigText);
            Assert.IsFalse(c.HasSmallText, "a new big text takes the old small text away");
            Assert.AreEqual(1, ActiveTexts(_app.Hud.transform, "BigText"));
            yield return null;
            Assert.AreEqual(1, ActiveTexts(_app.Hud.transform, "BigText"));
        }

        [UnityTest]
        public IEnumerator BigText_PunchesInHoldsAndFades()
        {
            yield return Launch();
            var c = _app.Celebrations;
            c.BigText("GREAT SHOT!", -1);
            var rt = (RectTransform)_app.Hud.transform.Find("Celebrations/BigText");
            Assert.AreEqual(0f, rt.localScale.x, 1e-4f, "starts at nothing");

            yield return new WaitForSecondsRealtime(0.15f);
            Assert.Greater(rt.localScale.x, 1.05f, "overshoots before settling");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(1f, rt.localScale.x, 0.02f, "settled");
            Assert.IsTrue(c.HasBigText, "held");

            yield return new WaitForSecondsRealtime(1.2f);
            Assert.IsFalse(c.HasBigText, "faded away");
            Assert.AreEqual(0, ActiveTexts(_app.Hud.transform, "BigText"));
        }

        [UnityTest]
        public IEnumerator SmallText_AloneSitsInTheMiddle_UnderBigOtherwise()
        {
            yield return Launch();
            var c = _app.Celebrations;
            var small = (RectTransform)_app.Hud.transform.Find("Celebrations/SmallText");
            var big = (RectTransform)_app.Hud.transform.Find("Celebrations/BigText");

            c.SmallText("NICE PLAY!");
            float alone = small.anchoredPosition.y;
            c.Clear();
            c.BigText("GOAL!", 0);
            c.SmallText("NICE PLAY!");

            Assert.AreEqual(big.anchoredPosition.y - 125f, small.anchoredPosition.y, 1f, "under the big text");
            Assert.Less(alone, big.anchoredPosition.y, "alone it sits in the middle, lower than where the big text goes");
        }

        // ---- combo ----

        [UnityTest]
        public IEnumerator ComboText_ColourSteps()
        {
            yield return Launch();
            var c = _app.Celebrations;
            c.Combo(2);
            Assert.IsTrue(c.ComboVisible);
            Assert.AreEqual("COMBO x2", c.ComboLabel);
            Assert.AreEqual(Color.white, c.ComboColor);
            c.Combo(3);
            Assert.AreEqual(Color.white, c.ComboColor);
            c.Combo(4);
            Assert.AreEqual(new Color32(0xFF, 0xC5, 0x31, 0xFF), (Color32)c.ComboColor);
            c.Combo(5);
            Assert.AreEqual(new Color32(0xFF, 0xC5, 0x31, 0xFF), (Color32)c.ComboColor);
            c.Combo(6);
            Assert.AreEqual(new Color32(0xF0, 0x4A, 0x3E, 0xFF), (Color32)c.ComboColor);
            c.Combo(11);
            Assert.AreEqual(new Color32(0xF0, 0x4A, 0x3E, 0xFF), (Color32)c.ComboColor);
            Assert.AreEqual("COMBO x11", c.ComboLabel);
        }

        [UnityTest]
        public IEnumerator ComboText_HiddenBelowTwo_AndPopsOnEveryIncrease()
        {
            yield return Launch();
            var c = _app.Celebrations;
            var rt = (RectTransform)_app.Hud.transform.Find("Content/Combo");
            c.Combo(2);
            Assert.Greater(rt.localScale.x, 1.2f, "pops in big and settles");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(1f, rt.localScale.x, 0.02f);

            c.Combo(3);
            Assert.Greater(rt.localScale.x, 1.2f, "pops again on the increase");

            c.Combo(1);
            Assert.IsFalse(c.ComboVisible);
            c.Combo(0);
            Assert.IsFalse(c.ComboVisible);
        }

        [UnityTest]
        public IEnumerator ComboText_AfterPause_FollowsTheSession()
        {
            yield return Launch();
            var session = _app.Game.Session;
            // Play the tutorial's first scripted clear so the session itself holds a combo, then show it through the cue.
            Assert.IsTrue(_app.Game.TryPlaceFromTray(0, new CellPos(6, 0)));
            Assert.AreEqual(1, session.Combo);
            _app.Celebrations.Combo(3); // what the move's cue would show for a streak
            Assert.IsTrue(_app.Celebrations.ComboVisible);

            _app.OpenPause();
            Assert.IsFalse(_app.Celebrations.ComboVisible, "the interruption cleared it");
            yield return null;
            yield return null;
            Assert.IsFalse(_app.Celebrations.ComboVisible, "the session's combo is below x2, so nothing is shown");
        }

        // ---- sport motions ----

        [UnityTest]
        public IEnumerator EachSportMotion_RunsAndEnds([Values(0, 1, 2, 3, 4)] int sport, [Values(false, true)] bool perfect)
        {
            yield return Launch();
            var c = _app.Celebrations;
            c.Sport(sport, perfect);
            Assert.IsTrue(c.IsMotionPlaying);
            yield return null;

            float seen = 0f;
            int mostObjects = c.ActiveMotionObjects;
            Assert.Greater(mostObjects, 0, "motion objects are on screen");
            while (c.IsMotionPlaying && seen < 1.5f)
            {
                yield return null;
                seen += Time.unscaledDeltaTime;
                mostObjects = Mathf.Max(mostObjects, c.ActiveMotionObjects);
            }
            Assert.LessOrEqual(seen, 1.25f, "every motion ends within about a second");
            Assert.AreEqual(0, c.ActiveMotionObjects, "motion objects are switched off at the end");
            Assert.GreaterOrEqual(mostObjects, 2, "ball and more");
        }

        [UnityTest]
        public IEnumerator NewSportMotion_ReplacesTheRunningOne()
        {
            yield return Launch();
            var c = _app.Celebrations;
            c.Sport(0, false);
            yield return new WaitForSecondsRealtime(0.2f);
            c.Sport(4, false);
            Assert.IsTrue(c.IsMotionPlaying);
            c.Clear();
            Assert.IsFalse(c.IsMotionPlaying);
            Assert.AreEqual(0, c.ActiveMotionObjects);
        }

        [UnityTest]
        public IEnumerator Baseball_SwingsAVisibleBat_ThenLosesIt_AndHasNoVolleyNet()
        {
            yield return Launch();
            var c = _app.Celebrations;
            c.Sport(4, false);
            c.Advance(0.1f);
            Assert.IsTrue(c.MotionShowsBat, "the bat is on screen during the swing");
            Assert.IsFalse(c.MotionShowsVolleyNet);
            Assert.IsFalse(c.MotionShowsContactFlash, "no flash before the contact");
            c.Advance(0.11f); // 0.21 s: just after the contact
            Assert.IsTrue(c.MotionShowsContactFlash, "the flash at the contact");
            c.Advance(0.15f);
            Assert.IsFalse(c.MotionShowsContactFlash);
            c.Advance(0.3f);
            Assert.IsFalse(c.MotionShowsBat, "the bat has faded after the follow-through");
            Assert.IsTrue(c.IsMotionPlaying, "the ball is still flying");
            c.Clear();
            Assert.IsFalse(c.MotionShowsBat);
        }

        [UnityTest]
        public IEnumerator Volleyball_ShowsANet_NoBat()
        {
            yield return Launch();
            var c = _app.Celebrations;
            c.Sport(3, false);
            c.Advance(0.15f);
            Assert.IsTrue(c.MotionShowsVolleyNet);
            Assert.IsFalse(c.MotionShowsBat);
            c.Advance(0.2f);
            Assert.IsTrue(c.MotionShowsVolleyNet, "the net stays while the ball is slammed");
            c.Clear();
            Assert.IsFalse(c.MotionShowsVolleyNet);
        }

        // ---- the three big moments ----

        [UnityTest]
        public IEnumerator Perfect_IsGold_CleanSheet_IsRainbow_AndClearLeavesNothing()
        {
            yield return Launch();
            var c = _app.Celebrations;

            c.BigText("PERFECT SWISH!", 1);
            Assert.IsTrue(c.GoldTextActive);
            Assert.IsFalse(c.RainbowTextActive);
            Assert.IsFalse(c.EdgeGlowActive, "Perfect has no rainbow wave");
            Assert.AreEqual(0, c.LiveConfetti);

            c.BigText(PraiseTable.CleanSheet, -1);
            Assert.IsTrue(c.RainbowTextActive);
            Assert.IsFalse(c.GoldTextActive);
            Assert.IsTrue(c.EdgeGlowActive, "a glow wave from the board edges");
            Assert.IsFalse(c.EdgeGlowIsFire);
            Assert.Greater(c.LiveConfetti, 60, "the rain is falling");
            c.Advance(0.5f);
            c.Advance(0.5f);
            Assert.Greater(c.LiveConfetti, 0);

            c.BigText("NICE PLAY!", -1);
            Assert.IsFalse(c.RainbowTextActive);
            Assert.IsFalse(c.GoldTextActive);

            c.BigText(PraiseTable.CleanSheet, -1);
            c.Clear();
            Assert.IsFalse(c.RainbowTextActive);
            Assert.IsFalse(c.EdgeGlowActive);
            Assert.AreEqual(0, c.LiveConfetti);
        }

        [UnityTest]
        public IEnumerator CleanSheet_UnderASportCelebration_StillRainsConfetti()
        {
            yield return Launch();
            var c = _app.Celebrations;
            c.BigText("GOAL!", 0);
            c.SmallText(PraiseTable.CleanSheet);
            Assert.Greater(c.LiveConfetti, 0);
            Assert.IsFalse(c.RainbowTextActive, "only the big text cycles colours");
            c.Clear();
        }

        [UnityTest]
        public IEnumerator Combo6Plus_FlickersAndPulsesWithGrowth_Capped()
        {
            yield return Launch();
            var c = _app.Celebrations;

            c.Combo(5);
            Assert.IsFalse(c.EdgeGlowActive, "no fire below x6");

            c.Combo(6);
            Assert.IsTrue(c.EdgeGlowIsFire);
            float s6 = c.FirePulseStrength;
            c.Combo(7);
            float s7 = c.FirePulseStrength;
            Assert.Greater(s7, s6, "every step pulses a bit harder");
            c.Combo(20);
            Assert.AreEqual(1f, c.FirePulseStrength, 1e-4f, "capped");

            // The text flickers between red and orange while it burns.
            float minG = 1f, maxG = 0f;
            for (int i = 0; i < 40; i++)
            {
                c.Advance(1f / 60f);
                var col = c.ComboColor;
                minG = Mathf.Min(minG, col.g);
                maxG = Mathf.Max(maxG, col.g);
                Assert.GreaterOrEqual(col.r, 0.9f);
                Assert.LessOrEqual(col.g, 0.56f);
            }
            Assert.Greater(maxG - minG, 0.15f, "the colour moves between red and orange");

            c.Clear();
            Assert.IsFalse(c.EdgeGlowActive);
        }

        // ---- flying score and coins ----

        [UnityTest]
        public IEnumerator ScoreFly_AppearsForBigMovesAndLands()
        {
            yield return Launch();
            var c = _app.Celebrations;
            var big = FeedbackPlanner.ForMove(Move(2, 1, 250), new FeelConfig(), CelebrationNames());
            var small = FeedbackPlanner.ForMove(Move(0, 0, 12), new FeelConfig(), CelebrationNames());
            _app.Feel.Play(small);
            _app.Feel.Play(big);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(1, c.LiveScoreFlies, "only the move that scored 100 or more flies");

            int before = c.PulseCount;
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.AreEqual(0, c.LiveScoreFlies);
            Assert.Greater(c.PulseCount, before, "the score label pulsed when it arrived");
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(Vector3.one, _app.Hud.ScoreText.rectTransform.localScale, "the label is back at rest");
        }

        [UnityTest]
        public IEnumerator DailyClaim_FliesCoins()
        {
            yield return Launch();
            _app.GoHome();
            yield return null;
            _app.OpenDaily();
            yield return null;
            Assert.IsTrue(_app.Daily.ClaimButton.interactable);
            int coinsBefore = _app.Audio.AcceptedCount(SoundId.Coins);

            _app.Daily.ClaimButton.onClick.Invoke();
            Assert.Greater(_app.Celebrations.LiveCoinFlies, 0, "coins are in the air");
            Assert.LessOrEqual(_app.Celebrations.LiveCoinFlies, 10);
            Assert.AreEqual(coinsBefore + 1, _app.Audio.AcceptedCount(SoundId.Coins));

            yield return new WaitForSecondsRealtime(1.8f);
            Assert.AreEqual(0, _app.Celebrations.LiveCoinFlies, "they all landed");
            Assert.Greater(_app.Celebrations.PulseCount, 0, "the pill pulsed");
            Assert.AreEqual(Vector3.one, _app.Home.CoinPill.localScale, "and is back at rest");
        }

        [UnityTest]
        public IEnumerator Results_NewBest_PlaysFanfareAndConfetti()
        {
            yield return Launch();
            _app.Game.SetVisible(false);
            _app.Router.Show(_app.Results);
            int fanfare = _app.Audio.AcceptedCount(SoundId.Fanfare);

            _app.Results.Show(new GameResult(900, 40, newBest: true));
            Assert.AreEqual(fanfare + 1, _app.Audio.AcceptedCount(SoundId.Fanfare));
            Assert.Greater(_app.Celebrations.LiveConfetti, 0, "confetti over the results screen");
            Assert.Greater(_app.Celebrations.LiveCoinFlies, 0, "the coins fly too");

            yield return new WaitForSecondsRealtime(3.2f);
            Assert.AreEqual(0, _app.Celebrations.LiveConfetti);
            Assert.AreEqual(0, _app.Celebrations.LiveCoinFlies);
        }

        [UnityTest]
        public IEnumerator Results_NoNewBest_NoConfetti()
        {
            yield return Launch();
            _app.Game.SetVisible(false);
            _app.Router.Show(_app.Results);
            _app.Results.Show(new GameResult(900, 0, newBest: false));
            Assert.AreEqual(0, _app.Celebrations.LiveConfetti);
            Assert.AreEqual(0, _app.Celebrations.LiveCoinFlies, "no coins, nothing flies");
        }

        // ---- no space ----

        [UnityTest]
        public IEnumerator Revive_NoSpaceTitle_ShakesInAndSettles()
        {
            yield return Launch();
            _app.Router.ShowPopup(_app.Revive);
            var title = _app.Revive.Title;
            var rest = new Vector2(0f, -290f);
            Assert.IsTrue(_app.Revive.IsTitleShaking);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.AreNotEqual(rest, title.anchoredPosition, "off its place while shaking");

            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(_app.Revive.IsTitleShaking);
            Assert.AreEqual(rest, title.anchoredPosition);
            Assert.AreEqual(Vector3.one, title.localScale);
        }

        // ---- interruptions ----

        [UnityTest]
        public IEnumerator GoHome_MidCelebration_ClearsEverything()
        {
            yield return Launch();
            var c = _app.Celebrations;
            var bonus = new SportBonus(new Line(true, 0), 3, true);
            var cues = FeedbackPlanner.ForMove(Move(4, 6, 900, bonus), new FeelConfig(), CelebrationNames());
            _app.Feel.Play(cues, new Board(8, 8));
            c.BigText("PERFECT SPIKE!", 3);
            c.SmallText("UNSTOPPABLE!");
            c.Combo(6);
            c.Sport(3, true);
            c.ScoreFly(900, _app.Game.BoardView.Origin);
            c.CoinFly(100, null);
            c.Confetti(true);
            _app.Audio.Play(SoundId.Fanfare);
            yield return new WaitForSecondsRealtime(0.25f); // some of it is running, some still pending
            Assert.IsTrue(c.HasBigText);
            Assert.IsTrue(c.IsMotionPlaying);
            Assert.Greater(_app.Audio.ActiveVoices, 0);

            _app.GoHome();

            Assert.IsFalse(c.HasBigText);
            Assert.IsFalse(c.HasSmallText);
            Assert.IsFalse(c.ComboVisible);
            Assert.IsFalse(c.IsMotionPlaying);
            Assert.AreEqual(0, c.ActiveMotionObjects);
            Assert.AreEqual(0, c.LiveScoreFlies);
            Assert.AreEqual(0, c.LiveCoinFlies);
            Assert.AreEqual(0, c.LiveConfetti);
            Assert.AreEqual(0, _app.Feel.PendingCount, "pending cues are dropped");
            Assert.AreEqual(0, _app.Effects.LiveParticles);
            Assert.AreEqual(0, _app.BoardAnimator.LiveGhosts, "no ghosts");
            Assert.AreEqual(0, _app.Audio.ActiveVoices, "no sound left playing");
            Assert.AreEqual(0, Tween.Active, "no tween left running");
            Assert.AreEqual(0, ActiveTexts(_app.transform, "BigText") + ActiveTexts(_app.transform, "SmallText") + ActiveTexts(_app.transform, "Combo"));
            Assert.AreEqual(Vector3.one, _app.Hud.ScoreText.rectTransform.localScale);

            // And nothing comes back later.
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsFalse(c.HasBigText);
            Assert.IsFalse(c.ComboVisible);
            Assert.AreEqual(0, _app.Effects.LiveParticles);
        }

        [UnityTest]
        public IEnumerator GameFinished_KeepsTheGameOverSound_PauseStopsIt()
        {
            yield return Launch();
            var onFinished = typeof(FeelPlayer).GetMethod("OnGameFinished", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            int before = _app.Audio.AcceptedCount(SoundId.NoSpace);

            // The same call that ends a game without a revive plays NoSpace and then reports GameFinished.
            _app.Feel.Play(FeedbackPlanner.ForNoSpace());
            onFinished.Invoke(_app.Feel, new object[] { new GameResult(10, 0, false) });
            Assert.AreEqual(before + 1, _app.Audio.AcceptedCount(SoundId.NoSpace));
            Assert.Greater(_app.Audio.ActiveVoices, 0, "the game-over sound keeps playing");

            _app.OpenPause();
            Assert.AreEqual(0, _app.Audio.ActiveVoices, "Pause still stops the effect sounds");
        }

        [UnityTest]
        public IEnumerator Pause_MidCelebration_ClearsTexts()
        {
            yield return Launch();
            var c = _app.Celebrations;
            c.BigText("GOAL!", 0);
            c.Sport(0, false);
            _app.OpenPause();
            Assert.IsFalse(c.HasBigText);
            Assert.IsFalse(c.IsMotionPlaying);
        }

        [UnityTest]
        public IEnumerator Restart_MidCelebration_ClearsEverything()
        {
            yield return Launch();
            var c = _app.Celebrations;
            c.BigText("GOAL!", 0);
            c.Combo(4);
            c.Sport(1, false);
            _app.RestartGame();
            Assert.IsFalse(c.HasBigText);
            Assert.IsFalse(c.ComboVisible);
            Assert.IsFalse(c.IsMotionPlaying);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsFalse(c.ComboVisible, "a fresh game starts without a combo");
        }

        [UnityTest]
        public IEnumerator Celebrations_DoNotBlockPlay_NextPieceCanBeDropped()
        {
            yield return Launch();
            var c = _app.Celebrations;
            c.BigText("GOAL!", 0);
            c.Sport(0, false);
            Assert.IsTrue(_app.Game.TryPlaceFromTray(0, new CellPos(6, 0)), "the board takes the move while the motion runs");
        }

        [UnityTest]
        public IEnumerator MotionRunning_DoesNotAllocate()
        {
            yield return Launch();
            var c = _app.Celebrations;
            c.Sport(4, false);
            for (int i = 0; i < 5; i++) c.Advance(1f / 60f); // warm up
            c.BigText("GOAL!", 0);
            c.ScoreFly(500, _app.Game.BoardView.Origin);
            c.CoinFly(100, null);
            c.Confetti(false);
            for (int i = 0; i < 5; i++) c.Advance(1f / 60f);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 30; i++) c.Advance(1f / 60f);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0, allocated, "advancing motions, flies and confetti must not allocate");
        }
    }
}
