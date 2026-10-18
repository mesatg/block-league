using System;
using System.IO;
using System.Linq;
using BlockLeague.Services;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class ServicesTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "bl-services-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static PlayerState RichState()
        {
            var s = PlayerState.CreateNew(new DateTime(2026, 10, 18, 9, 0, 0, DateTimeKind.Utc));
            s.Coins = 777;
            s.OwnedItems.Add("blocks_neon");
            s.BestScore = 4321;
            s.GamesPlayed = 6;
            s.RemoveAds = true;
            s.Daily.LastClaimDate = "2026-10-18";
            s.Daily.Streak = 3;
            s.Offers.StarterPopupShown = true;
            s.Ads.RewardedCoinsToday = 2;
            s.Settings.Music = false;
            s.ProcessedTransactions.Add("tx-1");
            var handle = new GameFactory(new ScoringConfig(), new AssistConfig(), 8, 8, 5).Start(2, 11);
            handle.Session.TryPlace(0, handle.Session.Board.ValidOrigins(handle.Session.Tray[0].Value.Shape).First(), out _);
            s.ActiveGame = handle.Capture();
            s.HasActiveGame = true;
            return s;
        }

        [Test]
        public void Json_RoundTrip_PlayerStateWithActiveGame()
        {
            var serializer = new JsonStateSerializer();
            var original = RichState();

            var copy = serializer.Deserialize(serializer.Serialize(original));

            Assert.AreEqual(original.Coins, copy.Coins);
            CollectionAssert.AreEqual(original.OwnedItems, copy.OwnedItems);
            Assert.AreEqual(original.BestScore, copy.BestScore);
            Assert.AreEqual(original.GamesPlayed, copy.GamesPlayed);
            Assert.AreEqual(original.RemoveAds, copy.RemoveAds);
            Assert.AreEqual(original.FirstOpenUtcTicks, copy.FirstOpenUtcTicks);
            Assert.AreEqual("2026-10-18", copy.Daily.LastClaimDate);
            Assert.AreEqual(3, copy.Daily.Streak);
            Assert.IsTrue(copy.Offers.StarterPopupShown);
            Assert.AreEqual(2, copy.Ads.RewardedCoinsToday);
            Assert.IsFalse(copy.Settings.Music);
            CollectionAssert.AreEqual(new[] { "tx-1" }, copy.ProcessedTransactions);
            Assert.IsTrue(copy.HasActiveGame);

            var a = original.ActiveGame;
            var b = copy.ActiveGame;
            Assert.AreEqual(a.AssistLevel, b.AssistLevel);
            Assert.AreEqual(a.IsTutorial, b.IsTutorial);
            CollectionAssert.AreEqual(a.Snapshot.Cells, b.Snapshot.Cells);
            CollectionAssert.AreEqual(a.Snapshot.TraySports, b.Snapshot.TraySports);
            for (int i = 0; i < 3; i++)
                Assert.AreEqual(a.Snapshot.TrayShapeIds[i] ?? string.Empty, b.Snapshot.TrayShapeIds[i] ?? string.Empty);
            Assert.AreEqual(a.Snapshot.Score, b.Snapshot.Score);
            Assert.AreEqual(a.Snapshot.RngState, b.Snapshot.RngState);
            Assert.AreEqual(a.Snapshot.State, b.Snapshot.State);
        }

        [Test]
        public void Json_RestoredActiveGame_Resumes()
        {
            var serializer = new JsonStateSerializer();
            var copy = serializer.Deserialize(serializer.Serialize(RichState()));
            Assert.IsNotNull(new GameFactory(new ScoringConfig(), new AssistConfig(), 8, 8, 5).Resume(copy.ActiveGame),
                "JsonUtility turns null tray ids into empty strings; resume must accept that");
        }

        [Test]
        public void FileStore_WriteRead()
        {
            var store = new FileSaveStore(_dir);
            store.Write("main", new byte[] { 1, 2, 3 });
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, store.Read("main"));
        }

        [Test]
        public void FileStore_MissingSlot_Null()
        {
            Assert.IsNull(new FileSaveStore(_dir).Read("backup"));
        }

        [Test]
        public void FileStore_Overwrite_LeavesNoTempFile()
        {
            var store = new FileSaveStore(_dir);
            store.Write("main", new byte[] { 1 });
            store.Write("main", new byte[] { 2, 2 });
            CollectionAssert.AreEqual(new byte[] { 2, 2 }, store.Read("main"));
            Assert.IsEmpty(Directory.GetFiles(_dir, "*.tmp"));
        }

        [Test]
        public void EndToEnd_SaveServiceOnDisk_RoundTrips()
        {
            var clock = new FakeClock();
            var service = new SaveService(new FileSaveStore(_dir), new SaveCodec(SaveKeys.Default), new JsonStateSerializer(), clock);
            var state = RichState();
            service.Save(state);
            service.Save(state);

            var loaded = new SaveService(new FileSaveStore(_dir), new SaveCodec(SaveKeys.Default), new JsonStateSerializer(), clock).Load();

            Assert.AreEqual(777, loaded.Coins);
            Assert.IsTrue(loaded.HasActiveGame);
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "backup.dat")));
        }

        [Test]
        public void SystemClock_LocalAndUtcAgree()
        {
            var clock = new SystemClock();
            Assert.Less(Math.Abs((clock.UtcNow - DateTime.UtcNow).TotalSeconds), 5);
            Assert.Less(Math.Abs((clock.LocalNow - DateTime.Now).TotalSeconds), 5);
        }
    }
}
