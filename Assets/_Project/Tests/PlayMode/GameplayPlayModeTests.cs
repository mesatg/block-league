using System.Collections;
using BlockLeague.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BlockLeague.Game.Tests
{
    public class GameplayPlayModeTests
    {
        private GameController _game;

        [UnitySetUp]
        public IEnumerator LoadMainScene()
        {
            GameController.ResetGamesPlayed();
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _game = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(_game, "Main scene must contain a GameController");
        }

        [Test]
        public void Scene_Loads_WithSessionPlaying()
        {
            Assert.IsNotNull(_game.Session);
            Assert.AreEqual(SessionState.Playing, _game.Session.State);
        }

        [Test]
        public void FirstGame_UsesTutorialTray()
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
        public IEnumerator Restart_AfterEnded_StartsNewSession()
        {
            var first = _game.Session;
            _game.Session.DeclineRevive(); // no-op while playing
            _game.Restart();
            yield return null;

            Assert.AreNotSame(first, _game.Session);
            Assert.AreEqual(SessionState.Playing, _game.Session.State);
            Assert.AreEqual(1, GameController.GamesPlayed);
        }
    }
}
