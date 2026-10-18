using System.Collections.Generic;
using BlockLeague.Core;
using UnityEngine;

namespace BlockLeague.Game
{
    /// <summary>Draws the board with one sprite per cell. World units: one cell = 1, origin at the board's bottom-left corner.</summary>
    public sealed class BoardView : MonoBehaviour
    {
        public Color emptyColor = new Color32(0x1E, 0x2A, 0x3A, 0xFF);
        public Color frameColor = new Color32(0x10, 0x18, 0x24, 0xFF);
        public Color lineHighlight = new Color(1f, 1f, 1f, 0.35f);
        [Range(0.5f, 1f)] public float cellInset = 0.9f;

        private Board _board;
        private IReadOnlyList<Color> _sportColors;
        private SpriteRenderer[] _cells;
        private SpriteRenderer[] _preview;

        public Color EmptyColor => emptyColor;
        public Vector3 Origin => transform.position;

        public void Bind(Board board, IReadOnlyList<Color> sportColors)
        {
            _board = board;
            _sportColors = sportColors;
            if (_cells == null || _cells.Length != board.Width * board.Height) Build();
            ClearPreview();
            Refresh();
        }

        public void Refresh()
        {
            for (int y = 0; y < _board.Height; y++)
            for (int x = 0; x < _board.Width; x++)
                _cells[y * _board.Width + x].color = ColorFor(_board.Get(new CellPos(x, y)));
        }

        public Color GetCellColor(CellPos p) => _cells[p.Y * _board.Width + p.X].color;

        public Vector3 CellToWorld(CellPos p) => Origin + new Vector3(p.X + 0.5f, p.Y + 0.5f, 0f);

        public bool TryWorldToCell(Vector3 world, out CellPos p)
        {
            var local = world - Origin;
            p = new CellPos(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.y));
            return _board.InBounds(p);
        }

        /// <summary>Tints the cells the piece would take and highlights the rows/columns it would complete.</summary>
        public void ShowPreview(PieceShape shape, int sport, CellPos origin, bool valid)
        {
            ClearPreview();
            if (!valid) return;

            var trial = _board.Clone();
            trial.Place(new Piece(shape, sport), origin);
            var full = FullLines(trial);
            foreach (var line in full)
                for (int i = 0; i < (line.IsRow ? _board.Width : _board.Height); i++)
                    Highlight(line.IsRow ? new CellPos(i, line.Index) : new CellPos(line.Index, i), lineHighlight);

            var tint = _sportColors[sport];
            tint.a = 0.5f;
            foreach (var cell in shape.Cells) Highlight(origin + cell, tint);
        }

        public void ClearPreview()
        {
            if (_preview == null) return;
            foreach (var r in _preview) r.enabled = false;
        }

        private void Highlight(CellPos p, Color color)
        {
            var r = _preview[p.Y * _board.Width + p.X];
            r.enabled = true;
            r.color = color;
        }

        private static List<Line> FullLines(Board board)
        {
            var lines = new List<Line>();
            foreach (var info in board.Clone().ClearFullLines().Lines) lines.Add(info.Line);
            return lines;
        }

        private Color ColorFor(int sport) => sport == Board.Empty ? emptyColor : _sportColors[sport];

        private void Build()
        {
            foreach (Transform child in transform) Destroy(child.gameObject);

            int w = _board.Width, h = _board.Height;
            var frame = NewRenderer("Frame", new Vector3(w / 2f, h / 2f, 0f), new Vector3(w + 0.3f, h + 0.3f, 1f), -1);
            frame.color = frameColor;

            _cells = new SpriteRenderer[w * h];
            _preview = new SpriteRenderer[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var center = new Vector3(x + 0.5f, y + 0.5f, 0f);
                _cells[y * w + x] = NewRenderer($"Cell {x},{y}", center, Vector3.one * cellInset, 0);
                var preview = NewRenderer($"Preview {x},{y}", center, Vector3.one * cellInset, 1);
                preview.enabled = false;
                _preview[y * w + x] = preview;
            }
        }

        private SpriteRenderer NewRenderer(string name, Vector3 localPos, Vector3 scale, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = PlaceholderSprites.Square;
            r.sortingOrder = order;
            return r;
        }
    }
}
