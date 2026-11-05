using System;
using System.Collections.Generic;
using BlockLeague.Art;
using BlockLeague.Core;
using BlockLeague.Data;
using UnityEngine;

namespace BlockLeague.Game
{
    /// <summary>
    /// Code-built particles, camera shake and screen flash. One pooled ParticleSystem per <see cref="ParticleKind"/>,
    /// drawn with the fx sprites from the game atlas; the total live particles never pass <see cref="FeelConfig.MaxParticles"/>.
    /// Missing sprites skip that kind (one warning at Init). Effects never touch game state; shake always returns the
    /// camera to the exact position it started from.
    /// </summary>
    public sealed class EffectsController : MonoBehaviour
    {
        private static readonly string[][] SpriteNames =
        {
            /* Burst */ new[] { "spark" },
            /* Confetti */ new[] { "confetti_a", "confetti_b", "confetti_c" },
            /* GoldConfetti */ new[] { "confetti_a", "confetti_b", "confetti_c" },
            /* Sparkle */ new[] { "star" },
            /* Dust */ new[] { "dust" },
        };

        // Share of the particle budget per kind (sums to 1).
        private static readonly float[] Share = { 0.4f, 0.25f, 0.2f, 0.1f, 0.05f };

        private static readonly Color Gold = new Color32(0xFF, 0xC5, 0x31, 0xFF);

        private const float ShakeUnits = 0.35f;   // world units of offset at strength 1
        private const float FlashSeconds = 0.35f;
        private const float FlashPeak = 0.55f;

        private FeelConfig _config = new FeelConfig();
        private ArtLibrary _art;
        private Camera _camera;
        private BoardView _board;
        private ParticleSystem[] _systems;
        private int[] _caps;

        private bool _shaking;
        private Vector3 _rest;
        private float _shakeElapsed, _shakeDuration, _shakeAmplitude;

        private SpriteRenderer _flash;
        private float _flashElapsed = -1f;
        private Color _flashTint = Color.white;
        private float _flashPeakNow = FlashPeak, _flashSecondsNow = FlashSeconds;

        /// <summary>Sport colours (by core sport index) the particles are tinted with; set by the app.</summary>
        public IReadOnlyList<Color> SportColors { get; set; }

        /// <summary>Particles alive right now, all kinds together.</summary>
        public int LiveParticles
        {
            get
            {
                if (_systems == null) return 0;
                int live = 0;
                for (int i = 0; i < _systems.Length; i++)
                    if (_systems[i] != null) live += _systems[i].particleCount;
                return live;
            }
        }

        public bool IsShaking => _shaking;

        /// <summary>The screen flash's current colour (clear when none is running).</summary>
        public Color FlashColor => _flash != null && _flash.enabled ? _flash.color : Color.clear;

        /// <param name="art">May be null: particle kinds are then skipped (one warning).</param>
        public void Init(ArtLibrary art, FeelConfig config, Camera worldCamera, BoardView board)
        {
            _art = art;
            _config = config ?? new FeelConfig();
            _camera = worldCamera;
            _board = board;

            int kinds = Enum.GetValues(typeof(ParticleKind)).Length;
            _systems = new ParticleSystem[kinds];
            _caps = new int[kinds];

            var missing = new List<string>();
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
            for (int k = 0; k < kinds; k++)
            {
                var sprites = new List<Sprite>(3);
                foreach (var name in SpriteNames[k])
                {
                    var sprite = art != null ? art.Get(ArtKeys.Fx(name)) : null;
                    if (sprite != null) sprites.Add(sprite);
                    else if (!missing.Contains(name)) missing.Add(name);
                }
                if (sprites.Count == 0 || shader == null) continue;

                _caps[k] = Mathf.Max(1, Mathf.FloorToInt(_config.MaxParticles * Share[k]));
                _systems[k] = BuildSystem((ParticleKind)k, sprites, shader, _caps[k]);
            }

            if (missing.Count > 0 || shader == null)
                Debug.LogWarning("EffectsController: " + (shader == null ? "no particle shader found" : "missing fx sprites (" + string.Join(", ", missing) + ")")
                    + "; the affected particle effects are skipped.");
        }

