# Platform setup guide

This guide covers the accounts you create, where each key goes, what blocks a release, how to build, and what to check on a real device. The code for ads, purchases, consent, analytics and haptics is finished and sits behind interfaces. With empty ad keys only ads fall back to a fake ("Ad not available"); consent (UMP/ATT), purchases (Unity IAP), analytics and haptics still use the real adapters on a device. Analytics stays unavailable until the Firebase config files are added. Turn on `forceFakesOnDevice` for an all-fakes device run.

## 1. Quick status

| Area | In the repo | You still need |
|---|---|---|
| Ads (LevelPlay + AdMob) | Integrated, keys empty | LevelPlay app keys, ad unit ids, real AdMob app ids |
| Consent (UMP + iOS ATT) | Integrated | Publish the AdMob GDPR message |
| Analytics (Firebase) | Integrated, off until consent | `google-services.json`, `GoogleService-Info.plist` |
| IAP (Unity IAP 5) | Integrated | Store products (Plan 6) |
| Haptics | Android Vibrator and iOS Taptic | Nothing |

## 2. Release blockers

Do not ship a release build until all of these are done.

1. **Replace the sample AdMob app ids.** `Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset` holds Google's public SAMPLE ids (`ca-app-pub-3940256099942544~3347511713` Android, `~1458002511` iOS) only so the Google Mobile Ads build step passes (it fails on an empty id). Set the real AdMob app ids in Unity: Assets > Google Mobile Ads > Settings. Shipping with the sample ids means no ad revenue and a store policy risk.
2. Fill `PlatformConfig.asset` with real LevelPlay keys (section 3).
3. Add the two Firebase config files (section 4).
4. Publish the AdMob UMP GDPR message (section 5). An unpublished message means the consent form never appears.
5. Create the store products (section 6, Plan 6).
6. Turn off `forceFakesOnDevice` in `PlatformConfig.asset` (default is off).

## 3. Ads: LevelPlay and AdMob

1. Create a Unity account and a Unity Cloud project. Open the LevelPlay dashboard and add an app for Android (`com.dreamninja.blockleague`) and one for iOS (same bundle id).
2. For each app, copy the **app key**, then create one **rewarded** and one **interstitial** ad unit and copy their ids.
3. Put them in `Assets/_Project/Data/PlatformConfig.asset` (Inspector):

| Field | Value |
|---|---|
| `levelPlayAppKeyAndroid` / `levelPlayAppKeyIos` | LevelPlay app key per platform |
| `rewardedAdUnitAndroid` / `rewardedAdUnitIos` | rewarded ad unit id |
| `interstitialAdUnitAndroid` / `interstitialAdUnitIos` | interstitial ad unit id |
| `forceFakesOnDevice` | keep off; turn on only to test fakes on a device |

   Real ads are used only when the LevelPlay app key, the rewarded unit id and the interstitial unit id for that platform are all set and the consent adapter is registered; otherwise ads fall back to a fake.
4. Create an AdMob account, add the Android and iOS apps, and note the **AdMob app ids** (they look like `ca-app-pub-XXXXXXXXXXXXXXXX~YYYYYYYYYY`). Enter them in the Google Mobile Ads settings (release blocker 1).
5. In LevelPlay, link the AdMob account and enable the AdMob network. Adapters for other networks are added the same way. If an adapter requires a different Google Mobile Ads SDK version, pin the GMA plugin to it and record it in section 8.

## 4. Analytics: Firebase

1. Create a Firebase project. Add an Android app and an iOS app, both with bundle id `com.dreamninja.blockleague`.
2. Download `google-services.json` (Android) and `GoogleService-Info.plist` (iOS) and place both in `Assets/` (the root of the Assets folder). They are git-ignored; never commit them or post them publicly.
3. Without the files the app treats analytics as off. The build still succeeds, but it logs one error ("Could not locate google-services.json" / "Building without Firebase configuration"). That error is expected until the files exist.
4. Collection stays off until the player consents: `FIREBASE_ANALYTICS_COLLECTION_ENABLED=false` is written to the iOS `Info.plist` and the Android manifest flag is off, and consent-mode defaults are denied.
5. iOS note: Firebase is added to the Xcode project through Swift Package Manager (firebase-ios-sdk 12.19.0), not as a CocoaPod, so it does not appear in the `Podfile`.

