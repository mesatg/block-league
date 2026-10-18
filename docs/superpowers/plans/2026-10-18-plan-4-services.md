# Block League — Plan 4: Platform Services (ads, purchases, consent, analytics, haptics)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the Plan 3 fakes with real SDK adapters — LevelPlay ads, Unity IAP 5, Google UMP + iOS ATT consent, Firebase Analytics — plus device haptics, all behind the existing Core interfaces, selected by one `PlatformConfig` asset; code-complete and building for Android now, with real app keys filled in later by the user (decision 2026-10-18: "code now, keys later").

**Architecture:** Core stays engine- and SDK-free: interfaces gain what real stores and networks need (unsolicited/pending purchases, guaranteed callbacks, analytics, haptics). Each SDK lives in its own small adapter assembly under `Assets/_Project/Scripts/Platform/`, compiled only where the SDK exists, so the Editor and tests never touch native code. `ServiceFactory` picks real adapters on device when keys are configured, fakes otherwise. Every adapter turns SDK callbacks into main-thread calls and guarantees an answer (success, failure or timeout).

**Tech Stack:** Unity 6000.3.26f1; `com.unity.services.levelplay` 9.5.x (Ads Mediation); `com.unity.purchasing` 5.4.x (StoreController API); Google Mobile Ads Unity plugin (for UMP only) and External Dependency Manager via OpenUPM; Firebase Unity SDK (`com.google.firebase.app`, `com.google.firebase.analytics`) from Google's package archive; `com.unity.ads.ios-support` (ATT); NUnit.

**Spec:** `docs/specs/2026-10-18-block-league-v1-design.md` — §4.2 (IAP), §4.4 (ad rules, "Ad not available"), §4.5 (GDPR/KVKK, ATT), §6.1 (services), §6.5 (analytics events). Carry-over from Plan 3 final review: I6 (purchases delivered outside `Purchase()`, `Pending`, restore refresh) and I7 (consent callback must always arrive; launch timeout).

## Global Constraints

- Everything from Plans 1–3 holds (Core engine-free, English UI, commit trailer, test commands, Editor closed for Unity runs).
- **Keys later:** no real app key, ad unit id or Firebase config is committed. `PlatformConfig` holds empty strings; with empty keys, or in the Editor, `ServiceFactory` returns fakes. A missing `google-services.json` / `GoogleService-Info.plist` must never crash: analytics falls back to `NullAnalyticsService`.
- **Downloads:** Firebase and the Google Mobile Ads plugin come only from Google's official sources (Firebase Unity SDK archive; OpenUPM `com.google.ads.mobile`, `com.google.external-dependency-manager`). Ask the user before the first download (name, source, size), per session rules.
- **Callbacks:** every `IAdsService`, `IIapService`, `IConsentService` callback is delivered exactly once, on the Unity main thread. A network or SDK that never answers is turned into a failure after a timeout: ads 8 s, purchases none (stores legitimately take long — but the UI never blocks), consent 10 s → continue non-personalized.
- **Ads:** placements `revive`, `double_coins`, `shop_coins` (rewarded), `results_exit` (interstitial); after any show or failure the adapter starts loading the next ad. Ads initialize only after consent is resolved.
- **Purchases:** the grant happens in `PlayerProfile.ApplyPurchase` and is saved before the store transaction is confirmed (`ConfirmPurchase`); duplicate deliveries are already rejected by `IapRewards` transaction ids.
- **Analytics event names** exactly as spec §6.5: `first_open`, `tutorial_step`, `game_start`, `game_end` (params `score`, `seconds`, `moves`, `assist`), `revive`, `ad_shown`, `ad_failed` (param `placement`), `cosmetic_purchase` (param `item`), `iap_purchase` (param `product`), `daily_reward_claim` (param `day`), `offer_shown` (param `offer`). No personal data in events.
- **Haptics:** light impact on placement, medium on line clear, success pattern on sport bonus; nothing when `Settings.Haptics` is off.
- Android: min API 23, target the latest API the Unity 6 Android module offers; IL2CPP + ARM64 (Play requirement). iOS: built later in the cloud (Plan 6) — iOS code must compile but is not run here.

## Review Focus

