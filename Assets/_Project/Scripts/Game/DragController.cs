using BlockLeague.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace BlockLeague.Game
{
    /// <summary>
    /// Drag-and-drop from the tray. Only the first pointer that grabs a piece drives it; others are ignored until it
    /// is released. Input System polling feeds Begin/Move/EndDrag, which tests can also call directly.
    /// </summary>
    public sealed class DragController : MonoBehaviour
    {
        private const int MousePointerId = -1;
        private const int NoPointer = int.MinValue;

        public Camera worldCamera;
        public GameController game;
        public BoardView boardView;
        public TrayView trayView;
        [Tooltip("How far above the finger the lifted piece floats, in cells.")]
        public float liftCells = 1.5f;

        private int _slot = -1;

        public bool IsDragging => _slot >= 0;
        public int ActivePointerId { get; private set; } = NoPointer;
        public int DraggedSlot => _slot;

        private void Update()
        {
            PollTouches();
            PollMouse();
        }

        public void BeginDrag(int pointerId, Vector2 screen)
        {
            if (IsDragging || game.Session == null || game.Session.State != SessionState.Playing) return;

            int slot = trayView.SlotAt(ScreenToWorld(screen));
            if (slot < 0 || !game.Session.Tray[slot].HasValue) return;

            _slot = slot;
            ActivePointerId = pointerId;
            var view = trayView.Get(slot);
            view.transform.localScale = Vector3.one;
            view.SetDragging(true);
            MoveDrag(pointerId, screen);
        }

        public void MoveDrag(int pointerId, Vector2 screen)
        {
            if (!IsDragging || pointerId != ActivePointerId) return;

            var view = trayView.Get(_slot);
            view.transform.position = PieceCornerFor(view, screen);
            var piece = view.Piece;
            var origin = OriginFor(view.transform.position);
            boardView.ShowPreview(piece.Shape, piece.Sport, origin, game.Session.Board.CanPlace(piece.Shape, origin));
        }

        public void EndDrag(int pointerId, Vector2 screen)
        {
            if (!IsDragging || pointerId != ActivePointerId) return;

            MoveDrag(pointerId, screen);
            int slot = _slot;
            var origin = OriginFor(trayView.Get(slot).transform.position);
            _slot = -1;
            ActivePointerId = NoPointer;
            boardView.ClearPreview();

            if (!game.TryPlaceFromTray(slot, origin)) trayView.ReturnHome(slot);
        }

        /// <summary>Screen point at the centre of a tray slot (used by tests and, later, tutorial hints).</summary>
        public Vector2 ScreenPointForTraySlot(int slot) => worldCamera.WorldToScreenPoint(trayView.SlotCenter(slot));

        /// <summary>Screen point where releasing a lifted piece of this shape lands it at the origin.</summary>
        public Vector2 ScreenPointForOrigin(PieceShape shape, CellPos origin)
        {
            var corner = boardView.Origin + new Vector3(origin.X, origin.Y, 0f);
            var finger = corner + new Vector3(shape.Width / 2f, shape.Height / 2f, 0f) - new Vector3(0f, liftCells, 0f);
            return worldCamera.WorldToScreenPoint(finger);
        }

        private Vector3 PieceCornerFor(PieceView view, Vector2 screen)
        {
            var finger = ScreenToWorld(screen);
            return finger + new Vector3(0f, liftCells, 0f) - view.LocalCenter;
        }

        private CellPos OriginFor(Vector3 corner)
        {
            var local = corner - boardView.Origin;
            return new CellPos(Mathf.RoundToInt(local.x), Mathf.RoundToInt(local.y));
        }

        private Vector3 ScreenToWorld(Vector2 screen)
        {
            var world = worldCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -worldCamera.transform.position.z));
            world.z = 0f;
            return world;
        }

        private void PollTouches()
        {
            var touchscreen = Touchscreen.current;
            if (touchscreen == null) return;

            foreach (TouchControl touch in touchscreen.touches)
            {
                int id = touch.touchId.ReadValue();
                var pos = touch.position.ReadValue();
                if (touch.press.wasPressedThisFrame) BeginDrag(id, pos);
                else if (touch.press.wasReleasedThisFrame) EndDrag(id, pos);
                else if (touch.press.isPressed) MoveDrag(id, pos);
            }
        }

        private void PollMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            var pos = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame) BeginDrag(MousePointerId, pos);
            else if (mouse.leftButton.wasReleasedThisFrame) EndDrag(MousePointerId, pos);
            else if (mouse.leftButton.isPressed) MoveDrag(MousePointerId, pos);
        }
    }
}
