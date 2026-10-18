using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class SaveTests
    {
        private sealed class MemoryStore : ISaveStore
        {
            public readonly Dictionary<string, byte[]> Slots = new Dictionary<string, byte[]>();
            public byte[] Read(string slot) => Slots.TryGetValue(slot, out var d) ? (byte[])d.Clone() : null;
            public void Write(string slot, byte[] data) => Slots[slot] = (byte[])data.Clone();
        }

        /// <summary>Stores only coins and best score: enough to tell saves apart in tests.</summary>
        private sealed class TinySerializer : IStateSerializer
        {
            public bool Throw;
            public string Serialize(PlayerState s) => $"{s.Coins};{s.BestScore}";

            public PlayerState Deserialize(string json)
            {
                if (Throw) throw new FormatException("boom");
                var parts = json.Split(';');
                return new PlayerState { Coins = int.Parse(parts[0]), BestScore = int.Parse(parts[1]), OwnedItems = null, Daily = null };
            }
        }

        private static readonly byte[] Key = Encoding.UTF8.GetBytes("0123456789abcdef0123456789abcdef");
        private MemoryStore _store;
        private TinySerializer _serializer;
        private FakeClock _clock;
        private SaveService _save;

        [SetUp]
        public void SetUp()
        {
            _store = new MemoryStore();
            _serializer = new TinySerializer();
            _clock = new FakeClock();
            _save = new SaveService(_store, new SaveCodec(Key), _serializer, _clock);
        }

        private static PlayerState WithCoins(int coins)
        {
            var s = PlayerState.CreateNew(DateTime.UtcNow);
            s.Coins = coins;
            return s;
        }

        [Test]
        public void Codec_RoundTrip()
        {
            var codec = new SaveCodec(Key);
            Assert.IsTrue(codec.TryDecode(codec.Encode("héllo {json}"), out var json));
            Assert.AreEqual("héllo {json}", json);
        }

        [Test]
        public void Codec_DifferentIvEachTime()
        {
            var codec = new SaveCodec(Key);
            CollectionAssert.AreNotEqual(codec.Encode("same"), codec.Encode("same"));
        }

        [Test]
        public void Codec_DoesNotContainPlaintext()
        {
            var bytes = new SaveCodec(Key).Encode("Coins=999999");
            StringAssert.DoesNotContain("999999", Encoding.UTF8.GetString(bytes));
        }

        [Test]
        public void Codec_FlippedByte_Rejected()
        {
            var codec = new SaveCodec(Key);
            var data = codec.Encode("payload");
            data[data.Length / 2] ^= 0x01;
            Assert.IsFalse(codec.TryDecode(data, out _));
        }

        [Test]
        public void Codec_Truncated_Rejected()
        {
            var codec = new SaveCodec(Key);
            var data = codec.Encode("payload");
            Assert.IsFalse(codec.TryDecode(new ArraySegment<byte>(data, 0, data.Length - 5).ToArray(), out _));
            Assert.IsFalse(codec.TryDecode(new byte[3], out _));
            Assert.IsFalse(codec.TryDecode(null, out _));
        }

        [Test]
        public void Codec_WrongKey_Rejected()
        {
            var data = new SaveCodec(Key).Encode("payload");
            Assert.IsFalse(new SaveCodec(Encoding.UTF8.GetBytes("another key of 32 bytes length!!")).TryDecode(data, out _));
        }

        [Test]
        public void Load_NoFiles_ReturnsFreshState()
        {
            var s = _save.Load();
            Assert.AreEqual(0, s.Coins);
            Assert.AreEqual(_clock.UtcNow.Ticks, s.FirstOpenUtcTicks);
            Assert.Contains(PlayerState.DefaultBlocks, s.OwnedItems);
        }

        [Test]
        public void Save_ThenLoad_RoundTrips()
        {
            _save.Save(WithCoins(321));
            var loaded = _save.Load();
            Assert.AreEqual(321, loaded.Coins);
            Assert.IsNotNull(loaded.OwnedItems, "migration fills what the serializer left null");
        }

        [Test]
        public void Save_KeepsPreviousGoodCopyAsBackup()
        {
            _save.Save(WithCoins(1));
            _save.Save(WithCoins(2));
            Assert.IsTrue(new SaveCodec(Key).TryDecode(_store.Slots["backup"], out var json));
            Assert.AreEqual("1;0", json);
        }

        [Test]
        public void Load_TamperedMain_UsesBackup()
        {
            _save.Save(WithCoins(10));
            _save.Save(WithCoins(20));
            _store.Slots["main"][20] ^= 0xFF;
            Assert.AreEqual(10, _save.Load().Coins);
        }

        [Test]
        public void Load_BothCorrupt_ReturnsFreshState()
        {
            _store.Slots["main"] = new byte[] { 1, 2, 3 };
            _store.Slots["backup"] = Encoding.UTF8.GetBytes("garbage garbage garbage garbage garbage garbage garbage garbage garbage");
            PlayerState s = null;
            Assert.DoesNotThrow(() => s = _save.Load());
            Assert.AreEqual(0, s.Coins);
        }

        [Test]
        public void Load_SerializerThrows_FallsBack()
        {
            _save.Save(WithCoins(5));
            _serializer.Throw = true;
            PlayerState s = null;
            Assert.DoesNotThrow(() => s = _save.Load());
            Assert.AreEqual(0, s.Coins);
        }

        [Test]
        public void Save_DoesNotBackUpACorruptMain()
        {
            _save.Save(WithCoins(7));
            _save.Save(WithCoins(8));
            _store.Slots["main"] = new byte[] { 9, 9, 9 };
            _save.Save(WithCoins(9));
            Assert.IsTrue(new SaveCodec(Key).TryDecode(_store.Slots["backup"], out var json));
            Assert.AreEqual("7;0", json, "the corrupt main must not overwrite the good backup");
        }

        private sealed class ThrowingStore : ISaveStore
        {
            public byte[] Read(string slot) => throw new System.IO.IOException("disk gone");
            public void Write(string slot, byte[] data) => throw new System.IO.IOException("disk full");
        }

        [Test]
        public void Save_StoreThrows_ReturnsFalseWithoutThrowing()
        {
            var save = new SaveService(new ThrowingStore(), new SaveCodec(Key), _serializer, _clock);
            bool ok = true;
            Assert.DoesNotThrow(() => ok = save.Save(WithCoins(1)));
            Assert.IsFalse(ok);
            Assert.DoesNotThrow(() => save.Load());
        }

        [Test]
        public void Save_Success_ReturnsTrue()
        {
            Assert.IsTrue(_save.Save(WithCoins(1)));
        }

        [Test]
        public void Migrate_NullNestedObjects_Filled()
        {
            var s = new PlayerState { OwnedItems = null, Daily = null, Offers = null, Ads = null, Settings = null, ProcessedTransactions = null, ActiveGame = null };
            var m = SaveMigrator.Migrate(s, _clock.UtcNow);
            Assert.IsNotNull(m.OwnedItems);
            Assert.IsNotNull(m.Daily);
            Assert.IsNotNull(m.Offers);
            Assert.IsNotNull(m.Ads);
            Assert.IsNotNull(m.Settings);
            Assert.IsNotNull(m.ProcessedTransactions);
            Assert.IsNotNull(m.ActiveGame);
        }

        [Test]
        public void Migrate_FillsConsent()
        {
            var m = SaveMigrator.Migrate(new PlayerState { Consent = null }, _clock.UtcNow);
            Assert.IsNotNull(m.Consent);
            Assert.IsFalse(m.Consent.Completed);
        }

        [Test]
        public void Migrate_MissingDefaults_Restored()
        {
            var s = new PlayerState { OwnedItems = new List<string> { "blocks_neon" }, EquippedBlocks = "blocks_gold", EquippedField = null };
            var m = SaveMigrator.Migrate(s, _clock.UtcNow);
            Assert.Contains(PlayerState.DefaultBlocks, m.OwnedItems);
            Assert.Contains(PlayerState.DefaultField, m.OwnedItems);
            Assert.AreEqual(PlayerState.DefaultBlocks, m.EquippedBlocks, "equipped item that is not owned falls back");
            Assert.AreEqual(PlayerState.DefaultField, m.EquippedField);
        }

        [Test]
        public void Migrate_SetsCurrentVersion_AndFirstOpen()
        {
            var m = SaveMigrator.Migrate(new PlayerState { Version = 0 }, _clock.UtcNow);
            Assert.AreEqual(PlayerState.CurrentVersion, m.Version);
            Assert.AreEqual(_clock.UtcNow.Ticks, m.FirstOpenUtcTicks);
        }

        [Test]
        public void Migrate_FirstOpenLoggedDefaultsFalse()
        {
            var m = SaveMigrator.Migrate(new PlayerState(), _clock.UtcNow);
            Assert.IsFalse(m.FirstOpenLogged);
        }
    }
}
