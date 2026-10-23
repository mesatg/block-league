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

        /// <summary>World point the held piece's shape is centred on (finger plus lift); valid while dragging.</summary>
        public Vector3 HeldCenter { get; private set; }

        /// <summary>
        /// True when a listener (the BoardAnimator) glides a rejected piece back itself on <see cref="DropRejected"/>;
        /// otherwise the piece snaps home at once.
        /// </summary>
        public bool SmoothReturn { get; set; }

        /// <summary>A piece was picked up from the tray.</summary>
        public event System.Action DragStarted;

        /// <summary>The held piece was released or cancelled (placed or not).</summary>
        public event System.Action DragEnded;

        /// <summary>A piece was picked up from this tray slot.</summary>
        public event System.Action<int> PickedUp;

        /// <summary>The piece from this tray slot was released where it does not fit and went back to the tray.</summary>
        public event System.Action<int> DropRejected;

        private void Update()
        {
            PollTouches();
            PollMouse();
            if (IsDragging) ReleaseIfPointerLost(IsActivePointerPressed());
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) CancelDrag();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) CancelDrag();
        }

        /// <summary>
        /// Routes one pointer's state for this update. Press and release can both happen inside a single update
        /// (a quick tap during a frame hitch), so they are handled independently rather than as either/or.
        /// </summary>
        public void HandlePointer(int pointerId, Vector2 screen, bool pressedThisFrame, bool releasedThisFrame, bool isPressed)
        {
            if (pressedThisFrame) BeginDrag(pointerId, screen);
            if (releasedThisFrame) EndDrag(pointerId, screen);
            else if (isPressed) MoveDrag(pointerId, screen);
        }

        /// <summary>Returns the piece to the tray when the dragging pointer vanished without a release event.</summary>
        public void ReleaseIfPointerLost(bool activePointerPressed)
        {
            if (IsDragging && !activePointerPressed) CancelDrag();
        }

        public void CancelDrag()
        {
            if (!IsDragging) return;
            int slot = _slot;
            _slot = -1;
            ActivePointerId = NoPointer;
            boardView.ClearPreview();
            trayView.ReturnHome(slot);
            DragEnded?.Invoke();
        }

        public void BeginDrag(int pointerId, Vector2 screen)
        {
            if (!isActiveAndEnabled || IsDragging || game.Session == null || game.Session.State != SessionState.Playing) return;

            int slot = trayView.SlotAt(ScreenToWorld(screen));
            if (slot < 0 || !game.Session.Tray[slot].HasValue) return;

            _slot = slot;
            ActivePointerId = pointerId;
            var view = trayView.Get(slot);
            view.transform.localScale = Vector3.one;
            view.SetDragging(true);
            MoveDrag(pointerId, screen);
            DragStarted?.Invoke();
            PickedUp?.Invoke(slot);
        }

        public void MoveDrag(int pointerId, Vector2 screen)
        {
            if (!IsDragging || pointerId != ActivePointerId) return;

            var view = trayView.Get(_slot);
            HeldCenter = ScreenToWorld(screen) + new Vector3(0f, liftCells, 0f);
            // The piece may still be popping up from its tray size: keep its centre on the finger at whatever scale it has now.
            view.transform.position = HeldCenter - view.LocalCenter * view.transform.localScale.x;
            var piece = view.Piece;
            var origin = OriginFor(HeldCenter - view.LocalCenter);
            boardView.ShowPreview(piece.Shape, piece.Sport, origin, game.Session.Board.CanPlace(piece.Shape, origin));
        }

        public void EndDrag(int pointerId, Vector2 screen)
        {
            if (!IsDragging || pointerId != ActivePointerId) return;

            MoveDrag(pointerId, screen);
            int slot = _slot;
            var origin = OriginFor(HeldCenter - trayView.Get(slot).LocalCenter);
            _slot = -1;
            ActivePointerId = NoPointer;
            boardView.ClearPreview();

            bool placed = game.TryPlaceFromTray(slot, origin);
            if (!placed && !SmoothReturn) trayView.ReturnHome(slot);
            DragEnded?.Invoke();
            if (!placed) DropRejected?.Invoke(slot);
        }

        /// <summary>Screen point at the centre of a tray slot (used by tests and the tutorial hand hint).</summary>
        public Vector2 ScreenPointForTraySlot(int slot) => worldCamera.WorldToScreenPoint(trayView.SlotCenter(slot));

        /// <summary>Screen point where releasing a lifted piece of this shape lands it at the origin.</summary>
        public Vector2 ScreenPointForOrigin(PieceShape shape, CellPos origin)
        {
            var corner = boardView.Origin + new Vector3(origin.X, origin.Y, 0f);
            var finger = corner + new Vector3(shape.Width / 2f, shape.Height / 2f, 0f) - new Vector3(0f, liftCells, 0f);
            return worldCamera.WorldToScreenPoint(finger);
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
                HandlePointer(touch.touchId.ReadValue(), touch.position.ReadValue(),
                    touch.press.wasPressedThisFrame, touch.press.wasReleasedThisFrame, touch.press.isPressed);
            }
        }

        private void PollMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            var button = mouse.leftButton;
            HandlePointer(MousePointerId, mouse.position.ReadValue(), button.wasPressedThisFrame, button.wasReleasedThisFrame, button.isPressed);
        }

        private bool IsActivePointerPressed()
        {
            if (ActivePointerId == MousePointerId) return Mouse.current != null && Mouse.current.leftButton.isPressed;

            var touchscreen = Touchscreen.current;
            if (touchscreen == null) return false;
            foreach (TouchControl touch in touchscreen.touches)
                if (touch.touchId.ReadValue() == ActivePointerId && touch.press.isPressed) return true;
            return false;
        }
    }
}
