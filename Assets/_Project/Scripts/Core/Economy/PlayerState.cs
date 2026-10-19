using System;
using System.Collections.Generic;

namespace BlockLeague.Core
{
    /// <summary>Everything persisted about the player. Public fields so JsonUtility can serialize it.</summary>
    [Serializable]
    public sealed class PlayerState
    {
        public const int CurrentVersion = 1;
        public const string DefaultBlocks = "blocks_classic";
        public const string DefaultField = "field_grass";

        public int Version;
        public int Coins;
        public List<string> OwnedItems = new List<string>();
        public string EquippedBlocks;
        public string EquippedField;
        public int BestScore;
        public int GamesPlayed;
        public bool RemoveAds;
        public long FirstOpenUtcTicks;
        public DailyRewardState Daily = new DailyRewardState();
        public OfferState Offers = new OfferState();
        public AdState Ads = new AdState();
        public SettingsState Settings = new SettingsState();
        public ConsentState Consent = new ConsentState();
        public List<string> ProcessedTransactions = new List<string>();
        public ActiveGame ActiveGame = new ActiveGame();
        public bool HasActiveGame;
        /// <summary>True once the first_open analytics event was sent for this install.</summary>
        public bool FirstOpenLogged;

        public static PlayerState CreateNew(DateTime utcNow)
        {
            return new PlayerState
            {
                Version = CurrentVersion,
                OwnedItems = new List<string> { DefaultBlocks, DefaultField },
                EquippedBlocks = DefaultBlocks,
                EquippedField = DefaultField,
                FirstOpenUtcTicks = utcNow.Ticks,
            };
        }
    }

    [Serializable]
    public sealed class DailyRewardState
    {
        /// <summary>Local date of the last claim as yyyy-MM-dd; empty when never claimed.</summary>
        public string LastClaimDate = string.Empty;
        public int Streak;
        public int TotalClaims;
    }

    [Serializable]
    public sealed class OfferState
    {
        public bool StarterPackBought;
        public bool StarterPopupShown;
    }

    [Serializable]
    public sealed class AdState
    {
        public int GamesSinceInterstitial;
        public long LastInterstitialUtcTicks;
        public string RewardedCoinsDate = string.Empty;
        public int RewardedCoinsToday;
    }

    [Serializable]
    public sealed class ConsentState
    {
        /// <summary>A real answer was saved at least once (a launch timeout saves nothing).</summary>
        public bool Completed;
        public bool AdsPersonalized;
        public bool Analytics;

        /// <summary>The last saved answer, or <see cref="ConsentAnswer.Denied"/> when there is none.</summary>
        public ConsentAnswer Saved => Completed ? new ConsentAnswer(Analytics, AdsPersonalized) : ConsentAnswer.Denied;

        public void Remember(ConsentAnswer answer)
        {
            Completed = true;
            Analytics = answer.Analytics;
            AdsPersonalized = answer.AdsPersonalized;
        }
    }

    [Serializable]
    public sealed class SettingsState
    {
        public bool Sound = true;
        public bool Music = true;
        public bool Haptics = true;
    }
}
