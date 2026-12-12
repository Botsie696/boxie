// Monetization settings in one place.
// Map of every key / id (Firebase, AdMob, store; iOS + Android): Assets/ServiceKeys/README.md.
// Placement plan + research: .claude/skills/ads-release-check/ad-placement-research.md (wired in 3.15 on 2026-12-05).
//
// 2026-12-05 (user: "use all debug ads that admob gives now ... so I don't get flagged, even in Xcode"):
//   the Google Mobile Ads plugin is in and phones show Google's own TEST ads (UseGoogleTestUnits) - real AdMob screens
//   marked "Test Ad", no money, no invalid-traffic risk. The editor keeps our fake ad cards unless Tools > Ads >
//   Use AdMob Placeholders In Editor is on. The store stays DEBUG (fake App Store sheet).
// 2026-12-07 GO-LIVE: test vs real ad units is automatic (UseGoogleTestUnits = DevBuild.On): Xcode-installed phones and
// the editor = TEST ads, App Store / TestFlight = REAL ads. iOS Remove Ads is the real App Store (sandbox on test phones).
public static class AdsConfig
{
    // ---- switches ----
    public static readonly bool UseDebugAds = false;   // false: Google AdMob SDK (needs GOOGLE_MOBILE_ADS) on phones. true: our fake test cards everywhere
#if UNITY_IOS || UNITY_ANDROID
    // 2026-12-07: iOS sells Remove Ads for real (Unity IAP 5.6.2, UNITY_IAP define on iOS). Needs the product
    // com.botsie.boxicle.removeads in App Store Connect; a test phone buys with a Sandbox Apple Account (no money).
    // 2026-12-08: Android too (Google Play Billing through Unity IAP, UNITY_IAP on Android): needs the one-time product
    // com.botsie.boxicle.removeads in Play Console > Monetize > In-app products; testers buy as License testers.
    public static readonly bool UseDebugStore = false;
#else
    public static readonly bool UseDebugStore = true;  // other platforms: fake store sheet
#endif

    // Google's public TEST ad units (safe on any device, never earn) or the real units above. Clicking real ads on your own
    // phone counts as invalid traffic and can get the AdMob account banned.
    // AUTOMATIC since 2026-12-07 (go-live, DevBuild): the editor and any phone you install from Xcode (Run, Debug OR
    // Release) get TEST ads; the App Store / TestFlight copy of the same export gets the REAL units and earns. Nothing to
    // flip before the upload. ForceTestAdsEverywhere = true keeps test ads even in the store copy (never ship that).
    public const bool ForceTestAdsEverywhere = false;
    public static bool UseGoogleTestUnits => ForceTestAdsEverywhere || DevBuild.On;

    /// <summary>Phone test builds (Google TEST units, not the editor): ads come quickly so every format can be checked on
    /// a device - no interstitial honeymoon / spacing (one may come on every TAP TO RESTART after the tutorial), an
    /// app-open ad on every cold start that goes to the menu, and the AdMob SDK starts without waiting for consent.
    /// [Ads] lines are also printed to the Xcode / logcat console. Turns itself off with UseGoogleTestUnits = false.
    /// (2026-12-06, user: "on iOS ... im not getting dummy ads, even tho we are in debug mode")</summary>
    public static bool FastTestAds => UseGoogleTestUnits && !UnityEngine.Application.isEditor;

    /// <summary>Phone test builds with the STORE pacing (interstitial honeymoon / spacing, app-open rules, no splash wait),
    /// while keeping FastTestAds' quick SDK start and [Ads] console lines - to judge how often ads really come.
    /// 2026-12-06 (user, 3_22: "debug ads ... so i can see how annoying it is"). false = every format comes quickly again
    /// (an interstitial on each TAP TO RESTART after the tutorial, an app-open on every cold start).</summary>
    public const bool TestAdsRealPacing = true;

    /// <summary>iOS App Tracking Transparency. false (2026-12-07, user, after seeing Google's "Our app wants to stay free for
    /// you" page on iPhone: "i dont see other apps doing this ... do not show this", then chose "no tracking pop-up at all"):
    /// the game never asks to track - no Google explainer page, no Apple "Allow tracking?" alert. iOS ads are not
    /// personalised by IDFA (they still show and earn, less). Enforced three ways: the Google Mobile Ads Settings' User
    /// Tracking Usage Description is empty, IosInfoPlistPostBuild strips NSUserTrackingUsageDescription from every Xcode
    /// export (App Review rejects the key without the alert), and AdMobAdsBackend shows UMP's form on iOS only where a GDPR
    /// consent is due. Also unpublish the IDFA explainer in AdMob > Privacy & messaging, and answer "no tracking" in App
    /// Store Connect's privacy section. true = UMP's explainer + Apple's alert again (refill the usage text first).</summary>
    public const bool AskForTracking = false;

