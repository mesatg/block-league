using System;
using BlockLeague.Core;
using BlockLeague.Data;
using UnityEngine;

namespace BlockLeague.Game
{
    /// <summary>
    /// Pooled sound effects plus one music loop. Sound gates every effect, Music the loop; music ducks under popups and
    /// is silent while the app is paused. Missing clips are skipped with one warning per id. Play is cheap and does not
    /// allocate after Init.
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
        private AudioSource _music;
        private bool _wantMusic;
        private bool _ducked;
        private bool _appPaused;
        private bool _musicPlaying;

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

        public bool MusicPlaying => _musicPlaying;

        /// <summary>The music source's current volume (the clip's level times the duck).</summary>
        public float MusicVolume => _music != null ? _music.volume : 0f;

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
            _music = NewSource("Music", true);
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
            if (_voices == null || _appPaused || id == SoundId.Music || !_soundOn()) return;
            int key = (int)id;
            int frame = Time.frameCount;
            if (_lastFrame[key] == frame) return;
            _accepted[key]++;

            var clip = id == SoundId.Combo ? _library?.ComboNote(value) : _library?.Pick(id);
            if (clip == null)
            {
                Warn(id);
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

        /// <summary>Stops every effect sound that is playing (an interruption: Home, Pause, Restart); the music keeps playing.</summary>
        public void StopEffects()
        {
            if (_voices != null) StopVoices();
        }

        private void StopVoices()
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i].Stop();
                _voiceEnd[i] = 0f;
            }
        }

        private void Refresh()
        {
            if (_music == null) return;
            bool should = _wantMusic && !_appPaused && _musicOn();
            if (should && !_musicPlaying)
            {
                var clip = _library?.Pick(SoundId.Music);
                if (clip == null)
                {
                    Warn(SoundId.Music);
                    return;
                }
                _music.clip = clip;
                ApplyMusicVolume();
                _music.Play();
                _musicPlaying = true;
            }
            else if (!should && _musicPlaying)
            {
                _music.Stop();
                _musicPlaying = false;
            }
            ApplyMusicVolume();
        }

        private void ApplyMusicVolume()
        {
            if (_music == null) return;
            float level = _library != null ? _library.Volume(SoundId.Music) : 1f;
            _music.volume = level * (_ducked ? _duck : 1f);
        }
    }
}
