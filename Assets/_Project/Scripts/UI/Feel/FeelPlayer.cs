using System;
using System.Collections.Generic;
using BlockLeague.Core;
using BlockLeague.Game;
using UnityEngine;

namespace BlockLeague.UI
{
    /// <summary>Text, praise, sport celebration and fly-up feel (Plan 5B Task 7).</summary>
    public interface ICelebrationFeel
    {
        /// <summary>Called when the cue is due: the cue's Delay has already been waited out by the FeelPlayer.</summary>
        void Play(in FeedbackCue cue);

        /// <summary>Stop everything and leave nothing on screen.</summary>
        void Clear();
    }

    /// <summary>
    /// Schedules the planner's feedback cues and routes each one: sounds to the <see cref="AudioController"/>, haptics to the
    /// haptics gate, particles / shake / flash to the <see cref="EffectsController"/>, board motion to <see cref="Animator"/>
    /// and texts to <see cref="Celebrations"/>. Cues never touch game state; a cue whose target is not registered is skipped.
    /// </summary>
    public sealed class FeelPlayer : MonoBehaviour
    {
        private struct Pending
        {
            public FeedbackCue Cue;
            public float Due;
            public bool OnScreen;
        }

        private AppRoot _app;
        private FeelConfig _config = new FeelConfig();
        private AudioController _audio;
        private EffectsController _effects;
        private IHapticsService _haptics;
        private string[] _celebrations = Array.Empty<string>();
        private GameController _game;
        private ScreenRouter _router;
        private readonly List<Pending> _pending = new List<Pending>(64);
        private readonly List<FeedbackCue> _due = new List<FeedbackCue>(16);
        private readonly List<bool> _dueOnScreen = new List<bool>(16);

        /// <summary>Board bounce and clear waves (Task 6); null until registered.</summary>
        public IBoardFeel Animator { get; set; }

        /// <summary>Texts, sport celebration and fly-ups (Task 7); null until registered.</summary>
        public ICelebrationFeel Celebrations { get; set; }

        /// <summary>Cues waiting for their delay.</summary>
        public int PendingCount => _pending.Count;

        public void Init(AppRoot app, FeelConfig config, AudioController audio, EffectsController effects, IHapticsService haptics)
        {
            Unsubscribe();
            _app = app;
            _config = config ?? new FeelConfig();
            _audio = audio;
            _effects = effects;
            _haptics = haptics;
            _game = app != null ? app.Game : null;
            _router = app != null ? app.Router : null;
            if (_game == null) return;

            var sports = _game.mode.sports;
            _celebrations = new string[sports.Length];
            for (int i = 0; i < sports.Length; i++) _celebrations[i] = sports[i].celebration;

            _game.MoveFeedback += OnMoveFeedback;
            _game.Revived += OnRevived;
            _game.NoSpace += OnNoSpace;
            _game.GameStarted += CancelAll;
            _game.GameFinished += OnGameFinished;
            _game.dragController.PickedUp += OnPickedUp;
            _game.dragController.DropRejected += OnDropRejected;
            if (_router != null) _router.Changed += OnRouterChanged;
        }

        private void OnDestroy() => Unsubscribe();

        private void Unsubscribe()
        {
            if (_game != null)
            {
                _game.MoveFeedback -= OnMoveFeedback;
                _game.Revived -= OnRevived;
                _game.NoSpace -= OnNoSpace;
                _game.GameStarted -= CancelAll;
                _game.GameFinished -= OnGameFinished;
                if (_game.dragController != null)
                {
                    _game.dragController.PickedUp -= OnPickedUp;
                    _game.dragController.DropRejected -= OnDropRejected;
                }
            }
            if (_router != null) _router.Changed -= OnRouterChanged;
            _game = null;
            _router = null;
        }

        // ---- game events ----

        private void OnMoveFeedback(MoveContext move)
        {
            // The last move of a game ends the session before it reports the move; the results screen is already up.
            // Its sounds and haptics still play; the visual cues would only draw over Results.
            Play(FeedbackPlanner.ForMove(move.Outcome, _config, _celebrations), move.Before, soundAndHapticOnly: !_game.IsVisible);
        }

        private void OnRevived(Board before, IReadOnlyList<Line> lines)
        {
            CancelAll(); // a revive interrupts whatever the last move left running
            Play(FeedbackPlanner.ForRevive(lines), before);
        }

        private void OnNoSpace() => Play(FeedbackPlanner.ForNoSpace());

        private void OnPickedUp(int slot) => Play(FeedbackPlanner.ForPickUp());

        private void OnDropRejected(int slot) => Play(FeedbackPlanner.ForInvalidDrop());

        // The game-over sound (NoSpace) plays in the same call that ends the game; it must not be cut.
        private void OnGameFinished(GameResult result) => Cancel(stopSounds: false);

        private void OnRouterChanged()
        {
            if (_app != null && _router != null && _app.Pause != null && _router.TopPopup == _app.Pause) CancelAll();
        }

        // ---- playing ----

