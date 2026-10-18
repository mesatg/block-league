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

        /// <summary>Never throws; a failed write is logged and simply retried by the next save.</summary>
        public void Save()
        {
            if (!_save.Save(State)) Debug.LogWarning("Block League: saving the profile failed; will retry on the next save.");
        }

        /// <summary>Grants a store purchase and saves even when it changed no coins (e.g. Remove Ads).</summary>
        public GrantResult ApplyPurchase(string productId, string transactionId)
        {
            var result = Iap.Apply(productId, transactionId);
            if (result == GrantResult.Granted) Save();
            return result;
        }
    }
}
