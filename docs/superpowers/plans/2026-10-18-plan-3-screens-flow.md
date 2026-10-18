# Block League — Plan 3: Screens and Flow

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every v1 screen and the whole app flow of spec §5 working in the Editor — splash, first-launch path, Home, Daily Reward with the locked PLAY guide, Shop (three tabs, buy/confirm/shortfall), Settings, Pause, Revive offer, Results with 2x Coins, Starter Pack popup, interstitial timing and the first game's hand hints — driven by the Plan 2 economy, with ads, purchases and consent behind interfaces whose fake implementations stand in until Plan 4.

**Architecture:** Flow decisions ("what comes after this?") are pure Core logic in `AppFlow`, tested in the dotnet loop. Screens are uGUI built from code at runtime by a small `UiFactory` (no hand-made prefabs or scene YAML to review), each a MonoBehaviour with a `Show/Hide` contract, routed by `ScreenRouter` with an Android-back stack. Ads, IAP and consent are Core interfaces (`IAdsService`, `IIapService`, `IConsentService`) with `Fake*` implementations in `BlockLeague.Services`; Plan 4 swaps in LevelPlay, Unity IAP and UMP/ATT. Visual style stays flat placeholder (final art is Plan 5); text moves to TextMeshPro.

**Tech Stack:** Unity 6000.3.26f1, uGUI + TextMeshPro (essentials imported headlessly from the ugui package), Input System UI module, NUnit (dotnet `tools/CoreTests` + Unity EditMode/PlayMode).

**Spec:** `docs/specs/2026-10-18-block-league-v1-design.md` — §3.5 (tutorial), §4.2–4.4 (offers, shop buttons, ad timing), §5 (screens and flow), §6.1 (UI layer), §6.2 (scenes).

## Global Constraints

- Everything from Plans 1–2 still holds (Core engine-free, `IRandom`, English UI text, commit trailer, test commands; Editor closed for Unity runs).
- Portrait 1080×1920 reference resolution, `CanvasScaler` match 0.5; every screen sits inside a `SafeAreaFitter`; the board camera fits both the board width (90%) and the space between HUD and tray, whichever is tighter (resolves Plan 1 deferred minor "camera fits width only").
- Brand colours for chrome: background `#2C2C2A` (anthracite), text `#F1EFE8` (off-white), accent `#E24B4A` (crescent red). Sport colours stay as in `ModeDefinition`.
- Fonts: TMP `LiberationSans SDF` for UI (swappable in Plan 5); the splash uses the brand wordmark PNG, never a font.
- Splash: grey smoke burst in the centre, wordmark sharpens as the smoke clears, about 2.5 s, any tap skips. No Unity splash.
- Revive offer: once per game, 5 s countdown, "No thanks" or timeout declines. Rewarded failure → button disabled with "Ad not available"; the flow never blocks on an ad.
- Interstitial: only when leaving Results, only when `AdPolicy.ShouldShowInterstitial()`.
- Starter Pack popup: once, after the first game's Results (`OfferService.ShouldShowStarterPopup`).
- Daily Reward: auto-opens on Home when claimable. First-ever claim → locked PLAY guide (only PLAY clickable). Later claims → PLAY pulses ~3 s, nothing locked.
- Shop buttons: not owned → `Buy <price>`; affordable → confirm "Buy {Name} for {price} coins?"; short → switch to Coins tab, show "You need {n} more coins", highlight `CoinPacks.SmallestCovering(n)`. Owned → `Equip`; equipped → `Equipped` (disabled).
- Spec §6.2 change (approved by this plan): a single `Main` scene; the splash is the first screen of that scene instead of a separate `Boot` scene (no scene load between splash and Home). Update spec §6.2 in Task 9.

## Review Focus

