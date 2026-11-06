using System;
using BlockLeague.Core;
using BlockLeague.Data;
using UnityEngine;

namespace BlockLeague.Game
{
    /// <summary>
    /// Pooled sound effects plus one music loop. Sound gates every effect, Music the loop; music ducks under popups and
    /// is silent while the app is paused. Missing clips are skipped with one warning per id (the optional
    /// announcer voices are skipped silently and duck the music while they speak). Play is cheap and does not allocate after Init.
    /// </summary>
    public sealed class AudioController : MonoBehaviour
    {
        private SoundLibrary _library;
        private Func<bool> _soundOn;
        private Func<bool> _musicOn;
        private float _duck = 0.4f;

        private AudioSource[] _voices;
        private float[] _voiceEnd;     // unscaled time at which each voice finishes
        private long[] _voiceStart;    // start order, for reusing the oldest
        private int[] _lastFrame;      // per sound id: the frame it last started in
        private bool[] _warned;
        private int[] _accepted;       // per sound id: how many plays passed the gates (for tests and diagnostics)
        private long _sequence;
        private const float CrossfadeSeconds = 0.6f;
        // Two music sources: [0] holds the menu loop (Music), [1] the in-game loop (MusicGame). Only the wanted one is audible except
        // during a crossfade, and each plays only while it is audible.
        private readonly AudioSource[] _music = new AudioSource[2];
        private readonly bool[] _trackPlaying = new bool[2];
        private readonly float[] _mix = new float[2];
        private bool _gameplay;
        private int _musicStarts;
        private bool _wantMusic;
        private bool _ducked;
        private bool _appPaused;
        private int _suspendCount;     // full-screen ads showing (iOS raises no pause event for them); overlapping ads count up
        private bool _suspended => _suspendCount > 0;
        private float _voiceDuckUntil;  // unscaled time until which an announcer voice keeps the music ducked

        public int ActiveVoices
        {
            get
            {
                if (_voices == null) return 0;
                float now = Time.unscaledTime;
                int count = 0;
                for (int i = 0; i < _voices.Length; i++)
                    if (_voiceEnd[i] > now) count++;
                return count;
            }
        }

        public bool MusicPlaying => _trackPlaying[0] || _trackPlaying[1];

        /// <summary>The track that is wanted now: <see cref="SoundId.MusicGame"/> during gameplay, <see cref="SoundId.Music"/> everywhere else.</summary>
        public SoundId MusicTrack => _gameplay ? SoundId.MusicGame : SoundId.Music;

        /// <summary>The clip of the wanted track while it plays, else null.</summary>
        public AudioClip MusicClip => _music[_gameplay ? 1 : 0] != null && _trackPlaying[_gameplay ? 1 : 0] ? _music[_gameplay ? 1 : 0].clip : null;

        /// <summary>How many times a music track was started from the beginning (switching back and forth counts, repeating a request does not).</summary>
        public int MusicStarts => _musicStarts;

        /// <summary>True while a crossfade between the two tracks is running.</summary>
        public bool Crossfading => _trackPlaying[0] && _trackPlaying[1];

        /// <summary>The music source's current volume (the clip's level times the duck).</summary>
        public float MusicVolume => _music[_gameplay ? 1 : 0] != null ? _music[_gameplay ? 1 : 0].volume : 0f;

        public void Init(SoundLibrary library, Func<bool> soundOn, Func<bool> musicOn, FeelConfig config)
        {
            _library = library;
            _soundOn = soundOn ?? (() => true);
            _musicOn = musicOn ?? (() => true);
            config = config ?? new FeelConfig();
            _duck = config.MusicDuck;

            int count = Mathf.Max(1, config.MaxVoices);
            _voices = new AudioSource[count];
            _voiceEnd = new float[count];
            _voiceStart = new long[count];
            for (int i = 0; i < count; i++) _voices[i] = NewSource("Voice " + i, false);
            int ids = Enum.GetValues(typeof(SoundId)).Length;
            _lastFrame = new int[ids];
            _warned = new bool[ids];
            _accepted = new int[ids];
            for (int i = 0; i < ids; i++) _lastFrame[i] = -1;
            _music[0] = NewSource("Music", true);
            _music[1] = NewSource("Music Game", true);
        }

        private AudioSource NewSource(string sourceName, bool loop)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            return source;
        }

        /// <summary>Plays a sound; for <see cref="SoundId.Combo"/> value is the combo step.</summary>
        public void Play(SoundId id, int value = 0)
        {
            if (_voices == null || _appPaused || _suspended || id == SoundId.Music || id == SoundId.MusicGame || !_soundOn()) return;
            int key = (int)id;
            int frame = Time.frameCount;
            if (_lastFrame[key] == frame) return;
            _accepted[key]++;

            var clip = id == SoundId.Combo ? _library?.ComboNote(value) : _library?.Pick(id);
            bool announcer = id >= SoundId.VoiceGoal && id <= SoundId.VoiceNewBest; // SoundRecipes.IsVoice
            if (clip == null)
            {
                if (!announcer) Warn(id); // the voices are optional: no recording yet is not a problem
                return;
            }
            _lastFrame[key] = frame;

            int slot = FreeVoice();
            var source = _voices[slot];
            source.Stop();
            source.clip = clip;
            source.volume = _library.Volume(id);
            source.Play();
            _voiceEnd[slot] = Time.unscaledTime + clip.length;
            _voiceStart[slot] = ++_sequence;
            if (announcer)
            {
                _voiceDuckUntil = Mathf.Max(_voiceDuckUntil, Time.unscaledTime + clip.length); // a short word must not end a longer one's duck
                ApplyMusicVolume();
            }
        }