        private ParticleSystem BuildSystem(ParticleKind kind, List<Sprite> sprites, Shader shader, int cap)
        {
            var go = new GameObject("Particles " + kind);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = cap;
            main.startColor = Color.white;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            colorOverLife.color = new ParticleSystem.MinMaxGradient(fade);

            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Sprites;
            for (int i = 0; i < sprites.Count; i++) sheet.AddSprite(sprites[i]);
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            sheet.cycleCount = 1;

            switch (kind)
            {
                case ParticleKind.Burst:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
                    main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                    Radial(shape);
                    Shrink(ps);
                    break;
                case ParticleKind.Confetti:
                case ParticleKind.GoldConfetti:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.7f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
                    main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                    main.gravityModifier = 1.4f;
                    shape.shapeType = ParticleSystemShapeType.Cone;
                    shape.angle = 35f;
                    shape.radius = 0.05f;
                    shape.rotation = new Vector3(-90f, 0f, 0f); // cone points up in the 2D view
                    var spin = ps.rotationOverLifetime;
                    spin.enabled = true;
                    spin.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
                    break;
                case ParticleKind.Sparkle:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
                    main.gravityModifier = -0.15f;
                    Radial(shape);
                    Shrink(ps);
                    break;
                default: // Dust
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
                    Radial(shape);
                    break;
            }

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortingOrder = 20;
            var material = new Material(shader) { name = "Fx " + kind, mainTexture = sprites[0].texture };
            renderer.sharedMaterial = material;

            ps.Play();
            return ps;
        }

        private static void Radial(ParticleSystem.ShapeModule shape)
        {
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.05f;
            shape.radiusThickness = 1f;
            shape.arc = 360f;
            shape.rotation = Vector3.zero;
        }

