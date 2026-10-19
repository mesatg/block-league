# Platform setup (Plan 4, Task 1)

What the SDK packages are, where they came from, which versions are pinned, and what you still need to create yourself.

## Unity modules (installed with the Unity Hub CLI)

Editor 6000.3.26f1: Android Build Support, Android SDK and NDK tools (NDK r27c, platforms 34 to 37, build-tools 36.0.0, cmake 3.22.1), OpenJDK 17.0.18+8 and iOS Build Support.
Command: `"C:\Program Files\Unity Hub\Unity Hub.exe" -- --headless install-modules --version 6000.3.26f1 -m android android-sdk-ndk-tools "android-open-jdk-17.0.18+8" ios`
(The module id `android-open-jdk` is rejected by the Hub; the versioned id is required.)

## Packages (Packages/manifest.json)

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

- **Firebase 13.17.0, not 14.0.0.** 14.0.0 (released 2026-10-15) raises the Android minSdk to 24 and requires Swift Package Manager for iOS. 13.17.0 is the last 13.x and keeps the Cocoapods flow.
- **Google Mobile Ads 11.5.0, not 11.6.0.** 11.6.0 switched its dependency to Unity's own `com.unity.external-dependency-manager` 2.1.0, which would put two External Dependency Managers in the project next to the one Firebase needs (`com.google.external-dependency-manager` >= 1.2.186). 11.5.0 depends on `com.google.external-dependency-manager` 1.2.187, so a single EDM (1.2.190 resolved) serves both.
- **Android minSdk is 25, not 23.** Unity 6000.3 does not offer API levels below 25 (the setting snaps back to 25), so the plan's "min API 23" is not achievable on this editor. Target SDK stays on automatic (Unity's "highest installed" option; the built APK has targetSdkVersion 36).
- IL2CPP and ARM64 only were already configured. Bundle id is `com.dreamninja.blockleague`.

### Resolved native dependencies (from EDM, see Assets/Plugins/Android/mainTemplate.gradle)

- play-services-ads 25.4.0 (Android), Google-Mobile-Ads-SDK `~> 13.9` (iOS)
- UMP: com.google.android.ump:user-messaging-platform 4.0.0 (Android), GoogleUserMessagingPlatform 3.1.0 (iOS)
- firebase-analytics 23.2.0, firebase-app-unity 13.17.0, firebase-common 22.2.1
- LevelPlay: ironSource SDK from `Assets/LevelPlay/Editor/IronSourceSDKDependencies.xml`; the adapters (AdMob, Unity Ads, and so on) are not installed yet. When the LevelPlay AdMob adapter is added in a later task and requires a different Google Mobile Ads SDK version, pin the GMA plugin to the adapter's required version and note it here.

## Placeholders that must be replaced before release

- `Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset` holds Google's public SAMPLE app ids (`ca-app-pub-3940256099942544~3347511713` for Android and `~1458002511` for iOS) so the build passes the GMA app-id check. Replace them with the real AdMob app ids once the AdMob account exists. It also holds a placeholder `NSUserTrackingUsageDescription` text.
- No `google-services.json` or `GoogleService-Info.plist` is committed. Firebase logs an error during builds ("Could not locate google-services.json ...") until you add the files from the Firebase console under `Assets/` (project and bundle id `com.dreamninja.blockleague`). The build still succeeds.

## What you need to create later

- Firebase project plus Android and iOS apps (bundle id `com.dreamninja.blockleague`), then download `google-services.json` and `GoogleService-Info.plist`.
- AdMob account and app ids, plus the LevelPlay (ironSource) app keys and ad unit ids.
- Google Play Console / App Store Connect products for the IAP catalog.
- A UMP consent message configured in AdMob (Privacy and messaging): create the GDPR message and **publish** it for the app (an unpublished message makes the consent form never appear). Under the GDPR message's *Additional Consent* (ad technology providers) settings, select the mediation vendors: ironSource, Unity, Vungle, AppLovin, Chartboost. Also enable the privacy options entry point so Settings can reopen the choices.

## Building from the command line

Batch methods in `Assets/_Project/Scripts/Editor/BuildTools.cs`:

- `-executeMethod BlockLeague.Editor.BuildTools.AndroidDevApk` writes `Builds/Android/BlockLeague-dev.apk` (development, IL2CPP, ARM64; about 68 MB).
- `-executeMethod BlockLeague.Editor.BuildTools.IosXcodeProject` exports the Xcode project to `Builds/iOS` (no Mac needed).

**Android tools reject non-ASCII project paths** (the repo lives under `...\Masaüstü\...`). Run Android builds through an ASCII directory junction:

```
cmd /c mklink /J C:\bl-build "C:\Users\esatg\OneDrive\Masaüstü\DreamNinja\BlockLeague"
Unity.exe -batchmode -quit -projectPath C:\bl-build -executeMethod BlockLeague.Editor.BuildTools.AndroidDevApk -logFile Logs/android.log
```

The first IL2CPP Android build takes roughly 10 minutes. The Gradle dependency resolve ran as part of the build (EDM's auto-resolve plus the GMA pre-processor); no separate force-resolve was needed. `Assets/GeneratedLocalRepo/` is created by EDM from the Firebase tarballs and is git-ignored.

## Consent (UMP and ATT)

`UmpAttConsentService` (`Assets/_Project/Scripts/Platform/Consent/`) runs the Google UMP flow, then on iOS the App Tracking Transparency prompt. LevelPlay (7.7 and later) reads the UMP/TCF consent itself. The iOS post-build step `IosPostBuild` writes `NSUserTrackingUsageDescription` ("Your data is used to show you more relevant ads.") into `Info.plist`, overriding the text from the GMA settings asset. Test with a physical device and a UMP debug geography only after the AdMob message is published.
