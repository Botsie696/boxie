using System;
using UnityEngine;

// One front door for ads. Game code only ever calls Ads.* - never the SDK - so swapping debug ads for Google AdMob is
// a config change (AdsConfig), not a code hunt.
//
//   Ads.ShowRewarded("revive", earned => { if (earned) Revive(); });     // player chose to watch: always allowed, even with Remove Ads
//   Ads.RunFinished(seconds);                                            // at game over: counts runs for interstitial pacing
//   Ads.TryInterstitial("restart", next);                                // on restart: shows one only if pacing allows and ads not removed
//
// Wired in 3.15 (2026-12-05): AdsRun315 (death screen x2 coins, interstitial on TAP TO RESTART, run counting, Remove Ads
// prompt), Revive312 (free revive), ShopController (free coins, video characters),
// DailyHub315 (x2 daily reward), AppOpenAds (cold start). Pacing rules: AdsConfig.
public interface IAdsBackend
{
    void Init();
    bool InterstitialReady { get; }
    bool RewardedReady { get; }
    void ShowInterstitial(string placement, Action closed);
    void ShowRewarded(string placement, Action<bool> closed);   // true = reward earned
    // app-open: loaded only on request (AppOpenAds asks on a launch that may show one), never retried
    bool AppOpenReady { get; }
    void LoadAppOpen();
    void ShowAppOpen(string placement, Action closed);
}

public static class Ads
{
    const string RemovedKey = "Bloop.Ads.Removed";
    const string RunsKey = "Bloop.Ads.RunsFinished";
    const string DebugNoFillKey = "Bloop.Ads.DebugNoFill";
    const string RunsAtLastKey = "Bloop.Ads.RunsAtLastInterstitial";
    const string InterLogKey = "Bloop.Ads.InterstitialLog";     // unix seconds of the interstitials of the last 24 h
    const string InterTotalKey = "Bloop.Ads.InterstitialsTotal";
    const string LastRewardedKey = "Bloop.Ads.LastRewardedUnix";
    const string DebugPacingOffKey = "Bloop.Ads.DebugPacingOff";
    const string LastAppOpenKey = "Bloop.Ads.LastAppOpenUnix";

    static IAdsBackend backend;
    static float lastInterstitialAt = -9999f, lastRewardedAt = -9999f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { backend = null; IsShowing = false; lastInterstitialAt = lastRewardedAt = -9999f; AppOpenShownThisSession = false; }

    /// <summary>The app-open ad showed in this app process (lifts the session-start interstitial block).</summary>
    public static bool AppOpenShownThisSession { get; private set; }

    static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    /// <summary>An [Ads] line. Release phone builds drop Debug.Log (BuildLogGate), so while FastTestAds it is also printed
    /// straight to stdout: it shows in the Xcode console (filter "[Ads]") / logcat.</summary>
    public static void Log(string msg)
    {
        msg = "[Ads] " + msg;
        Debug.Log(msg);
        if (AdsConfig.FastTestAds && !Debug.isDebugBuild) Console.WriteLine(msg);
    }

    /// <summary>Interstitials ever shown on this install (the Remove Ads prompt waits for a few).</summary>
    public static int InterstitialsTotal => PlayerPrefs.GetInt(InterTotalKey, 0);

