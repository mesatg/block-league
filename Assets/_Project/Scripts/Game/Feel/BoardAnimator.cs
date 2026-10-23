using System;
using System.Collections.Generic;
using BlockLeague.Core;
using UnityEngine;

namespace BlockLeague.Game
{
    /// <summary>
    /// Board and tray motion for the feel layer: the squash-bounce of a placed piece, the line-clear wave, the tray
    /// pick-up pop, the glide back of a rejected piece and the pop-in of a new tray.
    /// The game has already updated the board when this runs. A clear is drawn with pooled "ghost" cells that animate the
    /// old blocks away on top of the (already empty) cells; a ghost vanishes the moment its cell is filled again, so the
    /// board always shows the true state and the player can keep placing pieces. Nothing here changes a cell's sprite or
    /// tint, only its transform scale during a bounce, and every animation ends at the exact resting values.
    /// </summary>
    public sealed class BoardAnimator : MonoBehaviour, IBoardFeel
    {
        private const float SquashX = 1.12f, SquashY = 0.88f, BounceSeconds = 0.18f;
        private const float FlashSeconds = 0.07f, ShrinkSeconds = 0.13f, WaveStagger = 0.03f, WaveBudget = 0.45f;
        private const float FlashPeak = 0.6f, FlashGrow = 1.12f;
        private const float PopSeconds = 0.12f, ReturnSeconds = 0.2f, TrayInSeconds = 0.25f, TrayInStagger = 0.06f;

        private enum SlotMode { None, Pop, Glide, TrayIn }

        private struct SlotAnim
        {
            public SlotMode Mode;
            public float Elapsed, Delay, Duration;
            public float FromScale, ToScale;
            public float Scale;         // the scale applied last
            public Vector3 FromCenter;
            public bool Sparked;
        }

        private sealed class Ghost
        {
            public SpriteRenderer Main, Flash;
            public Vector3 Rest;        // resting scale of the main sprite
            public CellPos Pos;
            public int Index = -1;
            public bool Live;
            public int Sport;
            public float BurstStrength;
            public float BurstIn = -1f;     // seconds until this cell's particles fire; negative when none are due
            public Action Shrink, Release;
        }

        private BoardView _board;
        private TrayView _tray;
        private CosmeticLook _look;
        private FeelConfig _config = new FeelConfig();
        private GameController _game;
        private DragController _drag;

        private Transform _root;
        private readonly List<Ghost> _ghosts = new List<Ghost>(32);
        private Ghost[] _ghostAt = Array.Empty<Ghost>();
        private int[] _order = Array.Empty<int>();
        private int _live;

        private bool _hasPlaced;
        private Piece _placed;
        private CellPos _placedOrigin;
        private int _placedFrame = -1;

        private readonly List<CellPos> _bounceCells = new List<CellPos>(32);
        private float _bounceElapsed;
        private bool _bouncing;

        private readonly SlotAnim[] _slots = new SlotAnim[PieceGenerator.TraySize];

        /// <summary>Sparkles for a new tray; optional.</summary>
        public EffectsController Effects { get; set; }

        /// <summary>Ghost cells animating right now.</summary>
        public int LiveGhosts => _live;

        private CosmeticLook Look => _game != null && _game.Look != null ? _game.Look : _look;

        /// <param name="game">Optional: lets the animator follow placements, revives and the tray drag on its own.</param>
        public void Init(BoardView board, TrayView tray, CosmeticLook look, FeelConfig config, GameController game = null)
        {
            Detach();
            _board = board;
            _tray = tray;
            _look = look;
            _config = config ?? new FeelConfig();
            _game = game;
            if (_tray != null) _tray.ReturnedHome += OnReturnedHome;
            if (_game == null) return;

            _game.MovePlayed += OnMovePlayed;
            _game.Revived += OnRevived;
            _drag = _game.DragController;
            if (_drag != null)
            {
                _drag.SmoothReturn = true;
                _drag.PickedUp += PickUp;
                _drag.DropRejected += ReturnToTray;
            }
        }