1. **Tapping around the locked PLAY guide:** taps anywhere but PLAY must do nothing (no Shop, no Settings, no Android back). → Task 5 test `LockedGuide_BlocksEverythingButPlay`.
2. **Ad that never answers or fails** (no fill, offline): Revive and 2x Coins buttons disable with "Ad not available"; the Revive countdown still ends the offer. → Task 7 tests `Revive_AdFails_DisablesAndCountdownStillDeclines`, `DoubleCoins_AdFails_NoCoins`.
3. **Purchase cancelled or failed:** no coins, no items, Shop stays usable. → Task 6 test `IapPurchase_Cancelled_GrantsNothing`.
4. **Android back button on every screen:** closes popups first, then returns to Home; on Home it does nothing in v1 (no accidental quit); during a game it opens Pause. → Task 4 test `Back_ClosesTopmostThenHome` and Task 7 test `Back_InGame_OpensPause`.
5. **App resumed mid-game after a restart of the app:** Home must offer "Continue" (PLAY resumes the saved game, not a new one). → Task 4 test `Home_WithActiveGame_PlayResumes`.

---

### Task 1: UI foundation (TMP, theme, factory, safe area, camera fit)

**Files:**
- Create: `Assets/_Project/Scripts/UI/BlockLeague.UI.asmdef` (refs Core, Data, Services, Game, `Unity.TextMeshPro`, `UnityEngine.UI`, `Unity.InputSystem`), `UiTheme.cs`, `UiFactory.cs`, `SafeAreaFitter.cs`
- Create: `Assets/_Project/Scripts/Editor/TmpEssentialsImporter.cs` (imports `Library/PackageCache/com.unity.ugui@*/Package Resources/TMP Essential Resources.unitypackage` with `AssetDatabase.ImportPackage(path, false)` when `Assets/TextMesh Pro` is missing; menu + `-executeMethod`)
- Modify: `Assets/_Project/Scripts/Game/GameController.cs` (camera fit), `BlockLeague.Game.asmdef` if needed
- Test: `Assets/_Project/Tests/PlayMode/UiFoundationTests.cs` (new PlayMode test asmdef reference to `BlockLeague.UI`), `Assets/_Project/Tests/EditMode/CameraFitTests.cs` (pure math via `CameraFit.OrthoSize`)

**Interfaces:**
- Produces:
  - `public static class UiTheme { Color Background, Panel, Text, Accent, Muted, Gold; float Padding = 48; float ButtonHeight = 160; float CornerRadius /* unused until Plan 5 */; int TitleSize = 96, BodySize = 56, SmallSize = 40; }`
  - `public static class UiFactory { RectTransform Panel(Transform parent, string name, Color color); TMP_Text Text(Transform parent, string name, string text, int size, TextAlignmentOptions align = Center); Button Button(Transform parent, string name, string label, Action onClick, Color? color = null); Image Image(Transform parent, string name, Sprite sprite, Color color); void Stretch(RectTransform rt); void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax); }`
  - `public sealed class SafeAreaFitter : MonoBehaviour` — applies `Screen.safeArea` to its RectTransform anchors on enable and when the safe area changes.
  - `public static class CameraFit { float OrthoSize(float aspect, float boardWidth, float boardShare, float minVisibleHeight); }` — returns the larger of the width-fit size and `minVisibleHeight / 2` (`BlockLeague.Core`-free math in the Game assembly is fine; put it in `BlockLeague.Game` and test from EditMode with the Game asmdef referenced).
- Board layout constant used by the camera: visible height must cover HUD (top 2.5 units above the board), board (8), tray (3.5 below) → `minVisibleHeight = 14`.