    /// <summary>FastTestAds with its pacing bypass (false while TestAdsRealPacing).</summary>
    public static bool FastTestPacingOff => FastTestAds && !TestAdsRealPacing;

    /// <summary>Editor play mode uses the AdMob plugin's placeholder ads instead of our fake cards (Tools > Ads).</summary>
    public static bool AdMobInEditor
    {
        get
        {
#if UNITY_EDITOR
            return UnityEditor.EditorPrefs.GetBool("Bloop.Ads.AdMobInEditor", false);
#else
            return true;
#endif
        }
    }

    // ---- Google AdMob ----
    // App IDs (ca-app-pub-XXXX~YYYY) are used from Assets > Google Mobile Ads > Settings; kept here for reference only.
    public const string IosAdMobAppId = "ca-app-pub-9777377149112463~7653544440";
    public const string AndroidAdMobAppId = "ca-app-pub-9777377149112463~1157465034";
    // Ad unit ids (ca-app-pub-XXXX/ZZZZ) from AdMob > Apps > Ad units. Stored 2026-12-04; not used while UseGoogleTestUnits.
    public const string IosInterstitialId = "ca-app-pub-9777377149112463/8106016767";
    public const string IosRewardedId = "ca-app-pub-9777377149112463/7134669694";   // bloop_rewarded_ios - confirm format Rewarded
    public const string AndroidInterstitialId = "ca-app-pub-9777377149112463/7550261800";
    public const string AndroidRewardedId = "ca-app-pub-9777377149112463/6237180136";   // "bloop reward" - confirm it is format Rewarded
    // App-open ad units (AppOpenAds: one ad on a cold start, between the splash and the menu). Android unit not created yet.
    public const string IosAppOpenId = "ca-app-pub-9777377149112463/9321849332";
    public const string AndroidAppOpenId = "";   // TODO: AdMob > Apps > Android app > Ad units > App open (test unit used meanwhile)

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

    // Ad content no stronger than this (G / PG / T / MA). PG: a cartoon game for everyone - no gambling / dating / mature
    // ads that would clash with the App Store age rating. T earns a little more if the age rating is 12+.
    // Also worth doing once in AdMob > Blocking controls: block Gambling, Dating, Politics categories.
#if GOOGLE_MOBILE_ADS
    public static GoogleMobileAds.Api.MaxAdContentRating MaxAdRating => GoogleMobileAds.Api.MaxAdContentRating.PG;
#endif

    // Your own phones (AdMob hashed device ids). With real units these still get TEST ads, so tapping one never counts as
    // invalid traffic. The id is printed in the Xcode / logcat console by the SDK on the first ad request
    // ("... testDeviceIdentifiers = @[ @"xxxx" ]" / "setTestDeviceIds(Arrays.asList("xxxx"))"). Add it before UseGoogleTestUnits = false.
    public static readonly string[] TestDeviceIds = { };

    public static string GetAppOpenUnitId()
    {
#if UNITY_IOS
        return UseGoogleTestUnits ? "ca-app-pub-3940256099942544/5575463023" : IosAppOpenId;
#else
        return UseGoogleTestUnits ? "ca-app-pub-3940256099942544/9257395921" : AndroidAppOpenId;
#endif
    }

    // Remote Config (RemoteTuning, keys ads_*) can change every number below for players already playing; the values
    // written here are the built-in ones (what a player gets with nothing set remotely).

