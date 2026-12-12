---
name: ads-release-check
description: Bloop's ads (Google AdMob direct, no AppLovin), Remove Ads $1.99 purchase, and debug-vs-production state. Use when the user asks "what do you need from me" for ads/IAP, says "productionize ads", "make ads live", "turn debug off/on", gives AdMob/App Store ids, asks where ads should go, or whenever an Xcode or Android build is made or about to be made (cross-check debug flags, unlock-all, ads, IAP, ATT, versions before handing it over).
---

# Ads, Remove Ads & release check (Bloop)

Decided 2026-12-02, switched 2026-12-02 (user): **Google AdMob directly** (Google Mobile Ads Unity plugin, no AppLovin MAX),
rewarded + paced interstitials, no banners, **Remove Ads** non-consumable at **$1.99** (removes interstitials; rewarded
stays because the player chooses it). Everything is **DEBUG** until the user says "productionize".

## Where things are

`Assets/Monetization/Scripts/`
| File | What |
|---|---|
| `AdsConfig.cs` | THE switches: `UseDebugAds`, `UseDebugStore` (static readonly bool), AdMob app ids (reference only - real ones live in Google Mobile Ads Settings) + ad unit ids (iOS/Android), `UseGoogleTestUnits` (**automatic since 2026-12-07 = `DevBuild.On`**: editor + Xcode-installed phones = Google test units, App Store / TestFlight = real units; `ForceTestAdsEverywhere` const must stay false; `GetUnitIds`), `RemoveAdsProductId` (`com.botsie.boxicle.removeads`), fallback price, interstitial pacing (12-05: tutorial done + 5 runs + 5 min, every 3 runs / day 0 every 4, >=120 s apart / day 0 180 s, >=120 s after a rewarded, 6/hour, 20/day), the 3.15 rewarded switches (revive / x2 / shop coins / video characters `AdUnlockSkins` / daily x2) and `AdMobInEditor` (EditorPrefs). Since 2026-12-05 the pacing numbers + app-open switch are properties read through Remote Config (`ads_*` keys, `AppOpenOn` = remote `ads_appOpenEnabled` or the built-in `AppOpenEnabled`); the values in the file are the built-in ones - check `node RemoteConfig/rc.mjs status` for live overrides (skill remote-config) |
| `Ads.cs` | static front door: `ShowRewarded(placement, earned=>)`, `RunFinished()`, `TryInterstitial(placement, closed)`, `ForceInterstitial`, `Removed`/`SetRemoved`, `RemovedChanged`, `DebugNoFill`, `DebugResetPacing`. Boots itself (RuntimeInitializeOnLoadMethod). Also `DebugAdsBackend`. Mutes AudioListener while an ad shows |
| `AdMobAdsBackend.cs` | real AdMob code, `#if GOOGLE_MOBILE_ADS`, used only when `UseDebugAds = false`. UMP consent first (GDPR + ATT explainer), then `MobileAds.Initialize`, InterstitialAd/RewardedAd load + show, exponential retry |
| `Store.cs` | `Store.BuyRemoveAds`, `Store.Restore`, `Store.Grant`, `DebugStoreBackend` (receipt in PlayerPrefs), `AdsRunner` (DontDestroyOnLoad delays). `Store.Init` picks `UnityIapBackend` under `#if UNITY_IAP` when `UseDebugStore = false` (logs an error if the define is missing) |
| `UnityIapBackend.cs` | written 2026-12-02, `#if UNITY_IAP`, Unity IAP **5 StoreController API**. **LIVE ON iOS since 2026-12-07**: com.unity.purchasing 5.6.2 installed, UNITY_IAP on iOS + Android (Android since 2026-12-08, Google Play Billing), AdsConfig.UseDebugStore = false under `#if UNITY_IOS || UNITY_ANDROID`; compiled clean, editor fake-store buy/restore tested; restore uses FetchPurchases in the editor. Note: Unity's package check flags com.unity.services.deployment.api 1.1.3 (dependency) as "invalid signature" - editor-only, from packages.unity.com: Connect -> FetchProducts -> FetchPurchases grants owned Remove Ads at launch; Buy -> OnPurchasePending grant then ConfirmPurchase; RESTORE = iOS `RestoreTransactions` then FetchPurchases (Android: FetchPurchases), 15 s timeout; never revokes. Uncertain API bits written with inferred types / ToString (FailureReason, Details, deferred). First compile after installing IAP may need small fixes |
| `AdsDebugOverlay.cs` | `MonoUI` helpers (own overlay canvas, sortingOrder 30000), fake full-screen TEST AD, fake App Store sheet |
| `AdsRun315.cs` | 3.15 game scene (adds itself): death-screen **x2 COINS** video button, the **restart interstitial** (RunnerHUD.tapBlocker, re-entrancy guarded), `Ads.RunFinished(seconds)`, the **Remove Ads soft prompt** after an interstitial |
| `AdRewards.cs` | book-keeping for shop free coins (per day + cooldown), video characters (`Bloop.Ads.Videos.<id>`), daily x2 |
| `AdUI.cs` | the shared look: `AdButton` (green video pill, white play badge, shine, grey + "VIDEO LOADING..." while no video), `AdIcons` (Video / PlayDisc / CoinStack, drawn in code), `AdStyle` |
| `AppOpenAds.cs` | app-open ad (12-04; **ON since 12-05**, `AdsConfig.AppOpenEnabled = true`): one ad on a cold start between the BOSS GAMES splash and the menu (BossSplash calls `SplashStarted` + holds its reveal on `HoldsSplash`). Never the first launch or the first-run tutorial; earned by `AppOpenAfterDeaths` (3) deaths OR a relaunch after the tutorial; >= `AppOpenMinMinutesBetween` (30) apart; waits <= `AppOpenMaxWaitSeconds` (1.5) for a late load. Off still logs "would show / would skip: why". Tools > Ads > App-Open: Would This Player See It / Preview Test Ad / Forget Last Shown. Needs an **Android app-open unit** (`AndroidAppOpenId` empty) |
| `RemoveAdsUI.cs` | `RemoveAdsMenuButton` (added at runtime to the JourneyMenu `BottomBar`: pill bottom-left at y 218 beside the centred difficulty pill; "NO ADS" -> "AD-FREE") and `RemoveAdsSheet` (offer, Restore, Not now; debug builds add TEST REWARDED / TEST INTERSTITIAL / NO FILL / UN-BUY / SIM RUN END / RESET ALL) |