## 5. Consent: UMP and ATT

1. In AdMob go to Privacy and messaging. Create the **GDPR message** for the app and **publish** it.
2. In the message's Additional Consent (ad technology providers) settings, select the mediation vendors: **ironSource, Unity, Vungle, AppLovin, Chartboost**.
3. Enable the privacy options entry point. Settings > "Manage privacy choices" reopens the form.
4. iOS: the App Tracking Transparency text "Your data is used to show you more relevant ads." is written into `Info.plist` as `NSUserTrackingUsageDescription` by the post-build step `IosPostBuild`. It overrides the text in the GMA settings asset. `IosPostBuild` edits the plist XML directly (no `UnityEditor.iOS.Xcode`), so the Editor assembly compiles without the iOS module and the edits run even when `BuildTools.IosXcodeProject` switches to iOS from another target.
5. `UmpAttConsentService` (`Assets/_Project/Scripts/Platform/Consent/`) runs on every launch: the UMP consent update (Google requires it each launch), the UMP form only when UMP says it is required, then ATT on iOS. The answer is not UMP's `CanRequestAds()` alone (that is also true after "Do not consent"): it reads the IAB TCF values UMP stores (`IABTCF_gdprApplies`, `IABTCF_PurposeConsents`; Android default SharedPreferences, iOS NSUserDefaults). Where GDPR applies, analytics needs TCF purpose 1 and personalized ads need purposes 1, 3 and 4; elsewhere both are allowed, and on iOS personalized ads also need ATT. Analytics and ad personalization are separate answers (Firebase `analytics_storage` vs `ad_storage`/`ad_user_data`/`ad_personalization`). The ad answer goes to LevelPlay through `LevelPlayPrivacySettings.SetGDPRConsent` before `LevelPlay.Init`; LevelPlay also reads the TCF string itself.
6. The launch waits up to 10 s for the consent SDK to answer, but time while the UMP form or the ATT prompt is on screen does not count. If the SDK never answers, the launch continues with the last saved answer (denied on a first launch) and a late answer is still saved.

## 6. In-app purchases (Plan 6)

Create these products in Google Play Console and App Store Connect with exactly these ids (source: `IapCatalog` in `Assets/_Project/Scripts/Core/Platform`). Prices are the planned ones from `IapCatalog`.

| Product id | Type | Planned price |
|---|---|---|
| `coins_500` | Consumable | $0.99 |
| `coins_1500` | Consumable | $2.99 |
| `coins_5000` | Consumable | $7.99 |
| `coins_12000` | Consumable | $14.99 |
| `remove_ads` | Non-consumable | $3.99 |
| `starter_pack` | Non-consumable | $4.99 |
| `champion_pack` | Non-consumable | $14.99 |

## 7. Building

Batch methods are in `Assets/_Project/Scripts/Editor/BuildTools.cs`. Only one Unity process may open the project at a time.

- **Android development APK** (`Builds/Android/BlockLeague-dev.apk`, IL2CPP, ARM64, about 90 MB). The Android toolchain rejects the non-ASCII `Masaüstü` path, so build from an ASCII junction:

```
cmd /c mklink /J C:\bl-build "C:\Users\esatg\OneDrive\Masaüstü\DreamNinja\BlockLeague"
Start-Process -Wait "C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Unity.exe" -ArgumentList '-batchmode','-quit','-projectPath','C:\bl-build','-executeMethod','BlockLeague.Editor.BuildTools.AndroidDevApk','-logFile','C:\bl-build\Logs\android.log'
```

