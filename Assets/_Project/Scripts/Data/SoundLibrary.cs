using System;
using System.Collections.Generic;
using BlockLeague.Core;
using UnityEngine;

namespace BlockLeague.Data
{
    /// <summary>The clips by sound id. A missing id or clip (e.g. a clone without LFS files) looks up as null so the cue is skipped.</summary>
    public sealed class SoundLibrary : ScriptableObject
    {
        public const int ComboSteps = 8;

        [Serializable]
        public struct Entry
        {
            public SoundId id;
            public AudioClip[] clips;
            public float volume;
        }

        public List<Entry> entries = new List<Entry>();

        /// <summary>The combo notes for steps 1..8 (index 0 is step 1).</summary>
        public AudioClip[] comboNotes = new AudioClip[ComboSteps];

        private Dictionary<SoundId, int> _index;

        private void OnValidate() => _index = null;

        public void SetEntries(IEnumerable<Entry> value)
        {
            entries = new List<Entry>(value);
            _index = null;
        }

        private bool TryFind(SoundId id, out Entry entry)
        {
            if (_index == null)
            {
                _index = new Dictionary<SoundId, int>(entries.Count);
                for (int i = 0; i < entries.Count; i++) _index[entries[i].id] = i;
            }
            if (_index.TryGetValue(id, out int at)) { entry = entries[at]; return true; }
            entry = default;
            return false;
        }

        /// <summary>A random clip of the id, or null when the id has none.</summary>
        public AudioClip Pick(SoundId id)
        {
            if (!TryFind(id, out var e) || e.clips == null) return null;
            int count = 0;
            foreach (var c in e.clips)
                if (c != null) count++;
            if (count == 0) return null;
            int pick = count == 1 ? 0 : UnityEngine.Random.Range(0, count);
            foreach (var c in e.clips)
            {
                if (c == null) continue;
                if (pick-- == 0) return c;
            }
            return null;
        }

        /// <summary>The combo note for a step; steps outside 1..8 clamp. Null when that note is missing.</summary>
        public AudioClip ComboNote(int step)
        {
            if (comboNotes == null || comboNotes.Length == 0) return null;
            int i = Mathf.Clamp(step, 1, ComboSteps) - 1;
            return i < comboNotes.Length ? comboNotes[i] : null;
        }

        /// <summary>The per-id volume multiplier; 1 when the id is unknown or its volume is unset (0).</summary>
        public float Volume(SoundId id) =>
            TryFind(id, out var e) && e.volume > 0f ? e.volume : 1f;
    }
}
