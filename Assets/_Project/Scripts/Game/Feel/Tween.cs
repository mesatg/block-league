using System;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BlockLeague.Game
{
    public enum Ease { Linear, OutCubic, OutBack, InOutSine, OutElastic }

    /// <summary>
    /// Tiny pooled tween runner on unscaled time. Static API: start a tween, get an id, kill by id or by owner.
    /// Entries are pooled, so starting and running tweens does not allocate once the pool has warmed up
    /// (an onDone lambda that captures is the caller's allocation, not the runner's).
    /// A tween whose target was destroyed ends silently.
    /// </summary>
    public sealed class Tween : MonoBehaviour
    {
        private enum Kind { Scale, Move, MoveAnchored, FadeGraphic, FadeSprite, ColorGraphic, ColorSprite }

        private sealed class Entry
        {
            public int Id;
            public bool Active;
            public Kind Kind;
            public Object Target;
            public Vector4 From, To;
            public float Duration, Delay, Elapsed;
            public Ease Ease;
            public bool Started;
            public Action OnDone;
        }

        private static Tween _runner;
        private static Entry[] _entries = new Entry[32];
        private static int _count;       // slots created so far (in use or free)
        private static int _nextId = 1;

        /// <summary>Tweens currently running or waiting for their delay.</summary>
        public static int Active { get; private set; }

        // ---- start ----

        public static int Scale(Transform t, Vector3 to, float seconds, Ease ease, float delay = 0f, Action onDone = null) =>
            Start(Kind.Scale, t, to, seconds, ease, delay, onDone);

        public static int Move(Transform t, Vector3 to, float seconds, Ease ease, float delay = 0f, Action onDone = null) =>
            Start(Kind.Move, t, to, seconds, ease, delay, onDone);

        public static int MoveAnchored(RectTransform t, Vector2 to, float seconds, Ease ease, float delay = 0f, Action onDone = null) =>
            Start(Kind.MoveAnchored, t, to, seconds, ease, delay, onDone);

        public static int Fade(Graphic g, float alpha, float seconds, Ease ease, float delay = 0f, Action onDone = null) =>
            Start(Kind.FadeGraphic, g, new Vector4(0f, 0f, 0f, alpha), seconds, ease, delay, onDone);

        public static int Fade(SpriteRenderer r, float alpha, float seconds, Ease ease, float delay = 0f, Action onDone = null) =>
            Start(Kind.FadeSprite, r, new Vector4(0f, 0f, 0f, alpha), seconds, ease, delay, onDone);

        public static int Color(Graphic g, UnityEngine.Color to, float seconds, Ease ease, float delay = 0f, Action onDone = null) =>
            Start(Kind.ColorGraphic, g, to, seconds, ease, delay, onDone);

        public static int Color(SpriteRenderer r, UnityEngine.Color to, float seconds, Ease ease, float delay = 0f, Action onDone = null) =>
            Start(Kind.ColorSprite, r, to, seconds, ease, delay, onDone);

        // ---- stop ----

        /// <summary>Stops a tween where it is (no completion callback). Unknown or finished ids are ignored.</summary>
        public static void Kill(int id)
        {
            if (id <= 0) return;
            for (int i = 0; i < _count; i++)
            {
                var e = _entries[i];
                if (e.Active && e.Id == id)
                {
                    Release(e);
                    return;
                }
            }
        }

        /// <summary>Stops every tween whose target is the owner or lives on the owner's GameObject.</summary>
        public static void KillAll(Object owner)
        {
            if (owner == null) return;
            var ownerGo = GameObjectOf(owner);
            for (int i = 0; i < _count; i++)
            {
                var e = _entries[i];
                if (!e.Active) continue;
                if (e.Target == null) // destroyed since it started: nothing left to stop
                {
                    Release(e);
                    continue;
                }
                if (e.Target == owner || (ownerGo != null && GameObjectOf(e.Target) == ownerGo)) Release(e);
            }
        }

        /// <summary>Stops everything (tests, scene changes).</summary>
        public static void KillEverything()
        {
            for (int i = 0; i < _count; i++)
                if (_entries[i].Active) Release(_entries[i]);
        }

        /// <summary>Advances all tweens by dt seconds; the runner calls it every frame, tests may call it directly.</summary>
        public static void Step(float dt)
        {
            // Callbacks may start tweens; those wait for the next step.
            int n = _count;
            for (int i = 0; i < n; i++)
            {
                var e = _entries[i];
                if (e.Active) Advance(e, dt);
            }
        }

        private void Update()
        {
            if (Active > 0) Step(Time.unscaledDeltaTime);
        }

        // ---- internals ----

        private static int Start(Kind kind, Object target, Vector4 to, float seconds, Ease ease, float delay, Action onDone)
        {
            if (target == null) return 0;
            EnsureRunner();
            var e = Rent();
            e.Id = _nextId++;
            if (_nextId == int.MaxValue) _nextId = 1;
            e.Kind = kind;
            e.Target = target;
            e.To = to;
            e.Duration = Mathf.Max(0f, seconds);
            e.Delay = Mathf.Max(0f, delay);
            e.Elapsed = 0f;
            e.Ease = ease;
            e.Started = false;
            e.OnDone = onDone;
            e.Active = true;
            Active++;
            return e.Id;
        }

        private static Entry Rent()
        {
            for (int i = 0; i < _count; i++)
                if (!_entries[i].Active) return _entries[i];
            if (_count == _entries.Length) Array.Resize(ref _entries, _entries.Length * 2);
            return _entries[_count++] = new Entry();
        }

        private static void Release(Entry e)
        {
            e.Active = false;
            e.Target = null;
            e.OnDone = null;
            Active--;
        }

        private static void EnsureRunner()
        {
            if (_runner != null) return;
            var go = new GameObject("Tween Runner");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            _runner = go.AddComponent<Tween>();
        }

        private static void Advance(Entry e, float dt)
        {
            if (e.Target == null) // destroyed: end silently
            {
                Release(e);
                return;
            }

            if (e.Delay > 0f)
            {
                e.Delay -= dt;
                if (e.Delay > 0f) return;
                dt = -e.Delay; // time left over after the delay
                e.Delay = 0f;
            }

            if (!e.Started)
            {
                e.From = Read(e);
                e.Started = true;
            }

            e.Elapsed += dt;
            float t = e.Duration <= 0f ? 1f : Mathf.Clamp01(e.Elapsed / e.Duration);
            Write(e, Vector4.LerpUnclamped(e.From, e.To, Evaluate(e.Ease, t)));
            if (t < 1f) return;

            var done = e.OnDone;
            Release(e);
            done?.Invoke();
        }

        private static Vector4 Read(Entry e)
        {
            switch (e.Kind)
            {
                case Kind.Scale: return ((Transform)e.Target).localScale;
                case Kind.Move: return ((Transform)e.Target).position;
                case Kind.MoveAnchored: return ((RectTransform)e.Target).anchoredPosition;
                case Kind.FadeGraphic: return new Vector4(0f, 0f, 0f, ((Graphic)e.Target).color.a);
                case Kind.FadeSprite: return new Vector4(0f, 0f, 0f, ((SpriteRenderer)e.Target).color.a);
                case Kind.ColorGraphic: return ((Graphic)e.Target).color;
                default: return ((SpriteRenderer)e.Target).color;
            }
        }

        private static void Write(Entry e, Vector4 v)
        {
            switch (e.Kind)
            {
                case Kind.Scale: ((Transform)e.Target).localScale = v; break;
                case Kind.Move: ((Transform)e.Target).position = v; break;
                case Kind.MoveAnchored: ((RectTransform)e.Target).anchoredPosition = v; break;
                case Kind.FadeGraphic:
                {
                    var g = (Graphic)e.Target;
                    var c = g.color;
                    c.a = v.w;
                    g.color = c;
                    break;
                }
                case Kind.FadeSprite:
                {
                    var r = (SpriteRenderer)e.Target;
                    var c = r.color;
                    c.a = v.w;
                    r.color = c;
                    break;
                }
                case Kind.ColorGraphic: ((Graphic)e.Target).color = v; break;
                default: ((SpriteRenderer)e.Target).color = v; break;
            }
        }

        private static GameObject GameObjectOf(Object o)
        {
            if (o is GameObject go) return go;
            if (o is Component c) return c.gameObject;
            return null;
        }

        /// <summary>The eased progress for t in 0..1 (OutBack and OutElastic overshoot).</summary>
        public static float Evaluate(Ease ease, float t)
        {
            t = Mathf.Clamp01(t);
            switch (ease)
            {
                case Ease.OutCubic:
                {
                    float u = 1f - t;
                    return 1f - u * u * u;
                }
                case Ease.OutBack:
                {
                    const float c1 = 1.70158f, c3 = c1 + 1f;
                    float u = t - 1f;
                    return 1f + c3 * u * u * u + c1 * u * u;
                }
                case Ease.InOutSine:
                    return -(Mathf.Cos(Mathf.PI * t) - 1f) / 2f;
                case Ease.OutElastic:
                {
                    if (t <= 0f) return 0f;
                    if (t >= 1f) return 1f;
                    const float c4 = 2f * Mathf.PI / 3f;
                    return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
                }
                default:
                    return t;
            }
        }
    }
}
