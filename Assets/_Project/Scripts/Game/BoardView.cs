using System.Collections.Generic;
using BlockLeague.Core;
using UnityEngine;

namespace BlockLeague.Game
{
    /// <summary>
    /// Draws the board in the equipped skin and field. World units: one cell = 1, origin at the board's bottom-left corner.
    /// Layers (sorting order): frame -3, field -2, empty cells -1, filled cells 0, preview 1.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        public Color frameColor = new Color32(0x10, 0x18, 0x24, 0xFF);
        [Range(0.5f, 1f)] public float cellInset = 0.9f;
        [Tooltip("How far the frame reaches beyond the board on every side, in cells.")]
        public float frameMargin = 0.3f;

        /// <summary>Opacity of the glow on rows/columns the previewed piece would complete; soft enough to read the icons under it.</summary>
        public const float LineGlowAlpha = 0.45f;

        private const int FrameOrder = -3, FieldOrder = -2, EmptyOrder = -1, FilledOrder = 0, PreviewOrder = 1;

        private Board _board;
        private CosmeticLook _look;
        private SpriteRenderer _frame;
        private SpriteRenderer _field;
        private SpriteRenderer[] _cells;
        private SpriteRenderer[] _preview;

        public Vector3 Origin => transform.position;

        /// <summary>Board width in cells, 0 before a board is bound.</summary>
        public int Columns => _board != null ? _board.Width : 0;

        /// <summary>Board height in cells, 0 before a board is bound.</summary>
        public int Rows => _board != null ? _board.Height : 0;

        /// <summary>The sprite drawn behind the cells.</summary>
        public Sprite FieldSprite => _field.sprite;

        public void Bind(Board board, CosmeticLook look)
        {
            _board = board;
            _look = look;
            if (_cells == null || _cells.Length != board.Width * board.Height) Build();
            ClearPreview();
            Refresh();
        }

        /// <summary>Redraws field, frame and every cell from the board and the look. Does not touch any game state.</summary>
        public void Refresh()
        {
            int w = _board.Width, h = _board.Height;

            _field.sprite = _look.Field;
            _field.color = ArtSprites.IsPlaceholder(_field.sprite) ? _look.Background : Color.white;
            ArtSprites.FitTo(_field, w, h);

            var frame = _look.Frame;
            _frame.sprite = frame;
            float fw = w + 2 * frameMargin, fh = h + 2 * frameMargin;
            if (ArtSprites.IsPlaceholder(frame))
            {
                _frame.drawMode = SpriteDrawMode.Simple;
                _frame.color = frameColor;
                ArtSprites.FitTo(_frame, fw, fh);
            }
            else
            {
                _frame.transform.localScale = Vector3.one;
                _frame.drawMode = SpriteDrawMode.Sliced;
                _frame.size = new Vector2(fw, fh);
                _frame.color = Color.white;
            }

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                DrawCell(_cells[y * w + x], _board.Get(new CellPos(x, y)));
        }

        public Sprite GetCellSprite(CellPos p) => _cells[p.Y * _board.Width + p.X].sprite;

        /// <summary>Tint of a drawn cell (for tests).</summary>
        public Color GetCellColor(CellPos p) => _cells[p.Y * _board.Width + p.X].color;

        /// <summary>Local scale of a drawn cell (for tests).</summary>
        public Vector3 GetCellScale(CellPos p) => _cells[p.Y * _board.Width + p.X].transform.localScale;

        /// <summary>Sorting order of the cells the board draws; ghosts of cleared blocks go one above.</summary>
        public int GhostSortingOrder => FilledOrder + 1;

        /// <summary>True when the board really holds a block there now (the true state, whatever is still animating).</summary>
        public bool IsFilled(CellPos p) => _board != null && _board.InBounds(p) && _board.Get(p) != Board.Empty;

        /// <summary>The scale a cell rests at: its sprite fitted to a cell.</summary>
        public Vector3 CellBaseScale(CellPos p) => FittedScale(_cells[p.Y * _board.Width + p.X].sprite);

        /// <summary>Scale a sprite needs to cover one cell (with the inset for placeholder squares).</summary>
        public Vector3 FittedScale(Sprite sprite)
        {
            float size = _look.CellScale(sprite, cellInset);
            var bounds = sprite.bounds.size;
            return new Vector3(size / bounds.x, size / bounds.y, 1f);
        }

        /// <summary>Squashes a cell's transform around its resting scale (animation only; sprite and colour stay untouched).</summary>
        public void SquashCell(CellPos p, float x, float y)
        {
            var rest = CellBaseScale(p);
            _cells[p.Y * _board.Width + p.X].transform.localScale = new Vector3(rest.x * x, rest.y * y, 1f);
        }

