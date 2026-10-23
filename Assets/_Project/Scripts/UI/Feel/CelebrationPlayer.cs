using System;
using System.Collections.Generic;
using BlockLeague.Art;
using BlockLeague.Core;
using BlockLeague.Data;
using BlockLeague.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>
    /// The texts and fly-ups of the feel layer: one big text at a time (sport celebration > Clean Sheet > praise) with the
    /// lower ones as small text under it, the combo under the score, the five sport motions, the flying "+N" score and flying
    /// coins, and screen confetti. Everything is pooled and runs on unscaled time; none of it touches game state, and
    /// <see cref="Clear"/> leaves nothing on screen.
    /// </summary>
    public sealed class CelebrationPlayer : MonoBehaviour, ICelebrationFeel
    {
        private const float PunchUpSeconds = 0.14f, PunchSettleSeconds = 0.11f, HoldSeconds = 0.8f, FadeSeconds = 0.3f;
        private const float BigScale = 1.2f, LongTextScale = 1.1f; // a text that fills the board would run off the screen at 1.2
        private const int BigSize = 128;
        private const float BigY = 260f;
        private const int MaxCoins = 10, MaxScoreFlies = 4, ConfettiCount = 56;

        private static readonly Color White = Color.white;
        private static readonly Color ComboGold = new Color32(0xFF, 0xC5, 0x31, 0xFF);
        private static readonly Color ComboRed = new Color32(0xF0, 0x4A, 0x3E, 0xFF);

        private enum FlyKind { Score, Coin }

        private sealed class Flyer
        {
            public bool Live;
            public FlyKind Kind;
            public RectTransform Rect;
            public Graphic Graphic;
            public Vector2 From, Control, To;
            public float Delay, Age, Duration;
            public float ScaleFrom, ScaleTo;
        }

        private struct Piece
        {
            public bool Live;
            public Vector2 Position, Velocity;
            public float Spin, Rotation, Age, Life;
            public Image Image;
        }

        private AppRoot _app;
        private FeelConfig _config = new FeelConfig();
        private GameController _game;
        private Canvas _canvas;
        private RectTransform _layer;       // full screen under the HUD
        private RectTransform _top;         // full screen over every screen
        private TMP_Text _big, _small, _combo;
        private SportMotions _motions;
        private Flyer[] _flyers;
        private Piece[] _confetti;
        private readonly List<RectTransform> _coinPills = new List<RectTransform>(3);
        private RectTransform _pulseTarget;
        private Vector3 _pulseRest = Vector3.one;
        private Sprite _coinSprite;
        private Sprite[] _confettiSprites;

        private float _bigY = BigY;
        private bool _bigShown, _smallShown, _comboShown;
        private int _comboValue;
        private bool _resync;
        private Vector3 _lastClearWorld;
        private Action _bigSettle, _bigDone, _smallDone, _pulseBack, _pulseDone, _scorePulseBack;
        private RectTransform _scoreRect;
        private Vector3 _scoreRest = Vector3.one;

        /// <summary>Where the next coin fly starts (the button or text the coins came from); used once, then cleared.</summary>
        public RectTransform CoinOrigin { get; set; }

        public bool HasBigText => _bigShown;
        public string CurrentBigText => _bigShown ? _big.text : string.Empty;
        public bool HasSmallText => _smallShown;
        public string CurrentSmallText => _smallShown ? _small.text : string.Empty;
        public bool ComboVisible => _comboShown;
        public string ComboLabel => _comboShown ? _combo.text : string.Empty;
        public Color ComboColor => _combo != null ? _combo.color : White;
        public bool IsMotionPlaying => _motions != null && _motions.IsPlaying;
        public int ActiveMotionObjects => _motions != null ? _motions.ActiveObjects : 0;
        public int LiveScoreFlies => LiveFlyers(FlyKind.Score);
        public int LiveCoinFlies => LiveFlyers(FlyKind.Coin);

        /// <summary>Screen confetti pieces in the air.</summary>
        public int LiveConfetti
        {
            get
            {
                int n = 0;
                if (_confetti != null)
                    for (int i = 0; i < _confetti.Length; i++)
                        if (_confetti[i].Live) n++;
                return n;
            }
        }

        /// <summary>How many times a coin pill (or the score label) pulsed because something flew into it (for tests).</summary>
        public int PulseCount { get; private set; }

        public void Init(AppRoot app, FeelConfig config)
        {
            _app = app;
            _config = config ?? new FeelConfig();
            _game = app != null ? app.Game : null;
            if (app == null || app.Hud == null || _game == null) return;

            var hud = app.Hud;
            _canvas = hud.Root.GetComponentInParent<Canvas>().rootCanvas;
            _layer = UiFactory.Group(hud.Root, "Celebrations");
            UiFactory.Stretch(_layer);

            // Over every screen: the router puts each shown screen last, so this layer has its own sorting order.
            _top = UiFactory.Group(hud.Root.parent, "Celebrations Top");
            UiFactory.Stretch(_top);
            var canvas = _top.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 50;

            var art = app.art;
            var colors = _game.SportColors;
            var motionRoot = UiFactory.Group(_layer, "Motions");
            UiFactory.Stretch(motionRoot);
            _motions = new SportMotions(motionRoot, art, colors, app.Effects);

            _coinSprite = art != null ? art.Get(ArtKeys.Icon("coin")) : null;
            _confettiSprites = new[] { Fx(art, "confetti_a"), Fx(art, "confetti_b"), Fx(art, "confetti_c") };

            _flyers = new Flyer[MaxScoreFlies + MaxCoins];
            for (int i = 0; i < _flyers.Length; i++)
            {
                bool score = i < MaxScoreFlies;
                var f = new Flyer { Kind = score ? FlyKind.Score : FlyKind.Coin };
                if (score)
                {
                    var text = UiFactory.Text(_layer, "ScoreFly" + i, string.Empty, 72, title: true);
                    text.color = UiTheme.Gold;
                    text.enableWordWrapping = false;
                    UiFactory.Outline(text, new Color32(0x14, 0x1A, 0x3C, 0xFF), 0.3f);
                    f.Graphic = text;
                    f.Rect = text.rectTransform;
                    f.Rect.sizeDelta = new Vector2(400f, 110f);
                }
                else
                {
                    var icon = UiFactory.Icon(_top, "CoinFly" + (i - MaxScoreFlies), "coin", 104f);
                    f.Graphic = icon;
                    f.Rect = icon.rectTransform;
                }
                f.Rect.gameObject.SetActive(false);
                _flyers[i] = f;
            }

            var missing = new List<string>();
            if (_coinSprite == null) missing.Add("icon/coin");
            for (int i = 0; i < _confettiSprites.Length; i++)
                if (_confettiSprites[i] == null) missing.Add("fx/confetti_" + (char)('a' + i));
            for (int s = 0; s < 5; s++)
                if (art == null || art.Get(ArtKeys.Ball(s)) == null) missing.Add(ArtKeys.Ball(s));
            if (missing.Count > 0)
                Debug.LogWarning("CelebrationPlayer: missing sprites (" + string.Join(", ", missing) + "); the affected parts are left out.");

            _confetti = new Piece[ConfettiCount];
            for (int i = 0; i < _confetti.Length; i++)
            {
                var image = UiFactory.Image(_top, "Confetti" + i, _confettiSprites[i % _confettiSprites.Length], White);
                if (image.sprite == null) image.enabled = false;
                image.raycastTarget = false;
                image.preserveAspect = true;
                image.rectTransform.sizeDelta = new Vector2(46f, 46f);
                image.gameObject.SetActive(false);
                _confetti[i].Image = image;
            }

            _small = NewText("SmallText", BigSize * 6 / 10);
            _big = NewText("BigText", BigSize);
            _big.gameObject.SetActive(false);
            _small.gameObject.SetActive(false);

            _combo = UiFactory.At(UiFactory.Text(hud.Content, "Combo", string.Empty, 60, title: true), new Vector2(0.5f, 1f), new Vector2(0, -295), new Vector2(700, 80));
            UiFactory.Outline(_combo, new Color32(0x14, 0x1A, 0x3C, 0xFF), 0.3f);
            _combo.gameObject.SetActive(false);

            _bigSettle = () => Tween.Scale(_big.rectTransform, Vector3.one, PunchSettleSeconds, Ease.OutBack);
            _bigDone = () => { _bigShown = false; _big.gameObject.SetActive(false); };
            _smallDone = () => { _smallShown = false; _small.gameObject.SetActive(false); };
            _pulseBack = () => { if (_pulseTarget != null) Tween.Scale(_pulseTarget, _pulseRest, 0.12f, Ease.OutCubic, 0f, _pulseDone); };
            _pulseDone = () => { if (_pulseTarget != null) _pulseTarget.localScale = _pulseRest; };
            _scorePulseBack = () => { if (_scoreRect != null) Tween.Scale(_scoreRect, _scoreRest, 0.12f, Ease.OutCubic); };

            _scoreRect = hud.ScoreText != null ? hud.ScoreText.rectTransform : null;
            if (_scoreRect != null) _scoreRest = _scoreRect.localScale;

            RegisterCoinPill(hud.CoinPill);
            RegisterCoinPill(app.Home != null ? app.Home.CoinPill : null);
            RegisterCoinPill(app.Shop != null ? app.Shop.CoinPill : null);

            _game.MoveFeedback += OnMoveFeedback;
            _game.MovePlayed += OnMovePlayed;
            _game.GameStarted += OnGameStarted;
            if (app.Router != null) app.Router.Changed += OnRouterChanged;
        }

        private static Sprite Fx(ArtLibrary art, string name) => art != null ? art.Get(ArtKeys.Fx(name)) : null;

        private TMP_Text NewText(string name, int size)
        {
            // Narrower than the board, so a long text such as "PERFECT SWISH!" shrinks to fit instead of running off the screen.
            var text = UiFactory.At(UiFactory.Text(_layer, name, string.Empty, size, title: true), new Vector2(0.5f, 0.5f), new Vector2(0, BigY), new Vector2(940, size * 1.6f));
            text.enableWordWrapping = false;
            UiFactory.Outline(text, UiTheme.Blue, 0.35f);
            return text;
        }

        /// <summary>A coin counter that coin flies may land in; the first registered one that is on screen is used.</summary>
        public void RegisterCoinPill(RectTransform pill)
        {
            if (pill != null && !_coinPills.Contains(pill)) _coinPills.Add(pill);
        }

        private void OnDestroy()
        {
            if (_game != null)
            {
                _game.MoveFeedback -= OnMoveFeedback;
                _game.MovePlayed -= OnMovePlayed;
                _game.GameStarted -= OnGameStarted;
            }
            if (_app != null && _app.Router != null) _app.Router.Changed -= OnRouterChanged;
        }

        // ---- cues ----

        public void Play(in FeedbackCue cue)
        {
            if (_layer == null) return;
            switch (cue.Kind)
            {
                case CueKind.BigText: BigText(cue.Text, cue.Sport); break;
                case CueKind.SmallText: SmallText(cue.Text); break;
                case CueKind.ComboText: Combo(cue.Value); break;
                case CueKind.SportCelebration: Sport(cue.Sport, cue.Value == 1); break;
                case CueKind.ScoreFly: ScoreFly(cue.Value, _lastClearWorld); break;
                case CueKind.CoinFly:
                    var from = CoinOrigin;
                    CoinOrigin = null;
                    CoinFly(cue.Value, from);
                    break;
                case CueKind.Particles:
                    // Particle cues played on screen (Results): screen confetti, since the world is covered there.
                    if (cue.Particles == ParticleKind.Confetti || cue.Particles == ParticleKind.GoldConfetti)
                        Confetti(cue.Particles == ParticleKind.GoldConfetti);
                    break;
            }
        }

        // ---- big and small text ----

        /// <summary>Punches a big text in (replacing the one on screen at once), holds it, then fades it. The outline is the sport's colour.</summary>
        public void BigText(string text, int sport)
        {
            if (_big == null || string.IsNullOrEmpty(text)) return;
            // A new big text starts a new moment: the small text under the old one goes too.
            Tween.KillAll(_small);
            _smallShown = false;
            _small.gameObject.SetActive(false);

            Tween.KillAll(_big);
            bool perfect = text.StartsWith("PERFECT", StringComparison.Ordinal);
            bool cleanSheet = text == PraiseTable.CleanSheet;
            _big.text = text;
            _big.color = perfect || cleanSheet ? UiTheme.Gold : White;
            UiFactory.Outline(_big, sport >= 0 ? SportColor(sport) : (cleanSheet ? UiTheme.Accent : UiTheme.Blue), 0.35f);
            var rt = _big.rectTransform;
            _bigY = TextRow();
            rt.anchoredPosition = new Vector2(0f, _bigY);
            rt.localScale = Vector3.zero;
            _big.gameObject.SetActive(true);
            _bigShown = true;
            bool longText = _big.GetPreferredValues(text).x > 0.9f * _big.rectTransform.rect.width;
            Tween.Scale(rt, Vector3.one * (longText ? LongTextScale : BigScale), PunchUpSeconds, Ease.OutCubic, 0f, _bigSettle);
            Tween.Fade(_big, 0f, FadeSeconds, Ease.OutCubic, PunchUpSeconds + PunchSettleSeconds + HoldSeconds, _bigDone);
        }

        /// <summary>A smaller text under the big one (in the middle when alone), shown for as long as the big text would be.</summary>
        public void SmallText(string text)
        {
            if (_small == null || string.IsNullOrEmpty(text)) return;
            Tween.KillAll(_small);
            _small.text = text;
            _small.color = White;
            UiFactory.Outline(_small, UiTheme.Blue, 0.35f);
            var rt = _small.rectTransform;
            rt.anchoredPosition = new Vector2(0f, _bigShown ? _bigY - 125f : TextRow(0.5f));
            rt.localScale = Vector3.zero;
            _small.gameObject.SetActive(true);
            _smallShown = true;
            Tween.Scale(rt, Vector3.one, PunchUpSeconds + PunchSettleSeconds, Ease.OutBack);
            Tween.Fade(_small, 0f, FadeSeconds, Ease.OutCubic, PunchUpSeconds + PunchSettleSeconds + HoldSeconds, _smallDone);
        }

        /// <summary>The height of a text row in the layer: a share of the board's height (the top of the board by default), or the fixed fallback.</summary>
        private float TextRow(float share = 0.86f) => TryBoardRect(out var board) ? board.yMin + share * board.height : BigY;

        private Color SportColor(int sport)
        {
            var colors = _game != null ? _game.SportColors : null;
            if (colors == null || sport < 0 || sport >= colors.Count) return UiTheme.Blue;
            var c = colors[sport];
            c.a = 1f;
            return c;
        }

        // ---- combo ----

        /// <summary>White for x2-x3, gold for x4-x5, red from x6.</summary>
        public static Color ComboColorFor(int combo) => combo >= 6 ? ComboRed : (combo >= 4 ? ComboGold : White);

        /// <summary>Shows COMBO xN under the score and pops it on every increase; hides it below x2.</summary>
        public void Combo(int combo)
        {
            if (_combo == null) return;
            if (combo < 2)
            {
                HideCombo();
                return;
            }
            ShowCombo(combo, pop: combo != _comboValue || !_comboShown);
        }

        private void ShowCombo(int combo, bool pop)
        {
            Tween.KillAll(_combo);
            _comboValue = combo;
            _combo.text = $"COMBO x{combo}";
            _combo.color = ComboColorFor(combo);
            _combo.gameObject.SetActive(true);
            _comboShown = true;
            var rt = _combo.rectTransform;
            if (pop)
            {
                rt.localScale = Vector3.one * 1.45f;
                Tween.Scale(rt, Vector3.one, 0.22f, Ease.OutBack);
            }
            else
            {
                rt.localScale = Vector3.one;
            }
        }

        private void HideCombo()
        {
            if (_combo == null) return;
            Tween.KillAll(_combo);
            _comboShown = false;
            _comboValue = 0;
            _combo.gameObject.SetActive(false);
        }

        private void OnMovePlayed(PlaceOutcome outcome)
        {
            // A move that does not extend the streak ends it at once; a longer streak is shown by its ComboText cue.
            if (outcome.Combo < 2) HideCombo();
        }

        private void OnGameStarted() => _resync = true;

        private void OnRouterChanged() => _resync = true;

        /// <summary>After a Clear (Pause, a new or resumed game) the combo shows what the session says, without a pop.</summary>
        private void SyncCombo()
        {
            var session = _game != null ? _game.Session : null;
            bool visible = session != null && _game.IsVisible && _app.Hud != null && _app.Hud.isActiveAndEnabled && session.State == SessionState.Playing;
            if (visible && session.Combo >= 2 && !_comboShown) ShowCombo(session.Combo, pop: false);
            else if (!visible && _comboShown) HideCombo();
        }

        // ---- sport motion ----

        /// <summary>Runs the sport's celebration motion over the board (one at a time; a new one replaces the old).</summary>
        public void Sport(int sport, bool perfect)
        {
            if (_motions == null || _game == null) return;
            if (!TryBoardRect(out var rect)) return;
            var board = _game.BoardView;
            var center = board.Origin + new Vector3(board.Columns / 2f, board.Rows / 2f, 0f);
            _motions.Play(sport, perfect, rect, _layer.rect, center);
        }

        /// <summary>The board's rectangle in the layer's coordinates.</summary>
        private bool TryBoardRect(out Rect rect)
        {
            rect = default;
            var board = _game != null ? _game.BoardView : null;
            var cam = _game != null ? _game.worldCamera : null;
            if (_layer == null || board == null || board.Columns == 0 || cam == null) return false;
            var bl = board.Origin;
            var tr = board.Origin + new Vector3(board.Columns, board.Rows, 0f);
            if (!ToLocal(_layer, cam.WorldToScreenPoint(bl), out var a) || !ToLocal(_layer, cam.WorldToScreenPoint(tr), out var b)) return false;
            rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            return true;
        }

        // ---- flying score and coins ----

        private void OnMoveFeedback(MoveContext move)
        {
            // Where the "+N" starts: the middle of the lines this move cleared.
            var board = _game.BoardView;
            var lines = move.Outcome.Clear != null ? move.Outcome.Clear.Lines : null;
            if (board == null || board.Columns == 0)
            {
                _lastClearWorld = Vector3.zero;
                return;
            }
            float x = 0f, y = 0f;
            int n = lines != null ? lines.Count : 0;
            for (int i = 0; i < n; i++)
            {
                var line = lines[i].Line;
                x += line.IsRow ? board.Columns / 2f : line.Index + 0.5f;
                y += line.IsRow ? line.Index + 0.5f : board.Rows / 2f;
            }
            if (n == 0)
            {
                x = board.Columns / 2f;
                y = board.Rows / 2f;
            }
            else
            {
                x /= n;
                y /= n;
            }
            _lastClearWorld = board.Origin + new Vector3(x, y, 0f);
        }

        /// <summary>A "+N" that flies from a board position to the score label, which pulses on arrival.</summary>
        public void ScoreFly(int points, Vector3 fromWorld)
        {
            if (_layer == null || _scoreRect == null || points <= 0) return;
            var cam = _game.worldCamera;
            if (cam == null || !ToLocal(_layer, cam.WorldToScreenPoint(fromWorld), out var from)) return;
            if (!ToLocal(_layer, ScreenOf(_scoreRect), out var to)) return;

            var f = Rent(FlyKind.Score);
            if (f == null) return;
            ((TMP_Text)f.Graphic).text = "+" + UiFormat.Number(points);
            f.From = from;
            f.To = to;
            f.Control = from + new Vector2(0f, 120f); // rises first, then swoops to the score
            Launch(f, delay: 0f, duration: 0.7f, scaleFrom: 0.5f, scaleTo: 0.8f);
        }

        /// <summary>Up to ten coins arc from <paramref name="from"/> (screen centre when null) to the coin pill, which pulses on every arrival.</summary>
        public void CoinFly(int coins, RectTransform from)
        {
            if (_top == null || coins <= 0) return;
            Vector2 origin = Vector2.zero;
            if (from != null) ToLocal(_top, ScreenOf(from), out origin);

            Vector2 target;
            var pill = CoinTarget();
            if (pill != null) ToLocal(_top, ScreenOf(pill), out target);
            else target = new Vector2(_top.rect.xMin + 210f, _top.rect.yMax - 120f);

            int n = Mathf.Clamp(Mathf.CeilToInt(coins / 10f), 3, MaxCoins);
            for (int i = 0; i < n; i++)
            {
                var f = Rent(FlyKind.Coin);
                if (f == null) break;
                float spread = n > 1 ? i / (float)(n - 1) - 0.5f : 0f;
                f.From = origin + new Vector2(spread * 160f, 0f);
                f.To = target;
                f.Control = origin + new Vector2(spread * 520f + (target.x - origin.x) * 0.2f, 260f + 80f * Mathf.Abs(spread));
                Launch(f, delay: 0.07f * i, duration: 0.7f, scaleFrom: 0.4f, scaleTo: 0.75f);
            }
        }

        private RectTransform CoinTarget()
        {
            for (int i = 0; i < _coinPills.Count; i++)
                if (_coinPills[i] != null && _coinPills[i].gameObject.activeInHierarchy) return _coinPills[i];
            return null;
        }

        private Flyer Rent(FlyKind kind)
        {
            for (int i = 0; i < _flyers.Length; i++)
                if (_flyers[i].Kind == kind && !_flyers[i].Live && !(_flyers[i].Graphic is Image icon && icon.sprite == null)) return _flyers[i];
            return null;
        }

        private static void Launch(Flyer f, float delay, float duration, float scaleFrom, float scaleTo)
        {
            f.Live = true;
            f.Delay = delay;
            f.Age = 0f;
            f.Duration = duration;
            f.ScaleFrom = scaleFrom;
            f.ScaleTo = scaleTo;
            f.Rect.anchoredPosition = f.From;
            f.Rect.localScale = Vector3.zero;
            var c = f.Graphic.color;
            c.a = 1f;
            f.Graphic.color = c;
            f.Rect.gameObject.SetActive(delay <= 0f);
        }

        private int LiveFlyers(FlyKind kind)
        {
            int n = 0;
            if (_flyers != null)
                for (int i = 0; i < _flyers.Length; i++)
                    if (_flyers[i].Kind == kind && _flyers[i].Live) n++;
            return n;
        }

        private void TickFlyers(float dt)
        {
            for (int i = 0; i < _flyers.Length; i++)
            {
                var f = _flyers[i];
                if (!f.Live) continue;
                if (f.Delay > 0f)
                {
                    f.Delay -= dt;
                    if (f.Delay > 0f) continue;
                    dt = -f.Delay; // time left over after the wait
                    f.Delay = 0f;
                    f.Rect.gameObject.SetActive(true);
                }
                f.Age += dt;
                float u = Mathf.Clamp01(f.Age / f.Duration);
                float e = u * u * (3f - 2f * u);       // smooth in and out: it lifts off, then speeds up and lands
                float k = 1f - e;
                f.Rect.anchoredPosition = k * k * f.From + 2f * k * e * f.Control + e * e * f.To;
                float pop = Tween.Evaluate(Ease.OutBack, Mathf.Clamp01(u * 4f));
                float scale = Mathf.Lerp(f.ScaleFrom, f.ScaleTo, pop) * (f.Kind == FlyKind.Score ? 1f + 0.5f * pop : 1f) * (u > 0.85f ? Mathf.Lerp(1f, 0.6f, (u - 0.85f) / 0.15f) : 1f);
                f.Rect.localScale = new Vector3(scale, scale, 1f);
                if (u >= 1f) Arrive(f);
            }

            // Staggered coin deliveries that arrive in the same frame count once per coin; the pulse restarts each time.
        }

        private void Arrive(Flyer f)
        {
            f.Live = false;
            f.Rect.gameObject.SetActive(false);
            if (f.Kind == FlyKind.Score) PulseScore();
            else PulseCoinPill();
        }

        private void PulseScore()
        {
            if (_scoreRect == null) return;
            PulseCount++;
            Tween.KillAll(_scoreRect);
            _scoreRect.localScale = _scoreRest;
            Tween.Scale(_scoreRect, _scoreRest * 1.18f, 0.08f, Ease.OutCubic, 0f, _scorePulseBack);
        }

        private void PulseCoinPill()
        {
            var pill = CoinTarget();
            if (pill == null) return;
            PulseCount++;
            if (_pulseTarget != pill)
            {
                if (_pulseTarget != null)
                {
                    Tween.KillAll(_pulseTarget);
                    _pulseTarget.localScale = _pulseRest;
                }
                _pulseTarget = pill;
                _pulseRest = Vector3.one;
            }
            Tween.KillAll(pill);
            pill.localScale = _pulseRest;
            Tween.Scale(pill, _pulseRest * 1.2f, 0.07f, Ease.OutCubic, 0f, _pulseBack);
        }

        // ---- screen confetti ----

        /// <summary>A burst of confetti from both lower corners of the screen, over whatever screen is showing.</summary>
        public void Confetti(bool gold)
        {
            if (_confetti == null) return;
            var rect = _top.rect;
            for (int i = 0; i < _confetti.Length; i++)
            {
                ref var p = ref _confetti[i];
                if (p.Image == null || p.Image.sprite == null) continue;
                bool left = (i & 1) == 0;
                float angle = (left ? Mathf.Lerp(55f, 85f, UnityEngine.Random.value) : Mathf.Lerp(95f, 125f, UnityEngine.Random.value)) * Mathf.Deg2Rad;
                float speed = Mathf.Lerp(1500f, 2900f, UnityEngine.Random.value);
                p.Position = new Vector2(left ? rect.xMin + 60f : rect.xMax - 60f, rect.yMin + 120f);
                p.Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                p.Spin = Mathf.Lerp(-720f, 720f, UnityEngine.Random.value);
                p.Rotation = UnityEngine.Random.value * 360f;
                p.Age = 0f;
                p.Life = Mathf.Lerp(2.0f, 2.9f, UnityEngine.Random.value);
                p.Live = true;
                var c = ConfettiColor(i, gold);
                p.Image.color = c;
                float size = Mathf.Lerp(40f, 70f, UnityEngine.Random.value);
                p.Image.rectTransform.sizeDelta = new Vector2(size, size);
                p.Image.rectTransform.anchoredPosition = p.Position;
                p.Image.gameObject.SetActive(true);
            }
        }

        private Color ConfettiColor(int i, bool gold)
        {
            if (gold)
            {
                switch (i % 3)
                {
                    case 0: return ComboGold;
                    case 1: return new Color32(0xFF, 0xE2, 0x7A, 0xFF);
                    default: return White;
                }
            }
            return i % 6 == 5 ? White : SportColor(i % 5);
        }

        private void TickConfetti(float dt)
        {
            for (int i = 0; i < _confetti.Length; i++)
            {
                ref var p = ref _confetti[i];
                if (!p.Live) continue;
                p.Age += dt;
                if (p.Age >= p.Life)
                {
                    p.Live = false;
                    p.Image.gameObject.SetActive(false);
                    continue;
                }
                p.Velocity.y -= 2600f * dt;
                p.Velocity.x *= 1f - Mathf.Min(1f, 0.9f * dt);
                p.Position += p.Velocity * dt;
                p.Rotation += p.Spin * dt;
                var rt = p.Image.rectTransform;
                rt.anchoredPosition = p.Position;
                rt.localEulerAngles = new Vector3(0f, 0f, p.Rotation);
                float fade = Mathf.Clamp01((p.Life - p.Age) / 0.4f);
                var c = p.Image.color;
                c.a = fade;
                p.Image.color = c;
            }
        }

        // ---- running ----

        private void Update() => Advance(Time.unscaledDeltaTime);

        /// <summary>Moves every running effect on by dt seconds (the frame loop calls it; tests and captures may call it directly).</summary>
        public void Advance(float dt)
        {
            if (_layer == null) return;
            if (_resync)
            {
                _resync = false;
                SyncCombo();
            }
            _motions.Tick(dt);
            TickFlyers(dt);
            TickConfetti(dt);
        }

        /// <summary>Stops everything and leaves nothing on screen: texts, combo, motion, flies, confetti, and the pulses they caused.</summary>
        public void Clear()
        {
            if (_layer == null) return;
            Tween.KillAll(_big);
            Tween.KillAll(_small);
            Tween.KillAll(_combo);
            _bigShown = _smallShown = false;
            _big.gameObject.SetActive(false);
            _small.gameObject.SetActive(false);
            HideCombo();

            _motions.Stop();
            for (int i = 0; i < _flyers.Length; i++)
            {
                _flyers[i].Live = false;
                _flyers[i].Rect.gameObject.SetActive(false);
            }
            for (int i = 0; i < _confetti.Length; i++)
            {
                _confetti[i].Live = false;
                if (_confetti[i].Image != null) _confetti[i].Image.gameObject.SetActive(false);
            }

            if (_scoreRect != null)
            {
                Tween.KillAll(_scoreRect);
                _scoreRect.localScale = _scoreRest;
            }
            for (int i = 0; i < _coinPills.Count; i++)
            {
                if (_coinPills[i] == null) continue;
                Tween.KillAll(_coinPills[i]);
                _coinPills[i].localScale = Vector3.one;
            }
            CoinOrigin = null;
            _resync = true; // the combo shows what the session says once the interruption is over
        }

        // The canvas is a screen overlay in the game; a camera canvas (captures, tests) needs its camera for the conversions.
        private Camera UiCamera => _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;

        private Vector2 ScreenOf(RectTransform rect) => RectTransformUtility.WorldToScreenPoint(UiCamera, rect.position);

        private bool ToLocal(RectTransform layer, Vector2 screen, out Vector2 local) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, UiCamera, out local);
    }
}
