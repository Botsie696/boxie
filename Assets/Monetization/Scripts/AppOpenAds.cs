using System;
using UnityEngine;

// App-open ad: the "small pop-up with Continue to app" some games show when you open them. One full-screen ad on a COLD
// START, after the BOSS GAMES splash and before the journey menu: the splash keeps its last frame while the ad shows, then
// its iris opens into the menu as usual (the menu's intro waits on SplashGate, so nothing plays unseen under the ad).
//
// OFF for now: AdsConfig.AppOpenEnabled = false (user 2026-12-04: "just the code, don't show it"). While off, every cold
// start still logs whether this player WOULD have seen it, so the rules can be checked without an ad.
// On: the fake TEST AD card while AdsConfig.UseDebugAds (debug), the real AdMob app-open unit once productionized.
//
// Who sees it (all must hold, checked once per app start):
//   - a cold start that goes to the menu: never the first-run tutorial (the splash goes into the game instead), never the
//     splash the menu's RESET replays (second splash of the same app process)
//   - not the first launch after install
//   - earned: AppOpenAfterDeaths deaths in total, OR the tutorial was already finished at launch - i.e. it was finished in an
//     earlier session, so the app has been closed and opened again since
//   - no Remove Ads, and the last app-open ad was at least AppOpenMinMinutesBetween ago
//   - the ad is loaded when the splash is ready (or within AppOpenMaxWaitSeconds): the player never waits on an ad
public static class AppOpenAds
{
    const string LastShownKey = "Bloop.Ads.AppOpenLastUtc";   // PlayerPrefs, UTC ticks
    const float MaxShowSeconds = 120f;                       // safety: a stuck ad callback never keeps the splash shut

    enum State { Idle, Waiting, Showing, Done }
    static State state;
    static bool launchChecked;
    static float holdStartedAt, showStartedAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { state = State.Idle; launchChecked = false; holdStartedAt = showStartedAt = -1f; }

    /// <summary>BossSplash, as it starts loading the menu on a cold start: decide for this launch and start loading the ad.</summary>
    public static void SplashStarted()
    {
        if (launchChecked) return;   // only the first splash of this app process
        launchChecked = true;
        bool earned = Eligible(out string why);
        if (!AdsConfig.AppOpenOn)
        {
            Log("OFF (AdsConfig.AppOpenOn) - this launch " + (earned ? "WOULD show one" : "would skip: " + why));
            return;
        }
        if (!earned) { Log("skipped: " + why); return; }
        state = State.Waiting;
        holdStartedAt = -1f;
        Ads.LoadAppOpen();
        Log("wanted this launch - loading");
    }

    /// <summary>BossSplash, every frame once it is ready to open into the menu. True = keep holding (ad loading or showing).</summary>
    public static bool HoldsSplash()
    {
        float now = Time.realtimeSinceStartup;
        switch (state)
        {
            case State.Waiting:
                if (holdStartedAt < 0f) holdStartedAt = now;
                if (Ads.AppOpenReady) { Show(now); return state == State.Showing; }
                if (now - holdStartedAt < AdsConfig.AppOpenMaxWaitSeconds) return true;
                state = State.Done;
                Log("not loaded after " + AdsConfig.AppOpenMaxWaitSeconds + " s - straight to the menu");
                Telemetry.Event("ad_app_open_skipped", ("reason", "not_loaded"), ("backend", Ads.BackendName));
                return false;
            case State.Showing:
                if (now - showStartedAt < MaxShowSeconds) return true;
                state = State.Done;
                Debug.LogWarning("[Ads] app-open still open after " + MaxShowSeconds + " s - opening the menu under it");
                return false;
            default:
                return false;
        }
    }

    static void Show(float now)
    {
        state = State.Showing;
        showStartedAt = now;
        PlayerPrefs.SetString(LastShownKey, DateTime.UtcNow.Ticks.ToString());
        PlayerPrefs.Save();
        Ads.ShowAppOpen("launch", () => state = State.Done);   // Done right away if it could not show after all
    }

    /// <summary>The rules above, as they stand right now. Meant for launch time: later in a session the tutorial flag can
    /// have been set by this very session.</summary>
    public static bool Eligible(out string why)
    {
        TelemetryStats stats = TelemetrySession.Stats;
        int deaths = stats != null ? stats.deaths : 0;
        bool tutorialDone = TutorialManager.Completed;
        bool earned = deaths >= AdsConfig.AppOpenAfterDeaths || (AdsConfig.AppOpenAfterTutorialRelaunch && tutorialDone);
        double minutes = MinutesSinceLast();
        if (Ads.Removed) why = "ads removed";
        else if (AdsConfig.FastTestPacingOff) { why = null; return true; }   // phone test builds: every cold start to the menu
        else if (stats == null) why = "no player stats yet";
        else if (stats.launches < 2) why = "first launch after install";
        else if (!earned) why = "not earned yet (" + deaths + "/" + AdsConfig.AppOpenAfterDeaths + " deaths, tutorial " + (tutorialDone ? "done" : "not done") + ")";
        else if (minutes < AdsConfig.AppOpenMinMinutesBetween) why = "last one " + Math.Round(minutes, 1) + " min ago";
        else { why = null; return true; }
        return false;
    }

    static double MinutesSinceLast()
    {
        if (!long.TryParse(PlayerPrefs.GetString(LastShownKey, ""), out long ticks) || ticks <= 0) return double.MaxValue;
        return (DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalMinutes;
    }

    /// <summary>Test hook (play mode): show the app-open ad now, skipping the rules and the switch. Debug builds only.</summary>
    public static void DebugShowNow()
    {
        if (!Application.isEditor && !Debug.isDebugBuild) return;
        Ads.LoadAppOpen();
        AdsRunner.Run(ShowWhenLoaded());
    }

    static System.Collections.IEnumerator ShowWhenLoaded()
    {
        for (float t = 0f; t < 10f && !Ads.AppOpenReady; t += Time.unscaledDeltaTime) yield return null;
        if (Ads.AppOpenReady) Ads.ShowAppOpen("debug", null);
        else Log("debug: no app-open ad loaded (ads removed / no fill / unit id missing)");
    }

    public static void DebugForgetLastShown() => PlayerPrefs.DeleteKey(LastShownKey);

    static void Log(string msg)
    {
        if (Application.isEditor || Debug.isDebugBuild || AdsConfig.FastTestAds) Ads.Log("app-open: " + msg);
    }
}
