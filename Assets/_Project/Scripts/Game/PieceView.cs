using BlockLeague.Core;
using UnityEngine;

namespace BlockLeague.Game
{
    /// <summary>One piece drawn as cell sprites. The transform sits at the bottom-left corner of the shape's (0,0) cell.</summary>
    public sealed class PieceView : MonoBehaviour
    {
        private const int DragSortingBoost = 10;

        private SpriteRenderer[] _cells = new SpriteRenderer[0];

        public Piece Piece { get; private set; }

        /// <summary>Centre of the shape in local units (before scaling).</summary>
        public Vector3 LocalCenter => new Vector3(Piece.Shape.Width / 2f, Piece.Shape.Height / 2f, 0f);

        /// <summary>The sprite of one drawn cell (for tests).</summary>
        public Sprite GetCellSprite(int index) => _cells[index].sprite;

        /// <param name="tint">White for generated art; the sport colour for a placeholder square.</param>
        public void Show(Piece piece, Sprite sprite, float inset, Color tint)
        {
            Piece = piece;
            foreach (var r in _cells) Destroy(r.gameObject);

            _cells = new SpriteRenderer[piece.Shape.CellCount];
            for (int i = 0; i < _cells.Length; i++)
            {
                var cell = piece.Shape.Cells[i];
                var go = new GameObject($"Cell {cell.X},{cell.Y}");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(cell.X + 0.5f, cell.Y + 0.5f, 0f);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = sprite;
                r.color = tint;
                ArtSprites.FitTo(r, inset, inset);
                r.sortingOrder = 2;
                _cells[i] = r;
            }
            gameObject.SetActive(true);
        }

        public void SetDragging(bool dragging)
        {
            foreach (var r in _cells) r.sortingOrder = dragging ? 2 + DragSortingBoost : 2;
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