- [ ] **Step 1: Write failing tests** `OrthoSize_PortraitPhone_WidthBound` (aspect 9/19.5 → width rule wins), `OrthoSize_Tablet_HeightBound` (aspect 3/4 → 7.0), `UiFactory_ButtonInvokesAction` (PlayMode: create a canvas, button, invoke `onClick` → action called), `UiFactory_TextUsesTmp`, `SafeArea_AppliesInsets` (set a fake safe area via a test seam `SafeAreaFitter.Apply(Rect safe, Vector2 screen)` → anchors as expected).
- [ ] **Step 2: Run** — FAIL.
- [ ] **Step 3: Implement**; run `-executeMethod BlockLeague.Editor.TmpEssentialsImporter.Import` once and commit the imported `Assets/TextMesh Pro` folder.
- [ ] **Step 4: Run** EditMode + PlayMode — PASS.
- [ ] **Step 5: Commit** `feat(ui): add UI foundation, TMP essentials, safe area and camera fit`.

---

### Task 2: Ads, IAP and consent interfaces with fakes

**Files:**
- Create: `Assets/_Project/Scripts/Core/Platform/IAdsService.cs`, `IIapService.cs`, `IConsentService.cs`
- Create: `Assets/_Project/Scripts/Services/FakeAdsService.cs`, `FakeIapService.cs`, `FakeConsentService.cs`
- Modify: `Assets/_Project/Scripts/Core/Economy/PlayerState.cs` (add `ConsentState Consent` with `bool Completed; bool AdsPersonalized;` — spec §6.4 lists consent in the save; migrator fills it), `SaveMigrator.cs`
- Test: `Assets/_Project/Tests/EditMode/FakePlatformTests.cs` (Unity-only, excluded from dotnet), additions to `SaveTests.cs`

**Interfaces:**
- Produces (Core, callback style so Unity SDK adapters fit):
  - `public enum AdResult { Completed, Skipped, Failed }`
  - `public interface IAdsService { bool IsRewardedReady { get; } bool IsInterstitialReady { get; } void ShowRewarded(string placement, Action<AdResult> done); void ShowInterstitial(string placement, Action done); }` — placements: `"revive"`, `"double_coins"`, `"shop_coins"`, `"results_exit"`.
  - `public enum PurchaseOutcome { Success, Cancelled, Failed }`
  - `public interface IIapService { string LocalizedPrice(string productId); void Purchase(string productId, Action<PurchaseOutcome, string /*transactionId*/> done); void RestorePurchases(Action<IReadOnlyList<string> /*productIds*/> done); }`
  - `public interface IConsentService { bool NeedsConsent { get; } void RequestConsent(Action<bool /*personalizedAds*/> done); }`
  - Fakes: `FakeAdsService { AdResult NextResult = Completed; bool Ready = true; float DelaySeconds = 0; }` (calls back on the next frame via a tiny `MonoBehaviour` runner, or immediately when `DelaySeconds == 0`); `FakeIapService { PurchaseOutcome NextOutcome = Success; List<string> Owned; }` returns USD prices from spec §4.2 (`$0.99` …) and transaction ids `fake-<guid>`; `FakeConsentService { bool Needs = true; }` answers `true`.

