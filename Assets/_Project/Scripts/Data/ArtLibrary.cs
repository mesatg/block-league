using System;
using System.Collections.Generic;
using BlockLeague.Art;
using UnityEngine;

namespace BlockLeague.Data
{
    /// <summary>The generated sprites by key. Missing sprites (e.g. a clone without LFS files) look up as null.</summary>
    public sealed class ArtLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string key;
            public Sprite sprite;
        }

        public List<Entry> entries = new List<Entry>();

        private Dictionary<string, Sprite> _map;

        public void SetEntries(IEnumerable<Entry> value)
        {
            entries = new List<Entry>(value);
            _map = null;
        }

        private void OnValidate() => _map = null;

        /// <summary>The sprite for a key, or null when the key is unknown or its sprite is missing.</summary>
        public Sprite Get(string key)
        {
            if (key == null) return null;
            if (_map == null)
            {
                _map = new Dictionary<string, Sprite>(entries.Count);
                foreach (var e in entries)
                    if (e.key != null && e.sprite != null) _map[e.key] = e.sprite;
            }
            return _map.TryGetValue(key, out var sprite) ? sprite : null;
        }

        /// <summary>Block sprite for a skin and sport; an unknown skin falls back to Classic.</summary>
        public Sprite Block(string skinId, int sport) =>
            Get(ArtKeys.Block(skinId, sport)) ?? Get(ArtKeys.Block("blocks_classic", sport));

        /// <summary>Field sprite; an unknown field falls back to Grass Pitch.</summary>
        public Sprite Field(string fieldId) =>
            Get(ArtKeys.Field(fieldId)) ?? Get(ArtKeys.Field("field_grass"));

        /// <summary>The screen background behind a field.</summary>
        public Color Background(string fieldId)
        {
            var c = Palette.FieldBackground(fieldId);
            return new Color32(c.R, c.G, c.B, 255);
        }
    }
}