- **iOS Xcode export** (`Builds/iOS`, no Mac needed; compiling and signing need a Mac, planned for Plan 6):

```
Start-Process -Wait "C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Unity.exe" -ArgumentList '-batchmode','-quit','-projectPath','.','-executeMethod','BlockLeague.Editor.BuildTools.IosXcodeProject','-logFile','Logs/ios.log'
```

  On the Mac run `pod install` in the export folder and open the generated `.xcworkspace`. The export contains `Libraries/Plugins/iOS/BlockLeagueHaptics.mm`; `Info.plist` has `NSUserTrackingUsageDescription` and `FIREBASE_ANALYTICS_COLLECTION_ENABLED=false`; the `Podfile` lists Google-Mobile-Ads-SDK, GoogleUserMessagingPlatform and IronSourceSDK plus the Unity Ads adapter; Firebase comes in via Swift Package Manager.

- Both builds log a Firebase "missing configuration" error until section 4 is done (build result still `Succeeded`).
- Batch builds dirty `Assets/Settings/*.asset` and `Assets/LevelPlay/Editor/LevelPlayVersions.json`. Revert them from the repo root (`git checkout -- Assets/Settings Assets/LevelPlay/Editor/LevelPlayVersions.json`) before committing; this discards any edits to those files.
- Tests: `dotnet test tools/CoreTests`, and `tools/run-tests.ps1 -Platform EditMode` / `-Platform PlayMode`.

### Regenerating art and fonts

All game art is generated by code; there are no hand-drawn images. The generator is deterministic, so a rerun changes no file (`git status` stays clean).

- **Art**: menu `Block League > Generate Art`, or in batch mode `-executeMethod BlockLeague.Editor.ArtGenerator.GenerateBatch` (Editor closed, project path `C:\bl-build`). It writes the PNGs under `Assets/_Project/Art/Generated/`, the `GameAtlas` and `UiAtlas` sprite atlases, the `ArtLibrary` asset (`Assets/_Project/Art/ArtLibrary.asset`) and the app icons (the generator also sets the Android and iOS icons). A painter that throws stops the whole run with a non-zero exit and leaves the previous files untouched. If sport colours change, run `BlockLeague.Editor.DefaultDataBuilder` first.
- **Fonts**: `BlockLeague.Editor.FontAssetBuilder.Build` rebuilds the static TextMeshPro font assets from the TTFs in the repo (Lilita One Regular, Nunito ExtraBold and Bold). Sources and licences are listed in `CREDITS.md`; only those approved files may be used.
- A fresh clone without the generated files still starts: `PlaceholderSprites` draws white squares and logs one warning until the generator is run.

### Regenerating sounds

Every fallback sound is synthesized by code (`SoundRecipes`), so a fresh clone has a full sound set without downloads.

- **Sounds**: menu `Block League > Generate Sounds`, or in batch mode `-executeMethod BlockLeague.Editor.SoundGenerator.GenerateBatch` (Editor closed). It writes the WAVs under `Assets/_Project/Audio/Generated/`, sets the importers (mono, Vorbis, decompress on load; the music streams; normalize off) and fills `Assets/_Project/Audio/SoundLibrary.asset`. The output is deterministic: a rerun writes 0 files.
- **CC0 sounds**: approved Kenney (kenney.nl, CC0) files live in `Assets/_Project/Audio/CC0/` and are assigned per `SoundId` in `SoundLibrary`. The generator never replaces a library entry whose clip is not under `Audio/Generated/`, so CC0 clips take precedence. To swap a sound, drop the file into `Audio/CC0/`, assign it to the id in the `SoundLibrary` asset and list it in `CREDITS.md`. To go back to the generated sound, assign the clip from `Audio/Generated/` again.
- Ids without a CC0 file stay generated: the combo notes, Whistle, CrowdShort, CrowdLong, Swish, Racket, BatCrack and Music.

