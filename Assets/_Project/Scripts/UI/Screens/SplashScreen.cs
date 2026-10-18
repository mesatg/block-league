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
        private const float SmokeSeconds = 1.6f;
        private const float LogoIn = 0.6f;
        private const float LogoFull = 2.0f;

        private readonly RectTransform[] _puffs = new RectTransform[Puffs];
        private readonly Image[] _puffImages = new Image[Puffs];
        private readonly Vector2[] _drift = new Vector2[Puffs];
        private readonly float[] _maxSize = new float[Puffs];
        private Image _logo;
        private float _t;
        private Action _done;
        private bool _playing;

        public override bool IsPopup => false;
        public bool IsPlaying => _playing;

        protected override void Build()
        {
            var smoke = SoftCircle();
            for (int i = 0; i < Puffs; i++)
            {
                float angle = i * Mathf.PI * 2f / Puffs;
                _drift[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (220f + 60f * (i % 3));
                _maxSize[i] = 520f + 90f * (i % 4);
                _puffImages[i] = UiFactory.Image(Content, $"Puff{i}", smoke, new Color(0.62f, 0.62f, 0.6f, 0f));
                _puffImages[i].raycastTarget = false;
                _puffs[i] = (RectTransform)_puffImages[i].transform;
                _puffs[i].anchorMin = _puffs[i].anchorMax = new Vector2(0.5f, 0.5f);
            }

            _logo = UiFactory.Image(Content, "Wordmark", App.wordmark, new Color(1f, 1f, 1f, 0f));
            _logo.raycastTarget = false;
            UiFactory.At(_logo, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 300));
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
            float smoke = Mathf.Clamp01(_t / SmokeSeconds);
            float burst = 1f - Mathf.Pow(1f - smoke, 3f); // fast out, slow settle
            for (int i = 0; i < Puffs; i++)
            {
                _puffs[i].anchoredPosition = _drift[i] * burst;
                float size = Mathf.Lerp(80f, _maxSize[i], burst);
                _puffs[i].sizeDelta = new Vector2(size, size);
                _puffImages[i].color = new Color(0.62f, 0.62f, 0.6f, 0.75f * (1f - smoke));
            }

            float logo = Mathf.Clamp01((_t - LogoIn) / (LogoFull - LogoIn));
            float eased = Mathf.SmoothStep(0f, 1f, logo);
            _logo.color = new Color(1f, 1f, 1f, eased);
            float scale = Mathf.Lerp(1.15f, 1f, eased);
            _logo.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }

        private static bool Tapped() =>
            (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);

        /// <summary>A white disc with a soft edge, generated once, for the smoke puffs.</summary>
        private static Sprite SoftCircle()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "SmokePuff", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float r = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                byte a = (byte)(255 * Mathf.Clamp01(1f - Mathf.SmoothStep(0.55f, 1f, d)));
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