- [ ] **Step 1: Write failing tests** `Migrate_FillsConsent`, `FakeAds_ReportsConfiguredResult`, `FakeAds_NotReady_Fails`, `FakeIap_SuccessGivesTransactionId`, `FakeIap_Cancelled_NoTransaction`, `FakeIap_PricesMatchSpec`, `FakeConsent_CompletesWithPersonalized`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(platform): add ads, IAP and consent interfaces with fakes`.

---

### Task 3: App flow decisions

**Files:**
- Create: `Assets/_Project/Scripts/Core/Flow/AppFlow.cs`
- Test: `Assets/_Project/Tests/EditMode/AppFlowTests.cs`

**Interfaces:**
- Consumes: `PlayerState`, `DailyRewardService`, `OfferService`, `AdPolicy` (Plan 2).
- Produces:
  - `public enum LaunchStep { Consent, FirstGame, Home }`
  - `public enum HomeStep { None, DailyReward }`
  - `public enum AfterDailyClaim { LockedPlayGuide, PulsePlay }`
  - `public enum AfterResults { StarterPackPopup, Interstitial, None }` (evaluated in this order; at most one per Results exit)
  - `public sealed class AppFlow { AppFlow(PlayerState s, DailyRewardService daily, OfferService offers, AdPolicy ads, IConsentService consent); LaunchStep NextAfterSplash(); /* Consent if consent.NeedsConsent && !s.Consent.Completed; FirstGame if s.GamesPlayed == 0 && !s.HasActiveGame; else Home */ HomeStep OnHomeShown(); AfterDailyClaim OnDailyClaimed(bool wasFirstClaimEver); AfterResults OnResultsExit(); bool HomePlayResumes => s.HasActiveGame; }`
  - Rule: the Starter popup wins over an interstitial on the same exit (never two interruptions in a row).

- [ ] **Step 1: Write failing tests** `Launch_FirstEver_AsksConsent`, `Launch_ConsentDone_FirstGame`, `Launch_ActiveGameSaved_GoesHome`, `Launch_Returning_Home`, `Home_DailyClaimable_OpensDaily`, `Home_AlreadyClaimed_None`, `DailyClaim_First_LockedGuide`, `DailyClaim_Later_Pulse`, `ResultsExit_FirstGame_StarterPopup`, `ResultsExit_StarterBeatsInterstitial`, `ResultsExit_FifthGame_Interstitial` (with `GamesPlayed` and ad counters set), `ResultsExit_RemoveAds_None`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS, then gate.
- [ ] **Step 5: Commit** `feat(flow): add app flow decisions`.

---

### Task 4: App root, router, Home and Settings

**Files:**
- Create: `Assets/_Project/Scripts/UI/AppRoot.cs` (composition root), `ScreenRouter.cs`, `UiScreen.cs` (base), `Screens/HomeScreen.cs`, `Screens/SettingsScreen.cs`
- Modify: `Assets/_Project/Scripts/Game/GameController.cs` — no longer starts a game in `Awake`; exposes `void StartNew()`, `void ResumeSaved()`, `event Action<GameResult> GameFinished`, `event Action ReviveOffered`, and takes its `PlayerProfile` from `AppRoot` (`void Init(PlayerProfile p, IAdsService ads)`); game-over text and tap-to-restart are removed (Results screen owns that now).
- Test: `Assets/_Project/Tests/PlayMode/FlowPlayModeTests.cs` (shared fixture: temp save dir, fakes injected through `AppRoot.ServicesOverride` static used only by tests, splash skipped through `AppRoot.SkipSplash`)

**Interfaces:**
- Produces:
  - `public abstract class UiScreen : MonoBehaviour { abstract void Build(AppRoot app); virtual void OnShow(); virtual bool OnBack(); /* true = handled */ bool IsPopup; }`
  - `public sealed class ScreenRouter { void Show(UiScreen s); void ShowPopup(UiScreen s); void ClosePopup(); bool Back(); UiScreen Current; UiScreen TopPopup; }` — `Back()` closes the top popup, else asks the current screen, else returns to Home; on Home returns false.
  - `public sealed class AppRoot : MonoBehaviour { static AppServices ServicesOverride; static bool SkipSplash; PlayerProfile Profile; AppFlow Flow; IAdsService Ads; IIapService Iap; IConsentService Consent; ScreenRouter Router; GameController Game; HomeScreen Home; ...; void GoHome(); void Play(); }` with `public sealed class AppServices { IAdsService Ads; IIapService Iap; IConsentService Consent; IClock Clock; }`.
  - Home: coins chip (tap → Shop Coins tab), gear (→ Settings), title "BLOCK LEAGUE", "BEST {n}", PLAY (label `CONTINUE` when `Flow.HomePlayResumes`), Shop and Daily buttons with red dots (`Daily.CanClaim`; `Offers.StarterPackAvailable`).
  - Settings (popup): Sound / Music / Haptics toggles bound to `State.Settings` (save on change), "Privacy Policy" (opens `https://dreamninja.games/privacy` placeholder via `Application.OpenURL`, URL constant in `UiLinks`), "Manage privacy choices" (calls `Consent.RequestConsent`), "Restore Purchases", version label `v{Application.version}`.