    // ---- app-open ad (AppOpenAds.cs): once on a cold start, after the BOSS GAMES splash, before the menu ----
    // ON since 2026-12-05 (user: "some games have small pop up ads when the game launches"). Never on the first launch,
    // never before the tutorial is done / 3 deaths, at most once per 30 min, never with Remove Ads.
    public static readonly bool AppOpenEnabled = true;
    public static bool AppOpenOn => RemoteTuning.Bool("ads_appOpenEnabled", AppOpenEnabled);
    public static int AppOpenAfterDeaths => RemoteTuning.Int("ads_appOpenAfterDeaths", 3, 0, 100);
    public static readonly bool AppOpenAfterTutorialRelaunch = true;
    public static float AppOpenMinMinutesBetween => RemoteTuning.Float("ads_appOpenMinMinutesBetween", 30f, 5f, 1440f);
    // 2026-12-06 (user: the first ad on opening the app must be a quick one they can close - no video, no loading):
    // 0 = never hold the splash waiting for the ad. It shows only if it already loaded during the splash, else no ad.
    // The app-open ad also plays with the ad SDK MUTED (AdMobAdsBackend) and has AdMob's "Continue to app" close from the start.
    public const float AppOpenMaxWaitSecondsStore = 0f;
    public static float AppOpenMaxWaitSeconds => FastTestPacingOff ? 5f : AppOpenMaxWaitSecondsStore;   // phone TEST builds only: give the first load time

    /// <summary>No interstitial (can be an unskippable video) in the first minutes of an app session unless the quick
    /// app-open ad already showed this session: the first ad a returning player sees is the closable one, never a video.</summary>
    // 2026-12-12 (user): 3 min when the build plays 3.16 (was 6 - a short session saw no interstitial at all). 3.15 keeps 6.
    public static float InterstitialSessionGraceMinutes => RemoteTuning.Float("ads_interstitialSessionGraceMinutes", Scene316.On ? 3f : 6f, 0f, 60f);

    // ---- Remove Ads purchase ----
    public const string RemoveAdsProductId = "com.botsie.boxicle.removeads";   // must match App Store Connect / Play Console
    public const string RemoveAdsFallbackPrice = "$1.99";                         // shown until the store returns the local price

    // ---- interstitial pacing: the forced ad, so it is rare, late and never at a bad moment ----
    // New players: NONE until the tutorial is done AND 5 finished runs AND 5 minutes of play (research: the first session
    // decides whether a player stays; Unity's data favours the first interstitial a few levels in, not at the start).
    // Install day: at most one every 4 runs and 3 minutes. From day 1: one every 3 runs and 2 minutes.
    // A rewarded video the player chose earns 2 minutes without one. Caps 6 an hour, 20 a day. Never right after a level
    // unlock celebration (shown at the next break instead). Only ever on TAP TO RESTART, under the restart tap.
    public static int InterstitialFirstAfterRuns => RemoteTuning.Int("ads_interstitialFirstAfterRuns", 5, 0, 50);
    public static float InterstitialFirstAfterMinutes => RemoteTuning.Float("ads_interstitialFirstAfterMinutes", 5f, 0f, 120f);
    public static int InterstitialEveryRuns => RemoteTuning.Int("ads_interstitialEveryRuns", 3, 1, 20);
    // 2026-12-12 (user): 90 s from day 1 in 3.16 (was 120; 3.15 keeps 120). Install day (Day0MinSeconds 180), every-N-runs,
    // the after-rewarded gap and the 6 / hour + 20 / day caps are unchanged, so the most an hour can hold is still 6.
    public static float InterstitialMinSeconds => RemoteTuning.Float("ads_interstitialMinSeconds", Scene316.On ? 90f : 120f, 30f, 900f);
    public static int InterstitialDay0EveryRuns => RemoteTuning.Int("ads_interstitialDay0EveryRuns", 4, 1, 20);
    public static float InterstitialDay0MinSeconds => RemoteTuning.Float("ads_interstitialDay0MinSeconds", 180f, 30f, 1800f);
    public static float InterstitialAfterRewardedSeconds => RemoteTuning.Float("ads_interstitialAfterRewardedSeconds", 120f, 0f, 900f);
    public static int InterstitialMaxPerHour => RemoteTuning.Int("ads_interstitialMaxPerHour", 6, 1, 60);
    public static int InterstitialMaxPerDay => RemoteTuning.Int("ads_interstitialMaxPerDay", 20, 1, 200);
    public static bool InterstitialOn => RemoteTuning.Bool("ads_interstitialOn", true);
    /// <summary>A run shorter than this (seconds) does not count toward the run pacing (instant falls).</summary>
    public const float RunCountsAfterSeconds = 8f;

