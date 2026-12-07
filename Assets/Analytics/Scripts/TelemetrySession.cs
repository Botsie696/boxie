using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

// Launch, sessions, hours played, retention days, streaks, screens, errors, memory - everything that is about the player's
// time with the app rather than one run. Lives on a DontDestroyOnLoad "[Telemetry]" object made by Telemetry.Init, next to
// TelemetryGameHooks (the gameplay side).
//
//   app_launch          every cold start
//   session_begin       cold start, or back after >= SessionTimeoutSeconds away
//   session_finish      every time the app goes to the background / quits (a session that resumes inside the timeout
//                       sends it again with a larger duration: take MAX(duration_s) per session_number)
//   day_return          first session of each new calendar day after install day (day = days since install)
//   retention_dN        came back on exactly day N (1, 2, 3, 7, 14, 30, 60, 90) - once each
//   streak_reached      N days in a row
//   playtime_milestone  total minutes played crossed 5, 15, 30, 60, 120, 300 ... (hours played)
//   session_milestone   2nd, 3rd, 5th, 10th ... session
//   screen_view         scene loads (menu / game) - the shop is added by TelemetryGameHooks
//   client_error        a C# exception / Debug.LogError (first few per session; Crashlytics gets all of them)
//   low_memory          the OS warned the app (iOS memory warning / Android onTrimMemory)
[DefaultExecutionOrder(-900)]
public class TelemetrySession : MonoBehaviour
{
    public static TelemetrySession Current { get; private set; }
    public static TelemetryStats Stats { get; private set; }

    // this session
    public int SessionNumber { get; private set; }
    public double SessionSeconds { get; private set; }
    public int RunsThisSession, DeathsThisSession, LevelsThisSession, CoinsThisSession, BestScoreThisSession;
    public string CurrentScreen { get; private set; } = "";

    bool paused, sessionOpen;
    DateTime pausedAtUtc;
    int pauseCount, errorsThisSession, lowMemoryThisSession;
    float saveTimer, propsTimer;
    bool firstLaunch;

    public static void Boot()
    {
        if (Current != null) return;
        var go = new GameObject("[Telemetry]");
        DontDestroyOnLoad(go);
        go.AddComponent<TelemetrySession>();
        go.AddComponent<TelemetryGameHooks>();
    }

    void Awake()
    {
        Current = this;
        Stats = TelemetryStats.Load(out firstLaunch);
        Stats.launches++;
        Telemetry.SetUserId(Stats.userId);

        Application.lowMemory += OnLowMemory;
        Application.logMessageReceived += OnLog;
        SceneManager.sceneLoaded += OnSceneLoaded;

        bool debugBuild = DevBuild.On;   // editor, Development builds and phones installed from Xcode = "debug"
        Telemetry.SetUserProperty("build", debugBuild ? "debug" : "release");   // filter testers out of soft-launch numbers
        Telemetry.SetUserProperty("install_date", Stats.installLocalDate);
        Telemetry.SetUserProperty("install_week", InstallWeek());
        Telemetry.SetUserProperty("first_version", Stats.firstVersion);
        Telemetry.SetCrashKey("build", debugBuild ? "debug" : "release");
        Telemetry.SetCrashKey("launches", Stats.launches);

        Telemetry.Event("app_launch",
            ("launch_count", Stats.launches),
            ("first_launch", firstLaunch),
            ("days_since_install", Stats.DaysSinceInstall),
            ("version", Application.version),
            ("build", debugBuild ? "debug" : "release"),
            ("platform", Application.platform.ToString()),
            ("startup_s", Time.realtimeSinceStartup),
            ("memory_mb", SystemInfo.systemMemorySize),
            ("lang", Application.systemLanguage.ToString()));
        if (firstLaunch) Once("ftue_01_first_launch");

        BeginSession("launch");
    }

