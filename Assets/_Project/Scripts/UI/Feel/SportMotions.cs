using System.Collections.Generic;
using BlockLeague.Art;
using BlockLeague.Core;
using BlockLeague.Data;
using BlockLeague.Game;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>
    /// The five sport celebrations (spec 5), drawn with a few pooled UI images over the board: a football shot into a wobbling
    /// net, a basketball through a rippling hoop, a tennis streak, a volleyball spike with dust, a baseball home run off the
    /// screen. Each motion is a pure function of its time, so stopping at any moment just hides the pool; nothing here
    /// allocates while it runs.
    /// </summary>
    public sealed class SportMotions
    {
        // Football, Basketball, Tennis, Volleyball, Baseball. Every motion ends within 1.1 s.
        private static readonly float[] Lengths = { 1.05f, 1.05f, 0.85f, 1.05f, 1.05f };

        private static readonly Color Gold = new Color32(0xFF, 0xC5, 0x31, 0xFF);
        private static readonly Color BatOutline = new Color32(0x14, 0x1A, 0x3C, 0xFF); // dark navy: reads on every field and on the board
        private static readonly Color BatWood = new Color32(0xF6, 0xD9, 0x9E, 0xFF);    // light wood

        private readonly RectTransform _root;
        private readonly IReadOnlyList<Color> _colors;
        private readonly EffectsController _effects;
        private readonly Sprite[] _balls = new Sprite[5];
        private readonly bool[] _plainBall = new bool[5]; // the ball sprite is missing: a tinted circle stands in
        private readonly Image _ball, _net, _hoop, _ring, _ring2, _vnet, _batOutline, _bat, _flash;
        private readonly Image[] _trail = new Image[3];
        private readonly Image[] _puff = new Image[3];
        private readonly Image[] _all;
        private readonly bool[] _posed;

        private int _sport = -1;
        private bool _perfect;
        private float _time;
        private bool _slammed;
        private Rect _board, _screen;
        private Vector3 _centerWorld;
        private float _worldPerPixel;
        private float _ballSize;
        private Color _tint;

        public bool IsPlaying => _sport >= 0;

        /// <summary>The bat (outline and wood) is on screen.</summary>
        public bool BatVisible => _bat.gameObject.activeSelf && _batOutline.gameObject.activeSelf;
        /// <summary>The volleyball net strip is on screen.</summary>
        public bool VolleyNetVisible => _vnet.gameObject.activeSelf;
        /// <summary>The flash at the moment of contact is on screen.</summary>
        public bool ContactFlashVisible => _flash.gameObject.activeSelf;

        /// <summary>Pooled images that are on screen right now.</summary>
        public int ActiveObjects
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _all.Length; i++)
                    if (_all[i] != null && _all[i].gameObject.activeSelf) n++;
                return n;
            }
        }

        /// <param name="root">A full-screen container; the images live under it, in drawing order.</param>
        public SportMotions(RectTransform root, ArtLibrary art, IReadOnlyList<Color> sportColors, EffectsController effects)
        {
            _root = root;
            _colors = sportColors;
            _effects = effects;

            for (int i = 0; i < 3; i++) _trail[i] = NewImage("Trail" + i, Fx(art, "trail"));
            _ring = NewImage("Ring", Fx(art, "ring"));
            _ring2 = NewImage("Ring2", Fx(art, "ring"));
            for (int i = 0; i < 3; i++) _puff[i] = NewImage("Dust" + i, Fx(art, "dust"));

            var circle = art != null ? art.Get(ArtKeys.Circle) : null;
            for (int s = 0; s < 5; s++)
            {
                var ball = art != null ? art.Get(ArtKeys.Ball(s)) : null;
                _plainBall[s] = ball == null;
                _balls[s] = ball ?? circle;
            }
            _vnet = NewImage("VolleyNet", Fx(art, "vnet")); // behind the ball: the spike comes over it
            _ball = NewImage("Ball", _balls[0]);
            _net = NewImage("Net", Fx(art, "net"));
            _hoop = NewImage("Hoop", Fx(art, "hoop"));
            _batOutline = NewImage("BatOutline", Fx(art, "bat")); // the outline is a larger dark copy behind the wood
            _bat = NewImage("Bat", Fx(art, "bat"));
            _flash = NewImage("ContactFlash", Fx(art, "flash"));

            _all = new[] { _trail[0], _trail[1], _trail[2], _ring, _ring2, _puff[0], _puff[1], _puff[2], _vnet, _ball, _net, _hoop, _batOutline, _bat, _flash };
            _posed = new bool[_all.Length];
            for (int i = 0; i < _all.Length; i++) _all[i].gameObject.SetActive(false);
        }

        private static Sprite Fx(ArtLibrary art, string name) => art != null ? art.Get(ArtKeys.Fx(name)) : null;

        private Image NewImage(string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_root, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.preserveAspect = false;
            if (sprite == null) image.enabled = false; // a missing sprite just leaves that part out
            var rt = image.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            return image;
        }

        public static float SecondsOf(int sport) => sport >= 0 && sport < Lengths.Length ? Lengths[sport] : 0f;

        // ---- start / stop ----

        /// <param name="board">The board in the container's local coordinates.</param>
        /// <param name="screen">The container's own rect.</param>
        /// <param name="centerWorld">World position of the board's middle (dust is emitted there).</param>
        /// <param name="worldPerPixel">World units per layer unit (0 when unknown: impact bursts then come from the board's middle).</param>
        public void Play(int sport, bool perfect, Rect board, Rect screen, Vector3 centerWorld, float worldPerPixel = 0f)
        {
            Stop();
            if (sport < 0 || sport > 4) return;
            _sport = sport;
            _perfect = perfect;
            _time = 0f;
            _slammed = false;
            _board = board;
            _screen = screen;
            _centerWorld = centerWorld;
            _worldPerPixel = worldPerPixel;
            _ballSize = board.width * (perfect ? 0.24f : 0.2f);
            _tint = _colors != null && sport < _colors.Count ? _colors[sport] : Color.white;
            _tint.a = 1f;

            _ball.sprite = _balls[sport];
            _ball.enabled = _ball.sprite != null;
            _ball.color = _plainBall[sport] ? _tint : Color.white;
            _ball.rectTransform.sizeDelta = new Vector2(_ballSize, _ballSize);

            var trailTint = perfect ? Gold : Color.Lerp(Color.white, _tint, 0.35f);
            for (int i = 0; i < _trail.Length; i++)
            {
                _trail[i].color = trailTint;
                _trail[i].rectTransform.pivot = new Vector2(0.78f, 0.5f); // the head of the streak sits on the ball
            }
            _ring.color = perfect ? Gold : Color.white;
            _ring2.color = Color.Lerp(Color.white, _tint, 0.5f);
            for (int i = 0; i < _puff.Length; i++) _puff[i].color = new Color(1f, 1f, 1f, 0f);
            _net.color = Color.white;
            _hoop.color = Color.white;
            _hoop.rectTransform.pivot = new Vector2(0.5f, 0.56f); // the rim, so the net can ripple from it

            // Volleyball net: a wide strip near the top of the board.
            float netWidth = 0.96f * board.width;
            _vnet.color = Color.white;
            _vnet.rectTransform.sizeDelta = new Vector2(netWidth, netWidth * 0.15f); // squashed: a tape on top of a short mesh

            // Bat: light wood with a dark outline, about 58% of the board wide, swung around the hands (the knob end).
            float batLength = BatLengthShare * board.width;
            _bat.color = BatWood;
            _batOutline.color = BatOutline;
            _bat.rectTransform.pivot = _batOutline.rectTransform.pivot = new Vector2(BatPivot, 0.5f);
            _bat.rectTransform.sizeDelta = new Vector2(batLength, batLength * 0.25f);
            _batOutline.rectTransform.sizeDelta = new Vector2(batLength * 1.06f, batLength * 0.25f * 1.34f);
            _flash.color = perfect ? Gold : Color.white;

            Tick(0f);
        }

        /// <summary>Hides everything at once.</summary>
        public void Stop()
        {
            _sport = -1;
            for (int i = 0; i < _all.Length; i++)
                if (_all[i] != null) _all[i].gameObject.SetActive(false);
        }

        public void Tick(float dt)
        {
            if (_sport < 0) return;
            _time += dt;
            if (_time >= Lengths[_sport])
            {
                Stop();
                return;
            }

            // Each motion poses what it uses; whatever it left out this frame is switched off.
            System.Array.Clear(_posed, 0, _posed.Length);
            switch (_sport)
            {
                case 0: Football(_time); break;
                case 1: Basketball(_time); break;
                case 2: Tennis(_time); break;
                case 3: Volleyball(_time); break;
                default: Baseball(_time); break;
            }
            for (int i = 0; i < _all.Length; i++)
                if (!_posed[i] && _all[i].gameObject.activeSelf) _all[i].gameObject.SetActive(false);
        }

        // ---- helpers ----

        private Vector2 At(float u, float v) => new Vector2(_board.xMin + u * _board.width, _board.yMin + v * _board.height);

        private static float Out(float t) => 1f - (1f - t) * (1f - t) * (1f - t);

        private static float Window(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));

        private static float Fade(float t, float from, float to) => 1f - Window(t, from, to);

        private void Pose(Image image, Vector2 position, float scaleX, float scaleY, float degrees, float alpha)
        {
            if (!image.enabled || alpha <= 0.001f) return;
            _posed[System.Array.IndexOf(_all, image)] = true;
            var go = image.gameObject;
            if (!go.activeSelf) go.SetActive(true);
            var rt = image.rectTransform;
            rt.anchoredPosition = position;
            rt.localScale = new Vector3(scaleX, scaleY, 1f);
            rt.localEulerAngles = new Vector3(0f, 0f, degrees);
            var c = image.color;
            c.a = Mathf.Clamp01(alpha);
            image.color = c;
        }

        /// <summary>A speed streak with its head at <paramref name="head"/>, pointing along <paramref name="direction"/>.</summary>
        private void Streak(Image trail, Vector2 head, Vector2 direction, float length, float thickness, float alpha)
        {
            if (direction.sqrMagnitude < 1e-6f) return;
            trail.rectTransform.sizeDelta = new Vector2(length, thickness);
            Pose(trail, head, 1f, 1f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, alpha);
        }

        /// <summary>An expanding ring (impact or shockwave).</summary>
        private void Shockwave(Image ring, Vector2 at, float fromSize, float toSize, float age, float seconds, float alpha)
        {
            if (age < 0f || age > seconds) return;
            float u = age / seconds;
            float size = Mathf.Lerp(fromSize, toSize, Out(u));
            ring.rectTransform.sizeDelta = new Vector2(size, size);
            Pose(ring, at, 1f, 1f, 0f, alpha * (1f - u));
        }

        // ---- football: a shot from the left edge into a net that wobbles ----

        private void Football(float t)
        {
            float bw = _board.width, bh = _board.height;
            float netSize = 0.5f * bw;
            var netPos = At(0.7f, 0.4f);
            var target = netPos + new Vector2(0f, -0.05f * netSize);
            var start = At(-0.08f, 0.1f);
            const float kick = 0.06f, hit = 0.46f;

            // The net comes in with a pop, wobbles after the hit and leaves with the ball.
            float pop = Tween.Evaluate(Ease.OutBack, Window(t, 0f, 0.2f));
            float w = Mathf.Max(0f, t - hit);
            float decay = Mathf.Exp(-4.5f * w);
            float wob = Mathf.Sin(w * 34f) * decay;
            float netAlpha = Window(t, 0f, 0.08f) * Fade(t, 0.9f, 1.05f);
            _net.rectTransform.sizeDelta = new Vector2(netSize, netSize);
            float grow = 0.75f + 0.25f * pop;
            Pose(_net, netPos + new Vector2(0.02f * bw * wob, 0f), grow * (1f + 0.1f * wob), grow * (1f - 0.07f * wob), 5f * wob, netAlpha);

            // The shot: a rising curve, spinning, into the net.
            Vector2 pos, prev;
            float scale, spin;
            if (t < hit)
            {
                float u = Window(t, kick, hit);
                pos = Shot(start, target, u, 0.2f * bh);
                prev = Shot(start, target, Mathf.Max(0f, u - 0.04f), 0.2f * bh);
                scale = Mathf.Lerp(1f, 0.84f, u);
                spin = -t * 900f;
            }
            else
            {
                // The ball sags into the net and settles.
                pos = target + new Vector2(0.04f * bw * (1f - Mathf.Exp(-9f * w)), -0.1f * bw * (1f - Mathf.Exp(-5f * w)));
                prev = pos;
                scale = 0.84f - 0.04f * Mathf.Min(1f, w * 4f);
                spin = -hit * 900f - 160f * (1f - Mathf.Exp(-5f * w));
            }

            float ballAlpha = Window(t, 0f, 0.05f) * Fade(t, 0.86f, 1.02f);
            if (t < hit + 0.05f)
            {
                var dir = pos - prev;
                float tail = t < hit ? 1f : Fade(t, hit, hit + 0.05f);
                Streak(_trail[0], pos, dir, 0.4f * bw, 0.13f * bw, 0.55f * tail * Window(t, kick, kick + 0.06f));
            }
            Pose(_ball, pos, scale, scale, spin, ballAlpha);
        }

        private static Vector2 Shot(Vector2 a, Vector2 b, float u, float arc) =>
            Vector2.Lerp(a, b, u) + new Vector2(0f, arc * 4f * u * (1f - u));

        // ---- basketball: an arc through the hoop, net rippling ----

        private void Basketball(float t)
        {
            float bw = _board.width, bh = _board.height;
            float hoopSize = 0.5f * bw;
            var rim = At(0.5f, 0.5f);
            var start = At(0.08f, 0.06f);
            const float through = 0.55f;

            float pop = Tween.Evaluate(Ease.OutBack, Window(t, 0f, 0.2f));
            float w = Mathf.Max(0f, t - through);
            float ripple = Mathf.Sin(w * 32f) * Mathf.Exp(-4.5f * w);
            float hoopAlpha = Window(t, 0f, 0.08f) * Fade(t, 0.92f, 1.05f);
            _hoop.rectTransform.sizeDelta = new Vector2(hoopSize, hoopSize);
            float grow = 0.8f + 0.2f * pop;
            Pose(_hoop, rim, grow * (1f - 0.05f * ripple), grow * (1f + 0.1f * ripple), 3.5f * ripple, hoopAlpha);

            // Up and over the rim, then down through it.
            float s = t / through;
            float arc = 0.26f * bh;
            float x = s <= 1f
                ? Mathf.Lerp(start.x, rim.x, s)
                : rim.x + 0.12f * (rim.x - start.x) * (s - 1f);
            float y = start.y + (rim.y - start.y) * s + 4f * arc * s * (1f - s);
            var pos = new Vector2(x, y);
            float scale = Mathf.Lerp(1f, 0.78f, Mathf.Clamp01(s));
            float alpha = Window(t, 0f, 0.05f) * Fade(s, 1.22f, 1.5f);
            Pose(_ball, pos, scale, scale, -t * 420f, alpha);
        }

        // ---- tennis: a fast diagonal streak, a landing ring and a hop ----

        private void Tennis(float t)
        {
            float bw = _board.width, bh = _board.height;
            var from = new Vector2(_board.xMin - 0.12f * bw, _board.yMax + 0.1f * bh);
            var land = At(0.78f, 0.18f);
            const float flight = 0.28f;

            var pos = from;
            var dir = land - from;
            float scale = 1f, alpha = Window(t, 0f, 0.04f) * Fade(t, 0.62f, 0.85f);
            float streak = 1f;
            if (t < flight)
            {
                float u = t / flight;
                float e = u * (2f - u) * 0.35f + u * 0.65f; // quick start, no stop: it is a fast ball
                pos = Vector2.Lerp(from, land, e);
                scale = Mathf.Lerp(0.55f, 1f, u);
            }
            else
            {
                float hop = Window(t, flight, flight + 0.26f);
                var next = At(0.97f, 0.34f);
                pos = Vector2.Lerp(land, next, hop) + new Vector2(0f, 0.11f * bh * 4f * hop * (1f - hop));
                dir = new Vector2(next.x - land.x, 0.05f * bh);
                scale = 1f - 0.12f * hop;
                streak = Fade(t, flight, flight + 0.14f);
            }

            // Three streaks: the main one runs from where the ball came in, two thinner ones fly beside it.
            var side = new Vector2(-dir.y, dir.x).normalized;
            float len = Mathf.Max(0.3f * bw, (pos - from).magnitude * 1.1f);
            if (t >= flight) len = Mathf.Max(0.3f * bw, (land - from).magnitude * 1.1f);
            Streak(_trail[0], pos, dir, len, 0.2f * bw, 0.8f * streak * alpha);
            Streak(_trail[1], pos + side * 0.07f * bw - dir.normalized * 0.05f * bw, dir, len * 0.75f, 0.09f * bw, 0.55f * streak * alpha);
            Streak(_trail[2], pos - side * 0.08f * bw - dir.normalized * 0.09f * bw, dir, len * 0.6f, 0.08f * bw, 0.45f * streak * alpha);

            Shockwave(_ring, land, 0.1f * bw, 0.5f * bw, t - flight, 0.4f, 0.9f);
            Pose(_ball, pos, scale, scale, -t * 1100f, alpha);
        }

        // ---- volleyball: over a net near the top, then slammed steeply down ----

        private void Volleyball(float t)
        {
            float bw = _board.width, bh = _board.height;
            const float over = 0.22f, impact = FeedbackPlanner.SpikeImpactSeconds, squash = 0.09f, rise = 0.2f, drop = 0.16f, settle = 0.08f;
            float floorLift = 0.5f * _ballSize; // the ball's bottom touches the impact point
            var land = At(0.58f, 0.3f);
            var netPos = At(0.5f, 0.9f);
            float netHalf = _vnet.rectTransform.sizeDelta.y * 0.5f;
            var set = At(0.12f, 0.5f);
            var apex = new Vector2(At(0.3f, 0f).x, netPos.y + netHalf + 0.6f * _ballSize);
            var strike = new Vector2(land.x, land.y + floorLift);

            // The net slides down into place, stays, and fades with the ball.
            float netIn = Out(Window(t, 0f, 0.14f));
            Pose(_vnet, netPos + new Vector2(0f, (1f - netIn) * 0.1f * bh), 1f, 1f, 0f, netIn * Fade(t, 0.9f, 1.04f));

            Vector2 pos;
            float sx = 1f, sy = 1f, spin;
            float alpha = Window(t, 0f, 0.05f) * Fade(t, 0.93f, 1.05f);
            var heading = Vector2.zero; // the way the ball is moving, for the slam streak

            if (t < over)
            {
                // Set up from the left and over the net, rising and slowing.
                float u = t / over;
                pos = new Vector2(Mathf.Lerp(set.x, apex.x, u), Mathf.Lerp(set.y, apex.y, Out(u)));
                spin = t * 380f;
            }
            else if (t < impact)
            {
                // The slam: straight at the board, speeding up.
                float u = (t - over) / (impact - over);
                pos = Vector2.Lerp(apex, strike, 0.25f * u + 0.75f * u * u);
                heading = strike - apex;
                float stretch = 0.3f * u;
                sx = 1f - 0.4f * stretch;
                sy = 1f + stretch;
                spin = 90f + u * 200f;
            }
            else if (t < impact + squash)
            {
                float k = Mathf.Sin((t - impact) / squash * Mathf.PI); // squash and recover
                sx = 1f + 0.55f * k;
                sy = 1f - 0.45f * k;
                pos = new Vector2(land.x, land.y + 0.5f * _ballSize * sy);
                spin = 0f;
                if (!_slammed)
                {
                    _slammed = true;
                    if (_effects != null)
                    {
                        _effects.BurstAt(ParticleKind.Dust, WorldOf(land), 1f);
                        _effects.Shake(_perfect ? 0.75f : 0.5f);
                    }
                }
            }
            else if (t < impact + squash + rise + drop)
            {
                // One bounce: up and back down onto the board.
                float a = t - impact - squash;
                float h = 0.2f * bh * (a < rise ? Out(a / rise) : 1f - Mathf.Pow((a - rise) / drop, 2f));
                pos = new Vector2(land.x + 0.06f * bw * Mathf.Clamp01(a / (rise + drop)), land.y + floorLift + h);
                spin = 120f + a * 300f;
            }
            else
            {
                float u = Mathf.Clamp01((t - impact - squash - rise - drop) / settle);
                float k = Mathf.Sin(u * Mathf.PI);
                sx = 1f + 0.25f * k;
                sy = 1f - 0.22f * k;
                pos = new Vector2(land.x + 0.06f * bw, land.y + 0.5f * _ballSize * sy);
                spin = 0f;
            }

            // The impact: a flat shockwave and three dust puffs flying out sideways.
            float age = t - impact;
            Shockwave(_ring, land, 0.15f * bw, 0.7f * bw, age, 0.35f, 0.8f);
            if (_perfect) Shockwave(_ring2, land, 0.1f * bw, 0.5f * bw, age - 0.06f, 0.35f, 0.7f);
            if (age >= 0f)
            {
                for (int i = 0; i < _puff.Length; i++)
                {
                    float dirX = i == 0 ? -1f : (i == 1 ? 1f : 0f);
                    float u = Mathf.Clamp01(age / 0.5f);
                    float size = (0.18f + 0.14f * u) * bw;
                    _puff[i].rectTransform.sizeDelta = new Vector2(size, size);
                    var at = land + new Vector2(dirX * 0.3f * bw * Out(u), 0.02f * bw + (i == 2 ? 0.1f * bw * u : 0f));
                    Pose(_puff[i], at, 1f, 1f, 0f, 0.7f * (1f - u));
                }
            }

            // A streak above the ball along its path while it is slammed down.
            if (t >= over && t < impact)
            {
                float u = (t - over) / (impact - over);
                Streak(_trail[0], pos, heading, 0.6f * bw * u, 0.13f * bw, 0.55f * Window(t, over, over + 0.04f));
            }
            Pose(_ball, pos, sx, sy, spin, alpha);
        }

        // ---- baseball: a big bat sweeps in from the bottom left and sends the ball off the top right ----

        private const float BatLengthShare = 0.58f;  // of the board's width
        private const float BatPivot = 11f / 256f;   // where the hands are on the sprite (the knob)

        private void Baseball(float t)
        {
            float bw = _board.width;
            const float contact = FeedbackPlanner.BatContactSeconds, follow = 0.16f, windFrom = 98f, windTo = -38f;
            var pivot = At(0.13f, 0.16f);
            var hit = pivot + new Vector2(0.47f * bw, 0f);          // the sweet spot, on the swing's horizontal
            var gone = new Vector2(_screen.xMax + 0.35f * bw, _screen.yMax + 0.35f * bw);

            // The bat: swung from pointing up to flat, accelerating into the ball, then following through and fading.
            float angle, batAlpha;
            if (t < contact)
            {
                angle = Mathf.Lerp(windFrom, 0f, Mathf.Pow(t / contact, 1.5f));
                batAlpha = Window(t, 0f, 0.04f);
            }
            else
            {
                angle = Mathf.Lerp(0f, windTo, Out(Window(t, contact, contact + follow)));
                batAlpha = Fade(t, contact + 0.1f, contact + 0.3f);
            }
            Pose(_batOutline, pivot, 1f, 1f, angle, batAlpha);
            Pose(_bat, pivot, 1f, 1f, angle, batAlpha);

            // A swipe behind the barrel while it is moving fast.
            if (t > 0.04f && t < contact + 0.08f)
            {
                float rad = angle * Mathf.Deg2Rad;
                var tip = pivot + BatLengthShare * bw * new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                var tangent = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad)); // clockwise
                float strength = t < contact ? Window(t, 0.04f, 0.14f) : Fade(t, contact, contact + 0.08f);
                Streak(_trail[1], tip, tangent, 0.5f * bw, 0.17f * bw, 0.65f * strength);
            }

            // The ball waits at the sweet spot, then leaves in a high arc.
            if (t < contact)
            {
                float pop = Tween.Evaluate(Ease.OutBack, Window(t, 0f, 0.1f));
                float scale = 0.6f + 0.4f * pop;
                Pose(_ball, hit, scale, scale, 0f, Window(t, 0f, 0.04f));
            }
            else
            {
                if (!_slammed)
                {
                    _slammed = true;
                    if (_effects != null)
                    {
                        _effects.BurstAt(ParticleKind.Burst, WorldOf(hit), 0.8f);
                        _effects.Shake(_perfect ? 0.6f : 0.35f);
                    }
                }
                float flight = Lengths[4] - contact - 0.12f; // out of the screen with time to spare
                float u = Mathf.Clamp01((t - contact) / flight);
                var pos = Flight(hit, gone, u);
                var prev = Flight(hit, gone, Mathf.Max(0f, u - 0.03f));
                float scale = Mathf.Lerp(1.15f, 0.35f, u);
                Streak(_trail[0], pos, pos - prev, 0.45f * bw * Mathf.Lerp(1f, 0.5f, u), 0.14f * bw * scale, 0.7f * Window(t, contact, contact + 0.05f));
                Pose(_ball, pos, scale, scale, -(t - contact) * 1200f, 1f);
            }

            // The contact: a hot flash and a ring where the barrel meets the ball.
            float age = t - contact;
            if (age >= 0f && age < 0.12f)
            {
                float u = age / 0.12f;
                float size = Mathf.Lerp(0.2f, 0.6f, Out(u)) * bw;
                _flash.rectTransform.sizeDelta = new Vector2(size, size);
                Pose(_flash, hit, 1f, 1f, 0f, 0.9f * (1f - u));
            }
            Shockwave(_ring, hit, 0.15f * bw, 0.6f * bw, age, 0.3f, 0.95f);
            if (_perfect) Shockwave(_ring2, hit, 0.1f * bw, 0.8f * bw, age - 0.05f, 0.35f, 0.8f);
        }

        // A point of the layer in world units, for the particles (only the board's middle when the scale is unknown).
        private Vector3 WorldOf(Vector2 local)
        {
            if (_worldPerPixel <= 0f) return _centerWorld;
            var offset = local - _board.center;
            return _centerWorld + new Vector3(offset.x, offset.y, 0f) * _worldPerPixel;
        }

        // Up steeply first, then curving away to the right: a high arc that leaves the screen at the top right.
        private static Vector2 Flight(Vector2 a, Vector2 b, float u) =>
            new Vector2(Mathf.Lerp(a.x, b.x, Mathf.Pow(u, 1.1f)), Mathf.Lerp(a.y, b.y, 1f - Mathf.Pow(1f - u, 1.5f)));
    }
}
