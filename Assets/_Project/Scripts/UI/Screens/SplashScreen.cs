using BlockLeague.Art;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>
    /// Dream Ninja splash (company brief): a grey smoke bomb bursts in the centre and the wordmark sharpens as the
    /// smoke clears, about 2.5 s in total; any tap skips.
    /// </summary>
    public sealed class SplashScreen : UiScreen
    {
        public const float Duration = 2.5f;
        private const int Puffs = 12;
        private const float FlashSeconds = 0.1f;
        private const float SmokeStart = 0.05f;
        private const float SmokeEnd = 1.6f;
        private const float LogoIn = 0.6f;
        private const float LogoFull = 1.2f;
        private const float CrescentIn = 1.2f;
        private const float CrescentFull = 1.45f;
        private const float FadeStart = 2.2f;

        private const float WordmarkWidth = 860f;
        private const float WordmarkHeight = WordmarkWidth * 203f / 1024f; // the 1024x203 wordmark PNG
        // Centre of the red crescent (the dot of the "i") in dreamninja-wordmark-light.svg: x 4568.8..4806.9 and
        // y 150.0..401.1 inside the 6621x1314 viewBox, i.e. (4687.9, 275.6) -> 0.708 across and 0.2097 down from the top.
        // Stored as the offset from the wordmark rect's centre in units of its width and height (y up).
        private static readonly Vector2 CrescentOffset = new Vector2(4687.9f / 6621f - 0.5f, 0.5f - 275.6f / 1314f);
        private const float CrescentSize = 34f; // 251 / 1314 of the wordmark height, a hair larger so it covers the PNG's dot

        /// <summary>
        /// The crescent's bounding box (bottom-left origin, y up) in the pixels of the wordmark PNG, padded by
        /// <paramref name="pad"/>: the area to clear from the PNG so the overlay is the only crescent before 1.2 s.
        /// </summary>
        public static RectInt CrescentPixelBox(int pngWidth, int pngHeight, int pad)
        {
            float k = pngWidth / WordmarkWidth; // PNG pixels per splash unit
            float cx = pngWidth * 0.5f + CrescentOffset.x * WordmarkWidth * k;
            float cy = pngHeight * 0.5f + CrescentOffset.y * WordmarkHeight * k;
            float half = CrescentSize * 0.5f * k + pad;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - half)), x1 = Mathf.Min(pngWidth, Mathf.CeilToInt(cx + half));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - half)), y1 = Mathf.Min(pngHeight, Mathf.CeilToInt(cy + half));
            return new RectInt(x0, y0, x1 - x0, y1 - y0);
        }

        private static readonly Color SmokeColor = new Color(0.62f, 0.62f, 0.6f, 1f);

        private readonly RectTransform[] _puffs = new RectTransform[Puffs];
        private readonly Image[] _puffImages = new Image[Puffs];
        private readonly Vector2[] _drift = new Vector2[Puffs];
        private readonly float[] _maxSize = new float[Puffs];
        private Image _logo;
        private Image _crescent;
        private Image _flash;
        private Image _fade;
        private float _t;
        private Action _done;
        private bool _playing;

        public override bool IsPopup => false;
        public bool IsPlaying => _playing;
        /// <summary>Alpha of the opening white flash (1 at the start, 0 from 0.1 s).</summary>
        public float FlashAlpha => _flash.color.a;
        /// <summary>Alpha of the closing overlay in the Home colour (0 until 2.2 s, 1 at the end).</summary>
        public float FadeAlpha => _fade.color.a;
        /// <summary>The sprite the wordmark image shows (the crescent-free one when the app has it).</summary>
        public Sprite WordmarkSprite => _logo.sprite;
        /// <summary>Scale of the red crescent overlay: 0 until 1.2 s, then pops up and settles at 1.</summary>
        public float CrescentScale => _crescent.rectTransform.localScale.x;

        protected override void Build()
        {
            var art = UiTheme.Art;
            var smoke = art != null ? art.Get(ArtKeys.SplashSmoke) : null;
            for (int i = 0; i < Puffs; i++)
            {
                float angle = i * Mathf.PI * 2f / Puffs;
                _drift[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (220f + 60f * (i % 3));
                _maxSize[i] = 520f + 90f * (i % 4);
                _puffImages[i] = UiFactory.Image(Content, $"Puff{i}", smoke, new Color(SmokeColor.r, SmokeColor.g, SmokeColor.b, 0f));
                _puffImages[i].raycastTarget = false;
                _puffImages[i].enabled = smoke != null; // no sprite: skip the smoke instead of drawing grey squares
                _puffs[i] = (RectTransform)_puffImages[i].transform;
                _puffs[i].anchorMin = _puffs[i].anchorMax = new Vector2(0.5f, 0.5f);
            }

            _logo = UiFactory.Image(Content, "Wordmark", App.splashWordmark != null ? App.splashWordmark : App.wordmark, new Color(1f, 1f, 1f, 0f));
            _logo.raycastTarget = false;
            UiFactory.At(_logo, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(WordmarkWidth, WordmarkHeight));

            var crescent = art != null ? art.Get(ArtKeys.SplashCrescent) : null;
            _crescent = UiFactory.Image(Content, "Crescent", crescent, Color.white);
            _crescent.raycastTarget = false;
            _crescent.enabled = crescent != null;
            UiFactory.At(_crescent, new Vector2(0.5f, 0.5f),
                new Vector2(CrescentOffset.x * WordmarkWidth, CrescentOffset.y * WordmarkHeight), new Vector2(CrescentSize, CrescentSize));

            _flash = Overlay("Flash", Color.white);
            _fade = Overlay("Fade", UiTheme.Background);
        }

        private Image Overlay(string name, Color color)
        {
            var image = UiFactory.Image(Content, name, null, color);
            image.raycastTarget = false;
            UiFactory.Stretch(image.rectTransform);
            return image;
        }

        /// <summary>Back never skips the splash: the launch flow (consent, first game) must run.</summary>
        public override bool OnBack() => true;

        public void Play(Action done)
        {
            _done = done;
            _t = 0f;
            _playing = true;
            App.Router.Show(this);
            Apply();
        }

        /// <summary>Ends the splash now (a tap does this).</summary>
        public void Skip()
        {
            if (!_playing) return;
            _playing = false;
            var done = _done;
            _done = null;
            done?.Invoke();
        }

        /// <summary>Jumps the animation to <paramref name="t"/> seconds without ending it (captures and tests).</summary>
        public void Seek(float t)
        {
            _t = t;
            Apply();
        }

        private void Update()
        {
            if (!_playing) return;
            if (Tapped())
            {
                Skip();
                return;
            }
            _t += Time.deltaTime;
            Apply();
            if (_t >= Duration) Skip();
        }

        private void Apply()
        {
            _flash.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(_t / FlashSeconds));

            float smoke = Mathf.Clamp01((_t - SmokeStart) / (SmokeEnd - SmokeStart));
            float burst = 1f - Mathf.Pow(1f - smoke, 3f); // fast out, slow settle
            bool lit = _t >= SmokeStart;
            for (int i = 0; i < Puffs; i++)
            {
                _puffs[i].anchoredPosition = _drift[i] * burst;
                float size = Mathf.Lerp(80f, _maxSize[i], burst);
                _puffs[i].sizeDelta = new Vector2(size, size);
                _puffImages[i].color = new Color(SmokeColor.r, SmokeColor.g, SmokeColor.b, lit ? 0.75f * (1f - smoke) : 0f);
            }

            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_t - LogoIn) / (LogoFull - LogoIn)));
            _logo.color = new Color(1f, 1f, 1f, eased);
            float scale = Mathf.Lerp(1.15f, 1f, eased);
            _logo.rectTransform.localScale = new Vector3(scale, scale, 1f);

            // The crescent pops 0 -> 1.25 -> 1 over the wordmark's final scale-1 position (the logo is at 1 by LogoFull).
            float pop = Mathf.Clamp01((_t - CrescentIn) / (CrescentFull - CrescentIn));
            float popScale = pop <= 0f ? 0f : pop < 0.6f ? Mathf.Lerp(0f, 1.25f, pop / 0.6f) : Mathf.Lerp(1.25f, 1f, (pop - 0.6f) / 0.4f);
            _crescent.rectTransform.localScale = new Vector3(popScale, popScale, 1f);

            _fade.color = new Color(UiTheme.Background.r, UiTheme.Background.g, UiTheme.Background.b,
                Mathf.Clamp01((_t - FadeStart) / (Duration - FadeStart)));
        }

        private static bool Tapped() =>
            (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
    }
}
