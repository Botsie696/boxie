using System;
using UnityEngine;

// One front door for ads. Game code only ever calls Ads.* - never the SDK - so swapping debug ads for Google AdMob is
// a config change (AdsConfig), not a code hunt.
//
//   Ads.ShowRewarded("continue", earned => { if (earned) Revive(); });   // player chose to watch: always allowed, even with Remove Ads
//   Ads.RunFinished();                                                   // at game over: counts runs for interstitial pacing
//   Ads.TryInterstitial("restart");                                      // on restart: shows one only if pacing allows and ads not removed
//
// NOT wired into gameplay yet (user: "don't apply the ads yet") - only the journey menu's debug test buttons call it.
public interface IAdsBackend
{
    void Init();
    bool InterstitialReady { get; }
    bool RewardedReady { get; }
    void ShowInterstitial(string placement, Action closed);
    void ShowRewarded(string placement, Action<bool> closed);   // true = reward earned
}

public static class Ads
{
    const string RemovedKey = "Bloop.Ads.Removed";
    const string RunsKey = "Bloop.Ads.RunsFinished";
    const string DebugNoFillKey = "Bloop.Ads.DebugNoFill";

    static IAdsBackend backend;
    static float lastInterstitialAt = -9999f, lastRewardedAt = -9999f;
    static int runsAtLastInterstitial;

    public static event Action RemovedChanged;
    public static bool IsShowing { get; private set; }
    public static string BackendName => backend == null ? "none" : backend.GetType().Name;

    // ---- Remove Ads entitlement (set by Store after a purchase / restore) ----
    public static bool Removed => PlayerPrefs.GetInt(RemovedKey, 0) == 1;

    public static void SetRemoved(bool removed)
    {
        if (Removed == removed) return;
        PlayerPrefs.SetInt(RemovedKey, removed ? 1 : 0);
        PlayerPrefs.Save();
        Debug.Log("[Ads] Remove Ads = " + removed);
        RemovedChanged?.Invoke();
    }