        private void OnDestroy() => Detach();

        private void Detach()
        {
            if (_tray != null) _tray.ReturnedHome -= OnReturnedHome;
            if (_game != null)
            {
                _game.MovePlayed -= OnMovePlayed;
                _game.Revived -= OnRevived;
            }
            if (_drag != null)
            {
                _drag.SmoothReturn = false;
                _drag.PickedUp -= PickUp;
                _drag.DropRejected -= ReturnToTray;
            }
            _tray = null;
            _game = null;
            _drag = null;
        }

        // ---- game events ----

        private void OnMovePlayed(PlaceOutcome outcome)
        {
            _placed = outcome.Piece;
            _placedOrigin = outcome.Origin;
            _placedFrame = Time.frameCount;
            _hasPlaced = true;
            SweepGhosts(); // a new block may sit on cells a clear wave is still animating
            if (outcome.TrayRefilled) TrayIn();
        }

        private void OnRevived(Board before, IReadOnlyList<Line> lines)
        {
            _hasPlaced = false;
            TrayIn();
        }

        private void OnReturnedHome(int slot)
        {
            if (slot >= 0 && slot < _slots.Length) _slots[slot].Mode = SlotMode.None;
        }

        // ---- bounce ----

        /// <summary>Squash the cells of the piece placed last (the ones still on the board).</summary>
        public void Bounce()
        {
            if (!_hasPlaced || _board == null) return;
            FinishBounce();
            foreach (var cell in _placed.Shape.Cells)
            {
                var p = _placedOrigin + cell;
                if (_board.IsFilled(p)) _bounceCells.Add(p);
            }
            if (_bounceCells.Count == 0) return;
            _bouncing = true;
            _bounceElapsed = 0f;
        }

        private void UpdateBounce(float dt)
        {
            if (!_bouncing) return;
            _bounceElapsed += dt;
            if (_bounceElapsed >= BounceSeconds)
            {
                FinishBounce();
                return;
            }
            float k = Mathf.Sin(Mathf.PI * _bounceElapsed / BounceSeconds);
            float sx = 1f + (SquashX - 1f) * k, sy = 1f + (SquashY - 1f) * k;
            for (int i = 0; i < _bounceCells.Count; i++) _board.SquashCell(_bounceCells[i], sx, sy);
        }

        private void FinishBounce()
        {
            if (_board != null)
                for (int i = 0; i < _bounceCells.Count; i++) _board.ResetCellScale(_bounceCells[i]);
            _bounceCells.Clear();
            _bouncing = false;
        }

        // ---- clear wave ----

        /// <summary>
        /// Draws the emptied cells of the cleared lines as ghosts of the old blocks that flash and shrink away, left to right
        /// (columns bottom to top). <paramref name="before"/> is only read during this call.
        /// </summary>
        public void Wave(Board before, IReadOnlyList<Line> lines, float delay, float burstStrength = 0f)
        {
            if (before == null || lines == null || lines.Count == 0 || _board == null || Look == null || _board.Columns == 0) return;
            EnsureRoot();

            int w = _board.Columns, h = _board.Rows;
            if (_order.Length != w * h)
            {
                _order = new int[w * h];
                _ghostAt = new Ghost[w * h];
                _live = 0;
            }
            for (int i = 0; i < _order.Length; i++) _order[i] = -1;

            int longest = 1;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                int length = line.IsRow ? w : h;
                if (line.Index < 0 || line.Index >= (line.IsRow ? h : w)) continue;
                longest = Mathf.Max(longest, length);
                for (int j = 0; j < length; j++)
                {
                    int ci = line.IsRow ? line.Index * w + j : j * w + line.Index;
                    if (_order[ci] < 0 || j < _order[ci]) _order[ci] = j;
                }
            }