        /// <summary>Puts a cell's transform back at exactly its resting scale.</summary>
        public void ResetCellScale(CellPos p) => _cells[p.Y * _board.Width + p.X].transform.localScale = CellBaseScale(p);

        public Vector3 CellToWorld(CellPos p) => Origin + new Vector3(p.X + 0.5f, p.Y + 0.5f, 0f);

        public bool TryWorldToCell(Vector3 world, out CellPos p)
        {
            var local = world - Origin;
            p = new CellPos(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.y));
            return _board.InBounds(p);
        }

        /// <summary>Shows the piece's cells at half opacity where it would land and a glow on the rows/columns it would complete.</summary>
        public void ShowPreview(PieceShape shape, int sport, CellPos origin, bool valid)
        {
            ClearPreview();
            if (!valid) return;

            var trial = _board.Clone();
            trial.Place(new Piece(shape, sport), origin);
            var glow = _look.Glow;
            var glowTint = new Color(1f, 1f, 1f, LineGlowAlpha);
            var lines = FullLines(trial);
            // Rows first, so a cell where a row and a column cross keeps the row's horizontal glow (one glow, no blob).
            foreach (var line in lines)
                if (line.IsRow)
                    for (int i = 0; i < _board.Width; i++)
                        Highlight(new CellPos(i, line.Index), glow, glowTint, 0f);
            foreach (var line in lines)
                if (!line.IsRow)
                    for (int i = 0; i < _board.Height; i++)
                    {
                        var p = new CellPos(line.Index, i);
                        if (!_preview[p.Y * _board.Width + p.X].enabled) Highlight(p, glow, glowTint, 90f);
                    }

            var block = _look.Block(sport);
            var tint = _look.BlockTint(sport);
            tint.a = 0.5f;
            foreach (var cell in shape.Cells) Highlight(origin + cell, block, tint, 0f);
        }

        /// <summary>Rotation (degrees) of the preview sprite on a cell, or -1 when none is shown there (for tests).</summary>
        public float GetPreviewRotation(CellPos p)
        {
            var r = _preview[p.Y * _board.Width + p.X];
            return r.enabled ? r.transform.localEulerAngles.z : -1f;
        }

        /// <summary>Alpha of the preview sprite on a cell, or -1 when none is shown there (for tests).</summary>
        public float GetPreviewAlpha(CellPos p)
        {
            var r = _preview[p.Y * _board.Width + p.X];
            return r.enabled ? r.color.a : -1f;
        }

        public void ClearPreview()
        {
            if (_preview == null) return;
            foreach (var r in _preview) r.enabled = false;
        }

        private void Highlight(CellPos p, Sprite sprite, Color color, float rotationZ)
        {
            var r = _preview[p.Y * _board.Width + p.X];
            r.enabled = true;
            r.sprite = sprite;
            r.color = color;
            r.transform.localRotation = Quaternion.Euler(0f, 0f, rotationZ);
            ArtSprites.FitTo(r, _look.CellScale(sprite, cellInset), _look.CellScale(sprite, cellInset));
        }

        private void DrawCell(SpriteRenderer r, int sport)
        {
            bool empty = sport == Board.Empty;
            var sprite = empty ? _look.Cell : _look.Block(sport);
            r.sprite = sprite;
            r.color = empty ? CosmeticLook.EmptyCellTint : _look.BlockTint(sport);
            r.sortingOrder = empty ? EmptyOrder : FilledOrder;
            float size = _look.CellScale(sprite, cellInset);
            ArtSprites.FitTo(r, size, size);
        }

        private static List<Line> FullLines(Board board)
        {
            var lines = new List<Line>();
            foreach (var info in board.Clone().ClearFullLines().Lines) lines.Add(info.Line);
            return lines;
        }

        private void Build()
        {
            foreach (Transform child in transform) Destroy(child.gameObject);

            int w = _board.Width, h = _board.Height;
            var center = new Vector3(w / 2f, h / 2f, 0f);
            _frame = NewRenderer("Frame", center, FrameOrder);
            _field = NewRenderer("Field", center, FieldOrder);

            _cells = new SpriteRenderer[w * h];
            _preview = new SpriteRenderer[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var at = new Vector3(x + 0.5f, y + 0.5f, 0f);
                _cells[y * w + x] = NewRenderer($"Cell {x},{y}", at, EmptyOrder);
                var preview = NewRenderer($"Preview {x},{y}", at, PreviewOrder);
                preview.enabled = false;
                _preview[y * w + x] = preview;
            }
        }

        private SpriteRenderer NewRenderer(string name, Vector3 localPos, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var r = go.AddComponent<SpriteRenderer>();
            r.sortingOrder = order; // the sprite is assigned when the cell is drawn
            return r;
        }
    }
}