## 7b. Announcer voice

The game has an optional announcer: it says the word of the big text ("GOAL!", "SWISH!", "ACE!", "SPIKE!", "HOME RUN!", "PERFECT!", "CLEAN SHEET!", "NICE PLAY!", "GREAT SHOT!", "UNSTOPPABLE!") and "NEW BEST!" on the results screen. It is recorded by the developer and works with no recordings at all: a word without a clip is skipped silently. While a word plays the music ducks to the popup level.

1. Record each word and save it as a WAV (mono or stereo, 16 or 24 bit, any sample rate) in `voice-recordings/`, next to the repo folder (`../voice-recordings` from the project root). mp3 and m4a are not read: the importer lists them as "convert to WAV" and skips them.
2. Name the files exactly: `goal`, `swish`, `ace`, `spike`, `home_run`, `perfect`, `clean_sheet`, `nice_play`, `great_shot`, `unstoppable`, `new_best` (plus `.wav`). Several takes are fine: `goal_1.wav`, `goal_2.wav`, ... The importer uses `goal_best.wav` if it exists, else `goal.wav`, else the lowest number.
3. Import with the Editor menu **Block League/Import Voice Recordings**, or in batch (Editor closed):
   `Unity.exe -batchmode -nographics -projectPath <repo> -executeMethod BlockLeague.Editor.VoiceImporter.ImportBatch -logFile -`
   Each take is converted to mono 44.1 kHz, trimmed of silence (20 ms kept), given a light stadium reverb (wet 0.18, 0.6 s tail), faded 10 ms at both ends and normalized to peak 0.8. The result lands in `Assets/_Project/Audio/Voice/<name>.wav` (Vorbis 0.7, decompress on load) and is assigned in the SoundLibrary. The console lists what was imported and what is missing. Run it again after re-recording; the output is deterministic.
4. Commit the new files under `Assets/_Project/Audio/Voice/` and the changed `SoundLibrary.asset`. `Generate Sounds` leaves the voice entries alone.

## 8. Device check list (once real keys exist)

Install the dev APK with `adb install -r Builds/Android/BlockLeague-dev.apk` and watch `adb logcat -s Unity`.

With empty ad keys:
- App starts without exceptions and ads show "Ad not available". Consent and purchases are real (the UMP form appears once the message is published; purchases go to the store sandbox).
- With `forceFakesOnDevice` on: everything is fake, no consent form, purchases are fake.

With real keys:
- Rewarded ad: the reward arrives after the ad closes (grace period), not before.
- Android: the game resumes correctly after an ad pauses the activity.
- Store: disconnect and reconnect the store connection; restore purchases on a fresh install. Test both StoreKit 1 and StoreKit 2 on iOS. On StoreKit 2, confirm a restored `starter_pack` or `champion_pack` does NOT grant the coins again.
- Store (StoreKit 2 and Google Play): buy `starter_pack`, delete the app, reinstall. On launch the Shop shows the pack owned (no coins added). Then try to buy `starter_pack` again (on iOS the store offers it for free): coins must stay unchanged.
- Consent: the UMP form appears on first launch (use a UMP debug geography); Settings > "Manage privacy choices" shows the privacy options form.
- Consent (EEA debug geography): choose "Do not consent" → no Firebase events in DebugView and LevelPlay logs consent false; choose "Consent" → events appear. Leave the form open for more than 10 s: the game must not start behind it.
- Consent offline: first launch in airplane mode (launch continues after 10 s, ads not personalized), then launch online: the UMP form appears.
- iOS: the ATT prompt appears with the text from section 5.
- Haptics: works on Android API 25 and on API 29+; iOS Taptic feedback works.
- Firebase: analytics events appear in the Firebase DebugView only after the player consents.

## 9. Unity modules, packages and pins (record from Task 1)

### Unity modules

