using System.IO;
using BlockLeague.Core;
using BlockLeague.Services;
using UnityEngine;

namespace BlockLeague.Game
{
    /// <summary>
    /// The loaded player state plus every economy service built on it. Saves on every coin change
    /// (spec §6.4) and whenever the game asks.
    /// </summary>
    public sealed class PlayerProfile
    {
        /// <summary>Tests point this at a temporary folder; null means the real persistent data path.</summary>
        public static string SaveDirectoryOverride;

        private readonly SaveService _save;

        public PlayerState State { get; }
        public Wallet Wallet { get; }
        public Inventory Inventory { get; }
        public AdPolicy Ads { get; }
        public ProgressService Progress { get; }
        public DailyRewardService Daily { get; }
        public OfferService Offers { get; }
        public ShopService Shop { get; }
        public IapRewards Iap { get; }

        public PlayerProfile(IClock clock)
        {
            string directory = SaveDirectoryOverride ?? Path.Combine(Application.persistentDataPath, "save");
            _save = new SaveService(new FileSaveStore(directory), new SaveCodec(SaveKeys.Default), new JsonStateSerializer(), clock);

            State = _save.Load();
            Wallet = new Wallet(State);
            Inventory = new Inventory(State);
            Ads = new AdPolicy(State, Wallet, clock, new AdConfig());
            Progress = new ProgressService(State, Wallet, Ads);
            Daily = new DailyRewardService(State, Wallet, clock);
            Offers = new OfferService(State, clock);
            Shop = new ShopService(Wallet, Inventory);
            Iap = new IapRewards(State, Wallet, Inventory);

            Wallet.Changed += _ => Save();
            Save(); // persists the first-open time on a fresh install
        }

        /// <summary>Never throws; a failed write is logged and simply retried by the next save. True when it was written.</summary>
        public bool Save()
        {
            if (_save.Save(State)) return true;
            Debug.LogWarning("Block League: saving the profile failed; will retry on the next save.");
            return false;
        }

        /// <summary>
        /// Grants a store purchase (once per transaction) and saves, also when it changed no coins (e.g. Remove Ads)
        /// and when the transaction was already granted (a re-delivery whose earlier save or confirm failed).
        /// <paramref name="saved"/> tells whether the grant is on disk, i.e. whether the store may be told to confirm.
        /// </summary>
        public GrantResult ApplyPurchase(string productId, string transactionId, out bool saved)
        {
            var result = Iap.Apply(productId, transactionId);
            saved = result != GrantResult.UnknownProduct && Save();
            return result;
        }
    }
}