- [ ] **Step 1: Write failing tests** `Launch_FirstEver_ConsentThenFirstGame`, `Launch_Returning_ShowsHome`, `Home_WithActiveGame_PlayResumes`, `Home_CoinsChip_OpensShopCoinsTab`, `Settings_ToggleSaved` (toggle music off, reload profile → false), `Back_ClosesTopmostThenHome`, `Back_OnHome_DoesNothing`.
- [ ] **Step 2: Run** PlayMode — FAIL. **Step 3: Implement**; update existing gameplay PlayMode tests to start through `AppRoot` (first launch lands in the tutorial game). **Step 4: Run** PlayMode + EditMode — PASS.
- [ ] **Step 5: Commit** `feat(ui): add app root, router, home and settings`.

---

### Task 5: Daily Reward and the locked PLAY guide

**Files:**
- Create: `Assets/_Project/Scripts/UI/Screens/DailyRewardScreen.cs`, `Assets/_Project/Scripts/UI/TutorialOverlay.cs`, `Assets/_Project/Scripts/UI/Pulse.cs`
- Test: additions to `FlowPlayModeTests.cs`

**Interfaces:**
- Produces:
  - Daily (popup): seven boxes `DAY 1..7` with amounts from `DailyRewardService.Rewards`, past days ticked, today's box highlighted in accent, `CLAIM` button (disabled when `!CanClaim`) → `Daily.Claim()` → coin count-up on the chip → close → `Flow.OnDailyClaimed(...)`.
  - `public sealed class TutorialOverlay : MonoBehaviour { void Lock(RectTransform target, string message); void Unlock(); bool IsLocked; bool AllowsClickAt(Vector2 screenPoint); }` — four raycast-blocking dark rects around `target`, hand sprite pointing at it, message text; `ScreenRouter.Back()` returns true without acting while locked; unlocks when the target's `onClick` fires.
  - `public sealed class Pulse : MonoBehaviour { void Play(float seconds); }` — scale 1 → 1.08 → 1 loop.

- [ ] **Step 1: Write failing tests** `Daily_AutoOpensWhenClaimable`, `Daily_Claim_AddsCoinsAndCloses`, `LockedGuide_AfterFirstClaim`, `LockedGuide_BlocksEverythingButPlay` (raycast at the Shop button, the gear and empty space → blocked; at PLAY → allowed; `Router.Back()` → no change), `LockedGuide_PlayUnlocksAndStartsGame`, `SecondDay_PulseInsteadOfLock` (advance a `FakeClock` passed through `AppServices.Clock`).
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(ui): add daily reward screen and locked play guide`.

---

### Task 6: Shop

**Files:**
- Create: `Assets/_Project/Scripts/UI/Screens/ShopScreen.cs`, `Assets/_Project/Scripts/UI/ConfirmDialog.cs`
- Test: additions to `FlowPlayModeTests.cs`

**Interfaces:**
- Consumes: `ShopService`, `CosmeticCatalog`, `CoinPacks`, `OfferService`, `AdPolicy`, `IapRewards`/`PlayerProfile.ApplyPurchase`, `IIapService`, `IAdsService`.
- Produces:
  - `public enum ShopTab { Blocks, Fields, Coins }`; `ShopScreen.Open(ShopTab tab)`; `ShopScreen.HighlightedPackId` (for tests).
  - Blocks/Fields tabs: one card per item — preview swatch (placeholder: five sport colours tinted per skin; field = board colour), name, button per Global Constraints.
  - Coins tab, top to bottom: Starter Pack card (only while available, `HH:MM:SS` countdown, "BEST VALUE", "-80%"), Champion Pack card, Remove Ads (shows "Owned" when `RemoveAds`), the four coin packs with `Iap.LocalizedPrice`, "Watch ad: +25 coins" (`{left} left today`, disabled at 0), "Restore Purchases".
  - `public sealed class ConfirmDialog : MonoBehaviour { static void Ask(AppRoot app, string question, Action onYes); }`
  - Purchases: `Iap.Purchase(id, (outcome, tx) => outcome == Success ? Profile.ApplyPurchase(id, tx) : nothing)`; restore → `Profile.Iap.Restore(id)` for each returned id, then save.

- [ ] **Step 1: Write failing tests** `Shop_NotOwned_ShowsBuyPrice`, `Shop_Affordable_ConfirmThenEquipped`, `Shop_ConfirmNo_NothingChanges`, `Shop_Short_SwitchesToCoinsWithShortfall` (coins 800, Neon → Coins tab, text contains "700", highlighted `coins_1500`), `Shop_OwnedItem_EquipButton`, `IapPurchase_Success_GrantsCoins`, `IapPurchase_Cancelled_GrantsNothing`, `StarterCard_HiddenAfterPurchase`, `WatchAdForCoins_AddsAndCountsDown`, `Restore_GrantsOwnedEntitlements`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(ui): add shop with confirm and coin packs`.

