# Service keys: one place for every Firebase / ads / store id (iOS + Android)

Code that uses them: `Assets/Analytics` (Firebase Analytics + Crashlytics) and `Assets/Monetization` (AdMob ads,
Remove Ads purchase). The go-live steps are in `Assets/Analytics/README.md` and the `ads-release-check` skill.

| What | iOS | Android | Status |
|---|---|---|---|
| **Firebase config file** (Analytics + Crashlytics) | `Firebase/iOS/GoogleService-Info.plist` | `Firebase/Android/google-services.json` | iOS added 2026-12-02, Android added 2026-12-04 (project `bloop-ca080`) |
| **AdMob App ID** (`ca-app-pub-...~...`) | `AdsConfig.IosAdMobAppId` (reference) + Google Mobile Ads Settings | `AdsConfig.AndroidAdMobAppId` (reference) + Google Mobile Ads Settings | ids stored 2026-12-04 (all 4 units + 2 app ids in AdsConfig) |
| **AdMob ad units** (`ca-app-pub-.../...`) | `AdsConfig.IosInterstitialId`, `IosRewardedId` | `AdsConfig.AndroidInterstitialId`, `AndroidRewardedId` | ids stored 2026-12-04 (all 4 units + 2 app ids in AdsConfig) |
| **Remove Ads product id** | `AdsConfig.RemoveAdsProductId` = `com.botsie.boxicle.removeads` (App Store Connect, non-consumable $1.99) | same id in Play Console | create in both stores |
| App ids the files must match | bundle `com.botsie.boxicle` | package `com.botsie.boxicle` (all lowercase since 2026-12-08 = Play Console; NOT the old `com.Botsie.Boxicle`) | - |

`AdsConfig` = `Assets/Monetization/Scripts/AdsConfig.cs`. The AdMob App IDs must ALSO go into
Assets > Google Mobile Ads > Settings once that plugin is imported (that is what the build reads).

Rules
- Exactly one GoogleService-Info.plist and one google-services.json in the whole project (Firebase picks them up from
  anywhere under Assets and complains about duplicates). Replace in place when re-downloaded.
- These client keys ship inside the app, so they are not secrets, but keep the repo private (GitHub flags Google API keys
  in public repos) and, in Google Cloud console > APIs & Services > Credentials, restrict the iOS key to the bundle id and
  the Android key to the package + signing SHA-1.