            float stagger = longest > 1
                ? Mathf.Min(WaveStagger, Mathf.Max(0f, WaveBudget - delay - FlashSeconds - ShrinkSeconds) / (longest - 1))
                : 0f;
            bool placedNow = _hasPlaced && _placedFrame == Time.frameCount;
            for (int ci = 0; ci < _order.Length; ci++)
            {
                if (_order[ci] < 0) continue;
                var p = new CellPos(ci % w, ci / w);
                int sport = before.InBounds(p) ? before.Get(p) : Board.Empty;
                if (sport == Board.Empty && placedNow) sport = PlacedSportAt(p);
                if (sport == Board.Empty || _board.IsFilled(p)) continue;
                Spawn(ci, p, sport, delay + stagger * _order[ci], burstStrength);
            }
        }

        private int PlacedSportAt(CellPos p)
        {
            foreach (var cell in _placed.Shape.Cells)
                if ((_placedOrigin + cell).Equals(p)) return _placed.Sport;
            return Board.Empty;
        }

        /// <summary>True while a ghost is drawn on the cell (for tests).</summary>
        public bool HasGhostAt(CellPos p)
        {
            if (_board == null || p.X < 0 || p.Y < 0 || p.X >= _board.Columns || p.Y >= _board.Rows) return false;
            int ci = p.Y * _board.Columns + p.X;
            return ci < _ghostAt.Length && _ghostAt[ci] != null && _ghostAt[ci].Live;
        }

        private void EnsureRoot()
        {
            if (_root != null) return;
            // The board rebuilds (and destroys) its children when its size changes: start over with an empty pool.
            _ghosts.Clear();
            _ghostAt = Array.Empty<Ghost>();
            _live = 0;
            var go = new GameObject("Ghosts");
            go.transform.SetParent(_board.transform, false);
            _root = go.transform;
        }

        private void Spawn(int ci, CellPos p, int sport, float delay, float burstStrength)
        {
            if (_ghostAt[ci] != null && _ghostAt[ci].Live) ReleaseGhost(_ghostAt[ci]); // a second clear over the same cell
            var g = Rent();
            var look = Look;
            var sprite = look.Block(sport);
            var tint = look.BlockTint(sport);

            g.Pos = p;
            g.Index = ci;
            g.Live = true;
            g.Sport = sport;
            g.BurstStrength = burstStrength;
            g.BurstIn = burstStrength > 0f && Effects != null ? delay : -1f;
            _ghostAt[ci] = g;
            _live++;

            var at = new Vector3(p.X + 0.5f, p.Y + 0.5f, 0f);
            g.Main.transform.localPosition = at;
            g.Main.sprite = sprite;
            g.Main.color = tint;
            g.Rest = _board.FittedScale(sprite);
            g.Main.transform.localScale = g.Rest;
            g.Main.sortingOrder = _board.GhostSortingOrder;
            g.Main.enabled = true;

            var glow = look.Glow;
            g.Flash.transform.localPosition = at;
            g.Flash.sprite = glow;
            g.Flash.color = new Color(1f, 1f, 1f, 0f);
            g.Flash.transform.localScale = _board.FittedScale(glow);
            g.Flash.sortingOrder = _board.GhostSortingOrder + 1;
            g.Flash.enabled = true;

            Tween.Color(g.Main, Color.Lerp(tint, Color.white, 0.7f), FlashSeconds, Ease.OutCubic, delay);
            Tween.Fade(g.Flash, FlashPeak, FlashSeconds, Ease.OutCubic, delay);
            Tween.Scale(g.Main.transform, g.Rest * FlashGrow, FlashSeconds, Ease.OutCubic, delay, g.Shrink);
        }

        private Ghost Rent()
        {
            for (int i = 0; i < _ghosts.Count; i++)
                if (!_ghosts[i].Live) return _ghosts[i];

            var g = new Ghost();
            g.Main = NewRenderer("Ghost");
            g.Flash = NewRenderer("Ghost flash");
            g.Shrink = () => BeginShrink(g);
            g.Release = () => ReleaseGhost(g);
            _ghosts.Add(g);
            return g;
        }

