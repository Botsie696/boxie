// Google AdMob backend (Google Mobile Ads Unity plugin v9+). Compiled only when the plugin is imported and
// GOOGLE_MOBILE_ADS is in Scripting Define Symbols (iOS + Android), and used only when AdsConfig.UseDebugAds is false.
// Until then the game runs on DebugAdsBackend.
//
// App IDs (ca-app-pub-...~...) go in Assets > Google Mobile Ads > Settings (the plugin writes them into Info.plist /
// AndroidManifest). Ad unit ids go in AdsConfig. Consent: Google's UMP (GDPR form + iOS ATT explainer) runs first -
// set up the messages in AdMob > Privacy & messaging; ads are only requested once UMP says CanRequestAds.
//
// 2026-12-05 review (Google's best practices): one ad of each kind preloaded and reloaded after every show; a cached ad
// older than StaleMinutes or no longer showable is dropped and reloaded (they expire after an hour); an ad that never
// opens is given up after OpenTimeout so the game behind it never freezes; offline first launch keeps asking for consent
// quietly; Remove Ads stops interstitial requests; ad content capped at AdsConfig.MaxAdRating; AdsConfig.TestDeviceIds.
#if GOOGLE_MOBILE_ADS
using System;
using System.Collections.Generic;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

public class AdMobAdsBackend : IAdsBackend
{
    const double StaleMinutes = 50.0;   // Google: show an interstitial / rewarded within an hour of loading it
    const float OpenTimeout = 6f;       // Show() called but the ad never opened (and never said it failed): carry on

    string interId, rewId;
    int interRetry, rewRetry, consentTries;
    InterstitialAd inter;
    RewardedAd rew;
    DateTime interLoadedUtc, rewLoadedUtc;
    bool interLoading, rewLoading;
    bool started, sdkReady;
    // app-open: loaded only when AppOpenAds asks (a launch that may show one), no retry - it is for this launch only
    string appOpenId;
    AppOpenAd appOpen;
    DateTime appOpenLoadedUtc;
    bool appOpenWanted, appOpenLoading;

    public void Init()
    {
        AdsConfig.GetUnitIds(out interId, out rewId);
        appOpenId = AdsConfig.GetAppOpenUnitId();
        MobileAds.RaiseAdEventsOnUnityMainThread = true;

        // 1) consent (UMP): shows the GDPR form / ATT explainer only where required, then 2) start the SDK
        var p = new ConsentRequestParameters();
        ConsentInformation.Update(p, updateErr =>
        {
            if (updateErr != null) Ads.Log("UMP update: " + updateErr.Message);
            if (updateErr == null && SkipFormNoTracking())
            {
                // iOS, no GDPR consent due here and tracking is never asked (AdsConfig.AskForTracking): UMP's only message
                // would be the IDFA explainer + Apple's tracking alert, so no form at all. Ads may be requested.
                Ads.Log("UMP: iOS, no GDPR form due, tracking never asked - no form, starting the SDK");
                try
                {
                    Telemetry.SetConsent(true, true);
                    Telemetry.Event("consent_result", ("can_request_ads", true), ("status", "no_form_no_att"), ("form_error", false));
                }
                catch (Exception e) { Debug.LogException(e); }
                StartSdk();
                return;
            }
            ConsentForm.LoadAndShowConsentFormIfRequired(formErr =>
            {
                if (formErr != null) Ads.Log("UMP form: " + formErr.Message);
                Ads.Log("UMP done: can request ads = " + ConsentInformation.CanRequestAds() + ", status " + ConsentInformation.ConsentStatus);
                // Firebase consent mode follows the same answer: analytics on, ad storage / personalisation as UMP says.
                // Guarded: an analytics problem must never stop the ads from starting.
                try
                {
                    Telemetry.SetConsent(true, ConsentInformation.CanRequestAds());
                    Telemetry.Event("consent_result", ("can_request_ads", ConsentInformation.CanRequestAds()),
                        ("status", ConsentInformation.ConsentStatus.ToString()), ("form_error", formErr != null));
                }
                catch (Exception e) { Debug.LogException(e); }
                if (ConsentInformation.CanRequestAds()) StartSdk();
                else if (AdsConfig.UseGoogleTestUnits)
                {
                    // test builds: the AdMob consent messages are not published yet, so UMP may say no - Google's test
                    // ads need no consent (nothing is personalised), so start anyway. Store builds never do this.
                    Ads.Log("UMP: no consent answer (messages not published?) - starting with TEST units anyway");
                    StartSdk();
                }
                else
                {
                    Ads.Log("UMP: cannot request ads yet (no consent answer / offline) - asking again later");
                    RetryConsent();
                }
            });
        });
        // returning users who already consented can start right away
        if (ConsentInformation.CanRequestAds()) StartSdk();
        // phone test builds: Google's TEST ads need no consent, so never wait on UMP (its callback can be slow or, with
        // no consent messages published in AdMob, never lead anywhere). UMP above still runs, so its form can be tested.
        else if (AdsConfig.FastTestAds)
        {
            Ads.Log("test build: starting AdMob now with Google TEST units (not waiting for UMP)");
            StartSdk();
        }
    }