Editor 6000.3.26f1: Android Build Support, Android SDK and NDK tools (NDK r27c, platforms 34 to 37, build-tools 36.0.0, cmake 3.22.1), OpenJDK 17.0.18+8 and iOS Build Support.
Command: `"C:\Program Files\Unity Hub\Unity Hub.exe" -- --headless install-modules --version 6000.3.26f1 -m android android-sdk-ndk-tools "android-open-jdk-17.0.18+8" ios`
(The module id `android-open-jdk` is rejected by the Hub; the versioned id is required.)

### Packages (Packages/manifest.json)

| Package | Version | Source | Purpose |
|---|---|---|---|
| com.unity.services.levelplay | 9.5.1 | Unity registry | Ad mediation (LevelPlay / ironSource SDK `[9.5.0, 10.0[`) |
| com.unity.purchasing | 5.4.4 | Unity registry | In-app purchases |
| com.unity.ads.ios-support | 1.0.1 | Unity registry | iOS attribution support (SKAdNetwork / IDFA helper) |
| com.google.ads.mobile | 11.5.0 | OpenUPM (https://package.openupm.com, scope `com.google`) | Google Mobile Ads Unity plugin + UMP consent |
| com.google.external-dependency-manager | 1.2.190 | OpenUPM | EDM4U: resolves Android/iOS native dependencies |
| com.google.firebase.app | 13.17.0 | `Packages/com.google.firebase.app-13.17.0.tgz` | Firebase core |
| com.google.firebase.analytics | 13.17.0 | `Packages/com.google.firebase.analytics-13.17.0.tgz` | Firebase Analytics |

Firebase tarballs were downloaded from Google's official UPM archive (listed on https://developers.google.com/unity/archive):
- https://dl.google.com/games/registry/unity/com.google.firebase.app/com.google.firebase.app-13.17.0.tgz (61,794,575 bytes, about 59 MB)
- https://dl.google.com/games/registry/unity/com.google.firebase.analytics/com.google.firebase.analytics-13.17.0.tgz (691,041 bytes, about 0.7 MB)

They are committed via Git LFS (`*.tgz` in .gitattributes).

### Version pins and why

- **Firebase 13.17.0, not 14.0.0.** 14.0.0 (released 2026-10-15) raises the Android minSdk to 24 and requires Swift Package Manager for iOS. 13.17.0 is the last 13.x and keeps the Cocoapods flow for the Google pods.
- **Google Mobile Ads 11.5.0, not 11.6.0.** 11.6.0 switched its dependency to Unity's own `com.unity.external-dependency-manager` 2.1.0, which would put two External Dependency Managers in the project next to the one Firebase needs (`com.google.external-dependency-manager` >= 1.2.186). 11.5.0 depends on 1.2.187, so a single EDM (1.2.190 resolved) serves both.
- **Android minSdk is 25, not 23.** Unity 6000.3 does not offer API levels below 25 (the setting snaps back to 25), so the plan's "min API 23" is not achievable on this editor. Target SDK stays on automatic (the built APK has targetSdkVersion 36).
- IL2CPP and ARM64 only. Bundle id is `com.dreamninja.blockleague`.

### Resolved native dependencies (EDM, see Assets/Plugins/Android/mainTemplate.gradle)

- play-services-ads 25.4.0 (Android), Google-Mobile-Ads-SDK `~> 13.9` (iOS)
- UMP: com.google.android.ump:user-messaging-platform 4.0.0 (Android), GoogleUserMessagingPlatform 3.1.0 (iOS)
- firebase-analytics 23.2.0, firebase-app-unity 13.17.0, firebase-common 22.2.1; iOS Firebase 12.19.0 via Swift Package Manager
- LevelPlay: ironSource SDK 9.6.1.0 and the Unity Ads adapter 5.13.0.0 on iOS (from `Assets/LevelPlay/Editor/*Dependencies.xml`). `Assets/GeneratedLocalRepo/` is created by EDM from the Firebase tarballs and is git-ignored.
