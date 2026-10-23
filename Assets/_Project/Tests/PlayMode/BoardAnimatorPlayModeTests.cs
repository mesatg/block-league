using System;
using System.Collections;
using System.IO;
using System.Linq;
using BlockLeague.Core;
using CoreBoard = BlockLeague.Core.Board;
using BlockLeague.Services;
using BlockLeague.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BlockLeague.Game.Tests
{
    /// <summary>Placement bounce, clear wave ghosts and tray moves (Plan 5B Task 6).</summary>
    public class BoardAnimatorPlayModeTests
    {
        private string _saveDir;
        private AppRoot _app;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "bl-anim-" + Guid.NewGuid().ToString("N"));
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

        /// <summary>First launch: the scripted tutorial game, in which (tray 0, 6/0) completes a mixed row.</summary>
        private IEnumerator Launch()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = UnityEngine.Object.FindFirstObjectByType<AppRoot>();
            Assert.IsNotNull(_app);
            Assert.IsNotNull(_app.BoardAnimator);
        }

        private BoardView Board => _app.Game.BoardView;

        private bool ClearTheRow() => _app.Game.TryPlaceFromTray(0, new CellPos(6, 0));

        private CellPos AnyOriginOnRowZero(int slot)
        {
            var shape = _app.Game.Session.Tray[slot].Value.Shape;
            return _app.Game.Session.Board.ValidOrigins(shape).First(o => o.Y == 0);
        }

        [UnityTest]
        public IEnumerator Clear_SpawnsGhostsAndBoardIsAlreadyEmpty()
        {
            yield return Launch();
            Assert.IsTrue(ClearTheRow());

            int width = _app.Game.Session.Board.Width;
            for (int x = 0; x < width; x++)
                Assert.AreEqual(_app.Game.Look.Cell, Board.GetCellSprite(new CellPos(x, 0)), $"cell {x},0 is empty at once");
            Assert.AreEqual(width, _app.BoardAnimator.LiveGhosts, "one ghost per cleared cell, the placed cells included");

            yield return new WaitForSecondsRealtime(0.6f);
            Assert.AreEqual(0, _app.BoardAnimator.LiveGhosts);
        }

        [UnityTest]
        public IEnumerator PlaceDuringClearWave_RealCellsCorrect()
        {
            yield return Launch();
            Assert.IsTrue(ClearTheRow());
            Assert.Greater(_app.BoardAnimator.LiveGhosts, 0);

            var tray = _app.Game.Session.Tray;
            int slot = Enumerable.Range(0, 3).First(i => tray[i].HasValue);
            var piece = tray[slot].Value;
            var origin = AnyOriginOnRowZero(slot);
            int before = _app.BoardAnimator.LiveGhosts;
            Assert.IsTrue(_app.Game.TryPlaceFromTray(slot, origin));

            var covered = origin + piece.Shape.Cells[0];
            Assert.IsFalse(_app.BoardAnimator.HasGhostAt(covered), "no ghost over a freshly placed block");
            Assert.Less(_app.BoardAnimator.LiveGhosts, before);
            foreach (var cell in piece.Shape.Cells)
            {
                var p = origin + cell;
                Assert.AreEqual(_app.Game.Look.Block(piece.Sport), Board.GetCellSprite(p));
                Assert.AreEqual(1f, Board.GetCellColor(p).a, 1e-4f, "fully opaque");
            }

            yield return new WaitForSecondsRealtime(0.6f);
            foreach (var cell in piece.Shape.Cells)
            {
                var p = origin + cell;
                Assert.AreEqual(1f, Board.GetCellColor(p).a, 1e-4f);
                Assert.AreEqual(Board.CellBaseScale(p), Board.GetCellScale(p), "bounce ends at exactly the resting scale");
            }
            Assert.AreEqual(0, _app.BoardAnimator.LiveGhosts);
        }

        [UnityTest]
        public IEnumerator DragNextPiece_DuringWave_Works()
        {
            yield return Launch();
            Assert.IsTrue(ClearTheRow());
            Assert.Greater(_app.BoardAnimator.LiveGhosts, 0);

            var session = _app.Game.Session;
            int slot = Enumerable.Range(0, 3).First(i => session.Tray[i].HasValue);
            var shape = session.Tray[slot].Value.Shape;
            var origin = AnyOriginOnRowZero(slot);
            int filled = session.Board.FilledCount;
            var drag = _app.Game.DragController;

            drag.BeginDrag(1, drag.ScreenPointForTraySlot(slot));
            Assert.IsTrue(drag.IsDragging, "a piece can be picked up while the wave runs");
            drag.MoveDrag(1, drag.ScreenPointForOrigin(shape, origin));
            drag.EndDrag(1, drag.ScreenPointForOrigin(shape, origin));

            Assert.AreEqual(filled + shape.CellCount, session.Board.FilledCount, "the drop was accepted");
        }

        [UnityTest]
        public IEnumerator InvalidDrop_ReturnsSmoothlyToSlot()
        {
            yield return Launch();
            var drag = _app.Game.DragController;
            var tray = _app.Game.trayView;
            var view = tray.Get(0);
            Vector2 screen = drag.ScreenPointForTraySlot(0);

            // A touch that is not really pressed ends the drag on the next Update, so these steps stay inside one frame.
            drag.BeginDrag(1, screen);
            _app.BoardAnimator.Step(0.3f);
            Assert.AreEqual(1f, view.transform.localScale.x, 1e-5f, "picked up at drag size");
            drag.EndDrag(1, screen); // released over the tray: nowhere to land

            Vector3 home = tray.SlotCenter(0) - view.LocalCenter * tray.TrayScale;
            Assert.AreNotEqual(0f, (view.transform.position - home).sqrMagnitude, "not snapped at once");
            _app.BoardAnimator.Step(0.1f);
            Assert.AreNotEqual(0f, (view.transform.position - home).sqrMagnitude, "still on its way");
            Assert.Greater(view.transform.localScale.x, tray.TrayScale);

            _app.BoardAnimator.Step(0.15f);
            Assert.AreEqual(0f, (view.transform.position - home).sqrMagnitude, "back at the slot exactly");
            Assert.AreEqual(tray.TrayScale, view.transform.localScale.x, 0f);
        }

        [UnityTest]
        public IEnumerator PickUp_PopsToDragSize()
        {
            yield return Launch();
            var drag = _app.Game.DragController;
            var view = _app.Game.trayView.Get(1);
            drag.BeginDrag(1, drag.ScreenPointForTraySlot(1));
            Assert.Less(view.transform.localScale.x, 1f, "starts from the tray size");
            _app.BoardAnimator.Step(0.06f);
            Assert.Greater(view.transform.localScale.x, _app.Game.trayView.TrayScale, "on its way up");
            _app.BoardAnimator.Step(0.3f);
            Assert.AreEqual(1f, view.transform.localScale.x, 1e-5f);
            drag.CancelDrag();
        }

        [UnityTest]
        public IEnumerator Clear_OnHome_RemovesGhosts()
        {
            yield return Launch();
            Assert.IsTrue(ClearTheRow());
            Assert.Greater(_app.BoardAnimator.LiveGhosts, 0);

            _app.GoHome();
            Assert.AreEqual(0, _app.BoardAnimator.LiveGhosts);
            var p = new CellPos(7, 0);
            Assert.AreEqual(Board.CellBaseScale(p), Board.GetCellScale(p));
        }

        [UnityTest]
        public IEnumerator ClearBurst_FollowsTheWave()
        {
            yield return Launch();
            var game = _app.Game;
            var session = game.Session;
            int w = session.Board.Width, h = session.Board.Height;
            int slot = Enumerable.Range(0, 3).First(i => session.Tray[i].HasValue);
            var shape = session.Tray[slot].Value.Shape;
            var covered = shape.Cells.Select(c => c.X + c.Y * w).ToHashSet();
            var cells = new int[w * h];
            for (int i = 0; i < cells.Length; i++) cells[i] = CoreBoard.Empty;
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < w; x++)
                    if (!covered.Contains(x + y * w)) cells[x + y * w] = (x + y * 2) % 5;
            var fill = CoreBoard.FromArray(w, h, cells);
            session.Board.CopyFrom(fill);
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var before = (CoreBoard)typeof(GameController).GetField("_before", flags).GetValue(game);
            before.CopyFrom(fill);
            game.BoardView.Refresh();

            var fx = _app.Effects;
            fx.StopAll();
            Assert.IsTrue(game.TryPlaceFromTray(slot, new CellPos(0, 0)));
            Assert.AreEqual(0, fx.LiveParticles, "no burst on cells the wave has not reached");

            _app.BoardAnimator.Step(0.06f); // the first column flashes
            int first = fx.LiveParticles;
            Assert.Greater(first, 0);
            _app.BoardAnimator.Step(0.1f);
            int middle = fx.LiveParticles;
            Assert.Greater(middle, first);
            _app.BoardAnimator.Step(0.3f);
            Assert.Greater(fx.LiveParticles, middle);
            Assert.LessOrEqual(fx.LiveParticles, new FeelConfig().MaxParticles);
        }
    }
}