    // 2026-12-07: on iOS with AskForTracking off, UMP's form is only worth showing where a GDPR consent is due (EEA / UK /
    // CH - "privacy options required"). Elsewhere it would only ever show the IDFA explainer. Unknown (no answer yet) keeps
    // the normal path, so an offline first launch in the EEA never starts ads without asking.
    static bool SkipFormNoTracking()
    {
        if (AdsConfig.AskForTracking || Application.platform != RuntimePlatform.IPhonePlayer) return false;
        try { return ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.NotRequired; }
        catch (Exception e) { Debug.LogException(e); return false; }
    }

    // First launch with no internet: UMP cannot answer, so ads would stay off all session. Ask again quietly every 30 s
    // (no form in the middle of play - if a form is needed it comes at the next launch, where UMP asks first).
    void RetryConsent()
    {
        if (started || ++consentTries > 20) return;
        AdsRunner.After(30f, () =>
        {
            if (started) return;
            if (Application.internetReachability == NetworkReachability.NotReachable) { RetryConsent(); return; }
            ConsentInformation.Update(new ConsentRequestParameters(), err =>
            {
                if (err == null && ConsentInformation.CanRequestAds()) StartSdk();
                else RetryConsent();
            });
        });
    }

    void StartSdk()
    {
        if (started) return;
        started = true;
        // ad content no stronger than the game's age rating; the tester's own phones get test ads even on real units
        var cfg = new RequestConfiguration
        {
            MaxAdContentRating = AdsConfig.MaxAdRating,
            TestDeviceIds = new List<string>(AdsConfig.TestDeviceIds),
        };
        MobileAds.SetRequestConfiguration(cfg);
        Ads.Log("MobileAds.Initialize - units: interstitial " + interId + ", rewarded " + rewId + ", app-open " + appOpenId);
        MobileAds.Initialize(_ =>
        {
            Ads.Log("AdMob initialised");
            sdkReady = true;
            if (appOpenWanted) LoadAppOpenNow();   // first: the splash is waiting on it
            LoadInterstitial();
            LoadRewarded();
        });
    }

    // Ready = loaded, still showable and fresh. A stale one is dropped here and a new one requested, so a button that
    // asks "is a video ready?" after the phone slept for an hour gets a fresh ad a moment later instead of never.
    public bool InterstitialReady
    {
        get
        {
            if (inter == null) return false;
            if (inter.CanShowAd() && (DateTime.UtcNow - interLoadedUtc).TotalMinutes < StaleMinutes) return true;
            inter.Destroy(); inter = null;
            LoadInterstitial();
            return false;
        }
    }

    public bool RewardedReady
    {
        get
        {
            if (rew == null) return false;
            if (rew.CanShowAd() && (DateTime.UtcNow - rewLoadedUtc).TotalMinutes < StaleMinutes) return true;
            rew.Destroy(); rew = null;
            LoadRewarded();
            return false;
        }
    }

    // ---- interstitial ----
    public void ShowInterstitial(string placement, Action closed)
    {
        if (!InterstitialReady) { closed?.Invoke(); return; }
        var ad = inter; inter = null;
        bool done = false, opened = false;
        void Finish() { if (done) return; done = true; ad.Destroy(); closed?.Invoke(); LoadInterstitial(); }
        ad.OnAdFullScreenContentOpened += () => opened = true;
        ad.OnAdFullScreenContentClosed += Finish;
        ad.OnAdFullScreenContentFailed += err => { Ads.Log("interstitial show failed: " + err.GetMessage()); Finish(); };
        ad.Show();
        AdsRunner.After(OpenTimeout, () => { if (!opened && !done) { Ads.Log("interstitial never opened - going on"); Finish(); } });
    }

    void LoadInterstitial()
    {
        // Remove Ads: never request what will never be shown (keeps the AdMob show rate honest)
        if (string.IsNullOrEmpty(interId) || inter != null || interLoading || Ads.Removed) return;
        if (!CalmForLoad()) { if (!interWaiting) { interWaiting = true; AdsRunner.After(CalmPoll, () => { interWaiting = false; LoadInterstitial(); }); } return; }
        interLoading = true;
        InterstitialAd.Load(interId, new AdRequest(), (ad, err) =>
        {
            interLoading = false;
            if (err != null || ad == null) { Ads.Log("interstitial no fill: " + err?.GetMessage()); Retry(ref interRetry, LoadInterstitial); return; }
            interRetry = 0; Ads.Log("interstitial loaded");
            inter = ad;
            interLoadedUtc = DateTime.UtcNow;
        });
    }

