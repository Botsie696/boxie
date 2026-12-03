// Google AdMob backend (Google Mobile Ads Unity plugin v9+). Compiled only when the plugin is imported and
// GOOGLE_MOBILE_ADS is in Scripting Define Symbols (iOS + Android), and used only when AdsConfig.UseDebugAds is false.
// Until then the game runs on DebugAdsBackend.
//
// App IDs (ca-app-pub-...~...) go in Assets > Google Mobile Ads > Settings (the plugin writes them into Info.plist /
// AndroidManifest). Ad unit ids go in AdsConfig. Consent: Google's UMP (GDPR form + iOS ATT explainer) runs first -
// set up the messages in AdMob > Privacy & messaging; ads are only requested once UMP says CanRequestAds.
#if GOOGLE_MOBILE_ADS
using System;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

public class AdMobAdsBackend : IAdsBackend
{
    string interId, rewId;
    int interRetry, rewRetry;
    InterstitialAd inter;
    RewardedAd rew;
    bool started;

    public void Init()
    {
        AdsConfig.GetUnitIds(out interId, out rewId);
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
                else Debug.Log("[Ads] UMP: cannot request ads (no consent)");
            });
        });
        // returning users who already consented can start right away
        if (ConsentInformation.CanRequestAds()) StartSdk();
    }

    void StartSdk()
    {
        if (started) return;
        started = true;
        MobileAds.Initialize(_ =>
        {
            Debug.Log("[Ads] AdMob initialised");
            LoadInterstitial();
            LoadRewarded();
        });
    }

    public bool InterstitialReady => inter != null && inter.CanShowAd();
    public bool RewardedReady => rew != null && rew.CanShowAd();

    // ---- interstitial ----
    public void ShowInterstitial(string placement, Action closed)
    {
        if (!InterstitialReady) { closed?.Invoke(); return; }
        var ad = inter; inter = null;
        bool done = false;
        void Finish() { if (done) return; done = true; ad.Destroy(); closed?.Invoke(); LoadInterstitial(); }
        ad.OnAdFullScreenContentClosed += Finish;
        ad.OnAdFullScreenContentFailed += err => { Debug.LogWarning("[Ads] interstitial show failed: " + err.GetMessage()); Finish(); };
        ad.Show();
    }

    void LoadInterstitial()
    {
        if (string.IsNullOrEmpty(interId) || inter != null) return;
        InterstitialAd.Load(interId, new AdRequest(), (ad, err) =>
        {
            if (err != null || ad == null) { Debug.Log("[Ads] interstitial no fill: " + err?.GetMessage()); Retry(ref interRetry, LoadInterstitial); return; }
            interRetry = 0;
            inter = ad;
        });
    }

    // ---- rewarded ----
    public void ShowRewarded(string placement, Action<bool> closed)
    {
        if (!RewardedReady) { closed?.Invoke(false); return; }
        var ad = rew; rew = null;
        bool earned = false, done = false;
        void Finish() { if (done) return; done = true; ad.Destroy(); closed?.Invoke(earned); LoadRewarded(); }
        ad.OnAdFullScreenContentClosed += Finish;
        ad.OnAdFullScreenContentFailed += err => { Debug.LogWarning("[Ads] rewarded show failed: " + err.GetMessage()); Finish(); };
        ad.Show(_ => earned = true);
    }

    void LoadRewarded()
    {
        if (string.IsNullOrEmpty(rewId) || rew != null) return;
        RewardedAd.Load(rewId, new AdRequest(), (ad, err) =>
        {
            if (err != null || ad == null) { Debug.Log("[Ads] rewarded no fill: " + err?.GetMessage()); Retry(ref rewRetry, LoadRewarded); return; }
            rewRetry = 0;
            rew = ad;
        });
    }

    // exponential back-off: 2, 4, 8 ... 64 s
    static void Retry(ref int attempt, Action load)
    {
        attempt = Math.Min(attempt + 1, 6);
        AdsRunner.After(Mathf.Pow(2f, attempt), load);
    }
}
#endif