---

### Task 7: In-game HUD, Pause, Revive, Results and Starter popup

**Files:**
- Create: `Assets/_Project/Scripts/UI/Screens/GameHud.cs`, `PauseMenu.cs`, `ReviveOffer.cs`, `ResultsScreen.cs`, `StarterPackPopup.cs`
- Modify: `GameController.cs` (HUD moves to `GameHud`; legacy `Text` fields removed), `PrototypeSceneBuilder.cs` → renamed `MainSceneBuilder.cs` (Task 9 finishes it)
- Test: additions to `FlowPlayModeTests.cs`

**Interfaces:**
- Produces:
  - HUD: score (count-up), `BEST {n}`, pause button, combo label, celebration label (same rules as Plan 1).
  - Pause (popup): Resume, Restart (asks confirm "Restart this game?"; the abandoned game is not counted, per Plan 2 ruling), Home (keeps the game saved → Home shows CONTINUE), Sound/Music toggles.
  - Revive (popup on `GameController.ReviveOffered`): "No space left!", `WATCH AD TO CONTINUE` → `Ads.ShowRewarded("revive")` → Completed → `Session.Revive()`; Skipped/Failed → button disabled "Ad not available"; countdown 5 → 0 or "No thanks" → `DeclineRevive()`.
  - Results (screen on `GameController.GameFinished`): score, "NEW BEST!" when `NewBest`, `+{coins}` coins, `2x COINS` → rewarded `"double_coins"` → `Progress.TryDoubleCoins`; `PLAY AGAIN`, `HOME`. Exit → `Flow.OnResultsExit()`: StarterPackPopup → `StarterPackPopup` (buy via IAP, or close; `MarkStarterPopupShown` either way), Interstitial → `app.Ads.ShowInterstitial("results_exit", done)` (the `IAdsService`), and in `done` call `app.Profile.Ads.OnInterstitialShown()` (the `AdPolicy`) and save before continuing.
  - Android back in game → Pause; in Revive → "No thanks"; in Results → Home.