1. **Store delivers a purchase while the app was closed** (killed mid-purchase, Google "pending" that completes later, iOS Ask-to-Buy): granted once on next launch, saved, then confirmed. → Task 2 test `UnsolicitedPurchase_IsGrantedAndSavedBeforeConfirm`.
2. **Consent SDK never answers** (offline first launch): the app leaves the splash within 10 s, non-personalized. → Task 2 test `Consent_NoAnswer_TimesOutNonPersonalized`.
3. **Ad network calls back on a background thread or twice:** UI code runs once, on the main thread. → Task 5 test `MainThreadOnce_ForwardsOnceOnMainThread`.
4. **Haptics/analytics with the setting off or no Firebase config:** no calls reach native code, nothing throws. → Task 7/8 tests `Haptics_SettingOff_NoCalls`, `Analytics_NoConfig_FallsBackToNull`.
5. **Real keys missing in a device build:** the game still runs on fakes with ads "not available" instead of crashing. → Task 9 test `Factory_EmptyKeys_UsesFakesWithNoFill`.

---

### Task 1: Install SDK packages and the Android module

**Files:**
- Modify: `Packages/manifest.json` (packages + OpenUPM scoped registry for `com.google`), `ProjectSettings/ProjectSettings.asset` (Android: IL2CPP, ARM64, min API 23; scripting define none yet)
- Create: `Packages/com.google.firebase.app-*.tgz`, `Packages/com.google.firebase.analytics-*.tgz` (Firebase Unity SDK tarballs, referenced as `file:` dependencies)
- Create: `docs/platform-setup.md` (what each package is, versions pinned, where keys go, what the user must create later)

**Interfaces:** none (infrastructure). Produces pinned package versions recorded in `docs/platform-setup.md`.