        private SpriteRenderer NewRenderer(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.enabled = false;
            return r;
        }

        private void BeginShrink(Ghost g)
        {
            if (!g.Live) return;
            Tween.Scale(g.Main.transform, new Vector3(0f, 0f, g.Rest.z), ShrinkSeconds, Ease.InOutSine, 0f, g.Release);
            Tween.Fade(g.Flash, 0f, ShrinkSeconds, Ease.OutCubic);
        }

        private void ReleaseGhost(Ghost g)
        {
            if (!g.Live) return;
            g.Live = false;
            g.BurstIn = -1f;
            _live--;
            if (g.Index >= 0 && g.Index < _ghostAt.Length && _ghostAt[g.Index] == g) _ghostAt[g.Index] = null;
            g.Index = -1;
            if (g.Main == null) return; // destroyed with the board
            Tween.KillAll(g.Main);
            Tween.KillAll(g.Flash);
            g.Main.enabled = false;
            g.Flash.enabled = false;
        }

        /// <summary>Fires each cell's particles when its flash starts, so the burst travels along with the wave.</summary>
        private void UpdateBursts(float dt)
        {
            if (_live == 0 || Effects == null || _board == null) return;
            for (int i = 0; i < _ghosts.Count; i++)
            {
                var g = _ghosts[i];
                if (!g.Live || g.BurstIn < 0f) continue;
                g.BurstIn -= dt;
                if (g.BurstIn > 0f) continue;
                g.BurstIn = -1f;
                Effects.BurstCell(ParticleKind.Burst, _board.CellToWorld(g.Pos), g.BurstStrength, g.Sport);
            }
        }

        /// <summary>Drops every ghost whose cell holds a real block again.</summary>
        private void SweepGhosts()
        {
            if (_live == 0) return;
            if (_root == null) // the board was rebuilt under us
            {
                _ghosts.Clear();
                _ghostAt = Array.Empty<Ghost>();
                _live = 0;
                return;
            }
            for (int i = 0; i < _ghosts.Count; i++)
            {
                var g = _ghosts[i];
                if (g.Live && _board.IsFilled(g.Pos)) ReleaseGhost(g);
            }
        }

        // ---- tray ----

        /// <summary>The piece in this slot was picked up: it pops from tray size to drag size.</summary>
        public void PickUp(int slot)
        {
            if (!ValidSlot(slot) || _drag == null) return;
            ref var s = ref _slots[slot];
            float from = s.Mode != SlotMode.None ? s.Scale : _tray.TrayScale;
            s = new SlotAnim { Mode = SlotMode.Pop, Duration = PopSeconds, FromScale = from, ToScale = 1f, Scale = from };
            ApplySlot(slot, ref s, 0f);
        }

        /// <summary>The piece in this slot was released where it does not fit: it glides back to its slot.</summary>
        public void ReturnToTray(int slot)
        {
            if (!ValidSlot(slot)) return;
            var view = _tray.Get(slot);
            float scale = view.transform.localScale.x;
            _slots[slot] = new SlotAnim
            {
                Mode = SlotMode.Glide, Duration = ReturnSeconds, FromScale = scale, ToScale = _tray.TrayScale, Scale = scale,
                FromCenter = view.transform.position + view.LocalCenter * scale,
            };
        }

        /// <summary>A new tray was dealt: the pieces pop in one after the other with a sparkle.</summary>
        public void TrayIn()
        {
            if (_tray == null) return;
            for (int i = 0; i < _slots.Length; i++)
            {
                var view = _tray.Get(i);
                if (!view.gameObject.activeSelf) continue;
                if (_drag != null && _drag.IsDragging && _drag.DraggedSlot == i) continue;
                ref var s = ref _slots[i];
                s = new SlotAnim
                {
                    Mode = SlotMode.TrayIn, Delay = TrayInStagger * i, Duration = TrayInSeconds,
                    FromScale = 0f, ToScale = _tray.TrayScale, Scale = 0f,
                };
                ApplySlot(i, ref s, 0f);
            }
        }