        private static void Shrink(ParticleSystem ps)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));
        }

        // ---- particles ----

        /// <summary>Emits along the given lines (cell by cell); with no lines it bursts from the middle of the board.</summary>
        public void Burst(ParticleKind kind, float strength, IReadOnlyList<Line> lines, int sport)
        {
            var ps = SystemOf(kind);
            if (ps == null) return;
            strength = Mathf.Clamp01(strength);

            if (lines == null || lines.Count == 0 || _board == null || _board.Columns == 0)
            {
                BurstAt(kind, CenterOfBoard(), strength, sport);
                return;
            }

            int perCell = PerCell(kind, strength);
            int budget = Room(ps, kind);
            var color = ColorFor(kind, sport);
            for (int i = 0; i < lines.Count && budget > 0; i++)
            {
                var line = lines[i];
                int length = line.IsRow ? _board.Columns : _board.Rows;
                for (int j = 0; j < length && budget > 0; j++)
                {
                    var cell = line.IsRow ? new CellPos(j, line.Index) : new CellPos(line.Index, j);
                    int n = Mathf.Min(perCell, budget);
                    Emit(ps, _board.CellToWorld(cell), color, n);
                    budget -= n;
                }
            }
        }

        public void BurstAt(ParticleKind kind, Vector3 world, float strength) => BurstAt(kind, world, strength, -1);

        /// <summary>A small burst for one board cell in the colour of the sport that was there (the clear wave calls it cell by cell).</summary>
        public void BurstCell(ParticleKind kind, Vector3 world, float strength, int sport)
        {
            var ps = SystemOf(kind);
            if (ps == null) return;
            int n = Mathf.Min(PerCell(kind, Mathf.Clamp01(strength)) * 2, Room(ps, kind));
            Emit(ps, world, ColorFor(kind, sport), n);
        }

        private void BurstAt(ParticleKind kind, Vector3 world, float strength, int sport)
        {
            var ps = SystemOf(kind);
            if (ps == null) return;
            int n = Mathf.Min(Mathf.RoundToInt(Mathf.Lerp(10f, 40f, Mathf.Clamp01(strength))), Room(ps, kind));
            Emit(ps, world, ColorFor(kind, sport), n);
        }

        private ParticleSystem SystemOf(ParticleKind kind)
        {
            int k = (int)kind;
            return _systems != null && k >= 0 && k < _systems.Length ? _systems[k] : null;
        }

        private static int PerCell(ParticleKind kind, float strength)
        {
            switch (kind)
            {
                case ParticleKind.Burst: return Mathf.RoundToInt(Mathf.Lerp(1f, 3f, strength));
                case ParticleKind.Confetti: return Mathf.RoundToInt(Mathf.Lerp(2f, 4f, strength));
                case ParticleKind.GoldConfetti: return Mathf.RoundToInt(Mathf.Lerp(3f, 5f, strength));
                default: return Mathf.RoundToInt(Mathf.Lerp(1f, 2f, strength));
            }
        }

        /// <summary>How many more particles of this kind may start: limited by the kind's share and by the total cap.</summary>
        private int Room(ParticleSystem ps, ParticleKind kind)
        {
            int ownRoom = _caps[(int)kind] - ps.particleCount;
            int totalRoom = _config.MaxParticles - LiveParticles;
            return Mathf.Max(0, Mathf.Min(ownRoom, totalRoom));
        }

        private static void Emit(ParticleSystem ps, Vector3 world, Color color, int count)
        {
            if (count <= 0) return;
            var p = new ParticleSystem.EmitParams
            {
                position = world,
                applyShapeToPosition = true,
                startColor = color,
            };
            ps.Emit(p, count);
        }

        private Color ColorFor(ParticleKind kind, int sport)
        {
            if (kind == ParticleKind.GoldConfetti) return Gold;
            var colors = SportColors;
            if (colors != null && sport >= 0 && sport < colors.Count)
            {
                var c = colors[sport];
                c.a = 1f;
                return c;
            }
            return kind == ParticleKind.Sparkle ? Gold : Color.white;
        }

        private Vector3 CenterOfBoard()
        {
            if (_board != null && _board.Columns > 0)
                return _board.Origin + new Vector3(_board.Columns / 2f, _board.Rows / 2f, 0f);
            return _camera != null ? new Vector3(_camera.transform.position.x, _camera.transform.position.y, 0f) : Vector3.zero;
        }

        // ---- shake and flash ----

        /// <summary>Shakes the camera; strength is 0..1. A shake in progress is kept at the stronger of the two.</summary>
        public void Shake(float strength)
        {
            if (_camera == null || strength <= 0f) return;
            strength = Mathf.Clamp01(strength);
            if (!_shaking) _rest = _camera.transform.position;
            float current = _shaking ? _shakeAmplitude * Mathf.Pow(1f - Mathf.Clamp01(_shakeElapsed / _shakeDuration), 2f) : 0f;
            _shakeAmplitude = Mathf.Max(current, strength);
            _shakeDuration = 0.25f + 0.2f * strength;
            _shakeElapsed = 0f;
            _shaking = true;
        }

        /// <summary>The tint of a Perfect's flash.</summary>
        public static readonly Color GoldFlash = new Color32(0xFF, 0xC8, 0x3A, 0xFF);

        /// <summary>A short white flash over the whole view.</summary>
        public void Flash() => Flash(Color.white, 1f);

        /// <summary>A short flash over the whole view in the given tint.</summary>
        /// <param name="strength">0..1: scales the peak (0.55 at 1) and the length (0.35 s at 1, about 0.19 s at 0.35).</param>
        public void Flash(Color tint, float strength = 1f)
        {
            if (_camera == null) return;
            if (_flash == null) BuildFlash();
            strength = Mathf.Clamp01(strength);
            _flashTint = tint;
            _flashPeakNow = FlashPeak * strength;
            _flashSecondsNow = 0.1f + 0.25f * strength;
            _flashElapsed = 0f;
            _flash.enabled = true;
            SetFlashAlpha(_flashPeakNow);
        }

        private void BuildFlash()
        {
            var sprite = _art != null ? _art.Get(ArtKeys.Fx("flash")) : null;
            sprite = sprite != null ? sprite : PlaceholderSprites.Square;
            var go = new GameObject("Flash");
            go.transform.SetParent(_camera.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 1f);
            _flash = go.AddComponent<SpriteRenderer>();
            _flash.sprite = sprite;
            _flash.sortingOrder = 100;
            _flash.enabled = false;
            float height = _camera.orthographicSize * 2f;
            float width = height * _camera.aspect;
            float size = Mathf.Max(width, height) * 1.5f; // a round glow from the middle, not a disc stretched to the screen's shape
            ArtSprites.FitTo(_flash, size, size);
        }

        private void SetFlashAlpha(float alpha) => _flash.color = new Color(_flashTint.r, _flashTint.g, _flashTint.b, alpha);

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (_shaking)
            {
                _shakeElapsed += dt;
                if (_shakeElapsed >= _shakeDuration)
                {
                    EndShake();
                }
                else
                {
                    float fall = 1f - _shakeElapsed / _shakeDuration;
                    float amp = _shakeAmplitude * fall * fall * ShakeUnits;
                    _camera.transform.position = _rest + new Vector3(UnityEngine.Random.Range(-amp, amp), UnityEngine.Random.Range(-amp, amp), 0f);
                }
            }

            if (_flashElapsed >= 0f && _flash != null)
            {
                _flashElapsed += dt;
                if (_flashElapsed >= _flashSecondsNow) EndFlash();
                else SetFlashAlpha(_flashPeakNow * (1f - _flashElapsed / _flashSecondsNow));
            }
        }

        private void EndShake()
        {
            _shaking = false;
            if (_camera != null) _camera.transform.position = _rest;
        }

        private void EndFlash()
        {
            _flashElapsed = -1f;
            if (_flash != null) _flash.enabled = false;
        }

        /// <summary>Clears every particle, ends shake and flash at once (camera back at rest).</summary>
        public void StopAll()
        {
            if (_systems != null)
                foreach (var ps in _systems)
                    if (ps != null) ps.Clear(true);
            if (_shaking) EndShake();
            EndFlash();
        }

        private void OnDisable()
        {
            if (_shaking) EndShake();
        }
    }
}
