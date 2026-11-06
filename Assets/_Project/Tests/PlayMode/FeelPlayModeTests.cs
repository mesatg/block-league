using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BlockLeague.Core;
using BlockLeague.Services;
using BlockLeague.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BlockLeague.Game.Tests
{
    /// <summary>Tween, effects and the FeelPlayer's cue routing (Plan 5B Task 5).</summary>
    public class FeelPlayModeTests
    {
        private string _saveDir;
        private FakeHapticsService _haptics;
        private AppRoot _app;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "bl-feel-" + Guid.NewGuid().ToString("N"));
            PlayerProfile.SaveDirectoryOverride = _saveDir;
            _haptics = new FakeHapticsService();
            AppRoot.ServicesOverride = new AppServices
            {
                Ads = new FakeAdsService(), Iap = new FakeIapService(), Consent = new FakeConsentService(),
                Analytics = new FakeAnalyticsService(), Haptics = _haptics, Clock = new TestClock(),
            };
            AppRoot.SkipSplash = true;
        }

        [TearDown]
        public void TearDown()
        {
            Tween.KillEverything();
            foreach (var go in _spawned)
                if (go != null) UnityEngine.Object.Destroy(go);
            _spawned.Clear();
            AppRoot.ServicesOverride = null;
            AppRoot.SkipSplash = false;
            PlayerProfile.SaveDirectoryOverride = null;
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        /// <summary>First launch: the scripted tutorial game, in which (tray 0, 6/0) completes a mixed row.</summary>
        private IEnumerator Launch()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = UnityEngine.Object.FindFirstObjectByType<AppRoot>();
            Assert.IsNotNull(_app);
            Assert.IsNotNull(_app.Feel);
            Assert.IsNotNull(_app.Effects);
        }

        private GameObject Spawn(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            return go;
        }

        private sealed class FakeBoardFeel : IBoardFeel
        {
            public int Bounces, Clears, Waves;
            public Board Before;
            public int WaveLines;
            public float WaveDelay;

            public void Bounce() => Bounces++;
            public void Clear() => Clears++;

            public void Wave(Board before, IReadOnlyList<Line> lines, float delay, float burstStrength = 0f)
            {
                Waves++;
                Before = before;
                WaveLines = lines.Count;
                WaveDelay = delay;
            }
        }

        private sealed class FakeCelebrations : ICelebrationFeel
        {
            public readonly List<CueKind> Played = new List<CueKind>();
            public int Clears;

            public void Play(in FeedbackCue cue) => Played.Add(cue.Kind);
            public void Clear() => Clears++;
        }

        // ---- routing ----

        [UnityTest]
        public IEnumerator ClearMove_PlaysClearSoundAndMediumHaptic()
        {
            yield return Launch();
            Assert.IsTrue(_app.Game.TryPlaceFromTray(0, new CellPos(6, 0))); // completes the mixed row: one line, no bonus

            Assert.AreEqual(1, _app.Audio.AcceptedCount(SoundId.Place));
            Assert.AreEqual(1, _app.Audio.AcceptedCount(SoundId.Clear1));
            Assert.AreEqual(1, _haptics.LightCount);
            Assert.AreEqual(1, _haptics.MediumCount);
            Assert.AreEqual(0, _haptics.SuccessCount);
        }

        [UnityTest]
        public IEnumerator HapticsOff_NoHapticCalls()
        {
            yield return Launch();
            _app.Profile.State.Settings.Haptics = false;
            _app.Game.TryPlaceFromTray(0, new CellPos(6, 0));
            _app.Feel.Play(FeedbackPlanner.ForPickUp());
            _app.Feel.Play(FeedbackPlanner.ForNoSpace());
            Assert.AreEqual(0, _haptics.LightCount + _haptics.MediumCount + _haptics.SuccessCount);
            Assert.AreEqual(1, _app.Audio.AcceptedCount(SoundId.Clear1), "sounds are not affected by the haptics setting");
        }

        [UnityTest]
        public IEnumerator FinalMove_AfterGameWasHidden_StillPlaysSoundAndHaptics()
        {
            yield return Launch();
            // The last move of a game reports after Results took over (board hidden): audio and haptics must still play.
            _app.Game.SetVisible(false);
            Assert.IsTrue(_app.Game.TryPlaceFromTray(0, new CellPos(6, 0)));

            Assert.AreEqual(1, _app.Audio.AcceptedCount(SoundId.Place));
            Assert.AreEqual(1, _app.Audio.AcceptedCount(SoundId.Clear1));
            Assert.AreEqual(1, _haptics.LightCount);
            Assert.AreEqual(1, _haptics.MediumCount);
        }

        [UnityTest]
        public IEnumerator FinalMove_AfterGameWasHidden_SkipsVisualCues()
        {
            yield return Launch();
            var board = new FakeBoardFeel();
            var texts = new FakeCelebrations();
            _app.Feel.Animator = board;
            _app.Feel.Celebrations = texts;
            _app.Game.SetVisible(false);
            _app.Game.TryPlaceFromTray(0, new CellPos(6, 0));
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(0, board.Bounces + board.Waves);
            Assert.AreEqual(0, texts.Played.Count);
            Assert.AreEqual(0, _app.Effects.LiveParticles);
        }

        [UnityTest]
        public IEnumerator Revive_CancelsInFlightCues()
        {
            yield return Launch();
            var board = new FakeBoardFeel();
            var texts = new FakeCelebrations();
            _app.Feel.Animator = board;
            _app.Feel.Celebrations = texts;
            _app.Feel.Play(new[] { FeedbackCue.Play(SoundId.Coins, 0.2f) });
            Assert.AreEqual(1, _app.Feel.PendingCount);

            var onRevived = typeof(FeelPlayer).GetMethod("OnRevived", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            onRevived.Invoke(_app.Feel, new object[] { new Board(8, 8), new List<Line> { new Line(true, 0) } });

            Assert.AreEqual(1, board.Clears);
            Assert.AreEqual(1, texts.Clears);
            Assert.AreEqual(1, _app.Audio.AcceptedCount(SoundId.Revive), "the revive cues still play");
            Assert.AreEqual(1, board.Waves);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(0, _app.Audio.AcceptedCount(SoundId.Coins), "the pending cue from before the revive never fires");
        }

        [UnityTest]
        public IEnumerator CancelAll_StopsPendingCues()
        {
            yield return Launch();
            var cues = new[] { FeedbackCue.Play(SoundId.Coins, 0.2f), FeedbackCue.Buzz(HapticKind.Success, 0.2f) };
            _app.Feel.Play(cues);
            Assert.AreEqual(2, _app.Feel.PendingCount);

            _app.Feel.CancelAll();
            Assert.AreEqual(0, _app.Feel.PendingCount);
            yield return new WaitForSecondsRealtime(0.4f);

            Assert.AreEqual(0, _app.Audio.AcceptedCount(SoundId.Coins));
            Assert.AreEqual(0, _haptics.SuccessCount);
        }

        [UnityTest]
        public IEnumerator PendingCues_PlayWhenDue()
        {
            yield return Launch();
            _app.Feel.Play(new[] { FeedbackCue.Play(SoundId.Coins, 0.15f), FeedbackCue.Buzz(HapticKind.Success, 0.15f) });
            Assert.AreEqual(0, _app.Audio.AcceptedCount(SoundId.Coins), "not before the delay");

            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(1, _app.Audio.AcceptedCount(SoundId.Coins));
            Assert.AreEqual(1, _haptics.SuccessCount);
            Assert.AreEqual(0, _app.Feel.PendingCount);
        }

        [UnityTest]
        public IEnumerator Routing_NullTargetsAreSkipped_RegisteredOnesGetTheirCues()
        {
            yield return Launch();
            var cues = FeedbackPlanner.ForMove(MoveWith(2), new FeelConfig(), new[] { "GOAL!" });
            Assert.DoesNotThrow(() => _app.Feel.Play(cues), "Animator and Celebrations are not registered yet");

            var board = new FakeBoardFeel();
            var texts = new FakeCelebrations();
            _app.Feel.Animator = board;
            _app.Feel.Celebrations = texts;
            var before = new Board(8, 8);
            _app.Feel.Play(cues, before);

            Assert.AreEqual(1, board.Bounces);
            Assert.AreEqual(1, board.Waves);
            Assert.AreSame(before, board.Before);
            Assert.AreEqual(2, board.WaveLines);
            Assert.AreEqual(new FeelConfig().WaveDelay, board.WaveDelay, 1e-6f, "the animator gets the delay with the wave");

            yield return new WaitForSecondsRealtime(0.4f);
            CollectionAssert.Contains(texts.Played, CueKind.BigText);
            CollectionAssert.DoesNotContain(texts.Played, CueKind.PlaceBounce);

            _app.Feel.CancelAll();
            Assert.AreEqual(1, board.Clears);
            Assert.AreEqual(1, texts.Clears);
        }

        [UnityTest]
        public IEnumerator Drag_PickUpAndRejectedDrop_PlayTheirSounds()
        {
            yield return Launch();
            var drag = _app.Game.DragController;
            Vector2 slot = drag.ScreenPointForTraySlot(0);

            drag.BeginDrag(-1, slot);
            Assert.IsTrue(drag.IsDragging);
            Assert.AreEqual(1, _app.Audio.AcceptedCount(SoundId.PickUp));

            drag.EndDrag(-1, slot); // released over the tray: nowhere to land
            Assert.AreEqual(1, _app.Audio.AcceptedCount(SoundId.Invalid));
        }

        [UnityTest]
        public IEnumerator AppPause_DropsQueuedCues_SoNothingFiresAfterResume()
        {
            yield return Launch();
            _app.Feel.Play(new[] { FeedbackCue.Play(SoundId.Coins, 0.3f) });
            Assert.AreEqual(1, _app.Feel.PendingCount);

            _app.Feel.SendMessage("OnApplicationPause", true);
            Assert.AreEqual(0, _app.Feel.PendingCount, "backgrounding drops what was queued");
            _app.Feel.SendMessage("OnApplicationPause", false);
            yield return new WaitForSecondsRealtime(0.45f);

            Assert.AreEqual(0, _app.Audio.AcceptedCount(SoundId.Coins), "the stale cue never fires after resume");
        }

        [UnityTest]
        public IEnumerator GameStarted_CancelsPendingCues()
        {
            yield return Launch();
            _app.Feel.Play(new[] { FeedbackCue.Play(SoundId.Coins, 0.3f) });
            Assert.AreEqual(1, _app.Feel.PendingCount);
            _app.RestartGame();
            Assert.AreEqual(0, _app.Feel.PendingCount);
        }

        private static PlaceOutcome MoveWith(int lines)
        {
            var infos = new List<LineInfo>();
            for (int i = 0; i < lines; i++) infos.Add(new LineInfo(new Line(true, i), 0, 8, 8));
            var piece = new Piece(PieceShapeLibrary.ById("1x1"), 0);
            return new PlaceOutcome(piece, new CellPos(0, 0), new ClearResult(infos, lines * 8),
                new MoveScore(10, lines * 100, 0, new List<SportBonus>()), 1, false, false);
        }

        // ---- effects ----

        [UnityTest]
        public IEnumerator ParticleSpam_StaysUnderCap()
        {
            yield return Launch();
            var fx = _app.Effects;
            var lines = new List<Line> { new Line(true, 0), new Line(true, 1), new Line(false, 2), new Line(false, 3) };
            for (int i = 0; i < 50; i++)
            {
                fx.Burst(ParticleKind.Burst, 1f, lines, i % 5);
                fx.Burst(ParticleKind.GoldConfetti, 1f, lines, i % 5);
                fx.Burst(ParticleKind.Confetti, 1f, lines, i % 5);
                Assert.LessOrEqual(fx.LiveParticles, new FeelConfig().MaxParticles);
            }
            Assert.Greater(fx.LiveParticles, 0, "the generated fx sprites must be present in the scene's art library");

            fx.StopAll();
            Assert.AreEqual(0, fx.LiveParticles);
        }

        [UnityTest]
        public IEnumerator PerfectFlash_IsGold_OtherFlashesWhite()
        {
            yield return Launch();
            _app.Feel.Play(new[] { FeedbackCue.FlashOf(0f, FeedbackCue.FlashGold, FeedbackCue.PerfectFlashStrength) });
            var gold = _app.Effects.FlashColor;
            Assert.AreEqual(0.55f * FeedbackCue.PerfectFlashStrength, gold.a, 0.02f, "the flash is showing, at the cue's strength");
            Assert.Greater(gold.r, 0.9f);
            Assert.Less(gold.b, 0.5f, "gold has little blue");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(0f, _app.Effects.FlashColor.a, "and it ends");

            _app.Feel.Play(new[] { FeedbackCue.FlashOf(0f, FeedbackCue.FlashWhite, FeedbackCue.CleanSheetFlashStrength) });
            var white = _app.Effects.FlashColor;
            Assert.Greater(white.b, 0.9f, "a Clean Sheet flash stays white");
            Assert.AreEqual(0.55f * FeedbackCue.CleanSheetFlashStrength, white.a, 0.02f, "and low");
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(0f, _app.Effects.FlashColor.a, "and short (under 0.3 s)");
            _app.Feel.CancelAll();
        }

        [UnityTest]
        public IEnumerator Shake_ReturnsCameraToRest()
        {
            yield return Launch();
            for (int i = 0; i < 3; i++) yield return null; // let the first slow frames after the scene load pass
            var cam = _app.Game.worldCamera.transform;
            var rest = cam.position;

            _app.Effects.Shake(1f);
            yield return null;
            Assert.IsTrue(_app.Effects.IsShaking);
            Assert.AreNotEqual(rest, cam.position, "the camera moves while shaking");

            yield return new WaitForSecondsRealtime(0.8f);
            Assert.IsFalse(_app.Effects.IsShaking);
            Assert.AreEqual(rest, cam.position, "back at the exact rest position");
        }

        [UnityTest]
        public IEnumerator Shake_StopAll_RestoresCameraAtOnce()
        {
            yield return Launch();
            var cam = _app.Game.worldCamera.transform;
            var rest = cam.position;
            _app.Effects.Shake(1f);
            yield return null;
            _app.Effects.StopAll();
            Assert.AreEqual(rest, cam.position);
        }

        [UnityTest]
        public IEnumerator MissingParticleSprite_NoThrow()
        {
            yield return Launch();
            var fx = Spawn("Fx without art").AddComponent<EffectsController>();
            LogAssert.Expect(LogType.Warning, new Regex("EffectsController"));
            fx.Init(null, new FeelConfig(), _app.Game.worldCamera, _app.Game.BoardView);

            Assert.DoesNotThrow(() =>
            {
                fx.Burst(ParticleKind.Burst, 1f, new List<Line> { new Line(true, 0) }, 0);
                fx.Burst(ParticleKind.Confetti, 1f, null, -1);
                fx.BurstAt(ParticleKind.Sparkle, Vector3.zero, 1f);
                fx.StopAll();
            });
            Assert.AreEqual(0, fx.LiveParticles);
            // No further warning: LogAssert fails the test on any unexpected log.
        }

        // ---- tween ----

        [Test]
        public void Tween_ReachesTargetAndFinishes()
        {
            var t = new GameObject("tween target").transform;
            _spawned.Add(t.gameObject);
            bool done = false;
            Tween.Scale(t, new Vector3(2f, 2f, 1f), 0.5f, Ease.OutCubic, 0f, () => done = true);
            int active = Tween.Active;

            Tween.Step(0.25f);
            Assert.Greater(t.localScale.x, 1f);
            Assert.Less(t.localScale.x, 2f);
            Assert.IsFalse(done);

            Tween.Step(0.5f);
            Assert.AreEqual(2f, t.localScale.x, 1e-5f);
            Assert.IsTrue(done);
            Assert.AreEqual(active - 1, Tween.Active);
        }

        [Test]
        public void Tween_DelayKillAndKillAll()
        {
            var a = new GameObject("a").transform;
            var b = new GameObject("b").transform;
            _spawned.Add(a.gameObject);
            _spawned.Add(b.gameObject);

            int idA = Tween.Move(a, new Vector3(5f, 0f, 0f), 1f, Ease.Linear, 0.5f);
            Tween.Step(0.4f);
            Assert.AreEqual(0f, a.position.x, "still waiting out the delay");
            Tween.Step(0.2f); // 0.1 s into the move
            Assert.AreEqual(0.5f, a.position.x, 1e-4f);

            Tween.Kill(idA);
            Tween.Step(1f);
            Assert.AreEqual(0.5f, a.position.x, 1e-4f, "a killed tween stops where it is");

            Tween.Scale(b, Vector3.zero, 1f, Ease.Linear);
            Tween.Move(b, Vector3.up, 1f, Ease.Linear);
            Tween.KillAll(b);
            Tween.Step(1f);
            Assert.AreEqual(Vector3.one, b.localScale);
            Assert.AreEqual(Vector3.zero, b.position);
        }

        [Test]
        public void Tween_DestroyedTarget_EndsSilently()
        {
            var go = new GameObject("doomed");
            Tween.Scale(go.transform, Vector3.zero, 1f, Ease.Linear);
            int active = Tween.Active;
            UnityEngine.Object.DestroyImmediate(go);
            Assert.DoesNotThrow(() => Tween.Step(0.5f));
            Assert.AreEqual(active - 1, Tween.Active);
        }

        [Test]
        public void Tween_RunsWithoutAllocating()
        {
            var canvasGo = Spawn("tween canvas");
            var rects = new RectTransform[5];
            var images = new Image[5];
            var sprites = new SpriteRenderer[5];
            var plain = new Transform[5];
            for (int i = 0; i < 5; i++)
            {
                var g = new GameObject("r" + i, typeof(RectTransform), typeof(Image));
                g.transform.SetParent(canvasGo.transform, false);
                rects[i] = (RectTransform)g.transform;
                images[i] = g.GetComponent<Image>();
                var s = new GameObject("s" + i);
                s.transform.SetParent(canvasGo.transform, false);
                sprites[i] = s.AddComponent<SpriteRenderer>();
                plain[i] = s.transform;
            }

            void StartTwenty()
            {
                for (int i = 0; i < 5; i++)
                {
                    Tween.Scale(plain[i], Vector3.one * 2f, 1f, Ease.OutBack);
                    Tween.MoveAnchored(rects[i], new Vector2(10f, 5f), 1.5f, Ease.OutElastic, 0.1f);
                    Tween.Fade(images[i], 0.2f, 1f, Ease.InOutSine);
                    Tween.Color(sprites[i], Color.red, 1f, Ease.Linear);
                }
            }

            // Warm-up: grow the pool and JIT every path once.
            StartTwenty();
            for (int i = 0; i < 200; i++) Tween.Step(1f / 60f);
            Assert.AreEqual(0, Tween.Active);

            long before = GC.GetAllocatedBytesForCurrentThread();
            StartTwenty();
            Assert.AreEqual(20, Tween.Active);
            for (int i = 0; i < 120; i++) Tween.Step(1f / 60f);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.AreEqual(0, allocated, "starting and running 20 tweens for 120 frames must not allocate");
        }
    }
}
