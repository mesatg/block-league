using System;
using System.Collections;
using System.IO;
using System.Linq;
using BlockLeague.Core;
using BlockLeague.Services;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BlockLeague.Game.Tests
{
    public class GameplayPlayModeTests
    {
        private GameController _game;
        private string _saveDir;

        [UnitySetUp]
        public IEnumerator LoadMainScene()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "bl-playmode-" + Guid.NewGuid().ToString("N"));
            PlayerProfile.SaveDirectoryOverride = _saveDir;
            BlockLeague.UI.AppRoot.SkipSplash = true; // these tests start at the first game
            yield return LoadScene();
        }

        [TearDown]
        public void DeleteSave()
        {
            PlayerProfile.SaveDirectoryOverride = null;
            BlockLeague.UI.AppRoot.SkipSplash = false;
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private IEnumerator LoadScene()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _game = UnityEngine.Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(_game, "Main scene must contain a GameController");
        }

        /// <summary>Plays first-fit moves until the game ends (revive is auto-declined in the prototype).</summary>
        /// <summary>Plays first-fit moves until the game ends, declining the revive offer.</summary>
        private void PlayUntilEnded()
        {
            for (int move = 0; move < 5000 && _game.Session.State != SessionState.Ended; move++)
            {
                if (_game.Session.State == SessionState.AwaitingRevive)
                {
                    _game.Session.DeclineRevive();
                    continue;
                }
                var session = _game.Session;
                int slot = Enumerable.Range(0, 3).First(i => session.Tray[i].HasValue && session.Board.CanPlaceAnywhere(session.Tray[i].Value.Shape));
                Assert.IsTrue(_game.TryPlaceFromTray(slot, session.Board.ValidOrigins(session.Tray[slot].Value.Shape).First()));
            }
            Assert.AreEqual(SessionState.Ended, _game.Session.State);
        }

        [Test]
        public void Scene_Loads_WithSessionPlaying()
        {
            Assert.IsNotNull(_game.Session);
            Assert.AreEqual(SessionState.Playing, _game.Session.State);
        }

        [Test]
        public void FirstLaunch_StartsTutorialGame()
        {
            var expected = TutorialScenario.Default().FirstTray;
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i].ToString(), _game.Session.Tray[i]?.ToString());
        }

        [Test]
        public void TryPlaceFromTray_UpdatesBoardView()
        {
            Assert.IsTrue(_game.TryPlaceFromTray(0, new CellPos(6, 0)));

            Assert.AreEqual(_game.BoardView.EmptyColor, _game.BoardView.GetCellColor(new CellPos(0, 0)), "row 0 was cleared");
            Assert.AreEqual(_game.SportColors[0], _game.BoardView.GetCellColor(new CellPos(0, 1)), "football row stays");
            Assert.Greater(_game.Session.Score, 0);
        }

        [Test]
        public void Drag_ToHintOrigin_PlacesPiece()
        {
            var drag = _game.DragController;
            var shape = _game.Session.Tray[0].Value.Shape;

            drag.BeginDrag(1, drag.ScreenPointForTraySlot(0));
            drag.MoveDrag(1, drag.ScreenPointForOrigin(shape, new CellPos(6, 0)));
            drag.EndDrag(1, drag.ScreenPointForOrigin(shape, new CellPos(6, 0)));

            Assert.IsFalse(_game.Session.Tray[0].HasValue);
            Assert.AreEqual(1, _game.Session.MovesMade);
        }

        [Test]
        public void Drop_PartlyOutsideBoard_ReturnsToTray()
        {
            var drag = _game.DragController;
            var before = _game.Session.Board.ToArray();
            var shape = _game.Session.Tray[2].Value.Shape; // O2
            var target = drag.ScreenPointForOrigin(shape, new CellPos(7, 7));

            drag.BeginDrag(1, drag.ScreenPointForTraySlot(2));
            drag.MoveDrag(1, target);
            Assert.DoesNotThrow(() => drag.EndDrag(1, target));

            CollectionAssert.AreEqual(before, _game.Session.Board.ToArray());
            Assert.IsTrue(_game.Session.Tray[2].HasValue);
            Assert.IsFalse(drag.IsDragging);
        }

        [Test]
        public void SecondPointer_DuringDrag_IsIgnored()
        {
            var drag = _game.DragController;
            drag.BeginDrag(1, drag.ScreenPointForTraySlot(0));

            drag.BeginDrag(2, drag.ScreenPointForTraySlot(1));
            drag.EndDrag(2, drag.ScreenPointForTraySlot(1));

            Assert.IsTrue(drag.IsDragging);
            Assert.AreEqual(1, drag.ActivePointerId);
            Assert.AreEqual(0, drag.DraggedSlot);
            Assert.AreEqual(0, _game.Session.MovesMade);
        }

        [Test]
        public void TapPressedAndReleasedSameFrame_DoesNotLeaveDragStuck()
        {
            var drag = _game.DragController;
            var slot = drag.ScreenPointForTraySlot(0);

            drag.HandlePointer(7, slot, pressedThisFrame: true, releasedThisFrame: true, isPressed: false);

            Assert.IsFalse(drag.IsDragging);
            Assert.IsTrue(_game.Session.Tray[0].HasValue);
            drag.BeginDrag(8, slot);
            Assert.AreEqual(8, drag.ActivePointerId, "a later touch can still grab a piece");
        }

        [Test]
        public void ActivePointerLost_CancelsDragAndReturnsPiece()
        {
            var drag = _game.DragController;
            drag.BeginDrag(3, drag.ScreenPointForTraySlot(1));

            drag.ReleaseIfPointerLost(activePointerPressed: false);

            Assert.IsFalse(drag.IsDragging);
            Assert.IsTrue(_game.Session.Tray[1].HasValue);
            Assert.AreEqual(0, _game.Session.MovesMade);
        }

        [UnityTest]
        public IEnumerator Restart_AfterEnded_StartsNonTutorialGame()
        {
            PlayUntilEnded();
            var first = _game.Session;
            _game.Restart();
            yield return null;

            Assert.AreNotSame(first, _game.Session);
            Assert.AreEqual(SessionState.Playing, _game.Session.State);
            Assert.IsFalse(_game.Handle.IsTutorial);
            Assert.AreEqual(1, _game.Profile.State.GamesPlayed);
        }

        [UnityTest]
        public IEnumerator Placement_IsSavedAsActiveGame()
        {
            Assert.IsTrue(_game.TryPlaceFromTray(0, new CellPos(6, 0)));
            var board = _game.Session.Board.ToArray();
            int score = _game.Session.Score;

            yield return LoadScene();
            // A returning player with a saved game lands on Home; PLAY (shown as CONTINUE) resumes it.
            UnityEngine.Object.FindFirstObjectByType<BlockLeague.UI.AppRoot>().Play();
            yield return null;

            CollectionAssert.AreEqual(board, _game.Session.Board.ToArray());
            Assert.AreEqual(score, _game.Session.Score);
            Assert.IsFalse(_game.Session.Tray[0].HasValue, "the used slot stays used after resume");
        }

        [Test]
        public void GameEnd_AwardsCoinsAndCountsGame()
        {
            PlayUntilEnded();
            int score = _game.Session.Score;
            var state = _game.Profile.State;

            Assert.AreEqual(1, state.GamesPlayed);
            Assert.AreEqual(score / 100, state.Coins);
            Assert.AreEqual(score, state.BestScore);
            Assert.IsFalse(state.HasActiveGame);
        }

        [Test]
        public void GameEnd_CoinSave_HappensAfterActiveGameCleared()
        {
            bool activeGameAtCoinSave = true;
            _game.Profile.Wallet.Changed += _ => activeGameAtCoinSave = _game.Profile.State.HasActiveGame;
            PlayUntilEnded();
            Assert.IsFalse(activeGameAtCoinSave, "the save triggered by the coin award must not still hold the finished game");
        }

        [Test]
        public void CoinChange_IsSavedImmediately()
        {
            _game.Profile.Wallet.Add(50);
            Assert.AreEqual(50, new PlayerProfile(new SystemClock()).State.Coins);
        }
    }
}