    // ---- rewarded placements (the player chooses them: they ignore pacing and Remove Ads) ----
    // REVIVE: the SECOND CHANCE card. Short of diamonds -> REVIVE FREE (video) only. Able to pay -> always both choices,
    // REVIVE FREE (video) OR REVIVE (diamonds) - user 2026-12-05. No video loaded -> diamonds only, as before.
    public static bool ReviveAdOn => RemoteTuning.Bool("ads_reviveAdOn", true);
    // 2026-12-11: able to pay AND a video loaded -> this share of offers is video only (no diamond choice), the rest both.
    public static float ReviveVideoOnlyChance => RemoteTuning.Float("ads_reviveVideoOnlyChance", 0.5f, 0f, 1f);
    // 2026-12-12 (user), 3.16 levels only (Revive312.OnDeath; endless unchanged). By how far through the level the death is:
    //   below ReviveVideoFrom316 (25%)         no offer (an early slip just restarts)
    //   25% .. 40%                             REVIVE FREE (video) only, ReviveEarlyChance316 of deaths; never 2 deaths in a row
    //   40% .. ReviveSureVideoFrom316 (85%)    as 3.15 (diamonds / video / both), a higher chance: 60% -> 85%
    //   85% and more                           REVIVE FREE (video) only, EVERY death (no roll, no "not twice in a row");
    //                                          no video loaded -> the normal diamond offer instead (never a dead end)
    // Still one revive per run; rewarded = opt-in, the player taps WATCH VIDEO or lets the ring run out.
    public static float ReviveVideoFrom316 => RemoteTuning.Float("ads_reviveVideoFrom316", 0.25f, 0f, 0.4f);
    public static float ReviveSureVideoFrom316 => RemoteTuning.Float("ads_reviveSureVideoFrom316", 0.85f, 0.4f, 1.01f);
    public static float ReviveEarlyChance316 => RemoteTuning.Float("ads_reviveEarlyChance316", 0.5f, 0f, 1f);
    // DOUBLE COINS: the death screen's "x2 COINS" button, every run that picked up at least this many coins
    // (never when the diamond 2x COINS doubler ran - no double doubling).
    public static bool DoubleCoinsOn => RemoteTuning.Bool("ads_doubleCoinsOn", true);
    public static int DoubleCoinsMinCoins => RemoteTuning.Int("ads_doubleCoinsMinCoins", 15, 1, 10000);
    // (the run-start BOOST / 2x COINS cards stay coins / diamonds only - no video there, user 2026-12-05)
    // SHOP FREE COINS: the + on the shop's coin counter.
    public static bool ShopCoinsOn => RemoteTuning.Bool("ads_shopCoinsOn", true);
    public static int ShopCoinsAmount => RemoteTuning.Int("ads_shopCoinsAmount", 1000, 10, 100000);
    public static int ShopCoinsPerDay => RemoteTuning.Int("ads_shopCoinsPerDay", 5, 0, 50);
    public static float ShopCoinsCooldownMinutes => RemoteTuning.Float("ads_shopCoinsCooldownMinutes", 5f, 0f, 600f);
    // VIDEO CHARACTERS: cheap starter characters unlocked by watching videos instead of coins (id, videos needed).
    public static bool AdUnlockOn => RemoteTuning.Bool("ads_adUnlockOn", true);
    public static readonly (string id, int videos)[] AdUnlockSkins =
    {
        ("soul_gloop", 2), ("soul_fuzzo", 2), ("soul_pip", 3),
        // Pals (12-07): the mascot for one video, the chick for two, the ghost for three - free starters with real personality.
        ("pal_bloop", 1), ("pal_chirp", 2), ("pal_waddle", 2), ("pal_boo", 3),
    };
    // DAILY: "x2" on today's daily-calendar reward, once a day.
    public static bool DailyDoubleOn => RemoteTuning.Bool("ads_dailyDoubleOn", true);

    // ---- Remove Ads soft prompt: right after an interstitial closes (the moment the pain is felt) ----
    public static int RemoveAdsPromptAfterInterstitials => RemoteTuning.Int("ads_removeAdsPromptAfter", 5, 1, 100);
    public static float RemoveAdsPromptEveryDays => RemoteTuning.Float("ads_removeAdsPromptEveryDays", 3f, 0.5f, 60f);

    // ---- debug fake ads (editor, or UseDebugAds) ----
    public const float DebugInterstitialSeconds = 3f;       // close button appears after this
    public const float DebugRewardedSeconds = 5f;           // reward is earned after this
    public const float DebugAppOpenSeconds = 1f;            // "Continue to app" appears after this
    public const float DebugLoadSeconds = 1.5f;             // fake load time after each show
}