    /// <summary>Debug: interstitials skip the honeymoon and spacing (still never with Remove Ads). Tools > Ads.</summary>
    public static bool DebugPacingOff
    {
        get => PlayerPrefs.GetInt(DebugPacingOffKey, 0) == 1;
        set { PlayerPrefs.SetInt(DebugPacingOffKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    /// <summary>One analytics line per offer moment: shown / accepted / declined / earned (placement = revive, double_coins ...).</summary>
    public static void Offer(string placement, string action) =>
        Telemetry.Event("ad_offer", ("placement", placement), ("action", action), ("backend", BackendName));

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
        Ads.Log("Remove Ads = " + removed);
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
        // phones: Google AdMob (test units while AdsConfig.UseGoogleTestUnits). The editor keeps the fake cards unless
        // Tools > Ads > Use AdMob Placeholders In Editor is on.
        if (!AdsConfig.UseDebugAds && (!Application.isEditor || AdsConfig.AdMobInEditor)) backend = new AdMobAdsBackend();
#endif
        if (backend == null) backend = new DebugAdsBackend();
        backend.Init();
        Store.Init();
        Log("backend " + BackendName + (Removed ? " (ads removed - no interstitial / app-open; rewarded still on)" : "")
            + (AdsConfig.FastTestAds ? " - FAST TEST ADS (Google test units, " + (AdsConfig.TestAdsRealPacing ? "store pacing" : "no pacing") + ")" : ""));
    }

    // ---- rewarded: the player asked for it, so it ignores Remove Ads and pacing ----
    public static bool RewardedReady { get { Init(); return !IsShowing && backend.RewardedReady; } }

    public static void ShowRewarded(string placement, Action<bool> done)
    {
        Init();
        if (!RewardedReady)
        {
            Ads.Log("rewarded '" + placement + "' not ready");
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
            PlayerPrefs.SetString(LastRewardedKey, Now.ToString());
            Ads.Log("rewarded '" + placement + "' " + (earned ? "EARNED" : "closed early"));
            if (earned && TelemetrySession.Stats != null) TelemetrySession.Stats.adsRewardedWatched++;
            Telemetry.Event("ad_rewarded", ("placement", placement), ("result", earned ? "earned" : "skipped"),
                ("seconds", Math.Round(Time.realtimeSinceStartup - shownAt, 1)), ("backend", BackendName),
                ("watched_total", TelemetrySession.Stats != null ? TelemetrySession.Stats.adsRewardedWatched : 0));
            done?.Invoke(earned);
        });
    }

    // ---- interstitial: forced on the player, so it is paced and Remove Ads turns it off ----
    /// <summary>A run ended (the final game over, after any revive). Runs shorter than AdsConfig.RunCountsAfterSeconds
    /// (instant falls) do not count, so quick restarts never make interstitials come faster.</summary>
    public static void RunFinished(float runSeconds = 999f)
    {
        if (runSeconds < AdsConfig.RunCountsAfterSeconds) return;
        PlayerPrefs.SetInt(RunsKey, RunsFinished + 1);
    }

    // the interstitials of the last 24 h (unix seconds), oldest first
    static readonly System.Collections.Generic.List<long> log = new System.Collections.Generic.List<long>();
    static void ReadLog()
    {
        log.Clear();
        string s = PlayerPrefs.GetString(InterLogKey, "");
        long cut = Now - 86400;
        foreach (string p in s.Split(',')) if (long.TryParse(p, out long v) && v > cut) log.Add(v);
    }
    static void WriteLog() => PlayerPrefs.SetString(InterLogKey, string.Join(",", log));

    static int SinceUnix(long t) => t <= 0 ? int.MaxValue : (int)Math.Min(int.MaxValue, Math.Max(0, Now - t));

    public static bool InterstitialAllowed(out string why)
    {
        Init();
        int runs = RunsFinished;
        var stats = TelemetrySession.Stats;
        bool day0 = stats != null && stats.DaysSinceInstall == 0;
        double minutes = stats != null ? stats.MinutesPlayed : 999.0;
        ReadLog();
        long last = log.Count > 0 ? log[log.Count - 1] : 0;
        long.TryParse(PlayerPrefs.GetString(LastAppOpenKey, "0"), out long lastOpen);
        long lastForced = Math.Max(last, lastOpen);   // an app-open ad counts for the spacing too
        int inLastHour = 0;
        foreach (long v in log) if (Now - v < 3600) inLastHour++;
        long.TryParse(PlayerPrefs.GetString(LastRewardedKey, "0"), out long lastRew);
        int sinceRewarded = Math.Min(SinceUnix(lastRew), (int)Math.Min(int.MaxValue, Time.realtimeSinceStartup - lastRewardedAt));
        int every = day0 ? AdsConfig.InterstitialDay0EveryRuns : AdsConfig.InterstitialEveryRuns;
        float gap = day0 ? AdsConfig.InterstitialDay0MinSeconds : AdsConfig.InterstitialMinSeconds;
        bool paced = !DebugPacingOff && !AdsConfig.FastTestPacingOff;
        if (Removed) why = "ads removed";
        else if (IsShowing) why = "an ad is showing";
        else if (!AdsConfig.InterstitialOn) why = "interstitials off (remote)";
        else if (!DebugPacingOff && !TutorialManager.Completed) why = "tutorial not done";
        else if (paced && !AppOpenShownThisSession && Time.realtimeSinceStartup < AdsConfig.InterstitialSessionGraceMinutes * 60f)
            why = "session start: the first ad of a session is the quick app-open one, not an interstitial";
        else if (paced && runs < AdsConfig.InterstitialFirstAfterRuns) why = "honeymoon: only " + runs + " runs so far";
        else if (paced && minutes < AdsConfig.InterstitialFirstAfterMinutes) why = "honeymoon: only " + minutes.ToString("0.0") + " min played";
        else if (paced && last > 0 && runs - PlayerPrefs.GetInt(RunsAtLastKey, 0) < every) why = "too few runs since the last (" + every + " needed)";
        else if (paced && SinceUnix(lastForced) < gap) why = "too soon after the last (" + SinceUnix(lastForced) + " s of " + gap + ")";
        else if (paced && sinceRewarded < AdsConfig.InterstitialAfterRewardedSeconds) why = "just watched a rewarded video";
        else if (paced && inLastHour >= AdsConfig.InterstitialMaxPerHour) why = "hourly cap";
        else if (paced && log.Count >= AdsConfig.InterstitialMaxPerDay) why = "daily cap";
        else if (!backend.InterstitialReady) why = "not loaded";
        else { why = null; return true; }
        return false;
    }

    // returns true if an ad is shown; `closed` runs when it is gone (right away if none was shown)
    public static bool TryInterstitial(string placement, Action closed = null)
    {
        if (!InterstitialAllowed(out string why))
        {
            Ads.Log("interstitial '" + placement + "' skipped: " + why);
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
        PlayerPrefs.SetInt(RunsAtLastKey, RunsFinished);
        PlayerPrefs.SetInt(InterTotalKey, InterstitialsTotal + 1);
        ReadLog(); log.Add(Now); WriteLog();
        PlayerPrefs.Save();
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

    // ---- app-open: forced on the player too, so Remove Ads turns it off. AppOpenAds decides when (cold start only) ----
    public static bool AppOpenReady { get { Init(); return !IsShowing && backend.AppOpenReady; } }

    public static void LoadAppOpen() { Init(); if (!Removed) backend.LoadAppOpen(); }

    public static void ShowAppOpen(string placement, Action closed)
    {
        Init();
        if (Removed || !AppOpenReady) { closed?.Invoke(); return; }
        IsShowing = true;
        Mute(true);
        float shownAt = Time.realtimeSinceStartup;
        var stats = TelemetrySession.Stats;
        Telemetry.Event("ad_app_open", ("placement", placement), ("backend", BackendName),
            ("launches", stats != null ? stats.launches : 0), ("deaths", stats != null ? stats.deaths : 0));
        backend.ShowAppOpen(placement, () =>
        {
            IsShowing = false;
            Mute(false);
            lastInterstitialAt = Time.realtimeSinceStartup;   // counts as the last forced ad: no interstitial straight after it
            PlayerPrefs.SetString(LastAppOpenKey, Now.ToString());
            AppOpenShownThisSession = true;
            Telemetry.Breadcrumb("app-open " + placement + " closed after " + Math.Round(Time.realtimeSinceStartup - shownAt, 1) + " s");
            closed?.Invoke();
        });
    }

    public static void DebugResetPacing()
    {
        PlayerPrefs.DeleteKey(RunsKey);
        PlayerPrefs.DeleteKey(RunsAtLastKey);
        PlayerPrefs.DeleteKey(InterLogKey);
        PlayerPrefs.DeleteKey(LastRewardedKey);
        PlayerPrefs.DeleteKey(InterTotalKey);
        lastInterstitialAt = lastRewardedAt = -9999f;
    }

    static void Mute(bool on) => AudioListener.pause = on;
}

// Fake ads: a full-screen card with a countdown (AdsDebugOverlay). Loads take DebugLoadSeconds so "not ready" paths get exercised.
public class DebugAdsBackend : IAdsBackend
{
    float interReadyAt, rewReadyAt, appOpenReadyAt;
    bool appOpenRequested;

    public void Init() { interReadyAt = rewReadyAt = Time.realtimeSinceStartup + AdsConfig.DebugLoadSeconds; }
    public bool InterstitialReady => !Ads.DebugNoFill && Time.realtimeSinceStartup >= interReadyAt;
    public bool RewardedReady => !Ads.DebugNoFill && Time.realtimeSinceStartup >= rewReadyAt;
    public bool AppOpenReady => appOpenRequested && !Ads.DebugNoFill && Time.realtimeSinceStartup >= appOpenReadyAt;

    public void LoadAppOpen()
    {
        if (appOpenRequested) return;
        appOpenRequested = true;
        appOpenReadyAt = Time.realtimeSinceStartup + AdsConfig.DebugLoadSeconds;
    }

    public void ShowAppOpen(string placement, Action closed)
    {
        appOpenRequested = false;
        AdsDebugOverlay.ShowAppOpen(placement, AdsConfig.DebugAppOpenSeconds, closed);
    }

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