        private void Update()
        {
            if (_voiceDuckUntil > 0f && Time.unscaledTime >= _voiceDuckUntil)
            {
                _voiceDuckUntil = 0f;
                ApplyMusicVolume();
            }
            if (Crossfading) StepCrossfade(Time.unscaledDeltaTime);
        }

        // Moves each track's mix toward 1 (the wanted one) or 0 (the other); the outgoing source stops once it is silent.
        private void StepCrossfade(float dt)
        {
            float step = dt / CrossfadeSeconds;
            for (int i = 0; i < 2; i++)
            {
                if (!_trackPlaying[i]) continue;
                bool wanted = (i == 1) == _gameplay;
                _mix[i] = wanted ? Mathf.Min(1f, _mix[i] + step) : Mathf.Max(0f, _mix[i] - step);
                if (!wanted && _mix[i] <= 0f)
                {
                    _music[i].Stop();
                    _trackPlaying[i] = false;
                }
            }
            ApplyMusicVolume();
        }

        /// <summary>How many plays of this sound passed the Sound setting, the pause and the one-per-frame rule (a missing clip still counts).</summary>
        public int AcceptedCount(SoundId id) => _accepted != null ? _accepted[(int)id] : 0;

        private int FreeVoice()
        {
            float now = Time.unscaledTime;
            int oldest = 0;
            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voiceEnd[i] <= now) return i;
                if (_voiceStart[i] < _voiceStart[oldest]) oldest = i;
            }
            return oldest;
        }

        private void Warn(SoundId id)
        {
            if (_warned[(int)id]) return;
            _warned[(int)id] = true;
            Debug.LogWarning($"AudioController: no clip for sound '{id}', cue skipped.");
        }

        /// <summary>Asks for the music loop; it plays only while Music is on and the app is not paused.</summary>
        public void SetMusic(bool playing)
        {
            _wantMusic = playing;
            Refresh();
        }

        public void SetDucked(bool ducked)
        {
            _ducked = ducked;
            ApplyMusicVolume();
        }

        /// <summary>Re-reads the Sound/Music settings (call after a toggle).</summary>
        public void ApplySettings()
        {
            if (_voices != null && !_soundOn()) StopVoices();
            Refresh();
        }

        public void SetAppPaused(bool paused)
        {
            if (_appPaused == paused) return;
            _appPaused = paused;
            if (paused && _voices != null) StopVoices();
            Refresh();
        }

        private void OnApplicationPause(bool paused) => SetAppPaused(paused);

        /// <summary>How many times <see cref="SuspendAudio"/> was called (for tests and diagnostics).</summary>
        public int SuspendCalls { get; private set; }

        public bool IsSuspended => _suspendCount > 0;

        /// <summary>
        /// Silences everything while a full-screen ad is showing (separate from the app pause, which the ad SDK may never raise).
        /// Calls nest: the audio comes back, per the Music setting, only when every suspend has been resumed.
        /// </summary>
        public void SuspendAudio()
        {
            SuspendCalls++;
            _suspendCount++;
            if (_suspendCount != 1) return;
            if (_voices != null) StopVoices();
            Refresh();
        }

        public void ResumeAudio()
        {
            if (_suspendCount == 0) return;
            _suspendCount--;
            if (_suspendCount == 0) Refresh();
        }

        /// <summary>Stops every effect sound that is playing (an interruption: Home, Pause, Restart); the music keeps playing.</summary>
        public void StopEffects()
        {
            if (_voices != null) StopVoices();
        }

        private void StopVoices()
        {
            if (_voiceDuckUntil > 0f)
            {
                _voiceDuckUntil = 0f;
                ApplyMusicVolume();
            }
            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i].Stop();
                _voiceEnd[i] = 0f;
            }
        }

        /// <summary>Chooses the in-game loop (true) or the menu loop (false). A change crossfades; repeating the current choice does nothing.</summary>
        public void SetGameplayMusic(bool gameplay)
        {
            if (_gameplay == gameplay) return;
            _gameplay = gameplay;
            Refresh();
        }

        private void Refresh()
        {
            if (_music[0] == null) return;
            bool should = _wantMusic && !_appPaused && !_suspended && _musicOn();
            if (!should)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (!_trackPlaying[i]) continue;
                    _music[i].Stop();
                    _trackPlaying[i] = false;
                }
            }
            else
            {
                int want = _gameplay ? 1 : 0;
                if (!_trackPlaying[want])
                {
                    var id = want == 1 ? SoundId.MusicGame : SoundId.Music;
                    var clip = _library?.Pick(id);
                    if (clip == null)
                    {
                        Warn(id);
                    }
                    else
                    {
                        // Fade in only when the other track is still sounding; otherwise start at full level.
                        _mix[want] = _trackPlaying[1 - want] ? 0f : 1f;
                        _music[want].clip = clip;
                        _music[want].volume = 0f;
                        _music[want].Play();
                        _trackPlaying[want] = true;
                        _musicStarts++;
                    }
                }
                // A track the player asked for again while it was fading out simply fades back in.
                if (!_trackPlaying[1 - want]) _mix[1 - want] = 0f;
            }
            ApplyMusicVolume();
        }

        private void ApplyMusicVolume()
        {
            if (_music[0] == null) return;
            float duck = _ducked || _voiceDuckUntil > 0f ? _duck : 1f;
            for (int i = 0; i < 2; i++)
            {
                float level = _library != null ? _library.Volume(i == 1 ? SoundId.MusicGame : SoundId.Music) : 1f;
                _music[i].volume = level * duck * (_trackPlaying[i] ? _mix[i] : 1f);
            }
        }
    }
}