        /// <summary>Plays cues now or after their delay. <paramref name="before"/> is the board before the move, for the clear wave.</summary>
        /// <param name="onScreen">Particle cues become screen confetti instead of world particles (a screen covers the world, e.g. Results).</param>
        public void Play(IReadOnlyList<FeedbackCue> cues, Board before = null, bool soundAndHapticOnly = false, bool onScreen = false)
        {
            if (cues == null) return;
            float now = Time.unscaledTime;
            float waveBurst = Animator != null && !soundAndHapticOnly ? WaveBurstStrength(cues) : 0f;
            for (int i = 0; i < cues.Count; i++)
            {
                var cue = cues[i];
                if (soundAndHapticOnly && cue.Kind != CueKind.Sound && cue.Kind != CueKind.Haptic) continue;
                if (cue.Kind == CueKind.BoardWave)
                {
                    // The animator needs the pre-move board, which is only valid right now, and handles the delay itself.
                    Animator?.Wave(before, cue.Lines, cue.Delay, waveBurst);
                }
                else if (waveBurst > 0f && IsLineBurst(cue))
                {
                    // The animator bursts each cell as its wave reaches it.
                }
                else if (cue.Delay <= 0f)
                {
                    Route(in cue, onScreen);
                }
                else
                {
                    _pending.Add(new Pending { Cue = cue, Due = now + cue.Delay, OnScreen = onScreen });
                }
            }
        }

        private static bool IsLineBurst(in FeedbackCue cue) =>
            cue.Kind == CueKind.Particles && cue.Particles == ParticleKind.Burst && cue.Lines != null && cue.Lines.Count > 0;

        /// <summary>Strength of the move's line Burst cue when the same cues also hold a board wave, else 0.</summary>
        private static float WaveBurstStrength(IReadOnlyList<FeedbackCue> cues)
        {
            bool wave = false;
            float strength = 0f;
            for (int i = 0; i < cues.Count; i++)
            {
                if (cues[i].Kind == CueKind.BoardWave) wave = true;
                else if (IsLineBurst(cues[i])) strength = Mathf.Max(strength, cues[i].Strength);
            }
            return wave ? strength : 0f;
        }

        /// <summary>Plays cues over a screen that covers the game world (Results): particle cues become screen confetti.</summary>
        public void PlayOnScreen(IReadOnlyList<FeedbackCue> cues) => Play(cues, null, false, onScreen: true);

        /// <summary>The coin moment: <paramref name="amount"/> coins fly from <paramref name="from"/> to the coin pill, with the coin sound and buzz.</summary>
        public void PlayCoins(int amount, RectTransform from)
        {
            if (amount <= 0) return;
            if (Celebrations is CelebrationPlayer player) player.CoinOrigin = from;
            Play(FeedbackPlanner.ForCoins(amount));
        }

        private void Update()
        {
            if (_pending.Count == 0) return;
            float now = Time.unscaledTime;

            // Collect first: a routed cue may cancel or add cues.
            _due.Clear();
            _dueOnScreen.Clear();
            int keep = 0;
            for (int i = 0; i < _pending.Count; i++)
            {
                var p = _pending[i];
                if (p.Due <= now)
                {
                    _due.Add(p.Cue);
                    _dueOnScreen.Add(p.OnScreen);
                }
                else
                {
                    _pending[keep++] = p;
                }
            }
            _pending.RemoveRange(keep, _pending.Count - keep);

            for (int i = 0; i < _due.Count; i++)
            {
                var cue = _due[i];
                Route(in cue, _dueOnScreen[i]);
            }
        }

        private void Route(in FeedbackCue cue, bool onScreen = false)
        {
            switch (cue.Kind)
            {
                case CueKind.Sound:
                    if (_audio != null) _audio.Play(cue.Sound, cue.Value);
                    break;
                case CueKind.Haptic:
                    Buzz(cue.Haptic);
                    break;
                case CueKind.Particles:
                    if (onScreen) Celebrations?.Play(in cue);
                    else if (_effects != null) _effects.Burst(cue.Particles, cue.Strength, cue.Lines, cue.Sport);
                    break;
                case CueKind.Shake:
                    if (_effects != null) _effects.Shake(cue.Strength);
                    break;
                case CueKind.Flash:
                    if (_effects != null) _effects.Flash(cue.Value == FeedbackCue.FlashGold ? EffectsController.GoldFlash : Color.white, cue.Strength);
                    break;
                case CueKind.PlaceBounce:
                    Animator?.Bounce();
                    break;
                case CueKind.BoardWave:
                    break; // handled in Play with the pre-move board
                default: // texts, sport celebration, score and coin fly-ups
                    Celebrations?.Play(in cue);
                    break;
            }
        }

        private void Buzz(HapticKind kind)
        {
            if (_haptics == null) return;
            switch (kind)
            {
                case HapticKind.Light: _haptics.Light(); break;
                case HapticKind.Medium: _haptics.Medium(); break;
                default: _haptics.Success(); break;
            }
        }

        /// <summary>Drops pending cues and stops everything that is running (new game, Home, Pause, game end).</summary>
        public void CancelAll() => Cancel(stopSounds: true);

        // Backgrounding drops what was queued, so stale cues (their delays keep running on real time) never fire after the resume.
        private void OnApplicationPause(bool paused)
        {
            if (paused) CancelAll();
        }

        private void Cancel(bool stopSounds)
        {
            _pending.Clear();
            if (stopSounds && _audio != null) _audio.StopEffects();
            if (_effects != null) _effects.StopAll();
            Animator?.Clear();
            Celebrations?.Clear();
        }
    }
}