    // ---- rewarded ----
    public void ShowRewarded(string placement, Action<bool> closed)
    {
        if (!RewardedReady) { closed?.Invoke(false); return; }
        var ad = rew; rew = null;
        bool earned = false, done = false, opened = false;
        void Finish() { if (done) return; done = true; ad.Destroy(); closed?.Invoke(earned); LoadRewarded(); }
        ad.OnAdFullScreenContentOpened += () => opened = true;
        // some Android devices report the reward a moment AFTER the close: give it 0.3 s before deciding "closed early"
        ad.OnAdFullScreenContentClosed += () => { if (earned) Finish(); else AdsRunner.After(0.3f, Finish); };
        ad.OnAdFullScreenContentFailed += err => { Ads.Log("rewarded show failed: " + err.GetMessage()); Finish(); };
        ad.Show(_ => earned = true);
        AdsRunner.After(OpenTimeout, () => { if (!opened && !done) { Ads.Log("rewarded never opened - going on"); Finish(); } });
    }

    void LoadRewarded()
    {
        if (string.IsNullOrEmpty(rewId) || rew != null || rewLoading) return;
        if (!CalmForLoad()) { if (!rewWaiting) { rewWaiting = true; AdsRunner.After(CalmPoll, () => { rewWaiting = false; LoadRewarded(); }); } return; }
        rewLoading = true;
        RewardedAd.Load(rewId, new AdRequest(), (ad, err) =>
        {
            rewLoading = false;
            if (err != null || ad == null) { Ads.Log("rewarded no fill: " + err?.GetMessage()); Retry(ref rewRetry, LoadRewarded); return; }
            rewRetry = 0; Ads.Log("rewarded loaded");
            rew = ad;
            rewLoadedUtc = DateTime.UtcNow;
        });
    }

    // ---- calm loads (2026-12-07) ----
    // A fresh install played the tutorial and the screen stuck ~0.5 s near the first leg (phone, release). Part of the
    // usual suspects: when an interstitial / rewarded answer arrives the SDK builds its ad view (a web view, a video
    // player) on the main thread - and the first ones of a session are the slowest. With no consent page any more (iOS,
    // AdsConfig.AskForTracking) those first answers would land in the opening seconds of the tutorial. So the requests wait
    // for a calm moment: the tutorial done, and no run live (menu, splash, the death screen, pause). Every place that
    // shows an ad is such a moment; the first death of the very first session may come before its video has loaded.
    // App-open loads are not held (they are only asked for at the splash).
    const float CalmPoll = 1f;
    bool interWaiting, rewWaiting;
    static CubeRailRunner calmRunner;

    static bool CalmForLoad()
    {
        if (!TutorialManager.Completed) return false;
        if (Time.timeScale <= 0f) return true;   // paused
        if (calmRunner == null) calmRunner = UnityEngine.Object.FindFirstObjectByType<CubeRailRunner>();
        return calmRunner == null || !calmRunner.IsRunning;
    }

    // ---- app-open (Google: an app-open ad expires 4 h after it loads) ----
    public bool AppOpenReady => appOpen != null && appOpen.CanShowAd() && (DateTime.UtcNow - appOpenLoadedUtc).TotalHours < 4.0;

    public void LoadAppOpen()
    {
        appOpenWanted = true;
        if (sdkReady) LoadAppOpenNow();   // else StartSdk loads it once MobileAds is up (after consent)
    }

    void LoadAppOpenNow()
    {
        if (string.IsNullOrEmpty(appOpenId) || appOpenLoading || Ads.Removed) return;
        if (appOpen != null)
        {
            if (AppOpenReady) return;
            appOpen.Destroy();   // expired
            appOpen = null;
        }
        appOpenLoading = true;
        AppOpenAd.Load(appOpenId, new AdRequest(), (ad, err) =>
        {
            appOpenLoading = false;
            if (err != null || ad == null) { Ads.Log("app-open no fill: " + err?.GetMessage()); return; }
            appOpen = ad; Ads.Log("app-open loaded");
            appOpenLoadedUtc = DateTime.UtcNow;
        });
    }

    public void ShowAppOpen(string placement, Action closed)
    {
        appOpenWanted = false;
        if (!AppOpenReady) { closed?.Invoke(); return; }
        var ad = appOpen; appOpen = null;
        bool done = false, opened = false;
        // muted: the launch ad stays a quiet, closable pop-up (user 2026-12-06), whatever creative AdMob serves
        void Finish() { if (done) return; done = true; MobileAds.SetApplicationMuted(false); ad.Destroy(); closed?.Invoke(); }
        ad.OnAdFullScreenContentOpened += () => opened = true;
        ad.OnAdFullScreenContentClosed += Finish;
        ad.OnAdFullScreenContentFailed += err => { Ads.Log("app-open show failed: " + err.GetMessage()); Finish(); };
        MobileAds.SetApplicationMuted(true);
        ad.Show();
        AdsRunner.After(OpenTimeout, () => { if (!opened && !done) { Ads.Log("app-open never opened - going on"); Finish(); } });
    }

    // exponential back-off: 2, 4, 8 ... 64 s (offline: one quiet request a minute)
    static void Retry(ref int attempt, Action load)
    {
        attempt = Math.Min(attempt + 1, 6);
        AdsRunner.After(Mathf.Pow(2f, attempt), load);
    }
}
#endif