- [ ] **Step 1:** Install Android Build Support (+ OpenJDK, SDK & NDK tools) **and iOS Build Support** for 6000.3.26f1 with the Unity Hub CLI (`"Unity Hub.exe" -- --headless install-modules --version 6000.3.26f1 -m android android-sdk-ndk-tools android-open-jdk ios`); if the CLI refuses, ask the user to add the modules in Unity Hub. (iOS Build Support on Windows exports an Xcode project, which compiles all `UNITY_IOS` C# code here; only Objective-C and signing wait for the cloud Mac in Plan 6.)
- [ ] **Step 2:** Ask the user for permission to download the Firebase Unity SDK packages and to add OpenUPM as a scoped registry; then add `com.unity.services.levelplay` (9.5.x), `com.unity.purchasing` (5.4.x), `com.unity.ads.ios-support`, `com.google.ads.mobile`, `com.google.external-dependency-manager`, Firebase App + Analytics.
- [ ] **Step 3:** Run the EditMode suite headless — Expected: packages resolve, project compiles, `Passed: 229 Failed: 0` (no behaviour change yet).
- [ ] **Step 4:** Android build smoke: `-executeMethod BlockLeague.Editor.BuildTools.AndroidDevApk` (create `Assets/_Project/Scripts/Editor/BuildTools.cs`: builds `Builds/Android/BlockLeague-dev.apk`, development build, scenes from Build Settings, exits non-zero on failure). Also `-executeMethod BlockLeague.Editor.BuildTools.IosXcodeProject` (exports `Builds/iOS/` Xcode project, exits non-zero on failure). Expected: APK exists and the Xcode project exports with no C# compile errors; EDM resolution has no duplicate-class errors (record the resolved Google Mobile Ads / UMP versions; if the LevelPlay AdMob adapter and the GMA plugin disagree, pin the GMA plugin to the adapter's required SDK version and note it).
- [ ] **Step 5: Commit** `chore(platform): add ads, IAP, consent, analytics SDK packages and Android build`.

---

### Task 2: Interfaces for real stores and networks (Core + AppRoot)

**Files:**
- Modify: `Assets/_Project/Scripts/Core/Platform/IIapService.cs`, `IConsentService.cs`; Create: `IAnalyticsService.cs`, `IHapticsService.cs`, `AnalyticsEvents.cs`
- Modify: `Assets/_Project/Scripts/Services/FakeIapService.cs`, `FakeConsentService.cs`; Create: `FakeAnalyticsService.cs`, `NullAnalyticsService.cs`, `FakeHapticsService.cs`
- Modify: `Assets/_Project/Scripts/UI/AppRoot.cs` (`AppServices` gains `Analytics`, `Haptics`; routes unsolicited purchases; consent timeout), `ShopScreen.cs` (refresh in the restore callback)
- Test: `Assets/_Project/Tests/EditMode/AnalyticsEventsTests.cs` (Core), additions to `FlowPlayModeTests.cs`

**Interfaces:**
- Produces:
  - `IIapService` gains `void Initialize(Action<bool> ready); event Action<string /*productId*/, string /*transactionId*/> PurchaseCompleted; void ConfirmPurchase(string transactionId);` and `PurchaseOutcome.Pending`. Contract: `Purchase` answers `Success`/`Cancelled`/`Failed`/`Pending`; a `Pending` purchase, and any purchase delivered without a `Purchase` call, later arrives through `PurchaseCompleted`. `ConfirmPurchase` is called by the app only after the grant is saved.
  - `IAdsService` gains `void Initialize(bool personalized);` — called once by `AppRoot` right after consent resolves (answer or timeout); before that `IsRewardedReady`/`IsInterstitialReady` are false. `FakeAdsService.Initialize` records `InitializedPersonalized`.
  - `IConsentService`: doc contract "`done` is always invoked exactly once; errors and timeouts answer `false`" + `bool CanShowPrivacyOptions { get; } void ShowPrivacyOptions(Action done);`
  - `public interface IAnalyticsService { void SetConsent(bool granted); void Log(string name, params (string key, object value)[] parameters); }`
  - `public static class AnalyticsEvents` — constants for every §6.5 name and parameter key (`Score = "score"`, ...).
  - `public interface IHapticsService { void Light(); void Medium(); void Success(); }`
  - `FakeIapService`: `NextOutcome` may be `Pending`; `void DeliverLater(string productId)` raises `PurchaseCompleted` with a new transaction id; `List<string> Confirmed`.
  - `FakeConsentService`: `bool NeverAnswer`.
  - `FakeAnalyticsService { List<(string name, Dictionary<string, object> p)> Events; }`, `NullAnalyticsService` (no-op), `FakeHapticsService { int LightCount, MediumCount, SuccessCount; }`.
  - `AppRoot`: on `Iap.PurchaseCompleted` → `Profile.ApplyPurchase(id, tx)` (saves) → `Iap.ConfirmPurchase(tx)` → refresh Shop if visible; the same path for `Success` answers from `Purchase` (Shop/Starter popup no longer call `ApplyPurchase` directly). Consent request wrapped in a 10 s timeout (`AppRoot.ConsentTimeoutSeconds`, settable by tests) that resolves `false` once.

- [ ] **Step 1: Write failing tests**
  - Core: `AnalyticsEvents_NamesMatchSpec` (all §6.5 names, exact strings).
  - PlayMode: `UnsolicitedPurchase_IsGrantedAndSavedBeforeConfirm` (`_iap.DeliverLater("coins_5000")` after launch → coins +5000, saved profile shows it, `Confirmed` contains the tx, and the save happened before confirm — check by reading a fresh `PlayerProfile` inside the fake's confirm hook), `PendingPurchase_GrantsOnlyWhenDelivered` (`NextOutcome = Pending` → no coins; `DeliverLater` → coins), `SuccessfulPurchase_IsConfirmed`, `Restore_RefreshesShopAfterCallback`, `Consent_NoAnswer_TimesOutNonPersonalized` (`NeverAnswer`, timeout 0.2 s → first game starts, `Consent.Completed`, `AdsPersonalized == false`), `Ads_InitializedAfterConsent_WithItsAnswer`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** EditMode + PlayMode + dotnet — PASS.
- [ ] **Step 5: Commit** `feat(platform): extend store, consent, analytics and haptics interfaces`.

---

### Task 3: Analytics and haptics calls in the game flow

**Files:**
- Modify: `AppRoot.cs`, `GameController.cs` (move timing: game seconds, moves), `HomeScreen`/`DailyRewardScreen`/`ShopScreen`/`ResultsScreen`/`ReviveOffer`/`StarterPackPopup`/`GameHud` where the events happen
- Test: additions to `FlowPlayModeTests.cs`

**Interfaces:**
- Consumes: `IAnalyticsService`, `IHapticsService`, `AnalyticsEvents` (Task 2).
- Produces: `first_open` once per install (flag `PlayerState.FirstOpenLogged`, migrator default false), `tutorial_step` (`step` = `hint_1`, `hint_2`, `locked_play`), `game_start`, `game_end`, `revive`, `ad_shown` / `ad_failed` with placement, `cosmetic_purchase`, `iap_purchase`, `daily_reward_claim` (`day` 1–7), `offer_shown` (`offer = starter_pack`). Consent result → `Analytics.SetConsent(personalized)`. Haptics: `Light` on placement, `Medium` when lines clear, `Success` on a sport bonus; all skipped when `Settings.Haptics` is false (one guard in a `HapticsGate` wrapper created by `AppRoot`).

- [ ] **Step 1: Write failing tests** `Analytics_FirstLaunch_LogsFirstOpenOnce` (two launches → one event), `Analytics_GameEnd_HasScoreMovesSecondsAssist`, `Analytics_RewardedFailure_LogsAdFailedWithPlacement`, `Analytics_DailyClaim_LogsDay`, `Haptics_PlacementAndClear`, `Haptics_SettingOff_NoCalls`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement** (save migration adds `FirstOpenLogged`; Core test `Migrate_FirstOpenLoggedDefaultsFalse`). **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(platform): log analytics events and play haptics`.

---

### Task 4: Platform config and service factory

**Files:**
- Create: `Assets/_Project/Scripts/Data/PlatformConfig.cs` (ScriptableObject), `Assets/_Project/Data/PlatformConfig.asset` (empty keys), `Assets/_Project/Scripts/UI/ServiceFactory.cs`
- Modify: `MainSceneBuilder.cs` (assign the asset to `AppRoot.platform`), `AppRoot.cs` (`AppServices.Default()` → `ServiceFactory.Create(platform)`)
- Test: `Assets/_Project/Tests/EditMode/ServiceFactoryTests.cs` (Unity EditMode)

**Interfaces:**
- Produces:
  - `PlatformConfig : ScriptableObject { string levelPlayAppKeyAndroid, levelPlayAppKeyIos; string rewardedAdUnitAndroid, rewardedAdUnitIos, interstitialAdUnitAndroid, interstitialAdUnitIos; bool forceFakesOnDevice; bool HasAdKeys(RuntimePlatform p); string AppKey(RuntimePlatform p); ... }`
  - `public static class ServiceFactory { AppServices Create(PlatformConfig config, RuntimePlatform platform, bool isEditor); }` — Editor or `forceFakesOnDevice` → all fakes (`FakeAdsService` ready, `FakeIapService`, `FakeConsentService { Needs = false }`, `NullAnalyticsService`, `FakeHapticsService`); device → real adapters (Tasks 5–8), except ads fall back to `FakeAdsService { Ready = false }` when keys are empty (so the UI says "Ad not available" instead of granting free rewards).
  - Real adapters are created through `Func<...>` hooks registered by each adapter assembly (`ServiceFactory.RegisterAds(Func<PlatformConfig, IAdsService>)`, etc., via `[RuntimeInitializeOnLoadMethod]`), so the UI assembly never references SDK assemblies.

- [ ] **Step 1: Write failing tests** `Factory_Editor_UsesFakes`, `Factory_EmptyKeys_UsesFakesWithNoFill` (Android, no keys → ads not ready), `Factory_DeviceWithKeys_UsesRegisteredAdapters` (register stub factories → returned), `Factory_ForceFakes_Overrides`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(platform): add platform config and service factory`.

---

### Task 5: LevelPlay ads adapter

**Files:**
- Create: `Assets/_Project/Scripts/Platform/Ads/BlockLeague.Platform.Ads.asmdef` (refs Core, Data, UI-free; `Unity.Services.LevelPlay`; `defineConstraints` none, `includePlatforms` Android + iOS + Editor so it compiles and its pure parts are testable), `LevelPlayAdsService.cs`, `MainThreadOnce.cs`
- Test: `Assets/_Project/Tests/EditMode/MainThreadOnceTests.cs` (EditMode test asmdef references the Ads asmdef)

**Interfaces:**
- Consumes: `IAdsService`, `AdResult`, `AdPlacements`, `PlatformConfig`, `ServiceFactory.RegisterAds`.
- Produces:
  - `public sealed class MainThreadOnce<T> { MainThreadOnce(Action<T> target, float timeoutSeconds, T timeoutValue); void Post(T value); /* any thread, first call wins */ void Tick(float unscaledNow); /* main thread: delivers the posted value or the timeout value once */ bool Done; }` with a tiny `MainThreadPump` MonoBehaviour that ticks registered instances.
  - `LevelPlayAdsService : IAdsService` — `Initialize(personalized)` calls `LevelPlay.Init(appKey)` (consent itself is read by LevelPlay from UMP/TCF); `LevelPlayRewardedAd` and `LevelPlayInterstitialAd` objects created from the config's ad unit ids; `IsRewardedReady` = `IsAdReady()`; `ShowRewarded` maps `OnAdRewarded` → `Completed`, `OnAdClosed` without reward → `Skipped`, `OnAdDisplayFailed` / not ready → `Failed`, 8 s timeout → `Failed`; reloads after every show/failure with exponential backoff (2, 4, 8 … 64 s); `ShowInterstitial` always calls `done`. `LevelPlay.SetMetaData("is_test_suite", "enable")` only in development builds.

- [ ] **Step 1: Write failing tests** `MainThreadOnce_ForwardsOnceOnMainThread` (post from a `Task.Run` thread twice, tick on main → target called once with the first value), `MainThreadOnce_TimesOut`, `MainThreadOnce_PostAfterTimeout_Ignored`.
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement** `MainThreadOnce` and the adapter (the adapter itself is exercised on a device in Task 9; it compiles in the Editor). **Step 4: Run** — PASS; Android APK builds and the iOS Xcode project exports.
- [ ] **Step 5: Commit** `feat(platform): add LevelPlay ads adapter`.

---

### Task 6: Unity IAP 5 adapter

**Files:**
- Create: `Assets/_Project/Scripts/Platform/Iap/BlockLeague.Platform.Iap.asmdef` (refs Core, `UnityEngine.Purchasing`), `UnityIapService.cs`, `IapCatalog.cs`
- Test: `Assets/_Project/Tests/EditMode/IapCatalogTests.cs`

**Interfaces:**
- Produces:
  - `public static class IapCatalog { IReadOnlyList<(string Id, ProductKind Kind)> Products; }` — consumables `coins_500/1500/5000/12000`; non-consumables `remove_ads`, `starter_pack`, `champion_pack` (ids as spec §4.2, same ids on both stores).
  - `UnityIapService : IIapService` — `UnityIAPServices.StoreController()`; `Initialize` connects and fetches products and purchases (`FetchPurchases` on every launch so pending/interrupted orders replay); `OnPurchasePending` → `PurchaseCompleted(productId, transactionId)`; app calls `ConfirmPurchase(tx)` after saving → `StoreController.ConfirmPurchase(order)`; `Purchase` answers through the same pending path (`Success` only after the order is pending-confirmed) or `Cancelled`/`Failed` from `OnPurchaseFailed`, and `Pending` for deferred orders; `LocalizedPrice` = product `metadata.localizedPriceString`, falling back to the spec's USD prices before products load; `RestorePurchases` → `RestoreTransactions` (iOS) / `FetchPurchases` (Android), answering the owned non-consumable ids.

- [ ] **Step 1: Write failing tests** `Catalog_HasSpecProductsAndKinds`, `Catalog_IdsMatchIapRewards` (every id is known to `IapRewards`).
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS; APK builds and the iOS Xcode project exports.
- [ ] **Step 5: Commit** `feat(platform): add Unity IAP 5 adapter`.

---

### Task 7: Consent adapter (Google UMP + iOS ATT)

**Files:**
- Create: `Assets/_Project/Scripts/Platform/Consent/BlockLeague.Platform.Consent.asmdef` (refs Core, `GoogleMobileAds.Ump` / `GoogleMobileAds.Ump.Api`, `Unity.Advertisement.IosSupport` for iOS), `UmpAttConsentService.cs`
- Test: compile-only here; behaviour covered by Task 2's timeout test and the Task 9 device check.

**Interfaces:**
- Produces: `UmpAttConsentService : IConsentService` — `NeedsConsent` true until the first answer this install; `RequestConsent`: `ConsentInformation.Update(new ConsentRequestParameters(), err => …)` → `ConsentForm.LoadAndShowConsentFormIfRequired(err => …)` → on iOS, if ATT status is `NOT_DETERMINED`, `ATTrackingStatusBinding.RequestAuthorizationTracking()` and poll the status for up to 5 s → `done(personalized)` where personalized = `ConsentInformation.CanRequestAds()` and (iOS) ATT authorized; every error path calls `done(false)` exactly once (via `MainThreadOnce<bool>`). `ShowPrivacyOptions` → `ConsentForm.ShowPrivacyOptionsForm`. LevelPlay reads the UMP/TCF consent itself (LevelPlay ≥ 7.7); AdMob Additional Consent for ironSource/Unity/Vungle/AppLovin/Chartboost is configured on the AdMob side (documented in `docs/platform-setup.md`).
- iOS: add `NSUserTrackingUsageDescription` ("Your data is used to show you more relevant ads.") through a post-build step in `BuildTools` (iOS only).

- [ ] **Step 1:** Implement; **Step 2:** EditMode + PlayMode suites still green; APK builds and the iOS Xcode project exports. **Step 3: Commit** `feat(platform): add UMP and ATT consent adapter`.

---

### Task 8: Firebase Analytics and native haptics adapters

**Files:**
- Create: `Assets/_Project/Scripts/Platform/Analytics/BlockLeague.Platform.Analytics.asmdef` (refs Core, `Firebase.App`, `Firebase.Analytics`), `FirebaseAnalyticsService.cs`
- Create: `Assets/_Project/Scripts/Platform/Haptics/BlockLeague.Platform.Haptics.asmdef`, `AndroidHapticsService.cs`, `IosHapticsService.cs`, `Assets/Plugins/iOS/BlockLeagueHaptics.mm`
- Test: `Assets/_Project/Tests/EditMode/AnalyticsAdapterTests.cs` (pure parts)

**Interfaces:**
- Produces:
  - `FirebaseAnalyticsService : IAnalyticsService` — `FirebaseApp.CheckAndFixDependenciesAsync()`; until ready, events queue (max 50); if dependencies fail or config files are missing → becomes a no-op and logs one warning; `SetConsent(granted)` → `FirebaseAnalytics.SetAnalyticsCollectionEnabled(granted)` and consent mode (`ConsentType.AnalyticsStorage`, `AdStorage`, `AdUserData`, `AdPersonalization`); parameters mapped to `Parameter` (int/long/double/string only; other types → string).
  - `public static class AnalyticsParams { Parameter[] ToFirebase(...); }` is kept pure as `(string, object)[] → (string, string|long|double)[]` conversion in `AnalyticsParamMapper` so it can be tested without Firebase.
  - `AndroidHapticsService : IHapticsService` — `Vibrator` / `VibrationEffect.createPredefined(EFFECT_TICK | EFFECT_CLICK | EFFECT_HEAVY_CLICK)` on API 29+, `createOneShot(10|20|40 ms)` below; `IosHapticsService` — `UIImpactFeedbackGenerator` light/medium and `UINotificationFeedbackGenerator` success via `BlockLeagueHaptics.mm`.
  - `ServiceFactory` registration for both.

- [ ] **Step 1: Write failing tests** `ParamMapper_IntsLongsDoublesStrings`, `ParamMapper_OtherTypesBecomeStrings`, `Analytics_NoConfig_FallsBackToNull` (adapter constructed with a dependency checker stub that fails → `Log` does not throw and queues nothing).
- [ ] **Step 2: Run** — FAIL. **Step 3: Implement.** **Step 4: Run** — PASS; APK builds and the iOS Xcode project exports.
- [ ] **Step 5: Commit** `feat(platform): add Firebase analytics and native haptics adapters`.

---

### Task 9: Device build check and setup guide

**Files:**
- Modify: `docs/platform-setup.md` — step-by-step for the user: create the Unity Cloud project and LevelPlay app (Android + iOS) → copy app keys and ad unit ids into `PlatformConfig.asset`; create the Firebase project and download `google-services.json` / `GoogleService-Info.plist` into `Assets/`; create the AdMob account, link it in LevelPlay, publish the UMP GDPR message with Additional Consent vendors; later (Plan 6) create the store products with the ids from `IapCatalog`.
- Test: `ServiceFactoryTests` additions; manual device check list.

- [ ] **Step 1:** Export the iOS Xcode project and check the generated project contains `BlockLeagueHaptics.mm`, the ATT usage description in `Info.plist`, and the Firebase/UMP/LevelPlay pods in the `Podfile` (Objective-C compilation itself waits for Plan 6's cloud Mac). Build the development APK; if the user has an Android phone with USB debugging, install it (`adb install`) — with empty keys the app must run on fakes: ads "not available", purchases fake, no crash on launch, consent skipped. Record what was checked (or that no device was available) in the ledger.
- [ ] **Step 2:** Run all suites (EditMode, PlayMode, dotnet) — all green.
- [ ] **Step 3: Commit** `docs(platform): add platform setup guide and device check`.
