# Block League — Plan 2: Economy and Save System

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** All economy rules (coins, cosmetics, shop, IAP grants, daily reward, Starter Pack, ad rules, game-end rewards) as tested engine-free Core logic, an encrypted crash-safe save, and the prototype wired to it so progress, coins and an unfinished game survive an app restart.

**Architecture:** Every rule lives in `BlockLeague.Core` and operates on one serializable `PlayerState`. Time comes through `IClock` and storage through `ISaveStore`/`IStateSerializer`, so all of it runs in the fast dotnet loop. A new Unity assembly `BlockLeague.Services` provides the real JsonUtility serializer, file store and clock. `GameFactory` owns starting and resuming games, so the assist level and tutorial flag are saved with the snapshot (Plan 1 final-review Important #2). No screens (Plan 3) and no real ads/IAP SDKs (Plan 4): those plans call the services built here.

**Tech Stack:** Unity 6000.3.26f1, C# 9, `System.Security.Cryptography` (AES-CBC + HMAC-SHA256), JsonUtility, NUnit (Unity Test Framework + dotnet `tools/CoreTests`).

**Spec:** `docs/specs/2026-10-18-block-league-v1-design.md` — §4 (economy), §5 (first-game/Daily Reward flow facts used here), §6.1, §6.4 (save).

## Global Constraints

- Everything from Plan 1's Global Constraints still holds (Core engine-free, all randomness via `IRandom`, English identifiers, commit trailer, test commands).
- Test commands: fast loop `dotnet test tools/CoreTests`; gate `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-tests.ps1 -Platform EditMode` (and `-Platform PlayMode` for Task 10). The Unity Editor must be closed for the gate.
- New Core files live under `Assets/_Project/Scripts/Core/Economy/`, `.../Save/`, `.../Session/`; namespace stays `BlockLeague.Core`.
- Coins: 1 coin per 100 points (floor); a new best pays no bonus (changed after review: inching past the best was a coin farm); 2x Coins doubles that game's coins once.
- Daily streak: 20, 30, 40, 50, 60, 80, 150; a missed **local calendar day** resets to day 1; after day 7 the next claim is day 1.
- Shop "Watch ad": +25 coins, at most 5 per local calendar day.
- Cosmetics (id → price): `blocks_classic` 0 (default), `blocks_neon` 1500, `blocks_retro` 2500, `blocks_gold` 6000; `field_grass` 0 (default), `field_hardwood` 1500, `field_clay` 2500, `field_night` 4000.
- IAP ids and grants: `coins_500` 500, `coins_1500` 1500, `coins_5000` 5000, `coins_12000` 12000 coins; `remove_ads`; `starter_pack` = Remove Ads + 1,000 coins + `blocks_neon`; `champion_pack` = Remove Ads + 4,000 coins + `blocks_neon` + `blocks_gold`. Already-owned parts are skipped; coins are always granted on purchase, never on restore.
- Starter Pack: available for 48 h from first open, once; popup once after the first game's results.
- Interstitial: never during the first 3 games; at most every 2nd game end; at least 90 s apart; never with Remove Ads.
- Save: versioned JSON, AES-encrypted, HMAC-verified, atomic write (temp file then replace), previous good copy kept as backup.

## Review Focus

1. **Clock moved backwards or forwards by days** (user changes the phone date): daily reward must not pay twice for the same day and must not crash; a backwards jump simply means "not claimable yet". → Task 4 test `Claim_ClockMovedBackwards_NotClaimableAgain`.
2. **Corrupted or tampered save file** (truncated write, edited bytes): load falls back to the backup, then to a fresh state; never throws to the caller. → Task 7 tests `Load_TamperedMain_UsesBackup`, `Load_BothCorrupt_ReturnsFreshState`.
3. **Buying with exactly enough coins / one coin short:** exact balance succeeds and leaves 0; one short is refused with shortfall 1 and no state change. → Task 2 tests `ConfirmBuy_ExactBalance_LeavesZero`, `CheckBuy_OneShort_ShortfallOne`.
4. **Purchase delivered twice by the store** (Plan 4 retries / restore): coins from one transaction must not be granted twice. → Task 3 test `Apply_SameTransactionTwice_GrantsOnce`.
5. **Restoring a saved game whose data is invalid** (unknown shape id, short arrays, sport index out of range): start a new game instead of crashing. → Task 9 test `Resume_InvalidSnapshot_ReturnsNull`.

---

### Task 1: PlayerState, clock and wallet

**Files:**
- Create: `Assets/_Project/Scripts/Core/Economy/PlayerState.cs`, `IClock.cs`, `Wallet.cs`
- Test: `Assets/_Project/Tests/EditMode/WalletTests.cs`, `Assets/_Project/Tests/EditMode/FakeClock.cs` (test helper)

**Interfaces:**
- Produces:
  - `[Serializable] public sealed class PlayerState` with public fields (JsonUtility-friendly, all non-null after `CreateNew`):
    `int Version; int Coins; List<string> OwnedItems; string EquippedBlocks; string EquippedField; int BestScore; int GamesPlayed; bool RemoveAds; long FirstOpenUtcTicks; DailyRewardState Daily; OfferState Offers; AdState Ads; SettingsState Settings; List<string> ProcessedTransactions; ActiveGame ActiveGame; bool HasActiveGame;`
    nested `[Serializable]` classes: `DailyRewardState { string LastClaimDate; int Streak; int TotalClaims; }` (date as `yyyy-MM-dd`, empty = never), `OfferState { bool StarterPackBought; bool StarterPopupShown; }`, `AdState { int GamesSinceInterstitial; long LastInterstitialUtcTicks; string RewardedCoinsDate; int RewardedCoinsToday; }`, `SettingsState { bool Sound = true; bool Music = true; bool Haptics = true; }`.
    `public const int CurrentVersion = 1; public static PlayerState CreateNew(DateTime utcNow)` — owns and equips `blocks_classic` and `field_grass`, sets `FirstOpenUtcTicks`.
    (`ActiveGame` is completed in Task 9; Task 1 creates `Assets/_Project/Scripts/Core/Session/ActiveGame.cs` as an empty `[Serializable] public sealed class ActiveGame { }` so the state compiles, and Task 9 fills in that same file.)
  - `public interface IClock { DateTime UtcNow { get; } DateTime LocalNow { get; } }`
  - `public sealed class Wallet { Wallet(PlayerState s); int Coins; event Action<int> Changed; void Add(int amount); bool TrySpend(int amount); }` — `Add` and `TrySpend` throw `ArgumentOutOfRangeException` for amount ≤ 0; `TrySpend` returns false and changes nothing when short; `Changed` passes the new balance.
  - Test helper `FakeClock : IClock { DateTime UtcNow; DateTime LocalNow; void Advance(TimeSpan t); }` (advances both).

- [ ] **Step 1: Write failing tests** `CreateNew_OwnsAndEquipsDefaults`, `CreateNew_SetsFirstOpen`, `Add_IncreasesAndRaisesChanged`, `TrySpend_Enough_Deducts`, `TrySpend_Short_ReturnsFalseUnchanged`, `Add_NonPositive_Throws`.
- [ ] **Step 2: Run** `dotnet test tools/CoreTests` — FAIL (types missing).
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — PASS. Then the EditMode gate.
- [ ] **Step 5: Commit** `feat(economy): add player state, clock and wallet`.

---

### Task 2: Cosmetics, inventory and shop rules

**Files:**
- Create: `Assets/_Project/Scripts/Core/Economy/CosmeticCatalog.cs`, `Inventory.cs`, `ShopService.cs`, `CoinPacks.cs`
- Test: `Assets/_Project/Tests/EditMode/ShopTests.cs`

**Interfaces:**
- Consumes: `PlayerState`, `Wallet` (Task 1).
- Produces:
  - `public enum CosmeticCategory { Blocks, Fields }`
  - `public sealed class CosmeticItem { string Id; CosmeticCategory Category; int Price; bool IsDefault; }`
  - `public static class CosmeticCatalog { IReadOnlyList<CosmeticItem> All; CosmeticItem ById(string id); }` (throws `KeyNotFoundException`) — values from Global Constraints.
  - `public sealed class Inventory { Inventory(PlayerState s); bool Owns(string id); bool Grant(string id); /* false if already owned */ void Equip(string id); /* throws InvalidOperationException if not owned */ string Equipped(CosmeticCategory c); }`
  - `public enum ShopButton { Buy, Equip, Equipped }`
  - `public readonly struct BuyCheck { bool CanAfford; int Price; int Shortfall; }`
  - `public sealed class ShopService { ShopService(Wallet w, Inventory inv); ShopButton ButtonFor(string id); BuyCheck CheckBuy(string id); bool ConfirmBuy(string id); }` — `ConfirmBuy` spends, grants and equips; returns false (no change) when not affordable or already owned.
  - `public static class CoinPacks { IReadOnlyList<(string Id, int Coins)> All; string SmallestCovering(int shortfall); }` — smallest pack with coins ≥ shortfall, else the largest pack.

- [ ] **Step 1: Write failing tests**
  - `Catalog_HasSpecPrices` (all eight ids and prices; defaults flagged).
  - `ButtonFor_NotOwned_Buy`, `ButtonFor_OwnedNotEquipped_Equip`, `ButtonFor_Equipped_Equipped`.
  - `CheckBuy_OneShort_ShortfallOne`: coins 1499, `blocks_neon` → `CanAfford == false`, `Shortfall == 1`.
  - `ConfirmBuy_ExactBalance_LeavesZero`: coins 1500 → true, coins 0, owned, equipped.
  - `ConfirmBuy_NotAffordable_NoChange`; `ConfirmBuy_AlreadyOwned_NoCharge`.
  - `Equip_NotOwned_Throws`; `Equip_SwitchesOnlyItsCategory`.
  - `SmallestCovering`: 1 → `coins_500`, 700 → `coins_1500`, 4000 → `coins_5000`, 50000 → `coins_12000`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS, then gate.
- [ ] **Step 5: Commit** `feat(economy): add cosmetics, inventory and shop rules`.

---

### Task 3: IAP grant rules

**Files:**
- Create: `Assets/_Project/Scripts/Core/Economy/IapRewards.cs`
- Test: `Assets/_Project/Tests/EditMode/IapRewardsTests.cs`

**Interfaces:**
- Consumes: `PlayerState`, `Wallet`, `Inventory` (Tasks 1–2).
- Produces:
  - `public enum GrantResult { Granted, AlreadyProcessed, UnknownProduct }`
  - `public sealed class IapRewards { IapRewards(PlayerState s, Wallet w, Inventory inv); GrantResult Apply(string productId, string transactionId); void Restore(string productId); bool IsOwnedNonConsumable(string productId); }`
- `Apply` records `transactionId` in `PlayerState.ProcessedTransactions` (cap the list at the last 200 ids) and refuses a repeat. Grants per Global Constraints; `starter_pack` also sets `Offers.StarterPackBought`. Granted skins are not auto-equipped. `Restore` grants only entitlements (Remove Ads, skins, `StarterPackBought`), never coins, and is idempotent. `IsOwnedNonConsumable`: `remove_ads` → `RemoveAds`; packs → `RemoveAds` and every skin in the pack owned.

- [ ] **Step 1: Write failing tests** `Apply_CoinPack_AddsCoins` (each of the four), `Apply_RemoveAds_SetsFlag`, `Apply_StarterPack_GrantsAllParts`, `Apply_ChampionPack_SkipsOwnedNeon_StillGivesCoins`, `Apply_SameTransactionTwice_GrantsOnce`, `Apply_UnknownProduct_NoChange`, `Restore_ChampionPack_NoCoins`, `Restore_Twice_Idempotent`, `ProcessedTransactions_CappedAt200`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS, then gate.
- [ ] **Step 5: Commit** `feat(economy): add IAP grant rules`.

---

### Task 4: Daily reward streak

**Files:**
- Create: `Assets/_Project/Scripts/Core/Economy/DailyRewardService.cs`
- Test: `Assets/_Project/Tests/EditMode/DailyRewardTests.cs`

**Interfaces:**
- Consumes: `PlayerState`, `Wallet`, `IClock` (Task 1).
- Produces: `public sealed class DailyRewardService { static readonly int[] Rewards = {20,30,40,50,60,80,150}; DailyRewardService(PlayerState s, Wallet w, IClock clock); bool CanClaim; int TodayIndex; /* 0..6 */ int TodayReward; bool IsFirstClaimEver; int Claim(); /* returns coins, throws InvalidOperationException if !CanClaim */ }`
- Rules: today = `clock.LocalNow.Date`; last = parsed `LastClaimDate` (invalid/empty → never). `CanClaim` = never claimed or today > last. `TodayIndex` = 0 if never claimed or today − last > 1 day; else `(Streak) % 7` where `Streak` counts consecutive claimed days. A claim sets `LastClaimDate = today`, increments `TotalClaims`, sets `Streak = TodayIndex + 1`. `IsFirstClaimEver` = `TotalClaims == 0` (Plan 3 shows the locked PLAY tutorial after that claim).

- [ ] **Step 1: Write failing tests**
  - `FirstClaim_Pays20_AndIsFirstClaimEver`.
  - `SameDay_SecondClaim_NotAllowed` (and `Claim` throws).
  - `ConsecutiveDays_FollowSchedule`: 7 days → 20,30,40,50,60,80,150; day 8 → 20.
  - `MissedDay_ResetsToDayOne`.
  - `Claim_ClockMovedBackwards_NotClaimableAgain`: claim, move clock −3 days → `CanClaim == false`, no exception.
  - `CorruptLastClaimDate_TreatedAsNever`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS, then gate.
- [ ] **Step 5: Commit** `feat(economy): add daily reward streak`.

---

### Task 5: Starter Pack offer and ad policy

**Files:**
- Create: `Assets/_Project/Scripts/Core/Economy/OfferService.cs`, `AdPolicy.cs`, `AdConfig.cs`
- Test: `Assets/_Project/Tests/EditMode/OfferTests.cs`, `AdPolicyTests.cs`

**Interfaces:**
- Consumes: `PlayerState`, `Wallet`, `IClock` (Task 1).
- Produces:
  - `public sealed class OfferService { static readonly TimeSpan StarterWindow = TimeSpan.FromHours(48); OfferService(PlayerState s, IClock clock); bool StarterPackAvailable; TimeSpan StarterTimeLeft; /* zero when unavailable */ bool ShouldShowStarterPopup; void MarkStarterPopupShown(); }` — available = not bought and `UtcNow < FirstOpen + 48h`; popup = available, not shown, `GamesPlayed >= 1`.
  - `public sealed class AdConfig { int FreeGames = 3; int InterstitialEveryGames = 2; int MinSecondsBetween = 90; int RewardedCoinsPerDay = 5; int RewardedCoinsAmount = 25; }`
  - `public sealed class AdPolicy { AdPolicy(PlayerState s, Wallet w, IClock clock, AdConfig c); void OnGameEnded(); bool ShouldShowInterstitial(); void OnInterstitialShown(); bool CanWatchForCoins; int RewardedCoinsLeftToday; int GrantRewardedCoins(); /* throws InvalidOperationException when !CanWatchForCoins */ }`
- `OnGameEnded` increments `Ads.GamesSinceInterstitial` (`GamesPlayed` itself is advanced by Task 6). `ShouldShowInterstitial` = `!RemoveAds && GamesPlayed > FreeGames && GamesSinceInterstitial >= InterstitialEveryGames && (never shown || UtcNow − last ≥ MinSecondsBetween)`. `OnInterstitialShown` resets the counter and stores the time. Rewarded coins reset when the local date differs from `RewardedCoinsDate`.

- [ ] **Step 1: Write failing tests**
  - Offers: `Starter_AvailableInsideWindow`, `Starter_ExpiresAfter48h`, `Starter_GoneAfterPurchase`, `Popup_OnlyAfterFirstGame_AndOnce`, `TimeLeft_CountsDown`.
  - Ads: `NoInterstitial_DuringFirstThreeGames`, `Interstitial_OnFourthGameEnd`, `Interstitial_EverySecondGameAfterThat`, `Interstitial_RespectsNinetySeconds`, `Interstitial_NeverWithRemoveAds`, `RewardedCoins_FivePerDay_ThenRefused`, `RewardedCoins_ResetNextLocalDay`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS, then gate.
- [ ] **Step 5: Commit** `feat(economy): add starter pack offer and ad policy`.

---

### Task 6: Game-end rewards

**Files:**
- Create: `Assets/_Project/Scripts/Core/Economy/ProgressService.cs`
- Test: `Assets/_Project/Tests/EditMode/ProgressTests.cs`

**Interfaces:**
- Consumes: `PlayerState`, `Wallet` (Task 1), `AdPolicy` (Task 5).
- Produces:
  - `public sealed class GameResult { int Score; int Coins; bool NewBest; bool Doubled; }`
  - `public sealed class ProgressService { const int PointsPerCoin = 100; const int NewBestBonus = 20; ProgressService(PlayerState s, Wallet w, AdPolicy ads); GameResult RecordGameEnd(int score); bool TryDoubleCoins(GameResult r); }`
- `RecordGameEnd`: coins = `score / 100` + (score > previous best ? 20 : 0) — a first game with score > 0 counts as a new best; updates `BestScore`, `GamesPlayed++`, calls `ads.OnGameEnded()`, adds coins (skip `Add` when 0). `TryDoubleCoins` adds `r.Coins` once (false when already doubled or coins 0).

- [ ] **Step 1: Write failing tests** `Score1234_Gives12Coins_PlusBestBonus` (first game → 32), `NotABest_NoBonus`, `TieWithBest_NoBonus`, `ZeroScore_NoCoins_NoBest`, `RecordGameEnd_IncrementsGamesPlayed_AndAdCounter`, `DoubleCoins_OnlyOnce`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS, then gate.
- [ ] **Step 5: Commit** `feat(economy): add game-end rewards`.

---

### Task 7: Encrypted save with backup and migration

**Files:**
- Create: `Assets/_Project/Scripts/Core/Save/IStateSerializer.cs`, `ISaveStore.cs`, `SaveCodec.cs`, `SaveService.cs`, `SaveMigrator.cs`
- Test: `Assets/_Project/Tests/EditMode/SaveTests.cs` (uses an in-memory `ISaveStore` and a tiny test serializer defined in the test file)

**Interfaces:**
- Consumes: `PlayerState`, `IClock` (Task 1).
- Produces:
  - `public interface IStateSerializer { string Serialize(PlayerState s); PlayerState Deserialize(string json); }`
  - `public interface ISaveStore { byte[] Read(string slot); /* null if missing */ void Write(string slot, byte[] data); /* atomic */ }` — slots `"main"` and `"backup"`.
  - `public sealed class SaveCodec { SaveCodec(byte[] key); byte[] Encode(string json); bool TryDecode(byte[] data, out string json); }` — layout `[1 byte format=1][16 byte IV][ciphertext][32 byte HMAC-SHA256 over everything before it]`; AES-256-CBC, PKCS7; encryption and MAC keys derived from `key` with HMAC-SHA256 over the labels `"enc"` / `"mac"`. `TryDecode` returns false (never throws) for short, wrong-format or tampered data.
  - `public static class SaveKeys { static byte[] Default; }` — a fixed 32-byte app constant (obfuscation, as spec §6.4 intends; not a security boundary).
  - `public static class SaveMigrator { PlayerState Migrate(PlayerState s, DateTime utcNow); }` — fills any null nested object/list, adds missing defaults (owned + equipped), sets `Version = CurrentVersion`.
  - `public sealed class SaveService { SaveService(ISaveStore store, SaveCodec codec, IStateSerializer serializer, IClock clock); PlayerState Load(); void Save(PlayerState s); }` — `Load`: main → backup → `PlayerState.CreateNew(clock.UtcNow)`, always migrated, never throws. `Save`: if the current main decodes, copy it to backup first, then write main.

- [ ] **Step 1: Write failing tests**
  - `Codec_RoundTrip`; `Codec_DifferentIvEachTime`; `Codec_FlippedByte_Rejected`; `Codec_Truncated_Rejected`; `Codec_WrongKey_Rejected`.
  - `Load_NoFiles_ReturnsFreshState`; `Save_ThenLoad_RoundTrips`.
  - `Save_KeepsPreviousGoodCopyAsBackup`.
  - `Load_TamperedMain_UsesBackup`; `Load_BothCorrupt_ReturnsFreshState`; `Load_SerializerThrows_FallsBack`.
  - `Migrate_NullNestedObjects_Filled`; `Migrate_MissingDefaults_Restored`; `Migrate_SetsCurrentVersion`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS, then gate.
- [ ] **Step 5: Commit** `feat(save): add encrypted save with backup and migration`.

---

### Task 8: Unity services assembly (serializer, file store, clock)

**Files:**
- Create: `Assets/_Project/Scripts/Services/BlockLeague.Services.asmdef` (refs `BlockLeague.Core`), `JsonStateSerializer.cs`, `FileSaveStore.cs`, `SystemClock.cs`
- Test: `Assets/_Project/Tests/EditMode/ServicesTests.cs` (Unity-only; add `BlockLeague.Services` to the EditMode test asmdef; exclude this file in `tools/CoreTests/CoreTests.csproj`)

**Interfaces:**
- Consumes: `IStateSerializer`, `ISaveStore`, `IClock`, `PlayerState`, `GameSnapshot`.
- Produces:
  - `JsonStateSerializer : IStateSerializer` (JsonUtility).
  - `FileSaveStore : ISaveStore { FileSaveStore(string directory); }` — files `<dir>/<slot>.dat`; `Write` writes `<slot>.tmp`, then `File.Replace` (or `File.Move` when the target is missing); `Read` returns null when missing.
  - `SystemClock : IClock` (`DateTime.UtcNow`, `DateTime.Now`).

- [ ] **Step 1: Write failing tests** `Json_RoundTrip_PlayerStateWithActiveGame` (state with coins, owned items, daily, offers, ads, and an `ActiveGame` holding a `GameSnapshot` with cells/tray → equal after round trip), `FileStore_WriteRead`, `FileStore_MissingSlot_Null`, `FileStore_Overwrite_LeavesNoTempFile`, `EndToEnd_SaveServiceOnDisk_RoundTrips` (temp dir).
- [ ] **Step 2: Run** the EditMode gate — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS; `dotnet test` still green.
- [ ] **Step 5: Commit** `feat(services): add JsonUtility serializer, file save store and clock`.

---

### Task 9: Game factory with resumable active game

**Files:**
- Create: `Assets/_Project/Scripts/Core/Session/ActiveGame.cs` (replaces the Task 1 stub), `GameFactory.cs`, `GameHandle.cs`
- Test: `Assets/_Project/Tests/EditMode/GameFactoryTests.cs`

**Interfaces:**
- Consumes: `GameSession`, `GameSnapshot`, `PieceGenerator`, `AssistedTraySource`, `TutorialTraySource`, `TutorialScenario`, `XorShiftRandom`, `ScoringConfig`, `AssistConfig` (Plan 1).
- Produces:
  - `[Serializable] public sealed class ActiveGame { GameSnapshot Snapshot; float AssistLevel; bool IsTutorial; }`
  - `public sealed class GameHandle { GameSession Session; float AssistLevel; bool IsTutorial; ActiveGame Capture(); }`
  - `public sealed class GameFactory { GameFactory(ScoringConfig scoring, AssistConfig assist, int width, int height, int sportCount); GameHandle Start(int gamesPlayedBefore, uint seed); GameHandle Resume(ActiveGame saved); /* null when invalid */ }`
- `Start`: tutorial iff `gamesPlayedBefore == 0` (board from `TutorialScenario.Default()`, source wrapped in `TutorialTraySource`); level = `assist.LevelForGame(gamesPlayedBefore)`. `Resume`: always `AssistedTraySource` at `saved.AssistLevel` (never the tutorial source); validates size, cell count, sport range `[-1, sportCount)`, tray arrays (length 3, ids known, sport in range) and state `Playing`; returns null otherwise or on any exception.

- [ ] **Step 1: Write failing tests**
  - `Start_FirstGame_IsTutorialWithFullAssist`; `Start_SixthGame_BaseAssistNoTutorial`.
  - `Resume_AtMidAssist_ContinuesIdentically`: start game 3 (level 0.4) with seed 5, play 4 deterministic moves, capture, resume; then play the same deterministic moves on both until one more refill — trays equal (this is the restore test Plan 1's review asked for, through the production Assisted stack).
  - `Resume_InvalidSnapshot_ReturnsNull` (unknown shape id; short `TraySports`; sport 9 in cells; state `Ended`).
  - `Capture_StoresLevelAndTutorialFlag`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS, then gate.
- [ ] **Step 5: Commit** `feat(core): add game factory with resumable active game`.

---

### Task 10: Wire the prototype to profile and save

**Files:**
- Create: `Assets/_Project/Scripts/Game/PlayerProfile.cs`
- Modify: `Assets/_Project/Scripts/Game/GameController.cs`, `Assets/_Project/Scripts/Game/BlockLeague.Game.asmdef` (add `BlockLeague.Services`), `Assets/_Project/Scripts/Editor/PrototypeSceneBuilder.cs` (coins text), `Assets/_Project/Tests/PlayMode/GameplayPlayModeTests.cs`, `BlockLeague.Game.Tests.asmdef` (add Services)
- Regenerate: `Assets/_Project/Scenes/Main.unity`

**Interfaces:**
- Consumes: everything above.
- Produces:
  - `public sealed class PlayerProfile { static string SaveDirectoryOverride; /* tests */ PlayerProfile(IClock clock); PlayerState State; Wallet Wallet; Inventory Inventory; ProgressService Progress; AdPolicy Ads; DailyRewardService Daily; OfferService Offers; ShopService Shop; IapRewards Iap; void Save(); }` — directory `Application.persistentDataPath/save` unless overridden; loads via `SaveService`; subscribes to `Wallet.Changed` and saves on every coin change (spec §6.4: coin-changing operations are saved immediately).
  - `GameController` changes: remove static `GamesPlayed`/`ResetGamesPlayed`; expose `PlayerProfile Profile`. `Awake`: build profile; if `State.HasActiveGame` and `factory.Resume` succeeds → continue it, else `factory.Start(State.GamesPlayed, seed)`. After every placement: store `handle.Capture()` in `State.ActiveGame`, `HasActiveGame = true`, save. On `Ended`: `Progress.RecordGameEnd(score)`, clear the active game, save, show `GAME OVER\n+N coins\ntap to restart` (plus `NEW BEST!` line when `NewBest`). `Restart()` starts a new game from `State.GamesPlayed` (no extra increment). `OnApplicationPause(true)` saves. HUD shows `Coins` text top-left.
  - This also resolves Plan 1 deferred minors "static GamesPlayed survives Editor play sessions" and "FromSnapshot does not validate input".

- [ ] **Step 1: Update PlayMode tests (failing)**: `[UnitySetUp]` sets `PlayerProfile.SaveDirectoryOverride` to a fresh temp dir before loading the scene; replace `GameController.ResetGamesPlayed()`.
  - `FirstLaunch_StartsTutorialGame` (replaces `FirstGame_UsesTutorialTray`).
  - `Placement_IsSavedAsActiveGame`: place tutorial move, reload the scene (same save dir) → board equals the pre-reload board and score equal.
  - `GameEnd_AwardsCoinsAndCountsGame`: force game over by calling `Session.DeclineRevive()` after driving the session to `AwaitingRevive` through a test hook `GameController.EndGameForTests()` (calls `RecordGameEnd` path exactly as the `Ended` handler does) → `Profile.State.GamesPlayed == 1`, coins == score/100 (+20 best bonus), no active game saved.
  - `Restart_AfterEnded_StartsNonTutorialGame`.
  - `CoinChange_IsSavedImmediately`: `Profile.Wallet.Add(50)`, then load a fresh `PlayerProfile` from the same directory → coins include the 50.
  - Keep the existing drag/tap tests passing.
- [ ] **Step 2: Run** PlayMode — FAIL.
- [ ] **Step 3: Implement** `PlayerProfile`, the `GameController` changes and the coins text; rebuild the scene with `-executeMethod BlockLeague.Editor.PrototypeSceneBuilder.Build`.
- [ ] **Step 4: Run** PlayMode and EditMode — both `Failed: 0`; `dotnet test` green.
- [ ] **Step 5: Commit** `feat(game): persist profile, coins and the active game`.