- [ ] **Step 1: Write failing tests** `Back_InGame_OpensPause`, `Pause_Home_KeepsGameForContinue`, `Pause_Restart_ConfirmStartsNewGame`, `Revive_Watch_Completed_Resumes`, `Revive_AdFails_DisablesAndCountdownStillDeclines` (fake Failed, wait > 5 s scaled with `Time.timeScale = 10` in the test → Results shown), `Revive_NoThanks_ShowsResults`, `Results_ShowsCoins_AndDoubleCoinsOnce`, `DoubleCoins_AdFails_NoCoins`, `ResultsExit_FirstGame_ShowsStarterPopupOnce`, `ResultsExit_InterstitialCalledWhenPolicySays` (set state: `GamesPlayed = 4`, counters → `FakeAdsService.InterstitialCount == 1`).
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(ui): add hud, pause, revive, results and starter popup`.

---

### Task 8: First-game hand hints

**Files:**
- Create: `Assets/_Project/Scripts/UI/HandHint.cs`
- Modify: `GameController.cs` (expose `GameHandle.IsTutorial` and the tutorial's hint list), `DragController.cs` (event `DragStarted`)
- Test: additions to `FlowPlayModeTests.cs`

**Interfaces:**
- Produces: `public sealed class HandHint : MonoBehaviour { void Show(Vector2 fromScreen, Vector2 toScreen); void Hide(); bool IsShowing; }` — a hand sprite looping a drag from the tray slot to the target cell (using `DragController.ScreenPointForTraySlot` / `ScreenPointForOrigin`). In a tutorial game, hint `i` (from `TutorialScenario.HintTrayIndices/HintOrigins`) shows while move `i` has not been made; it hides on `DragStarted` and re-shows if the drop missed the hinted spot. No hints after the scripted moves or in non-tutorial games. Placing elsewhere is allowed (the guide never forces).

- [ ] **Step 1: Write failing tests** `TutorialGame_ShowsFirstHint`, `HintMoveDone_ShowsSecondHint`, `AfterScriptedMoves_NoHint`, `NormalGame_NoHint`, `DragStarted_HidesHint`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(ui): add first-game hand hints`.

---

### Task 9: Splash, scene builder and end-to-end check

**Files:**
- Create: `Assets/_Project/Art/Brand/dreamninja-wordmark-light-1024.png` (copied from `../brand/png/`, imported as Sprite via an `AssetPostprocessor` rule for `Assets/_Project/Art/**` → Sprite, no mipmaps), `Assets/_Project/Scripts/UI/Screens/SplashScreen.cs`
- Rename/Modify: `Assets/_Project/Scripts/Editor/PrototypeSceneBuilder.cs` → `MainSceneBuilder.cs` (camera, board, tray, `GameController`, `DragController`, `AppRoot`, `EventSystem` with `InputSystemUIInputModule`; no legacy texts); regenerate `Main.unity`
- Modify: `docs/specs/2026-10-18-block-league-v1-design.md` §6.2 (single `Main` scene; splash is its first screen)
- Modify: `ProjectSettings` — Unity splash off (`m_ShowUnitySplashScreen: 0`), splash background anthracite
- Test: additions to `FlowPlayModeTests.cs`

**Interfaces:**
- Produces: `SplashScreen` — anthracite background; 10–14 grey circles expand and fade from the centre over ~1.6 s (smoke), wordmark alpha 0 → 1 and scale 1.15 → 1.0 from ~0.6 s to ~2.0 s, hold to 2.5 s; any tap or `AppRoot.SkipSplash` ends it early; then `Flow.NextAfterSplash()`.

- [ ] **Step 1: Write failing tests** `Splash_EndsAfterAbout2_5s` (`Time.timeScale = 5`), `Splash_TapSkips`, `FullFirstLaunch_Splash_Consent_TutorialGame_Results_Home_Daily_LockedGuide` (end-to-end with fakes).
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement**; rebuild the scene; update spec §6.2. **Step 4: Run** PlayMode + EditMode + `dotnet test` — all green.
- [ ] **Step 5: Visual check:** render 1080×1920 captures (splash mid-way, Home, Daily with today highlighted, locked guide, Shop each tab, Revive, Results, Starter popup) with a temporary capture test (not committed, as in Plan 1) and look at each for overlap, clipping and unreadable text; fix layout issues found; keep the Home and Shop captures in `docs/screenshots/`.
- [ ] **Step 6: Commit** `feat(ui): add splash, single-scene builder and end-to-end flow`.
