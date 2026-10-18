using System;
using System.Collections.Generic;

namespace BlockLeague.Core
{
    /// <summary>Brings any loaded state (older version, partly missing fields) up to the current shape.</summary>
    public static class SaveMigrator
    {
        public static PlayerState Migrate(PlayerState s, DateTime utcNow)
        {
            if (s.OwnedItems == null) s.OwnedItems = new List<string>();
            if (s.Daily == null) s.Daily = new DailyRewardState();
            if (s.Daily.LastClaimDate == null) s.Daily.LastClaimDate = string.Empty;
            if (s.Offers == null) s.Offers = new OfferState();
            if (s.Ads == null) s.Ads = new AdState();
            if (s.Ads.RewardedCoinsDate == null) s.Ads.RewardedCoinsDate = string.Empty;
            if (s.Settings == null) s.Settings = new SettingsState();
            if (s.Consent == null) s.Consent = new ConsentState();
            if (s.ProcessedTransactions == null) s.ProcessedTransactions = new List<string>();
            if (s.ActiveGame == null)
            {
                s.ActiveGame = new ActiveGame();
                s.HasActiveGame = false;
            }

            if (!s.OwnedItems.Contains(PlayerState.DefaultBlocks)) s.OwnedItems.Add(PlayerState.DefaultBlocks);
            if (!s.OwnedItems.Contains(PlayerState.DefaultField)) s.OwnedItems.Add(PlayerState.DefaultField);
            if (string.IsNullOrEmpty(s.EquippedBlocks) || !s.OwnedItems.Contains(s.EquippedBlocks)) s.EquippedBlocks = PlayerState.DefaultBlocks;
            if (string.IsNullOrEmpty(s.EquippedField) || !s.OwnedItems.Contains(s.EquippedField)) s.EquippedField = PlayerState.DefaultField;

            if (s.FirstOpenUtcTicks <= 0) s.FirstOpenUtcTicks = utcNow.Ticks;
            if (s.Coins < 0) s.Coins = 0;
            s.Version = PlayerState.CurrentVersion;
            return s;
        }
    }
}
