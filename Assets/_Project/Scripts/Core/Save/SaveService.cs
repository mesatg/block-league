using System;

namespace BlockLeague.Core
{
    /// <summary>
    /// Loads and saves the player state. Load tries main, then the backup, then starts fresh, and never throws.
    /// Save moves the last good main to the backup slot before writing.
    /// </summary>
    public sealed class SaveService
    {
        public const string MainSlot = "main";
        public const string BackupSlot = "backup";

        private readonly ISaveStore _store;
        private readonly SaveCodec _codec;
        private readonly IStateSerializer _serializer;
        private readonly IClock _clock;

        public SaveService(ISaveStore store, SaveCodec codec, IStateSerializer serializer, IClock clock)
        {
            _store = store;
            _codec = codec;
            _serializer = serializer;
            _clock = clock;
        }

        public PlayerState Load()
        {
            var state = TryLoad(MainSlot) ?? TryLoad(BackupSlot) ?? PlayerState.CreateNew(_clock.UtcNow);
            return SaveMigrator.Migrate(state, _clock.UtcNow);
        }

        /// <returns>False when the store failed (full disk, locked file...). Never throws: callers retry on the next save.</returns>
        public bool Save(PlayerState state)
        {
            try
            {
                var current = _store.Read(MainSlot);
                if (current != null && _codec.TryDecode(current, out _)) _store.Write(BackupSlot, current);
                _store.Write(MainSlot, _codec.Encode(_serializer.Serialize(state)));
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private PlayerState TryLoad(string slot)
        {
            try
            {
                var data = _store.Read(slot);
                if (data == null || !_codec.TryDecode(data, out var json)) return null;
                return _serializer.Deserialize(json);
            }
            catch (Exception)
            {
                return null; // unreadable slot: fall through to the next option
            }
        }
    }
}