    void OnDestroy()
    {
        Application.lowMemory -= OnLowMemory;
        Application.logMessageReceived -= OnLog;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Current == this) Current = null;
    }

    // ------------------------------------------------------------------ sessions

    void BeginSession(string reason)
    {
        Stats.sessions++;
        SessionNumber = Stats.sessions;
        SessionSeconds = 0;
        RunsThisSession = DeathsThisSession = LevelsThisSession = CoinsThisSession = BestScoreThisSession = 0;
        pauseCount = errorsThisSession = lowMemoryThisSession = 0;
        sessionOpen = true;

        double hoursSinceLast = -1;
        if (DateTime.TryParse(Stats.lastSessionEndUtc, null, DateTimeStyles.RoundtripKind, out DateTime last))
            hoursSinceLast = Math.Round((DateTime.UtcNow - last).TotalHours, 2);

        NewDayCheck();
        Telemetry.Event("session_begin",
            ("session_number", SessionNumber),
            ("reason", reason),
            ("days_since_install", Stats.DaysSinceInstall),
            ("hours_since_last", hoursSinceLast),
            ("days_played", Stats.daysPlayed),
            ("streak", Stats.streak),
            ("minutes_played", Math.Round(Stats.MinutesPlayed, 1)));
        foreach (int n in TelemetryConfig.SessionCounts)
            if (SessionNumber >= n && Stats.Once("session_" + n)) Telemetry.Event("session_milestone", ("sessions", n), ("days_since_install", Stats.DaysSinceInstall));

        Telemetry.SetCrashKey("session", SessionNumber);
        UpdateUserProperties();
        Stats.Save();
    }

    void EndSession(string reason)
    {
        if (!sessionOpen) return;
        pauseCount++;
        Stats.lastSessionEndUtc = DateTime.UtcNow.ToString("o");
        if (SessionSeconds > Stats.longestSessionSeconds) Stats.longestSessionSeconds = SessionSeconds;
        TelemetryGameHooks.Current?.OnSuspend();
        Telemetry.Event("session_finish",
            ("session_number", SessionNumber),
            ("reason", reason),
            ("duration_s", Math.Round(SessionSeconds, 1)),
            ("pause_index", pauseCount),
            ("runs", RunsThisSession),
            ("deaths", DeathsThisSession),
            ("levels_cleared", LevelsThisSession),
            ("coins", CoinsThisSession),
            ("best_score", BestScoreThisSession),
            ("today_minutes", Math.Round(Stats.todaySeconds / 60.0, 1)),
            ("total_minutes", Math.Round(Stats.MinutesPlayed, 1)),
            ("screen", CurrentScreen));
        UpdateUserProperties();
        Stats.Save();
    }

    // A new calendar day (local time): days played, streak, day_return, retention_dN, streak_reached.
    void NewDayCheck()
    {
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        if (Stats.todayDate != today) { Stats.todayDate = today; Stats.todaySeconds = 0; }
        int day = Stats.DaysSinceInstall;
        if (day <= Stats.lastPlayDay) return;
        Stats.streak = Stats.lastPlayDay >= 0 && day == Stats.lastPlayDay + 1 ? Stats.streak + 1 : 1;
        Stats.bestStreak = Math.Max(Stats.bestStreak, Stats.streak);
        Stats.lastPlayDay = day;
        Stats.daysPlayed++;
        if (day == 0) return;   // install day itself: first_open / app_launch cover it

        Telemetry.Event("day_return", ("day", day), ("days_played", Stats.daysPlayed), ("streak", Stats.streak),
            ("minutes_played", Math.Round(Stats.MinutesPlayed, 1)), ("highest_level", Stats.highestLevelCleared + 1));
        foreach (int d in TelemetryConfig.RetentionDays)
            if (day == d && Stats.Once("retention_d" + d))
                Telemetry.Event("retention_d" + d, ("days_played", Stats.daysPlayed), ("minutes_played", Math.Round(Stats.MinutesPlayed, 1)),
                    ("runs", Stats.runs), ("highest_level", Stats.highestLevelCleared + 1));
        foreach (int s in TelemetryConfig.StreakDays)
            if (Stats.streak == s && Stats.Once("streak_" + s)) Telemetry.Event("streak_reached", ("days", s), ("day", day));
    }

    // ------------------------------------------------------------------ time

    void Update()
    {
        if (paused) return;
        // Wall time the app is open and in front (not timeScale: pause menus and slow-mo still count as playing).
        double dt = Math.Min(Time.unscaledDeltaTime, 0.5);   // a breakpoint / hiccup is not hours of play
        double before = Stats.totalSeconds;
        SessionSeconds += dt;
        Stats.totalSeconds += dt;
        Stats.todaySeconds += dt;

        foreach (int m in TelemetryConfig.PlaytimeMinutes)
            if (before < m * 60.0 && Stats.totalSeconds >= m * 60.0 && Stats.Once("playtime_" + m))
                Telemetry.Event("playtime_milestone", ("minutes", m), ("hours", Math.Round(m / 60.0, 2)), ("days_since_install", Stats.DaysSinceInstall),
                    ("sessions", Stats.sessions), ("runs", Stats.runs), ("highest_level", Stats.highestLevelCleared + 1));

        if ((propsTimer += (float)dt) >= 60f)
        {
            propsTimer = 0f;
            NewDayCheck();   // played past midnight
            UpdateUserProperties();
            Telemetry.SetCrashKey("playtime_min", (long)Stats.MinutesPlayed);
        }
        if ((saveTimer += (float)dt) >= 120f) { saveTimer = 0f; Stats.Save(); }
    }

    void OnApplicationPause(bool pause)
    {
        if (pause == paused) return;
        paused = pause;
        if (pause)
        {
            pausedAtUtc = DateTime.UtcNow;
            EndSession("background");
            return;
        }
        double away = (DateTime.UtcNow - pausedAtUtc).TotalSeconds;
        Telemetry.Breadcrumb("resume after " + Math.Round(away) + " s");
        if (away >= TelemetryConfig.SessionTimeoutSeconds) BeginSession("resume");
        else NewDayCheck();
    }

    void OnApplicationQuit()
    {
        if (!paused) EndSession("quit");
    }

    public void UpdateUserProperties()
    {
        Telemetry.SetUserProperty("days_played", Stats.daysPlayed);
        Telemetry.SetUserProperty("streak", Stats.streak);
        Telemetry.SetUserProperty("playtime_bucket", PlaytimeBucket(Stats.MinutesPlayed));
        Telemetry.SetUserProperty("sessions_bucket", Bucket(Stats.sessions, new[] { 1, 2, 3, 5, 10, 20, 50, 100 }));
        Telemetry.SetUserProperty("runs_bucket", Bucket(Stats.runs, new[] { 0, 1, 5, 10, 25, 50, 100, 250, 500, 1000 }));
        Telemetry.SetUserProperty("highest_level", Stats.highestLevelCleared + 1);
        Telemetry.SetUserProperty("payer", Stats.purchases > 0 ? "yes" : "no");
    }

    /// <summary>Minutes played in the steps the "players" report reads (level_first_clear minutes_bucket: how long it
    /// took to get there). Few values on purpose, so GA4 keeps every row.</summary>
    public static string MinutesBucket(double min) =>
        min < 2 ? "0-2m" : min < 5 ? "2-5m" : min < 10 ? "5-10m" : min < 15 ? "10-15m" : min < 20 ? "15-20m" : min < 30 ? "20-30m" :
        min < 45 ? "30-45m" : min < 60 ? "45-60m" : min < 90 ? "1-1.5h" : min < 120 ? "1.5-2h" : min < 180 ? "2-3h" :
        min < 300 ? "3-5h" : min < 600 ? "5-10h" : min < 1200 ? "10-20h" : "20h+";

    static string PlaytimeBucket(double min) =>
        min < 5 ? "0-5m" : min < 15 ? "5-15m" : min < 30 ? "15-30m" : min < 60 ? "30-60m" : min < 120 ? "1-2h" :
        min < 300 ? "2-5h" : min < 600 ? "5-10h" : min < 1200 ? "10-20h" : min < 3000 ? "20-50h" : "50h+";

    static string Bucket(int v, int[] edges)
    {
        for (int i = edges.Length - 1; i >= 0; i--)
            if (v >= edges[i]) return i == edges.Length - 1 ? edges[i] + "+" : edges[i] == edges[i + 1] - 1 ? edges[i].ToString() : edges[i] + "-" + (edges[i + 1] - 1);
        return "0";
    }

    string InstallWeek()
    {
        DateTime d = Stats.InstallDate;
        int w = CultureInfo.InvariantCulture.Calendar.GetWeekOfYear(d, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
        return d.Year + "-W" + w.ToString("00");
    }

    // ------------------------------------------------------------------ FTUE / one-shots

    // A first-time-user funnel step: logged once per install, with how long into the install it happened.
    public static void Once(string ftueEvent, params (string key, object value)[] extra)
    {
        if (Stats == null || !Stats.Once(ftueEvent)) return;
        var ps = new (string, object)[extra.Length + 3];
        ps[0] = ("minutes_played", Math.Round(Stats.MinutesPlayed, 1));
        ps[1] = ("days_since_install", Stats.DaysSinceInstall);
        ps[2] = ("session_number", Stats.sessions);
        Array.Copy(extra, 0, ps, 3, extra.Length);
        Telemetry.Event(ftueEvent, ps);
    }

    // ------------------------------------------------------------------ screens, errors, memory

    void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        SetScreen(ScreenName(s.name), s.name);
        Telemetry.SetCrashKey("scene", s.name);
    }

    public void SetScreen(string screen, string sceneClass)
    {
        if (screen == CurrentScreen) return;
        CurrentScreen = screen;
        Telemetry.Event("screen_view", ("screen_name", screen), ("screen_class", sceneClass));
    }

    static string ScreenName(string scene)
    {
        if (scene == GameLaunchRequest.MenuScene) return "menu";
        if (scene == GameLaunchRequest.GameScene) return "game";
        if (scene == GameLaunchRequest.BranchTestScene) return "game";   // 3.15 ships as the game scene when it is in the build
        if (scene == GameLaunchRequest.CameraTestScene) return "game_314";
        if (scene == "MainUi") return "menu_classic";
        return Telemetry.Clean(scene);
    }

    void OnLog(string message, string stack, LogType type)
    {
        if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
        if (message != null && message.StartsWith("[Telemetry]")) return;   // never loop on our own lines
        Telemetry.Breadcrumb(type + ": " + Trim(message, 200));
        // Crashlytics reports uncaught exceptions itself; errors / asserts are only seen if sent here.
        if (type != LogType.Exception && errorsThisSession < TelemetryConfig.MaxErrorEventsPerSession * 4)
            Telemetry.NonFatal(type.ToString(), Trim(message, 500), stack);
        if (errorsThisSession++ >= TelemetryConfig.MaxErrorEventsPerSession) return;
        Telemetry.Event("client_error",
            ("type", type.ToString()),
            ("message", Trim(message, 100)),
            ("where", Trim(FirstFrame(stack), 100)),
            ("screen", CurrentScreen),
            ("session_s", Math.Round(SessionSeconds)));
    }

    void OnLowMemory()
    {
        if (lowMemoryThisSession++ >= 3) return;
        Telemetry.Event("low_memory",
            ("screen", CurrentScreen),
            ("level", TelemetryGameHooks.Current != null ? TelemetryGameHooks.Current.Level : 0),
            ("session_s", Math.Round(SessionSeconds)),
            ("device_memory_mb", SystemInfo.systemMemorySize),
            ("used_mb", (long)(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024))));
    }

    static string Trim(string s, int n) => string.IsNullOrEmpty(s) ? "" : (s.Length > n ? s.Substring(0, n) : s).Replace('\n', ' ');

    static string FirstFrame(string stack)
    {
        if (string.IsNullOrEmpty(stack)) return "";
        foreach (string line in stack.Split('\n'))
            if (!string.IsNullOrWhiteSpace(line) && !line.StartsWith("UnityEngine.Debug")) return line.Trim();
        return "";
    }
}
