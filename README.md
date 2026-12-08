# Block League

A sports-themed block puzzle for iOS and Android, built by Dream Ninja with Unity 6. You drag three pieces at a time onto an 8x8 board, clear rows and columns, chain combos and trigger sport celebrations ("GOAL!", "SWISH!", "ACE!", "SPIKE!", "HOME RUN!").

> **Status: on hold.** Development is paused. The game is playable end to end in the Unity Editor and builds for Android and iOS (Xcode export), but it has not been released: store accounts, real ad/analytics keys, store products and the CI/release pipeline (the planned "Plan 6") do not exist yet. See [Status](#status).

## Contents

- [Gameplay](#gameplay)
- [Status](#status)
- [Branches](#branches)
- [Tech stack](#tech-stack)
- [Architecture](#architecture)
- [Data-driven design](#data-driven-design)
- [Repository layout](#repository-layout)
- [Monetization, consent and analytics](#monetization-consent-and-analytics)
- [Getting started](#getting-started)
- [Testing](#testing)
- [Building](#building)
- [Documentation](#documentation)
- [Credits](#credits) and [License](#license)

## Gameplay

The only mode in v1 is **All-Star**. Rules (the numbers live in a `GameConfig` asset, so they can be tuned without code):

- **Board and pieces.** 8x8 grid, a tray of three pieces, drag and drop, no rotation. The piece shows slightly above the finger, with a ghost of where it lands and a glow on lines it would complete. An invalid drop returns the piece to the tray. The shape set covers 1x1, bars 1x2 to 1x5, 2x2 and 3x3 squares, 2x3 / 3x2 rectangles, L, J, T, S, Z and two corner shapes. Every piece belongs to one of five sports (Football, Basketball, Tennis, Volleyball, Baseball).
- **Scoring.** 1 point per placed cell. A clear scores `cleared cells x 10 x simultaneous lines x combo multiplier`. The combo multiplier is `1 + 0.5 x (combo - 1)`; the combo resets after 3 moves without a clear.
- **Sport bonus.** A cleared line with at least 6 of 8 cells from one sport scores x1.5 and plays that sport's celebration; a line of 8 is "PERFECT" (x2). In v1 sports differ only in look and sound, not in score.
- **Clean Sheet.** An empty board after a clear gives +300.
- **Game over and revive.** The game ends when none of the three tray pieces fits. A player can continue once per game with a rewarded ad and up to 3 more times with coins (100, 200, 400). A revive first clears the three fullest lines without scoring, then swaps the tray for the most useful of 12 playable candidate trays.
- **Piece generation.** Weighted random, deterministic per seed (all randomness goes through an `IRandom`). A fairness rule makes at least one piece of a new tray fit when possible. An `AssistEvaluator` simulates candidate trays and picks helpful ones, with an assist level that is highest in game 1, fades over games 2 to 5 and settles at a floor. A "mercy" rule helps when the board is more than 70 percent full. The player is not told about any of this.
- **First game.** A guided first game with a hand hint: the first move clears a line, the second makes a combo and a sport celebration.
- **Meta game.** Coins (1 per 100 points, no bonus for a new best), a 7-day daily reward streak (20, 30, 40, 50, 60, 80, 150 coins), a shop with block skins (Classic, Neon, Retro Pixel, Gold Trophy) and field themes (Grass Pitch, Hardwood Court, Clay Court, Night Stadium), a Starter Pack offer for new players, Settings (sound, music, haptics, privacy choices) and an encrypted local save.
- **Feel.** Animated placement and line clears with a wave, pooled particles, screen shake, praise text (`NICE PLAY!` for 2 lines, `GREAT SHOT!` for 3, `UNSTOPPABLE!` for 4+, `CLEAN SHEET!`), five sport-specific celebration motions, combo text, sounds, music and haptics. Effects never block input.

Portrait only, English UI text, bundle id `com.dreamninja.blockleague`, store title "Block League: Sports Puzzle".

## Status

Work was planned as a series of plans in [`docs/superpowers/plans/`](docs/superpowers/plans/). The plan checkboxes were never ticked, so this table is taken from the git history.

| Plan | Scope | State | Branch |
|---|---|---|---|
| 1. Core gameplay | Engine-free rules core, board, pieces, scoring, generation, assist, drag-and-drop view | Done | `main` |
| 2. Economy and save | Wallet, shop, daily reward, offers, ad policy, IAP grants, encrypted crash-safe save, migration | Done | `main` |
| 3. Screens and flow | Splash, Home, Daily Reward, Shop, Settings, Pause, Revive, Results, Starter Pack popup, tutorial hints; one `Main` scene | Done | `main` |
| 4. Platform services | LevelPlay ads, Unity IAP 5, UMP + ATT consent, Firebase Analytics, haptics, behind interfaces; plus platform setup guide, Android and iOS build entry points | Done (code complete, keys not filled in) | `main` |
| 5A. Look | Code-generated art (blocks, ball icons, fields, UI pieces, app icon, splash), four skins, four fields, restyled UI, Lilita One and Nunito fonts | Done | `plan-5a-look` |
| 5B. Feel | Feedback planner, animations, particles, shake, praise and combo text, sport motions, synthesized sounds, CC0 sounds, two music tracks, optional announcer voice import | Done | `plan-5b-feel` |
| 6. Build and release | GitHub Actions + GameCI + fastlane, TestFlight/Play builds, store listings, privacy policy | Not started | none |

The last recorded test runs (6 Nov 2026, local result files, not committed) were 539 EditMode tests (538 passed, 1 skipped) and 222 PlayMode tests, all green. The branch has changed since; re-run the gates before relying on those numbers. A 6 Nov Android development APK and iOS Xcode export built successfully, apart from the expected missing-Firebase-config error.

Not done: real LevelPlay/AdMob/Firebase configuration, store products, privacy policy page, CI, store listings, device testing of ads, purchases and consent, and the on-device checklist in [`docs/platform-setup.md`](docs/platform-setup.md).

## Branches

| Branch | Contents |
|---|---|
| `main` | Plans 1 to 4 plus the coin-revive change. Behind the other two: it has no art, sound or feel work. |
| `plan-5a-look` | `main` plus Plan 5A (29 commits): procedural art, skins and fields, UI restyle, fonts, splash, app icon. |
| `plan-5b-feel` | `plan-5a-look` plus Plan 5B (36 commits): juice, sport celebrations, audio. **This is the most complete branch** and the one to check out. |

The branches are stacked (`main` -> `plan-5a-look` -> `plan-5b-feel`) and none has been merged back yet.

## Tech stack

| | |
|---|---|
| Engine | Unity **6000.3.26f1** (Unity 6 LTS), `ProjectSettings/ProjectVersion.txt` |
| Rendering | Universal Render Pipeline 17.3.0 with the 2D renderer, linear color space |
| Platforms | Android (IL2CPP, ARM64, min API 25) and iOS (Xcode project export; compiling and signing need a Mac) |
| Input | Input System 1.20.0 |
| UI | uGUI 2.0.0 and TextMeshPro, screens built from code at runtime (no hand-made prefabs) |
| Tests | Unity Test Framework 1.6.0, NUnit, plus a plain `dotnet test` project for the engine-free assemblies |
| Version control | Git with Git LFS for binaries (`*.png`, `*.psd`, `*.wav`, `*.mp3`, `*.ogg`, `*.ttf`, `*.otf`, `*.fbx`, `*.tgz`) |

Key packages (`Packages/manifest.json`):

| Package | Version | Used for |
|---|---|---|
| `com.unity.services.levelplay` | 9.5.1 | Ad mediation |
| `com.unity.purchasing` | 5.4.4 | In-app purchases (StoreController API) |
| `com.google.ads.mobile` | 11.5.0 (OpenUPM) | Google Mobile Ads plugin, UMP consent |
| `com.google.external-dependency-manager` | 1.2.190 (OpenUPM) | Native dependency resolution |
| `com.google.firebase.app`, `com.google.firebase.analytics` | 13.17.0 (local `.tgz` in `Packages/`, via LFS) | Analytics |
| `com.unity.ads.ios-support` | 1.0.1 | iOS App Tracking Transparency |
| `com.unity.render-pipelines.universal` | 17.3.0 | URP |
| `com.unity.inputsystem` | 1.20.0 | Input |
| `com.unity.ugui` | 2.0.0 | uGUI / TextMeshPro |
| `com.unity.test-framework` | 1.6.0 | Tests |

Pin reasons (Firebase 13.17.0 rather than 14, Google Mobile Ads 11.5.0 rather than 11.6.0, min API 25) are in [`docs/platform-setup.md`](docs/platform-setup.md) section 9.

## Architecture

The game is split into assemblies (`*.asmdef`) so that rules stay engine-free and testable, and so that SDKs never leak into game code. Each assembly below lives under `Assets/_Project/Scripts/`.

| Assembly | Job |
|---|---|
| `BlockLeague.Core` | All rules, engine-free (`noEngineReferences`): board, pieces, scoring, piece generation and assist, game session and snapshots, economy (wallet, inventory, shop, daily reward, offers, ad policy, IAP rewards), save codec and migration (AES + HMAC), app flow decisions, the feedback planner, and the service interfaces (`IAdsService`, `IIapService`, `IConsentService`, `IAnalyticsService`, `IHapticsService`, `IClock`, `ISaveStore`). References nothing. |
| `BlockLeague.Art` | Engine-free procedural art: draws blocks, ball icons, fields, UI pieces, effects, splash and app icon into an RGBA canvas and encodes PNG. References nothing. |
| `BlockLeague.Sound` | Engine-free sound synthesizer (SFX recipes, music, WAV encoder). Editor-only: the generated WAVs are what ships, the player never runs the synthesizer. References Core. |
| `BlockLeague.Data` | ScriptableObject definitions (`GameConfigAsset`, `FeelConfigAsset`, `ModeDefinition`, `SportDefinition`, `PlatformConfig`, `ArtLibrary`, `SoundLibrary`) mapped to Core config. References Core, Art. |
| `BlockLeague.Services` | Unity implementations of Core interfaces that are not SDK-specific: JSON serializer, file save store, clocks, main-thread helpers, and the `Fake*` services used in the Editor and tests. References Core. |
| `BlockLeague.Game` | The playable board: board, tray and piece views, drag controller, camera fit, `GameController`, `PlayerProfile`, board animation, effects and audio playback. References Core, Art, Data, Services. |
| `BlockLeague.UI` | App shell and screens: `AppRoot`, `ScreenRouter`, `UiFactory`, all screens and popups, `ServiceFactory`, feel and celebration players. References Core, Art, Data, Services, Game. |
| `BlockLeague.Platform.Ads` / `.Analytics` / `.Consent` / `.Haptics` / `.Iap` | One small adapter assembly per SDK (LevelPlay, Firebase, UMP + ATT, Android/iOS native haptics, Unity IAP). Compiled for Android, iOS and the Editor only. Each references Core, Data, Services, UI and its SDK, and registers a creator with `ServiceFactory` at startup. |
| `BlockLeague.Editor` | Editor-only tools: art, sound and font generators, default data builder, main scene builder, voice importer, `BuildTools`, iOS post-build step. |
| `BlockLeague.Core.Tests` | EditMode tests (Editor platform). |
| `BlockLeague.Game.Tests` | PlayMode tests. |

Dependency direction (an arrow means "references"):

```mermaid
graph TD
    Core["Core (engine-free)"]
    Art["Art (engine-free)"]
    Sound["Sound (engine-free, Editor only)"]
    Data --> Core
    Data --> Art
    Services --> Core
    Game --> Core
    Game --> Art
    Game --> Data
    Game --> Services
    UI --> Game
    UI --> Data
    UI --> Services
    UI --> Core
    UI --> Art
    Sound --> Core
    Platform["Platform.Ads / Analytics / Consent / Haptics / Iap"] --> UI
    Platform --> Services
    Platform --> Data
    Platform --> Core
    Platform -.-> SDKs["LevelPlay, Firebase, UMP/ATT, Unity IAP"]
    Editor --> UI
    Editor --> Game
    Editor --> Data
    Editor --> Sound
    Editor --> Art
    Editor --> Core
    Tests["Core.Tests / Game.Tests"] --> UI
    Tests --> Game
    Tests --> Core
```

Rules of the layout:

- **Nothing in Core knows about Unity or any SDK.** Everything that needs the outside world goes through an interface in `Core/Platform` or `Core/Economy` (`IClock`, `ISaveStore`, ...). That is why `tools/CoreTests` can compile Core, Art and Sound (plus the engine-free tests) with plain `dotnet`.
- **SDKs sit behind interfaces.** Game and UI code never call an SDK. `UI/ServiceFactory` returns fakes in the Editor, with `PlatformConfig.forceFakesOnDevice`, or when an adapter is missing or throws; on a device it uses the registered real adapters. Real ads need the LevelPlay keys *and* a registered consent adapter.
- **Callbacks are guaranteed.** Every ads, IAP and consent callback is delivered exactly once on the main thread; an SDK that never answers is turned into a failure after a timeout (ads 8 s, consent 10 s excluding time the form is on screen).
- **Effects are cosmetic.** `FeedbackPlanner` (Core) turns each game moment into ordered `FeedbackCue`s; `FeelPlayer` in UI schedules them. Board state updates immediately; animations are pooled and never delay the next move.
- **Flow decisions are pure.** `AppFlow` in Core decides what comes after what; screens in UI render and route.

## Data-driven design

A new sport or mode is meant to need data, not code (a v1 goal in the spec).

- `ModeDefinition` (`Assets/_Project/Data/Modes/AllStar.asset`): the list of sports and the grid size.
- `SportDefinition` (`Assets/_Project/Data/Sports/*.asset`): id, display name, colour and celebration text for each of the five sports.
- `GameConfigAsset` (`GameConfig.asset`): scoring, combo, sport bonus, Clean Sheet, assist curve, mercy and revive settings.
- `FeelConfigAsset` (`FeelConfig.asset`): timings and intensities of the juice.
- `PlatformConfig` (`PlatformConfig.asset`): LevelPlay app keys and ad unit ids per platform (shipped empty), `forceFakesOnDevice`.
- `ArtLibrary` and `SoundLibrary`: sprite and clip lookups by key/id. A missing sprite or an unknown cosmetic id falls back and never throws.
- Cosmetic ids and prices, IAP product ids and rewards, and coin packs are code-level catalogues in Core (`CosmeticCatalog`, `IapCatalog`, `IapRewards`, `CoinPacks`).

## Repository layout

```
Assets/_Project/
  AppIcon/            generated app icon sources
  Art/
    Brand/            Dream Ninja wordmark PNGs (splash)
    Fonts/            Lilita One, Nunito and their SDF assets, OFL licence texts
    Generated/        PNGs written by the art generator (deterministic, LFS)
    ArtLibrary.asset
  Audio/
    CC0/              approved Kenney CC0 clips (see CREDITS.md)
    Generated/        synthesized fallback WAVs (deterministic)
    Voice/            optional announcer clips (empty without recordings)
    SoundLibrary.asset
  Data/               GameConfig, FeelConfig, PlatformConfig, Modes/, Sports/
  Scenes/Main.unity   the single scene (splash is its first screen)
  Scripts/            the assemblies described above
    Core/  Board  Economy  Feel  Flow  Generation  Pieces  Platform  Random  Save  Scoring  Session
    Art/  Data/  Editor/  Game/  Services/  Sound/  UI/ (with Screens)
    Platform/  Ads  Analytics  Consent  Haptics  Iap
  Tests/
    EditMode/         BlockLeague.Core.Tests
    PlayMode/         BlockLeague.Game.Tests
tools/
  run-tests.ps1       runs the Unity EditMode or PlayMode suite headless
  CoreTests/          CoreTests.csproj: dotnet test project over Core, Art, Sound and the engine-free EditMode tests
docs/
  specs/              parent design spec (Turkish)
  superpowers/plans/  implementation plans 1 to 5B
  superpowers/specs/  Plan 5A and 5B design specs
  platform-setup.md   keys, release blockers, builds, device checklist, package pins
  screenshots/        captures from plans 1, 3 and 5A
Packages/             manifest.json and the Firebase .tgz archives (LFS)
CREDITS.md            fonts, CC0 sounds, tools and their licences
Builds/               build output (git-ignored): Android/, iOS/
```

Git-ignored outputs: `Library/`, `Logs/`, `UserSettings/`, `Builds/`, generated `*.csproj`/`*.slnx`, `TestResults*.xml`, `Assets/GeneratedLocalRepo/`, and the Firebase config files (`google-services.json`, `GoogleService-Info.plist`).

## Monetization, consent and analytics

What is implemented, and what is real versus stubbed:

| Area | Implementation | Real or stubbed |
|---|---|---|
| Ads | `LevelPlayAdsService` (LevelPlay mediation with AdMob). Placements: rewarded `revive`, `double_coins`, `shop_coins`; interstitial `results_exit`. The next ad preloads after each show or failure. | **Code is real; no keys.** `PlatformConfig` ships empty, so builds run with ads reported as "Ad not available". The Google Mobile Ads settings asset holds Google's public *sample* app ids only so the build passes (a documented release blocker). The Editor always uses `FakeAdsService`. |
| Ad rules | `AdPolicy`: no interstitial in the first 3 games, at most every 2nd game end, at least 90 s apart, never with Remove Ads. Rewarded ads stay available after Remove Ads. Ads failing never blocks the flow. | Real, unit-tested. |
| IAP | `UnityIapService` (Unity IAP 5). Products: consumable coin packs `coins_500` / `coins_1500` / `coins_5000` / `coins_12000`; non-consumables `remove_ads`, `starter_pack` (once, 48 h from first open), `champion_pack`. Grants are applied and saved before the store transaction is confirmed; duplicate deliveries are rejected by transaction id; restores never regrant coins; a Restore Purchases button exists. | **Code is real; store products do not exist yet.** Planned prices are in `IapCatalog` and `docs/platform-setup.md`. The Editor uses `FakeIapService`. |
| Consent | `UmpAttConsentService`: Google UMP consent update on every launch, form only when required, iOS ATT prompt, and the answer is derived from the stored IAB TCF purposes (not UMP's `CanRequestAds()` alone). Analytics and ad personalization are separate answers. Settings has "Manage privacy choices". | **Code is real; the AdMob GDPR message is not published.** Editor and `forceFakesOnDevice` use `FakeConsentService`. |
| Analytics | `FirebaseAnalyticsService` plus a null fallback. Events: `first_open`, `tutorial_step`, `game_start`, `game_end`, `revive`, `ad_shown`, `ad_failed`, `cosmetic_purchase`, `iap_purchase`, `daily_reward_claim`, `offer_shown`. No personal data. Collection is off until the player consents. | **Code is real; needs `google-services.json` / `GoogleService-Info.plist`** (git-ignored, never committed). Without them analytics is off and the build logs one expected error. |
| Haptics | Android Vibrator and iOS Taptic adapters (light, medium, success), gated by the Haptics setting. | Real; needs a device to feel. |
| Save | Versioned JSON, AES-encrypted, HMAC-verified, atomic write with a backup copy; the active game survives a restart. | Real. |

No real app key, ad unit id or Firebase config is committed. See [`docs/platform-setup.md`](docs/platform-setup.md) for where each key goes and the full list of release blockers. The spec also calls for a public privacy policy page and store privacy forms; those are not done.

## Getting started

1. Install Unity Hub and Unity **6000.3.26f1** with the Android Build Support (SDK, NDK, OpenJDK) and iOS Build Support modules.
2. Install [Git LFS](https://git-lfs.com) and clone: `git lfs install`, then `git clone https://github.com/mesatg/block-league.git`, then `git checkout plan-5b-feel`.
3. Open the folder in Unity Hub. On the first open Unity resolves packages (OpenUPM scoped registry, Firebase tarballs from `Packages/`) and runs the External Dependency Manager.
4. Open `Assets/_Project/Scenes/Main.unity` and press Play. In the Editor every platform service is a fake: ads succeed instantly, purchases are simulated, there is no consent form.
5. Optional: if the generated art or sounds are missing, run the menu items `Block League > Generate Art` and `Block League > Generate Sounds` (see [`docs/platform-setup.md`](docs/platform-setup.md), "Regenerating art and fonts" and "Regenerating sounds"). Without generated art the game draws white placeholder squares and logs one warning.

## Testing

Three layers. Counts only grow from plan to plan; each task is expected to pass all three.

1. **Fast loop, plain .NET (no Unity needed).** `tools/CoreTests/CoreTests.csproj` (net8.0, NUnit) compiles Core, Art, Sound and the EditMode tests that do not need `UnityEngine`:

   ```
   dotnet test tools/CoreTests
   ```

   EditMode test files that need Unity are listed in the project's `Exclude` list.

2. **Unity EditMode** (Editor must be closed; only one Unity process may open the project):

   ```
   powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-tests.ps1 -Platform EditMode
   ```

3. **Unity PlayMode:**

   ```
   powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-tests.ps1 -Platform PlayMode
   ```

`tools/run-tests.ps1` runs the Unity executable headless and writes `TestResults-<Platform>.xml` to the repo root (git-ignored). Unity batch runs can dirty `Assets/Settings/*.asset` and files under `Assets/LevelPlay/Editor/`; revert those before committing.

## Building

Build entry points are in `Assets/_Project/Scripts/Editor/BuildTools.cs`. Only one Unity process may open the project at a time. Output goes to `Builds/` (git-ignored).

- **Android development APK** (`Builds/Android/BlockLeague-dev.apk`, IL2CPP, ARM64). The Android toolchain rejects non-ASCII paths, so build through an ASCII junction (PowerShell example; adjust the target to your clone):

  ```
  cmd /c mklink /J C:\bl-build "<path to your clone>"
  Start-Process -Wait "C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Unity.exe" -ArgumentList '-batchmode','-quit','-projectPath','C:\bl-build','-executeMethod','BlockLeague.Editor.BuildTools.AndroidDevApk','-logFile','C:\bl-build\Logs\android.log'
  ```

  If your clone path is plain ASCII you can pass it directly as `-projectPath`.

- **iOS Xcode export** (`Builds/iOS`; no Mac needed to export, a Mac is needed to compile and sign):

  ```
  Start-Process -Wait "C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Unity.exe" -ArgumentList '-batchmode','-quit','-projectPath','.','-executeMethod','BlockLeague.Editor.BuildTools.IosXcodeProject','-logFile','Logs/ios.log'
  ```

  On a Mac run `pod install` in the export folder and open the `.xcworkspace`. The `IosPostBuild` step writes the ATT usage text and turns Firebase collection off in `Info.plist`.

- Both builds log one Firebase "missing configuration" error until the Firebase config files are added; the build result is still `Succeeded`.
- **Regenerate art, fonts, sounds, voice.** Batch entry points: `BlockLeague.Editor.ArtGenerator.GenerateBatch`, `BlockLeague.Editor.FontAssetBuilder.Build`, `BlockLeague.Editor.SoundGenerator.GenerateBatch`, `BlockLeague.Editor.VoiceImporter.ImportBatch`. All generators are deterministic: a rerun changes no file.

Release builds (AAB, TestFlight), CI and store listings are not set up. Read the release blockers in [`docs/platform-setup.md`](docs/platform-setup.md) before shipping anything.

## Documentation

- [Parent design spec (Turkish)](docs/specs/2026-10-18-block-league-v1-design.md): rules, economy, screens, architecture, test strategy.
- Plans: [1 Core gameplay](docs/superpowers/plans/2026-10-18-plan-1-core-gameplay.md), [2 Economy and save](docs/superpowers/plans/2026-10-18-plan-2-economy-save.md), [3 Screens and flow](docs/superpowers/plans/2026-10-18-plan-3-screens-flow.md), [4 Services](docs/superpowers/plans/2026-10-18-plan-4-services.md), [5A Look](docs/superpowers/plans/2026-10-20-plan-5a-look.md), [5B Feel](docs/superpowers/plans/2026-10-23-plan-5b-feel.md).
- Sub-specs: [5A Look design](docs/superpowers/specs/2026-10-20-plan-5a-look-design.md), [5B Feel design](docs/superpowers/specs/2026-10-23-plan-5b-feel-design.md).
- [Platform setup guide](docs/platform-setup.md): accounts, keys, release blockers, builds, device checklist, package pins.
- Screenshots in [`docs/screenshots/`](docs/screenshots/).

Plans and the parent spec are written partly in Turkish and partly in English, and refer to a few paths (for example `docs/superpowers/specs/`) that exist only on the `plan-5a-look` and `plan-5b-feel` branches.

## Credits

Fonts (Lilita One, Nunito, Liberation Sans, all SIL OFL 1.1) and the CC0 sound and music credits are listed in [CREDITS.md](CREDITS.md).

## License

No license yet (all rights reserved).