    // debug: pretend the network has no ad to show (tests the "no ad available" paths)
    public static bool DebugNoFill
    {
        get => PlayerPrefs.GetInt(DebugNoFillKey, 0) == 1;
        set { PlayerPrefs.SetInt(DebugNoFillKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static int RunsFinished => PlayerPrefs.GetInt(RunsKey, 0);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() => Init();

    public static void Init()
    {
        if (backend != null) return;
#if GOOGLE_MOBILE_ADS
        if (!AdsConfig.UseDebugAds) backend = new AdMobAdsBackend();
#endif
        if (backend == null) backend = new DebugAdsBackend();
        backend.Init();
        Store.Init();
        Debug.Log("[Ads] backend " + BackendName + (Removed ? " (ads removed)" : ""));
    }

    // ---- rewarded: the player asked for it, so it ignores Remove Ads and pacing ----
    public static bool RewardedReady { get { Init(); return !IsShowing && backend.RewardedReady; } }

    public static void ShowRewarded(string placement, Action<bool> done)
    {
        Init();
        if (!RewardedReady)
        {
            Debug.Log("[Ads] rewarded '" + placement + "' not ready");
            Telemetry.Event("ad_rewarded", ("placement", placement), ("result", "not_ready"), ("backend", BackendName));
            done?.Invoke(false);
            return;
        }
        IsShowing = true;
        Mute(true);
        float shownAt = Time.realtimeSinceStartup;
        Telemetry.Breadcrumb("rewarded ad " + placement);
        backend.ShowRewarded(placement, earned =>
        {
            IsShowing = false;
            Mute(false);
            lastRewardedAt = Time.realtimeSinceStartup;
            Debug.Log("[Ads] rewarded '" + placement + "' " + (earned ? "EARNED" : "closed early"));
            if (earned && TelemetrySession.Stats != null) TelemetrySession.Stats.adsRewardedWatched++;
            Telemetry.Event("ad_rewarded", ("placement", placement), ("result", earned ? "earned" : "skipped"),
                ("seconds", Math.Round(Time.realtimeSinceStartup - shownAt, 1)), ("backend", BackendName),
                ("watched_total", TelemetrySession.Stats != null ? TelemetrySession.Stats.adsRewardedWatched : 0));
            done?.Invoke(earned);
        });
    }

    // ---- interstitial: forced on the player, so it is paced and Remove Ads turns it off ----
    public static void RunFinished()
    {
        PlayerPrefs.SetInt(RunsKey, RunsFinished + 1);
    }

    public static bool InterstitialAllowed(out string why)
    {
        Init();
        float now = Time.realtimeSinceStartup;
        int runs = RunsFinished;
        if (Removed) why = "ads removed";
        else if (IsShowing) why = "an ad is showing";
        else if (runs < AdsConfig.InterstitialFirstAfterRuns) why = "only " + runs + " runs so far";
        else if (runs - runsAtLastInterstitial < AdsConfig.InterstitialEveryRuns && lastInterstitialAt > 0f) why = "too few runs since the last";
        else if (now - lastInterstitialAt < AdsConfig.InterstitialMinSeconds) why = "too soon after the last";
        else if (now - lastRewardedAt < AdsConfig.InterstitialAfterRewardedSeconds) why = "just watched a rewarded ad";
        else if (!backend.InterstitialReady) why = "not loaded";
        else { why = null; return true; }
        return false;
    }

    // returns true if an ad is shown; `closed` runs when it is gone (right away if none was shown)
    public static bool TryInterstitial(string placement, Action closed = null)
    {
        if (!InterstitialAllowed(out string why))
        {
            Debug.Log("[Ads] interstitial '" + placement + "' skipped: " + why);
            Telemetry.Breadcrumb("interstitial " + placement + " skipped: " + why);
            closed?.Invoke();
            return false;
        }
        ForceInterstitial(placement, closed);
        return true;
    }

    // debug / test: skips pacing (still respects Remove Ads)
    public static void ForceInterstitial(string placement, Action closed = null)
    {
        Init();
        if (Removed || IsShowing || !backend.InterstitialReady) { closed?.Invoke(); return; }
        IsShowing = true;
        Mute(true);
        lastInterstitialAt = Time.realtimeSinceStartup;
        runsAtLastInterstitial = RunsFinished;
        float shownAt = Time.realtimeSinceStartup;
        if (TelemetrySession.Stats != null) TelemetrySession.Stats.adsInterstitialShown++;
        Telemetry.Event("ad_interstitial", ("placement", placement), ("runs_finished", RunsFinished), ("backend", BackendName),
            ("shown_total", TelemetrySession.Stats != null ? TelemetrySession.Stats.adsInterstitialShown : 0));
        backend.ShowInterstitial(placement, () =>
        {
            IsShowing = false;
            Mute(false);
            lastInterstitialAt = Time.realtimeSinceStartup;
            Telemetry.Breadcrumb("interstitial " + placement + " closed after " + Math.Round(Time.realtimeSinceStartup - shownAt, 1) + " s");
            closed?.Invoke();
        });
    }

    public static void DebugResetPacing()
    {
        PlayerPrefs.DeleteKey(RunsKey);
        lastInterstitialAt = lastRewardedAt = -9999f;
        runsAtLastInterstitial = 0;
    }

    static void Mute(bool on) => AudioListener.pause = on;
}

// Fake ads: a full-screen card with a countdown (AdsDebugOverlay). Loads take DebugLoadSeconds so "not ready" paths get exercised.
public class DebugAdsBackend : IAdsBackend
{
    float interReadyAt, rewReadyAt;

    public void Init() { interReadyAt = rewReadyAt = Time.realtimeSinceStartup + AdsConfig.DebugLoadSeconds; }
    public bool InterstitialReady => !Ads.DebugNoFill && Time.realtimeSinceStartup >= interReadyAt;
    public bool RewardedReady => !Ads.DebugNoFill && Time.realtimeSinceStartup >= rewReadyAt;

    public void ShowInterstitial(string placement, Action closed)
    {
        AdsDebugOverlay.Show(false, placement, AdsConfig.DebugInterstitialSeconds, _ =>
        {
            interReadyAt = Time.realtimeSinceStartup + AdsConfig.DebugLoadSeconds;
            closed?.Invoke();
        });
    }

    public void ShowRewarded(string placement, Action<bool> closed)
    {
        AdsDebugOverlay.Show(true, placement, AdsConfig.DebugRewardedSeconds, earned =>
        {
            rewReadyAt = Time.realtimeSinceStartup + AdsConfig.DebugLoadSeconds;
            closed?.Invoke(earned);
        });
    }
}