        private bool ValidSlot(int slot) => _tray != null && slot >= 0 && slot < _slots.Length;

        private void UpdateSlots(float dt)
        {
            if (_tray == null) return;
            for (int i = 0; i < _slots.Length; i++)
                if (_slots[i].Mode != SlotMode.None) ApplySlot(i, ref _slots[i], dt);
        }

        private void ApplySlot(int slot, ref SlotAnim s, float dt)
        {
            var view = _tray.Get(slot);
            if (!view.gameObject.activeSelf)
            {
                s.Mode = SlotMode.None;
                return;
            }

            s.Elapsed += dt;
            float t = s.Duration <= 0f ? 1f : Mathf.Clamp01((s.Elapsed - s.Delay) / s.Duration);
            bool done = t >= 1f;
            var mode = s.Mode;

            if (mode == SlotMode.TrayIn && !s.Sparked && s.Elapsed >= s.Delay)
            {
                s.Sparked = true;
                if (Effects != null) Effects.BurstAt(ParticleKind.Sparkle, _tray.SlotCenter(slot), 0.25f);
            }

            if (done && mode != SlotMode.Pop)
            {
                s.Mode = SlotMode.None;
                _tray.ReturnHome(slot); // the exact resting state
                return;
            }

            float scale;
            Vector3 center;
            switch (mode)
            {
                case SlotMode.Pop:
                    scale = done ? s.ToScale : Mathf.LerpUnclamped(s.FromScale, s.ToScale, Tween.Evaluate(Ease.OutBack, t));
                    center = _drag.HeldCenter;
                    break;
                case SlotMode.Glide:
                {
                    float e = Tween.Evaluate(Ease.OutCubic, t);
                    scale = Mathf.Lerp(s.FromScale, s.ToScale, e);
                    center = Vector3.Lerp(s.FromCenter, _tray.SlotCenter(slot), e);
                    break;
                }
                default:
                    scale = Mathf.LerpUnclamped(s.FromScale, s.ToScale, Tween.Evaluate(Ease.OutBack, t));
                    center = _tray.SlotCenter(slot);
                    break;
            }

            s.Scale = scale;
            view.transform.localScale = Vector3.one * scale;
            view.transform.position = center - view.LocalCenter * scale;
            if (done) s.Mode = SlotMode.None;
        }

        // ---- frame loop and stop ----

        private void Update() => Step(Time.unscaledDeltaTime);

        /// <summary>Advances the bounce and the tray moves by dt seconds (Update calls it; tests may call it directly).</summary>
        public void Step(float dt)
        {
            SweepGhosts();
            UpdateBursts(dt);
            UpdateBounce(dt);
            UpdateSlots(dt);
        }

        /// <summary>Stops everything and leaves the board and tray showing their true, resting state.</summary>
        public void Clear()
        {
            for (int i = 0; i < _ghosts.Count; i++) ReleaseGhost(_ghosts[i]);
            _live = 0;
            FinishBounce();
            _hasPlaced = false;
            if (_tray == null) return;
            for (int i = 0; i < _slots.Length; i++)
            {
                var mode = _slots[i].Mode;
                if (mode == SlotMode.None) continue;
                _slots[i].Mode = SlotMode.None;
                if (_drag != null && _drag.IsDragging && _drag.DraggedSlot == i)
                {
                    var view = _tray.Get(i);
                    view.transform.localScale = Vector3.one;
                    view.transform.position = _drag.HeldCenter - view.LocalCenter;
                }
                else
                {
                    _tray.ReturnHome(i);
                }
            }
        }
    }
}