`JourneyMenuController.cs` was NOT edited for this. Entitlement = PlayerPrefs `Bloop.Ads.Removed`; Settings RESET GAME
(PlayerPrefs.DeleteAll) clears it - production gets it back through Restore / the IAP receipt.

**Wired in 3.15 only (2026-12-05, Google TEST units, plugin v11.7.0 + `GOOGLE_MOBILE_ADS`)** - the full table is
`ad-placement-research.md` §9: revive by video (Revive312), x2 coins + restart interstitial + Remove Ads prompt
(AdsRun315), shop free coins + 4 video
characters (ShopController.Ads315.cs), daily x2 (DailyHub315), app-open. No banners. 3.12-3.14 have none. The run-start BOOST / 2x COINS cards are
coins / diamonds only - user 12-05: no ads there.
Tests: Tools > Ads menu (AdsTestMenu.cs). Xcode: the plugin's iOS SDK comes through CocoaPods (`pod install`, open the
.xcworkspace) or SPM if EDM is set to it - check the export's Podfile.

## "What do you need from me?" - the list to give the user

1. **AdMob ad units**: Interstitial + Rewarded for **iOS** and **Android** (4 ids `ca-app-pub-.../...`).
2. **AdMob App IDs** for iOS and Android (`ca-app-pub-...~...`); AdMob > Privacy & messaging: GDPR message + IDFA (ATT) explainer published.
3. **App Store Connect / Play Console**: non-consumable "Remove Ads", $1.99 (tier), exact product id (default above);
   Paid Apps agreement + banking/tax done (Apple won't serve products otherwise).
4. **A website** for `app-ads.txt` (developer URL in the store listings) - the AdMob line goes there.
5. **Privacy policy URL** (required for ads + ATT), and the ATT prompt sentence (or accept the default).
6. **Which placements** to turn on (list above).
7. **Firebase** (analytics + Crashlytics, `Assets/Analytics/README.md`; all keys mapped in `Assets/ServiceKeys/README.md`; project `bloop-ca080`, iOS plist IN since 2026-12-02, Android json IN since 2026-12-04): the Firebase project with an iOS app
   (`com.botsie.boxicle`) and Android app (`com.botsie.boxicle` since 2026-12-08 - lowercase like iOS, Play Console requires it; the old `com.Botsie.Boxicle` is retired), their GoogleService-Info.plist + google-services.json,
   Crashlytics enabled; later AdMob linked to Firebase for ad revenue.
Check AdsConfig / TelemetryConfig first and only ask for what is still empty.

## Go-live checklist

`GO_LIVE_CHECKLIST.txt` (project root, 2026-12-04) is THE list for "let's make the game live": debug-only features to hide
(2026-12-07: UNLOCK ALL + RESET GAME + every DEBUG row are behind `DevBuild.On` (Assets/Scripts/DevBuild.cs: editor, Development builds, phones installed from Xcode = development profile with get-task-allow; App Store / TestFlight = off). Never delete them; use DevBuild.On for any new debug UI,
never Debug.isDebugBuild alone), ads, Remove Ads, analytics (Crashlytics skipped), privacy, store build. Tick it off and keep it current.

## Productionize (only when the user says so)

1. Stop play mode, and check no other agent is using the editor (see memory `shared-unity-editor-turns`).
2. Import the Google Mobile Ads Unity plugin (.unitypackage from github.com/googleads/googleads-mobile-unity releases, or OpenUPM) -> `Assets/GoogleMobileAds` (+ External Dependency Manager; on Android run Force Resolve).
   Assets > Google Mobile Ads > Settings: iOS + Android App IDs, User Tracking Usage Description (ATT text). Do NOT import before App IDs exist: an empty iOS app id fails the build / crashes at launch.
   SKAdNetwork ids: Google list (developers.google.com/admob/ios/ios14) into Info.plist (plugin settings or post-process).
3. Player Settings > Scripting Define Symbols: add `GOOGLE_MOBILE_ADS` for **iOS and Android**.
4. Install Unity IAP (`com.unity.purchasing` 5.4 or newer), add `UNITY_IAP` to Scripting Define Symbols (**iOS and
   Android**), compile and fix whatever the real package disagrees with in `UnityIapBackend.cs` (written blind).
   Sandbox-test on device: buy, delete + reinstall (launch restore), RESTORE PURCHASES on a second device.
5. Fill AdsConfig ids, set `UseDebugAds = false`, `UseDebugStore = false`.
5b. **iOS DONE 2026-12-07**: Firebase Unity SDK 14.2.0 Analytics + Remote Config (no EDM copy, no Mac/Linux editor libs), FIREBASE_SDK;FIREBASE_REMOTE_CONFIG on iOS, UseDebugAnalytics false on iPhone builds only, plist safety net in IosInfoPlistPostBuild. The checker also verifies an export has GoogleService-Info.plist + the firebase-ios-sdk Swift package. **Android DONE 2026-12-08**: same defines on Android, UseDebugAnalytics false on Android phones, FirebaseApp.androidlib/res/values/google-services.xml generated from google-services.json by NeonAndroidBuild (Firebase's editor never made it; gitignored). Store .aab = NeonAndroidBuild.BuildPlayStoreBundle, upload key in %USERPROFILE%/BloopKeystore; the checker on an .aab looks inside the dex (ads / Firebase / billing), the manifest (AdMob id, debuggable), google_app_id and the signer.
    Analytics (separate switch, `Assets/Analytics/README.md`): config files GoogleService-Info.plist + google-services.json
   into Assets, import FirebaseAnalytics + FirebaseCrashlytics unitypackages, `FIREBASE_SDK` define (iOS + Android),
   `TelemetryConfig.UseDebugAnalytics = false`, check DebugView + a test crash.
6. Wire the agreed placements. Compile, play-test on a phone installed from Xcode (Google test ads automatically; never tap real ads on own phone),
   the App Store / TestFlight copy of the same export uses the real units by itself (DevBuild); sandbox purchase on device.
7. Run the release check below, bump build numbers, build.

## Release check (run for EVERY Xcode / Android build, and when asked "is debug on?")

```bash
bash "C:/Users/Harshil/My project (1)/.claude/skills/ads-release-check/check_release.sh" [build path]
```
Build path optional: an Xcode export (`Builds/iOS_Xcode_<ver>`), an `.apk`/`.aab`, or a gradle export folder. Read-only.
It reports: debug ads/store switches, empty ids, Google Mobile Ads plugin / define / Unity IAP presence (WARN if a switch says live but
the piece is missing), whether ad placements are wired, the debug-UI gates (ALL LEVELS, DEV +1000, REPLAY UNLOCK,
ALL SKINS, the Remove Ads DEBUG block - all behind `DevBuild.On`), hard-coded unlocks in SaveSystem,
NeonIosBuild's BuildOptions, versions/bundle ids, and for an Xcode export `UNITY_DEVELOPER_BUILD`, ATT text,
SKAdNetwork ids, AdMob app id, Podfile.

Then tell the user plainly, in a short table: **Mode: DEBUG or PRODUCTION**, and each item OK / debug / missing. Rules:
- **Testing build** (what the user ships to their own phone now): debug ads + debug store are expected; say so.
- **Store submission build**: every line must be OK - `UseDebugAds`/`UseDebugStore` false, ad units automatic (`ForceTestAdsEverywhere` false), Google Mobile Ads + IAP in, release
  build (UNITY_DEVELOPER_BUILD 0 -> ALL LEVELS / DEV +1000 hidden), ATT + SKAdNetwork + AdMob id in Info.plist, build
  number higher than the last upload. Do not call a build store-ready with any WARN/DEBUG line.
- Debug unlock PlayerPrefs (`Debug.UnlockAllLevels`, `Debug.UnlockAllSkins`) are per-device; a fresh install is clean,
  but warn if the user tests "progression" on a phone where ALL LEVELS was switched on.
- iOS build bumps: ProjectSettings `buildNumber: iPhone` (was 0) and `bundleVersion` (was 0.1); Android `AndroidBundleVersionCode`.

When something here changes (new placement, new product, backend written, switches flipped), update this skill and the
memory note `ads-monetization`.
