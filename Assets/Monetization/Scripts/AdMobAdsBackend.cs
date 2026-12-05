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
            if (updateErr != null) Debug.LogWarning("[Ads] UMP update: " + updateErr.Message);
            ConsentForm.LoadAndShowConsentFormIfRequired(formErr =>
            {
                if (formErr != null) Debug.LogWarning("[Ads] UMP form: " + formErr.Message);
                // Firebase consent mode follows the same answer: analytics on, ad storage / personalisation as UMP says
                Telemetry.SetConsent(true, ConsentInformation.CanRequestAds());
                Telemetry.Event("consent_result", ("can_request_ads", ConsentInformation.CanRequestAds()),
                    ("status", ConsentInformation.ConsentStatus.ToString()), ("form_error", formErr != null));
                if (ConsentInformation.CanRequestAds()) StartSdk();
                else if (AdsConfig.UseGoogleTestUnits)
                {
                    // test builds: the AdMob consent messages are not published yet, so UMP may say no - Google's test
                    // ads need no consent (nothing is personalised), so start anyway. Store builds never do this.
                    Debug.Log("[Ads] UMP: no consent answer (messages not published?) - starting with TEST units anyway");
                    StartSdk();
                }
                else
                {
                    Debug.Log("[Ads] UMP: cannot request ads yet (no consent answer / offline) - asking again later");
                    RetryConsent();
                }
            });
        });
        // returning users who already consented can start right away
        if (ConsentInformation.CanRequestAds()) StartSdk();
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
        MobileAds.Initialize(_ =>
        {
            Debug.Log("[Ads] AdMob initialised");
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
        ad.OnAdFullScreenContentFailed += err => { Debug.LogWarning("[Ads] interstitial show failed: " + err.GetMessage()); Finish(); };
        ad.Show();
        AdsRunner.After(OpenTimeout, () => { if (!opened && !done) { Debug.LogWarning("[Ads] interstitial never opened - going on"); Finish(); } });
    }

    void LoadInterstitial()
    {
        // Remove Ads: never request what will never be shown (keeps the AdMob show rate honest)
        if (string.IsNullOrEmpty(interId) || inter != null || interLoading || Ads.Removed) return;
        interLoading = true;
        InterstitialAd.Load(interId, new AdRequest(), (ad, err) =>
        {
            interLoading = false;
            if (err != null || ad == null) { Debug.Log("[Ads] interstitial no fill: " + err?.GetMessage()); Retry(ref interRetry, LoadInterstitial); return; }
            interRetry = 0;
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
        ad.OnAdFullScreenContentFailed += err => { Debug.LogWarning("[Ads] rewarded show failed: " + err.GetMessage()); Finish(); };
        ad.Show(_ => earned = true);
        AdsRunner.After(OpenTimeout, () => { if (!opened && !done) { Debug.LogWarning("[Ads] rewarded never opened - going on"); Finish(); } });
    }

    void LoadRewarded()
    {
        if (string.IsNullOrEmpty(rewId) || rew != null || rewLoading) return;
        rewLoading = true;
        RewardedAd.Load(rewId, new AdRequest(), (ad, err) =>
        {
            rewLoading = false;
            if (err != null || ad == null) { Debug.Log("[Ads] rewarded no fill: " + err?.GetMessage()); Retry(ref rewRetry, LoadRewarded); return; }
            rewRetry = 0;
            rew = ad;
            rewLoadedUtc = DateTime.UtcNow;
        });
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
            if (err != null || ad == null) { Debug.Log("[Ads] app-open no fill: " + err?.GetMessage()); return; }
            appOpen = ad;
            appOpenLoadedUtc = DateTime.UtcNow;
        });
    }

    public void ShowAppOpen(string placement, Action closed)
    {
        appOpenWanted = false;
        if (!AppOpenReady) { closed?.Invoke(); return; }
        var ad = appOpen; appOpen = null;
        bool done = false, opened = false;
        void Finish() { if (done) return; done = true; ad.Destroy(); closed?.Invoke(); }
        ad.OnAdFullScreenContentOpened += () => opened = true;
        ad.OnAdFullScreenContentClosed += Finish;
        ad.OnAdFullScreenContentFailed += err => { Debug.LogWarning("[Ads] app-open show failed: " + err.GetMessage()); Finish(); };
        ad.Show();
        AdsRunner.After(OpenTimeout, () => { if (!opened && !done) { Debug.LogWarning("[Ads] app-open never opened - going on"); Finish(); } });
    }

    // exponential back-off: 2, 4, 8 ... 64 s (offline: one quiet request a minute)
    static void Retry(ref int attempt, Action load)
    {
        attempt = Math.Min(attempt + 1, 6);
        AdsRunner.After(Mathf.Pow(2f, attempt), load);
    }
}
#endif
