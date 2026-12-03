// Monetization settings in one place. Everything here is DEBUG for now: fake test ads, fake store.
// Map of every key / id (Firebase, AdMob, store; iOS + Android): Assets/ServiceKeys/README.md.
// To go live (later, when the user says "productionize"):
//   1. Import the Google Mobile Ads Unity plugin, put the AdMob App IDs in Assets > Google Mobile Ads > Settings,
//      set up consent messages (GDPR + iOS ATT/IDFA) in AdMob > Privacy & messaging.
//   2. Fill the ad unit ids below, add GOOGLE_MOBILE_ADS to Scripting Define Symbols (iOS + Android),
//      set UseGoogleTestUnits = false (only for store builds), set UseDebugAds = false.
//   3. Install Unity IAP (com.unity.purchasing 5.4 or newer), create the "Remove Ads" non-consumable in App Store Connect /
//      Play Console with RemoveAdsProductId, add UNITY_IAP to Scripting Define Symbols (iOS + Android), set UseDebugStore = false.
//      UnityIapBackend.cs (buy, launch restore, RESTORE PURCHASES button) is already written behind UNITY_IAP.
public static class AdsConfig
{
    // ---- switches ----
    public static readonly bool UseDebugAds = true;    // true: fake full-screen test ads (AdsDebugOverlay), no SDK, no network
    public static readonly bool UseDebugStore = true;  // true: fake App Store sheet, purchase saved locally only

    // ---- Google AdMob (filled later) ----
    // App IDs (ca-app-pub-XXXX~YYYY) are used from Assets > Google Mobile Ads > Settings; kept here for reference only.
    public const string IosAdMobAppId = "";
    public const string AndroidAdMobAppId = "";
    // Ad unit ids (ca-app-pub-XXXX/ZZZZ) from AdMob > Apps > Ad units
    public const string IosInterstitialId = "";
    public const string IosRewardedId = "";
    public const string AndroidInterstitialId = "";
    public const string AndroidRewardedId = "";

    // true: Google's public TEST ad units (safe on any device, never earn). Clicking real ads on your own phone counts
    // as invalid traffic and can get the AdMob account banned, so keep this on until store builds.
    public static readonly bool UseGoogleTestUnits = true;

    public static void GetUnitIds(out string interstitial, out string rewarded)
    {
#if UNITY_IOS
        interstitial = UseGoogleTestUnits ? "ca-app-pub-3940256099942544/4411468910" : IosInterstitialId;
        rewarded     = UseGoogleTestUnits ? "ca-app-pub-3940256099942544/1712485313" : IosRewardedId;
#else
        interstitial = UseGoogleTestUnits ? "ca-app-pub-3940256099942544/1033173712" : AndroidInterstitialId;
        rewarded     = UseGoogleTestUnits ? "ca-app-pub-3940256099942544/5224354917" : AndroidRewardedId;
#endif
    }

    // ---- Remove Ads purchase ----
    public const string RemoveAdsProductId = "com.botsie.boxicle.removeads";   // must match App Store Connect / Play Console
    public const string RemoveAdsFallbackPrice = "$1.99";                         // shown until the store returns the local price

    // ---- interstitial pacing (keeps players around) ----
    public const int InterstitialFirstAfterRuns = 3;        // no interstitial before the player has finished this many runs
    public const int InterstitialEveryRuns = 2;             // then at most one every N finished runs...
    public const float InterstitialMinSeconds = 75f;        // ...and never closer than this to the previous one
    public const float InterstitialAfterRewardedSeconds = 45f;   // no interstitial soon after the player chose to watch a rewarded ad

    // ---- debug fake ads ----
    public const float DebugInterstitialSeconds = 3f;       // close button appears after this
    public const float DebugRewardedSeconds = 5f;           // reward is earned after this
    public const float DebugLoadSeconds = 1.5f;             // fake load time after each show
}
